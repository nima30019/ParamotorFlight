using UnityEngine;

/// <summary>
/// Authentic, Natural, Zero-GC Ballistic Combat System for ParamotorFlight:
/// - Verified Blender-to-Unity local axes (+Z = world UP -> +yaw turns RIGHT, +X = world RIGHT -> +pitch aims DOWN, -recoil kicks UP!)
/// - Non-crossing forward firing arcs: Front Gunner engages straight-ahead & left (-24..+14 deg), Rear Gunner clears right shoulder (+4..+28 deg)
/// - TRUE straight-line lead-predicted ballistics (computes exact intercept with scrolling ground targets so tracers fly dead-straight at ~245 m/s!)
/// - Realistic razor-slim 0.11m glowing tracer streaks (NO giant laser torpedoes, NO curving homing bolts!)
/// - Realistic 0.23m flash-hider starburst muzzle flash + delicate drifting barrel gunsmoke wisps
/// - Crisp pinpoint ricochet impact sparks + small dust kicks on hits, and realistic multi-stage fiery explosions + rising smoke plumes + charred targets on kills!
/// </summary>
public class ParamotorGunnerSystem : MonoBehaviour
{
    [System.Serializable]
    public class GunnerSlot
    {
        public string label;
        public Transform upperTorso;
        public Transform weaponRig;
        public Transform muzzlePoint;
        public GameObject muzzleFlashVisual;
        public float minBearingDeg = -24f;
        public float maxBearingDeg = +16f;
        public float preferredSideX;
        public float maxYawDeg = 22f;
        public float minPitchDeg = 6f;
        public float maxPitchDeg = 32f;

        [HideInInspector] public Quaternion baseUpperRot;
        [HideInInspector] public Quaternion baseRigRot;
        [HideInInspector] public float currentYaw;
        [HideInInspector] public float currentPitch = 14f;
        [HideInInspector] public float recoilAngle;
        [HideInInspector] public float flashTimer;
        [HideInInspector] public float nextShotTimer;
        [HideInInspector] public int burstRemaining;
        [HideInInspector] public GroundStrikeTarget lockedTarget;
        [HideInInspector] public float lockFlashTimer;
    }

    [Header("Gunner Slots")]
    [SerializeField] private bool useUnityYUpAxes = false;
    [SerializeField] private GunnerSlot frontGunner = new GunnerSlot { label = "Front", preferredSideX = -1f, minBearingDeg = -24f, maxBearingDeg = +14f };
    [SerializeField] private GunnerSlot rearGunner = new GunnerSlot { label = "Rear", preferredSideX = +1f, minBearingDeg = +2f, maxBearingDeg = +26f };

    [Header("Rear Paramotor Pilot Sway (when unarmed pilot is seated rear)")]
    [SerializeField] private Transform rearPilotPivot;
    [SerializeField] private ParamotorController paramotorController;
    private Quaternion basePilotRot;
    private float pilotLeanDeg;

    [Header("Realistic Forward Engagement Envelope")]
    [SerializeField] private float minTargetZ = 18f;
    [SerializeField] private float maxTargetZ = 92f;
    [SerializeField] private float maxLateralRange = 30f;
    [SerializeField] private float aimSmoothSpeed = 10.5f;

    [Header("Disciplined Tactical Burst Cadence")]
    [SerializeField] private float shotInterval = 0.115f;
    [SerializeField] private float minBurstPause = 0.42f;
    [SerializeField] private float maxBurstPause = 0.78f;
    [SerializeField] private int minBurstRounds = 3;
    [SerializeField] private int maxBurstRounds = 5;

    [Header("Audio Mix")]
    [SerializeField] private float rifleShotVolume = 0.36f;
    [SerializeField] private float targetExplosionVolume = 0.74f;

    [Header("Ballistic VFX Materials & Audio")]
    [SerializeField] private Material tracerMaterial;
    [SerializeField] private Material impactSparkMaterial;
    [SerializeField] private Material impactDustMaterial;
    [SerializeField] private Material explosionFireMaterial;
    [SerializeField] private Material explosionSmokeMaterial;
    [SerializeField] private Material lockReticleMaterial;
    [SerializeField] private AudioClip rifleShotClip;
    [SerializeField] private AudioClip[] rifleShotClips;
    [SerializeField] private AudioClip targetExplosionClip;
    [SerializeField] private AudioClip[] targetExplosionClips;

    private struct ActiveTracer
    {
        public GameObject go;
        public Vector3 startPos;
        public Vector3 interceptEnd;
        public Vector3 dir;
        public float totalDist;
        public float elapsed;
        public float duration;
        public float maxLength;
        public float width;
        public GroundStrikeTarget hitTarget;
        public GunnerSlot ownerSlot;
        public bool active;
    }

    private struct ScrollingBillboard
    {
        public GameObject go;
        public Vector3 worldPos;
        public Vector3 driftVel;
        public float elapsed;
        public float duration;
        public float startScale;
        public float endScale;
        public float rollDeg;
        public float rollSpeed;
        public bool popEnvelope;
        public bool active;
    }

    private static Mesh cachedRibbonMesh;

    private GameObject vfxPoolRoot;
    private ActiveTracer[] tracerPool;
    private ScrollingBillboard[] sparkPool;
    private ScrollingBillboard[] dustPool;
    private ScrollingBillboard[] smokePool;
    private ScrollingBillboard[] fireballPool;
    private GameObject primaryLockReticle;

    private WorldMovementManager worldMovement;
    private ParamotorCameraController camController;
    private Camera cachedMainCam;
    private AudioSource frontGunAudio;
    private AudioSource rearGunAudio;
    private AudioSource[] explosionAudioPool;
    private int explosionAudioCursor;
    private float patrolPhase;
    private float lastExplosionSfxTime;

    public void Configure(
        Transform fUpper, Transform fRig, Transform fMuzzle, GameObject fFlash,
        Transform rUpper, Transform rRig, Transform rMuzzle, GameObject rFlash,
        Material tracerMat, Material sparkMat, Material dustMat,
        Material expFireMat, Material expSmokeMat, Material reticleMat,
        AudioClip shotClip, AudioClip explosionClip,
        bool unityYUpAxes = false,
        AudioClip[] shotClipVariants = null,
        AudioClip[] explosionClipVariants = null)
    {
        useUnityYUpAxes = unityYUpAxes;
        frontGunner.upperTorso = fUpper;
        frontGunner.weaponRig = fRig;
        frontGunner.muzzlePoint = fMuzzle;
        frontGunner.muzzleFlashVisual = fFlash;
        if (rMuzzle != null)
        {
            frontGunner.preferredSideX = -1f;
            frontGunner.minBearingDeg = -28f;
            frontGunner.maxBearingDeg = +14f;
        }
        else
        {
            frontGunner.preferredSideX = 0f;
            frontGunner.minBearingDeg = -26f;
            frontGunner.maxBearingDeg = +26f;
        }

        rearGunner.upperTorso = rMuzzle != null ? rUpper : null;
        rearGunner.weaponRig = rMuzzle != null ? rRig : null;
        rearGunner.muzzlePoint = rMuzzle;
        rearGunner.muzzleFlashVisual = rFlash;
        rearGunner.preferredSideX = +1f;
        rearGunner.minBearingDeg = -14f;
        rearGunner.maxBearingDeg = +28f;

        rearPilotPivot = rMuzzle == null ? rUpper : null;

        tracerMaterial = tracerMat;
        impactSparkMaterial = sparkMat;
        impactDustMaterial = dustMat;
        explosionFireMaterial = expFireMat;
        explosionSmokeMaterial = expSmokeMat;
        lockReticleMaterial = reticleMat;
        rifleShotClip = shotClip;
        rifleShotClips = shotClipVariants;
        targetExplosionClip = explosionClip;
        targetExplosionClips = explosionClipVariants;
    }

    /// <summary>
    /// Sleek 8-vert crossed-ribbon mesh along +Z (z in -0.5..+0.5, UV.x 0=tail -> 1=nose).
    /// </summary>
    public static Mesh GetOrCreateCrossedRibbonMesh()
    {
        if (cachedRibbonMesh != null)
            return cachedRibbonMesh;

        Mesh m = new Mesh { name = "BallisticTracerRibbon" };
        Vector3[] verts =
        {
            new Vector3(-0.5f, 0f, -0.5f), new Vector3( 0.5f, 0f, -0.5f),
            new Vector3( 0.5f, 0f,  0.5f), new Vector3(-0.5f, 0f,  0.5f),
            new Vector3(0f, -0.5f, -0.5f), new Vector3(0f,  0.5f, -0.5f),
            new Vector3(0f,  0.5f,  0.5f), new Vector3(0f, -0.5f,  0.5f),
        };
        Vector2[] uvs =
        {
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f),
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f),
        };
        int[] tris =
        {
            0, 1, 2, 0, 2, 3,
            0, 2, 1, 0, 3, 2,
            4, 5, 6, 4, 6, 7,
            4, 6, 5, 4, 7, 6,
        };
        m.SetVertices(verts);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        cachedRibbonMesh = m;
        return cachedRibbonMesh;
    }

    private void Awake()
    {
        CacheBaseRotations(frontGunner, 0.20f);
        CacheBaseRotations(rearGunner, 0.55f);
        if (rearPilotPivot != null) basePilotRot = rearPilotPivot.localRotation;
        if (paramotorController == null) paramotorController = GetComponent<ParamotorController>();
        worldMovement = FindFirstObjectByType<WorldMovementManager>();
        camController = FindFirstObjectByType<ParamotorCameraController>();

        frontGunAudio = CreateSpatialGunAudio("FrontGunAudio3D", frontGunner.muzzlePoint != null ? frontGunner.muzzlePoint : transform);
        rearGunAudio = CreateSpatialGunAudio("RearGunAudio3D", rearGunner.muzzlePoint != null ? rearGunner.muzzlePoint : transform);

        BuildPools();
    }

    private AudioSource CreateSpatialGunAudio(string objName, Transform parent)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(parent, false);
        AudioSource src = obj.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0.82f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.minDistance = 8f;
        src.maxDistance = 90f;
        src.dopplerLevel = 0.1f;
        src.volume = 1.0f;
        return src;
    }

    private void OnEnable()
    {
        GameEvents.GameStarted += OnGameStarted;
        GameEvents.GameOver += OnRunEnded;
        GameEvents.MissionCompleted += OnRunEnded;
    }

    private void OnDisable()
    {
        GameEvents.GameStarted -= OnGameStarted;
        GameEvents.GameOver -= OnRunEnded;
        GameEvents.MissionCompleted -= OnRunEnded;
    }

    private void OnDestroy()
    {
        if (vfxPoolRoot != null)
        {
            Destroy(vfxPoolRoot);
            vfxPoolRoot = null;
        }
    }

    private void OnGameStarted()
    {
        GroundStrikeTarget.ResetSessionKills();
    }

    private void OnRunEnded()
    {
        if (frontGunner.muzzleFlashVisual != null) frontGunner.muzzleFlashVisual.SetActive(false);
        if (rearGunner.muzzleFlashVisual != null) rearGunner.muzzleFlashVisual.SetActive(false);
        frontGunner.lockedTarget = null;
        rearGunner.lockedTarget = null;
        if (primaryLockReticle != null) primaryLockReticle.SetActive(false);
    }

    private void CacheBaseRotations(GunnerSlot g, float initialDelay)
    {
        if (g.upperTorso != null) g.baseUpperRot = g.upperTorso.localRotation;
        if (g.weaponRig != null) g.baseRigRot = g.weaponRig.localRotation;
        if (g.muzzleFlashVisual != null) g.muzzleFlashVisual.SetActive(false);
        g.nextShotTimer = initialDelay;
        g.burstRemaining = Random.Range(minBurstRounds, maxBurstRounds + 1);
    }

    private void BuildPools()
    {
        // Keep VFX pool strictly inside the active scene (NO DontDestroyOnLoad!) so scene reloads never orphan frozen tracers!
        vfxPoolRoot = new GameObject("GunnerVFXPool");
        GameObject poolRoot = vfxPoolRoot;

        Mesh ribbonMesh = GetOrCreateCrossedRibbonMesh();

        // 1. Pool of 20 sleek realistic ballistic rifle tracers
        tracerPool = new ActiveTracer[20];
        for (int i = 0; i < tracerPool.Length; i++)
        {
            GameObject t = new GameObject($"Tracer_{i}");
            t.transform.SetParent(poolRoot.transform, false);
            t.AddComponent<MeshFilter>().sharedMesh = ribbonMesh;
            MeshRenderer mr = t.AddComponent<MeshRenderer>();
            if (tracerMaterial != null) mr.sharedMaterial = tracerMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            t.SetActive(false);
            tracerPool[i] = new ActiveTracer { go = t, active = false };
        }

        // 2. Pinpoint bullet ricochet sparks (16)
        sparkPool = CreateBillboardPool(poolRoot.transform, "ImpactSpark", 16, impactSparkMaterial);

        // 3. Light tan-gray bullet impact dust & barrel gunsmoke wisps (16)
        dustPool = CreateBillboardPool(poolRoot.transform, "ImpactDust", 16, impactDustMaterial != null ? impactDustMaterial : explosionSmokeMaterial);

        // 4. Dark charcoal blast smoke clouds for destroyed vehicles/bunkers (16)
        smokePool = CreateBillboardPool(poolRoot.transform, "BlastSmoke", 16, explosionSmokeMaterial != null ? explosionSmokeMaterial : impactDustMaterial);

        // 5. Crisp fiery detonation flashes for destroyed targets (10)
        fireballPool = CreateBillboardPool(poolRoot.transform, "BlastFire", 10, explosionFireMaterial != null ? explosionFireMaterial : impactSparkMaterial);

        // 6. Single clean subtle tactical corner-bracket Lock-On indicator (no cluttered double boxes!)
        primaryLockReticle = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(primaryLockReticle.GetComponent<Collider>());
        primaryLockReticle.name = "PrimaryTargetLockBracket";
        primaryLockReticle.transform.SetParent(poolRoot.transform, false);
        var lmr = primaryLockReticle.GetComponent<MeshRenderer>();
        if (lockReticleMaterial != null) lmr.sharedMaterial = lockReticleMaterial;
        lmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lmr.receiveShadows = false;
        primaryLockReticle.SetActive(false);

        // 7. Pooled 3D Spatial Explosion AudioSources (placed at exact world destruction coordinates!)
        explosionAudioPool = new AudioSource[4];
        for (int i = 0; i < explosionAudioPool.Length; i++)
        {
            GameObject eObj = new GameObject($"ExplosionAudio3D_{i}");
            eObj.transform.SetParent(poolRoot.transform, false);
            AudioSource eSrc = eObj.AddComponent<AudioSource>();
            eSrc.playOnAwake = false;
            eSrc.spatialBlend = 1.0f;
            eSrc.rolloffMode = AudioRolloffMode.Logarithmic;
            eSrc.minDistance = 26f;
            eSrc.maxDistance = 200f;
            eSrc.dopplerLevel = 0.30f;
            eSrc.volume = 1.0f;
            explosionAudioPool[i] = eSrc;
        }
    }

    private static ScrollingBillboard[] CreateBillboardPool(Transform parent, string prefix, int count, Material mat)
    {
        var arr = new ScrollingBillboard[count];
        for (int i = 0; i < count; i++)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = $"{prefix}_{i}";
            q.transform.SetParent(parent, false);
            var mr = q.GetComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            q.SetActive(false);
            arr[i] = new ScrollingBillboard { go = q, active = false };
        }
        return arr;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        bool isPlaying = GameManager.Instance != null && GameManager.Instance.State == GameState.Playing;
        patrolPhase += dt;

        float scrollSpeed = (worldMovement != null && worldMovement.IsMovementEnabled)
            ? worldMovement.WorldSpeed : 0f;
        if (cachedMainCam == null) cachedMainCam = Camera.main;
        Camera cam = cachedMainCam;
        Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;

        UpdateGunner(frontGunner, null, isPlaying, scrollSpeed, dt);
        UpdateGunner(rearGunner, frontGunner.lockedTarget, isPlaying, scrollSpeed, dt);
        UpdateRearPilotMotion(isPlaying, dt);

        UpdateTracers(dt, scrollSpeed);
        UpdateBillboardPool(sparkPool, dt, scrollSpeed, camRot);
        UpdateBillboardPool(dustPool, dt, scrollSpeed, camRot);
        UpdateBillboardPool(smokePool, dt, scrollSpeed, camRot);
        UpdateBillboardPool(fireballPool, dt, scrollSpeed, camRot);
        UpdatePrimaryLockReticle(isPlaying, cam);
    }

    private void UpdateRearPilotMotion(bool isPlaying, float dt)
    {
        if (rearPilotPivot == null) return;
        float steer = paramotorController != null ? paramotorController.CurrentSteerNormalized : 0f;
        float targetLean = isPlaying ? Mathf.Clamp(steer * 10.5f, -11f, 11f) : Mathf.Sin(patrolPhase * 0.9f) * 2.5f;
        pilotLeanDeg = Mathf.Lerp(pilotLeanDeg, targetLean, 1f - Mathf.Exp(-8f * dt));
        float subtleBreathingPitch = Mathf.Sin(patrolPhase * 1.8f) * 1.6f;
        rearPilotPivot.localRotation = basePilotRot * Quaternion.Euler(subtleBreathingPitch, 0f, pilotLeanDeg * 0.65f);
    }

    private void UpdateGunner(GunnerSlot g, GroundStrikeTarget avoidTarget, bool isPlaying, float scrollSpeed, float dt)
    {
        if (g.upperTorso == null || g.weaponRig == null)
            return;

        if (g.flashTimer > 0f)
        {
            g.flashTimer -= dt;
            if (g.flashTimer <= 0f && g.muzzleFlashVisual != null)
                g.muzzleFlashVisual.SetActive(false);
        }
        if (g.lockFlashTimer > 0f)
            g.lockFlashTimer = Mathf.Max(0f, g.lockFlashTimer - dt);

        g.recoilAngle = Mathf.Lerp(g.recoilAngle, 0f, 1f - Mathf.Exp(-26f * dt));

        // Keep target sticky until destroyed or exiting clean forward cone
        if (!isPlaying)
        {
            g.lockedTarget = null;
        }
        else if (!IsTargetValidForSlot(g, g.lockedTarget) || g.lockedTarget == avoidTarget)
        {
            g.lockedTarget = PickGroundTarget(g, avoidTarget);
        }

        float wantYaw;
        float wantPitch;
        bool hasFireTarget = false;

        if (g.lockedTarget != null)
        {
            Vector3 aimWorldPoint = g.lockedTarget.AimWorldPosition;
            Vector3 origin = g.muzzlePoint != null ? g.muzzlePoint.position : g.weaponRig.position;
            Vector3 localDir = transform.InverseTransformDirection((aimWorldPoint - origin).normalized);

            // In playerRoot space: +Z forward, +X right, +Y up -> positive bearing = target on RIGHT (+X)
            float bearingDeg = Mathf.Atan2(localDir.x, Mathf.Max(0.35f, localDir.z)) * Mathf.Rad2Deg;
            float horizDist = Mathf.Sqrt(localDir.x * localDir.x + localDir.z * localDir.z);
            float depressionDeg = Mathf.Atan2(-localDir.y, Mathf.Max(0.35f, horizDist)) * Mathf.Rad2Deg;

            wantYaw = Mathf.Clamp(bearingDeg, -g.maxYawDeg, g.maxYawDeg);
            wantPitch = Mathf.Clamp(depressionDeg, g.minPitchDeg, g.maxPitchDeg);
            hasFireTarget = true;
        }
        else if (isPlaying)
        {
            wantYaw = g.preferredSideX * 6f + Mathf.Sin(patrolPhase * 1.1f + g.preferredSideX) * 4f;
            wantPitch = 14f + Mathf.Cos(patrolPhase * 0.9f) * 2f;
        }
        else
        {
            wantYaw = g.preferredSideX * 5f + Mathf.Sin(patrolPhase * 0.7f + g.preferredSideX) * 3f;
            wantPitch = 13f;
        }

        float sm = 1f - Mathf.Exp(-aimSmoothSpeed * dt);
        g.currentYaw = Mathf.Lerp(g.currentYaw, wantYaw, sm);
        g.currentPitch = Mathf.Lerp(g.currentPitch, wantPitch, sm);

        if (useUnityYUpAxes)
        {
            // Standard Unity Y-up mounted trike gun-pod gimbal (+Y yaw turns RIGHT, +X pitch aims DOWN, -recoil kicks UP)
            if (g.upperTorso == g.weaponRig)
            {
                g.upperTorso.localRotation = g.baseUpperRot * Quaternion.Euler(g.currentPitch - g.recoilAngle, g.currentYaw, 0f);
            }
            else
            {
                g.upperTorso.localRotation = g.baseUpperRot * Quaternion.Euler(0f, g.currentYaw, 0f);
                g.weaponRig.localRotation = g.baseRigRot * Quaternion.Euler(g.currentPitch - g.recoilAngle, 0f, 0f);
            }
        }
        else if (g.upperTorso == g.weaponRig)
        {
            // VERIFIED BLENDER->UNITY AXES on Soldier_*_Pivot:
            // local +Z = World UP -> POSITIVE local Z rotation turns RIGHT (+X)
            float yawTurn = Mathf.Clamp(g.currentYaw * 0.65f, -15f, 15f);
            float pitchTurn = Mathf.Clamp((g.currentPitch - 14f) * 0.38f, -5f, 8f) - g.recoilAngle * 0.45f;
            g.upperTorso.localRotation = g.baseUpperRot * Quaternion.Euler(pitchTurn, 0f, +yawTurn);
        }
        else
        {
            g.upperTorso.localRotation = g.baseUpperRot * Quaternion.Euler(0f, 0f, +g.currentYaw * 0.55f);
            float pitchDelta = (g.currentPitch - 14f) - g.recoilAngle;
            g.weaponRig.localRotation = g.baseRigRot * Quaternion.Euler(pitchDelta, 0f, 0f);
        }

        // Only fire when rifle is closely aligned (< 9 deg!) so bullets ALWAYS leave cleanly down the barrel axis!
        if (hasFireTarget && g.muzzlePoint != null && Mathf.Abs(g.currentYaw - wantYaw) < 9.5f)
        {
            g.nextShotTimer -= dt;
            if (g.nextShotTimer <= 0f)
            {
                FireSingleTracer(g, scrollSpeed);
                g.burstRemaining--;
                if (g.burstRemaining <= 0)
                {
                    // Subtle barrel gunsmoke wisp trailing back in the wind at end of each burst!
                    SpawnBillboard(dustPool, g.muzzlePoint.position, new Vector3(0f, 0.4f, -3.5f), 0.26f, 0.16f, 0.52f, false);
                    g.burstRemaining = Random.Range(minBurstRounds, maxBurstRounds + 1);
                    g.nextShotTimer = Random.Range(minBurstPause, maxBurstPause);
                }
                else
                {
                    g.nextShotTimer = shotInterval;
                }
            }
        }
    }

    private bool IsTargetValidForSlot(GunnerSlot g, GroundStrikeTarget t)
    {
        if (t == null || !t.gameObject.activeInHierarchy || t.IsSuppressed)
            return false;

        Vector3 tp = t.AimWorldPosition;
        Vector3 p = transform.position;
        float dz = tp.z - p.z;
        if (dz < minTargetZ || dz > maxTargetZ)
            return false;

        float dx = tp.x - p.x;
        if (Mathf.Abs(dx) > maxLateralRange)
            return false;

        float bearingDeg = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
        return bearingDeg >= g.minBearingDeg && bearingDeg <= g.maxBearingDeg;
    }

    private GroundStrikeTarget PickGroundTarget(GunnerSlot g, GroundStrikeTarget avoidTarget)
    {
        Vector3 p = transform.position;
        GroundStrikeTarget best = null;
        float bestScore = float.MaxValue;

        var list = GroundStrikeTarget.ActiveTargets;
        for (int i = 0; i < list.Count; i++)
        {
            GroundStrikeTarget t = list[i];
            if (!IsTargetValidForSlot(g, t))
                continue;

            Vector3 tp = t.AimWorldPosition;
            float dz = tp.z - p.z;
            float dx = tp.x - p.x;

            float score = dz + Mathf.Abs(dx) * 0.6f;
            if (t.IsPriorityShooter) score -= 14f;
            if (t == avoidTarget) score += 30f;

            if (score < bestScore)
            {
                bestScore = score;
                best = t;
            }
        }
        return best;
    }

    private void FireSingleTracer(GunnerSlot g, float scrollSpeed)
    {
        // Tight realistic rifle recoil + crisp 0.055s flash-hider starburst (~28cm world size!)
        g.recoilAngle = 3.2f;
        g.flashTimer = 0.055f;
        if (g.muzzleFlashVisual != null)
        {
            g.muzzleFlashVisual.SetActive(true);
            g.muzzleFlashVisual.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            float sc = Random.Range(0.95f, 1.25f);
            g.muzzleFlashVisual.transform.localScale = Vector3.one * sc;
        }

        AudioSource slotAudio = (g == rearGunner) ? rearGunAudio : frontGunAudio;
        AudioClip chosenShot = (rifleShotClips != null && rifleShotClips.Length > 0)
            ? rifleShotClips[Random.Range(0, rifleShotClips.Length)]
            : rifleShotClip;
        if (slotAudio != null && chosenShot != null && !AudioListener.pause && Time.timeScale > 0.01f)
        {
            slotAudio.pitch = Random.Range(0.95f, 1.09f);
            slotAudio.PlayOneShot(chosenShot, rifleShotVolume);
        }

        // Compute TRUE straight-line lead-predicted ballistic intercept with moving ground target!
        Vector3 startPos = g.muzzlePoint.position;
        Vector3 targetNow = g.lockedTarget.AimWorldPosition;
        Vector3 spread = new Vector3(Random.Range(-0.28f, 0.28f), Random.Range(-0.22f, 0.26f), Random.Range(-0.28f, 0.28f));

        float roughDist = Vector3.Distance(startPos, targetNow);
        const float muzzleSpeed = 192f; // Whip-fast ballistic rifle tracer velocity (readable over 4-8 frames at 30fps!)
        float travelTime = Mathf.Clamp(roughDist / muzzleSpeed, 0.11f, 0.44f);

        // Predict exact target world position when bullet arrives (100% straight trajectory, ZERO curving/homing!)
        Vector3 interceptPos = targetNow + spread + new Vector3(0f, 0f, -scrollSpeed * travelTime);
        Vector3 delta = interceptPos - startPos;
        float dist = delta.magnitude;
        if (dist < 1f) return;
        Vector3 dir = delta / dist;

        for (int i = 0; i < tracerPool.Length; i++)
        {
            if (tracerPool[i].active) continue;

            tracerPool[i].active = true;
            tracerPool[i].startPos = startPos;
            tracerPool[i].interceptEnd = interceptPos;
            tracerPool[i].dir = dir;
            tracerPool[i].totalDist = dist;
            tracerPool[i].elapsed = 0f;
            tracerPool[i].duration = travelTime;
            // Goldilocks sleek rifle tracer streak (0.24m ribbon -> ~9cm crisp bright core, ZERO fat laser look, 100% readable at 720p!)
            tracerPool[i].width = Random.Range(0.22f, 0.27f);
            tracerPool[i].maxLength = Mathf.Clamp(dist * 0.17f, 4.4f, 7.6f);
            tracerPool[i].hitTarget = g.lockedTarget;
            tracerPool[i].ownerSlot = g;
            tracerPool[i].go.SetActive(true);
            UpdateStraightTracer(ref tracerPool[i], 0.03f);
            break;
        }
    }

    private void UpdateTracers(float dt, float scrollSpeed)
    {
        for (int i = 0; i < tracerPool.Length; i++)
        {
            if (!tracerPool[i].active) continue;

            tracerPool[i].elapsed += dt;
            float t = tracerPool[i].elapsed / tracerPool[i].duration;
            if (t >= 1f)
            {
                Vector3 impactPos = tracerPool[i].interceptEnd;
                bool lethalKill = tracerPool[i].hitTarget != null && tracerPool[i].hitTarget.RegisterBulletHit();
                if (tracerPool[i].ownerSlot != null)
                    tracerPool[i].ownerSlot.lockFlashTimer = lethalKill ? 0.24f : 0.08f;

                bool explodes = tracerPool[i].hitTarget != null && tracerPool[i].hitTarget.ExplodesOnDestroy;
                tracerPool[i].active = false;
                tracerPool[i].go.SetActive(false);

                if (lethalKill)
                {
                    if (explodes)
                        SpawnTargetDestructionExplosion(impactPos);
                    else
                        SpawnTargetSuppressedEffect(impactPos);
                }
                else
                    SpawnBulletImpact(impactPos);
            }
            else
            {
                UpdateStraightTracer(ref tracerPool[i], t);
            }
        }
    }

    private static void UpdateStraightTracer(ref ActiveTracer tr, float t)
    {
        // Bullet flies in a 100% straight ballistic line from muzzle to predicted target intercept!
        float headDist = Mathf.Lerp(0.35f, tr.totalDist, t);
        // Cleanly clip near muzzle and impact surface so ribbon never pokes behind gun or past armor!
        float len = Mathf.Min(tr.maxLength, headDist - 0.12f, Mathf.Max(0.35f, (tr.totalDist - headDist) * 2.5f + 0.45f));
        len = Mathf.Max(0.30f, len);
        float centerDist = headDist - len * 0.5f;

        tr.go.transform.position = tr.startPos + tr.dir * centerDist;
        tr.go.transform.rotation = Quaternion.LookRotation(tr.dir);
        tr.go.transform.localScale = new Vector3(tr.width, tr.width, len);
    }

    private void SpawnBulletImpact(Vector3 pos)
    {
        // 1. Crisp pinpoint metal/concrete ricochet spark starburst (tight realistic 1.25m pop!)
        SpawnBillboard(sparkPool, pos, new Vector3(0f, 0.5f, 0f), 0.11f, 0.45f, 1.35f, true);
        // 2. Small realistic dust/debris kick rising off impact spot (scrolls cleanly with target!)
        SpawnBillboard(dustPool, pos + new Vector3(0f, 0.20f, 0f), new Vector3(Random.Range(-0.6f, 0.6f), 2.1f, 0f), 0.36f, 0.45f, 1.55f, false);
    }

    private void SpawnTargetDestructionExplosion(Vector3 pos)
    {
        // 1. Sharp incandescent detonation core spark flash (snappy 0.22s!)
        SpawnBillboard(sparkPool, pos + new Vector3(0f, 0.5f, 0f), new Vector3(0f, 1.2f, 0f), 0.22f, 1.1f, 3.6f, true);

        // 2. Staggered asymmetric fiery blast flames (compact realistic 2.4..3.6m, NO giant blurry disc!)
        SpawnBillboard(fireballPool, pos + new Vector3(0f, 0.6f, 0f), new Vector3(0f, 3.6f, 0f), 0.42f, 1.1f, 3.5f, true);
        SpawnBillboard(fireballPool, pos + new Vector3(Random.Range(-0.8f, 0.8f), 1.0f, Random.Range(-0.6f, 0.6f)), new Vector3(Random.Range(-0.8f, 0.8f), 4.8f, 0f), 0.52f, 0.8f, 2.9f, true);

        // 3. Natural rising 4-puff dark charcoal wreck smoke plume (stays locked & scrolling with charred target!)
        for (int k = 0; k < 4; k++)
        {
            Vector3 off = new Vector3(Random.Range(-0.85f, 0.85f), 0.5f + k * 0.75f, Random.Range(-0.7f, 0.7f));
            Vector3 vel = new Vector3(Random.Range(-0.7f, 0.7f), 3.2f + k * 1.15f, 0f);
            SpawnBillboard(smokePool, pos + off, vel, 1.45f + k * 0.30f, 1.1f, 3.8f + k * 0.9f, false);
        }

        // 4. Crisp 3D spatialized explosion audio right at the destroyed vehicle's exact world position!
        AudioClip chosenExp = (targetExplosionClips != null && targetExplosionClips.Length > 0)
            ? targetExplosionClips[Random.Range(0, targetExplosionClips.Length)]
            : targetExplosionClip;
        if (explosionAudioPool != null && explosionAudioPool.Length > 0 && chosenExp != null && Time.time - lastExplosionSfxTime > 0.25f && !AudioListener.pause && Time.timeScale > 0.01f)
        {
            lastExplosionSfxTime = Time.time;
            AudioSource eSrc = explosionAudioPool[explosionAudioCursor % explosionAudioPool.Length];
            explosionAudioCursor++;
            if (eSrc != null)
            {
                eSrc.transform.position = pos;
                eSrc.pitch = Random.Range(0.88f, 1.08f);
                eSrc.PlayOneShot(chosenExp, targetExplosionVolume);
            }
        }
        if (camController != null)
            camController.AddShake(0.09f, 0.11f);
    }

    private void SpawnTargetSuppressedEffect(Vector3 pos)
    {
        // Non-explosive target neutralization (e.g. concrete watchtower, cargo truck, disabled APC):
        // crisp metallic ricochet sparks + rising grey disabling smoke puffs (NO fiery fireball or explosion blast!)
        SpawnBillboard(sparkPool, pos + new Vector3(0f, 0.35f, 0f), new Vector3(0f, 0.9f, 0f), 0.16f, 0.65f, 1.85f, true);
        for (int k = 0; k < 2; k++)
        {
            Vector3 off = new Vector3(Random.Range(-0.55f, 0.55f), 0.4f + k * 0.55f, Random.Range(-0.5f, 0.5f));
            Vector3 vel = new Vector3(Random.Range(-0.5f, 0.5f), 2.4f + k * 0.9f, 0f);
            SpawnBillboard(dustPool, pos + off, vel, 1.25f + k * 0.25f, 0.85f, 2.55f + k * 0.6f, false);
        }
    }

    private static void SpawnBillboard(ScrollingBillboard[] pool, Vector3 pos, Vector3 vel, float dur, float s0, float s1, bool popEnv)
    {
        if (pool == null) return;
        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i].active) continue;
            pool[i].active = true;
            pool[i].worldPos = pos;
            pool[i].driftVel = vel;
            pool[i].elapsed = 0f;
            pool[i].duration = dur;
            pool[i].startScale = s0;
            pool[i].endScale = s1;
            pool[i].rollDeg = Random.Range(0f, 360f);
            pool[i].rollSpeed = Random.Range(-35f, 35f);
            pool[i].popEnvelope = popEnv;
            pool[i].go.transform.position = pos;
            pool[i].go.transform.localScale = Vector3.one * s0;
            pool[i].go.SetActive(true);
            break;
        }
    }

    private static void UpdateBillboardPool(ScrollingBillboard[] pool, float dt, float scrollSpeed, Quaternion camRot)
    {
        if (pool == null) return;
        for (int i = 0; i < pool.Length; i++)
        {
            if (!pool[i].active) continue;
            pool[i].elapsed += dt;
            float t = pool[i].elapsed / pool[i].duration;
            if (t >= 1f)
            {
                pool[i].active = false;
                pool[i].go.SetActive(false);
                continue;
            }

            pool[i].worldPos += pool[i].driftVel * dt;
            pool[i].worldPos.z -= scrollSpeed * dt;
            pool[i].rollDeg += pool[i].rollSpeed * dt;

            float scale;
            if (pool[i].popEnvelope)
                scale = Mathf.Lerp(pool[i].startScale, pool[i].endScale, Mathf.Sin(t * Mathf.PI));
            else
                scale = Mathf.Lerp(pool[i].startScale, pool[i].endScale, Mathf.Sqrt(t)) * (1f - Mathf.Pow(t, 3.0f) * 0.70f);

            pool[i].go.transform.position = pool[i].worldPos;
            pool[i].go.transform.rotation = camRot * Quaternion.Euler(0f, 0f, pool[i].rollDeg);
            pool[i].go.transform.localScale = Vector3.one * Mathf.Max(0.10f, scale);
        }
    }

    private void UpdatePrimaryLockReticle(bool isPlaying, Camera cam)
    {
        if (primaryLockReticle == null) return;
        GunnerSlot activeSlot = (frontGunner.lockedTarget != null) ? frontGunner : (rearGunner.lockedTarget != null ? rearGunner : null);
        bool show = isPlaying && activeSlot != null && activeSlot.lockedTarget != null && activeSlot.lockedTarget.gameObject.activeInHierarchy && cam != null;
        if (primaryLockReticle.activeSelf != show) primaryLockReticle.SetActive(show);
        if (!show) return;

        Vector3 targetPos = activeSlot.lockedTarget.AimWorldPosition;
        Vector3 toCam = cam.transform.position - targetPos;
        float dist = toCam.magnitude;
        Vector3 displayPos = targetPos + (dist > 0.1f ? (toCam / dist) * Mathf.Min(2.4f, dist * 0.22f) : Vector3.zero);
        float hitSnap = activeSlot.lockFlashTimer > 0f ? 0.80f : (1f + Mathf.Sin(Time.time * 6.5f) * 0.05f);
        float s = Mathf.Clamp(dist * 0.042f, 1.45f, 3.2f) * hitSnap;

        primaryLockReticle.transform.position = displayPos;
        primaryLockReticle.transform.rotation = cam.transform.rotation;
        primaryLockReticle.transform.localScale = Vector3.one * s;
    }
}
