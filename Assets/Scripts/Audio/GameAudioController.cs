using UnityEngine;

public class GameAudioController : MonoBehaviour
{
    [Header("SFX Clips")]
    [SerializeField] private AudioClip[] coinClips;
    [SerializeField] private AudioClip shieldActivateClip;
    [SerializeField] private AudioClip shieldDeactivateClip;
    [SerializeField] private AudioClip shieldShatterClip;
    [SerializeField] private AudioClip speedBoostActivateClip;
    [SerializeField] private AudioClip speedBoostDeactivateClip;
    [SerializeField] private AudioClip missileWarningClip;
    [SerializeField] private AudioClip missileLaunchClip;
    [SerializeField] private AudioClip explosionClip;

    private AudioSource sfxSource;
    public bool IsMuted { get; private set; }

    public void ConfigureClips(
        AudioClip[] coins,
        AudioClip shieldOn, AudioClip shieldOff, AudioClip shieldBreak,
        AudioClip boostOn, AudioClip boostOff,
        AudioClip warn, AudioClip launch, AudioClip explode)
    {
        coinClips = coins;
        shieldActivateClip = shieldOn;
        shieldDeactivateClip = shieldOff;
        shieldShatterClip = shieldBreak;
        speedBoostActivateClip = boostOn;
        speedBoostDeactivateClip = boostOff;
        missileWarningClip = warn;
        missileLaunchClip = launch;
        explosionClip = explode;
    }

    private void Awake()
    {
        sfxSource = GetComponent<AudioSource>();
        if (sfxSource == null)
            sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;
    }

    private void OnEnable()
    {
        GameEvents.CoinCollected += OnCoinCollected;
        GameEvents.ShieldActivated += OnShieldOn;
        GameEvents.ShieldDeactivated += OnShieldOff;
        GameEvents.SpeedBoostActivated += OnBoostOn;
        GameEvents.SpeedBoostDeactivated += OnBoostOff;
        GameEvents.LaunchMissile += OnMissileLaunched;
        GameEvents.MissionCompleted += OnMissionCompleted;
    }

    private void OnDisable()
    {
        GameEvents.CoinCollected -= OnCoinCollected;
        GameEvents.ShieldActivated -= OnShieldOn;
        GameEvents.ShieldDeactivated -= OnShieldOff;
        GameEvents.SpeedBoostActivated -= OnBoostOn;
        GameEvents.SpeedBoostDeactivated -= OnBoostOff;
        GameEvents.LaunchMissile -= OnMissileLaunched;
        GameEvents.MissionCompleted -= OnMissionCompleted;
    }

    public void ToggleMute()
    {
        IsMuted = !IsMuted;
        AudioListener.volume = IsMuted ? 0f : 1f;
    }

    private void OnCoinCollected(int amount)
    {
        if (coinClips == null || coinClips.Length == 0) return;
        AudioClip clip = coinClips[Random.Range(0, coinClips.Length)];
        PlayOneShot(clip, 0.72f, Random.Range(0.95f, 1.08f));
    }

    private void OnShieldOn() => PlayOneShot(shieldActivateClip, 0.85f);
    private void OnShieldOff() => PlayOneShot(shieldDeactivateClip, 0.75f);
    public void PlayShieldShatter() => PlayOneShot(shieldShatterClip != null ? shieldShatterClip : shieldDeactivateClip, 0.95f);
    private void OnBoostOn() => PlayOneShot(speedBoostActivateClip, 0.85f);
    private void OnBoostOff() => PlayOneShot(speedBoostDeactivateClip, 0.72f);

    private void OnMissionCompleted()
    {
        PlayOneShot(shieldActivateClip != null ? shieldActivateClip : speedBoostActivateClip, 0.90f, 1.08f);
    }

    private void OnMissileLaunched()
    {
        PlayOneShot(missileLaunchClip, 0.80f);
        PlayOneShot(missileWarningClip, 0.75f);
    }

    public void PlayExplosion() => PlayOneShot(explosionClip, 0.95f);

    private void PlayOneShot(AudioClip clip, float volume, float pitch = 1f)
    {
        if (clip == null || sfxSource == null || IsMuted) return;
        sfxSource.pitch = pitch;
        sfxSource.PlayOneShot(clip, volume);
    }
}
