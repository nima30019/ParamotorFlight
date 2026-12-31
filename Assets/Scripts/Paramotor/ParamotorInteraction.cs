using UnityEngine;

public class ParamotorInteraction : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ShieldController shield;
    [SerializeField] private PlayerHealthController healthController;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private GameAudioController audioController;
    [SerializeField] private ParamotorCameraController cameraController;
    [SerializeField] private ParticleSystem hitExplosionVfx;

    [Header("Post-Shield Invulnerability")]
    [SerializeField] private float invulnerabilityDuration = 1.0f;

    private float invulnerableUntil = -1f;

    public void Configure(
        ShieldController shieldCtrl,
        GameManager gm,
        GameAudioController audioCtrl,
        ParamotorCameraController camCtrl,
        ParticleSystem explosionVfx)
    {
        shield = shieldCtrl;
        gameManager = gm;
        audioController = audioCtrl;
        cameraController = camCtrl;
        hitExplosionVfx = explosionVfx;
    }

    private void Awake()
    {
        if (shield == null) shield = GetComponent<ShieldController>();
        if (healthController == null) healthController = GetComponent<PlayerHealthController>();
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (audioController == null) audioController = FindFirstObjectByType<GameAudioController>();
        if (cameraController == null) cameraController = FindFirstObjectByType<ParamotorCameraController>();
    }

    public void HitObstacle()
    {
        if (gameManager != null && gameManager.State != GameState.Playing)
            return;
        if (Time.time < invulnerableUntil)
            return;

        GameEvents.RaisePlaneHit();
        PlayExplosion();

        if (cameraController != null)
            cameraController.AddShake(0.35f, 0.25f);

        if (shield != null && shield.IsActive)
        {
            invulnerableUntil = Time.time + invulnerabilityDuration;
            shield.Consume();
            if (audioController != null)
                audioController.PlayShieldShatter();
            return;
        }

        if (healthController != null)
        {
            invulnerableUntil = Time.time + invulnerabilityDuration;
            float dmg = healthController.GetDifficultyObstacleDamage();
            healthController.TakeHeavyDamage(dmg);
            if (!healthController.IsDead && audioController != null)
                audioController.PlayExplosion();
            return;
        }

        if (audioController != null)
            audioController.PlayExplosion();

        if (gameManager != null)
            gameManager.GameOver();

        gameObject.SetActive(false);
    }

    private void PlayExplosion()
    {
        if (hitExplosionVfx == null)
            return;

        hitExplosionVfx.transform.position = transform.position + Vector3.up * 1.1f;
        hitExplosionVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        hitExplosionVfx.Play(true);
    }
}
