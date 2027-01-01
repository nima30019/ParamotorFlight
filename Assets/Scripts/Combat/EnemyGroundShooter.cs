using UnityEngine;

/// <summary>
/// Ground & Watchtower Enemy Rifleman AI:
/// - Tracks the approaching Paramotor and fires dodgeable crimson-orange tracer bursts upward from ground & watchtowers
/// - Paired with GroundStrikeTarget so our Paramotor gunners automatically lock onto & suppress them
/// - Visibly tips/drops out of combat when suppressed, and resets cleanly upright when chunks recycle!
/// </summary>
public class EnemyGroundShooter : MonoBehaviour
{
    [Header("Sentry Rig")]
    [SerializeField] private Transform upperPivot;
    [SerializeField] private Transform muzzlePoint;
    [SerializeField] private GameObject muzzleFlashVisual;
    [SerializeField] private Material enemyTracerMaterial;
    [SerializeField] private AudioClip[] infantryShotClips;
    [SerializeField] private AudioClip[] bulletWhizClips;
    [SerializeField] private AudioClip[] bulletHitClips;
    [SerializeField] private GroundStrikeTarget ownTarget;
    [SerializeField] private GroundStrikeTarget parentStructureTarget;

    [Header("Engagement Envelope")]
    [SerializeField] private float minForwardZ = 12f;
    [SerializeField] private float maxForwardZ = 92f;
    [SerializeField] private float maxLateralRange = 38f;
    [SerializeField] private float bulletSpeed = 66f;
    [SerializeField] private float shotInterval = 0.20f;

    private Vector3 baseLocalPos;
    private Quaternion baseLocalRot;
    private bool baseTransformCached;

    private Transform playerTransform;
    private PlayerHealthController playerHealth;
    private DifficultyManager difficultyManager;

    private float nextShotTimer;
    private int burstRemaining;
    private float flashTimer;
    private float knockdown01;
    private bool wasNeutralized;

    public void Configure(
        Transform upper,
        Transform muzzle,
        GameObject flashObj,
        Material tracerMat,
        GroundStrikeTarget selfTarget,
        GroundStrikeTarget structureTarget = null,
        AudioClip[] shotClips = null,
        AudioClip[] whizClips = null,
        AudioClip[] hitClips = null)
    {
        upperPivot = upper;
        muzzlePoint = muzzle;
        muzzleFlashVisual = flashObj;
        enemyTracerMaterial = tracerMat;
        ownTarget = selfTarget;
        parentStructureTarget = structureTarget;
        infantryShotClips = shotClips;
        bulletWhizClips = whizClips;
        bulletHitClips = hitClips;
    }

    private void Awake()
    {
        CacheBaseTransform();
        if (ownTarget == null) ownTarget = GetComponent<GroundStrikeTarget>();
        if (muzzleFlashVisual != null) muzzleFlashVisual.SetActive(false);
    }

    private void CacheBaseTransform()
    {
        if (baseTransformCached) return;
        baseLocalPos = transform.localPosition;
        baseLocalRot = transform.localRotation;
        baseTransformCached = true;
    }

    private void OnEnable()
    {
        CacheBaseTransform();
        ResetSentryPose();
    }

    private void ResetSentryPose()
    {
        wasNeutralized = false;
        knockdown01 = 0f;
        flashTimer = 0f;
        transform.localPosition = baseLocalPos;
        transform.localRotation = baseLocalRot;
        if (muzzleFlashVisual != null) muzzleFlashVisual.SetActive(false);
        burstRemaining = Random.Range(2, 4);
        nextShotTimer = Random.Range(0.45f, 1.35f);
    }

    private void EnsureReferences()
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
        if (difficultyManager == null)
            difficultyManager = FindFirstObjectByType<DifficultyManager>();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        bool neutralized = (ownTarget != null && ownTarget.IsSuppressed)
                        || (parentStructureTarget != null && parentStructureTarget.IsSuppressed);

        if (wasNeutralized && !neutralized)
        {
            ResetSentryPose();
        }

        if (neutralized)
        {
            wasNeutralized = true;
            if (muzzleFlashVisual != null && muzzleFlashVisual.activeSelf)
                muzzleFlashVisual.SetActive(false);

            if (knockdown01 < 1f)
            {
                knockdown01 = Mathf.Min(1f, knockdown01 + dt * 3.8f);
                float t = Mathf.SmoothStep(0f, 1f, knockdown01);
                transform.localRotation = baseLocalRot * Quaternion.Euler(-84f * t, 0f, 0f);
                transform.localPosition = baseLocalPos + new Vector3(0f, -0.18f * t, 0f);
            }
            return;
        }

        if (flashTimer > 0f)
        {
            flashTimer -= dt;
            if (flashTimer <= 0f && muzzleFlashVisual != null)
                muzzleFlashVisual.SetActive(false);
        }

        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
            return;

        EnsureReferences();
        if (playerTransform == null || playerHealth == null || playerHealth.IsDead)
            return;

        Vector3 myPos = transform.position;
        Vector3 pPos = playerTransform.position;
        float dz = myPos.z - pPos.z;
        float dx = Mathf.Abs(myPos.x - pPos.x);

        float engageMaxZ = difficultyManager != null ? difficultyManager.SentryEngagementRangeZ : maxForwardZ;
        if (dz < minForwardZ || dz > engageMaxZ || dx > maxLateralRange)
            return;

        // Rotate smoothly on ground plane to face the approaching Paramotor
        Vector3 flatDir = new Vector3(pPos.x - myPos.x, 0f, pPos.z - myPos.z);
        if (flatDir.sqrMagnitude > 0.25f)
        {
            Quaternion lookWorld = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookWorld, 1f - Mathf.Exp(-7f * dt));
        }

        nextShotTimer -= dt;
        if (nextShotTimer <= 0f)
        {
            FireAtPlayer();
            burstRemaining--;
            if (burstRemaining <= 0)
            {
                float minPause = difficultyManager != null ? difficultyManager.SentryPauseMin : 1.25f;
                float maxPause = difficultyManager != null ? difficultyManager.SentryPauseMax : 1.95f;
                int bMin = difficultyManager != null ? difficultyManager.SentryBurstMin : 2;
                int bMax = difficultyManager != null ? difficultyManager.SentryBurstMax : 4;
                burstRemaining = Random.Range(bMin, bMax + 1);
                nextShotTimer = Random.Range(minPause, maxPause);
            }
            else
            {
                DifficultyLevel lvl = difficultyManager != null ? difficultyManager.CurrentDifficulty : DifficultyLevel.Medium;
                nextShotTimer = lvl == DifficultyLevel.Hard ? 0.14f : (lvl == DifficultyLevel.Easy ? 0.28f : shotInterval);
            }
        }
    }

    private void FireAtPlayer()
    {
        Vector3 origin = muzzlePoint != null ? muzzlePoint.position : (transform.position + Vector3.up * 1.65f);
        Vector3 playerCenter = playerTransform.position + Vector3.up * 1.35f;

        // Scale ground sentry lethality during the MRAP escort strongly by Difficulty:
        // Easy: atmospheric support fire only while MRAP is active; Medium: ~55% live fire; Hard: 100% lethal accurate fire!
        float lethalChance = difficultyManager != null ? difficultyManager.SentryLethalChanceDuringBoss : 0.55f;
        bool supportOnly = EnemyMachineGunVehicle.IsBossEncounterActive
            && (lethalChance <= 0.01f || (lethalChance < 0.99f && Random.value > lethalChance));

        float spreadRadius = supportOnly
            ? 9.5f
            : (difficultyManager != null ? difficultyManager.SentrySpreadRadius : 1.45f);
        float roundSpeed = difficultyManager != null ? difficultyManager.SentryBulletSpeed : bulletSpeed;

        Vector3 offset = supportOnly
            ? new Vector3((Random.value > 0.5f ? 1f : -1f) * Random.Range(4.8f, spreadRadius), Random.Range(-2.5f, 4.5f), Random.Range(-3f, 5f))
            : new Vector3(Random.Range(-spreadRadius, spreadRadius), Random.Range(-spreadRadius * 0.55f, spreadRadius * 0.55f), 0f);
        Vector3 aimPoint = playerCenter + offset;

        if (muzzleFlashVisual != null)
        {
            muzzleFlashVisual.SetActive(true);
            muzzleFlashVisual.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            muzzleFlashVisual.transform.localScale = Vector3.one * Random.Range(0.9f, 1.3f);
            flashTimer = 0.065f;
        }

        float dmg = supportOnly ? 0f : playerHealth.GetDifficultyBulletDamage();
        EnemyTracerManager.RegisterSharedSfx(bulletWhizClips, bulletHitClips);
        EnemyTracerManager.PlaySpatialShotAt(origin, infantryShotClips, supportOnly ? 0.28f : 0.44f);
        EnemyTracerManager.FireRound(origin, aimPoint, roundSpeed, dmg, enemyTracerMaterial, playerTransform, playerHealth);
    }
}

/// <summary>
/// Scene-scoped zero-GC pool for crimson-orange enemy ground-to-air tracers AND 3D spatialized
/// infantry gunfire, supersonic bullet flyby whizzes, and metallic impact hits!
/// NEVER marked DontDestroyOnLoad so scene reloads always clear cleanly with zero orphaned tracers!
/// </summary>
public class EnemyTracerManager : MonoBehaviour
{
    private static EnemyTracerManager instance;

    private struct EnemyRound
    {
        public GameObject go;
        public Vector3 pos;
        public Vector3 vel;
        public float elapsed;
        public float maxLifetime;
        public float damage;
        public bool whizPlayed;
        public bool active;
    }

    private EnemyRound[] pool;
    private GameObject[] impactSparks;
    private float[] impactSparkTimers;
    private AudioSource[] spatialSfxPool;
    private int spatialSfxCursor;
    private AudioClip[] sharedWhizClips;
    private AudioClip[] sharedHitClips;
    private float lastWhizTime = -1f;
    private Transform playerTransform;
    private PlayerHealthController playerHealth;
    private Camera cachedMainCam;
    private Material cachedMat;

    public static void RegisterSharedSfx(AudioClip[] whizClips, AudioClip[] hitClips)
    {
        bool hasWhiz = whizClips != null && whizClips.Length > 0;
        bool hasHit = hitClips != null && hitClips.Length > 0;
        if (!hasWhiz && !hasHit) return;
        if (instance == null)
        {
            GameObject go = new GameObject("EnemyTracerPool");
            instance = go.AddComponent<EnemyTracerManager>();
            instance.Initialize(null);
        }
        if (hasWhiz && instance.sharedWhizClips == null)
            instance.sharedWhizClips = whizClips;
        if (hasHit && instance.sharedHitClips == null)
            instance.sharedHitClips = hitClips;
    }

    public static void PlaySpatialShotAt(Vector3 worldPos, AudioClip[] clips, float volume = 0.65f)
    {
        if (clips == null || clips.Length == 0 || AudioListener.pause || Time.timeScale <= 0.01f) return;
        if (instance == null)
        {
            GameObject go = new GameObject("EnemyTracerPool");
            instance = go.AddComponent<EnemyTracerManager>();
            instance.Initialize(null);
        }
        AudioClip clip = clips[Random.Range(0, clips.Length)];
        instance.PlaySpatial3D(worldPos, clip, volume, Random.Range(0.90f, 1.12f), minDist: 16f, maxDist: 135f);
    }

    public static void FireRound(
        Vector3 origin,
        Vector3 targetPos,
        float speed,
        float damage,
        Material mat,
        Transform player,
        PlayerHealthController health)
    {
        if (instance == null)
        {
            GameObject go = new GameObject("EnemyTracerPool");
            instance = go.AddComponent<EnemyTracerManager>();
            instance.Initialize(mat);
        }

        instance.playerTransform = player;
        instance.playerHealth = health;
        instance.SpawnInternal(origin, targetPos, speed, damage, mat);
    }

    private void OnEnable()
    {
        GameEvents.GameOver += ClearAll;
        GameEvents.LandingStarted += OnLandingStarted;
        GameEvents.MissionCompleted += ClearAll;
    }

    private void OnDisable()
    {
        GameEvents.GameOver -= ClearAll;
        GameEvents.LandingStarted -= OnLandingStarted;
        GameEvents.MissionCompleted -= ClearAll;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void OnLandingStarted(Transform _) => ClearAll();

    private void Initialize(Material mat)
    {
        cachedMat = mat;
        Mesh ribbonMesh = ParamotorGunnerSystem.GetOrCreateCrossedRibbonMesh();
        pool = new EnemyRound[24];

        for (int i = 0; i < pool.Length; i++)
        {
            GameObject obj = new GameObject($"EnemyTracer_{i}");
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = ribbonMesh;
            MeshRenderer mr = obj.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            obj.SetActive(false);
            pool[i] = new EnemyRound { go = obj, active = false };
        }

        // Small pooled bullet-impact spark starbursts on hits
        impactSparks = new GameObject[6];
        impactSparkTimers = new float[6];
        for (int i = 0; i < impactSparks.Length; i++)
        {
            GameObject sp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(sp.GetComponent<Collider>());
            sp.name = $"EnemyHitSpark_{i}";
            sp.transform.SetParent(transform, false);
            var smr = sp.GetComponent<MeshRenderer>();
            if (mat != null) smr.sharedMaterial = mat;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            smr.receiveShadows = false;
            sp.SetActive(false);
            impactSparks[i] = sp;
        }

        // Pooled 3D spatial AudioSources for infantry shots, supersonic bullet flyby whizzes & metallic hits
        spatialSfxPool = new AudioSource[6];
        for (int i = 0; i < spatialSfxPool.Length; i++)
        {
            GameObject aObj = new GameObject($"EnemySpatialSfx3D_{i}");
            aObj.transform.SetParent(transform, false);
            AudioSource src = aObj.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1.0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 14f;
            src.maxDistance = 135f;
            src.dopplerLevel = 0.25f;
            spatialSfxPool[i] = src;
        }
    }

    private void PlaySpatial3D(Vector3 pos, AudioClip clip, float volume, float pitch, float minDist, float maxDist)
    {
        if (clip == null || spatialSfxPool == null || spatialSfxPool.Length == 0 || AudioListener.pause || Time.timeScale <= 0.01f)
            return;
        AudioSource src = spatialSfxPool[spatialSfxCursor % spatialSfxPool.Length];
        spatialSfxCursor++;
        if (src == null) return;
        src.transform.position = pos;
        src.minDistance = minDist;
        src.maxDistance = maxDist;
        src.pitch = pitch;
        src.PlayOneShot(clip, volume);
    }

    private void ApplyMaterialToAllPools(Material mat)
    {
        if (mat == null) return;
        cachedMat = mat;
        if (pool != null)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i].go == null) continue;
                var mr = pool[i].go.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = mat;
            }
        }
        if (impactSparks != null)
        {
            for (int i = 0; i < impactSparks.Length; i++)
            {
                if (impactSparks[i] == null) continue;
                var smr = impactSparks[i].GetComponent<MeshRenderer>();
                if (smr != null) smr.sharedMaterial = mat;
            }
        }
    }

    private void SpawnInternal(Vector3 origin, Vector3 targetPos, float speed, float damage, Material mat)
    {
        if (pool == null) Initialize(mat);
        if (mat != null && cachedMat == null)
            ApplyMaterialToAllPools(mat);

        Vector3 delta = targetPos - origin;
        float dist = delta.magnitude;
        if (dist < 1f) return;
        Vector3 dir = delta / dist;

        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i].active) continue;

            pool[i].active = true;
            pool[i].pos = origin;
            pool[i].vel = dir * speed;
            pool[i].elapsed = 0f;
            pool[i].maxLifetime = Mathf.Clamp((dist + 18f) / Mathf.Max(15f, speed), 0.4f, 1.85f);
            pool[i].damage = damage;
            pool[i].whizPlayed = false;

            GameObject obj = pool[i].go;
            Material useMat = cachedMat != null ? cachedMat : mat;
            if (useMat != null)
            {
                var mr = obj.GetComponent<MeshRenderer>();
                if (mr != null && mr.sharedMaterial != useMat)
                    mr.sharedMaterial = useMat;
            }

            obj.transform.position = origin;
            obj.transform.rotation = Quaternion.LookRotation(dir);
            obj.transform.localScale = new Vector3(0.24f, 0.24f, 3.8f);
            obj.SetActive(true);
            break;
        }
    }

    private void ClearAll()
    {
        if (pool == null) return;
        for (int i = 0; i < pool.Length; i++)
        {
            pool[i].active = false;
            if (pool[i].go != null)
                pool[i].go.SetActive(false);
        }
        if (impactSparks != null)
        {
            for (int i = 0; i < impactSparks.Length; i++)
            {
                impactSparkTimers[i] = 0f;
                if (impactSparks[i] != null) impactSparks[i].SetActive(false);
            }
        }
    }

    private void SpawnImpactSpark(Vector3 pos)
    {
        if (impactSparks == null) return;
        if (cachedMainCam == null) cachedMainCam = Camera.main;
        for (int i = 0; i < impactSparks.Length; i++)
        {
            if (impactSparkTimers[i] > 0f) continue;
            impactSparkTimers[i] = 0.14f;
            GameObject sp = impactSparks[i];
            sp.transform.position = pos;
            if (cachedMainCam != null) sp.transform.rotation = cachedMainCam.transform.rotation * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            sp.transform.localScale = Vector3.one * Random.Range(0.95f, 1.45f);
            sp.SetActive(true);
            break;
        }
    }

    private void Update()
    {
        if (pool == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (impactSparks != null)
        {
            for (int i = 0; i < impactSparks.Length; i++)
            {
                if (impactSparkTimers[i] <= 0f) continue;
                impactSparkTimers[i] -= dt;
                if (impactSparkTimers[i] <= 0f && impactSparks[i] != null)
                    impactSparks[i].SetActive(false);
            }
        }

        bool canHitPlayer = GameManager.Instance != null
            && GameManager.Instance.State == GameState.Playing
            && playerTransform != null
            && playerHealth != null
            && !playerHealth.IsDead;

        Vector3 pCenter = canHitPlayer ? (playerTransform.position + Vector3.up * 1.35f) : Vector3.zero;
        const float hitRadiusSqr = 1.28f * 1.28f;
        const float whizRadiusSqr = 6.2f * 6.2f;

        for (int i = 0; i < pool.Length; i++)
        {
            if (!pool[i].active) continue;

            pool[i].elapsed += dt;
            if (pool[i].elapsed >= pool[i].maxLifetime)
            {
                pool[i].active = false;
                pool[i].go.SetActive(false);
                continue;
            }

            Vector3 prev = pool[i].pos;
            Vector3 next = prev + pool[i].vel * dt;
            pool[i].pos = next;
            pool[i].go.transform.position = next;

            // Segment-to-point proximity check so fast bullets never tunnel & trigger 3D flyby whizzes or metallic hits!
            if (canHitPlayer)
            {
                Vector3 seg = next - prev;
                float segLenSqr = seg.sqrMagnitude;
                float t = segLenSqr > 0.0001f ? Mathf.Clamp01(Vector3.Dot(pCenter - prev, seg) / segLenSqr) : 0f;
                Vector3 closest = prev + seg * t;
                float distSqr = (pCenter - closest).sqrMagnitude;

                if (pool[i].damage > 0.01f && distSqr <= hitRadiusSqr)
                {
                    if (playerHealth.TakeBulletDamage(pool[i].damage))
                    {
                        SpawnImpactSpark(closest);
                        if (sharedHitClips != null && sharedHitClips.Length > 0)
                            PlaySpatial3D(closest, sharedHitClips[Random.Range(0, sharedHitClips.Length)], 0.85f, Random.Range(0.92f, 1.15f), 4f, 35f);
                    }
                    pool[i].active = false;
                    pool[i].go.SetActive(false);
                }
                else if (!pool[i].whizPlayed && distSqr <= whizRadiusSqr && next.z <= pCenter.z + 2.0f)
                {
                    pool[i].whizPlayed = true;
                    if (sharedWhizClips != null && sharedWhizClips.Length > 0 && Time.time - lastWhizTime >= 0.18f)
                    {
                        lastWhizTime = Time.time;
                        PlaySpatial3D(closest, sharedWhizClips[Random.Range(0, sharedWhizClips.Length)], 0.62f, Random.Range(1.22f, 1.62f), 3.5f, 28f);
                    }
                }
            }
        }
    }
}
