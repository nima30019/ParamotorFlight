using UnityEngine;

public class ChunkManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WorldChunk[] chunks;
    [SerializeField] private Transform player;
    [SerializeField] private WorldMovementManager worldMovement;
    [SerializeField] private DifficultyManager difficultyManager;

    [Header("Recycle")]
    [SerializeField] private float recycleOffset = 155f;

    [Header("One-Shot Start Chunk")]
    [SerializeField] private WorldChunk startChunkInstance;
    [SerializeField] private WorldChunk startReplacementChunk;

    [Header("Final / Finish Chunk")]
    [SerializeField] private bool enableFinishChunk = true;
    [SerializeField] private float finishDistanceMeters = 720f;
    [SerializeField] private WorldChunk finishChunkInstance;
    [SerializeField] private WorldChunk finishChunkPrefab;

    private bool finishSpawned;
    private bool finishRequestedAtHorizon;
    private float finishLineTotalDistance;

    public bool HasFinishGoal => enableFinishChunk && (finishChunkInstance != null || finishChunkPrefab != null);
    public bool IsFinishChunkSpawned => finishSpawned;
    public bool IsFinishQueuedOrSpawned => finishSpawned || finishRequestedAtHorizon;
    public float FinishProgress01
    {
        get
        {
            if (GameManager.Instance == null) return 0f;
            if (GameManager.Instance.UseMissionTimer)
                return GameManager.Instance.TimeProgress01;
            if (!HasFinishGoal) return 0f;
            float targetDist = finishSpawned && finishLineTotalDistance > 1f
                ? finishLineTotalDistance
                : Mathf.Max(60f, finishDistanceMeters);
            return Mathf.Clamp01(GameManager.Instance.DistanceMeters / targetDist);
        }
    }

    public float RemainingFinishMeters
    {
        get
        {
            if (GameManager.Instance == null) return 0f;
            if (finishSpawned && finishLineTotalDistance > 1f)
                return Mathf.Max(0f, finishLineTotalDistance - GameManager.Instance.DistanceMeters);
            if (GameManager.Instance.UseMissionTimer)
            {
                float speedEst = worldMovement != null && worldMovement.WorldSpeed > 1f
                    ? worldMovement.WorldSpeed
                    : (difficultyManager != null ? difficultyManager.CurrentBaseSpeed : 15f);
                return Mathf.Max(0f, GameManager.Instance.RemainingTimeSeconds * speedEst);
            }
            if (!HasFinishGoal) return 0f;
            return Mathf.Max(0f, Mathf.Max(60f, finishDistanceMeters) - GameManager.Instance.DistanceMeters);
        }
    }

    public void Configure(
        WorldChunk[] chunkList,
        Transform playerTransform,
        WorldMovementManager movement,
        DifficultyManager difficulty,
        WorldChunk finishInstance = null,
        WorldChunk finishPrefab = null,
        float finishDistance = 720f,
        WorldChunk startInstance = null,
        WorldChunk startReplacement = null)
    {
        chunks = chunkList;
        player = playerTransform;
        worldMovement = movement;
        difficultyManager = difficulty;
        finishChunkInstance = finishInstance;
        finishChunkPrefab = finishPrefab;
        finishDistanceMeters = finishDistance;
        enableFinishChunk = (finishInstance != null || finishPrefab != null);
        startChunkInstance = startInstance;
        startReplacementChunk = startReplacement;
    }

    private void Awake()
    {
        if (worldMovement == null) worldMovement = FindFirstObjectByType<WorldMovementManager>();
        if (difficultyManager == null) difficultyManager = FindFirstObjectByType<DifficultyManager>();
        if (player == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null) player = pObj.transform;
        }

        finishSpawned = false;
        finishRequestedAtHorizon = false;
        finishLineTotalDistance = finishDistanceMeters;

        if (finishChunkInstance != null)
            finishChunkInstance.gameObject.SetActive(false);
        if (startReplacementChunk != null)
            startReplacementChunk.gameObject.SetActive(false);

        if (chunks == null || chunks.Length == 0)
            return;

        SortChunks();
        AlignChunks();
        RefreshInitialChunks();
    }

    private void OnEnable()
    {
        GameEvents.DifficultyChanged += OnDifficultyChanged;
        GameEvents.BossApproachingFinale += QueueFinishChunkAtHorizon;
        GameEvents.BossEncounterDestroyed += QueueFinishChunkAtHorizon;
    }

    private void OnDisable()
    {
        GameEvents.DifficultyChanged -= OnDifficultyChanged;
        GameEvents.BossApproachingFinale -= QueueFinishChunkAtHorizon;
        GameEvents.BossEncounterDestroyed -= QueueFinishChunkAtHorizon;
    }

    /// <summary>
    /// Queues Steppe_FinishChunk to attach seamlessly at the far horizon (>300m ahead) on the next recycle —
    /// ZERO pop-in or sudden mid-corridor chunk replacement!
    /// </summary>
    public void QueueFinishChunkAtHorizon()
    {
        if (!enableFinishChunk || finishSpawned)
            return;
        finishRequestedAtHorizon = true;
    }

    private void OnDifficultyChanged(DifficultyLevel _)
    {
        if (GameManager.Instance == null || GameManager.Instance.State == GameState.Waiting)
            RefreshInitialChunks();
    }

    private void RefreshInitialChunks()
    {
        if (chunks == null || chunks.Length == 0)
            return;

        float playerZ = player != null ? player.position.z : 0f;
        for (int i = 0; i < chunks.Length; i++)
        {
            float cz = chunks[i].transform.position.z;
            // All chunks behind or around Start camera stay spotless; first chunk ahead has safe opening coins; further chunks full action!
            bool keepEmpty = cz <= playerZ + 15f;
            bool safeOpening = cz <= playerZ + 75f;
            chunks[i].ResetContent(difficultyManager, isSafeOpeningChunk: safeOpening, keepCompletelyEmpty: keepEmpty);
        }
    }

    private void Update()
    {
        if (worldMovement == null || !worldMovement.IsMovementEnabled || chunks == null || chunks.Length == 0)
            return;

        Vector3 movement = Vector3.back * (worldMovement.WorldSpeed * Time.deltaTime);
        for (int i = 0; i < chunks.Length; i++)
            chunks[i].Move(movement);

        if (finishSpawned && finishChunkInstance != null)
            finishChunkInstance.Move(movement);

        CheckRecycle();
    }

    private void CheckRecycle()
    {
        WorldChunk first = chunks[0];
        float playerZ = player != null ? player.position.z : 0f;
        float firstEndZ = first.transform.position.z + first.Length * 0.5f;

        if (firstEndZ >= playerZ - recycleOffset)
            return;

        // One-shot Start Chunk never recycles back ahead — swap cleanly to our standby steppe combat chunk!
        if (startChunkInstance != null && first == startChunkInstance && startReplacementChunk != null)
        {
            startChunkInstance.gameObject.SetActive(false);
            first = startReplacementChunk;
            first.gameObject.SetActive(true);
            chunks[0] = first;
            startReplacementChunk = null;
        }

        WorldChunk tailChunk = GetFurthestAheadChunk();
        float tailFrontEdgeZ = tailChunk.transform.position.z + tailChunk.Length * 0.5f;

        // Check whether it is time to attach the Final Finish Chunk seamlessly at the FAR HORIZON head of the corridor (>300m ahead -> ZERO pop-in!)
        float traveled = GameManager.Instance != null ? GameManager.Instance.DistanceMeters : 0f;
        bool shouldSpawnFinish = false;
        if (enableFinishChunk && !finishSpawned)
        {
            if (finishRequestedAtHorizon)
            {
                shouldSpawnFinish = true;
            }
            else if (GameManager.Instance != null && GameManager.Instance.UseMissionTimer)
            {
                float speedEst = worldMovement != null
                    ? Mathf.Max(10f, worldMovement.BaseWorldSpeed * Mathf.Max(1f, worldMovement.SpeedMultiplier * 0.94f))
                    : 15f;
                // Archway is at local z = -20m -> finPos.z - 20 = (tailFrontEdgeZ + 30) - 20 = tailFrontEdgeZ + 10m
                // Allow attaching smoothly at the far horizon even while the MRAP is escorting so it emerges right as the MRAP explodes!
                float distToGate = (tailFrontEdgeZ + 10f) - playerZ;
                float approachSeconds = distToGate / speedEst + 1.2f;
                shouldSpawnFinish = GameManager.Instance.RemainingTimeSeconds <= approachSeconds;
            }
            else if (!EnemyMachineGunVehicle.IsBossEncounterActive)
            {
                shouldSpawnFinish = (traveled + tailFrontEdgeZ - playerZ) >= finishDistanceMeters;
            }
        }

        if (shouldSpawnFinish)
        {
            WorldChunk fin = EnsureFinishChunkInstance();
            if (fin != null)
            {
                Vector3 finPos = tailChunk.transform.position;
                finPos.z = tailFrontEdgeZ + fin.Length * 0.5f;
                fin.MoveTo(finPos);
                fin.gameObject.SetActive(true);
                fin.ResetContent(difficultyManager, isSafeOpeningChunk: true, keepCompletelyEmpty: false);

                finishSpawned = true;
                // Trigger gate sits at local -20m inside Steppe_FinishChunk (entry of the 50m landing strip!)
                finishLineTotalDistance = traveled + (finPos.z - 20f - playerZ);

                // Place the recycled chunk as a clean empty scenic backdrop past the finish strip so horizon stays seamless!
                Vector3 postPos = first.transform.position;
                postPos.z = finPos.z + fin.Length * 0.5f + first.Length * 0.5f;
                first.MoveTo(postPos);
                first.ResetContent(difficultyManager, isSafeOpeningChunk: true, keepCompletelyEmpty: true);

                ShiftFirstToEnd(first);
                return;
            }
        }

        Vector3 pos = first.transform.position;
        pos.z = tailFrontEdgeZ + first.Length * 0.5f;
        first.MoveTo(pos);
        // Keep aerial bomb balloons off during the Boss MG Vehicle duel and calm final approach to the Finish Strip!
        bool calmSky = finishSpawned || finishRequestedAtHorizon || EnemyMachineGunVehicle.IsBossEncounterActive;
        first.ResetContent(difficultyManager, isSafeOpeningChunk: calmSky, keepCompletelyEmpty: finishSpawned);

        ShiftFirstToEnd(first);
    }

    /// <summary>
    /// Ensures Steppe_FinishChunk's LandingPadCenter is aligned cleanly ahead if the countdown timer expires
    /// before the player crosses the Finish Archway, guaranteeing a smooth touchdown on the H landing pad!
    /// </summary>
    public Transform EnsureLandingPadReady()
    {
        WorldChunk fin = EnsureFinishChunkInstance();
        if (fin == null) return null;

        float playerZ = player != null ? player.position.z : 0f;
        Transform pad = fin.transform.Find("LandingPadCenter");

        if (finishSpawned && fin.gameObject.activeInHierarchy && pad != null)
        {
            float padDist = pad.position.z - playerZ;
            if (padDist >= 16f && padDist <= 58f)
                return pad;
        }

        // Snap Steppe_FinishChunk seamlessly into the next forward chunk slot (~20..50m ahead) without terrain overlap!
        WorldChunk slotToReplace = null;
        float bestDiff = float.MaxValue;
        for (int i = 0; i < chunks.Length; i++)
        {
            if (chunks[i] == null) continue;
            float dz = chunks[i].transform.position.z - playerZ;
            if (dz >= 14f && dz <= 72f)
            {
                float diff = Mathf.Abs(dz - 26f);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    slotToReplace = chunks[i];
                }
            }
        }

        Vector3 targetPos = slotToReplace != null
            ? slotToReplace.transform.position
            : new Vector3(0f, 0f, playerZ + 22f);

        if (slotToReplace != null)
            slotToReplace.gameObject.SetActive(false);

        // Clear obstacles/targets on any chunks sitting behind the newly positioned finish runway
        for (int i = 0; i < chunks.Length; i++)
        {
            if (chunks[i] != null && chunks[i] != slotToReplace && chunks[i].transform.position.z > targetPos.z)
                chunks[i].ResetContent(difficultyManager, isSafeOpeningChunk: true, keepCompletelyEmpty: true);
        }

        fin.MoveTo(targetPos);
        fin.gameObject.SetActive(true);
        fin.ResetContent(difficultyManager, isSafeOpeningChunk: true, keepCompletelyEmpty: false);
        finishSpawned = true;
        return fin.transform.Find("LandingPadCenter");
    }

    private WorldChunk EnsureFinishChunkInstance()
    {
        if (finishChunkInstance != null)
            return finishChunkInstance;
        if (finishChunkPrefab != null)
        {
            finishChunkInstance = Instantiate(finishChunkPrefab, transform);
            finishChunkInstance.name = "Steppe_FinishChunk_Runtime";
            return finishChunkInstance;
        }
        return null;
    }

    private WorldChunk GetFurthestAheadChunk()
    {
        WorldChunk furthest = chunks[chunks.Length - 1];
        if (finishSpawned && finishChunkInstance != null && finishChunkInstance.transform.position.z > furthest.transform.position.z)
            return finishChunkInstance;
        return furthest;
    }

    private void ShiftFirstToEnd(WorldChunk first)
    {
        for (int i = 0; i < chunks.Length - 1; i++)
            chunks[i] = chunks[i + 1];
        chunks[chunks.Length - 1] = first;
    }

    private void SortChunks()
    {
        System.Array.Sort(chunks, (a, b) => a.transform.position.z.CompareTo(b.transform.position.z));
    }

    private void AlignChunks()
    {
        for (int i = 1; i < chunks.Length; i++)
        {
            WorldChunk prev = chunks[i - 1];
            WorldChunk cur = chunks[i];
            Vector3 pos = cur.transform.position;
            pos.z = prev.transform.position.z + prev.Length * 0.5f + cur.Length * 0.5f;
            cur.MoveTo(pos);
        }
    }
}
