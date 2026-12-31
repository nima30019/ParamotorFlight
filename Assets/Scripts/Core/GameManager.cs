using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState
{
    Waiting,
    TakingOff,
    Playing,
    Paused,
    Landing,
    GameOver,
    Victory
}

public class GameManager : MonoBehaviour
{
    private const string HighScoreKey = "ParamotorFlight_HighScore";
    private const string DurationPrefKey = "ParamotorFlight_MissionDuration";

    public static GameManager Instance { get; private set; }
    public static bool AutoStartOnNextLoad { get; private set; }

    public static bool ConsumeAutoStartFlag()
    {
        bool val = AutoStartOnNextLoad;
        AutoStartOnNextLoad = false;
        return val;
    }

    public int Score { get; private set; }
    public int HighScore { get; private set; }
    public float DistanceMeters { get; private set; }
    public float ElapsedTimeSeconds { get; private set; }
    public float MissionDurationSeconds => missionDurationSeconds;
    public bool UseMissionTimer => enableMissionTimer && missionDurationSeconds > 1f;
    public float RemainingTimeSeconds => UseMissionTimer ? Mathf.Max(0f, missionDurationSeconds - ElapsedTimeSeconds) : 0f;
    public float TimeProgress01 => UseMissionTimer ? Mathf.Clamp01(ElapsedTimeSeconds / Mathf.Max(1f, missionDurationSeconds)) : 0f;
    public GameState State { get; private set; } = GameState.Waiting;

    [Header("References")]
    [SerializeField] private WorldMovementManager worldMovement;
    [SerializeField] private DifficultyManager difficultyManager;
    [SerializeField] private ChunkManager chunkManager;
    [SerializeField] private EnemyMachineGunVehicle bossVehicle;

    [Header("Scoring")]
    [SerializeField] private float distanceScoreInterval = 12f;
    [SerializeField] private int missionCompleteBonus = 100;

    [Header("Mission Countdown Timer")]
    [SerializeField] private bool enableMissionTimer = true;
    [SerializeField] private float missionDurationSeconds = 60f;

    private float distanceScoreAccumulator;

    private void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        State = GameState.Waiting;
        Score = 0;
        DistanceMeters = 0f;
        ElapsedTimeSeconds = 0f;
        distanceScoreAccumulator = 0f;
        HighScore = PlayerPrefs.GetInt(HighScoreKey, 0);

        float savedDuration = PlayerPrefs.GetFloat(DurationPrefKey, missionDurationSeconds);
        missionDurationSeconds = Mathf.Clamp(savedDuration, 15f, 300f);

        if (worldMovement == null)
            worldMovement = FindFirstObjectByType<WorldMovementManager>();
        if (difficultyManager == null)
            difficultyManager = FindFirstObjectByType<DifficultyManager>();
        if (chunkManager == null)
            chunkManager = FindFirstObjectByType<ChunkManager>();
        if (bossVehicle == null)
            bossVehicle = FindFirstObjectByType<EnemyMachineGunVehicle>(FindObjectsInactive.Include);
        if (FindFirstObjectByType<GameMusicController>() == null)
            gameObject.AddComponent<GameMusicController>();
    }

    private void OnEnable()
    {
        GameEvents.BossEncounterDestroyed += OnBossEncounterDestroyed;
    }

    private void OnDisable()
    {
        GameEvents.BossEncounterDestroyed -= OnBossEncounterDestroyed;
    }

    private void OnBossEncounterDestroyed()
    {
        if (State != GameState.Playing)
            return;

        // Only force-queue Finish Chunk when we are already near the end of the mission;
        // if destroyed earlier, let the mission timer smoothly bring in Steppe_FinishChunk from the horizon!
        float finWindow = bossVehicle != null ? bossVehicle.DestroyBeforeEndSeconds + 4f : 10f;
        if (!UseMissionTimer || RemainingTimeSeconds <= finWindow)
        {
            if (chunkManager != null)
                chunkManager.QueueFinishChunkAtHorizon();
            else
                CompleteMission();
        }
    }

    public void SetMissionDuration(float seconds, bool savePreference = true)
    {
        missionDurationSeconds = Mathf.Clamp(seconds, 15f, 300f);
        if (savePreference)
        {
            PlayerPrefs.SetFloat(DurationPrefKey, missionDurationSeconds);
            PlayerPrefs.Save();
        }
        GameEvents.RaiseMissionDurationChanged(missionDurationSeconds);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        Time.timeScale = 1f;
    }

    private void Update()
    {
        if (State != GameState.Playing || worldMovement == null || !worldMovement.IsMovementEnabled)
            return;

        ElapsedTimeSeconds += Time.deltaTime;
        float step = worldMovement.WorldSpeed * Time.deltaTime;
        DistanceMeters += step;
        distanceScoreAccumulator += step;

        if (distanceScoreAccumulator >= distanceScoreInterval)
        {
            int pts = Mathf.FloorToInt(distanceScoreAccumulator / distanceScoreInterval);
            distanceScoreAccumulator -= pts * distanceScoreInterval;
            AddScore(pts);
        }

        if (UseMissionTimer)
        {
            if (bossVehicle != null && bossVehicle.ShouldTriggerNow(ElapsedTimeSeconds, RemainingTimeSeconds, missionDurationSeconds))
            {
                bossVehicle.BeginEncounter();
            }

            // Trigger MRAP finale destruction right before entering the Finish landing approach (time OR distance)!
            bool finishApproaching = chunkManager != null && chunkManager.IsFinishChunkSpawned && chunkManager.RemainingFinishMeters <= 105f;
            if (bossVehicle != null && bossVehicle.IsAliveAndFighting
                && (RemainingTimeSeconds <= bossVehicle.DestroyBeforeEndSeconds || finishApproaching))
            {
                bossVehicle.TriggerFinaleDestruction();
            }

            // Keep live mission timer ticking during the entire MRAP escort; only clamp at 1s once Finish Strip is emerging ahead!
            if (chunkManager != null && chunkManager.IsFinishQueuedOrSpawned && !EnemyMachineGunVehicle.IsBossEncounterActive)
            {
                ElapsedTimeSeconds = Mathf.Min(ElapsedTimeSeconds, Mathf.Max(0f, missionDurationSeconds - 1f));
            }
            else if (ElapsedTimeSeconds >= missionDurationSeconds)
            {
                if (bossVehicle != null && bossVehicle.IsAliveAndFighting)
                    bossVehicle.TriggerFinaleDestruction();

                if (chunkManager != null && chunkManager.HasFinishGoal)
                    chunkManager.QueueFinishChunkAtHorizon();
                else
                    CompleteMission();
            }
        }
    }

    public void BeginTakeoff()
    {
        if (State != GameState.Waiting)
            return;

        Time.timeScale = 1f;
        ElapsedTimeSeconds = 0f;
        DistanceMeters = 0f;
        distanceScoreAccumulator = 0f;
        State = GameState.TakingOff;
        GameEvents.RaiseTakeoffStarted();
    }

    public void StartGame()
    {
        if (State != GameState.Waiting && State != GameState.TakingOff)
            return;

        Time.timeScale = 1f;
        ElapsedTimeSeconds = 0f;
        DistanceMeters = 0f;
        distanceScoreAccumulator = 0f;
        State = GameState.Playing;
        GameEvents.RaiseGameStarted();
    }

    public void BeginLanding(Transform landingPadTarget)
    {
        if (State != GameState.Playing)
            return;

        Time.timeScale = 1f;
        State = GameState.Landing;
        GameEvents.RaiseLandingStarted(landingPadTarget);
    }

    public void AddScore(int amount)
    {
        if (State != GameState.Playing || amount <= 0)
            return;

        float mult = difficultyManager != null ? difficultyManager.ScoreMultiplier : 1f;
        int scaled = Mathf.Max(1, Mathf.RoundToInt(amount * mult));

        Score += scaled;
        if (Score > HighScore)
        {
            HighScore = Score;
            PlayerPrefs.SetInt(HighScoreKey, HighScore);
        }

        GameEvents.RaiseScoreChanged(Score);
    }

    public void TogglePause()
    {
        if (State == GameState.Playing)
        {
            State = GameState.Paused;
            Time.timeScale = 0f;
            GameEvents.RaisePauseChanged(true);
        }
        else if (State == GameState.Paused)
        {
            State = GameState.Playing;
            Time.timeScale = 1f;
            GameEvents.RaisePauseChanged(false);
        }
    }

    public void GameOver()
    {
        if (State != GameState.Playing && State != GameState.Paused)
            return;

        Time.timeScale = 1f;
        State = GameState.GameOver;
        if (Score >= HighScore)
        {
            PlayerPrefs.SetInt(HighScoreKey, HighScore);
            PlayerPrefs.Save();
        }

        GameEvents.RaiseGameOver();
    }

    public void CompleteMission()
    {
        if (State != GameState.Playing && State != GameState.Landing)
            return;

        if (missionCompleteBonus > 0)
        {
            float mult = difficultyManager != null ? difficultyManager.ScoreMultiplier : 1f;
            int bonus = Mathf.Max(1, Mathf.RoundToInt(missionCompleteBonus * mult));
            Score += bonus;
            if (Score > HighScore)
            {
                HighScore = Score;
                PlayerPrefs.SetInt(HighScoreKey, HighScore);
            }
            GameEvents.RaiseScoreChanged(Score);
        }

        Time.timeScale = 1f;
        State = GameState.Victory;
        if (Score >= HighScore)
        {
            PlayerPrefs.SetInt(HighScoreKey, HighScore);
            PlayerPrefs.Save();
        }

        GameEvents.RaiseMissionCompleted();
    }

    public void RestartGame(bool autoStartImmediately = true)
    {
        AutoStartOnNextLoad = autoStartImmediately;
        Time.timeScale = 1f;
        Scene current = SceneManager.GetActiveScene();
        SceneManager.LoadScene(current.buildIndex);
    }
}
