using System.Collections;
using UnityEngine;

public class ParamotorCameraController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ParamotorController paramotorController;
    [SerializeField] private Camera targetCamera;

    [Header("Follow & Attitude")]
    [SerializeField] private float horizontalFollowFactor = 0.58f;
    [SerializeField] private float positionSmoothness = 6.5f;
    [SerializeField] private float rollAmount = 3.8f;
    [SerializeField] private float pitchAmount = 2.4f;
    [SerializeField] private float rotationSmoothness = 5.5f;
    [SerializeField] private float bobAmount = 0.08f;
    [SerializeField] private float bobSpeed = 1.4f;

    [Header("FOV")]
    [SerializeField] private float normalFOV = 60f;
    [SerializeField] private float throttleExtraFOV = 3.5f;
    [SerializeField] private float speedBoostFOV = 70f;
    [SerializeField] private float fovSmoothSpeed = 6f;

    private Vector3 initialBasePosition;
    private Quaternion initialBaseRotation;
    private WorldMovementManager worldMovement;
    private float chaseVerticalOffset = 3.15f;
    private bool speedBoostActive;
    private float shakeMagnitude;
    private float shakeRemaining;
    private float shakeDuration;

    public void Configure(ParamotorController controller, Camera cam)
    {
        paramotorController = controller;
        targetCamera = cam;
    }

    public void SetInitialTransform(Vector3 worldPos, Quaternion worldRot)
    {
        initialBasePosition = worldPos;
        initialBaseRotation = worldRot;
        if (paramotorController != null)
            chaseVerticalOffset = Mathf.Clamp(worldPos.y - paramotorController.transform.position.y, 2.0f, 5.0f);
    }

    public void SetSpeedFOV(bool active)
    {
        speedBoostActive = active;
    }

    public void AddShake(float magnitude, float duration)
    {
        shakeMagnitude = Mathf.Max(shakeMagnitude, magnitude);
        shakeDuration = Mathf.Max(0.05f, duration);
        shakeRemaining = Mathf.Max(shakeRemaining, duration);
    }

    private void Awake()
    {
        initialBasePosition = transform.position;
        initialBaseRotation = transform.rotation;
        if (targetCamera == null)
            targetCamera = GetComponent<Camera>();
        if (targetCamera != null)
            targetCamera.fieldOfView = normalFOV;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float steer = paramotorController != null ? paramotorController.CurrentSteerNormalized : 0f;
        float throttle = paramotorController != null ? paramotorController.CurrentThrottle : 0f;
        float targetX = paramotorController != null ? paramotorController.transform.position.x * horizontalFollowFactor : 0f;
        float playerY = paramotorController != null ? paramotorController.transform.position.y : (initialBasePosition.y - chaseVerticalOffset);
        bool onGround = paramotorController != null && paramotorController.IsOnGround;
        bool isLandingOrVictory = GameManager.Instance != null &&
            (GameManager.Instance.State == GameState.Landing || GameManager.Instance.State == GameState.Victory);

        float activeYOffset = isLandingOrVictory ? Mathf.Lerp(chaseVerticalOffset, 2.45f, onGround ? 1f : 0.45f) : chaseVerticalOffset;
        float activeZ = isLandingOrVictory && onGround ? initialBasePosition.z + 0.65f : initialBasePosition.z;

        Vector3 desiredPos = new Vector3(
            initialBasePosition.x + targetX,
            Mathf.Max(1.65f, playerY + activeYOffset + (onGround ? 0f : Mathf.Sin(Time.time * bobSpeed) * bobAmount)),
            activeZ);

        if (shakeRemaining > 0f)
        {
            shakeRemaining = Mathf.Max(0f, shakeRemaining - dt);
            float damp = shakeRemaining / Mathf.Max(0.05f, shakeDuration);
            desiredPos += Random.insideUnitSphere * (shakeMagnitude * damp);
            if (shakeRemaining <= 0f) shakeMagnitude = 0f;
        }

        transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-positionSmoothness * dt));

        Quaternion desiredRot;
        if (isLandingOrVictory && paramotorController != null)
        {
            Vector3 lookTarget = new Vector3(paramotorController.transform.position.x * 0.5f, playerY + 1.15f, 0.8f);
            desiredRot = Quaternion.LookRotation((lookTarget - transform.position).normalized, Vector3.up);
        }
        else
        {
            desiredRot = initialBaseRotation * Quaternion.Euler(-throttle * pitchAmount, steer * 3.5f, -steer * rollAmount);
        }
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, 1f - Mathf.Exp(-rotationSmoothness * dt));

        if (targetCamera != null)
        {
            if (worldMovement == null) worldMovement = FindFirstObjectByType<WorldMovementManager>();
            float spd = worldMovement != null ? worldMovement.WorldSpeed : 15f;
            float speedExtraFov = Mathf.Clamp((spd - 12f) * 0.42f, -1.5f, 7.5f);
            float wantFov = speedBoostActive ? speedBoostFOV : (normalFOV + speedExtraFov + throttle * throttleExtraFOV);
            targetCamera.fieldOfView = Mathf.Lerp(targetCamera.fieldOfView, wantFov, 1f - Mathf.Exp(-fovSmoothSpeed * dt));
        }
    }
}
