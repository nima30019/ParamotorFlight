using UnityEngine;

/// <summary>
/// Attached to the Finish Archway trigger volume at the entry of Steppe_FinishChunk.prefab.
/// Initiates the smooth cinematic Landing Glide onto the H landing pad when the Paramotor crosses the gate!
/// </summary>
public class FinishLineTrigger : MonoBehaviour
{
    [SerializeField] private Transform landingPadTarget;

    private bool triggered;

    public Transform LandingPadTarget => landingPadTarget;

    public void Configure(Transform padTarget)
    {
        landingPadTarget = padTarget;
    }

    private void OnEnable()
    {
        triggered = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (triggered || !other.CompareTag("Player"))
            return;

        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
            return;

        triggered = true;
        if (landingPadTarget != null)
            GameManager.Instance.BeginLanding(landingPadTarget);
        else
            GameManager.Instance.CompleteMission();
    }
}
