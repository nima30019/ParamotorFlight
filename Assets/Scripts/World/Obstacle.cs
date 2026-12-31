using System.Collections;
using UnityEngine;

public class Obstacle : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject crateVisual;
    [SerializeField] private Transform balloonVisual;

    [Header("Release Animation")]
    [SerializeField] private float floatUpHeight = 3.2f;
    [SerializeField] private float floatDuration = 0.85f;

    private Vector3 initialBalloonLocalPos;
    private Collider triggerCollider;

    public void Configure(GameObject crateObj, Transform balloonTransform)
    {
        crateVisual = crateObj;
        balloonVisual = balloonTransform;
    }

    private void Awake()
    {
        triggerCollider = GetComponent<Collider>();
        if (balloonVisual != null)
            initialBalloonLocalPos = balloonVisual.localPosition;
    }

    private void OnEnable()
    {
        StopAllCoroutines();
        if (balloonVisual != null)
        {
            balloonVisual.localPosition = initialBalloonLocalPos;
            balloonVisual.gameObject.SetActive(true);
        }
        if (crateVisual != null)
            crateVisual.SetActive(true);
        if (triggerCollider != null)
            triggerCollider.enabled = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player"))
            return;

        ParamotorInteraction player = other.GetComponentInParent<ParamotorInteraction>();
        if (player == null)
            return;

        player.HitObstacle();

        if (triggerCollider != null)
            triggerCollider.enabled = false;
        if (crateVisual != null)
            crateVisual.SetActive(false);

        if (balloonVisual != null)
            StartCoroutine(FloatBalloonAway());
        else
            gameObject.SetActive(false);
    }

    private IEnumerator FloatBalloonAway()
    {
        Vector3 start = initialBalloonLocalPos;
        Vector3 target = initialBalloonLocalPos + Vector3.up * floatUpHeight;
        float elapsed = 0f;
        while (elapsed < floatDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(0.05f, floatDuration)));
            balloonVisual.localPosition = Vector3.Lerp(start, target, t);
            yield return null;
        }
        gameObject.SetActive(false);
    }
}
