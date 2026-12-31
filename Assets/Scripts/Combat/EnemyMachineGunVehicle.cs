using UnityEngine;

/// <summary>
/// Accompanying Armed Enemy Machine Gun Vehicle (4x4 MRAP):
/// - Enters smoothly from the outer steppe flank 4.5 seconds after flight start (zero pop-in!)
/// - Accompanies and pressures the player almost until the end of the mission across all durations (30s..120s)
/// - Articulated roof heavy machine gun tracks the player purposefully with velocity lead,
///   fires controlled 10-15 round bursts with difficulty-scaled mid-burst tracking & spread,
///   forcing dynamic 4-way dodging (left, right, up, down)
/// - Dramatically distinct behavior across Easy / Medium / Hard difficulties!
/// - Explodes in multi-stage fireballs, sparks, and billowing wreck smoke right before the Finish landing approach!
/// </summary>
public class EnemyMachineGunVehicle : MonoBehaviour
{
    public static bool IsBossEncounterActive { get; private set; }

    private enum EncounterPhase
    {
        Standby,
        Entering,
        Aiming,
        FiringBurst,
        PauseAndReposition,
        Destroying,
        Destroyed
    }

    [Header("Rig References")]
    [SerializeField] private Transform turretYawPivot;
    [SerializeField] private Transform gunPitchPivot;
    [SerializeField] private Transform muzzlePoint;
    [SerializeField] private GameObject muzzleFlashVisual;
    [SerializeField] private GameObject aimTelegraphVisual;
    [SerializeField] private GroundStrikeTarget vehicleTarget;

    [Header("VFX & Audio")]
    [SerializeField] private ParticleSystem tireDustVfx;
    [SerializeField] private ParticleSystem barrelSmokeVfx;
    [SerializeField] private ParticleSystem explosionFireVfx;
    [SerializeField] private ParticleSystem explosionSparkVfx;
    [SerializeField] private ParticleSystem wreckSmokeVfx;
    [SerializeField] private Material heavyTracerMaterial;
    [SerializeField] private AudioClip machineGunShotClip;
    [SerializeField] private AudioClip[] machineGunShotClips;
    [SerializeField] private AudioClip armoredEngineLoopClip;
    [SerializeField] private AudioClip explosionClip;
    [SerializeField] private AudioClip[] bulletWhizClips;
    [SerializeField] private AudioClip[] bulletHitClips;

    [Header("Encounter Pacing (Configurable)")]
    [SerializeField] private bool enableBossEncounter = true;
    [SerializeField] private float enterAfterStartSeconds = 4.5f;
    [SerializeField] private float destroyBeforeEndSeconds = 5.5f;
    [SerializeField] private float entryDuration = 2.65f;
    [SerializeField] private float spawnStartZ = 118f;
    [SerializeField] private float spawnSideOffsetX = 48f;
    [SerializeField] private float followDistanceZ = 50f;
    [SerializeField] private float lateralLaneLimitX = 7.4f;
    [SerializeField] private float groundY = 0.04f;

    [Header("Machine Gun Burst Mechanics (Configurable)")]
    [SerializeField] private int minBulletsPerBurst = 10;
    [SerializeField] private int maxBulletsPerBurst = 15;
    [SerializeField] private float bulletFireInterval = 0.085f;
    [SerializeField] private float aimTelegraphDuration = 0.78f;
    [SerializeField] private float pauseBetweenBurstsMin = 1.15f;
    [SerializeField] private float pauseBetweenBurstsMax = 1.65f;
    [SerializeField] private float projectileSpeed = 78f;
    [SerializeField] private float horizontalAimVariation = 0.65f;
    [SerializeField] private float verticalAimVariation = 0.50f;
    [SerializeField] private float perBulletScatter = 0.28f;
    [SerializeField] private float turretTurnSpeedDeg = 210f;
    [SerializeField] private float gunPitchSpeedDeg = 170f;

    [Header("Difficulty Damage Tuning")]
    [SerializeField] private float easyBulletDamage = 3.5f;
    [SerializeField] private float mediumBulletDamage = 5.5f;
    [SerializeField] private float hardBulletDamage = 8.0f;

    private EncounterPhase phase = EncounterPhase.Standby;
    private Transform playerTransform;
    private PlayerHealthController playerHealth;
    private DifficultyManager difficultyManager;
    private WorldMovementManager worldMovement;
    private ParamotorCameraController camController;
    private AudioSource mgAudioSource;
    private AudioSource engineAudioSource;
    private AudioSource explosionAudioSource;

    private float encounterElapsed;
    private float phaseTimer;
    private float phaseDuration;
    private int burstsCompleted;
    private int bulletsRemainingInBurst;
    private float nextBulletTimer;
    private float muzzleFlashTimer;
    private float barrelRecoilDeg;

    private Vector3 lockedBurstTargetPos;
    private Vector3 burstAimBias;
    private Vector3 prevPlayerCenter;
    private Vector3 smoothedPlayerVel;
    private bool hasPrevPlayerCenter;

    private float entryStartX;
    private float entryTargetX;
    private float targetLaneX;
    private float currentLaneX;
    private float laneVelocityX;
    private int alternatingHorizSign = 1;
    private int alternatingVertSign = 1;

    private float currentYawDeg = 180f;
    private float currentPitchDeg = 16f;
    private float destroyElapsed;
    private bool secondaryBlastTriggered;
    private float skidYawDir = 1f;
    private bool encounterTriggeredThisRun;
    private bool finaleQueued;

    public float DestroyBeforeEndSeconds => destroyBeforeEndSeconds;
    public bool HasCompletedOrDisabled => !enableBossEncounter || phase == EncounterPhase.Destroyed;
    public bool IsTriggerable => enableBossEncounter && !encounterTriggeredThisRun && phase == EncounterPhase.Standby;
    public bool IsAliveAndFighting => phase == EncounterPhase.Entering || phase == EncounterPhase.Aiming || phase == EncounterPhase.FiringBurst || phase == EncounterPhase.PauseAndReposition;

    public void Configure(
        Transform yawPivot,
        Transform pitchPivot,
        Transform muzzle,
        GameObject muzzleFlash,
        GameObject telegraphObj,
        GroundStrikeTarget targetComp,
        ParticleSystem dustPs,
        ParticleSystem barrelSmokePs,
        ParticleSystem expFirePs,
        ParticleSystem expSparkPs,
        ParticleSystem wreckSmokePs,
        Material tracerMat,
        AudioClip mgClip,
        AudioClip expClip,
        AudioClip[] mgClipVariants = null,
        AudioClip dieselEngineClip = null,
        AudioClip[] whizClips = null,
        AudioClip[] hitClips = null)
    {
        turretYawPivot = yawPivot;
        gunPitchPivot = pitchPivot;
        muzzlePoint = muzzle;
        muzzleFlashVisual = muzzleFlash;
        aimTelegraphVisual = telegraphObj;
        vehicleTarget = targetComp;
        tireDustVfx = dustPs;
        barrelSmokeVfx = barrelSmokePs;
        explosionFireVfx = expFirePs;
        explosionSparkVfx = expSparkPs;
        wreckSmokeVfx = wreckSmokePs;
        heavyTracerMaterial = tracerMat;
        machineGunShotClip = mgClip;
        machineGunShotClips = mgClipVariants;
        armoredEngineLoopClip = dieselEngineClip;
        explosionClip = expClip;
        bulletWhizClips = whizClips;
        bulletHitClips = hitClips;
    }

    private void Awake()
    {
        IsBossEncounterActive = false;
        encounterTriggeredThisRun = false;
        phase = EncounterPhase.Standby;

        // 1. 3D Spatial Heavy .50-Cal Machine Gun AudioSource mounted directly at barrel muzzle!
        Transform gunAudioParent = muzzlePoint != null ? muzzlePoint : transform;
        GameObject mgObj = new GameObject("MG_FireAudio3D");
        mgObj.transform.SetParent(gunAudioParent, false);
        mgAudioSource = mgObj.AddComponent<AudioSource>();
        mgAudioSource.playOnAwake = false;
        mgAudioSource.spatialBlend = 1.0f;
        mgAudioSource.rolloffMode = AudioRolloffMode.Logarithmic;
        mgAudioSource.minDistance = 30f;
        mgAudioSource.maxDistance = 190f;
        mgAudioSource.dopplerLevel = 0.25f;
        mgAudioSource.volume = 1.0f;

        // 2. 3D Spatial Armored Diesel Engine Rumble Loop (Doppler + left/right flank stereo panning!)
        GameObject engObj = new GameObject("MG_EngineAudio3D");
        engObj.transform.SetParent(transform, false);
        engineAudioSource = engObj.AddComponent<AudioSource>();
        engineAudioSource.clip = armoredEngineLoopClip;
        engineAudioSource.loop = true;
        engineAudioSource.playOnAwake = false;
        engineAudioSource.spatialBlend = 1.0f;
        engineAudioSource.rolloffMode = AudioRolloffMode.Logarithmic;
        engineAudioSource.minDistance = 24f;
        engineAudioSource.maxDistance = 155f;
        engineAudioSource.dopplerLevel = 0.55f;
        engineAudioSource.volume = 0.72f;

        // 3. 3D Spatial Explosion AudioSource
        GameObject expObj = new GameObject("MG_ExplosionAudio3D");
        expObj.transform.SetParent(transform, false);
        explosionAudioSource = expObj.AddComponent<AudioSource>();
        explosionAudioSource.playOnAwake = false;
        explosionAudioSource.spatialBlend = 1.0f;
        explosionAudioSource.rolloffMode = AudioRolloffMode.Logarithmic;
        explosionAudioSource.minDistance = 36f;
        explosionAudioSource.maxDistance = 240f;
        explosionAudioSource.dopplerLevel = 0.30f;
        explosionAudioSource.volume = 1.0f;

        if (muzzleFlashVisual != null) muzzleFlashVisual.SetActive(false);
        if (aimTelegraphVisual != null) aimTelegraphVisual.SetActive(false);
        if (vehicleTarget == null) vehicleTarget = GetComponent<GroundStrikeTarget>();
    }

    private void OnEnable()
    {
        GameEvents.GameOver += OnAbortEncounter;
        GameEvents.MissionCompleted += OnAbortEncounter;
    }

    private void OnDisable()
    {
        GameEvents.GameOver -= OnAbortEncounter;
        GameEvents.MissionCompleted -= OnAbortEncounter;
        IsBossEncounterActive = false;
    }

    private void OnDestroy()
    {
        IsBossEncounterActive = false;
    }

    private void OnAbortEncounter()
    {
        IsBossEncounterActive = false;
        if (engineAudioSource != null && engineAudioSource.isPlaying) engineAudioSource.Stop();
        if (muzzleFlashVisual != null) muzzleFlashVisual.SetActive(false);
        if (aimTelegraphVisual != null) aimTelegraphVisual.SetActive(false);
    }

    public bool ShouldTriggerNow(float elapsedTimeSeconds, float remainingTimeSeconds, float totalMissionDuration)
    {
        if (!IsTriggerable) return false;
        // Enter smoothly 4.5s after flight begins, as long as there is enough mission left for a real duel!
        float triggerAt = Mathf.Min(enterAfterStartSeconds, totalMissionDuration * 0.22f);
        return elapsedTimeSeconds >= triggerAt && remainingTimeSeconds > destroyBeforeEndSeconds + 4f;
    }

    public void TriggerFinaleDestruction()
    {
        if (IsAliveAndFighting)
            TriggerDestruction();
    }

    public void BeginEncounter()
    {
        if (!IsTriggerable) return;
        encounterTriggeredThisRun = true;

        FindRuntimeRefs();
        gameObject.SetActive(true);

        // Scale MRAP armor HP proportionally with selected mission duration & difficulty so it accompanies the player nearly until the end!
        if (vehicleTarget != null)
        {
            float dur = GameManager.Instance != null ? GameManager.Instance.MissionDurationSeconds : 60f;
            DifficultyLevel lvl = difficultyManager != null ? difficultyManager.CurrentDifficulty : DifficultyLevel.Medium;
            float diffHpMult = lvl == DifficultyLevel.Easy ? 0.78f : (lvl == DifficultyLevel.Hard ? 1.35f : 1.0f);
            int scaledArmorHp = Mathf.RoundToInt(Mathf.Clamp(dur * 5.2f, 130f, 680f) * diffHpMult);
            vehicleTarget.SetMaxHealthAndReset(scaledArmorHp);
        }

        phase = EncounterPhase.Entering;
        IsBossEncounterActive = true;
        encounterElapsed = 0f;
        phaseTimer = 0f;
        burstsCompleted = 0;
        destroyElapsed = 0f;
        secondaryBlastTriggered = false;
        finaleQueued = false;
        hasPrevPlayerCenter = false;
        smoothedPlayerVel = Vector3.zero;

        // Drive smoothly IN from the outer steppe flank behind the oak trees instead of popping in on the center road!
        float entrySide = Random.value > 0.5f ? 1f : -1f;
        entryStartX = entrySide * spawnSideOffsetX;
        entryTargetX = entrySide * 4.4f;
        currentLaneX = entryStartX;
        targetLaneX = entryTargetX;
        laneVelocityX = 0f;
        currentYawDeg = 180f;
        currentPitchDeg = 14f;
        skidYawDir = entrySide;

        float pZ = playerTransform != null ? playerTransform.position.z : 0f;
        transform.position = new Vector3(entryStartX, groundY, pZ + spawnStartZ);
        transform.rotation = Quaternion.Euler(0f, -entrySide * 38f, 0f);

        if (tireDustVfx != null) tireDustVfx.Play(true);
        if (engineAudioSource != null && armoredEngineLoopClip != null)
        {
            engineAudioSource.clip = armoredEngineLoopClip;
            engineAudioSource.pitch = 1.05f;
            engineAudioSource.Play();
        }
        if (wreckSmokeVfx != null) wreckSmokeVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (explosionFireVfx != null) explosionFireVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (explosionSparkVfx != null) explosionSparkVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        GameEvents.RaiseBossEncounterStarted();
    }

    private void FindRuntimeRefs()
    {
        if (playerTransform == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null)
            {
                playerTransform = pObj.transform;
                playerHealth = pObj.GetComponent<PlayerHealthController>();
            }
        }
        if (difficultyManager == null) difficultyManager = FindFirstObjectByType<DifficultyManager>();
        if (worldMovement == null) worldMovement = FindFirstObjectByType<WorldMovementManager>();
        if (camController == null) camController = FindFirstObjectByType<ParamotorCameraController>();
    }

    private void Update()
    {
        if (phase == EncounterPhase.Standby || phase == EncounterPhase.Destroyed)
            return;

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;

        if (muzzleFlashTimer > 0f)
        {
            muzzleFlashTimer -= dt;
            if (muzzleFlashTimer <= 0f && muzzleFlashVisual != null)
                muzzleFlashVisual.SetActive(false);
        }
        barrelRecoilDeg = Mathf.Lerp(barrelRecoilDeg, 0f, 1f - Mathf.Exp(-24f * dt));

        if (phase == EncounterPhase.Destroying)
        {
            UpdateDestroying(dt);
            return;
        }

        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
            return;

        FindRuntimeRefs();
        if (playerTransform == null) return;

        encounterElapsed += dt;

        // Destroy cleanly if our crew punched through its heavy scaled armor OR we reached the final ~5.5s landing transition!
        bool timeForFinaleExplosion = GameManager.Instance.UseMissionTimer
            && GameManager.Instance.RemainingTimeSeconds <= destroyBeforeEndSeconds;

        if ((vehicleTarget != null && vehicleTarget.IsSuppressed) || timeForFinaleExplosion)
        {
            TriggerDestruction();
            return;
        }

        float playerZ = playerTransform.position.z;
        Vector3 playerCenter = playerTransform.position + Vector3.up * 1.35f;

        // Measure smooth player dodge velocity for purposeful predictive aiming!
        if (hasPrevPlayerCenter)
        {
            Vector3 instVel = (playerCenter - prevPlayerCenter) / Mathf.Max(0.001f, dt);
            instVel.z = 0f;
            instVel = Vector3.ClampMagnitude(instVel, 14f);
            smoothedPlayerVel = Vector3.Lerp(smoothedPlayerVel, instVel, 1f - Mathf.Exp(-7.5f * dt));
        }
        prevPlayerCenter = playerCenter;
        hasPrevPlayerCenter = true;

        // Keep armored vehicle cruising ahead of the player with natural road sway & chassis roll
        UpdateVehicleChassisMotion(playerZ, dt);

        DifficultyLevel lvl = difficultyManager != null ? difficultyManager.CurrentDifficulty : DifficultyLevel.Medium;

        switch (phase)
        {
            case EncounterPhase.Entering:
                phaseTimer += dt;
                AimTurretToward(playerCenter, dt);
                if (phaseTimer >= entryDuration)
                    StartAimingPhase(playerCenter);
                break;

            case EncounterPhase.Aiming:
                phaseTimer += dt;
                // Track player's live position during aim telegraph, locking cleanly right before burst opens so dodging is 100% fair!
                if (phaseTimer < phaseDuration * 0.80f)
                    lockedBurstTargetPos = ComputePurposefulAimPoint(playerCenter, lvl, burstAimBias);
                AimTurretToward(lockedBurstTargetPos, dt);

                if (aimTelegraphVisual != null)
                {
                    bool showTelegraph = phaseTimer >= phaseDuration * 0.28f;
                    if (aimTelegraphVisual.activeSelf != showTelegraph)
                        aimTelegraphVisual.SetActive(showTelegraph);
                    if (showTelegraph)
                    {
                        float pulse = 0.82f + 0.55f * Mathf.Sin(Time.time * 26f);
                        aimTelegraphVisual.transform.localScale = Vector3.one * (0.85f * pulse);
                    }
                }

                if (phaseTimer >= phaseDuration)
                    StartFiringBurst(playerCenter, lvl);
                break;

            case EncounterPhase.FiringBurst:
                // Fair, 100% dodgeable burst: Easy & Medium fire along the locked burst-start position (zero aimbot!),
                // Hard adds only a very slight gentle drift (0.35) so active dodging always cleanly evades the burst!
                float trackRate = lvl == DifficultyLevel.Hard ? 0.35f : 0.0f;
                if (trackRate > 0.01f)
                {
                    Vector3 liveGoal = ComputePurposefulAimPoint(playerCenter, lvl, burstAimBias * 0.5f);
                    lockedBurstTargetPos = Vector3.Lerp(lockedBurstTargetPos, liveGoal, 1f - Mathf.Exp(-trackRate * dt));
                }

                AimTurretToward(lockedBurstTargetPos, dt);
                nextBulletTimer -= dt;
                if (nextBulletTimer <= 0f)
                {
                    FireHeavyMachineGunRound(lvl);
                    bulletsRemainingInBurst--;
                    if (bulletsRemainingInBurst <= 0)
                    {
                        burstsCompleted++;
                        StartPauseAndReposition(playerTransform.position.x, lvl);
                    }
                    else
                    {
                        float interval = lvl == DifficultyLevel.Easy ? 0.115f : (lvl == DifficultyLevel.Hard ? 0.082f : 0.095f);
                        nextBulletTimer = interval;
                    }
                }
                break;

            case EncounterPhase.PauseAndReposition:
                phaseTimer += dt;
                AimTurretToward(playerCenter, dt);
                if (phaseTimer >= phaseDuration)
                    StartAimingPhase(playerCenter);
                break;
        }
    }

    private void UpdateVehicleChassisMotion(float playerZ, float dt)
    {
        float desiredZ;
        float prevX = currentLaneX;
        float steerYaw;
        float bodyRoll;

        if (phase == EncounterPhase.Entering)
        {
            float t = Mathf.Clamp01(phaseTimer / Mathf.Max(0.25f, entryDuration));
            float smooth = Mathf.SmoothStep(0f, 1f, t);
            // Smooth curved off-road merge from the outer steppe flank onto the dirt road ahead of the player!
            currentLaneX = Mathf.Lerp(entryStartX, entryTargetX, smooth);
            desiredZ = playerZ + Mathf.Lerp(spawnStartZ, followDistanceZ, smooth);

            float vx = (currentLaneX - prevX) / Mathf.Max(0.001f, dt);
            float curveWeight = Mathf.Sin(t * Mathf.PI);
            steerYaw = Mathf.Clamp(vx * 2.0f, -38f, 38f) * (0.45f + 0.55f * curveWeight);
            bodyRoll = Mathf.Clamp(-vx * 0.45f, -6.0f, 6.0f);
        }
        else
        {
            float surgeZ = Mathf.Sin(encounterElapsed * 0.90f) * 2.6f;
            desiredZ = playerZ + followDistanceZ + surgeZ;

            DifficultyLevel lvl = difficultyManager != null ? difficultyManager.CurrentDifficulty : DifficultyLevel.Medium;
            float maxLatSpd = lvl == DifficultyLevel.Easy ? 7.0f : (lvl == DifficultyLevel.Hard ? 13.0f : 9.8f);
            float smoothTime = lvl == DifficultyLevel.Easy ? 1.65f : (lvl == DifficultyLevel.Hard ? 0.92f : 1.25f);

            currentLaneX = Mathf.SmoothDamp(currentLaneX, targetLaneX, ref laneVelocityX, smoothTime, maxLatSpd, dt);
            float vx = (currentLaneX - prevX) / Mathf.Max(0.001f, dt);
            steerYaw = Mathf.Clamp(vx * 2.1f, -15f, 15f);
            bodyRoll = Mathf.Clamp(-vx * 0.75f, -4.5f, 4.5f);
        }

        float bounceY = Mathf.Sin(encounterElapsed * 11.5f) * 0.045f;
        transform.position = new Vector3(currentLaneX, groundY + bounceY, desiredZ);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, steerYaw, bodyRoll), 1f - Mathf.Exp(-6.5f * dt));

        if (engineAudioSource != null && engineAudioSource.isPlaying)
        {
            float targetEnginePitch = phase == EncounterPhase.Entering ? 1.14f : (0.96f + Mathf.Abs(steerYaw) * 0.008f);
            engineAudioSource.pitch = Mathf.Lerp(engineAudioSource.pitch, targetEnginePitch, 4f * dt);
        }
    }

    private void StartAimingPhase(Vector3 playerCenter)
    {
        phase = EncounterPhase.Aiming;
        phaseTimer = 0f;

        DifficultyLevel lvl = difficultyManager != null ? difficultyManager.CurrentDifficulty : DifficultyLevel.Medium;
        phaseDuration = lvl == DifficultyLevel.Easy ? 1.18f : (lvl == DifficultyLevel.Hard ? 0.70f : 0.92f);

        // Choose small alternating horizontal/vertical bias so consecutive bursts feel dynamic & purposeful!
        alternatingHorizSign = (Random.value > 0.25f) ? -alternatingHorizSign : alternatingHorizSign;
        alternatingVertSign = (Random.value > 0.30f) ? -alternatingVertSign : alternatingVertSign;

        float hScale = lvl == DifficultyLevel.Easy ? 1.65f : (lvl == DifficultyLevel.Hard ? 0.45f : 0.85f);
        float vScale = lvl == DifficultyLevel.Easy ? 1.15f : (lvl == DifficultyLevel.Hard ? 0.35f : 0.65f);

        burstAimBias = new Vector3(
            alternatingHorizSign * Random.Range(0.20f, 1.0f) * hScale,
            alternatingVertSign * Random.Range(0.15f, 0.90f) * vScale,
            0f);

        lockedBurstTargetPos = ComputePurposefulAimPoint(playerCenter, lvl, burstAimBias);
    }

    private Vector3 ComputePurposefulAimPoint(Vector3 playerCenter, DifficultyLevel lvl, Vector3 bias)
    {
        // Aim directly toward the player's actual position (very light lead ONLY on Hard so dodging always works reliably!)
        float bulletSpd = GetDifficultyBulletSpeed(lvl);
        Vector3 muzzlePos = muzzlePoint != null ? muzzlePoint.position : (transform.position + Vector3.up * 2.95f);
        float flightTime = Vector3.Distance(muzzlePos, playerCenter) / Mathf.Max(25f, bulletSpd);
        float leadFactor = lvl == DifficultyLevel.Hard ? 0.14f : 0.0f;

        Vector3 lead = smoothedPlayerVel * (flightTime * leadFactor);
        lead.x = Mathf.Clamp(lead.x, -1.6f, 1.6f);
        lead.y = Mathf.Clamp(lead.y, -0.9f, 0.9f);
        lead.z = 0f;

        Vector3 target = playerCenter + lead + bias;
        target.y = Mathf.Clamp(target.y, 7.6f, 17.5f);
        return target;
    }

    private void StartFiringBurst(Vector3 playerCenter, DifficultyLevel lvl)
    {
        phase = EncounterPhase.FiringBurst;
        if (aimTelegraphVisual != null) aimTelegraphVisual.SetActive(false);

        // Lock onto player's position right as burst starts (already telegraph-aimed!) so moving left/right/up/down cleanly dodges!
        if (lvl == DifficultyLevel.Easy)
            bulletsRemainingInBurst = Random.Range(8, 11);
        else if (lvl == DifficultyLevel.Hard)
            bulletsRemainingInBurst = Random.Range(12, 16);
        else
            bulletsRemainingInBurst = Random.Range(10, 13);

        nextBulletTimer = 0f;
    }

    private void StartPauseAndReposition(float playerX, DifficultyLevel lvl)
    {
        phase = EncounterPhase.PauseAndReposition;
        phaseTimer = 0f;

        if (lvl == DifficultyLevel.Easy)
            phaseDuration = Random.Range(2.60f, 3.40f);
        else if (lvl == DifficultyLevel.Hard)
            phaseDuration = Random.Range(1.30f, 1.85f);
        else
            phaseDuration = Random.Range(1.85f, 2.50f);

        // Actively flank relative to the player's current horizontal corridor so vehicle stays ahead & challenging!
        float flankSide = currentLaneX >= playerX ? -1f : 1f;
        float flankOffset = Random.Range(2.8f, 5.2f);
        targetLaneX = Mathf.Clamp(playerX * 0.65f + flankSide * flankOffset, -lateralLaneLimitX, lateralLaneLimitX);
    }

    private float GetDifficultyBulletSpeed(DifficultyLevel lvl)
    {
        if (lvl == DifficultyLevel.Easy) return 48f;
        if (lvl == DifficultyLevel.Hard) return 74f;
        return 60f;
    }

    private void AimTurretToward(Vector3 worldTarget, float dt)
    {
        if (turretYawPivot == null || gunPitchPivot == null) return;

        Vector3 localToTarget = transform.InverseTransformPoint(worldTarget) - turretYawPivot.localPosition;
        float wantYaw = Mathf.Atan2(localToTarget.x, localToTarget.z) * Mathf.Rad2Deg;
        float horizDist = Mathf.Sqrt(localToTarget.x * localToTarget.x + localToTarget.z * localToTarget.z);
        float wantPitch = Mathf.Clamp(Mathf.Atan2(localToTarget.y, Mathf.Max(0.5f, horizDist)) * Mathf.Rad2Deg, -6f, 62f);

        currentYawDeg = Mathf.MoveTowardsAngle(currentYawDeg, wantYaw, turretTurnSpeedDeg * dt);
        currentPitchDeg = Mathf.MoveTowards(currentPitchDeg, wantPitch, gunPitchSpeedDeg * dt);

        turretYawPivot.localRotation = Quaternion.Euler(0f, currentYawDeg, 0f);
        // Unity Y-up pivot: negative X rotation pitches +Z forward barrel UPWARD toward sky!
        gunPitchPivot.localRotation = Quaternion.Euler(-(currentPitchDeg + barrelRecoilDeg), 0f, 0f);
    }

    private void FireHeavyMachineGunRound(DifficultyLevel lvl)
    {
        Vector3 origin = muzzlePoint != null ? muzzlePoint.position : (transform.position + Vector3.up * 2.95f);

        float scatterAmt = lvl == DifficultyLevel.Easy ? 1.15f : (lvl == DifficultyLevel.Hard ? 0.30f : 0.45f);
        Vector3 scatter = new Vector3(
            Random.Range(-scatterAmt, scatterAmt),
            Random.Range(-scatterAmt * 0.8f, scatterAmt * 0.8f),
            0f);
        Vector3 targetPoint = lockedBurstTargetPos + scatter;

        barrelRecoilDeg = 2.6f;

        if (muzzleFlashVisual != null)
        {
            muzzleFlashVisual.SetActive(true);
            muzzleFlashVisual.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            muzzleFlashVisual.transform.localScale = Vector3.one * Random.Range(0.95f, 1.38f);
            muzzleFlashTimer = 0.055f;
        }
        if (barrelSmokeVfx != null && bulletsRemainingInBurst % 3 == 0)
            barrelSmokeVfx.Emit(1);

        AudioClip shotToPlay = machineGunShotClip;
        if (machineGunShotClips != null && machineGunShotClips.Length > 0)
            shotToPlay = machineGunShotClips[Random.Range(0, machineGunShotClips.Length)] ?? machineGunShotClip;

        if (mgAudioSource != null && shotToPlay != null && !AudioListener.pause && Time.timeScale > 0.01f)
        {
            // Deep authentic .50-cal mounted machine gun acoustic punch in true 3D space!
            mgAudioSource.pitch = Random.Range(0.86f, 0.96f);
            mgAudioSource.PlayOneShot(shotToPlay, 0.95f);
        }

        float dmg = lvl == DifficultyLevel.Easy ? 3.5f : (lvl == DifficultyLevel.Hard ? 8.0f : 5.5f);
        float spd = GetDifficultyBulletSpeed(lvl);

        EnemyTracerManager.RegisterSharedSfx(bulletWhizClips, bulletHitClips);
        EnemyTracerManager.FireRound(origin, targetPoint, spd, dmg, heavyTracerMaterial, playerTransform, playerHealth);
    }

    private void TriggerDestruction()
    {
        if (phase == EncounterPhase.Destroying || phase == EncounterPhase.Destroyed)
            return;

        phase = EncounterPhase.Destroying;
        destroyElapsed = 0f;
        secondaryBlastTriggered = false;
        if (!finaleQueued)
        {
            finaleQueued = true;
            GameEvents.RaiseBossApproachingFinale();
        }

        if (muzzleFlashVisual != null) muzzleFlashVisual.SetActive(false);
        if (aimTelegraphVisual != null) aimTelegraphVisual.SetActive(false);
        if (tireDustVfx != null) tireDustVfx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (engineAudioSource != null && engineAudioSource.isPlaying) engineAudioSource.Stop();

        if (explosionFireVfx != null) explosionFireVfx.Play(true);
        if (explosionSparkVfx != null) explosionSparkVfx.Play(true);
        if (wreckSmokeVfx != null) wreckSmokeVfx.Play(true);

        if (explosionAudioSource != null && explosionClip != null && !AudioListener.pause)
        {
            explosionAudioSource.pitch = 0.88f;
            explosionAudioSource.PlayOneShot(explosionClip, 1.0f);
        }
        if (camController != null)
            camController.AddShake(0.28f, 0.36f);

        if (GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
            GameManager.Instance.AddScore(50);

        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        mpb.SetColor("_BaseColor", new Color(0.24f, 0.21f, 0.19f, 1f));
        foreach (MeshRenderer mr in GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr.gameObject.name.Contains("Flash") || mr.gameObject.name.Contains("Telegraph")) continue;
            mr.SetPropertyBlock(mpb);
        }
    }

    private void UpdateDestroying(float dt)
    {
        destroyElapsed += dt;

        if (!secondaryBlastTriggered && destroyElapsed >= 0.55f)
        {
            secondaryBlastTriggered = true;
            if (explosionFireVfx != null) explosionFireVfx.Play(true);
            if (explosionSparkVfx != null) explosionSparkVfx.Play(true);
            if (explosionAudioSource != null && explosionClip != null && !AudioListener.pause)
            {
                explosionAudioSource.pitch = 1.06f;
                explosionAudioSource.PlayOneShot(explosionClip, 0.90f);
            }
            if (camController != null)
                camController.AddShake(0.18f, 0.22f);
        }

        float scrollSpd = worldMovement != null ? worldMovement.WorldSpeed : 15f;
        float skidFactor = Mathf.SmoothStep(0.35f, 1.0f, Mathf.Clamp01(destroyElapsed / 1.4f));
        transform.position += new Vector3(skidYawDir * 3.2f * (1f - skidFactor * 0.5f) * dt, 0f, -scrollSpd * skidFactor * dt);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(4f, skidYawDir * 42f, skidYawDir * -6f), 2.8f * dt);

        if (destroyElapsed >= 2.25f)
        {
            phase = EncounterPhase.Destroyed;
            IsBossEncounterActive = false;
            GameEvents.RaiseBossEncounterDestroyed();
            gameObject.SetActive(false);
        }
    }
}
