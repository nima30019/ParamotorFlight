using System.Collections;
using UnityEngine;

public class ShieldController : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private float shieldDuration = 7.5f;
    [SerializeField] private float visualLeadTime = 0.25f;

    [Header("Visual")]
    [SerializeField] private GameObject shieldVisual;
    [SerializeField] private Vector3 shieldTargetScale = new Vector3(4.2f, 4.0f, 3.6f);
    [SerializeField] private float scaleDuration = 0.25f;

    private float remainingTime;
    private Coroutine scaleCoroutine;
    private bool visualDeactivated;
    private Material shieldMat;

    public bool IsActive => remainingTime > 0f;
    public float RemainingTime => Mathf.Max(0f, remainingTime);
    public float Duration => shieldDuration;

    public void Configure(GameObject visual, Vector3 scale)
    {
        shieldVisual = visual;
        shieldTargetScale = scale;
    }

    private void Awake()
    {
        if (shieldVisual == null)
            return;

        Renderer r = shieldVisual.GetComponent<Renderer>();
        if (r != null)
            shieldMat = r.material;

        shieldVisual.transform.localScale = Vector3.zero;
        shieldVisual.SetActive(false);
    }

    private void Update()
    {
        if (!IsActive)
            return;

        remainingTime -= Time.deltaTime;

        if (shieldVisual != null && shieldVisual.activeSelf && shieldMat != null)
        {
            float pulse = remainingTime < 2.2f ? (0.5f + 0.5f * Mathf.Sin(Time.time * 16f)) : 0f;
            Color c = Color.Lerp(new Color(0.18f, 0.88f, 1f, 0.22f), new Color(1f, 0.65f, 0.15f, 0.34f), pulse);
            if (shieldMat.HasProperty("_BaseColor"))
                shieldMat.SetColor("_BaseColor", c);
        }

        if (!visualDeactivated && remainingTime <= visualLeadTime)
        {
            visualDeactivated = true;
            AnimateScale(shieldVisual != null ? shieldVisual.transform.localScale : Vector3.zero, Vector3.zero, deactivateAtEnd: true);
        }

        if (remainingTime <= 0f)
        {
            remainingTime = 0f;
            DeactivateShield();
        }
    }

    public void Activate()
    {
        bool wasActive = IsActive;
        remainingTime = shieldDuration;
        visualDeactivated = false;

        if (shieldVisual != null)
        {
            shieldVisual.SetActive(true);
            AnimateScale(wasActive ? shieldVisual.transform.localScale : Vector3.zero, shieldTargetScale, deactivateAtEnd: false);
        }

        GameEvents.RaiseShieldActivated();
    }

    public void Consume()
    {
        if (!IsActive)
            return;

        remainingTime = 0f;
        GameEvents.RaiseShieldConsumed();
        DeactivateShield();
    }

    private void DeactivateShield()
    {
        if (shieldVisual != null)
            AnimateScale(shieldVisual.transform.localScale, Vector3.zero, deactivateAtEnd: true);
        GameEvents.RaiseShieldDeactivated();
    }

    private void AnimateScale(Vector3 from, Vector3 to, bool deactivateAtEnd)
    {
        if (shieldVisual == null) return;
        if (scaleCoroutine != null) StopCoroutine(scaleCoroutine);
        scaleCoroutine = StartCoroutine(ScaleRoutine(from, to, deactivateAtEnd));
    }

    private IEnumerator ScaleRoutine(Vector3 from, Vector3 to, bool deactivateAtEnd)
    {
        float elapsed = 0f;
        while (elapsed < scaleDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(0.01f, scaleDuration)));
            shieldVisual.transform.localScale = Vector3.Lerp(from, to, t);
            yield return null;
        }
        shieldVisual.transform.localScale = to;
        if (deactivateAtEnd)
            shieldVisual.SetActive(false);
        scaleCoroutine = null;
    }
}
