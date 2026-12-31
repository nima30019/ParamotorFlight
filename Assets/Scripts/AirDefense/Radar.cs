using UnityEngine;

public class Radar : MonoBehaviour
{
    [SerializeField] private AirDefenseController airDefense;

    private bool hasDetectedPlayer;

    public void Configure(AirDefenseController controller)
    {
        airDefense = controller;
    }

    private void Awake()
    {
        if (airDefense == null)
            airDefense = GetComponentInParent<AirDefenseController>();
    }

    public void SetDetectedPlayer(bool detected)
    {
        hasDetectedPlayer = detected;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasDetectedPlayer || !other.CompareTag("Player"))
            return;

        hasDetectedPlayer = true;
        if (airDefense != null)
            airDefense.Fire();
    }
}
