using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BossCore))]
public class BossCombat : MonoBehaviour, IBossCombat
{
    private BossCore core;
    private IBossMovement movement;

    [Header("Estágios de Ataques Normais por Vida")]
    [SerializeField] public List<BossCore.BossAttackType> attacksStage3Of3 = new List<BossCore.BossAttackType>();
    [SerializeField] public List<BossCore.BossAttackType> attacksStage2Of3 = new List<BossCore.BossAttackType>();
    [SerializeField] public List<BossCore.BossAttackType> attacksStage1Of3 = new List<BossCore.BossAttackType>();

    [Header("Estágios de Ataques de Stagger por Vida")]
    [SerializeField] public List<BossCore.BossStaggerAttackType> staggerAttacksStage3Of3 = new List<BossCore.BossStaggerAttackType>();
    [SerializeField] public List<BossCore.BossStaggerAttackType> staggerAttacksStage2Of3 = new List<BossCore.BossStaggerAttackType>();
    [SerializeField] public List<BossCore.BossStaggerAttackType> staggerAttacksStage1Of3 = new List<BossCore.BossStaggerAttackType>();

    [Header("Controle dos Ataques de Stagger")]
    [SerializeField] private int normalAttacksBeforeDash = 5;
    private int normalAttackCounter;

    [Header("Sistema de Stagger")]
    [SerializeField] public float staggerChargeDuration = 1.2f;
    [SerializeField] public float staggerChargeShakeIntensity = 0.05f;
    [SerializeField] public Color staggerChargeBlinkColor = Color.red;
    [SerializeField, Min(0.001f)] private float staggerChargeBlinkInterval = 0.05f;
    [SerializeField] public float staggerDuration = 3.5f;
    [SerializeField] public float staggerKnockbackForce = 3f;
    [SerializeField] public float staggerKnockbackDuration = 0.35f;
    [SerializeField] public float staggerKnockbackHeight = 0.5f;

    [Header("Intervalo Entre Ataques")]
    [SerializeField] public float maxTimeBetweenAttacks = 3.5f;
    [SerializeField] public float minTimeBetweenAttacks = 1f;
    [SerializeField] public float arcAttackDuration = 1.2f;
    [SerializeField] public float burstAttackDuration = 1.5f;
    [SerializeField] public float circleAttackDuration = 1.5f;

    [Header("Referências dos Projéteis")]
    [SerializeField] public GameObject projectilePrefab;
    [SerializeField] public Transform firePoint;

    [Header("Ataque 1: Arco")]
    [SerializeField] public int minArcProjectileCount = 5;
    [SerializeField] public int maxArcProjectileCount = 9;
    [SerializeField] public float arcAngle = 60f;
    [SerializeField] public float arcProjectileSpeed = 10f;

    [Header("Ataque 2: Disparo Sequencial")]
    [SerializeField] public int minBurstShotCount = 4;
    [SerializeField] public int maxBurstShotCount = 8;
    [SerializeField] public float timeBetweenBurstShots = 0.25f;
    [SerializeField] public float burstProjectileSpeed = 12f;

    [Header("Ataque 3: Círculo Completo")]
    [SerializeField] public int minCircleProjectileCount = 12;
    [SerializeField] public int maxCircleProjectileCount = 24;
    [SerializeField] public float circleProjectileSpeed = 7f;

    [Header("Ataque 4: Arco em Waves")]
    [SerializeField] public int arcWaveCount = 3;
    [SerializeField] public float arcWaveInterval = 0.45f;
    [SerializeField] public float arcWaveAngleOffset = 8f;

    [Header("Ataque 5: Círculo em Waves")]
    [SerializeField] public int circleWaveCount = 3;
    [SerializeField] public float circleWaveInterval = 0.45f;
    [SerializeField] public float circleWaveRotationOffset = 10f;

    [Header("Ataque de Stagger 1: Queen Bee Dash")]
    [SerializeField] public float minQueenBeeDashSpeed = 14f;
    [SerializeField] public float maxQueenBeeDashSpeed = 24f;
    [SerializeField] public float dashPaperFlipDuration = 0.16f;
    [SerializeField] public bool spriteFacesLeftByDefault = false;
    [SerializeField] public TrailRenderer dashTrailRenderer;
    [SerializeField] public float dashWaveAmplitude = 0.6f;
    [SerializeField] public ParticleSystem dashImpactParticlesPrefab;
    [SerializeField] public int dashImpactParticleCount = 3;
    [SerializeField] public float dashParticleVerticalOffset = 0.5f;
    [SerializeField] public float dashParticleLineSpacing = 0.6f;

    [Header("Ataque de Stagger 2: Saltos e Mergulho")]
    [SerializeField] public int jumpPointCount = 5;
    [SerializeField] public float jumpDuration = 0.45f;
    [SerializeField] public float jumpHeight = 2.5f;
    [SerializeField] public float jumpPause = 0.12f;
    [SerializeField] public float finalDivePreparationHeight = 2.5f;
    [SerializeField] public float finalDivePreparationDuration = 0.3f;
    [SerializeField] public float finalDiveDuration = 0.18f;
    [SerializeField] public float groundImpactShakeDuration = 0.35f;
    [SerializeField] public ParticleSystem jumpImpactParticlesPrefab;
    [SerializeField] public int jumpImpactParticleCount = 3;
    [SerializeField] public float jumpParticleVerticalOffset = 0.5f;
    [SerializeField] public float jumpParticleLineSpacing = 0.6f;

    [Header("Referência do Chão")]
    [SerializeField] public Transform groundPoint;
    [SerializeField] public LayerMask groundLayers = ~0;
    [SerializeField] public string groundTag = "Ground";
    [SerializeField] public float groundRaycastDistance = 100f;
    [SerializeField] public float groundImpactHeight = 0.8f;

    private Coroutine behaviorCoroutine;
    private Coroutine staggerRoutineInstance;

    private void Awake()
    {
        core = GetComponent<BossCore>();
        movement = GetComponent<IBossMovement>();
        if (dashTrailRenderer != null) dashTrailRenderer.enabled = false;
    }

    public void StartBehaviorLoop()
    {
        if (behaviorCoroutine != null) StopCoroutine(behaviorCoroutine);
        behaviorCoroutine = StartCoroutine(BossBehaviorLoop());
    }

    public void TriggerStagger()
    {
        if (staggerRoutineInstance != null) StopCoroutine(staggerRoutineInstance);
        staggerRoutineInstance = StartCoroutine(StaggerRoutine());
    }

    private List<BossCore.BossAttackType> GetCurrentStageAttacks()
    {
        float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        if (healthRatio > 0.66f) return attacksStage3Of3;
        else if (healthRatio > 0.33f) return attacksStage2Of3;
        else return attacksStage1Of3;
    }

    private List<BossCore.BossStaggerAttackType> GetCurrentStageStaggerAttacks()
    {
        float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        if (healthRatio > 0.66f) return staggerAttacksStage3Of3;
        else if (healthRatio > 0.33f) return staggerAttacksStage2Of3;
        else return staggerAttacksStage1Of3;
    }

    private IEnumerator BossBehaviorLoop()
    {
        yield return new WaitForSeconds(1f);

        while (true)
        {
            if (core.IsStaggered)
            {
                core.IsActing = false;
                yield return null;
                continue;
            }

            core.IsActing = true;

            if (normalAttackCounter >= normalAttacksBeforeDash)
            {
                normalAttackCounter = 0;
                yield return StartCoroutine(StaggerChargeRoutine());

                List<BossCore.BossStaggerAttackType> availableStaggerAttacks = GetCurrentStageStaggerAttacks();
                if (availableStaggerAttacks == null || availableStaggerAttacks.Count == 0)
                    availableStaggerAttacks = new List<BossCore.BossStaggerAttackType> { BossCore.BossStaggerAttackType.QueenBeeDash };

                BossCore.BossStaggerAttackType chosenStaggerAttack = availableStaggerAttacks[Random.Range(0, availableStaggerAttacks.Count)];

                if (core.BossEffects != null) core.BossEffects.TriggerAttack();
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("boss meelee");

                if (chosenStaggerAttack == BossCore.BossStaggerAttackType.QueenBeeDash)
                    yield return StartCoroutine(QueenBeeDashAttack());
                else
                    yield return StartCoroutine(FivePointJumpAttack());
            }
            else
            {
                List<BossCore.BossAttackType> availableAttacks = GetCurrentStageAttacks();
                if (availableAttacks == null || availableAttacks.Count == 0)
                    availableAttacks = new List<BossCore.BossAttackType> { BossCore.BossAttackType.ArcProjectile };

                BossCore.BossAttackType chosenAttack = availableAttacks[Random.Range(0, availableAttacks.Count)];

                if (core.BossEffects != null) core.BossEffects.TriggerAttack();

                switch (chosenAttack)
                {
                    case BossCore.BossAttackType.ArcProjectile: yield return StartCoroutine(ArcProjectileAttack()); break;
                    case BossCore.BossAttackType.TargetedBurst: yield return StartCoroutine(TargetedBurstAttack()); break;
                    case BossCore.BossAttackType.CircleRing: yield return StartCoroutine(CircleRingAttack()); break;
                    case BossCore.BossAttackType.ArcWave: yield return StartCoroutine(ArcWaveAttack()); break;
                    case BossCore.BossAttackType.CircleWave: yield return StartCoroutine(CircleWaveAttack()); break;
                }

                normalAttackCounter++;
            }

            core.IsActing = false;

            if (core.CurrentHealth <= 0) yield break;

            if (core.IsStaggered)
            {
                yield return new WaitUntil(() => !core.IsStaggered || core.CurrentHealth <= 0);
                if (core.CurrentHealth <= 0) yield break;
            }

            movement?.ChooseNextFlightTarget();

            float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
            float rageFactor = 1f - healthRatio;
            float currentAttackCooldown = Mathf.Lerp(maxTimeBetweenAttacks, minTimeBetweenAttacks, rageFactor);

            yield return new WaitForSeconds(currentAttackCooldown);
        }
    }

    private IEnumerator StaggerChargeRoutine()
    {
        if (staggerChargeDuration <= 0f) yield break;

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsIdle", false);
            core.Animator.SetBool("IsStaggerCharging", true);
        }

        if (core.BossEffects != null) core.BossEffects.TriggerAttack();
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("boss morte");

        Vector3 originalPos = transform.position;
        float elapsed = 0f;
        float blinkTimer = 0f;
        bool useBlink = false;

        while (elapsed < staggerChargeDuration)
        {
            if (core.CurrentHealth <= 0) yield break;

            float deltaTime = Time.deltaTime;
            elapsed += deltaTime;
            blinkTimer += deltaTime;

            transform.position = (Vector2)originalPos + (Random.insideUnitCircle * staggerChargeShakeIntensity);

            if (blinkTimer >= staggerChargeBlinkInterval)
            {
                blinkTimer = 0f;
                useBlink = !useBlink;
                if (core.SpriteRenderer != null)
                {
                    core.SpriteRenderer.color = useBlink ? staggerChargeBlinkColor : Color.white;
                }
            }

            yield return null;
        }

        transform.position = originalPos;
        if (core.SpriteRenderer != null) core.SpriteRenderer.color = Color.white;

        if (core.Animator != null) core.Animator.SetBool("IsStaggerCharging", false);
    }

    private IEnumerator ArcProjectileAttack()
    {
        if (core.Animator != null)
        {
            core.Animator.SetBool("IsIdle", false);
            core.Animator.SetBool("IsRangedAttacking", true);
        }

        yield return new WaitForSeconds(0.2f);
        FireArcWave(0f);

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsRangedAttacking", false);
            core.Animator.SetBool("IsIdle", true);
        }

        yield return new WaitForSeconds(arcAttackDuration);
    }

    private IEnumerator ArcWaveAttack()
    {
        if (core.Animator != null)
        {
            core.Animator.SetBool("IsIdle", false);
            core.Animator.SetBool("IsRangedAttacking", true);
        }

        yield return new WaitForSeconds(0.2f);
        int waves = Mathf.Max(1, arcWaveCount);

        for (int wave = 0; wave < waves; wave++)
        {
            if (core.IsStaggered || core.CurrentHealth <= 0)
            {
                if (core.Animator != null)
                {
                    core.Animator.SetBool("IsRangedAttacking", false);
                    core.Animator.SetBool("IsIdle", true);
                }
                yield break;
            }
            float angleOffset = wave * arcWaveAngleOffset - ((waves - 1) * arcWaveAngleOffset * 0.5f);
            FireArcWave(angleOffset);
            if (wave < waves - 1) yield return new WaitForSeconds(arcWaveInterval);
        }

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsRangedAttacking", false);
            core.Animator.SetBool("IsIdle", true);
        }

        yield return new WaitForSeconds(arcAttackDuration);
    }

    private void FireArcWave(float extraAngle)
    {
        if (projectilePrefab == null || firePoint == null) return;
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("projetil boss");

        float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        int count = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(minArcProjectileCount, maxArcProjectileCount, 1f - healthRatio)));

        Transform nearestPlayer = movement != null ? movement.GetNearestPlayerTransform() : null;
        Vector2 baseDir = nearestPlayer != null ? ((Vector2)(nearestPlayer.position - firePoint.position)).normalized : Vector2.right;

        float baseAngle = Mathf.Atan2(baseDir.y, baseDir.x) * Mathf.Rad2Deg;
        float startAngle = -arcAngle / 2f;
        float angleStep = count > 1 ? arcAngle / (count - 1) : 0f;

        for (int i = 0; i < count; i++)
        {
            float finalAngle = baseAngle + startAngle + angleStep * i + extraAngle;
            Vector2 direction = Quaternion.Euler(0f, 0f, finalAngle) * Vector2.right;

            GameObject proj = Instantiate(projectilePrefab, firePoint.position, Quaternion.identity);
            Rigidbody2D rbProj = proj.GetComponent<Rigidbody2D>();
            if (rbProj != null) rbProj.linearVelocity = direction * arcProjectileSpeed;
        }
    }

    private IEnumerator TargetedBurstAttack()
    {
        if (core.Animator != null)
        {
            core.Animator.SetBool("IsIdle", false);
            core.Animator.SetBool("IsRangedAttacking", true);
        }

        yield return new WaitForSeconds(0.2f);
        float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        int burstCount = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(minBurstShotCount, maxBurstShotCount, 1f - healthRatio)));

        for (int i = 0; i < burstCount; i++)
        {
            if (core.IsStaggered || core.CurrentHealth <= 0)
            {
                if (core.Animator != null)
                {
                    core.Animator.SetBool("IsRangedAttacking", false);
                    core.Animator.SetBool("IsIdle", true);
                }
                yield break;
            }
            Transform nearestPlayer = movement != null ? movement.GetNearestPlayerTransform() : null;

            if (nearestPlayer != null && firePoint != null && projectilePrefab != null)
            {
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("projetil boss");

                Vector2 dirToPlayer = ((Vector2)nearestPlayer.position - (Vector2)firePoint.position).normalized;
                GameObject proj = Instantiate(projectilePrefab, firePoint.position, Quaternion.identity);
                Rigidbody2D rbProj = proj.GetComponent<Rigidbody2D>();
                if (rbProj != null) rbProj.linearVelocity = dirToPlayer * burstProjectileSpeed;
            }
            yield return new WaitForSeconds(timeBetweenBurstShots);
        }

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsRangedAttacking", false);
            core.Animator.SetBool("IsIdle", true);
        }

        yield return new WaitForSeconds(burstAttackDuration);
    }

    private IEnumerator CircleRingAttack()
    {
        if (core.Animator != null)
        {
            core.Animator.SetBool("IsIdle", false);
            core.Animator.SetBool("IsRangedAttacking", true);
        }

        yield return new WaitForSeconds(0.2f);
        FireCircleWave(0f);

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsRangedAttacking", false);
            core.Animator.SetBool("IsIdle", true);
        }

        yield return new WaitForSeconds(circleAttackDuration);
    }

    private IEnumerator CircleWaveAttack()
    {
        if (core.Animator != null)
        {
            core.Animator.SetBool("IsIdle", false);
            core.Animator.SetBool("IsRangedAttacking", true);
        }

        yield return new WaitForSeconds(0.2f);
        int waves = Mathf.Max(1, circleWaveCount);

        for (int wave = 0; wave < waves; wave++)
        {
            if (core.IsStaggered || core.CurrentHealth <= 0)
            {
                if (core.Animator != null)
                {
                    core.Animator.SetBool("IsRangedAttacking", false);
                    core.Animator.SetBool("IsIdle", true);
                }
                yield break;
            }
            FireCircleWave(wave * circleWaveRotationOffset);
            if (wave < waves - 1) yield return new WaitForSeconds(circleWaveInterval);
        }

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsRangedAttacking", false);
            core.Animator.SetBool("IsIdle", true);
        }

        yield return new WaitForSeconds(circleAttackDuration);
    }

    private void FireCircleWave(float rotationOffset)
    {
        if (projectilePrefab == null || firePoint == null) return;
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("projetil boss");

        float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        int count = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(minCircleProjectileCount, maxCircleProjectileCount, 1f - healthRatio)));
        float angleStep = 360f / count;

        for (int i = 0; i < count; i++)
        {
            float angle = i * angleStep + rotationOffset;
            Vector2 direction = Quaternion.Euler(0f, 0f, angle) * Vector2.right;

            GameObject proj = Instantiate(projectilePrefab, firePoint.position, Quaternion.identity);
            Rigidbody2D rbProj = proj.GetComponent<Rigidbody2D>();
            if (rbProj != null) rbProj.linearVelocity = direction * circleProjectileSpeed;
        }
    }

    private float GetTargetYAngleForDirection(bool faceRight)
    {
        if (spriteFacesLeftByDefault)
            return faceRight ? 180f : 0f;
        else
            return faceRight ? 0f : 180f;
    }

    private IEnumerator QueenBeeDashAttack()
    {
        if (movement == null || movement.FlightAreaCollider == null) yield break;
        Bounds bounds = movement.FlightAreaCollider.bounds;
        float padding = 0.5f;

        float[] yHeights = { bounds.min.y + 3f, bounds.min.y + 2f, bounds.min.y + 1f };
        bool startFromLeft = true;
        float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        float baseDashSpeed = Mathf.Lerp(minQueenBeeDashSpeed, maxQueenBeeDashSpeed, 1f - healthRatio);

        core.IsPaperFlipping = true;

        if (dashTrailRenderer != null) dashTrailRenderer.enabled = true;
        core.SetSpriteMaterial(core.ThinOutlineMaterial);

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("boss meelee");
        if (core.Animator != null)
        {
            core.Animator.speed = 1f;
            core.Animator.ResetTrigger("TriggerDash");
            core.Animator.SetTrigger("TriggerDash");
        }

        SetBossInstantFacing(true);

        for (int i = 0; i < yHeights.Length; i++)
        {
            if (core.IsStaggered || core.CurrentHealth <= 0)
            {
                ResetBossPaperFlip(startFromLeft);
                if (dashTrailRenderer != null) dashTrailRenderer.enabled = false;
                core.SetSpriteMaterial(core.NormalOutlineMaterial);
                yield break;
            }

            float currentY = Mathf.Clamp(yHeights[i], bounds.min.y + padding, bounds.max.y - padding);
            float startX = startFromLeft ? bounds.min.x - padding : bounds.max.x + padding;
            float targetX = startFromLeft ? bounds.max.x + padding : bounds.min.x - padding;

            yield return MoveBossToPosition(new Vector2(startX, currentY), 0.25f);

            float currentDashSpeed = Mathf.Lerp(baseDashSpeed, maxQueenBeeDashSpeed, (float)i / (yHeights.Length - 1));
            yield return MoveDynamicDash(new Vector2(targetX, currentY), currentDashSpeed, i);

            if (i < yHeights.Length - 1)
            {
                bool nextFaceRight = !startFromLeft;
                yield return StartCoroutine(PaperFlipBossRoutine(nextFaceRight));
            }

            startFromLeft = !startFromLeft;
        }

        bool lastDashFacedRight = !startFromLeft;
        ResetBossPaperFlip(lastDashFacedRight);

        if (dashTrailRenderer != null) dashTrailRenderer.enabled = false;

        if (core.BossEffects != null) core.BossEffects.TriggerImpact();
        SpawnImpactParticlesLine(dashImpactParticlesPrefab, dashImpactParticleCount, transform.position, dashParticleVerticalOffset, dashParticleLineSpacing);

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("boss dano");
        if (core.Animator != null)
        {
            core.Animator.speed = 1f;
            core.Animator.SetBool("IsIdle", false);
            core.Animator.SetBool("IsDashAttacking", false);
        }

        Vector2 knockbackDir = startFromLeft ? Vector2.right : Vector2.left;
        Vector3 initialPos = transform.position;
        Vector3 targetKnockbackPos = initialPos + (Vector3)(knockbackDir * staggerKnockbackForce);

        targetKnockbackPos.x = Mathf.Clamp(targetKnockbackPos.x, bounds.min.x + padding, bounds.max.x - padding);
        targetKnockbackPos.y = Mathf.Clamp(targetKnockbackPos.y, bounds.min.y + padding, bounds.max.y - padding);

        float elapsed = 0f;
        while (elapsed < staggerKnockbackDuration)
        {
            if (core.CurrentHealth <= 0)
            {
                core.SetSpriteMaterial(core.NormalOutlineMaterial);
                yield break;
            }
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, staggerKnockbackDuration));
            Vector3 pos = Vector3.Lerp(initialPos, targetKnockbackPos, Mathf.SmoothStep(0f, 1f, t));
            pos.y += Mathf.Sin(t * Mathf.PI) * staggerKnockbackHeight;
            transform.position = pos;
            yield return null;
        }
        transform.position = targetKnockbackPos;

        TriggerStagger();
    }

    private void SetBossInstantFacing(bool faceRight)
    {
        if (core.SpriteRenderer == null) return;
        core.SpriteRenderer.flipX = false;
        float targetY = GetTargetYAngleForDirection(faceRight);
        core.SpriteRenderer.transform.localRotation = Quaternion.Euler(0f, targetY, 0f);
    }

    private IEnumerator PaperFlipBossRoutine(bool faceRight)
    {
        if (core.SpriteRenderer == null) yield break;

        Transform spriteTrans = core.SpriteRenderer.transform;
        core.SpriteRenderer.flipX = false;

        float currentY = spriteTrans.localEulerAngles.y;
        float targetY = GetTargetYAngleForDirection(faceRight);

        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, dashPaperFlipDuration);

        while (elapsed < duration)
        {
            if (core.IsStaggered || core.CurrentHealth <= 0)
            {
                ResetBossPaperFlip(faceRight);
                yield break;
            }

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            float angleY = Mathf.Lerp(currentY, targetY, smoothT);
            spriteTrans.localRotation = Quaternion.Euler(0f, angleY, 0f);
            yield return null;
        }

        spriteTrans.localRotation = Quaternion.Euler(0f, targetY, 0f);
    }

    private void ResetBossPaperFlip(bool wasFacingRight)
    {
        core.IsPaperFlipping = false;
        if (core.SpriteRenderer == null) return;

        core.SpriteRenderer.transform.localRotation = Quaternion.identity;
        core.SpriteRenderer.flipX = spriteFacesLeftByDefault ? wasFacingRight : !wasFacingRight;
    }

    private IEnumerator MoveDynamicDash(Vector2 targetPosition, float speed, int dashIndex)
    {
        Vector2 startPos = transform.position;
        float distance = Vector2.Distance(startPos, targetPosition);
        float duration = Mathf.Max(0.01f, distance / speed);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (core.IsStaggered || core.CurrentHealth <= 0) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            Vector2 basePos = Vector2.Lerp(startPos, targetPosition, smoothT);
            float waveOffset = Mathf.Sin(t * Mathf.PI * 2f + dashIndex) * dashWaveAmplitude * (1f - t);
            transform.position = new Vector2(basePos.x, basePos.y + waveOffset);
            yield return null;
        }
        transform.position = targetPosition;
    }

    private IEnumerator FivePointJumpAttack()
    {
        int totalPoints = Mathf.Max(1, jumpPointCount);
        yield return new WaitForSeconds(0.35f);

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsIdle", false);
            core.Animator.SetBool("IsJumpAttacking", true);
        }

        core.SetSpriteMaterial(core.ThinOutlineMaterial);

        for (int i = 0; i < totalPoints; i++)
        {
            if (core.CurrentHealth <= 0 || core.IsStaggered)
            {
                core.SetSpriteMaterial(core.NormalOutlineMaterial);
                yield break;
            }

            if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("boss meelee");

            bool isFinalDive = i == totalPoints - 1;
            PlayerMovement targetPlayer = movement != null ? movement.GetNearestPlayer() : null;
            float targetX = targetPlayer != null ? targetPlayer.transform.position.x : transform.position.x;

            if (movement != null && movement.FlightAreaCollider != null)
                targetX = Mathf.Clamp(targetX, movement.FlightAreaCollider.bounds.min.x + 0.5f, movement.FlightAreaCollider.bounds.max.x - 0.5f);

            float landingY = GetGroundLandingY(targetX);
            if (core.SpriteRenderer != null) core.SpriteRenderer.flipX = targetX < transform.position.x;

            float apexY = landingY + Mathf.Max(1f, isFinalDive ? finalDivePreparationHeight : jumpHeight);
            if (movement != null && movement.FlightAreaCollider != null) apexY = Mathf.Min(apexY, movement.FlightAreaCollider.bounds.max.y - 0.5f);

            float progressFactor = (float)i / Mathf.Max(1, totalPoints - 1);
            float ascentDuration = isFinalDive ? finalDivePreparationDuration : Mathf.Lerp(jumpDuration, jumpDuration * 0.45f, progressFactor);

            if (core.Animator != null)
            {
                core.Animator.speed = 1f;
                core.Animator.ResetTrigger("TriggerJump");
                core.Animator.SetTrigger("TriggerJump");
            }

            yield return MoveBossToPosition(new Vector2(targetX, apexY), ascentDuration);
            if (core.CurrentHealth <= 0)
            {
                core.SetSpriteMaterial(core.NormalOutlineMaterial);
                yield break;
            }

            float diveDuration = isFinalDive ? finalDiveDuration : Mathf.Max(0.12f, Mathf.Lerp(jumpDuration * 0.65f, jumpDuration * 0.3f, progressFactor));
            yield return DiveBossToGround(new Vector2(targetX, landingY), diveDuration);
            if (core.CurrentHealth <= 0)
            {
                core.SetSpriteMaterial(core.NormalOutlineMaterial);
                yield break;
            }

            if (core.BossEffects != null) core.BossEffects.TriggerImpact();
            SpawnImpactParticlesLine(jumpImpactParticlesPrefab, jumpImpactParticleCount, new Vector2(targetX, landingY), jumpParticleVerticalOffset, jumpParticleLineSpacing);

            if (isFinalDive)
            {
                if (core.Animator != null) core.Animator.SetBool("IsJumpAttacking", false);

                yield return new WaitForSeconds(groundImpactShakeDuration);

                TriggerStagger();
                yield break;
            }
            yield return new WaitForSeconds(Mathf.Lerp(jumpPause, jumpPause * 0.4f, progressFactor));
        }

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsJumpAttacking", false);
            core.Animator.SetBool("IsIdle", true);
        }

        core.SetSpriteMaterial(core.NormalOutlineMaterial);
    }

    private float GetGroundLandingY(float targetX)
    {
        if (groundPoint != null) return groundPoint.position.y + groundImpactHeight;

        RaycastHit2D[] hits = Physics2D.RaycastAll(new Vector2(targetX, transform.position.y + groundRaycastDistance * 0.5f), Vector2.down, groundRaycastDistance, groundLayers);
        float closestGroundY = float.NegativeInfinity;

        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null || hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
            if (!string.IsNullOrEmpty(groundTag) && !hit.collider.CompareTag(groundTag)) continue;
            if (hit.point.y > closestGroundY) closestGroundY = hit.point.y;
        }

        if (!float.IsNegativeInfinity(closestGroundY)) return closestGroundY + groundImpactHeight;
        if (movement != null && movement.FlightAreaCollider != null) return movement.FlightAreaCollider.bounds.min.y + groundImpactHeight;
        return transform.position.y;
    }

    private IEnumerator MoveBossToPosition(Vector2 targetPosition, float duration)
    {
        Vector2 startPosition = transform.position;
        float elapsed = 0f;
        duration = Mathf.Max(0.01f, duration);

        while (elapsed < duration)
        {
            if (core.CurrentHealth <= 0) yield break;
            elapsed += Time.deltaTime;
            transform.position = Vector2.Lerp(startPosition, targetPosition, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
        }
        transform.position = targetPosition;
    }

    private IEnumerator DiveBossToGround(Vector2 landingPosition, float duration)
    {
        Vector2 startPosition = transform.position;
        float elapsed = 0f;
        duration = Mathf.Max(0.01f, duration);

        while (elapsed < duration)
        {
            if (core.CurrentHealth <= 0) yield break;
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float fallT = t * t * (3f - 2f * t);
            transform.position = new Vector2(landingPosition.x, Mathf.Lerp(startPosition.y, landingPosition.y, fallT));
            yield return null;
        }
        transform.position = landingPosition;
    }

    private IEnumerator StaggerRoutine()
    {
        core.IsStaggered = true;
        core.SetSpriteMaterial(core.NormalOutlineMaterial);

        if (core.Animator != null)
        {
            core.Animator.speed = 1f;
            core.Animator.SetBool("IsIdle", false);
            core.Animator.SetBool("IsStaggered", true);
        }

        yield return new WaitForSeconds(staggerDuration);

        core.IsStaggered = false;

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsStaggered", false);
            core.Animator.SetBool("IsIdle", true);
            core.Animator.CrossFade("Idle", 0f);
        }

        transform.rotation = Quaternion.identity;
        GetComponent<BossHealth>()?.UpdateSpriteRotation();
        staggerRoutineInstance = null;
    }

    private void SpawnImpactParticlesLine(ParticleSystem prefab, int count, Vector3 centerPos, float verticalOffset, float spacing)
    {
        if (prefab == null || count <= 0) return;

        float totalWidth = (count - 1) * spacing;
        float startX = centerPos.x - (totalWidth * 0.5f);
        float spawnY = centerPos.y - verticalOffset;

        for (int i = 0; i < count; i++)
        {
            Vector3 spawnPos = new Vector3(startX + (i * spacing), spawnY, centerPos.z);
            ParticleSystem ps = Instantiate(prefab, spawnPos, Quaternion.identity);
            ps.Play();
            Destroy(ps.gameObject, 2f);
        }
    }
}