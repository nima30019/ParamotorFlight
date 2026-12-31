using UnityEngine;

/// <summary>
/// Manages Paramotor player health (HP) with smooth out-of-combat regeneration:
/// - Takes bullet damage from ground/watchtower enemy sentries and heavy damage from aerial bomb/missile impacts
/// - Energy Shield deflects small-arms gunfire automatically while active
/// - Gradually regenerates health back to 100% after a brief safe delay without taking hits!
/// </summary>
public class PlayerHealthController : MonoBehaviour
{
    [Header("Health & Auto-Regeneration")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float regenDelaySeconds = 2.6f;
    [SerializeField] private float easyRegenPerSecond = 12.0f;
    [SerializeField] private float mediumRegenPerSecond = 8.5f;
    [SerializeField] private float hardRegenPerSecond = 6.2f;
    [SerializeField] private float bulletHitCooldown = 0.28f;

    [Header("References")]
    [SerializeField] private ShieldController shieldController;
    [SerializeField] private DifficultyManager difficultyManager;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private GameAudioController audioController;
    [SerializeField] private ParamotorCameraController cameraController;

    public float MaxHealth => maxHealth;
    public float CurrentHealth { get; private set; }
    public float HealthNormalized => maxHealth > 0.01f ? Mathf.Clamp01(CurrentHealth / maxHealth) : 0f;
    public bool IsRegenerating { get; private set; }
    public bool IsDead => CurrentHealth <= 0.001f;

    private float lastDamageTime = -99f;
    private float nextBulletDamageTime = -1f;

    public void Configure(
        ShieldController shield,
        DifficultyManager difficulty,
        GameManager gm,
        GameAudioController audioCtrl,
        ParamotorCameraController camCtrl)
    {
        shieldController = shield;
        difficultyManager = difficulty;
        gameManager = gm;
        audioController = audioCtrl;
        cameraController = camCtrl;
    }

    private void Awake()
    {
        if (shieldController == null) shieldController = GetComponent<ShieldController>();
        if (difficultyManager == null) difficultyManager = FindFirstObjectByType<DifficultyManager>();
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (audioController == null) audioController = FindFirstObjectByType<GameAudioController>();
        if (cameraController == null) cameraController = FindFirstObjectByType<ParamotorCameraController>();

        ResetHealth();
    }

    private void OnEnable()
    {
        GameEvents.GameStarted += ResetHealth;
        GameEvents.DifficultyChanged += OnDifficultyChanged;
    }

    private void OnDisable()
    {
        GameEvents.GameStarted -= ResetHealth;
        GameEvents.DifficultyChanged -= OnDifficultyChanged;
    }

    private void OnDifficultyChanged(DifficultyLevel _)
    {
        if (gameManager == null || gameManager.State == GameState.Waiting)
            ResetHealth();
    }

    public void ResetHealth()
    {
        if (difficultyManager != null)
        {
            maxHealth = difficultyManager.PlayerMaxHealth;
            regenDelaySeconds = difficultyManager.HealthRegenDelay;
        }
        CurrentHealth = maxHealth;
        IsRegenerating = false;
        lastDamageTime = -99f;
        nextBulletDamageTime = -1f;
        GameEvents.RaiseHealthChanged(CurrentHealth, maxHealth);
    }

    /// <summary>Applies damage from enemy small-arms gunfire (deflected cleanly if Energy Shield is active).</summary>
    public bool TakeBulletDamage(float baseDamage)
    {
        if (IsDead || gameManager == null || gameManager.State != GameState.Playing)
            return false;

        if (shieldController != null && shieldController.IsActive)
            return false;

        if (Time.time < nextBulletDamageTime)
            return false;

        float grace = difficultyManager != null ? difficultyManager.BulletHitGraceCooldown : bulletHitCooldown;
        nextBulletDamageTime = Time.time + grace;
        ApplyDamageInternal(baseDamage, isHeavyImpact: false);
        return true;
    }

    /// <summary>Applies heavy collision damage from Bomb Balloons or SAM Missiles.</summary>
    public bool TakeHeavyDamage(float baseDamage)
    {
        if (IsDead || gameManager == null || gameManager.State != GameState.Playing)
            return false;

        ApplyDamageInternal(baseDamage, isHeavyImpact: true);
        return true;
    }

    public float GetDifficultyBulletDamage()
    {
        if (difficultyManager != null)
            return difficultyManager.SentryBulletDamage;
        return 8.5f;
    }

    public float GetDifficultyObstacleDamage()
    {
        DifficultyLevel lvl = difficultyManager != null ? difficultyManager.CurrentDifficulty : DifficultyLevel.Medium;
        switch (lvl)
        {
            case DifficultyLevel.Easy: return 42f;
            case DifficultyLevel.Hard: return 60f;
            default: return 50f;
        }
    }

    private void ApplyDamageInternal(float amount, bool isHeavyImpact)
    {
        if (amount <= 0f) return;

        CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
        lastDamageTime = Time.time;
        IsRegenerating = false;

        GameEvents.RaisePlayerDamaged(amount);
        GameEvents.RaiseHealthChanged(CurrentHealth, maxHealth);

        if (!isHeavyImpact && cameraController != null)
            cameraController.AddShake(0.08f, 0.10f);

        if (CurrentHealth <= 0.001f)
        {
            CurrentHealth = 0f;
            if (audioController != null)
                audioController.PlayExplosion();
            if (gameManager != null)
                gameManager.GameOver();
            gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (IsDead || gameManager == null || gameManager.State != GameState.Playing)
        {
            IsRegenerating = false;
            return;
        }

        float delay = difficultyManager != null ? difficultyManager.HealthRegenDelay : regenDelaySeconds;
        if (CurrentHealth < maxHealth && (Time.time - lastDamageTime) >= delay)
        {
            IsRegenerating = true;
            float rate = GetRegenRate();
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + rate * Time.deltaTime);
            GameEvents.RaiseHealthChanged(CurrentHealth, maxHealth);
        }
        else
        {
            IsRegenerating = false;
        }
    }

    private float GetRegenRate()
    {
        if (difficultyManager != null)
            return difficultyManager.HealthRegenRate;
        return mediumRegenPerSecond;
    }
}
