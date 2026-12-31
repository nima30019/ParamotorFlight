using UnityEngine;

/// <summary>
/// Spins the separated 4-blade rear pusher propeller smoothly around its local hub axis.
/// Scales RPM dynamically from idle (Start menu) -> cruise -> manual throttle -> Speed Boost!
/// </summary>
public class PropellerController : MonoBehaviour
{
    [Header("Propeller Transform & Axis")]
    [SerializeField] private Transform propeller;
    [SerializeField] private Vector3 localSpinAxis = Vector3.up;

    [Header("RPM Tuning (Degrees Per Second)")]
    [SerializeField] private float idleDegPerSec = 680f;
    [SerializeField] private float cruiseDegPerSec = 1950f;
    [SerializeField] private float throttleBonusDegPerSec = 850f;
    [SerializeField] private float boostBonusDegPerSec = 1350f;
    [SerializeField] private float rpmSmoothRate = 5.5f;

    [Header("References")]
    [SerializeField] private ParamotorController paramotorController;
    [SerializeField] private SpeedPowerUpController speedPowerUp;

    public float CurrentDegPerSec { get; private set; }

    public void Configure(Transform propTransform, Vector3 spinAxis, ParamotorController controller, SpeedPowerUpController boost)
    {
        propeller = propTransform;
        localSpinAxis = spinAxis.sqrMagnitude > 0.001f ? spinAxis.normalized : Vector3.up;
        paramotorController = controller;
        speedPowerUp = boost;
    }

    private void Awake()
    {
        if (propeller == null)
            propeller = transform;
        if (paramotorController == null)
            paramotorController = GetComponentInParent<ParamotorController>();
        if (speedPowerUp == null)
            speedPowerUp = GetComponentInParent<SpeedPowerUpController>();
        CurrentDegPerSec = idleDegPerSec;
    }

    private void Update()
    {
        if (propeller == null)
            return;

        float dt = Time.deltaTime;
        if (dt <= 0f)
            return;

        GameState st = GameManager.Instance != null ? GameManager.Instance.State : GameState.Waiting;
        bool isPlaying = st == GameState.Playing;
        bool isTakeoff = st == GameState.TakingOff;
        bool isLanding = st == GameState.Landing;
        float throttle = paramotorController != null ? paramotorController.CurrentThrottle : 0f;
        bool boosting = speedPowerUp != null && speedPowerUp.IsActive;

        float targetRpm = isTakeoff
            ? cruiseDegPerSec + 480f
            : (isPlaying
                ? cruiseDegPerSec + throttle * throttleBonusDegPerSec + (boosting ? boostBonusDegPerSec : 0f)
                : (isLanding
                    ? (paramotorController != null && paramotorController.IsOnGround ? idleDegPerSec * 0.45f : idleDegPerSec + 320f)
                    : idleDegPerSec * 0.65f));

        CurrentDegPerSec = Mathf.Lerp(CurrentDegPerSec, targetRpm, 1f - Mathf.Exp(-rpmSmoothRate * dt));
        propeller.Rotate(localSpinAxis, CurrentDegPerSec * dt, Space.Self);
    }
}
