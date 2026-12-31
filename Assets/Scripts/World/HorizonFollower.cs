using UnityEngine;

/// <summary>
/// Keeps the distant arid mountain range & horizon city skirt anchored nicely
/// ahead of the camera so the horizon silhouette never drifts out of view.
/// </summary>
public class HorizonFollower : MonoBehaviour
{
    [SerializeField] private Transform followTarget;
    [SerializeField] private float fixedY = -2f;
    [SerializeField] private float zOffset = 220f;

    public void Configure(Transform target, float y, float zOff)
    {
        followTarget = target;
        fixedY = y;
        zOffset = zOff;
    }

    private void LateUpdate()
    {
        if (followTarget == null)
        {
            if (Camera.main != null) followTarget = Camera.main.transform;
            else return;
        }

        transform.position = new Vector3(followTarget.position.x * 0.25f, fixedY, followTarget.position.z + zOffset);
    }
}
