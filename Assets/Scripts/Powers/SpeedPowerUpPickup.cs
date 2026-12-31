using UnityEngine;

public class SpeedPowerUpPickup : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player"))
            return;

        SpeedPowerUpController boost = other.GetComponentInParent<SpeedPowerUpController>();
        if (boost != null)
            boost.Activate();

        gameObject.SetActive(false);
    }
}
