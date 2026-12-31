using UnityEngine;

/// <summary>
/// Atmospheric War-Zone Combat Ambience (zero runtime GC, 100% WebGL-friendly):
/// - Spawns authentic multi-puff camera-facing volumetric anti-aircraft FLAK explosions (fiery flash + ragged expanding black smoke clouds!)
/// - Fires rapid 3-round bursts of glowing red enemy anti-air tracers shooting skyward from flanking urban rooftops
/// - Plays subtle looping distant artillery & battlefield wind audio bed (respecting mute/pause)
/// </summary>
public class WarZoneAmbience : MonoBehaviour
{
    [SerializeField] private Transform playerRef;
    [SerializeField] private Material flakFlashMat;
    [SerializeField] private Material flakSmokeMat;
    [SerializeField] private Material enemyTracerMat;
    [SerializeField] private AudioClip ambienceLoopClip;

    [Header("Cadence")]
    [SerializeField] private float minFlakInterval = 0.72f;
    [SerializeField] private float maxFlakInterval = 1.65f;
    [SerializeField] private float minAaInterval = 0.90f;
    [SerializeField] private float maxAaInterval = 2.10f;

    private struct FlakBurst
    {
        public GameObject root;
        public GameObject flashQuad;
        public GameObject[] smokeQuads;
        public float[] smokeAngles;
        public float elapsed;
        public float duration;
        public float maxScale;
        public bool active;
    }

    private struct SkyTracer
    {
        public GameObject go;
        public Vector3 start;
        public Vector3 end;
        public float elapsed;
        public float duration;
        public bool active;
    }

    private FlakBurst[] flaks;
    private SkyTracer[] aaTracers;
    private WorldMovementManager worldMovement;
    private AudioSource ambienceAudio;
    private float nextFlakTime;
    private float nextAaTime;

    // Rapid 3-round AA burst state
    private int pendingAaBurstRounds;
    private float aaBurstRoundTimer;
    private Vector3 burstOrigin;
    private Vector3 burstTarget;

    public void Configure(Transform player, Material flashMat, Material smokeMat, Material aaTracerMat, AudioClip loopAudio = null)
    {
        playerRef = player;
        flakFlashMat = flashMat;
        flakSmokeMat = smokeMat;
        enemyTracerMat = aaTracerMat;
        ambienceLoopClip = loopAudio;
    }

    private void Awake()
    {
        worldMovement = GetComponent<WorldMovementManager>() ?? FindFirstObjectByType<WorldMovementManager>();
        GameObject root = new GameObject("WarZoneAmbiencePool");
        DontDestroyOnLoad(root);

        // Build 8 authentic multi-puff volumetric Flak explosion clusters (1 fiery core quad + 3 ragged overlapping smoke puff quads!)
        flaks = new FlakBurst[8];
        Vector3[] puffOffsets = {
            new Vector3(0.0f, 0.0f, 0.0f),
            new Vector3(0.55f, 0.32f, -0.15f),
            new Vector3(-0.52f, -0.24f, 0.15f),
        };
        for (int i = 0; i < flaks.Length; i++)
        {
            GameObject cluster = new GameObject($"FlakCluster_{i}");
            cluster.transform.SetParent(root.transform, false);

            GameObject fl = CreateBillboardQuad("Flash", cluster.transform, flakFlashMat);
            GameObject[] puffs = new GameObject[3];
            float[] angs = new float[3];
            for (int k = 0; k < puffs.Length; k++)
            {
                puffs[k] = CreateBillboardQuad($"SmokePuff_{k}", cluster.transform, flakSmokeMat);
                puffs[k].transform.localPosition = puffOffsets[k];
                angs[k] = Random.Range(0f, 360f);
            }
            cluster.SetActive(false);

            flaks[i] = new FlakBurst
            {
                root = cluster,
                flashQuad = fl,
                smokeQuads = puffs,
                smokeAngles = angs,
                active = false
            };
        }

        // Pool of 12 sleek crossed-ribbon red-white ground-to-sky enemy anti-aircraft tracer streaks (no blocky cubes!)
        Mesh aaRibbon = ParamotorGunnerSystem.GetOrCreateCrossedRibbonMesh();
        aaTracers = new SkyTracer[12];
        for (int i = 0; i < aaTracers.Length; i++)
        {
            GameObject tr = new GameObject($"EnemyAATracer_{i}");
            tr.transform.SetParent(root.transform, false);
            tr.AddComponent<MeshFilter>().sharedMesh = aaRibbon;
            tr.transform.localScale = new Vector3(0.26f, 0.26f, 7.6f);
            var tmr = tr.AddComponent<MeshRenderer>();
            if (enemyTracerMat != null) tmr.sharedMaterial = enemyTracerMat;
            tmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tmr.receiveShadows = false;
            tr.SetActive(false);
            aaTracers[i] = new SkyTracer { go = tr, active = false };
        }

        if (ambienceLoopClip != null)
        {
            ambienceAudio = gameObject.AddComponent<AudioSource>();
            ambienceAudio.clip = ambienceLoopClip;
            ambienceAudio.loop = true;
            ambienceAudio.playOnAwake = true;
            ambienceAudio.spatialBlend = 0f;
            ambienceAudio.volume = 0.22f;
            ambienceAudio.Play();
        }

        nextFlakTime = 0.35f;
        nextAaTime = 0.45f;
    }

    private static GameObject CreateBillboardQuad(string name, Transform parent, Material mat)
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(q.GetComponent<Collider>());
        q.name = name;
        q.transform.SetParent(parent, false);
        var mr = q.GetComponent<MeshRenderer>();
        if (mat != null) mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return q;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (playerRef == null && Camera.main != null)
            playerRef = Camera.main.transform;
        if (playerRef == null) return;

        Camera cam = Camera.main;
        Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;

        nextFlakTime -= dt;
        if (nextFlakTime <= 0f)
        {
            SpawnFlakBurst();
            nextFlakTime = Random.Range(minFlakInterval, maxFlakInterval);
        }

        // Trigger rapid 3-round rooftop AA tracer bursts!
        if (pendingAaBurstRounds > 0)
        {
            aaBurstRoundTimer -= dt;
            if (aaBurstRoundTimer <= 0f)
            {
                FireSingleAaTracer(burstOrigin, burstTarget + new Vector3(Random.Range(-3f, 3f), Random.Range(-3f, 3f), Random.Range(-3f, 3f)));
                pendingAaBurstRounds--;
                aaBurstRoundTimer = 0.11f;
            }
        }
        else
        {
            nextAaTime -= dt;
            if (nextAaTime <= 0f)
            {
                StartAaTracerBurst();
                nextAaTime = Random.Range(minAaInterval, maxAaInterval);
            }
        }

        float scrollSpeed = (worldMovement != null && worldMovement.IsMovementEnabled)
            ? worldMovement.WorldSpeed : 4f;

        for (int i = 0; i < flaks.Length; i++)
        {
            if (!flaks[i].active) continue;
            flaks[i].elapsed += dt;
            float t = flaks[i].elapsed / flaks[i].duration;
            if (t >= 1f)
            {
                flaks[i].active = false;
                flaks[i].root.SetActive(false);
                continue;
            }

            Vector3 drift = new Vector3(0.45f * dt, 1.8f * dt, -scrollSpeed * dt);
            flaks[i].root.transform.position += drift;
            flaks[i].root.transform.rotation = camRot;

            // Sharp fiery flak detonation flash pops in first 18% of burst
            if (t < 0.18f)
            {
                float fs = Mathf.Sin((t / 0.18f) * Mathf.PI) * flaks[i].maxScale * 1.05f;
                flaks[i].flashQuad.SetActive(true);
                flaks[i].flashQuad.transform.localScale = Vector3.one * Mathf.Max(0.4f, fs);
                flaks[i].flashQuad.transform.localRotation = Quaternion.Euler(0f, 0f, flaks[i].smokeAngles[0] + t * 180f);
            }
            else if (flaks[i].flashQuad.activeSelf)
            {
                flaks[i].flashQuad.SetActive(false);
            }

            // 3 ragged overlapping volumetric black smoke puffs blossom & expand naturally!
            float puffScale = Mathf.Lerp(0.55f, 1.38f, Mathf.Sqrt(t)) * flaks[i].maxScale * (1f - Mathf.Pow(t, 3.2f) * 0.60f);
            for (int k = 0; k < flaks[i].smokeQuads.Length; k++)
            {
                float kMult = (k == 0) ? 1.0f : (k == 1 ? 0.78f : 0.72f);
                flaks[i].smokeQuads[k].transform.localScale = Vector3.one * Mathf.Max(0.5f, puffScale * kMult);
                flaks[i].smokeQuads[k].transform.localRotation = Quaternion.Euler(0f, 0f, flaks[i].smokeAngles[k] + t * (k == 1 ? 26f : -22f));
            }
        }

        for (int i = 0; i < aaTracers.Length; i++)
        {
            if (!aaTracers[i].active) continue;
            aaTracers[i].elapsed += dt;
            float t = aaTracers[i].elapsed / aaTracers[i].duration;
            if (t >= 1f)
            {
                aaTracers[i].active = false;
                aaTracers[i].go.SetActive(false);
            }
            else
            {
                aaTracers[i].go.transform.position = Vector3.Lerp(aaTracers[i].start, aaTracers[i].end, t);
            }
        }
    }

    private void SpawnFlakBurst()
    {
        for (int i = 0; i < flaks.Length; i++)
        {
            if (flaks[i].active) continue;
            float side = Random.value > 0.5f ? 1f : -1f;
            Vector3 p = new Vector3(
                side * Random.Range(12f, 44f),
                Random.Range(18f, 36f),
                playerRef.position.z + Random.Range(55f, 150f));

            flaks[i].active = true;
            flaks[i].elapsed = 0f;
            flaks[i].duration = Random.Range(1.6f, 2.7f);
            flaks[i].maxScale = Random.Range(4.2f, 7.6f);
            flaks[i].root.transform.position = p;
            flaks[i].flashQuad.SetActive(true);
            flaks[i].root.SetActive(true);
            break;
        }
    }

    private void StartAaTracerBurst()
    {
        float side = Random.value > 0.5f ? 1f : -1f;
        burstOrigin = new Vector3(
            side * Random.Range(19f, 34f),
            Random.Range(11f, 16f), // Fires right off urban rooftops / compound watchtowers!
            playerRef.position.z + Random.Range(60f, 140f));
        burstTarget = burstOrigin + new Vector3(-side * Random.Range(18f, 42f), Random.Range(42f, 70f), -Random.Range(12f, 32f));
        pendingAaBurstRounds = Random.Range(3, 5);
        aaBurstRoundTimer = 0f;
    }

    private void FireSingleAaTracer(Vector3 start, Vector3 end)
    {
        for (int i = 0; i < aaTracers.Length; i++)
        {
            if (aaTracers[i].active) continue;
            aaTracers[i].active = true;
            aaTracers[i].start = start;
            aaTracers[i].end = end;
            aaTracers[i].elapsed = 0f;
            aaTracers[i].duration = Random.Range(0.45f, 0.78f);
            aaTracers[i].go.transform.position = start;
            aaTracers[i].go.transform.rotation = Quaternion.LookRotation((end - start).normalized);
            aaTracers[i].go.SetActive(true);
            break;
        }
    }
}
