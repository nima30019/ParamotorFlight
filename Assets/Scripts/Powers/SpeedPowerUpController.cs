using System.Collections;
using UnityEngine;

public class SpeedPowerUpController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WorldMovementManager worldMovement;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private ParamotorCameraController cameraController;
    [SerializeField] private ParticleSystem speedLinesParticle;

    [Header("Settings")]
    [SerializeField] private float duration = 5.5f;
    [SerializeField] private float speedMultiplier = 1.55f;
    [SerializeField] private int completionBonusScore = 50;
    [SerializeField] private float transitionDuration = 0.25f;

    private float remainingTime;
    private Coroutine boostCoroutine;
    private Coroutine speedLerpCoroutine;
    private float baseEmissionRate = 12f;

    public bool IsActive { get; private set; }
    public float RemainingTime => Mathf.Max(0f, remainingTime);
    public float Duration => duration;

    public void Configure(WorldMovementManager movement, GameManager gm, ParamotorCameraController cam, ParticleSystem linesPs)
    {
        worldMovement = movement;
        gameManager = gm;
        cameraController = cam;
        speedLinesParticle = linesPs;
    }

    private void Awake()
    {
        if (worldMovement == null) worldMovement = FindFirstObjectByType<WorldMovementManager>();
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (cameraController == null) cameraController = FindFirstObjectByType<ParamotorCameraController>();
        if (speedLinesParticle != null)
            baseEmissionRate = speedLinesParticle.emission.rateOverTime.constant;
    }

    public void Activate()
    {
        if (IsActive)
        {
            remainingTime = duration;
            GameEvents.RaiseSpeedBoostActivated();
            return;
        }

        IsActive = true;
        remainingTime = duration;
        SetSpeedLinesRate(3.0f);

        if (cameraController != null)
            cameraController.SetSpeedFOV(true);

        GameEvents.RaiseSpeedBoostActivated();

        if (speedLerpCoroutine != null) StopCoroutine(speedLerpCoroutine);
        if (worldMovement != null)
            speedLerpCoroutine = StartCoroutine(LerpSpeedMultiplier(worldMovement.SpeedMultiplier, speedMultiplier));

        if (boostCoroutine != null) StopCoroutine(boostCoroutine);
        boostCoroutine = StartCoroutine(BoostTimerRoutine());
    }

    private IEnumerator BoostTimerRoutine()
    {
        while (remainingTime > 0f)
        {
            remainingTime -= Time.deltaTime;
            yield return null;
        }

        IsActive = false;
        remainingTime = 0f;
        boostCoroutine = null;

        GameEvents.RaiseSpeedBoostDeactivated();
        SetSpeedLinesRate(1.0f);

        if (cameraController != null)
            cameraController.SetSpeedFOV(false);

        if (speedLerpCoroutine != null) StopCoroutine(speedLerpCoroutine);
        if (worldMovement != null)
            speedLerpCoroutine = StartCoroutine(LerpSpeedMultiplier(worldMovement.SpeedMultiplier, 1f));

        if (gameManager != null && gameManager.State == GameState.Playing)
            gameManager.AddScore(completionBonusScore);
    }

    private IEnumerator LerpSpeedMultiplier(float from, float to)
    {
        float elapsed = 0f;
        while (elapsed < transitionDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(0.01f, transitionDuration)));
            worldMovement.SetSpeedMultiplier(Mathf.Lerp(from, to, t));
            yield return null;
        }
        worldMovement.SetSpeedMultiplier(to);
        speedLerpCoroutine = null;
    }

    private void SetSpeedLinesRate(float mult)
    {
        if (speedLinesParticle == null) return;
        var em = speedLinesParticle.emission;
        em.rateOverTime = baseEmissionRate * mult;
    }
}
