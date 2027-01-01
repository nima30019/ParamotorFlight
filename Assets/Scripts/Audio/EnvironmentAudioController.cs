using UnityEngine;

/// <summary>
/// Layered Realistic Outdoor Steppe & Flight Environment Audio:
/// - Warm open-plain desert wind bed (always alive on ground & in flight)
/// - Dynamic high-altitude airflow wind rush scaling smoothly with airspeed, climb/dive & bank angle
/// - Subtle distant 3D spatialized horizon battlefield echoes (left/right horizon stereo depth!)
/// </summary>
public class EnvironmentAudioController : MonoBehaviour
{
    [Header("Ambient Loops")]
    [SerializeField] private AudioClip steppeWindLoop;
    [SerializeField] private AudioClip flightAirflowLoop;
    [SerializeField] private AudioClip distantCombatClip;
    [SerializeField] private AudioClip distantWarBedLoop;

    [Header("Mix Levels")]
    [SerializeField] private float groundWindVolume = 0.14f;
    [SerializeField] private float flightWindVolume = 0.11f;
    [SerializeField] private float maxAirflowVolume = 0.24f;
    [SerializeField] private float distantWarBedVolume = 0.09f;
    [SerializeField] private float distantBurstMinInterval = 4.2f;
    [SerializeField] private float distantBurstMaxInterval = 8.5f;

    [Header("References")]
    [SerializeField] private WorldMovementManager worldMovement;
    [SerializeField] private ParamotorController paramotor;

    private AudioSource windSource;
    private AudioSource airflowSource;
    private AudioSource warBedSource;
    private AudioSource distantSpatialEchoSource;
    private Camera cachedMainCam;
    private float nextDistantEchoTimer;

    public void Configure(
        AudioClip windClip,
        AudioClip airflowClip,
        AudioClip distantClip,
        AudioClip warBedClip,
        WorldMovementManager wm,
        ParamotorController pc)
    {
        steppeWindLoop = windClip;
        flightAirflowLoop = airflowClip;
        distantCombatClip = distantClip;
        distantWarBedLoop = warBedClip;
        worldMovement = wm;
        paramotor = pc;
    }

    private void Awake()
    {
        if (worldMovement == null) worldMovement = FindFirstObjectByType<WorldMovementManager>();
        if (paramotor == null) paramotor = FindFirstObjectByType<ParamotorController>();

        windSource = CreateLoopSource("SteppeWindLoop", steppeWindLoop, groundWindVolume);
        airflowSource = CreateLoopSource("FlightAirflowLoop", flightAirflowLoop, 0f);
        warBedSource = CreateLoopSource("DistantBattleBed", distantWarBedLoop, 0f);

        GameObject echoObj = new GameObject("DistantHorizonAudio3D");
        echoObj.transform.SetParent(transform, false);
        distantSpatialEchoSource = echoObj.AddComponent<AudioSource>();
        distantSpatialEchoSource.playOnAwake = false;
        distantSpatialEchoSource.loop = false;
        distantSpatialEchoSource.spatialBlend = 1.0f;
        distantSpatialEchoSource.rolloffMode = AudioRolloffMode.Logarithmic;
        distantSpatialEchoSource.minDistance = 24f;
        distantSpatialEchoSource.maxDistance = 180f;
        distantSpatialEchoSource.dopplerLevel = 0.1f;

        nextDistantEchoTimer = Random.Range(3.5f, 6.5f);
    }

    private AudioSource CreateLoopSource(string childName, AudioClip clip, float initialVol)
    {
        GameObject child = new GameObject(childName);
        child.transform.SetParent(transform, false);
        AudioSource src = child.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0f; // Diffuse enveloping outdoor atmosphere
        src.volume = initialVol;
        if (clip != null) src.Play();
        return src;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        bool pausedOrMuted = Time.timeScale <= 0.01f || AudioListener.pause;
        GameState st = GameManager.Instance != null ? GameManager.Instance.State : GameState.Waiting;
        bool airborne = st == GameState.Playing || st == GameState.TakingOff || (st == GameState.Landing && (paramotor == null || !paramotor.IsOnGround));

        float speedRatio = worldMovement != null ? Mathf.Clamp01(worldMovement.WorldSpeed / 24f) : 0f;
        float steerMag = paramotor != null ? Mathf.Abs(paramotor.CurrentSteerNormalized) : 0f;
        float verticalMag = paramotor != null ? Mathf.Abs(paramotor.Input.y) : 0f;

        // 1. Warm outdoor steppe breeze
        if (windSource != null)
        {
            float targetWind = pausedOrMuted ? 0f : (airborne ? flightWindVolume : groundWindVolume);
            windSource.volume = Mathf.Lerp(windSource.volume, targetWind, 1f - Mathf.Exp(-3.5f * dt));
            windSource.pitch = Mathf.Lerp(windSource.pitch, 0.96f + Mathf.Sin(Time.time * 0.45f) * 0.05f, 2f * dt);
        }

        // 2. Dynamic flight airflow rushing over helmet & canopy (scales with speed, banking & diving!)
        if (airflowSource != null)
        {
            float dynamicAir = airborne
                ? maxAirflowVolume * (0.38f + speedRatio * 0.48f + steerMag * 0.14f + verticalMag * 0.12f)
                : 0f;
            airflowSource.volume = Mathf.Lerp(airflowSource.volume, pausedOrMuted ? 0f : dynamicAir, 1f - Mathf.Exp(-4.5f * dt));
            float targetPitch = 0.85f + speedRatio * 0.34f + verticalMag * 0.10f + steerMag * 0.06f;
            airflowSource.pitch = Mathf.Lerp(airflowSource.pitch, targetPitch, 1f - Mathf.Exp(-4f * dt));
        }

        // 3. Subtle distant steppe combat atmosphere bed (fades out cleanly on Start, Landing & Victory!)
        if (warBedSource != null)
        {
            float targetWar = (!pausedOrMuted && st == GameState.Playing) ? distantWarBedVolume : 0f;
            warBedSource.volume = Mathf.Lerp(warBedSource.volume, targetWar, 1f - Mathf.Exp(-2.2f * dt));
        }

        // 4. Periodic 3D spatialized far-horizon gunfire echoes (left/right stereo depth across the plain!)
        if (!pausedOrMuted && st == GameState.Playing && distantSpatialEchoSource != null && distantCombatClip != null)
        {
            nextDistantEchoTimer -= dt;
            if (nextDistantEchoTimer <= 0f)
            {
                nextDistantEchoTimer = Random.Range(distantBurstMinInterval, distantBurstMaxInterval);
                if (cachedMainCam == null) cachedMainCam = Camera.main;
                Vector3 center = cachedMainCam != null ? cachedMainCam.transform.position : Vector3.zero;
                float side = Random.value > 0.5f ? 1f : -1f;
                Vector3 echoPos = center + new Vector3(side * Random.Range(42f, 88f), -Random.Range(4f, 12f), Random.Range(35f, 80f));
                distantSpatialEchoSource.transform.position = echoPos;
                distantSpatialEchoSource.pitch = Random.Range(0.84f, 1.08f);
                distantSpatialEchoSource.PlayOneShot(distantCombatClip, Random.Range(0.32f, 0.52f));
            }
        }
    }
}
