using UnityEngine;

/// <summary>
/// Predictive SAM Missile (matches Endless-Flying-Pro Missile.cs):
/// Guides toward the Paramotor up to guidancePercent (82%) of initial range, then locks direction
/// so timely steering-wheel evasion dodges it cleanly!
/// </summary>
public class Missile : MonoBehaviour
{
    [Header("Flight")]
    [SerializeField] private float speed = 34f;
    [SerializeField] private float rotationSpeed = 4.5f;
    [SerializeField] private float maxTurnSpeed = 160f;
    [SerializeField, Range(0f, 1f)] private float guidancePercent = 0.80f;
    [SerializeField] private float maxPredictionTime = 0.35f;
    [SerializeField] private float maxLifetime = 6.0f;

    [Header("Reset")]
    [SerializeField] private Vector3 initialLocalPosition = new Vector3(0f, 2.2f, 0f);
    [SerializeField] private Vector3 initialLocalEuler = new Vector3(-35f, 180f, 0f);
    [SerializeField] private TrailRenderer smokeTrail;

    private Transform target;
    private Vector3 targetLastPos;
    private Vector3 targetVel;
    private Vector3 launchPos;
    private Vector3 lockedDirection;
    private float initialDistance;
    private float currentTurnSpeed;
    private float aliveTimer;
    private bool isLocked;
    private bool isMoving;

    public void Configure(Vector3 localStart, Vector3 localEuler, TrailRenderer trail)
    {
        initialLocalPosition = localStart;
        initialLocalEuler = localEuler;
        smokeTrail = trail;
    }

    public void SetTarget(Transform playerTransform)
    {
        if (playerTransform == null) return;
        target = playerTransform;
        launchPos = transform.position;
        initialDistance = Mathf.Max(5f, Vector3.Distance(launchPos, target.position + Vector3.up * 1.1f));
        targetLastPos = target.position;
        targetVel = Vector3.zero;
        currentTurnSpeed = 0f;
        aliveTimer = 0f;
        isLocked = false;
        isMoving = true;

        if (smokeTrail != null)
        {
            smokeTrail.Clear();
            smokeTrail.emitting = true;
        }
    }

    public void StopAndReset()
    {
        isMoving = false;
        isLocked = false;
        target = null;
        targetVel = Vector3.zero;
        currentTurnSpeed = 0f;
        aliveTimer = 0f;
        transform.localPosition = initialLocalPosition;
        transform.localRotation = Quaternion.Euler(initialLocalEuler);
        lockedDirection = transform.forward;
        if (smokeTrail != null)
        {
            smokeTrail.emitting = false;
            smokeTrail.Clear();
        }
    }

    private void Update()
    {
        if (!isMoving)
            return;

        aliveTimer += Time.deltaTime;
        if (aliveTimer >= maxLifetime)
        {
            isMoving = false;
            gameObject.SetActive(false);
            return;
        }

        if (isLocked || target == null)
        {
            transform.position += lockedDirection * (speed * Time.deltaTime);
            return;
        }

        float traveled = Vector3.Distance(launchPos, transform.position);
        if (traveled / initialDistance >= guidancePercent)
        {
            lockedDirection = transform.forward.normalized;
            isLocked = true;
            return;
        }

        if (Time.deltaTime > 0.0001f)
        {
            targetVel = (target.position - targetLastPos) / Time.deltaTime;
            targetLastPos = target.position;
        }

        Vector3 aimCenter = target.position + Vector3.up * 1.1f;
        float dist = Vector3.Distance(transform.position, aimCenter);
        float predT = Mathf.Clamp(dist / Mathf.Max(1f, speed), 0f, maxPredictionTime);
        Vector3 predicted = aimCenter + targetVel * predT;
        Vector3 dir = (predicted - transform.position).normalized;

        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir);
            float angle = Quaternion.Angle(transform.rotation, targetRot);
            float wantTurn = Mathf.Lerp(0f, maxTurnSpeed, Mathf.Clamp01(angle / 90f));
            currentTurnSpeed = Mathf.Lerp(currentTurnSpeed, wantTurn, rotationSpeed * Time.deltaTime);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, currentTurnSpeed * Time.deltaTime);
        }

        transform.position += transform.forward * (speed * Time.deltaTime);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isMoving || !other.CompareTag("Player"))
            return;

        ParamotorInteraction player = other.GetComponentInParent<ParamotorInteraction>();
        if (player != null)
            player.HitObstacle();

        isMoving = false;
        target = null;
        if (smokeTrail != null) smokeTrail.emitting = false;
        gameObject.SetActive(false);
    }
}
