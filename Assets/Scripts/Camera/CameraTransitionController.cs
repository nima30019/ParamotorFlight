using System.Collections;
using UnityEngine;

public class CameraTransitionController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform gameplayPoint;
    [SerializeField] private Transform playerTransform;
    [SerializeField] private ParamotorCameraController cameraController;
    [SerializeField] private GameManager gameManager;

    [Header("Transition (Synced with Ground Takeoff & Climb!)")]
    [SerializeField] private float moveDuration = 2.38f;
    [SerializeField] private float chaseHeightOffset = 3.15f;

    private Coroutine transitionCoroutine;

    public void Configure(Transform targetPoint, ParamotorCameraController camCtrl, GameManager gm, Transform player = null)
    {
        gameplayPoint = targetPoint;
        cameraController = camCtrl;
        gameManager = gm;
        playerTransform = player;
    }

    private void Awake()
    {
        if (cameraController == null)
            cameraController = GetComponent<ParamotorCameraController>();
        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();
        if (playerTransform == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null) playerTransform = pObj.transform;
        }

        if (cameraController != null)
            cameraController.enabled = false;
    }

    public void StartGameTransition()
    {
        if (transitionCoroutine != null)
            return;

        if (gameManager != null)
            gameManager.BeginTakeoff();

        if (gameplayPoint == null)
        {
            if (gameManager != null) gameManager.StartGame();
            if (cameraController != null) cameraController.enabled = true;
            return;
        }

        if (cameraController != null)
            cameraController.enabled = false;

        transitionCoroutine = StartCoroutine(MoveToGameplay());
    }

    private IEnumerator MoveToGameplay()
    {
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        Vector3 finalTargetPos = gameplayPoint.position;
        Quaternion targetRot = gameplayPoint.rotation;

        bool startInFront = startPos.z > 0f;
        float arcSide = startPos.x >= 0f ? 1f : -1f;

        float elapsed = 0f;

        while (elapsed < moveDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.2f, moveDuration));
            float smooth = Mathf.SmoothStep(0f, 1f, progress);

            // Track live climbing altitude so the camera rises cinematically with the paramotor from the Start Runway!
            float livePlayerY = playerTransform != null ? playerTransform.position.y : (finalTargetPos.y - chaseHeightOffset);
            Vector3 liveTargetPos = new Vector3(finalTargetPos.x, livePlayerY + chaseHeightOffset, finalTargetPos.z);

            Vector3 arcControl = startInFront
                ? new Vector3(arcSide * Mathf.Max(6.4f, Mathf.Abs(startPos.x) + 4.1f), Mathf.Lerp(startPos.y + 1.2f, liveTargetPos.y + 0.6f, smooth), (startPos.z + liveTargetPos.z) * 0.5f + 0.6f)
                : new Vector3(startPos.x * 0.72f, Mathf.Max(startPos.y, liveTargetPos.y) + 0.45f, Mathf.Lerp(startPos.z, liveTargetPos.z, 0.65f));

            float u = 1f - smooth;
            Vector3 bezierPos = u * u * startPos + 2f * u * smooth * arcControl + smooth * smooth * liveTargetPos;
            bezierPos.y = Mathf.Max(1.45f, bezierPos.y);
            transform.position = bezierPos;

            if (startInFront)
            {
                Vector3 focus = new Vector3(0f, livePlayerY + 1.35f, 0.25f);
                Quaternion lookAtCraft = Quaternion.LookRotation((focus - bezierPos).normalized, Vector3.up);
                transform.rotation = smooth < 0.55f
                    ? Quaternion.Slerp(startRot, lookAtCraft, smooth / 0.55f)
                    : Quaternion.Slerp(lookAtCraft, targetRot, (smooth - 0.55f) / 0.45f);
            }
            else
            {
                transform.rotation = Quaternion.Slerp(startRot, targetRot, smooth);
            }

            yield return null;
        }

        transform.SetPositionAndRotation(finalTargetPos, targetRot);

        if (gameManager != null)
            gameManager.StartGame();

        if (cameraController != null)
        {
            cameraController.SetInitialTransform(finalTargetPos, targetRot);
            cameraController.enabled = true;
        }

        transitionCoroutine = null;
    }
}
