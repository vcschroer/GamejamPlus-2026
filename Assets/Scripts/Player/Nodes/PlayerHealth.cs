using System.Collections;
using UnityEngine;
using UnityEngine.UI;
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
    [SerializeField] private Image[] lifeIcons;

    [Header("Cena de Vôlei")]
    [SerializeField] private string voleiSceneName = "Volei";
    [SerializeField] private string mapSceneName = "Map";

    [Header("Invulnerabilidade & Dano")]
    [SerializeField] private float invulnerabilityDuration = 1f;
    [SerializeField] private float bossKnockbackForce = 26f;
    [SerializeField] private float bossKnockbackDuration = 0.3f;
    [SerializeField] private float bossKnockbackUpward = 0.75f;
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
    [SerializeField] private SpriteRenderer spriteRenderer;

    private static bool isReloadingScene = false;

    private void Awake()
    {
        isReloadingScene = false;
        core = GetComponent<PlayerCore>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        baseMaxHealth = maxHealth;
        currentHealth = maxHealth;
        UpdateLifeUI();
    }

    private void Start()
    {
        if (GameManager.Instance != null && !isTutorialMode)
        {
            GameManager.Instance.ApplyPowerUpsToPlayer(gameObject);
        }
    }

    private void Update()
    {
        UpdateHealthBlink();
    }

    public void ApplyExtraHealthBonus(int bonusHealth)
    {
        if (isTutorialMode) return;

        maxHealth = baseMaxHealth + Mathf.Max(0, bonusHealth);
        currentHealth = maxHealth;
        UpdateLifeUI();

        if (PlayerUI.Instance != null)
        {
            PlayerUI.Instance.UpdateHealth(core.ID, currentHealth);
        }
    }

    public void SetDashInvulnerable(bool active)
    {
        isDashInvulnerable = active;
    }

    public void SetTutorialHealth(int health)
    {
        maxHealth = health;
        currentHealth = health;
        UpdateLifeUI();
        if (PlayerUI.Instance != null)
            PlayerUI.Instance.UpdateHealth(core.ID, currentHealth);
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

        Vector2 direction = (Vector2)transform.position - bossPos;
        if (direction.sqrMagnitude < 0.001f) direction = Vector2.right;
        direction.Normalize();
        direction.y = Mathf.Max(direction.y, bossKnockbackUpward);
        direction.Normalize();

        onKnockback?.Invoke(direction, bossKnockbackForce, bossKnockbackDuration);
        StartInvulnerability(invulnerabilityDuration);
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
        if (PlayerUI.Instance != null) PlayerUI.Instance.UpdateHealth(core.ID, currentHealth);

        healthBlinkTimer = 0f;
        healthBlinkOn = false;
        UpdateLifeUI();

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

            if (GameManager.Instance != null)
            {
                GameManager.Instance.pendingCardDraftAfterBoss = true;
            }

            SceneTransition transition = SceneTransition.Instance != null
                ? SceneTransition.Instance
                : FindFirstObjectByType<SceneTransition>();

            if (transition != null)
            {
                StartCoroutine(transition.PlayOutroAndDoAction(() =>
                {
                    isReloadingScene = false;
                    SceneManager.LoadScene(mapSceneName);
                }, SceneTransition.TransitionType.Curtains));
            }
            else
            {
                isReloadingScene = false;
                SceneManager.LoadScene(mapSceneName);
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
        UpdateLifeUI();
        if (PlayerUI.Instance != null) PlayerUI.Instance.UpdateHealth(core.ID, currentHealth);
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

    private void UpdateLifeUI()
    {
        if (lifeIcons == null) return;
        for (int i = 0; i < lifeIcons.Length; i++)
        {
            if (lifeIcons[i] != null) lifeIcons[i].gameObject.SetActive(i < currentHealth);
        }
    }
}