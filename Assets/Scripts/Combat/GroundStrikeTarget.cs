using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Marks a ground military object (Enemy Watchtower, Main Battle Tank, Military Truck,
/// Command Bunker, AA Gun Nest, Checkpoint, Patriot SAM) as a live shooting target.
/// Smoothly chars/scorches the destroyed target during the explosion flash via zero-GC MaterialPropertyBlock
/// and resets cleanly when the endless corridor chunk recycles!
/// </summary>
public class GroundStrikeTarget : MonoBehaviour
{
    public static readonly List<GroundStrikeTarget> ActiveTargets = new List<GroundStrikeTarget>(64);
    public static int TotalDestroyedCount { get; private set; }
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] private Vector3 aimOffset = new Vector3(0f, 3.0f, 0f);
    [SerializeField] private int maxHp = 14;
    [SerializeField] private int destroyBonusScore = 10;
    [SerializeField] private bool explodesOnDestroy = true;
    [SerializeField] private bool isPriorityShooter = false;

    private int hp;
    private bool destroyedThisPass;
    private float scorchProgress;
    private Renderer[] cachedRenderers;
    private Color[] baseColors;
    private MaterialPropertyBlock mpb;

    public Vector3 AimWorldPosition => transform.TransformPoint(aimOffset);
    public bool IsSuppressed => destroyedThisPass;
    public bool ExplodesOnDestroy => explodesOnDestroy;
    public bool IsPriorityShooter => isPriorityShooter;
    public float HealthNormalized => maxHp > 0 ? Mathf.Clamp01((float)hp / maxHp) : 0f;

    public static void ResetSessionKills()
    {
        TotalDestroyedCount = 0;
    }

    public void Configure(Vector3 offset, int health = 14, int bonusScore = 10, bool explodes = true, bool priorityShooter = false)
    {
        aimOffset = offset;
        maxHp = health;
        destroyBonusScore = bonusScore;
        explodesOnDestroy = explodes;
        isPriorityShooter = priorityShooter;
    }

    private void Awake()
    {
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        baseColors = new Color[cachedRenderers.Length];
        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            var r = cachedRenderers[i];
            if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColorId))
                baseColors[i] = r.sharedMaterial.GetColor(BaseColorId);
            else
                baseColors[i] = Color.white;
        }
        mpb = new MaterialPropertyBlock();
    }

    public void ResetTarget()
    {
        hp = maxHp;
        destroyedThisPass = false;
        scorchProgress = 0f;
        ClearCharredVisual();
    }

    public void SetMaxHealthAndReset(int newMaxHealth)
    {
        maxHp = Mathf.Max(1, newMaxHealth);
        ResetTarget();
    }

    private void OnEnable()
    {
        ResetTarget();
        if (!ActiveTargets.Contains(this))
            ActiveTargets.Add(this);
    }

    private void OnDisable()
    {
        ActiveTargets.Remove(this);
    }

    private void Update()
    {
        // Smoothly darken/scorch during the 0.45s blast flash (zero sudden instant color pop!)
        if (!destroyedThisPass || scorchProgress >= 1f) return;
        scorchProgress = Mathf.Min(1f, scorchProgress + Time.deltaTime * 2.4f);
        ApplyScorchBlend(scorchProgress);
    }

    public bool RegisterBulletHit()
    {
        if (destroyedThisPass)
            return false;

        hp--;
        if (hp <= 0)
        {
            destroyedThisPass = true;
            scorchProgress = 0.01f;
            TotalDestroyedCount++;
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
                GameManager.Instance.AddScore(destroyBonusScore);
            GameEvents.RaiseTargetDestroyed(TotalDestroyedCount);
            return true;
        }
        return false;
    }

    private void ApplyScorchBlend(float t)
    {
        if (cachedRenderers == null || mpb == null) return;
        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            Renderer r = cachedRenderers[i];
            if (r == null || r is ParticleSystemRenderer) continue;
            Color orig = baseColors != null && i < baseColors.Length ? baseColors[i] : Color.white;
            // Natural weathered blast-soot darkening (preserves texture detail instead of turning flat black!)
            Color scorched = new Color(orig.r * 0.50f, orig.g * 0.46f, orig.b * 0.42f, orig.a);
            Color cur = Color.Lerp(orig, scorched, t);
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, cur);
            r.SetPropertyBlock(mpb);
        }
    }

    private void ClearCharredVisual()
    {
        if (cachedRenderers == null) return;
        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            Renderer r = cachedRenderers[i];
            if (r == null || r is ParticleSystemRenderer) continue;
            r.SetPropertyBlock(null);
        }
    }
}
