using UnityEngine;

/// <summary>
/// Patriot-style Ground-to-Air SAM Launcher (matches Endless-Flying-Pro AirDefenseController).
/// Tracks the flying Paramotor, fires a predictive homing SAM missile when the player enters radar range.
/// </summary>
public class AirDefenseController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Radar radar;
    [SerializeField] private Transform turretVisual;
    [SerializeField] private Missile missile;

    [Header("Rotation")]
    [SerializeField] private float rotationSpeed = 4.5f;
    [SerializeField] private float yawOffsetDeg = 0f;

    private Transform player;
    private bool hasFired;

    public void Configure(Radar radarComp, Transform turret, Missile missileComp)
    {
        radar = radarComp;
        turretVisual = turret;
        missile = missileComp;
    }

    private void Awake()
    {
        FindPlayer();
    }

    private void FindPlayer()
    {
        if (player != null) return;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
    }

    public void ResetDefense()
    {
        hasFired = false;
        FindPlayer();
        if (radar != null)
        {
            radar.gameObject.SetActive(true);
            radar.SetDetectedPlayer(false);
        }
        if (missile != null)
        {
            missile.StopAndReset();
            missile.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (player == null)
        {
            FindPlayer();
            if (player == null) return;
        }

        Transform targetT = turretVisual != null ? turretVisual : transform;
        Vector3 dir = player.position - targetT.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;

        float targetY = Quaternion.LookRotation(dir).eulerAngles.y + yawOffsetDeg;
        Quaternion targetRot = Quaternion.Euler(0f, targetY, 0f);
        targetT.rotation = Quaternion.Slerp(targetT.rotation, targetRot, rotationSpeed * Time.deltaTime);
    }

    public void Fire()
    {
        if (hasFired || missile == null)
            return;

        if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
            return;

        FindPlayer();
        if (player == null)
            return;

        hasFired = true;
        GameEvents.RaiseLaunchMissile();
        missile.gameObject.SetActive(true);
        missile.SetTarget(player);
    }
}
