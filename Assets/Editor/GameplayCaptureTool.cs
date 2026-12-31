using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only deterministic 30 FPS Play Mode gameplay preview recorder.
/// Triggered explicitly via MenuItem or -executeMethod GameplayCaptureTool.StartCapture;
/// zero impact on normal play or WebGL builds.
/// </summary>
[InitializeOnLoad]
public static class GameplayCaptureTool
{
    private const string ActiveKey = "Paramotor_CaptureActive";
    private const string ExitKey = "Paramotor_CaptureExit";
    private const string ScenePath = "Assets/Scenes/ParamotorGame.unity";
    private const string FramesDir = @"C:\Users\Nima\.gemini\antigravity\brain\d1256f6e-75c1-41b8-abb4-f7fcd3e9d219\scratch\gameplay_frames";

    private static bool spawnedThisSession;

    static GameplayCaptureTool()
    {
        EditorApplication.update += OnEditorUpdate;
    }

    [MenuItem("Paramotor/Capture 5s Gameplay Preview")]
    public static void StartCapture()
    {
        if (Directory.Exists(FramesDir))
            Directory.Delete(FramesDir, true);
        Directory.CreateDirectory(FramesDir);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorPrefs.SetBool(ActiveKey, true);
        EditorPrefs.SetBool(ExitKey, false);
        spawnedThisSession = false;

        Debug.Log("[GameplayCaptureTool] Entering Play Mode to record 5.2s gameplay clip...");
        EditorApplication.EnterPlaymode();
    }

    private static void OnEditorUpdate()
    {
        if (EditorApplication.isPlaying && !spawnedThisSession && EditorPrefs.GetBool(ActiveKey, false))
        {
            spawnedThisSession = true;
            EditorPrefs.DeleteKey(ActiveKey);

            GameObject go = new GameObject("__GameplayDemoRecorder");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<DemoRecorderRunner>().Begin(FramesDir);
        }
        else if (!EditorApplication.isPlaying && EditorPrefs.GetBool(ExitKey, false))
        {
            EditorPrefs.DeleteKey(ExitKey);
            Debug.Log("[GameplayCaptureTool] Exited Play Mode cleanly. Exiting Unity batchmode.");
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }
    }

    internal static void FinishAndExit()
    {
        EditorPrefs.SetBool(ExitKey, true);
        EditorApplication.ExitPlaymode();
    }
}

[DefaultExecutionOrder(500)]
public class DemoRecorderRunner : MonoBehaviour
{
    private const int Width = 1280;
    private const int Height = 720;
    private const int Fps = 30;
    private const int TotalFrames = 156; // 5.2 seconds @ 30fps

    private string outputDir;
    private int frameIndex;
    private bool started;
    private bool clickTriggered;
    private bool chunkBoosted;

    private RenderTexture rt;
    private Texture2D readTex;
    private Canvas uiCanvas;
    private ParamotorController paramotor;
    private ParamotorUIController uiCtrl;

    public void Begin(string framesFolder)
    {
        outputDir = framesFolder;
        frameIndex = 0;
        Time.captureFramerate = Fps;

        rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        readTex = new Texture2D(Width, Height, TextureFormat.RGB24, false);

        uiCanvas = FindFirstObjectByType<Canvas>();
        paramotor = FindFirstObjectByType<ParamotorController>();
        uiCtrl = FindFirstObjectByType<ParamotorUIController>();

        // Disable webcam auto-init inside headless batchmode capture
        var vision = FindFirstObjectByType<DroneVision.DroneVisionInput>();
        if (vision != null)
            vision.enabled = false;

        started = true;
        Debug.Log($"[DemoRecorderRunner] Recording {TotalFrames} frames @ {Fps} FPS to {outputDir}");
    }

    private void Update()
    {
        if (!started)
            return;

        float t = frameIndex / (float)Fps;

        // Populate chunk 1 slightly richer for the 5-second demo reel so coins, bomb balloons & Patriot SAM appear early!
        if (!chunkBoosted && frameIndex >= 2)
        {
            chunkBoosted = true;
            var chunks = FindObjectsByType<WorldChunk>(FindObjectsSortMode.None);
            var diff = FindFirstObjectByType<DifficultyManager>();
            foreach (var wc in chunks)
            {
                if (wc.transform.position.z > 40f && wc.transform.position.z < 90f)
                {
                    var cc = wc.GetComponentInChildren<ChunkContent>(true);
                    if (cc != null) cc.ApplyDifficulty(8, 2, true, false);
                    var ad = wc.GetComponentInChildren<AirDefenseController>(true);
                    if (ad != null)
                    {
                        ad.gameObject.SetActive(true);
                        ad.ResetDefense();
                    }
                }
            }
        }

        // At t = 0.35s, click Start so viewer sees Start Menu -> smooth camera sweep -> Chase Gameplay!
        if (!clickTriggered && t >= 0.35f)
        {
            clickTriggered = true;
            if (uiCtrl != null)
                uiCtrl.OnStartClicked();
        }

        // During active flight, drive realistic steering wheel maneuvers (weave to collect coins & dodge obstacles + pulse gas!)
        if (paramotor != null && GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
        {
            float flightT = Mathf.Max(0f, t - 1.75f);
            float steer = ComputeDemoSteer(flightT);
            float throttle = Mathf.Clamp01(0.45f + 0.55f * Mathf.Sin(flightT * 1.45f));
            paramotor.SetExternalHorizontalInput(steer);
            paramotor.SetExternalThrottleInput(throttle);
        }
    }

    private float ComputeDemoSteer(float flightT)
    {
        Vector3 p = paramotor.transform.position;

        // 1. Dodge any bomb balloon or incoming SAM missile directly ahead within 38m with generous safety margin!
        var obstacles = FindObjectsByType<Obstacle>(FindObjectsSortMode.None);
        float dangerPush = 0f;
        foreach (var obs in obstacles)
        {
            if (!obs.gameObject.activeInHierarchy) continue;
            float dz = obs.transform.position.z - p.z;
            if (dz > -2.5f && dz < 38f)
            {
                float dx = obs.transform.position.x - p.x;
                if (Mathf.Abs(dx) < 6.0f)
                {
                    float away = (dx >= 0f) ? -1f : 1f;
                    if (Mathf.Abs(p.x) > 4.8f) away = -Mathf.Sign(p.x);
                    dangerPush += away * (2.6f * (1f - dz / 42f));
                }
            }
        }
        var missiles = FindObjectsByType<Missile>(FindObjectsSortMode.None);
        foreach (var mis in missiles)
        {
            if (!mis.gameObject.activeInHierarchy) continue;
            float dist = Vector3.Distance(mis.transform.position, p);
            if (dist < 28f)
            {
                float dx = mis.transform.position.x - p.x;
                float away = (dx >= 0f) ? -1f : 1f;
                if (Mathf.Abs(p.x) > 5.5f) away = -Mathf.Sign(p.x);
                dangerPush += away * 1.4f;
            }
        }
        if (Mathf.Abs(dangerPush) > 0.12f)
            return Mathf.Clamp(dangerPush, -1f, 1f);

        // 2. Steer toward nearest safe upcoming golden coin!
        var coins = FindObjectsByType<Coin>(FindObjectsSortMode.None);
        Coin bestCoin = null;
        float bestZ = float.MaxValue;
        foreach (var c in coins)
        {
            if (!c.gameObject.activeInHierarchy) continue;
            float dz = c.transform.position.z - p.z;
            if (dz > 2.0f && dz < 34f && dz < bestZ)
            {
                bestZ = dz;
                bestCoin = c;
            }
        }
        if (bestCoin != null)
        {
            float dx = bestCoin.transform.position.x - p.x;
            if (Mathf.Abs(dx) > 0.35f)
                return Mathf.Clamp(dx * 0.40f, -0.92f, 0.92f);
        }

        // 3. Smooth scenic S-curve bank so the viewer clearly sees banking + rotating steering wheel
        return Mathf.Sin(flightT * 2.1f) * 0.80f;
    }

    private void LateUpdate()
    {
        if (!started)
            return;

        Camera cam = Camera.main;
        if (cam != null)
        {
            if (uiCanvas != null && uiCanvas.renderMode != RenderMode.ScreenSpaceCamera)
            {
                uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                uiCanvas.worldCamera = cam;
                uiCanvas.planeDistance = 1.5f;
            }
            Canvas.ForceUpdateCanvases();

            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            readTex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            readTex.Apply();

            string path = Path.Combine(outputDir, $"frame_{frameIndex:0000}.png");
            File.WriteAllBytes(path, readTex.EncodeToPNG());

            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
        }

        frameIndex++;
        if (frameIndex >= TotalFrames)
        {
            started = false;
            Time.captureFramerate = 0;
            if (rt != null) { rt.Release(); Destroy(rt); }
            if (readTex != null) Destroy(readTex);
            Debug.Log($"[DemoRecorderRunner] Finished capturing {frameIndex} frames!");
            GameplayCaptureTool.FinishAndExit();
        }
    }
}
