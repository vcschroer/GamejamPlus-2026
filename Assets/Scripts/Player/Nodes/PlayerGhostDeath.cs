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
    [SerializeField] private bool restrictGhostArea = true;
    [SerializeField] private Vector2 ghostMinBounds = new Vector2(-10f, -4f);
    [SerializeField] private Vector2 ghostMaxBounds = new Vector2(10f, 6f);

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

        PlayerCore[] existingPlayers = FindObjectsByType<PlayerCore>(FindObjectsSortMode.None);
        foreach (PlayerCore p in existingPlayers)
        {
            Collider2D otherCol = p.GetComponent<Collider2D>();
            if (p != this && otherCol != null && core.PlayerCollider != null)
            {
                Physics2D.IgnoreCollision(core.PlayerCollider, otherCol, true);
            }
        }

        core.Rb.linearVelocity = Vector2.zero;
        core.Rb.gravityScale = 0f;

        StartCoroutine(DeathAndGhostRoutine());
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

        float ghostElapsed = 0f;
        Color startColor = spriteRenderer != null ? spriteRenderer.color : Color.white;
        Vector3 startPos = transform.position;

        while (core.IsDead)
        {
            ghostElapsed += Time.deltaTime;
            float progress = ghostElapsed / ghostDuration;

            float hWobble = Mathf.Sin(ghostElapsed * ghostWobbleFrequency) * ghostWobbleAmount;
            float vOffset = ghostElapsed * ghostFloatSpeed + Mathf.Cos(ghostElapsed * ghostWobbleFrequency * 0.5f) * 0.1f;

            Vector3 currentPos = new Vector3(startPos.x + hWobble, startPos.y + vOffset, startPos.z);

            if (restrictGhostArea)
            {
                currentPos.x = Mathf.Clamp(currentPos.x, ghostMinBounds.x, ghostMaxBounds.x);
                currentPos.y = Mathf.Clamp(currentPos.y, ghostMinBounds.y, ghostMaxBounds.y);
            }

            transform.position = currentPos;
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
                yield break;
            }

            yield return null;
        }
    }

    public void Revive()
    {
        if (!core.IsDead) return;
        core.IsDead = false;

        if (animator != null) animator.SetBool("IsDead", false);

        if (PlayerDeathTracker.Instance != null && playerMovement != null)
            PlayerDeathTracker.Instance.RegisterPlayerRevive(playerMovement);

        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = true;
            spriteRenderer.sortingOrder = 0;
        }

        GetComponent<PlayerHealth>()?.ResetHealth();

        PlayerCore[] allPlayers = FindObjectsByType<PlayerCore>(FindObjectsSortMode.None);
        foreach (PlayerCore p in allPlayers)
        {
            Collider2D otherCol = p.GetComponent<Collider2D>();
            if (p != this && otherCol != null && core.PlayerCollider != null)
            {
                Physics2D.IgnoreCollision(core.PlayerCollider, otherCol, false);
            }
        }

        core.Rb.gravityScale = 4f;
        core.Rb.linearVelocity = Vector2.zero;
        transform.localScale = Vector3.one;
    }
}