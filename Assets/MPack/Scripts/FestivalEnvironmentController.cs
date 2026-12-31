using UnityEngine;

namespace MusicFestivalPack
{
    /// <summary>
    /// Reusable helper attached to the root of MusicFestival_Complete.prefab.
    /// Allows toggling the optional desert ground plane or accent lights in any target project.
    /// </summary>
    public class FestivalEnvironmentController : MonoBehaviour
    {
        [Header("Modular Zone Toggles")]
        [Tooltip("Disable if placing this festival prefab onto your own Unity Terrain.")]
        public GameObject optionalGroundZone;

        [Tooltip("Optional warm point lights for golden-hour / night atmosphere.")]
        public GameObject optionalAccentLights;

        [Tooltip("Recommended player entry spawn marker outside the Grand Entrance Arch.")]
        public Transform playerSpawnPoint;

        public void SetGroundVisible(bool visible)
        {
            if (optionalGroundZone != null)
                optionalGroundZone.SetActive(visible);
        }

        public void SetAccentLightsEnabled(bool enabled)
        {
            if (optionalAccentLights != null)
                optionalAccentLights.SetActive(enabled);
        }
    }
}
