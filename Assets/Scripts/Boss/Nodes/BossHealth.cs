using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(BossCore))]
public class BossHealth : MonoBehaviour
{
    private BossCore core;
    private bool isSlimeBoss;
    private bool healthNarrationPlayed = false;

    [Header("Narração de Vida")]
    [SerializeField] private string normalBossLowHealthNarrationId = "LowHealth_1_3";
    [SerializeField] private string slimeBossMidHealthNarrationId = "SlimeHealth_2_3";

    [Header("Áudio")]
    [SerializeField, Min(1)] private int audioVolumeLayers = 2;

    [Header("Efeito Visual de Dano & Partículas")]
    [SerializeField] private ParticleSystem damageParticleSystemPrefab;
    [SerializeField] private int damageParticleCount = 1;
    [SerializeField] private ParticleSystem deathBatParticlesPrefab;
    [SerializeField] private int deathBatParticleCount = 5;
    [SerializeField] private float particleSpawnRadius = 1.5f;

    [Header("Anti-Dano Duplo")]
    [SerializeField] private float damageCooldown = 0.25f;

    [Header("Piscar Conforme a Vida")]
    [SerializeField] private Color lowHealthBlinkColor = Color.red;
    [SerializeField, Min(0.01f)] private float mediumHealthBlinkInterval = 0.65f;
    [SerializeField, Min(0.01f)] private float lowHealthBlinkInterval = 0.15f;

    [Header("Inclinação Visual e Cordas")]
    [SerializeField] private float leftLeanAngle = 8f;
    [SerializeField] private float staggerWobbleMultiplier = 1f;
    [SerializeField] private float staggerWobbleAngle = 5f;
    [SerializeField] private float staggerWobbleSpeed = 5f;

    [Header("Animação de Morte")]
    [SerializeField] private float deathPullUpDistance = 14f;
    [SerializeField] private float deathPullUpDuration = 1.2f;
    [SerializeField] private float deathPullUpDelay = 0.1f;
    [SerializeField] private float deathSwayAngle = 6f;
    [SerializeField] private float deathSwaySpeed = 10f;
    [SerializeField] private bool returnToStartHeight = true;

    private Coroutine healthBlinkCoroutine;
    private Coroutine deathSequenceCoroutine;
    private Color originalSpriteColor = Color.white;
    private Transform spriteVisualTransform;
    private Quaternion spriteBaseLocalRotation = Quaternion.identity;
    private float currentLeanAngle;
    private int lastHealthForVisuals = -1;
    private bool isDying = false;
    private float initialSceneY;
    private float lastDamageTime = -99f;

    private void Awake()
    {
        core = GetComponent<BossCore>();
        isSlimeBoss = GetComponent<BossSlimeCombat>() != null;
        initialSceneY = transform.position.y;

        if (core.SpriteRenderer != null)
        {
            originalSpriteColor = core.SpriteRenderer.color;
            spriteVisualTransform = core.SpriteRenderer.transform;
            spriteBaseLocalRotation = spriteVisualTransform.localRotation;
        }
    }

    private void Start()
    {
        UpdateHealthVisuals(forceUpdate: true);
    }

    private void PlayBossSound(string soundName)
    {
        if (SoundManager.Instance == null || string.IsNullOrEmpty(soundName)) return;
        int layers = Mathf.Max(1, audioVolumeLayers);
        for (int i = 0; i < layers; i++)
        {
            SoundManager.Instance.PlaySound(soundName);
        }
    }

    public void TakeDamage(int damageAmount)
    {
        if (isDying || core.IsDead) return;
        if (Time.time - lastDamageTime < damageCooldown) return;

        if (!core.IsStaggered)
        {
            Debug.Log("O Boss está protegido! Aguarde o Stagger para causar dano.");
            return;
        }

        lastDamageTime = Time.time;

        int beforeHp = core.CurrentHealth;
        core.CurrentHealth = Mathf.Clamp(core.CurrentHealth - damageAmount, 0, core.MaxHealth);
        Debug.Log($"[BossHealth] {name} recebeu {damageAmount} | HP: {beforeHp} -> {core.CurrentHealth}/{core.MaxHealth}");

        PlayBossSound("boss dano");
        if (core.BossEffects != null) core.BossEffects.TriggerDamage();

        SpawnDamageParticleSystemRandomlyOnSprite();
        UpdateHealthVisuals();
        CheckHealthNarration();

        core.IsStaggered = false;
        if (core.Animator != null) core.Animator.SetBool("IsStaggered", false);

        transform.rotation = Quaternion.identity;
        UpdateSpriteRotation();

        if (core.CurrentHealth <= 0)
        {
            Debug.LogWarning($"[BossHealth] Die() chamado em {name}\n{System.Environment.StackTrace}");
            Die();
        }
    }

    private void CheckHealthNarration()
    {
        if (healthNarrationPlayed || core.CurrentHealth <= 0) return;

        float ratio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);

        if (isSlimeBoss)
        {
            if (ratio <= (2f / 3f) && !string.IsNullOrEmpty(slimeBossMidHealthNarrationId))
            {
                healthNarrationPlayed = true;
                NarrationManager.Instance?.PlayNarration(slimeBossMidHealthNarrationId);
            }
        }
        else
        {
            if (ratio <= (1f / 3f) && !string.IsNullOrEmpty(normalBossLowHealthNarrationId))
            {
                healthNarrationPlayed = true;
                NarrationManager.Instance?.PlayNarration(normalBossLowHealthNarrationId);
            }
        }
    }

    private void SpawnDamageParticleSystemRandomlyOnSprite()
    {
        if (damageParticleSystemPrefab != null)
        {
            for (int i = 0; i < damageParticleCount; i++)
            {
                Vector3 spawnPos = transform.position + (Vector3)(Random.insideUnitCircle * particleSpawnRadius);

                if (core.SpriteRenderer != null)
                {
                    Bounds spriteBounds = core.SpriteRenderer.bounds;
                    float randomX = Random.Range(spriteBounds.min.x, spriteBounds.max.x);
                    float randomY = Random.Range(spriteBounds.min.y, spriteBounds.max.y);
                    spawnPos = new Vector3(randomX, randomY, transform.position.z);
                }

                ParticleSystem ps = Instantiate(damageParticleSystemPrefab, spawnPos, Quaternion.identity);
                ps.Play();
                Destroy(ps.gameObject, ps.main.duration + ps.main.startLifetime.constantMax);
            }
        }
    }

    public void UpdateHealthVisuals(bool forceUpdate = false)
    {
        int safeMaxHealth = Mathf.Max(1, core.MaxHealth);
        core.CurrentHealth = Mathf.Clamp(core.CurrentHealth, 0, safeMaxHealth);

        if (core.PuppetStrings != null)
        {
            core.PuppetStrings.SetHealth(core.CurrentHealth, safeMaxHealth);
            currentLeanAngle = core.PuppetStrings.LeftStringLost ? leftLeanAngle * 2f : 0f;
        }
        else
        {
            currentLeanAngle = 0f;
        }

        if (!forceUpdate && lastHealthForVisuals == core.CurrentHealth) return;
        lastHealthForVisuals = core.CurrentHealth;

        if (healthBlinkCoroutine != null)
        {
            StopCoroutine(healthBlinkCoroutine);
            healthBlinkCoroutine = null;
        }

        if (core.SpriteRenderer != null) core.SpriteRenderer.color = originalSpriteColor;

        if (core.CurrentHealth > 0 && core.CurrentHealth < safeMaxHealth)
            healthBlinkCoroutine = StartCoroutine(HealthBlinkRoutine());
    }

    private IEnumerator HealthBlinkRoutine()
    {
        float ratio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        float interval = ratio > (1f / 3f) ? mediumHealthBlinkInterval : lowHealthBlinkInterval;
        bool useBlinkColor = false;

        while (core.CurrentHealth > 0 && !core.IsDead)
        {
            if (core.SpriteRenderer != null)
            {
                useBlinkColor = !useBlinkColor;
                core.SpriteRenderer.color = useBlinkColor ? lowHealthBlinkColor : originalSpriteColor;
            }
            yield return new WaitForSeconds(interval);
        }

        if (core.SpriteRenderer != null) core.SpriteRenderer.color = originalSpriteColor;
        healthBlinkCoroutine = null;
    }

    public void UpdateSpriteRotation()
    {
        if (core.IsDead) return;
        if (spriteVisualTransform == null || spriteVisualTransform == transform) return;

        float staggerWobble = core.IsStaggered
            ? Mathf.Sin(Time.time * staggerWobbleSpeed) * staggerWobbleAngle * staggerWobbleMultiplier
            : 0f;

        spriteVisualTransform.localRotation = spriteBaseLocalRotation * Quaternion.Euler(0f, 0f, currentLeanAngle + staggerWobble);
    }

    private void DisableAllBossScripts()
    {
        MonoBehaviour[] scripts = GetComponentsInChildren<MonoBehaviour>(true);
        foreach (MonoBehaviour mb in scripts)
        {
            if (mb == null) continue;
            if (mb == this) continue;
            if (mb == core) continue;
            if (mb == core.PuppetStrings) continue;
            if (mb == core.BossEffects) continue;

            mb.StopAllCoroutines();
            mb.enabled = false;
        }

        Collider2D[] allCols = GetComponentsInChildren<Collider2D>(true);
        foreach (Collider2D col in allCols)
        {
            if (col != null) col.enabled = false;
        }
    }

    private void Die()
    {
        if (isDying) return;
        isDying = true;

        core.NotifyDeath();

        PlayBossSound("boss morte");

        if (deathBatParticlesPrefab != null)
        {
            for (int i = 0; i < deathBatParticleCount; i++)
            {
                Vector3 spawnPos = transform.position + (Vector3)(Random.insideUnitCircle * particleSpawnRadius);
                if (core.SpriteRenderer != null)
                {
                    Bounds spriteBounds = core.SpriteRenderer.bounds;
                    spawnPos = new Vector3(Random.Range(spriteBounds.min.x, spriteBounds.max.x), Random.Range(spriteBounds.min.y, spriteBounds.max.y), transform.position.z);
                }

                ParticleSystem batParticles = Instantiate(deathBatParticlesPrefab, spawnPos, Quaternion.identity);
                batParticles.Play();
                Destroy(batParticles.gameObject, batParticles.main.duration + batParticles.main.startLifetime.constantMax);
            }
        }

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsIntro", false);
            core.Animator.SetBool("IsIdle", false);
            core.Animator.SetBool("IsRangedAttacking", false);
            core.Animator.SetBool("IsDashAttacking", false);
            core.Animator.SetBool("IsJumpAttacking", false);
            core.Animator.SetBool("IsStaggered", false);
            core.Animator.SetBool("IsStaggerCharging", false);
        }

        if (healthBlinkCoroutine != null)
        {
            StopCoroutine(healthBlinkCoroutine);
            healthBlinkCoroutine = null;
        }

        core.SetActiveCollider(null);
        core.SetSpriteMaterial(core.NormalOutlineMaterial);

        if (core.Rb != null)
        {
            core.Rb.linearVelocity = Vector2.zero;
            core.Rb.angularVelocity = 0f;
            core.Rb.simulated = false;
        }

        DisableAllBossScripts();

        if (deathSequenceCoroutine != null) StopCoroutine(deathSequenceCoroutine);
        deathSequenceCoroutine = StartCoroutine(DeathSequenceRoutine());
    }

    private IEnumerator DeathSequenceRoutine()
    {
        Coroutine pullCoroutine = StartCoroutine(PullUpByStringsRoutine());

        string nextScene = string.IsNullOrEmpty(core.NextSceneAfterBoss) ? "Map" : core.NextSceneAfterBoss;

        SceneTransition transition = SceneTransition.Instance != null
            ? SceneTransition.Instance
            : FindFirstObjectByType<SceneTransition>();

        if (transition != null)
        {
            bool transitionDone = false;
            transition.StartCoroutine(transition.PlayOutroAndDoAction(() =>
            {
                transitionDone = true;
            }, SceneTransition.TransitionType.Curtains));

            while (!transitionDone)
            {
                yield return null;
            }
        }
        else
        {
            yield return pullCoroutine;
        }

        LoadNextSceneAfterBoss(nextScene);
    }

    private IEnumerator PullUpByStringsRoutine()
    {
        if (deathPullUpDelay > 0f)
        {
            float delayElapsed = 0f;
            while (delayElapsed < deathPullUpDelay)
            {
                delayElapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        Vector3 startPos = transform.position;
        float targetY = returnToStartHeight
            ? Mathf.Max(startPos.y + deathPullUpDistance, initialSceneY + deathPullUpDistance)
            : startPos.y + deathPullUpDistance;
        Vector3 endPos = new Vector3(startPos.x, targetY, startPos.z);

        float elapsed = 0f;
        float duration = Mathf.Max(0.05f, deathPullUpDuration);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            float easedT = t * t;
            transform.position = Vector3.Lerp(startPos, endPos, easedT);

            if (spriteVisualTransform != null && spriteVisualTransform != transform)
            {
                float sway = Mathf.Sin(elapsed * deathSwaySpeed) * deathSwayAngle * (1f - t * 0.3f);
                spriteVisualTransform.localRotation = spriteBaseLocalRotation * Quaternion.Euler(0f, 0f, currentLeanAngle + sway);
            }

            yield return null;
        }

        transform.position = endPos;
    }

    private void LoadNextSceneAfterBoss(string nextScene)
    {
        if (GameManager.Instance != null)
        {
            if (SceneManager.GetActiveScene().name == "Tutorial Game")
                GameManager.Instance.CompleteTutorialAndGoToMap(nextScene);
            else
                GameManager.Instance.OnBossDefeated(nextScene);
        }
        else
        {
            SceneManager.LoadScene(nextScene);
        }
    }
}