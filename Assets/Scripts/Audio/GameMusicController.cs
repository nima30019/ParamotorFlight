using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Dual-channel WebGL & Editor-safe Music Controller with smooth unscaled crossfading:
/// - Home / Start Menu, Landing & Victory: golden-hour steppe briefing theme (Home_Menu_Theme)
/// - Takeoff & Active Flight: energetic cinematic tactical action soundtrack (Gameplay_Action_Theme)
/// - Explicitly ensures AudioClip.LoadAudioData(), never glitches via Pause/Play, ducks smoothly during Pause,
///   and safely unlocks WebGL browser autoplay on the first user gesture!
/// </summary>
public class GameMusicController : MonoBehaviour
{
    [Header("Music Tracks")]
    [SerializeField] private AudioClip homeMenuMusic;
    [SerializeField] private AudioClip gameplayActionMusic;

    [Header("Mix Levels")]
    [SerializeField] private float homeVolume = 0.62f;
    [SerializeField] private float gameplayVolume = 0.52f;
    [SerializeField] private float pausedVolumeScale = 0.35f;
    [SerializeField] private float crossfadeSpeed = 2.0f;

    private AudioSource homeSource;
    private AudioSource gameplaySource;
    private static bool unlockedByGesture;

    public void Configure(AudioClip homeClip, AudioClip gameplayClip)
    {
        homeMenuMusic = homeClip;
        gameplayActionMusic = gameplayClip;
    }

    private void Awake()
    {
        if (homeMenuMusic == null)
            homeMenuMusic = Resources.Load<AudioClip>("Music/Home_Menu_Theme");
        if (gameplayActionMusic == null)
            gameplayActionMusic = Resources.Load<AudioClip>("Music/Gameplay_Action_Theme");

        EnsureClipLoaded(homeMenuMusic);
        EnsureClipLoaded(gameplayActionMusic);

        homeSource = CreateMusicChannel("MusicChannel_Home", homeMenuMusic);
        gameplaySource = CreateMusicChannel("MusicChannel_Gameplay", gameplayActionMusic);
    }

    private void Start()
    {
        Debug.Log($"[GameMusicController] Ready | Home={(homeMenuMusic != null ? $"{homeMenuMusic.name} ({homeMenuMusic.length:F1}s, {homeMenuMusic.loadState})" : "NULL")} | Gameplay={(gameplayActionMusic != null ? $"{gameplayActionMusic.name} ({gameplayActionMusic.length:F1}s, {gameplayActionMusic.loadState})" : "NULL")}");
        TryPlayChannel(homeSource, homeMenuMusic, homeVolume);
    }

    private void OnEnable()
    {
        GameEvents.TakeoffStarted += OnFlightBegin;
        GameEvents.GameStarted += OnFlightBegin;
    }

    private void OnDisable()
    {
        GameEvents.TakeoffStarted -= OnFlightBegin;
        GameEvents.GameStarted -= OnFlightBegin;
    }

    private static void EnsureClipLoaded(AudioClip clip)
    {
        if (clip == null) return;
        if (clip.loadState == AudioDataLoadState.Unloaded)
            clip.LoadAudioData();
    }

    private AudioSource CreateMusicChannel(string childName, AudioClip clip)
    {
        GameObject child = new GameObject(childName);
        child.transform.SetParent(transform, false);
        AudioSource src = child.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0f; // Pure 2D stereo music bed
        src.priority = 0;      // Highest voice priority so 3D combat SFX never steals music!
        src.bypassEffects = true;
        src.bypassListenerEffects = true;
        src.bypassReverbZones = true;
        src.volume = 0f;
        return src;
    }

    private static void TryPlayChannel(AudioSource src, AudioClip clip, float initialVolume)
    {
        if (src == null || clip == null) return;
        EnsureClipLoaded(clip);
        if (clip.loadState != AudioDataLoadState.Loaded) return;
        if (src.clip != clip) src.clip = clip;
        if (!src.isPlaying)
        {
            src.volume = initialVolume;
            src.Play();
        }
    }

    private void OnFlightBegin()
    {
        unlockedByGesture = true;
        TryPlayChannel(gameplaySource, gameplayActionMusic, 0.05f);
    }

    private void CheckWebGLAudioUnlock()
    {
        if (unlockedByGesture) return;
        bool pointerClick = Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame);
        bool touchTap = Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame;
        bool keyTap = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
        if (!pointerClick && !touchTap && !keyTap) return;

        unlockedByGesture = true;
        GameState st = GameManager.Instance != null ? GameManager.Instance.State : GameState.Waiting;
        if (st == GameState.Waiting || st == GameState.Landing || st == GameState.Victory || st == GameState.GameOver)
            TryPlayChannel(homeSource, homeMenuMusic, homeVolume);
        else
            TryPlayChannel(gameplaySource, gameplayActionMusic, gameplayVolume);
    }

    private void Update()
    {
        CheckWebGLAudioUnlock();

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (dt <= 0f) return;

        GameState st = GameManager.Instance != null ? GameManager.Instance.State : GameState.Waiting;
        bool muted = AudioListener.pause;

        float targetHome = 0f;
        float targetGameplay = 0f;

        if (!muted)
        {
            switch (st)
            {
                case GameState.Waiting:
                    targetHome = homeVolume;
                    targetGameplay = 0f;
                    break;

                case GameState.TakingOff:
                case GameState.Playing:
                    targetHome = 0f;
                    targetGameplay = gameplayVolume;
                    break;

                case GameState.Paused:
                    targetHome = 0f;
                    targetGameplay = gameplayVolume * pausedVolumeScale;
                    break;

                case GameState.Landing:
                case GameState.Victory:
                    targetHome = homeVolume * 0.92f;
                    targetGameplay = 0f;
                    break;

                case GameState.GameOver:
                    targetHome = homeVolume * 0.62f;
                    targetGameplay = 0f;
                    break;
            }
        }

        float rate = 1f - Mathf.Exp(-crossfadeSpeed * dt);
        UpdateChannel(homeSource, homeMenuMusic, targetHome, rate);
        UpdateChannel(gameplaySource, gameplayActionMusic, targetGameplay, rate);
    }

    private static void UpdateChannel(AudioSource src, AudioClip clip, float targetVol, float lerpRate)
    {
        if (src == null || clip == null) return;

        if (targetVol > 0.005f)
        {
            EnsureClipLoaded(clip);
            if (!src.isPlaying && clip.loadState == AudioDataLoadState.Loaded)
            {
                if (src.clip != clip) src.clip = clip;
                src.Play();
            }
            src.volume = Mathf.Lerp(src.volume, targetVol, lerpRate);
        }
        else
        {
            src.volume = Mathf.Lerp(src.volume, 0f, lerpRate);
            if (src.volume < 0.005f)
            {
                src.volume = 0f;
                if (src.isPlaying)
                    src.Stop();
            }
        }
    }
}
