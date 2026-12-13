using System.Collections;
using UnityEngine;

[RequireComponent(typeof(PlayerCore))]
[RequireComponent(typeof(PlayerMovement))]
public class PlayerGhostDeath : MonoBehaviour
{
    private PlayerCore core;
    private PlayerMovement playerMovement;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Animator animator;
    [SerializeField] private PlayerCarrier carrier;

    [Header("Configurações do Fantasma")]
    [SerializeField] private float ghostDuration = 12f;
    [SerializeField] private float ghostFloatSpeed = 0.8f;
    [SerializeField] private float ghostWobbleFrequency = 3f;
    [SerializeField] private float ghostWobbleAmount = 0.4f;

    [Header("Afastamento Suave do Boss e Limites")]
    [SerializeField] private float bossRepelDistance = 2.5f;
    [SerializeField] private float bossRepelSmoothSpeed = 3f;
    [SerializeField] private bool restrictGhostArea = true;
    [SerializeField] private Vector2 ghostMinBounds = new Vector2(-10f, -4f);
    [SerializeField] private Vector2 ghostMaxBounds = new Vector2(10f, 6f);
    [SerializeField] private float boundsReturnSpeed = 5f;

    private Coroutine deathRoutine;

    private void Awake()
    {
        core = GetComponent<PlayerCore>();
        playerMovement = GetComponent<PlayerMovement>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (carrier == null) carrier = GetComponent<PlayerCarrier>();
    }

    public void TriggerDeath()
    {
        if (core.IsDead) return;
        core.IsDead = true;

        if (animator != null) animator.SetBool("IsDead", true);
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("Player morre");

        if (PlayerDeathTracker.Instance != null && playerMovement != null)
            PlayerDeathTracker.Instance.RegisterPlayerDeath(playerMovement);

        animator?.SetBool("IsWallSliding", false);
        carrier.CancelAimingOnDeath();

        if (core.PlayerCollider != null)
        {
            core.PlayerCollider.isTrigger = true;
        }

        core.Rb.linearVelocity = Vector2.zero;
        core.Rb.gravityScale = 0f;

        if (deathRoutine != null) StopCoroutine(deathRoutine);
        deathRoutine = StartCoroutine(DeathAndGhostRoutine());
    }

    private IEnumerator DeathAndGhostRoutine()
    {
        if (spriteRenderer != null) spriteRenderer.sortingOrder = 50;

        float squashDuration = 0.25f;
        float elapsed = 0f;
        Vector3 originalScale = transform.localScale;
        Vector3 squashed = new Vector3(originalScale.x * 1.4f, originalScale.y * 0.5f, originalScale.z);
        Vector3 stretched = new Vector3(originalScale.x * 0.7f, originalScale.y * 1.3f, originalScale.z);

        while (elapsed < squashDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / squashDuration;
            transform.localScale = t < 0.5f ? Vector3.Lerp(originalScale, squashed, t * 2f) : Vector3.Lerp(squashed, stretched, (t - 0.5f) * 2f);
            yield return null;
        }
        transform.localScale = originalScale;

        Vector2 repelOffset = Vector2.zero;
        BossController boss = FindFirstObjectByType<BossController>();
        if (boss != null)
        {
            Vector2 awayFromBoss = (Vector2)transform.position - (Vector2)boss.transform.position;
            if (awayFromBoss.magnitude < bossRepelDistance)
            {
                Vector2 dir = awayFromBoss.sqrMagnitude > 0.001f ? awayFromBoss.normalized : Vector2.up;
                dir = (dir + Vector2.up * 0.5f).normalized;
                repelOffset = dir * (bossRepelDistance - awayFromBoss.magnitude);
            }
        }

        float ghostElapsed = 0f;
        Color startColor = spriteRenderer != null ? spriteRenderer.color : Color.white;
        Vector3 baseAnchorPos = transform.position;
        Vector3 currentRepelApplied = Vector3.zero;

        while (core.IsDead)
        {
            float dt = Time.deltaTime;
            ghostElapsed += dt;
            float progress = ghostElapsed / ghostDuration;

            currentRepelApplied = Vector3.Lerp(currentRepelApplied, (Vector3)repelOffset, dt * bossRepelSmoothSpeed);

            if (restrictGhostArea)
            {
                Vector3 clampedAnchor = new Vector3(
                    Mathf.Clamp(baseAnchorPos.x, ghostMinBounds.x, ghostMaxBounds.x),
                    Mathf.Clamp(baseAnchorPos.y, ghostMinBounds.y, ghostMaxBounds.y),
                    baseAnchorPos.z
                );
                baseAnchorPos = Vector3.MoveTowards(baseAnchorPos, clampedAnchor, boundsReturnSpeed * dt);
            }

            float hWobble = Mathf.Sin(ghostElapsed * ghostWobbleFrequency) * ghostWobbleAmount;
            float vOffset = ghostElapsed * ghostFloatSpeed + Mathf.Cos(ghostElapsed * ghostWobbleFrequency * 0.5f) * 0.1f;

            Vector3 targetPos = baseAnchorPos + currentRepelApplied + new Vector3(hWobble, vOffset, 0f);

            if (restrictGhostArea)
            {
                targetPos.x = Mathf.Clamp(targetPos.x, ghostMinBounds.x, ghostMaxBounds.x);
                targetPos.y = Mathf.Min(targetPos.y, ghostMaxBounds.y);
            }

            transform.position = targetPos;
            float alpha = Mathf.Lerp(0.8f, 0f, progress);

            if (spriteRenderer != null)
            {
                Color c = startColor;
                c.a = alpha;
                spriteRenderer.color = c;
            }

            if (progress >= 1f || alpha <= 0f)
            {
                if (PlayerDeathTracker.Instance != null && playerMovement != null)
                {
                    PlayerDeathTracker.Instance.RegisterGhostTimeExpired(playerMovement);
                }
                deathRoutine = null;
                yield break;
            }

            yield return null;
        }
    }

    public void Revive()
    {
        if (!core.IsDead) return;
        core.IsDead = false;

        if (deathRoutine != null)
        {
            StopCoroutine(deathRoutine);
            deathRoutine = null;
        }

        if (animator != null) animator.SetBool("IsDead", false);

        if (PlayerDeathTracker.Instance != null && playerMovement != null)
            PlayerDeathTracker.Instance.RegisterPlayerRevive(playerMovement);

        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = true;
            spriteRenderer.sortingOrder = 0;
            Color c = spriteRenderer.color;
            c.a = 1f;
            spriteRenderer.color = c;
        }

        GetComponent<PlayerHealth>()?.ResetHealth();

        if (core.PlayerCollider != null)
        {
            core.PlayerCollider.isTrigger = false;
        }

        core.Rb.gravityScale = 4f;
        core.Rb.linearVelocity = Vector2.zero;
        transform.localScale = Vector3.one;
    }
}