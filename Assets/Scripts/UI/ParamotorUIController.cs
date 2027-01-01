using System.Collections;
using DroneVision;
using RTLTMPro;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Complete Persian RTL HUD & Menus (Start, HUD with live rotating Steering Wheel + Throttle + Shield + Boost + Missile Warning,
/// Pause overlay, and Game Over screen) designed cleanly for both Desktop and WebGL.
/// </summary>
public class ParamotorUIController : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject startPanel;
    [SerializeField] private GameObject hudPanel;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject victoryPanel;

    [Header("Texts (RTLTMPro / TMP)")]
    [SerializeField] private TMP_Text startHighScoreText;
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text speedText;
    [SerializeField] private TMP_Text throttlePercentText;
    [SerializeField] private TMP_Text shieldStatusText;
    [SerializeField] private TMP_Text boostStatusText;
    [SerializeField] private TMP_Text missileWarningText;
    [SerializeField] private TMP_Text cvStatusText;
    [SerializeField] private TMP_Text missionProgressText;
    [SerializeField] private TMP_Text finishDistanceText;
    [SerializeField] private TMP_Text finalScoreText;
    [SerializeField] private TMP_Text finalHighScoreText;
    [SerializeField] private TMP_Text victoryScoreText;
    [SerializeField] private TMP_Text victoryHighScoreText;
    [SerializeField] private TMP_Text victoryKillsText;

    [Header("Indicators & Bars")]
    [SerializeField] private Image throttleFillBar;
    [SerializeField] private Image missionProgressFillBar;
    [SerializeField] private GameObject shieldBadgeObj;
    [SerializeField] private GameObject boostBadgeObj;
    [SerializeField] private GameObject missileWarningObj;
    [SerializeField] private RectTransform steeringWheelVisual;

    [Header("Buttons")]
    [SerializeField] private Button startButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button victoryRestartButton;
    [SerializeField] private Button pauseButton;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button muteButton;
    [SerializeField] private TMP_Text muteButtonLabel;

    [Header("Difficulty & Mission Timer UI")]
    [SerializeField] private DifficultyManager difficultyManager;
    [SerializeField] private Button easyDifficultyButton;
    [SerializeField] private Button mediumDifficultyButton;
    [SerializeField] private Button hardDifficultyButton;
    [SerializeField] private TMP_Text difficultyDescriptionText;
    [SerializeField] private Button[] durationPresetButtons;
    [SerializeField] private float[] durationPresetSeconds = { 30f, 60f, 90f, 120f };
    [SerializeField] private TMP_Text hudTimerText;
    [SerializeField] private TMP_Text hudDifficultyBadgeText;
    [SerializeField] private TMP_Text victoryMetaText;
    [SerializeField] private TMP_Text gameOverMetaText;

    [Header("Player Health & Damage Feedback UI")]
    [SerializeField] private PlayerHealthController playerHealth;
    [SerializeField] private Image healthFillBar;
    [SerializeField] private TMP_Text healthPercentText;
    [SerializeField] private Image damageFlashImage;
    private float damageFlashAlpha;

    [Header("References")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private WorldMovementManager worldMovement;
    [SerializeField] private ParamotorController paramotorController;
    [SerializeField] private ShieldController shieldController;
    [SerializeField] private SpeedPowerUpController speedPowerUp;
    [SerializeField] private CameraTransitionController cameraTransition;
    [SerializeField] private GameAudioController audioController;
    [SerializeField] private ChunkManager chunkManager;

    [Header("Auto-Restart Loop")]
    [SerializeField] private float gameOverAutoRestartSeconds = 2.0f;
    [SerializeField] private float victoryAutoRestartSeconds = 5.0f;

    private Coroutine warningCoroutine;
    private Coroutine autoRestartCoroutine;
    private bool startTriggered;

    // Cached HUD integers & throttle timers to eliminate 60Hz RTLTMPro Canvas rebuild lag on WebGL!
    private float nextHudTextUpdateTime;
    private int lastSpeedKmh = -1;
    private int lastThrottlePct = -1;
    private int lastFinishDistBucket = -999;
    private int lastTimerSecs = -999;
    private int lastTimerMode = -1;
    private int lastHealthPct = -1;
    private bool lastHealthRegen;
    private int lastCvStatusState = -1;
    private int lastShieldSecs = -1;
    private int lastBoostSecs = -1;

    public void Configure(
        GameObject startP, GameObject hudP, GameObject pauseP, GameObject overP,
        TMP_Text startBestT, TMP_Text scoreT, TMP_Text speedT, TMP_Text throtT,
        TMP_Text shieldT, TMP_Text boostT, TMP_Text warnT, TMP_Text cvT,
        TMP_Text finalScoreT, TMP_Text finalBestT,
        Image throtBar, GameObject shieldBadge, GameObject boostBadge, GameObject warnObj,
        RectTransform wheelRect,
        Button startBtn, Button restartBtn, Button pauseBtn, Button resumeBtn, Button muteBtn, TMP_Text muteLbl,
        GameManager gm, WorldMovementManager wm, ParamotorController pc, ShieldController sc,
        SpeedPowerUpController sp, CameraTransitionController ct, GameAudioController ac)
    {
        startPanel = startP;
        hudPanel = hudP;
        pausePanel = pauseP;
        gameOverPanel = overP;

        startHighScoreText = startBestT;
        scoreText = scoreT;
        speedText = speedT;
        throttlePercentText = throtT;
        shieldStatusText = shieldT;
        boostStatusText = boostT;
        missileWarningText = warnT;
        cvStatusText = cvT;
        finalScoreText = finalScoreT;
        finalHighScoreText = finalBestT;

        throttleFillBar = throtBar;
        shieldBadgeObj = shieldBadge;
        boostBadgeObj = boostBadge;
        missileWarningObj = warnObj;
        steeringWheelVisual = wheelRect;

        startButton = startBtn;
        restartButton = restartBtn;
        pauseButton = pauseBtn;
        resumeButton = resumeBtn;
        muteButton = muteBtn;
        muteButtonLabel = muteLbl;

        gameManager = gm;
        worldMovement = wm;
        paramotorController = pc;
        shieldController = sc;
        speedPowerUp = sp;
        cameraTransition = ct;
        audioController = ac;
    }

    public void SetMissionProgressLabel(TMP_Text missionSubText)
    {
        missionProgressText = missionSubText;
    }

    public void ConfigureVictoryUI(
        GameObject vicPanel,
        TMP_Text vicScoreT,
        TMP_Text vicBestT,
        TMP_Text vicKillsT,
        Button vicRestartBtn,
        Image progressFillBar,
        TMP_Text distText,
        ChunkManager cm)
    {
        victoryPanel = vicPanel;
        victoryScoreText = vicScoreT;
        victoryHighScoreText = vicBestT;
        victoryKillsText = vicKillsT;
        victoryRestartButton = vicRestartBtn;
        missionProgressFillBar = progressFillBar;
        finishDistanceText = distText;
        chunkManager = cm;
    }

    public void ConfigureDifficultyAndTimerUI(
        DifficultyManager dm,
        Button easyBtn,
        Button mediumBtn,
        Button hardBtn,
        TMP_Text diffDescT,
        Button[] durationBtns,
        float[] durationSecs,
        TMP_Text timerT,
        TMP_Text hudDiffBadgeT,
        TMP_Text vicMetaT,
        TMP_Text overMetaT)
    {
        difficultyManager = dm;
        easyDifficultyButton = easyBtn;
        mediumDifficultyButton = mediumBtn;
        hardDifficultyButton = hardBtn;
        difficultyDescriptionText = diffDescT;
        durationPresetButtons = durationBtns;
        if (durationSecs != null && durationSecs.Length > 0)
            durationPresetSeconds = durationSecs;
        hudTimerText = timerT;
        hudDifficultyBadgeText = hudDiffBadgeT;
        victoryMetaText = vicMetaT;
        gameOverMetaText = overMetaT;
    }

    public void ConfigureHealthUI(
        PlayerHealthController healthCtrl,
        Image hpBar,
        TMP_Text hpText,
        Image flashOverlay)
    {
        playerHealth = healthCtrl;
        healthFillBar = hpBar;
        healthPercentText = hpText;
        damageFlashImage = flashOverlay;
    }

    private void Awake()
    {
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (difficultyManager == null) difficultyManager = FindFirstObjectByType<DifficultyManager>();
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealthController>();
        if (worldMovement == null) worldMovement = FindFirstObjectByType<WorldMovementManager>();
        if (paramotorController == null) paramotorController = FindFirstObjectByType<ParamotorController>();
        if (shieldController == null) shieldController = FindFirstObjectByType<ShieldController>();
        if (speedPowerUp == null) speedPowerUp = FindFirstObjectByType<SpeedPowerUpController>();
        if (cameraTransition == null) cameraTransition = FindFirstObjectByType<CameraTransitionController>();
        if (audioController == null) audioController = FindFirstObjectByType<GameAudioController>();
        if (chunkManager == null) chunkManager = FindFirstObjectByType<ChunkManager>();

        if (startButton != null) startButton.onClick.AddListener(OnStartClicked);
        if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);
        if (victoryRestartButton != null) victoryRestartButton.onClick.AddListener(OnRestartClicked);
        if (pauseButton != null) pauseButton.onClick.AddListener(OnPauseClicked);
        if (resumeButton != null) resumeButton.onClick.AddListener(OnPauseClicked);
        if (muteButton != null) muteButton.onClick.AddListener(OnMuteClicked);

        if (easyDifficultyButton != null) easyDifficultyButton.onClick.AddListener(() => OnDifficultySelected(DifficultyLevel.Easy));
        if (mediumDifficultyButton != null) mediumDifficultyButton.onClick.AddListener(() => OnDifficultySelected(DifficultyLevel.Medium));
        if (hardDifficultyButton != null) hardDifficultyButton.onClick.AddListener(() => OnDifficultySelected(DifficultyLevel.Hard));

        if (durationPresetButtons != null && durationPresetSeconds != null)
        {
            int count = Mathf.Min(durationPresetButtons.Length, durationPresetSeconds.Length);
            for (int i = 0; i < count; i++)
            {
                if (durationPresetButtons[i] == null) continue;
                float secs = durationPresetSeconds[i];
                durationPresetButtons[i].onClick.AddListener(() => OnDurationSelected(secs));
            }
        }
    }

    private void Start()
    {
        if (startPanel != null) startPanel.SetActive(true);
        if (hudPanel != null) hudPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);
        if (shieldBadgeObj != null) shieldBadgeObj.SetActive(false);
        if (boostBadgeObj != null) boostBadgeObj.SetActive(false);
        if (missileWarningObj != null) missileWarningObj.SetActive(false);
        if (missionProgressFillBar != null) missionProgressFillBar.fillAmount = 0f;

        int best = gameManager != null ? gameManager.HighScore : 0;
        SetLabel(startHighScoreText, $"رکورد برتر: {best}");
        SetLabel(scoreText, "امتیاز: 0");
        RefreshDifficultyVisuals();
        RefreshDurationVisuals();
        RefreshHudTimerDisplay();
        if (playerHealth != null)
            OnHealthChanged(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        else
            OnHealthChanged(100f, 100f);
        if (damageFlashImage != null)
            damageFlashImage.color = new Color(0.88f, 0.12f, 0.10f, 0f);

        if (GameManager.ConsumeAutoStartFlag())
        {
            if (startPanel != null) startPanel.SetActive(false);
            StartCoroutine(AutoStartNextFrame());
        }
    }

    private IEnumerator AutoStartNextFrame()
    {
        yield return null;
        OnStartClicked();
    }

    private void OnEnable()
    {
        GameEvents.GameStarted += OnGameStarted;
        GameEvents.LandingStarted += OnLandingStarted;
        GameEvents.GameOver += OnGameOver;
        GameEvents.MissionCompleted += OnMissionCompleted;
        GameEvents.PauseChanged += OnPauseChanged;
        GameEvents.ScoreChanged += OnScoreChanged;
        GameEvents.TargetDestroyed += OnTargetDestroyed;
        GameEvents.LaunchMissile += OnMissileWarning;
        GameEvents.HealthChanged += OnHealthChanged;
        GameEvents.PlayerDamaged += OnPlayerDamaged;
        GameEvents.BossEncounterStarted += OnBossEncounterStarted;
        GameEvents.BossEncounterDestroyed += OnBossEncounterDestroyed;
    }

    private void OnDisable()
    {
        GameEvents.GameStarted -= OnGameStarted;
        GameEvents.LandingStarted -= OnLandingStarted;
        GameEvents.GameOver -= OnGameOver;
        GameEvents.MissionCompleted -= OnMissionCompleted;
        GameEvents.PauseChanged -= OnPauseChanged;
        GameEvents.ScoreChanged -= OnScoreChanged;
        GameEvents.TargetDestroyed -= OnTargetDestroyed;
        GameEvents.LaunchMissile -= OnMissileWarning;
        GameEvents.HealthChanged -= OnHealthChanged;
        GameEvents.PlayerDamaged -= OnPlayerDamaged;
        GameEvents.BossEncounterStarted -= OnBossEncounterStarted;
        GameEvents.BossEncounterDestroyed -= OnBossEncounterDestroyed;
    }

    private void Update()
    {
        HandleKeyboardShortcuts();

        if (damageFlashImage != null && damageFlashAlpha > 0.001f)
        {
            damageFlashAlpha = Mathf.MoveTowards(damageFlashAlpha, 0f, Time.deltaTime * 0.95f);
            damageFlashImage.color = new Color(0.88f, 0.12f, 0.10f, damageFlashAlpha);
        }

        if (gameManager == null || gameManager.State != GameState.Playing)
            return;

        if (playerHealth != null && healthFillBar != null)
            UpdateHealthBarVisual(playerHealth.HealthNormalized, playerHealth.IsRegenerating);

        if (paramotorController != null)
        {
            float throt = paramotorController.CurrentThrottle;
            if (throttleFillBar != null)
                throttleFillBar.fillAmount = Mathf.Clamp01(0.18f + throt * 0.82f);

            if (steeringWheelVisual != null)
            {
                // Rotate UI steering wheel clockwise for Right (+), counter-clockwise for Left (-)
                steeringWheelVisual.localRotation = Quaternion.Euler(0f, 0f, -paramotorController.CurrentWheelVisualAngleDeg);
            }
        }

        if (chunkManager != null && chunkManager.HasFinishGoal && missionProgressFillBar != null)
            missionProgressFillBar.fillAmount = Mathf.Clamp01(chunkManager.FinishProgress01);

        // Throttle all RTLTMPro text updates to 5 Hz & only rebuild Canvas when values actually change!
        if (Time.unscaledTime < nextHudTextUpdateTime)
            return;
        nextHudTextUpdateTime = Time.unscaledTime + 0.20f;

        if (worldMovement != null)
        {
            int kmh = Mathf.RoundToInt(worldMovement.DisplaySpeedKmh);
            if (kmh != lastSpeedKmh)
            {
                lastSpeedKmh = kmh;
                SetLabel(speedText, $"سرعت: {kmh} کیلومتر");
            }
        }

        if (paramotorController != null)
        {
            int throtPct = Mathf.RoundToInt(paramotorController.CurrentThrottle * 100f);
            if (throtPct != lastThrottlePct)
            {
                lastThrottlePct = throtPct;
                SetLabel(throttlePercentText, $"گاز: {throtPct}%");
            }
        }

        if (shieldBadgeObj != null && shieldController != null)
        {
            bool active = shieldController.IsActive;
            if (shieldBadgeObj.activeSelf != active) shieldBadgeObj.SetActive(active);
            if (active)
            {
                int sSecs = Mathf.CeilToInt(shieldController.RemainingTime);
                if (sSecs != lastShieldSecs)
                {
                    lastShieldSecs = sSecs;
                    SetLabel(shieldStatusText, $"سپر دفاعی: {sSecs} ثانیه");
                }
            }
        }

        if (boostBadgeObj != null && speedPowerUp != null)
        {
            bool active = speedPowerUp.IsActive;
            if (boostBadgeObj.activeSelf != active) boostBadgeObj.SetActive(active);
            if (active)
            {
                int bSecs = Mathf.CeilToInt(speedPowerUp.RemainingTime);
                if (bSecs != lastBoostSecs)
                {
                    lastBoostSecs = bSecs;
                    SetLabel(boostStatusText, $"توربو سرعت: {bSecs} ثانیه");
                }
            }
        }

        RefreshHudTimerDisplay();

        if (chunkManager != null && chunkManager.HasFinishGoal && finishDistanceText != null)
        {
            int rem = Mathf.CeilToInt(chunkManager.RemainingFinishMeters);
            int bucket = rem > 15 ? ((rem + 2) / 5) * 5 : rem;
            if (bucket != lastFinishDistBucket)
            {
                lastFinishDistBucket = bucket;
                SetLabel(finishDistanceText, bucket > 0 ? $"فاصله تا پایان مسیر: {bucket} متر" : "دروازه پایان پیش روی شماست!");
            }
        }

        if (cvStatusText != null)
        {
            DroneVisionInput v = DroneVisionInput.Instance;
            int cvState = (v != null && v.IsLocked) ? (v.WingsOpen ? 2 : 1) : 0;
            if (cvState != lastCvStatusState)
            {
                lastCvStatusState = cvState;
                if (cvState == 2)
                    SetLabel(cvStatusText, "فرمون وب‌کم: متصل");
                else if (cvState == 1)
                    SetLabel(cvStatusText, "دستان خود را روی فرمون بگیرید");
                else
                    SetLabel(cvStatusText, "کنترل: فرمون وب‌کم یا چپ و راست (A/D)");
            }
        }
    }

    private void HandleKeyboardShortcuts()
    {
        if (Keyboard.current == null) return;

        if (gameManager != null && gameManager.State == GameState.Waiting)
        {
            if (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame)
                OnStartClicked();
        }
        else if (gameManager != null && (gameManager.State == GameState.Playing || gameManager.State == GameState.Paused))
        {
            if (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame)
                OnPauseClicked();
        }
        else if (gameManager != null && (gameManager.State == GameState.GameOver || gameManager.State == GameState.Victory))
        {
            if (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.rKey.wasPressedThisFrame)
                OnRestartClicked();
        }
    }

    public void OnStartClicked()
    {
        if (startTriggered) return;
        startTriggered = true;

        if (startButton != null) startButton.interactable = false;
        if (startPanel != null) startPanel.SetActive(false);

        if (cameraTransition != null)
            cameraTransition.StartGameTransition();
        else if (gameManager != null)
            gameManager.StartGame();
    }

    public void OnRestartClicked()
    {
        if (autoRestartCoroutine != null)
        {
            StopCoroutine(autoRestartCoroutine);
            autoRestartCoroutine = null;
        }
        if (gameManager != null)
            gameManager.RestartGame(autoStartImmediately: true);
    }

    public void OnPauseClicked()
    {
        if (gameManager != null)
            gameManager.TogglePause();
    }

    public void OnMuteClicked()
    {
        if (audioController == null) return;
        audioController.ToggleMute();
        SetLabel(muteButtonLabel, audioController.IsMuted ? "صدا: قطع" : "صدا: وصل");
    }

    public void OnDifficultySelected(DifficultyLevel level)
    {
        if (difficultyManager != null)
            difficultyManager.SetDifficulty(level);
        RefreshDifficultyVisuals();
    }

    public void OnDurationSelected(float seconds)
    {
        if (gameManager != null)
            gameManager.SetMissionDuration(seconds);
        RefreshDurationVisuals();
        RefreshHudTimerDisplay();
    }

    private void RefreshDifficultyVisuals()
    {
        DifficultyLevel active = difficultyManager != null ? difficultyManager.CurrentDifficulty : DifficultyLevel.Medium;

        Color idleBg = new Color(0.14f, 0.17f, 0.16f, 0.92f);
        Color easyActive = new Color(0.20f, 0.60f, 0.34f, 1f);
        Color medActive = new Color(0.78f, 0.56f, 0.14f, 1f);
        Color hardActive = new Color(0.74f, 0.22f, 0.18f, 1f);

        SetPillColor(easyDifficultyButton, active == DifficultyLevel.Easy ? easyActive : idleBg);
        SetPillColor(mediumDifficultyButton, active == DifficultyLevel.Medium ? medActive : idleBg);
        SetPillColor(hardDifficultyButton, active == DifficultyLevel.Hard ? hardActive : idleBg);

        SetLabel(difficultyDescriptionText, DifficultyManager.GetPersianDescription(active));

        if (hudDifficultyBadgeText != null)
        {
            SetLabel(hudDifficultyBadgeText, $"درجه سختی: {DifficultyManager.GetPersianLabel(active)}");
            hudDifficultyBadgeText.color = active == DifficultyLevel.Easy
                ? new Color(0.42f, 0.94f, 0.56f)
                : (active == DifficultyLevel.Hard ? new Color(1f, 0.45f, 0.38f) : new Color(0.95f, 0.78f, 0.36f));
        }
    }

    private void RefreshDurationVisuals()
    {
        if (durationPresetButtons == null || durationPresetSeconds == null) return;
        float selected = gameManager != null ? gameManager.MissionDurationSeconds : 60f;
        Color idleBg = new Color(0.14f, 0.17f, 0.16f, 0.92f);
        Color activeBg = new Color(0.74f, 0.54f, 0.16f, 1f);

        int count = Mathf.Min(durationPresetButtons.Length, durationPresetSeconds.Length);
        for (int i = 0; i < count; i++)
        {
            bool isSelected = Mathf.Abs(durationPresetSeconds[i] - selected) < 1f;
            SetPillColor(durationPresetButtons[i], isSelected ? activeBg : idleBg);
        }
    }

    private void RefreshHudTimerDisplay()
    {
        if (hudTimerText == null || gameManager == null) return;
        if (gameManager.State == GameState.Playing && !EnemyMachineGunVehicle.IsBossEncounterActive
            && chunkManager != null && chunkManager.IsFinishQueuedOrSpawned)
        {
            if (lastTimerMode != 2)
            {
                lastTimerMode = 2;
                SetLabel(hudTimerText, "به سوی باند فرود!");
                hudTimerText.color = new Color(0.36f, 0.96f, 0.56f);
            }
            return;
        }
        float remaining = gameManager.State == GameState.Waiting
            ? gameManager.MissionDurationSeconds
            : gameManager.RemainingTimeSeconds;

        int secs = Mathf.CeilToInt(Mathf.Max(0f, remaining));
        if (lastTimerMode != 1 || secs != lastTimerSecs)
        {
            lastTimerMode = 1;
            lastTimerSecs = secs;
            SetLabel(hudTimerText, $"زمان: {secs} ثانیه");
        }

        if (gameManager.State == GameState.Playing && secs <= 6)
            hudTimerText.color = Color.Lerp(new Color(0.32f, 0.98f, 0.56f), new Color(1f, 0.90f, 0.36f), Mathf.PingPong(Time.time * 4.5f, 1f));
        else if (gameManager.State == GameState.Playing && EnemyMachineGunVehicle.IsBossEncounterActive)
            hudTimerText.color = new Color(1f, 0.78f, 0.34f);
        else if (gameManager.State == GameState.Playing && secs <= 15)
            hudTimerText.color = new Color(1f, 0.84f, 0.28f);
        else
            hudTimerText.color = Color.white;
    }

    private static void SetPillColor(Button btn, Color col)
    {
        if (btn == null) return;
        Image img = btn.GetComponent<Image>();
        if (img != null) img.color = col;
    }

    private void OnGameStarted()
    {
        if (startPanel != null) startPanel.SetActive(false);
        if (hudPanel != null) hudPanel.SetActive(true);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);
        RefreshDifficultyVisuals();
        RefreshHudTimerDisplay();
        SetLabel(missionProgressText, "اهداف نظامی را منهدم کنید و به خط پایان برسید");
    }

    private void OnLandingStarted(Transform _)
    {
        if (missileWarningObj != null) missileWarningObj.SetActive(false);
        if (missionProgressFillBar != null) missionProgressFillBar.fillAmount = 1f;
        if (hudTimerText != null)
        {
            SetLabel(hudTimerText, "در حال فرود...");
            hudTimerText.color = new Color(0.36f, 0.98f, 0.58f);
        }
        SetLabel(finishDistanceText, "فرود روی باند پایان");
    }

    private void OnTargetDestroyed(int totalDestroyed)
    {
        SetLabel(missionProgressText, $"اهداف منهدم‌شده: {totalDestroyed}");
    }

    private void OnPauseChanged(bool paused)
    {
        if (pausePanel != null) pausePanel.SetActive(paused);
    }

    private void OnScoreChanged(int score)
    {
        SetLabel(scoreText, $"امتیاز: {score}");
    }

    private void OnHealthChanged(float current, float max)
    {
        float norm = max > 0.01f ? Mathf.Clamp01(current / max) : 0f;
        int pct = Mathf.CeilToInt(norm * 100f);
        bool regen = playerHealth != null && playerHealth.IsRegenerating;
        if (pct != lastHealthPct || regen != lastHealthRegen)
        {
            lastHealthPct = pct;
            lastHealthRegen = regen;
            SetLabel(healthPercentText, regen ? $"سلامت: {pct}% (در حال ترمیم)" : $"سلامت: {pct}%");
        }
        UpdateHealthBarVisual(norm, regen);
    }

    private void UpdateHealthBarVisual(float norm, bool regenerating)
    {
        if (healthFillBar == null) return;
        healthFillBar.fillAmount = Mathf.Clamp01(norm);

        Color healthy = new Color(0.24f, 0.90f, 0.46f, 1f);
        Color mid = new Color(0.96f, 0.74f, 0.20f, 1f);
        Color low = new Color(0.96f, 0.24f, 0.20f, 1f);

        Color col;
        if (norm > 0.55f)
            col = Color.Lerp(mid, healthy, (norm - 0.55f) / 0.45f);
        else
            col = Color.Lerp(low, mid, norm / 0.55f);

        if (regenerating)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f);
            col = Color.Lerp(col, new Color(0.55f, 1.0f, 0.72f, 1f), pulse * 0.35f);
        }
        else if (norm < 0.30f)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
            col = Color.Lerp(col, Color.white, pulse * 0.25f);
        }
        healthFillBar.color = col;
    }

    private void OnPlayerDamaged(float amount)
    {
        damageFlashAlpha = Mathf.Clamp(damageFlashAlpha + (amount >= 25f ? 0.38f : 0.22f), 0f, 0.42f);
        if (damageFlashImage != null)
            damageFlashImage.color = new Color(0.88f, 0.12f, 0.10f, damageFlashAlpha);
    }

    private void OnGameOver()
    {
        if (hudPanel != null) hudPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(true);
        if (gameManager != null)
        {
            SetLabel(finalScoreText, $"امتیاز نهایی: {gameManager.Score}");
            SetLabel(finalHighScoreText, $"رکورد برتر: {gameManager.HighScore}");
            string diffLbl = DifficultyManager.GetPersianLabel(difficultyManager != null ? difficultyManager.CurrentDifficulty : DifficultyLevel.Medium);
            int elapsed = Mathf.RoundToInt(gameManager.ElapsedTimeSeconds);
            SetLabel(gameOverMetaText, $"درجه سختی: {diffLbl}  |  زمان پرواز: {elapsed} ثانیه");
        }
        StartAutoRestartCountdown(gameOverAutoRestartSeconds, restartButton);
    }

    private void OnMissionCompleted()
    {
        if (hudPanel != null) hudPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (missileWarningObj != null) missileWarningObj.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(true);
        if (gameManager != null)
        {
            SetLabel(victoryScoreText, $"امتیاز نهایی: {gameManager.Score}");
            SetLabel(victoryHighScoreText, $"رکورد برتر: {gameManager.HighScore}");
            string diffLbl = DifficultyManager.GetPersianLabel(difficultyManager != null ? difficultyManager.CurrentDifficulty : DifficultyLevel.Medium);
            int elapsed = Mathf.RoundToInt(gameManager.ElapsedTimeSeconds);
            SetLabel(victoryMetaText, $"درجه سختی: {diffLbl}  |  زمان پرواز: {elapsed} ثانیه");
        }
        SetLabel(victoryKillsText, $"اهداف منهدم‌شده: {GroundStrikeTarget.TotalDestroyedCount}");
        StartAutoRestartCountdown(victoryAutoRestartSeconds, victoryRestartButton);
    }

    private void StartAutoRestartCountdown(float delaySeconds, Button targetButton)
    {
        if (autoRestartCoroutine != null)
            StopCoroutine(autoRestartCoroutine);
        autoRestartCoroutine = StartCoroutine(AutoRestartRoutine(Mathf.Max(0.5f, delaySeconds), targetButton));
    }

    private IEnumerator AutoRestartRoutine(float delaySeconds, Button targetButton)
    {
        TMP_Text btnLabel = targetButton != null ? targetButton.GetComponentInChildren<TMP_Text>() : null;
        float remaining = delaySeconds;
        while (remaining > 0f)
        {
            int secs = Mathf.CeilToInt(remaining);
            if (btnLabel != null)
                SetLabel(btnLabel, $"شروع مجدد تا {secs} ثانیه...");
            remaining -= Time.unscaledDeltaTime;
            yield return null;
        }
        autoRestartCoroutine = null;
        if (gameManager != null)
            gameManager.RestartGame(autoStartImmediately: true);
    }

    private void OnBossEncounterStarted()
    {
        SetLabel(missionProgressText, "خودروی تیرباردار در مسیر است! جاخالی دهید");
        if (missileWarningObj != null)
        {
            if (warningCoroutine != null) StopCoroutine(warningCoroutine);
            warningCoroutine = StartCoroutine(FlashCustomWarning("هشدار! خودروی تیرباردار دشمن وارد مسیر شد!", 3.0f));
        }
    }

    private void OnBossEncounterDestroyed()
    {
        SetLabel(missionProgressText, "خودروی تیرباردار منهدم شد! آماده فرود...");
        if (missileWarningObj != null)
        {
            if (warningCoroutine != null) StopCoroutine(warningCoroutine);
            warningCoroutine = StartCoroutine(FlashCustomWarning("خودروی دشمن منهدم شد! مسیر فرود باز شد", 2.2f));
        }
    }

    private void OnMissileWarning()
    {
        if (missileWarningObj == null) return;
        if (warningCoroutine != null) StopCoroutine(warningCoroutine);
        warningCoroutine = StartCoroutine(FlashCustomWarning("هشدار! موشک پدافندی شلیک شد!", 2.2f));
    }

    private IEnumerator FlashCustomWarning(string message, float duration)
    {
        missileWarningObj.SetActive(true);
        SetLabel(missileWarningText, message);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (missileWarningText != null)
                missileWarningText.color = ((int)(elapsed * 8f) % 2 == 0) ? new Color(1f, 0.25f, 0.22f, 1f) : Color.white;
            elapsed += Time.deltaTime;
            yield return null;
        }
        missileWarningObj.SetActive(false);
        warningCoroutine = null;
    }

    private static void SetLabel(TMP_Text label, string text)
    {
        if (label == null) return;
        if (label is RTLTextMeshPro rtl)
        {
            if (rtl.OriginalText != text)
                rtl.text = text;
        }
        else
        {
            label.text = text;
        }
    }
}
