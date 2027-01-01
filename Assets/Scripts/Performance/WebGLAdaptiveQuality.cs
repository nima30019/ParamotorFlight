using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// WebGL Performance & Adaptive Quality Guardian:
/// - Eliminates post-process / FXAA / depth / opaque copy passes on WebGL right from frame 1
/// - Scales renderScale and shadow distance proactively so FPS stays locked smooth even alongside MediaPipe CV!
/// </summary>
public class WebGLAdaptiveQuality : MonoBehaviour
{
    private const float SlowFrameMs = 24f;
    private const float FastFrameMs = 17.5f;
    private const float SlowForSeconds = 2.5f;
    private const float FastForSeconds = 5.0f;
    private const float WarmUpSeconds = 2.5f;
    private const float SettleSeconds = 2.0f;
    private const int MaxLevel = 3;

    public static int Level { get; private set; }

    private UniversalRenderPipelineAsset urp;
    private float authoredShadowDistance = 60f;
    private float averageMs;
    private float slowFor;
    private float fastFor;
    private float waitFor = WarmUpSeconds;
    private Camera appliedCamera;
    private float camCheckTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        var go = new GameObject(nameof(WebGLAdaptiveQuality));
        DontDestroyOnLoad(go);
        go.AddComponent<WebGLAdaptiveQuality>();
#endif
    }

    private void Start()
    {
        Application.targetFrameRate = -1;
        QualitySettings.vSyncCount = 0;
        urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null)
            authoredShadowDistance = Mathf.Clamp(urp.shadowDistance, 32f, 64f);

        SetLevel(Application.isMobilePlatform ? 1 : 0);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        camCheckTimer += dt;
        if (camCheckTimer > 0.75f || appliedCamera == null)
        {
            camCheckTimer = 0f;
            Camera cam = Camera.main;
            if (cam != null && cam != appliedCamera)
                ApplyCamera(cam);
        }

        if (dt > 0.25f) return;
        float ms = dt * 1000f;
        averageMs = averageMs <= 0f ? ms : averageMs + (ms - averageMs) * 0.08f;

        if (waitFor > 0f)
        {
            waitFor -= dt;
            return;
        }

        if (averageMs > SlowFrameMs && Level < MaxLevel)
        {
            fastFor = 0f;
            slowFor += dt;
            if (slowFor >= SlowForSeconds) SetLevel(Level + 1);
        }
        else if (averageMs < FastFrameMs && Level > (Application.isMobilePlatform ? 1 : 0))
        {
            slowFor = 0f;
            fastFor += dt;
            if (fastFor >= FastForSeconds) SetLevel(Level - 1);
        }
        else
        {
            slowFor = 0f;
            fastFor = 0f;
        }
    }

    private void SetLevel(int level)
    {
        Level = Mathf.Clamp(level, 0, MaxLevel);
        slowFor = 0f;
        fastFor = 0f;
        waitFor = SettleSeconds;

        if (urp != null)
        {
            urp.renderScale = Level switch
            {
                0 => 0.90f,
                1 => 0.82f,
                2 => 0.75f,
                _ => 0.68f
            };
            urp.shadowDistance = Level switch
            {
                0 => authoredShadowDistance,
                1 => Mathf.Min(authoredShadowDistance, 40f),
                2 => Mathf.Min(authoredShadowDistance, 22f),
                _ => 0f
            };
        }

        appliedCamera = null;
    }

    private void ApplyCamera(Camera cam)
    {
        appliedCamera = cam;
        if (cam == null) return;
        if (cam.farClipPlane > 440f)
            cam.farClipPlane = 440f;
        var data = cam.GetUniversalAdditionalCameraData();
        if (data == null) return;

        data.requiresColorOption = CameraOverrideOption.Off;
        data.requiresDepthOption = CameraOverrideOption.Off;
        data.antialiasing = AntialiasingMode.None;
        data.renderPostProcessing = (Level == 0);
        data.renderShadows = (Level < 3);
    }
}
