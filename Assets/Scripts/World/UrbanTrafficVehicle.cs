using UnityEngine;

/// <summary>
/// Lightweight boulevard vehicle motion (yellow taxis, white sedans) gliding along
/// the urban avenue lanes beneath the paramotor and looping cleanly inside its chunk.
/// </summary>
public class UrbanTrafficVehicle : MonoBehaviour
{
    [SerializeField] private float laneSpeed = 5.5f;
    [SerializeField] private float minLocalZ = -28f;
    [SerializeField] private float maxLocalZ = 28f;

    public void Configure(float speed, float minZ, float maxZ)
    {
        laneSpeed = speed;
        minLocalZ = minZ;
        maxLocalZ = maxZ;
    }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused)
            return;

        Vector3 lp = transform.localPosition;
        lp.z += laneSpeed * Time.deltaTime;
        if (lp.z > maxLocalZ) lp.z = minLocalZ;
        else if (lp.z < minLocalZ) lp.z = maxLocalZ;
        transform.localPosition = lp;
    }
}
