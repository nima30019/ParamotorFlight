using UnityEngine;

public enum DifficultyLevel
{
    Easy = 0,
    Medium = 1,
    Hard = 2
}

public class DifficultyManager : MonoBehaviour
{
    private const string DifficultyPrefKey = "ParamotorFlight_Difficulty";

    [Header("Active Difficulty Preset")]
    [SerializeField] private DifficultyLevel currentDifficulty = DifficultyLevel.Medium;

    [Header("Score Curve")]
    [SerializeField] private int maxScore = 500;

    [Header("Flight Speed Progression (m/s)")]
    [SerializeField] private float startBaseSpeed = 15.5f;
    [SerializeField] private float maxBaseSpeed = 21.5f;
    [SerializeField] private float extraSpeedPerScoreAfterMax = 0.012f;

    [Header("Chunk Content Density (No Coins / No Aerial Balloons)")]
    [SerializeField] private int startCoinCount = 0;
    [SerializeField] private int maxCoinCount = 0;
    [SerializeField] private int startObstacleCount = 0;
    [SerializeField] private int maxObstacleCount = 0;

    [Header("Power-Ups & Air Defense")]
    [SerializeField] private float shieldSpawnChance = 0f;
    [SerializeField] private float speedBoostSpawnChance = 0f;
    [SerializeField] private int airDefenseUnlockScore = 15;
    [SerializeField] private float startAirDefenseChance = 0.30f;
    [SerializeField] private float maxAirDefenseChance = 0.65f;
    [SerializeField] private float scoreMultiplier = 1.35f;

    public DifficultyLevel CurrentDifficulty => currentDifficulty;
    public int CoinCount { get; private set; }
    public int ObstacleCount { get; private set; }
    public float ShieldChance => shieldSpawnChance;
    public float SpeedBoostChance => speedBoostSpawnChance;
    public float AirDefenseChance { get; private set; }
    public float CurrentBaseSpeed { get; private set; }
    public float ScoreMultiplier => scoreMultiplier;
    public float Progress01 { get; private set; }

    // Distinct, FAIR, Playable Combat & Survivability Curves across Easy / Medium / Hard!
    public float PlayerMaxHealth =>
        currentDifficulty == DifficultyLevel.Easy ? 130f :
        (currentDifficulty == DifficultyLevel.Hard ? 100f : 110f);

    public float HealthRegenDelay =>
        currentDifficulty == DifficultyLevel.Easy ? 2.0f :
        (currentDifficulty == DifficultyLevel.Hard ? 3.3f : 2.6f);

    public float HealthRegenRate =>
        currentDifficulty == DifficultyLevel.Easy ? 18.0f :
        (currentDifficulty == DifficultyLevel.Hard ? 9.0f : 12.5f);

    public float BulletHitGraceCooldown =>
        currentDifficulty == DifficultyLevel.Easy ? 0.55f :
        (currentDifficulty == DifficultyLevel.Hard ? 0.38f : 0.45f);

    public float SentryBulletDamage =>
        currentDifficulty == DifficultyLevel.Easy ? 3.5f :
        (currentDifficulty == DifficultyLevel.Hard ? 6.5f : 4.5f);

    public float SentryBulletSpeed =>
        currentDifficulty == DifficultyLevel.Easy ? 44f :
        (currentDifficulty == DifficultyLevel.Hard ? 68f : 54f);

    public float SentrySpreadRadius =>
        currentDifficulty == DifficultyLevel.Easy ? 3.10f :
        (currentDifficulty == DifficultyLevel.Hard ? 1.20f : 1.95f);

    public float SentryEngagementRangeZ =>
        currentDifficulty == DifficultyLevel.Easy ? 74f :
        (currentDifficulty == DifficultyLevel.Hard ? 96f : 86f);

    public float SentryPauseMin =>
        currentDifficulty == DifficultyLevel.Easy ? 2.80f :
        (currentDifficulty == DifficultyLevel.Hard ? 1.50f : 2.15f);

    public float SentryPauseMax =>
        currentDifficulty == DifficultyLevel.Easy ? 3.90f :
        (currentDifficulty == DifficultyLevel.Hard ? 2.30f : 3.10f);

    public int SentryBurstMin =>
        currentDifficulty == DifficultyLevel.Easy ? 1 :
        (currentDifficulty == DifficultyLevel.Hard ? 2 : 2);

    public int SentryBurstMax =>
        currentDifficulty == DifficultyLevel.Easy ? 2 :
        (currentDifficulty == DifficultyLevel.Hard ? 3 : 2);

    public float SentryLethalChanceDuringBoss =>
        currentDifficulty == DifficultyLevel.Easy ? 0.0f :
        (currentDifficulty == DifficultyLevel.Hard ? 0.55f : 0.25f);

    public static string GetPersianLabel(DifficultyLevel level)
    {
        switch (level)
        {
            case DifficultyLevel.Easy: return "آسان";
            case DifficultyLevel.Hard: return "سخت";
            default: return "متوسط";
        }
    }

    public static string GetPersianDescription(DifficultyLevel level)
    {
        switch (level)
        {
            case DifficultyLevel.Easy: return "سرعت ملایم · آتش آرام دشمن · سلامت ۱۳۰ و ترمیم سریع";
            case DifficultyLevel.Hard: return "سرعت بسیار بالا · آتش دقیق و شدید · ۸۰ درصد امتیاز بیشتر";
            default: return "سرعت متعادل · تیراندازی هدفمند · ۳۵ درصد امتیاز بیشتر";
        }
    }

    private void Awake()
    {
        int saved = PlayerPrefs.GetInt(DifficultyPrefKey, (int)currentDifficulty);
        DifficultyLevel clamped = (DifficultyLevel)Mathf.Clamp(saved, 0, 2);
        ApplyPresetValues(clamped);
        UpdateDifficulty(0);
    }

    private void OnEnable()
    {
        GameEvents.ScoreChanged += UpdateDifficulty;
    }

    private void OnDisable()
    {
        GameEvents.ScoreChanged -= UpdateDifficulty;
    }

    public void SetDifficulty(DifficultyLevel level, bool savePreference = true)
    {
        ApplyPresetValues(level);
        if (savePreference)
        {
            PlayerPrefs.SetInt(DifficultyPrefKey, (int)level);
            PlayerPrefs.Save();
        }

        int currentScore = GameManager.Instance != null ? GameManager.Instance.Score : 0;
        UpdateDifficulty(currentScore);
        GameEvents.RaiseDifficultyChanged(currentDifficulty);
    }

    private void ApplyPresetValues(DifficultyLevel level)
    {
        currentDifficulty = level;
        switch (level)
        {
            case DifficultyLevel.Easy:
                startBaseSpeed = 11.0f;
                maxBaseSpeed = 14.0f;
                extraSpeedPerScoreAfterMax = 0.005f;
                startCoinCount = 0;
                maxCoinCount = 0;
                startObstacleCount = 0;
                maxObstacleCount = 0;
                shieldSpawnChance = 0f;
                speedBoostSpawnChance = 0f;
                airDefenseUnlockScore = 35;
                startAirDefenseChance = 0.12f;
                maxAirDefenseChance = 0.30f;
                scoreMultiplier = 1.0f;
                break;

            case DifficultyLevel.Hard:
                startBaseSpeed = 18.5f;
                maxBaseSpeed = 23.5f;
                extraSpeedPerScoreAfterMax = 0.014f;
                startCoinCount = 0;
                maxCoinCount = 0;
                startObstacleCount = 0;
                maxObstacleCount = 0;
                shieldSpawnChance = 0f;
                speedBoostSpawnChance = 0f;
                airDefenseUnlockScore = 5;
                startAirDefenseChance = 0.45f;
                maxAirDefenseChance = 0.85f;
                scoreMultiplier = 1.80f;
                break;

            default: // Medium
                startBaseSpeed = 14.5f;
                maxBaseSpeed = 18.5f;
                extraSpeedPerScoreAfterMax = 0.010f;
                startCoinCount = 0;
                maxCoinCount = 0;
                startObstacleCount = 0;
                maxObstacleCount = 0;
                shieldSpawnChance = 0f;
                speedBoostSpawnChance = 0f;
                airDefenseUnlockScore = 15;
                startAirDefenseChance = 0.30f;
                maxAirDefenseChance = 0.65f;
                scoreMultiplier = 1.35f;
                break;
        }
    }

    public void UpdateDifficulty(int score)
    {
        Progress01 = maxScore > 0 ? Mathf.Clamp01((float)score / maxScore) : 0f;

        if (score <= maxScore)
        {
            CurrentBaseSpeed = Mathf.Lerp(startBaseSpeed, maxBaseSpeed, Progress01);
        }
        else
        {
            CurrentBaseSpeed = maxBaseSpeed + (score - maxScore) * extraSpeedPerScoreAfterMax;
        }

        CoinCount = Mathf.RoundToInt(Mathf.Lerp(startCoinCount, maxCoinCount, Progress01));
        ObstacleCount = Mathf.RoundToInt(Mathf.Lerp(startObstacleCount, maxObstacleCount, Progress01));
        AirDefenseChance = score >= airDefenseUnlockScore
            ? Mathf.Lerp(startAirDefenseChance, maxAirDefenseChance, Progress01)
            : 0f;
    }

    public int GetMaxScore() => maxScore;
}
