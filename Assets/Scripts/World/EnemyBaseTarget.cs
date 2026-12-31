using UnityEngine;

/// <summary>
/// Tactical Enemy Base Target marker & future combat anchor (Phase 2 rocket attacks).
/// Drives a pulsing world-space red diamond + crosshair reticle above enemy compounds
/// so players clearly spot mission targets along the urban corridor.
/// </summary>
public class EnemyBaseTarget : MonoBehaviour
{
    [Header("Target Marker Visual")]
    [SerializeField] private Transform billboardRoot;
    [SerializeField] private Transform pulseRing;
    [SerializeField] private float pulseSpeed = 3.2f;
    [SerializeField] private float minVisibleDistance = 14f;
    [SerializeField] private float maxVisibleDistance = 240f;

    [Header("Combat Readiness (Phase 2 Attack System)")]
    [SerializeField] private int maxHealth = 100;
    public int CurrentHealth { get; private set; }
    public bool IsDestroyed => CurrentHealth <= 0;

    private Camera mainCam;

    public void Configure(Transform billboard, Transform ring)
    {
        billboardRoot = billboard;
        pulseRing = ring;
    }

    private void OnEnable()
    {
        CurrentHealth = maxHealth;
    }

    public void TakeDamage(int amount)
    {
        if (IsDestroyed) return;
        CurrentHealth = Mathf.Max(0, CurrentHealth - Mathf.Max(1, amount));
        if (IsDestroyed && billboardRoot != null)
            billboardRoot.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (billboardRoot == null || IsDestroyed)
            return;

        if (mainCam == null)
            mainCam = Camera.main;
        if (mainCam == null)
            return;

        Vector3 toCam = mainCam.transform.position - billboardRoot.position;
        float dist = toCam.magnitude;
        bool inFront = transform.position.z > mainCam.transform.position.z + minVisibleDistance;
        bool visible = inFront && dist <= maxVisibleDistance;

        if (billboardRoot.gameObject.activeSelf != visible)
            billboardRoot.gameObject.SetActive(visible);

        if (!visible)
            return;

        // Face camera cleanly & keep crisp readable screen size across distance
        billboardRoot.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
        float distScale = Mathf.Clamp(dist * 0.038f, 1.4f, 6.2f);
        billboardRoot.localScale = Vector3.one * distScale;

        if (pulseRing != null)
        {
            float p = 1f + Mathf.Sin(Time.time * pulseSpeed) * 0.14f;
            pulseRing.localScale = new Vector3(p, p, 1f);
        }
    }
}
