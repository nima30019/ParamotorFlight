using UnityEngine;

public class ShieldPickup : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player"))
            return;

        ShieldController shield = other.GetComponentInParent<ShieldController>();
        if (shield != null)
            shield.Activate();

        gameObject.SetActive(false);
    }
}
