using UnityEngine;

public class WorldChunk : MonoBehaviour
{
    [SerializeField] private float length = 60f;
    [SerializeField] private ChunkContent content;
    [SerializeField] private AirDefenseController[] airDefenses;

    public float Length => length;

    public void Configure(float chunkLength, ChunkContent chunkContent, AirDefenseController[] defenses)
    {
        length = chunkLength;
        content = chunkContent;
        airDefenses = defenses;
    }

    public void ResetContent(DifficultyManager difficultyManager, bool isSafeOpeningChunk = false, bool keepCompletelyEmpty = false)
    {
        if (content != null && difficultyManager != null)
        {
            if (keepCompletelyEmpty)
            {
                content.ApplyDifficulty(0, 0, false, false);
            }
            else
            {
                content.ApplyDifficulty(
                    difficultyManager.CoinCount,
                    isSafeOpeningChunk ? 0 : difficultyManager.ObstacleCount,
                    !isSafeOpeningChunk && Random.value < difficultyManager.ShieldChance,
                    !isSafeOpeningChunk && Random.value < difficultyManager.SpeedBoostChance
                );
            }
        }
        else if (content == null)
        {
            // Support fixed coins on bespoke chunks only when DifficultyManager enables coins (> 0)
            bool showCoins = !keepCompletelyEmpty && difficultyManager != null && difficultyManager.CoinCount > 0;
            Coin[] fixedCoins = GetComponentsInChildren<Coin>(true);
            for (int i = 0; i < fixedCoins.Length; i++)
                fixedCoins[i].gameObject.SetActive(showCoins);
        }

        if (airDefenses != null && airDefenses.Length > 0)
        {
            bool enableDefense = !isSafeOpeningChunk
                && !keepCompletelyEmpty
                && difficultyManager != null
                && Random.value < difficultyManager.AirDefenseChance;

            int activeIdx = enableDefense ? Random.Range(0, airDefenses.Length) : -1;
            for (int i = 0; i < airDefenses.Length; i++)
            {
                if (airDefenses[i] == null) continue;
                bool active = (i == activeIdx);
                airDefenses[i].gameObject.SetActive(active);
                if (active)
                    airDefenses[i].ResetDefense();
            }
        }

        // Hide military targets on spotless opening/post-finish scenic chunks; restore & refresh on combat chunks!
        Transform milGroup = transform.Find("ModernMilitaryTargets");
        if (milGroup != null)
            milGroup.gameObject.SetActive(!keepCompletelyEmpty);

        if (!keepCompletelyEmpty)
        {
            GroundStrikeTarget[] targets = GetComponentsInChildren<GroundStrikeTarget>(true);
            for (int i = 0; i < targets.Length; i++)
                targets[i].ResetTarget();
        }
    }

    public void Move(Vector3 delta)
    {
        transform.position += delta;
    }

    public void MoveTo(Vector3 pos)
    {
        transform.position = pos;
    }
}
