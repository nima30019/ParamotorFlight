using System;
using UnityEngine;

public static class GameEvents
{
    public static event Action TakeoffStarted;
    public static event Action GameStarted;
    public static event Action<Transform> LandingStarted;
    public static event Action GameOver;
    public static event Action MissionCompleted;
    public static event Action<bool> PauseChanged;
    public static event Action<DifficultyLevel> DifficultyChanged;
    public static event Action<float> MissionDurationChanged;

    public static event Action<int> ScoreChanged;
    public static event Action<int> CoinCollected;
    public static event Action<int> TargetDestroyed;
    public static event Action PlaneHit;
    public static event Action<float, float> HealthChanged;
    public static event Action<float> PlayerDamaged;
    public static event Action BossEncounterStarted;
    public static event Action BossApproachingFinale;
    public static event Action BossEncounterDestroyed;

    public static event Action ShieldActivated;
    public static event Action ShieldDeactivated;
    public static event Action ShieldConsumed;

    public static event Action SpeedBoostActivated;
    public static event Action SpeedBoostDeactivated;

    public static event Action LaunchMissile;

    public static void RaiseTakeoffStarted() => TakeoffStarted?.Invoke();
    public static void RaiseGameStarted() => GameStarted?.Invoke();
    public static void RaiseLandingStarted(Transform landingPad) => LandingStarted?.Invoke(landingPad);
    public static void RaiseGameOver() => GameOver?.Invoke();
    public static void RaiseMissionCompleted() => MissionCompleted?.Invoke();
    public static void RaisePauseChanged(bool paused) => PauseChanged?.Invoke(paused);
    public static void RaiseDifficultyChanged(DifficultyLevel level) => DifficultyChanged?.Invoke(level);
    public static void RaiseMissionDurationChanged(float seconds) => MissionDurationChanged?.Invoke(seconds);
    public static void RaiseScoreChanged(int score) => ScoreChanged?.Invoke(score);
    public static void RaiseCoinCollected(int amount) => CoinCollected?.Invoke(amount);
    public static void RaiseTargetDestroyed(int totalCount) => TargetDestroyed?.Invoke(totalCount);
    public static void RaisePlaneHit() => PlaneHit?.Invoke();
    public static void RaiseHealthChanged(float current, float max) => HealthChanged?.Invoke(current, max);
    public static void RaisePlayerDamaged(float amount) => PlayerDamaged?.Invoke(amount);
    public static void RaiseBossEncounterStarted() => BossEncounterStarted?.Invoke();
    public static void RaiseBossApproachingFinale() => BossApproachingFinale?.Invoke();
    public static void RaiseBossEncounterDestroyed() => BossEncounterDestroyed?.Invoke();
    public static void RaiseShieldActivated() => ShieldActivated?.Invoke();
    public static void RaiseShieldDeactivated() => ShieldDeactivated?.Invoke();
    public static void RaiseShieldConsumed() => ShieldConsumed?.Invoke();
    public static void RaiseSpeedBoostActivated() => SpeedBoostActivated?.Invoke();
    public static void RaiseSpeedBoostDeactivated() => SpeedBoostDeactivated?.Invoke();
    public static void RaiseLaunchMissile() => LaunchMissile?.Invoke();
}
