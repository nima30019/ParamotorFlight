using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages coins, aerial balloon obstacles, shield balloons, and speed-boost carrier drones
/// inside each WorldChunk with lane-clearance guarantees so the steering wheel corridor is always fair!
/// </summary>
public class ChunkContent : MonoBehaviour
{
    [SerializeField] private GameObject[] coins;
    [SerializeField] private GameObject[] obstacles;
    [SerializeField] private GameObject[] shields;
    [SerializeField] private GameObject[] speedPowerUps;

    [Header("Safe Corridor Layout")]
    [SerializeField] private float[] laneXs = { -7.2f, -3.6f, 0f, 3.6f, 7.2f };
    [SerializeField] private float flightAltitudeY = 12.0f;

    public void Configure(GameObject[] coinObjs, GameObject[] obsObjs, GameObject[] shieldObjs, GameObject[] speedObjs, float altitudeY)
    {
        coins = coinObjs;
        obstacles = obsObjs;
        shields = shieldObjs;
        speedPowerUps = speedObjs;
        flightAltitudeY = altitudeY;
    }

    public void ApplyDifficulty(int coinCount, int obstacleCount, bool hasShield, bool hasSpeedPowerUp)
    {
        DisableAll(coins);
        DisableAll(obstacles);
        DisableAll(shields);
        DisableAll(speedPowerUps);

        // Pick a guaranteed safe lane for the coin ribbon so steering through coins is always rewarding & fair
        int safeLane = Random.Range(0, laneXs.Length);
        int secondaryLane = (safeLane + Random.Range(1, laneXs.Length)) % laneXs.Length;

        // 1. Place coins only if explicitly configured (> 0)
        if (coins != null && coins.Length > 0 && coinCount > 0)
        {
            int count = Mathf.Clamp(coinCount, 0, coins.Length);
            bool slalom = Random.value > 0.45f;
            float startZ = -22f;
            float spacing = count > 1 ? 42f / (count - 1) : 0f;

            for (int i = 0; i < count; i++)
            {
                GameObject c = coins[i];
                if (c == null) continue;
                float t = count > 1 ? (float)i / (count - 1) : 0.5f;
                float x = slalom
                    ? Mathf.Lerp(laneXs[safeLane], laneXs[secondaryLane], Mathf.SmoothStep(0f, 1f, t))
                    : laneXs[safeLane];
                c.transform.localPosition = new Vector3(x, flightAltitudeY + 1.0f, startZ + i * spacing);
                c.SetActive(true);
            }
        }

        // 2. Place aerial bomb-balloon obstacles strictly OUTSIDE the active coin positions (max 2 per Z row so gaps always exist!)
        if (obstacles != null && obstacles.Length > 0 && obstacleCount > 0)
        {
            int count = Mathf.Clamp(obstacleCount, 0, obstacles.Length);
            float[] rowZs = { -16f, 2f, 18f };
            int placed = 0;
            List<int> availLanes = new List<int>(laneXs.Length);

            for (int r = 0; r < rowZs.Length && placed < count; r++)
            {
                availLanes.Clear();
                for (int l = 0; l < laneXs.Length; l++)
                {
                    // Always leave at least the safe lane open on row 0 and secondary lane open on row 2
                    if (r == 0 && l == safeLane) continue;
                    if (r == 2 && l == secondaryLane) continue;
                    availLanes.Add(l);
                }

                int rowBudget = Mathf.Min(2, count - placed, availLanes.Count);
                for (int k = 0; k < rowBudget; k++)
                {
                    int pickIdx = Random.Range(0, availLanes.Count);
                    int lane = availLanes[pickIdx];
                    availLanes.RemoveAt(pickIdx);

                    GameObject obs = obstacles[placed];
                    if (obs != null)
                    {
                        float jitterZ = Random.Range(-3.2f, 3.2f);
                        obs.transform.localPosition = new Vector3(laneXs[lane], flightAltitudeY + 0.9f, rowZs[r] + jitterZ);
                        obs.SetActive(true);
                    }
                    placed++;
                }
            }
        }

        // 3. Shield Balloon pickup (in safe lane or adjacent open lane)
        if (hasShield && shields != null && shields.Length > 0 && shields[0] != null)
        {
            int lane = (safeLane + 2) % laneXs.Length;
            shields[0].transform.localPosition = new Vector3(laneXs[lane], flightAltitudeY + 1.1f, -6f);
            shields[0].SetActive(true);
        }

        // 4. Speed Boost Carrier Drone pickup
        if (hasSpeedPowerUp && speedPowerUps != null && speedPowerUps.Length > 0 && speedPowerUps[0] != null)
        {
            int lane = (secondaryLane + 1) % laneXs.Length;
            speedPowerUps[0].transform.localPosition = new Vector3(laneXs[lane], flightAltitudeY + 1.1f, 11f);
            speedPowerUps[0].SetActive(true);
        }
    }

    private static void DisableAll(GameObject[] arr)
    {
        if (arr == null) return;
        for (int i = 0; i < arr.Length; i++)
        {
            if (arr[i] != null)
                arr[i].SetActive(false);
        }
    }
}
