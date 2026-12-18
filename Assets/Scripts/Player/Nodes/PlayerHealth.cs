using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(PlayerCore))]
public class PlayerHealth : MonoBehaviour
{
    private PlayerCore core;

    [SerializeField] private int maxHealth = 3;
    private int baseMaxHealth;
    private int currentHealth;
    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;

    public bool isTutorialMode = false;

    [Header("Cena de Vôlei")]
    [SerializeField] private string voleiSceneName = "Volei";
    [SerializeField] private string mapSceneName = "Map";

    [Header("Invulnerabilidade & Dano")]
    [SerializeField] private float invulnerabilityDuration = 1f;
    [SerializeField] private float bossKnockbackForce = 26f;
    [SerializeField] private float bossKnockbackDuration = 0.3f;
    [SerializeField] private float bossKnockbackUpward = 0.35f;
    [SerializeField] private float bossCollisionIgnoreDuration = 0.5f;
    [SerializeField] private float playerKnockbackForce = 10f;
    [SerializeField] private float playerKnockbackDuration = 0.15f;

    [Header("Efeitos visuais de Vida Baixa")]
    [SerializeField] private Color lowHealthBlinkColor = Color.red;
    [Min(0.01f)][SerializeField] private float mediumHealthBlinkInterval = 0.65f;
    [Min(0.01f)][SerializeField] private float lowHealthBlinkInterval = 0.15f;
    [Min(0f)][SerializeField] private float healthBlinkTransitionSpeed = 12f;

    private float healthBlinkTimer;
    private bool healthBlinkOn;
    private bool isInvulnerable = false;
    private bool isDashInvulnerable = false;
    private Coroutine invulnerabilityCoroutine;
    private Coroutine ignoreBossCollisionCoroutine;
    [SerializeField] private SpriteRenderer spriteRenderer;

    private static bool isReloadingScene = false;

    private void Awake()
    {
        isReloadingScene = false;
        core = GetComponent<PlayerCore>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        baseMaxHealth = Mathf.Max(3, maxHealth);
        maxHealth = baseMaxHealth;
        currentHealth = maxHealth;
    }

    private void Start()
    {
        if (GameManager.Instance != null && !isTutorialMode)
        {
            GameManager.Instance.ApplyPowerUpsToPlayer(gameObject);
        }
        else
        {
            NotifyUI();
        }
    }

    private void OnDisable()
    {
        SetBossCollidersIgnored(false);
    }

    private void Update()
    {
        UpdateHealthBlink();
    }

    private void NotifyUI()
    {
        if (PlayerUI.Instance != null && core != null)
        {
            PlayerUI.Instance.UpdateHealth(core.ID, currentHealth, maxHealth);
        }
    }

    public void ApplyExtraHealthBonus(int bonusHealth)
    {
        if (isTutorialMode) return;

        maxHealth = baseMaxHealth + Mathf.Max(0, bonusHealth);
        currentHealth = maxHealth;
        NotifyUI();
    }

    public void SetDashInvulnerable(bool active)
    {
        isDashInvulnerable = active;
    }

    public void SetTutorialHealth(int health)
    {
        maxHealth = health;
        currentHealth = health;
        NotifyUI();
    }

    public void TakeDamage(int damageAmount)
    {
        if (core.IsDead || isInvulnerable || isDashInvulnerable) return;
        ApplyDamage(damageAmount);
        if (!core.IsDead) StartInvulnerability(invulnerabilityDuration);
    }

    public void TakeBossDamage(int damageAmount, Vector2 bossPos, System.Action<Vector2, float, float> onKnockback)
    {
        if (core.IsDead || isInvulnerable || isDashInvulnerable) return;
        ApplyDamage(damageAmount);
        if (core.IsDead) return;

        float dx = transform.position.x - bossPos.x;
        float sideSign = Mathf.Abs(dx) < 0.05f ? (core.FacingRight ? -1f : 1f) : Mathf.Sign(dx);
        Vector2 direction = new Vector2(sideSign, bossKnockbackUpward).normalized;

        StartTemporaryBossCollisionIgnore(bossCollisionIgnoreDuration);
        onKnockback?.Invoke(direction, bossKnockbackForce, bossKnockbackDuration);
        StartInvulnerability(invulnerabilityDuration);
    }

    private void StartTemporaryBossCollisionIgnore(float duration)
    {
        if (duration <= 0f) return;
        if (ignoreBossCollisionCoroutine != null) StopCoroutine(ignoreBossCollisionCoroutine);
        ignoreBossCollisionCoroutine = StartCoroutine(IgnoreBossCollisionRoutine(duration));
    }

    private IEnumerator IgnoreBossCollisionRoutine(float duration)
    {
        SetBossCollidersIgnored(true);
        yield return new WaitForSeconds(duration);
        SetBossCollidersIgnored(false);
        ignoreBossCollisionCoroutine = null;
    }

    private void SetBossCollidersIgnored(bool ignore)
    {
        Collider2D[] playerCols = GetComponentsInChildren<Collider2D>();
        BossCore[] bosses = FindObjectsByType<BossCore>(FindObjectsSortMode.None);

        foreach (BossCore boss in bosses)
        {
            if (boss == null) continue;
            Collider2D[] bossCols = boss.GetComponentsInChildren<Collider2D>();

            foreach (Collider2D pCol in playerCols)
            {
                if (pCol == null) continue;
                foreach (Collider2D bCol in bossCols)
                {
                    if (bCol == null) continue;
                    Physics2D.IgnoreCollision(pCol, bCol, ignore);
                }
            }
        }
    }

    public void ApplyContactKnockback(Transform otherTransform, System.Action<Vector2, float, float> onKnockback)
    {
        Vector2 pushDir = (Vector2)transform.position - (Vector2)otherTransform.position;
        if (pushDir.sqrMagnitude < 0.001f) pushDir = Vector2.right;
        pushDir.Normalize();
        pushDir.y = 0.4f;
        pushDir.Normalize();

        onKnockback?.Invoke(pushDir, playerKnockbackForce, playerKnockbackDuration);
    }

    private void ApplyDamage(int damageAmount)
    {
        currentHealth = Mathf.Clamp(currentHealth - damageAmount, 0, maxHealth);

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("Player dano");
        if (GameEffectsManager.Instance != null) GameEffectsManager.Instance.TriggerPlayerDamageShake();

        healthBlinkTimer = 0f;
        healthBlinkOn = false;
        NotifyUI();

        if (currentHealth <= 0)
        {
            GetComponent<PlayerGhostDeath>()?.TriggerDeath();
            CheckAllPlayersDead();
        }
    }

    private void CheckAllPlayersDead()
    {
        if (isReloadingScene) return;

        string currentScene = SceneManager.GetActiveScene().name;

        if (currentScene == voleiSceneName)
        {
            isReloadingScene = true;
            int loserNumber = core.ID == PlayerCore.PlayerID.Player1 ? 1 : 2;
            int winnerNumber = loserNumber == 1 ? 2 : 1;

            PlayerPrefs.SetInt("VoleiWinner", winnerNumber);
            PlayerPrefs.Save();

            SceneTransition transition = SceneTransition.Instance != null
                ? SceneTransition.Instance
                : FindFirstObjectByType<SceneTransition>();

            if (transition != null)
            {
                StartCoroutine(transition.PlayOutroAndDoAction(() =>
                {
                    isReloadingScene = false;
                    if (GameManager.Instance != null)
                    {
                        GameManager.Instance.OnBossDefeated(mapSceneName);
                    }
                    else
                    {
                        SceneManager.LoadScene(mapSceneName);
                    }
                }, SceneTransition.TransitionType.Curtains));
            }
            else
            {
                isReloadingScene = false;
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.OnBossDefeated(mapSceneName);
                }
                else
                {
                    SceneManager.LoadScene(mapSceneName);
                }
            }
            return;
        }

        PlayerHealth[] allPlayers = FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None);
        if (allPlayers.Length == 0) return;

        foreach (PlayerHealth p in allPlayers)
        {
            if (p != null && p.CurrentHealth > 0)
            {
                return;
            }
        }

        isReloadingScene = true;

        SceneTransition normalTransition = SceneTransition.Instance != null
            ? SceneTransition.Instance
            : FindFirstObjectByType<SceneTransition>();

        if (normalTransition != null)
        {
            StartCoroutine(normalTransition.PlayOutroAndDoAction(() =>
            {
                isReloadingScene = false;
                SceneManager.LoadScene(currentScene);
            }, SceneTransition.TransitionType.Curtains));
        }
        else
        {
            isReloadingScene = false;
            SceneManager.LoadScene(currentScene);
        }
    }

    public void ResetHealth()
    {
        currentHealth = maxHealth;
        healthBlinkTimer = 0f;
        healthBlinkOn = false;
        NotifyUI();
        StartInvulnerability(3.5f);
    }

    private void StartInvulnerability(float duration)
    {
        if (invulnerabilityCoroutine != null) StopCoroutine(invulnerabilityCoroutine);
        invulnerabilityCoroutine = StartCoroutine(InvulnerabilityRoutine(duration));
    }

    private IEnumerator InvulnerabilityRoutine(float duration)
    {
        isInvulnerable = true;
        yield return new WaitForSeconds(duration);
        isInvulnerable = false;
        invulnerabilityCoroutine = null;
    }

    private void UpdateHealthBlink()
    {
        if (spriteRenderer == null || core.IsDead) return;
        if (currentHealth >= maxHealth || currentHealth <= 0)
        {
            healthBlinkOn = false;
            healthBlinkTimer = 0f;
            spriteRenderer.color = core.PlayerColor;
            return;
        }

        float interval = currentHealth == 1 ? lowHealthBlinkInterval : mediumHealthBlinkInterval;
        healthBlinkTimer += Time.deltaTime;
        if (healthBlinkTimer >= interval)
        {
            healthBlinkTimer = 0f;
            healthBlinkOn = !healthBlinkOn;
        }

        Color targetColor = healthBlinkOn ? lowHealthBlinkColor : core.PlayerColor;
        targetColor.a = 1f;
        spriteRenderer.color = Color.Lerp(spriteRenderer.color, targetColor, Time.deltaTime * healthBlinkTransitionSpeed);
    }
}