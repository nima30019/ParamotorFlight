using UnityEngine;

public class Coin : MonoBehaviour
{
    [SerializeField] private int scoreValue = 10;
    [SerializeField] private float spinSpeed = 135f;

    private void Update()
    {
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player"))
            return;

        if (GameManager.Instance != null)
            GameManager.Instance.AddScore(scoreValue);

        GameEvents.RaiseCoinCollected(scoreValue);
        gameObject.SetActive(false);
    }
}
