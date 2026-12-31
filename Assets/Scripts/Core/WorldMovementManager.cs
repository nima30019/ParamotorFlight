using UnityEngine;

public class WorldMovementManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DifficultyManager difficultyManager;

    [Header("Display & Throttle")]
    [SerializeField] private float kmhDisplayMultiplier = 4.5f;
    [SerializeField] private float maxManualThrottleBonus = 0.28f;
    [SerializeField] private float launchRampDuration = 1.25f;

    public float BaseWorldSpeed { get; private set; } = 14.5f;
    public float WorldSpeed { get; private set; }
    public float SpeedMultiplier { get; private set; } = 1f;
    public float ManualThrottle { get; private set; }
    public bool IsMovementEnabled { get; private set; }
    public float DisplaySpeedKmh => WorldSpeed * kmhDisplayMultiplier;

    private float launchElapsed;
    private float launchRampFactor = 1f;
    private bool inTakeoffRoll;
    private float takeoffElapsed;
    private float takeoffDuration = 2.35f;
    private bool inLandingOverride;
    private float landingOverrideSpeed;

    private void Awake()
    {
        if (difficultyManager == null)
            difficultyManager = FindFirstObjectByType<DifficultyManager>();

        BaseWorldSpeed = difficultyManager != null ? difficultyManager.CurrentBaseSpeed : 14.5f;
        SpeedMultiplier = 1f;
        ManualThrottle = 0f;
        IsMovementEnabled = false;
        WorldSpeed = 0f;
    }

    private void OnEnable()
    {
        GameEvents.TakeoffStarted += OnTakeoffStarted;
        GameEvents.GameStarted += StartMovement;
        GameEvents.GameOver += StopMovement;
        GameEvents.MissionCompleted += StopMovement;
        GameEvents.ScoreChanged += OnScoreChanged;
        GameEvents.DifficultyChanged += OnDifficultyChanged;
    }

    private void OnDisable()
    {
        GameEvents.TakeoffStarted -= OnTakeoffStarted;
        GameEvents.GameStarted -= StartMovement;
        GameEvents.GameOver -= StopMovement;
        GameEvents.MissionCompleted -= StopMovement;
        GameEvents.ScoreChanged -= OnScoreChanged;
        GameEvents.DifficultyChanged -= OnDifficultyChanged;
    }

    private void Update()
    {
        if (!IsMovementEnabled)
            return;

        if (inLandingOverride)
        {
            WorldSpeed = landingOverrideSpeed;
            return;
        }

        if (inTakeoffRoll)
        {
            takeoffElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(takeoffElapsed / Mathf.Max(0.2f, takeoffDuration));
            // Smooth runway ground roll acceleration: starts rolling at 0.25s as wing kites up, hits full cruise by liftoff!
            float rollT = Mathf.Clamp01((t - 0.12f) / 0.88f);
            launchRampFactor = Mathf.SmoothStep(0.06f, 0.96f, rollT);
            UpdateWorldSpeed();
            return;
        }

        if (launchElapsed < launchRampDuration)
        {
            launchElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(launchElapsed / Mathf.Max(0.05f, launchRampDuration));
            launchRampFactor = Mathf.Lerp(0.88f, 1f, Mathf.SmoothStep(0f, 1f, t));
            UpdateWorldSpeed();
        }
        else if (launchRampFactor < 0.999f)
        {
            launchRampFactor = 1f;
            UpdateWorldSpeed();
        }
    }

    private void OnTakeoffStarted()
    {
        IsMovementEnabled = true;
        inTakeoffRoll = true;
        inLandingOverride = false;
        takeoffElapsed = 0f;
        launchRampFactor = 0.06f;
        ManualThrottle = 0f;
        if (difficultyManager != null)
            BaseWorldSpeed = difficultyManager.CurrentBaseSpeed;
        UpdateWorldSpeed();
    }

    public void SetLandingSpeed(float speed)
    {
        IsMovementEnabled = speed > 0.01f;
        inTakeoffRoll = false;
        inLandingOverride = true;
        landingOverrideSpeed = Mathf.Max(0f, speed);
        WorldSpeed = landingOverrideSpeed;
    }

    private void StartMovement()
    {
        bool comingFromTakeoff = inTakeoffRoll;
        IsMovementEnabled = true;
        inTakeoffRoll = false;
        inLandingOverride = false;
        launchElapsed = comingFromTakeoff ? launchRampDuration * 0.6f : 0f;
        launchRampFactor = comingFromTakeoff ? 0.94f : 0.38f;
        ManualThrottle = 0f;
        if (difficultyManager != null)
            BaseWorldSpeed = difficultyManager.CurrentBaseSpeed;
        UpdateWorldSpeed();
    }

    private void StopMovement()
    {
        IsMovementEnabled = false;
        inTakeoffRoll = false;
        inLandingOverride = false;
        landingOverrideSpeed = 0f;
        ManualThrottle = 0f;
        WorldSpeed = 0f;
    }

    private void OnScoreChanged(int score)
    {
        if (difficultyManager != null)
            BaseWorldSpeed = difficultyManager.CurrentBaseSpeed;
        if (IsMovementEnabled)
            UpdateWorldSpeed();
    }

    private void OnDifficultyChanged(DifficultyLevel _)
    {
        if (difficultyManager != null)
            BaseWorldSpeed = difficultyManager.CurrentBaseSpeed;
        if (IsMovementEnabled)
            UpdateWorldSpeed();
    }

    public void SetSpeedMultiplier(float multiplier)
    {
        SpeedMultiplier = Mathf.Max(0f, multiplier);
        if (IsMovementEnabled)
            UpdateWorldSpeed();
    }

    /// <summary>Proportional 0..1 throttle from steering wheel span widening or holding W/Up.</summary>
    public void SetManualThrottle(float throttle01)
    {
        float clamped = Mathf.Clamp01(throttle01);
        if (Mathf.Abs(clamped - ManualThrottle) < 0.0005f)
            return;

        ManualThrottle = clamped;
        if (IsMovementEnabled)
            UpdateWorldSpeed();
    }

    private void UpdateWorldSpeed()
    {
        float effectiveThrottleBonus = SpeedMultiplier > 1.25f ? maxManualThrottleBonus * 0.35f : maxManualThrottleBonus;
        float throttleMult = 1f + ManualThrottle * effectiveThrottleBonus;
        WorldSpeed = BaseWorldSpeed * SpeedMultiplier * throttleMult * launchRampFactor;
    }
}
