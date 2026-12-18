using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BossCore))]
public class BossSlimeCombat : MonoBehaviour, IBossCombat
{
    public enum SlimeNormalAttackType
    {
        CurvedArcProjectile = 0,
        ChargedPlayerJump = 1
    }

    private BossCore core;
    private IBossMovement movement;
    private BossSlimeMovement slimeMovement;

    [Header("Nomes Exatos dos Estados no Animator")]
    [SerializeField] private string idleStateName = "Boss Idle";
    [SerializeField] private string rangedStateName = "Boss Range";
    [SerializeField] private string staggerChargeStateName = "Charging";
    [SerializeField] private string staggerStateName = "Stagger";

    [Header("Sincronia da Animação de Pulo")]
    [Range(0.05f, 0.9f)]
    [SerializeField] private float jumpAirFreezeNormalizedTime = 0.45f;
    [SerializeField] private float jumpLandingAnimDuration = 0.25f;

    [Header("Estágios de Ataques Normais por Vida")]
    [SerializeField]
    private List<SlimeNormalAttackType> attacksStage3Of3 = new List<SlimeNormalAttackType>
    {
        SlimeNormalAttackType.CurvedArcProjectile,
        SlimeNormalAttackType.ChargedPlayerJump
    };
    [SerializeField]
    private List<SlimeNormalAttackType> attacksStage2Of3 = new List<SlimeNormalAttackType>
    {
        SlimeNormalAttackType.CurvedArcProjectile,
        SlimeNormalAttackType.ChargedPlayerJump
    };
    [SerializeField]
    private List<SlimeNormalAttackType> attacksStage1Of3 = new List<SlimeNormalAttackType>
    {
        SlimeNormalAttackType.CurvedArcProjectile,
        SlimeNormalAttackType.ChargedPlayerJump
    };

    [Header("Controle de Ciclo & Intervalos")]
    [SerializeField] private int normalAttacksBeforeRicochet = 4;
    [SerializeField] private float maxTimeBetweenAttacks = 3.0f;
    [SerializeField] private float minTimeBetweenAttacks = 1.0f;
    private int normalAttackCounter;

    [Header("Sistema de Stagger")]
    [SerializeField] private float staggerChargeDuration = 1.1f;
    [SerializeField] private float staggerChargeShakeIntensity = 0.06f;
    [SerializeField] private Color staggerChargeBlinkColor = Color.red;
    [SerializeField, Min(0.001f)] private float staggerChargeBlinkInterval = 0.05f;
    [SerializeField] private float staggerDuration = 3.8f;

    [Header("Ataque Normal 1: Projétil em Arco Curvo")]
    [SerializeField] private GameObject slimeProjectilePrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private int minArcProjectiles = 1;
    [SerializeField] private int maxArcProjectiles = 3;
    [SerializeField] private float arcWindupDuration = 0.45f;
    [SerializeField] private float arcAttackAnimHoldTime = 0.75f;
    [SerializeField] private float arcProjectileGravityScale = 1.6f;
    [SerializeField] private float minArcFlightTime = 1.05f;
    [SerializeField] private float maxArcFlightTime = 1.45f;
    [SerializeField] private float minArcHorizontalDistance = 3.5f;
    [SerializeField] private float arcSpreadSpacingX = 2.0f;
    [SerializeField] private float arcAttackRecoveryTime = 0.9f;

    [Header("Ataque Normal 2: Salto Carregado no Player")]
    [SerializeField] private float jumpChargeDuration = 0.65f;
    [SerializeField] private float jumpAttackHeight = 4.5f;
    [SerializeField] private float minJumpAttackDuration = 0.45f;
    [SerializeField] private float maxJumpAttackDuration = 0.75f;
    [SerializeField] private float jumpAttackRecoveryTime = 0.6f;
    [SerializeField] private ParticleSystem jumpImpactParticlesPrefab;
    [SerializeField] private int jumpImpactParticleCount = 3;
    [SerializeField] private float jumpParticleLineSpacing = 0.6f;
    [SerializeField] private float jumpImpactPropsMultiplier = 1.3f;

    [Header("Ataque de Stagger: Ricochete na Arena")]
    [SerializeField] private float minRicochetSpeed = 16f;
    [SerializeField] private float maxRicochetSpeed = 24f;
    [SerializeField] private float ricochetArcGravity = 26f;
    [SerializeField] private float ricochetHorizontalDrag = 0.65f;
    [SerializeField] private float ricochetBounceBoostMultiplier = 1.15f;
    [SerializeField] private float ricochetFloorLaunchSpeed = 18f;
    [SerializeField] private float ricochetWallUpwardLift = 9f;
    [SerializeField] private int minRicochetBounces = 7;
    [SerializeField] private int maxRicochetBounces = 12;
    [SerializeField] private Vector2 ricochetBoxSizeOverride = Vector2.zero;
    [SerializeField] private bool clampToArenaCollider = false;
    [SerializeField] private TrailRenderer ricochetTrailRenderer;
    [SerializeField] private ParticleSystem ricochetBounceParticlesPrefab;
    [SerializeField] private float ricochetFallToGroundDuration = 0.25f;
    [SerializeField] private float ricochetFloorPropsMultiplier = 1.1f;

    [Header("Variação e Volume do Áudio do Slime")]
    [SerializeField] private Vector2 slimeAudioPitchRange = new Vector2(0.9f, 1.12f);
    [SerializeField, Min(1)] private int slimeAudioVolumeLayers = 2;
    [SerializeField, Min(1)] private int slimeAudioRepeatCount = 2;
    [SerializeField, Min(0f)] private float slimeAudioRepeatDelay = 0.045f;

    [Header("Referência do Chão e Paredes")]
    [SerializeField] private Transform groundPoint;
    [SerializeField] private LayerMask arenaObstacleLayers = ~0;
    [SerializeField] private string groundTag = "Ground";
    [SerializeField] private float groundRaycastDistance = 50f;
    [SerializeField] private float groundSurfaceOffset = 0.0f;

    private Coroutine behaviorCoroutine;
    private Coroutine staggerRoutineInstance;

    private void Awake()
    {
        core = GetComponent<BossCore>();
        movement = GetComponent<IBossMovement>();
        slimeMovement = GetComponent<BossSlimeMovement>();

        if (ricochetTrailRenderer != null)
        {
            ricochetTrailRenderer.enabled = false;
        }
    }

    private void PlaySlimeSound(string soundName, float minPitchOffset = 0f, float maxPitchOffset = 0f)
    {
        if (SoundManager.Instance == null) return;
        StartCoroutine(PlaySlimeSoundRoutine(soundName, minPitchOffset, maxPitchOffset));
    }

    private IEnumerator PlaySlimeSoundRoutine(string soundName, float minPitchOffset, float maxPitchOffset)
    {
        if (SoundManager.Instance == null) yield break;

        AudioSource src = SoundManager.Instance.GetComponent<AudioSource>();
        float previousPitch = src != null ? src.pitch : 1f;

        for (int r = 0; r < slimeAudioRepeatCount; r++)
        {
            if (src != null)
            {
                float minP = Mathf.Max(0.1f, slimeAudioPitchRange.x + minPitchOffset);
                float maxP = Mathf.Max(minP, slimeAudioPitchRange.y + maxPitchOffset);
                src.pitch = Random.Range(minP, maxP);
            }

            for (int l = 0; l < slimeAudioVolumeLayers; l++)
            {
                SoundManager.Instance.PlaySound(soundName);
            }

            if (r < slimeAudioRepeatCount - 1 && slimeAudioRepeatDelay > 0f)
            {
                yield return new WaitForSeconds(slimeAudioRepeatDelay);
            }
        }

        if (src != null)
        {
            src.pitch = previousPitch;
        }
    }

    public void StartBehaviorLoop()
    {
        if (behaviorCoroutine != null) StopCoroutine(behaviorCoroutine);
        behaviorCoroutine = StartCoroutine(SlimeBehaviorLoop());
    }

    public void TriggerStagger()
    {
        if (staggerRoutineInstance != null) StopCoroutine(staggerRoutineInstance);
        staggerRoutineInstance = StartCoroutine(StaggerRoutine());
    }

    private void EnsureAnimatorPlaying()
    {
        if (core.Animator == null) return;
        core.Animator.enabled = true;
        core.Animator.speed = 1f;
    }

    private void ResetAllBoolStates()
    {
        if (core.Animator == null) return;
        core.Animator.SetBool("IsRangedAttacking", false);
        core.Animator.SetBool("IsStaggered", false);
        core.Animator.SetBool("IsIdle", false);
        core.Animator.SetBool("IsIntro", false);
        core.Animator.SetBool("IsStaggerCharging", false);
    }

    private void PlayStateIfNotPlaying(string stateName)
    {
        if (core.Animator == null || string.IsNullOrEmpty(stateName)) return;
        int hash = Animator.StringToHash(stateName);
        if (!core.Animator.HasState(0, hash)) return;

        AnimatorStateInfo info = core.Animator.GetCurrentAnimatorStateInfo(0);
        if (info.shortNameHash != hash)
        {
            core.Animator.Play(hash, 0, 0f);
        }
    }

    private void ReturnToIdle()
    {
        EnsureAnimatorPlaying();
        ResetAllBoolStates();
        if (core.Animator != null)
        {
            core.Animator.SetBool("IsIdle", true);
            PlayStateIfNotPlaying(idleStateName);
        }
    }

    private List<SlimeNormalAttackType> GetCurrentStageAttacks()
    {
        float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        if (healthRatio > 0.66f) return attacksStage3Of3;
        if (healthRatio > 0.33f) return attacksStage2Of3;
        return attacksStage1Of3;
    }

    private IEnumerator SlimeBehaviorLoop()
    {
        yield return new WaitForSeconds(0.8f);

        while (true)
        {
            if (core.IsStaggered)
            {
                core.IsActing = false;
                yield return null;
                continue;
            }

            core.IsActing = true;

            if (slimeMovement != null)
            {
                while (slimeMovement.IsHopping)
                {
                    if (core.IsStaggered || core.CurrentHealth <= 0) break;
                    yield return null;
                }
                slimeMovement.SnapToGroundNow();
            }

            if (normalAttackCounter >= normalAttacksBeforeRicochet)
            {
                normalAttackCounter = 0;
                yield return StartCoroutine(StaggerChargeRoutine());
                yield return StartCoroutine(ArenaRicochetStaggerAttack());
            }
            else
            {
                List<SlimeNormalAttackType> pool = GetCurrentStageAttacks();
                if (pool == null || pool.Count == 0)
                {
                    pool = new List<SlimeNormalAttackType>
                    {
                        SlimeNormalAttackType.CurvedArcProjectile,
                        SlimeNormalAttackType.ChargedPlayerJump
                    };
                }

                SlimeNormalAttackType chosen = pool[Random.Range(0, pool.Count)];

                if (chosen == SlimeNormalAttackType.CurvedArcProjectile)
                {
                    yield return StartCoroutine(CurvedArcProjectileAttack());
                }
                else
                {
                    yield return StartCoroutine(ChargedPlayerJumpAttack());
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

            slimeMovement?.SnapToGroundNow();
            ReturnToIdle();
            movement?.ChooseNextFlightTarget();

            float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
            float rageFactor = 1f - healthRatio;
            float cooldown = Mathf.Lerp(maxTimeBetweenAttacks, minTimeBetweenAttacks, rageFactor);

            yield return new WaitForSeconds(cooldown);
        }
    }

    private IEnumerator StaggerChargeRoutine()
    {
        if (staggerChargeDuration <= 0f) yield break;

        slimeMovement?.SnapToGroundNow();
        EnsureAnimatorPlaying();
        ResetAllBoolStates();
        if (core.Animator != null)
        {
            core.Animator.SetBool("IsStaggerCharging", true);
            PlayStateIfNotPlaying(staggerChargeStateName);
        }

        if (core.BossEffects != null) core.BossEffects.TriggerAttack();
        PlaySlimeSound("slime boss morte", -0.05f, -0.02f);

        Vector3 originalPos = transform.position;
        float elapsed = 0f;
        float blinkTimer = 0f;
        bool useBlink = false;

        while (elapsed < staggerChargeDuration)
        {
            if (core.CurrentHealth <= 0) yield break;

            float dt = Time.deltaTime;
            elapsed += dt;
            blinkTimer += dt;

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

    private IEnumerator CurvedArcProjectileAttack()
    {
        slimeMovement?.SnapToGroundNow();
        EnsureAnimatorPlaying();
        ResetAllBoolStates();

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsRangedAttacking", true);
            PlayStateIfNotPlaying(rangedStateName);
        }

        float windupElapsed = 0f;
        float windupTime = Mathf.Max(0.15f, arcWindupDuration);

        while (windupElapsed < windupTime)
        {
            if (core.CurrentHealth <= 0 || core.IsStaggered)
            {
                slimeMovement?.SnapToGroundNow();
                ReturnToIdle();
                yield break;
            }

            windupElapsed += Time.deltaTime;

            Transform trackedPlayer = movement != null ? movement.GetNearestPlayerTransform() : null;
            if (core.SpriteRenderer != null && trackedPlayer != null)
            {
                core.SpriteRenderer.flipX = trackedPlayer.position.x < transform.position.x;
            }

            yield return null;
        }

        if (core.BossEffects != null) core.BossEffects.TriggerAttack();
        FireCurvedArcProjectiles();

        float holdElapsed = 0f;
        float minHold = Mathf.Max(0.1f, arcAttackAnimHoldTime);
        while (holdElapsed < minHold)
        {
            if (core.CurrentHealth <= 0 || core.IsStaggered)
            {
                slimeMovement?.SnapToGroundNow();
                ReturnToIdle();
                yield break;
            }

            holdElapsed += Time.deltaTime;
            yield return null;
        }

        slimeMovement?.SnapToGroundNow();
        ReturnToIdle();

        yield return new WaitForSeconds(arcAttackRecoveryTime);
    }

    private void FireCurvedArcProjectiles()
    {
        if (slimeProjectilePrefab == null)
        {
            Debug.LogWarning("[BossSlimeCombat] Slime Projectile Prefab não está atribuído no Inspector!");
            return;
        }

        PlaySlimeSound("slime projetil boss", 0f, 0.08f);

        bool facingLeft = core.SpriteRenderer != null && core.SpriteRenderer.flipX;
        Vector3 origin = firePoint != null
            ? firePoint.position
            : transform.position + new Vector3(facingLeft ? -0.4f : 0.4f, 0.4f, 0f);

        Transform targetPlayer = movement != null ? movement.GetNearestPlayerTransform() : null;
        float dirSign = facingLeft ? -1f : 1f;

        Vector2 baseTargetPos;
        if (targetPlayer != null)
        {
            float dx = targetPlayer.position.x - origin.x;
            if (Mathf.Abs(dx) < minArcHorizontalDistance)
            {
                float sign = Mathf.Approximately(dx, 0f) ? dirSign : Mathf.Sign(dx);
                dx = sign * minArcHorizontalDistance;
            }
            baseTargetPos = new Vector2(origin.x + dx, targetPlayer.position.y);
        }
        else
        {
            baseTargetPos = (Vector2)origin + new Vector2(dirSign * Mathf.Max(5f, minArcHorizontalDistance), 0f);
        }

        float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        float rageFactor = 1f - healthRatio;
        int count = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(minArcProjectiles, maxArcProjectiles, rageFactor)));

        float gravity = Mathf.Abs(Physics2D.gravity.y) * Mathf.Max(0.2f, arcProjectileGravityScale);
        float startOffsetX = -((count - 1) * arcSpreadSpacingX) * 0.5f;

        Collider2D[] bossColliders = GetComponentsInChildren<Collider2D>();

        for (int i = 0; i < count; i++)
        {
            Vector2 targetPos = baseTargetPos + new Vector2(startOffsetX + (i * arcSpreadSpacingX), 0f);
            float flightTime = Mathf.Lerp(minArcFlightTime, maxArcFlightTime, count > 1 ? (float)i / (count - 1) : 0.5f);

            Vector2 displacement = targetPos - (Vector2)origin;
            float vx = displacement.x / flightTime;
            float vy = (displacement.y + 0.5f * gravity * flightTime * flightTime) / flightTime;

            GameObject proj = Instantiate(slimeProjectilePrefab, origin, Quaternion.identity);

            Collider2D[] projColliders = proj.GetComponentsInChildren<Collider2D>();
            for (int b = 0; b < bossColliders.Length; b++)
            {
                for (int p = 0; p < projColliders.Length; p++)
                {
                    if (bossColliders[b] != null && projColliders[p] != null)
                    {
                        Physics2D.IgnoreCollision(bossColliders[b], projColliders[p], true);
                    }
                }
            }

            Rigidbody2D rbProj = proj.GetComponent<Rigidbody2D>();
            if (rbProj != null)
            {
                rbProj.simulated = true;
                rbProj.bodyType = RigidbodyType2D.Dynamic;
                rbProj.gravityScale = arcProjectileGravityScale;
                rbProj.linearVelocity = new Vector2(vx, vy);
            }
        }
    }

    private IEnumerator ChargedPlayerJumpAttack()
    {
        slimeMovement?.SnapToGroundNow();
        EnsureAnimatorPlaying();
        ResetAllBoolStates();
        if (core.Animator != null)
        {
            core.Animator.SetBool("IsStaggerCharging", true);
            PlayStateIfNotPlaying(staggerChargeStateName);
        }

        if (core.BossEffects != null) core.BossEffects.TriggerAttack();

        float chargeElapsed = 0f;
        float blinkTimer = 0f;
        bool blinkToggle = false;

        while (chargeElapsed < jumpChargeDuration)
        {
            if (core.CurrentHealth <= 0 || core.IsStaggered)
            {
                if (core.SpriteRenderer != null) core.SpriteRenderer.color = Color.white;
                slimeMovement?.SnapToGroundNow();
                ReturnToIdle();
                yield break;
            }

            chargeElapsed += Time.deltaTime;
            blinkTimer += Time.deltaTime;

            Transform trackedPlayer = movement != null ? movement.GetNearestPlayerTransform() : null;
            if (core.SpriteRenderer != null && trackedPlayer != null)
            {
                core.SpriteRenderer.flipX = trackedPlayer.position.x < transform.position.x;
            }

            if (blinkTimer >= 0.08f)
            {
                blinkTimer = 0f;
                blinkToggle = !blinkToggle;
                if (core.SpriteRenderer != null)
                {
                    core.SpriteRenderer.color = blinkToggle ? staggerChargeBlinkColor : Color.white;
                }
            }

            yield return null;
        }

        if (core.SpriteRenderer != null) core.SpriteRenderer.color = Color.white;

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsStaggerCharging", false);
        }

        PlayerMovement targetPlayer = movement != null ? movement.GetNearestPlayer() : null;
        float targetX = targetPlayer != null ? targetPlayer.transform.position.x : transform.position.x;

        if (movement != null && movement.FlightAreaCollider != null)
        {
            Bounds b = movement.FlightAreaCollider.bounds;
            float halfW = slimeMovement != null ? slimeMovement.GetSlimeHalfWidth() : 0.6f;
            targetX = Mathf.Clamp(targetX, b.min.x + halfW, b.max.x - halfW);
        }

        float landingY = GetGroundYAtX(targetX);
        Vector2 startPos = core.Rb != null ? core.Rb.position : (Vector2)transform.position;
        Vector2 endPos = new Vector2(targetX, landingY);

        float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        float jumpDuration = Mathf.Lerp(maxJumpAttackDuration, minJumpAttackDuration, 1f - healthRatio);

        if (core.BossEffects != null) core.BossEffects.TriggerDash();
        PlaySlimeSound("slime boss meelee", -0.02f, 0.05f);

        int previousStateHash = 0;
        if (core.Animator != null)
        {
            EnsureAnimatorPlaying();
            previousStateHash = core.Animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            core.Animator.ResetTrigger("TriggerJump");
            core.Animator.SetTrigger("TriggerJump");
        }

        bool enteredJumpState = false;
        bool frozenInAir = false;

        float jumpElapsed = 0f;
        while (jumpElapsed < jumpDuration)
        {
            if (core.CurrentHealth <= 0 || core.IsStaggered)
            {
                slimeMovement?.SnapToGroundNow();
                ReturnToIdle();
                yield break;
            }

            jumpElapsed += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(jumpElapsed / Mathf.Max(0.01f, jumpDuration));

            if (!frozenInAir && core.Animator != null && !core.Animator.IsInTransition(0))
            {
                AnimatorStateInfo stateInfo = core.Animator.GetCurrentAnimatorStateInfo(0);
                if (!enteredJumpState && stateInfo.shortNameHash != previousStateHash)
                {
                    enteredJumpState = true;
                }

                if (enteredJumpState && stateInfo.normalizedTime >= jumpAirFreezeNormalizedTime)
                {
                    core.Animator.speed = 0f;
                    frozenInAir = true;
                }
            }

            Vector2 horizontalPos = Vector2.Lerp(startPos, endPos, t);
            float arcY = Mathf.Sin(t * Mathf.PI) * jumpAttackHeight;
            Vector2 currentPos = new Vector2(horizontalPos.x, horizontalPos.y + arcY);

            if (core.Rb != null)
                core.Rb.MovePosition(currentPos);
            else
                transform.position = currentPos;

            yield return new WaitForFixedUpdate();
        }

        if (core.Rb != null)
            core.Rb.MovePosition(endPos);
        else
            transform.position = endPos;

        EnsureAnimatorPlaying();

        if (core.BossEffects != null) core.BossEffects.TriggerImpact();
        if (SlimeArenaPropsEffects.Instance != null) SlimeArenaPropsEffects.Instance.TriggerHeavySlimeImpact(jumpImpactPropsMultiplier);
        PlaySlimeSound("slime boss meelee", 0.02f, 0.08f);

        float bottomY = endPos.y - (slimeMovement != null ? slimeMovement.GetSlimeHalfHeight() : 0.5f);
        SpawnImpactParticlesLine(jumpImpactParticlesPrefab, jumpImpactParticleCount, new Vector3(endPos.x, bottomY, transform.position.z), jumpParticleLineSpacing);

        yield return new WaitForSeconds(Mathf.Max(0.18f, jumpLandingAnimDuration));

        if (targetPlayer != null && slimeMovement != null)
        {
            float dist = Vector2.Distance(transform.position, targetPlayer.transform.position);
            if (dist <= (slimeMovement.GetSlimeHalfWidth() + 0.8f))
            {
                slimeMovement.NotifyHitPlayer(targetPlayer.transform);
            }
        }

        slimeMovement?.SnapToGroundNow();
        ReturnToIdle();

        yield return new WaitForSeconds(jumpAttackRecoveryTime);
    }

    private void GetSlimeColliderGeometry(out Vector2 boxSize, out Vector2 centerOffsetFromTransform)
    {
        Collider2D activeCol = null;
        Collider2D[] cols = GetComponents<Collider2D>();
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] != null && cols[i].enabled && !cols[i].isTrigger)
            {
                activeCol = cols[i];
                break;
            }
        }

        if (activeCol == null)
        {
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null && cols[i].enabled)
                {
                    activeCol = cols[i];
                    break;
                }
            }
        }

        if (ricochetBoxSizeOverride.x > 0.05f && ricochetBoxSizeOverride.y > 0.05f)
        {
            boxSize = ricochetBoxSizeOverride;
            centerOffsetFromTransform = activeCol != null
                ? (Vector2)activeCol.bounds.center - (Vector2)transform.position
                : Vector2.zero;
            return;
        }

        if (activeCol != null)
        {
            boxSize = activeCol.bounds.size;
            centerOffsetFromTransform = (Vector2)activeCol.bounds.center - (Vector2)transform.position;
            return;
        }

        if (core.SpriteRenderer != null)
        {
            boxSize = core.SpriteRenderer.bounds.size;
            centerOffsetFromTransform = (Vector2)core.SpriteRenderer.bounds.center - (Vector2)transform.position;
            return;
        }

        boxSize = new Vector2(1.2f, 1.2f);
        centerOffsetFromTransform = Vector2.zero;
    }

    private IEnumerator ArenaRicochetStaggerAttack()
    {
        float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        float rageFactor = 1f - healthRatio;

        float baseLaunchSpeed = Mathf.Lerp(minRicochetSpeed, maxRicochetSpeed, rageFactor);
        float floorLaunchSpeed = Mathf.Lerp(ricochetFloorLaunchSpeed, ricochetFloorLaunchSpeed * 1.35f, rageFactor);
        int targetBounces = Mathf.RoundToInt(Mathf.Lerp(minRicochetBounces, maxRicochetBounces, rageFactor));

        if (ricochetTrailRenderer != null) ricochetTrailRenderer.enabled = true;
        core.SetSpriteMaterial(core.ThinOutlineMaterial);

        EnsureAnimatorPlaying();
        ResetAllBoolStates();
        if (core.Animator != null)
        {
            core.Animator.ResetTrigger("TriggerDash");
            core.Animator.SetTrigger("TriggerDash");
        }

        PlaySlimeSound("slime boss meelee", 0f, 0.08f);

        Transform nearestPlayer = movement != null ? movement.GetNearestPlayerTransform() : null;
        float dirX = nearestPlayer != null ? Mathf.Sign(nearestPlayer.position.x - transform.position.x) : (Random.value > 0.5f ? 1f : -1f);
        if (Mathf.Approximately(dirX, 0f)) dirX = 1f;

        Vector2 velocity = new Vector2(dirX * baseLaunchSpeed * 0.85f, floorLaunchSpeed);
        int bounceCount = 0;
        float safetyTimer = 0f;
        float maxSafetyDuration = 8f;

        GetSlimeColliderGeometry(out Vector2 boxSize, out Vector2 centerOffset);
        Vector2 halfSize = boxSize * 0.5f;

        while (bounceCount < targetBounces && safetyTimer < maxSafetyDuration)
        {
            if (core.CurrentHealth <= 0 || core.IsStaggered)
            {
                CleanupRicochetVisuals();
                yield break;
            }

            float dt = Time.fixedDeltaTime;
            safetyTimer += dt;

            velocity.y -= ricochetArcGravity * dt;
            velocity.x *= Mathf.Max(0.1f, 1f - ricochetHorizontalDrag * dt);

            float speed = velocity.magnitude;
            if (speed < 0.01f)
            {
                velocity = new Vector2(dirX * 5f, -5f);
                speed = velocity.magnitude;
            }

            Vector2 direction = velocity / speed;
            Vector2 currentTransformPos = core.Rb != null ? core.Rb.position : (Vector2)transform.position;
            Vector2 currentBoxCenter = currentTransformPos + centerOffset;
            float stepDist = speed * dt;
            bool bouncedThisStep = false;
            bool hitFloorThisStep = false;
            Vector2 exactImpactPoint = currentBoxCenter;

            RaycastHit2D[] hits = Physics2D.BoxCastAll(currentBoxCenter, boxSize, 0f, direction, stepDist, arenaObstacleLayers);
            RaycastHit2D validHit = default;
            bool foundPhysicalHit = false;

            for (int h = 0; h < hits.Length; h++)
            {
                if (hits[h].collider == null) continue;
                if (hits[h].transform == transform || hits[h].transform.IsChildOf(transform)) continue;
                if (hits[h].collider.isTrigger) continue;
                if (hits[h].collider.GetComponent<PlayerCore>() != null) continue;
                if (Vector2.Dot(direction, hits[h].normal) >= 0f) continue;

                validHit = hits[h];
                foundPhysicalHit = true;
                break;
            }

            if (foundPhysicalHit)
            {
                Vector2 n = validHit.normal;
                Vector2 centerAtContact = currentBoxCenter + direction * validHit.distance;

                if (Mathf.Abs(n.x) >= Mathf.Abs(n.y))
                {
                    float wallSurfaceX = n.x > 0f
                        ? validHit.collider.bounds.max.x
                        : validHit.collider.bounds.min.x;
                    centerAtContact.x = wallSurfaceX + Mathf.Sign(n.x) * halfSize.x;
                    exactImpactPoint = new Vector2(wallSurfaceX, centerAtContact.y);

                    float boostedHoriz = Mathf.Max(Mathf.Abs(velocity.x) * ricochetBounceBoostMultiplier, baseLaunchSpeed * 0.75f);
                    velocity.x = Mathf.Sign(n.x) * Mathf.Min(boostedHoriz, maxRicochetSpeed * 1.25f);
                    velocity.y = Mathf.Max(velocity.y * 0.65f, ricochetWallUpwardLift + Random.Range(-2f, 3f));
                }
                else
                {
                    float horizSurfaceY = n.y > 0f
                        ? validHit.collider.bounds.max.y
                        : validHit.collider.bounds.min.y;
                    centerAtContact.y = horizSurfaceY + Mathf.Sign(n.y) * halfSize.y;
                    exactImpactPoint = new Vector2(centerAtContact.x, horizSurfaceY);

                    if (n.y > 0f)
                    {
                        velocity.y = floorLaunchSpeed + Random.Range(-1.5f, 2.5f);
                        hitFloorThisStep = true;
                    }
                    else
                    {
                        velocity.y = -Mathf.Max(Mathf.Abs(velocity.y) * 0.9f, baseLaunchSpeed * 0.6f);
                    }

                    float horizSign = Mathf.Approximately(velocity.x, 0f) ? (Random.value > 0.5f ? 1f : -1f) : Mathf.Sign(velocity.x);
                    float boostedHoriz = Mathf.Clamp(Mathf.Abs(velocity.x) * ricochetBounceBoostMultiplier, baseLaunchSpeed * 0.65f, maxRicochetSpeed * 1.2f);
                    velocity.x = horizSign * boostedHoriz;
                }

                currentBoxCenter = centerAtContact;
                bouncedThisStep = true;
            }
            else
            {
                currentBoxCenter += velocity * dt;
            }

            if (clampToArenaCollider && movement != null && movement.FlightAreaCollider != null)
            {
                Bounds bounds = movement.FlightAreaCollider.bounds;
                float minX = bounds.min.x + halfSize.x;
                float maxX = bounds.max.x - halfSize.x;
                float minY = bounds.min.y + halfSize.y;
                float maxY = bounds.max.y - halfSize.y;

                if (currentBoxCenter.x <= minX && velocity.x < 0f)
                {
                    currentBoxCenter.x = minX;
                    exactImpactPoint = new Vector2(bounds.min.x, currentBoxCenter.y);
                    velocity.x = Mathf.Max(Mathf.Abs(velocity.x) * ricochetBounceBoostMultiplier, baseLaunchSpeed * 0.75f);
                    velocity.y = Mathf.Max(velocity.y * 0.65f, ricochetWallUpwardLift);
                    bouncedThisStep = true;
                }
                else if (currentBoxCenter.x >= maxX && velocity.x > 0f)
                {
                    currentBoxCenter.x = maxX;
                    exactImpactPoint = new Vector2(bounds.max.x, currentBoxCenter.y);
                    velocity.x = -Mathf.Max(Mathf.Abs(velocity.x) * ricochetBounceBoostMultiplier, baseLaunchSpeed * 0.75f);
                    velocity.y = Mathf.Max(velocity.y * 0.65f, ricochetWallUpwardLift);
                    bouncedThisStep = true;
                }

                if (currentBoxCenter.y <= minY && velocity.y < 0f)
                {
                    currentBoxCenter.y = minY;
                    exactImpactPoint = new Vector2(currentBoxCenter.x, bounds.min.y);
                    velocity.y = floorLaunchSpeed + Random.Range(-1.5f, 2.5f);
                    bouncedThisStep = true;
                    hitFloorThisStep = true;
                }
                else if (currentBoxCenter.y >= maxY && velocity.y > 0f)
                {
                    currentBoxCenter.y = maxY;
                    exactImpactPoint = new Vector2(currentBoxCenter.x, bounds.max.y);
                    velocity.y = -Mathf.Max(Mathf.Abs(velocity.y) * 0.9f, baseLaunchSpeed * 0.6f);
                    bouncedThisStep = true;
                }
            }

            Vector2 finalTransformPos = currentBoxCenter - centerOffset;

            if (core.Rb != null)
                core.Rb.MovePosition(finalTransformPos);
            else
                transform.position = finalTransformPos;

            if (core.SpriteRenderer != null && Mathf.Abs(velocity.x) > 0.1f)
            {
                core.SpriteRenderer.flipX = velocity.x < 0f;
            }

            if (bouncedThisStep)
            {
                bounceCount++;
                OnRicochetBounce(exactImpactPoint, hitFloorThisStep);
            }

            yield return new WaitForFixedUpdate();
        }

        CleanupRicochetVisuals();

        Vector2 dropStart = core.Rb != null ? core.Rb.position : (Vector2)transform.position;
        float landingY = GetGroundYAtX(dropStart.x);
        Vector2 dropEnd = new Vector2(dropStart.x, landingY);

        float fallElapsed = 0f;
        float fallDuration = Mathf.Max(0.05f, ricochetFallToGroundDuration);
        while (fallElapsed < fallDuration)
        {
            if (core.CurrentHealth <= 0) yield break;
            fallElapsed += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(fallElapsed / fallDuration);
            Vector2 pos = Vector2.Lerp(dropStart, dropEnd, t * t);
            if (core.Rb != null) core.Rb.MovePosition(pos);
            else transform.position = pos;
            yield return new WaitForFixedUpdate();
        }

        if (core.Rb != null) core.Rb.MovePosition(dropEnd);
        else transform.position = dropEnd;

        if (core.BossEffects != null) core.BossEffects.TriggerImpact();
        if (SlimeArenaPropsEffects.Instance != null) SlimeArenaPropsEffects.Instance.TriggerHeavySlimeImpact(ricochetFloorPropsMultiplier);
        PlaySlimeSound("slime boss meelee", -0.06f, 0.02f);

        TriggerStagger();
    }

    private void OnRicochetBounce(Vector2 exactImpactPoint, bool hitFloor)
    {
        if (hitFloor && core.Animator != null)
        {
            EnsureAnimatorPlaying();
            core.Animator.ResetTrigger("TriggerDash");
            core.Animator.SetTrigger("TriggerDash");
        }

        if (hitFloor && SlimeArenaPropsEffects.Instance != null)
        {
            SlimeArenaPropsEffects.Instance.TriggerHeavySlimeImpact(ricochetFloorPropsMultiplier);
        }

        if (core.BossEffects != null) core.BossEffects.TriggerImpact();
        PlaySlimeSound("slime boss meelee", 0.03f, 0.14f);

        if (ricochetBounceParticlesPrefab != null)
        {
            Vector3 spawnPos = new Vector3(exactImpactPoint.x, exactImpactPoint.y, transform.position.z);
            ParticleSystem ps = Instantiate(ricochetBounceParticlesPrefab, spawnPos, Quaternion.identity);
            ps.Play();
            Destroy(ps.gameObject, 2f);
        }
    }

    private void CleanupRicochetVisuals()
    {
        if (ricochetTrailRenderer != null) ricochetTrailRenderer.enabled = false;
        core.SetSpriteMaterial(core.NormalOutlineMaterial);
    }

    private IEnumerator StaggerRoutine()
    {
        core.IsStaggered = true;
        core.SetSpriteMaterial(core.NormalOutlineMaterial);
        slimeMovement?.SnapToGroundNow();

        EnsureAnimatorPlaying();
        ResetAllBoolStates();
        if (core.Animator != null)
        {
            core.Animator.SetBool("IsStaggered", true);
            PlayStateIfNotPlaying(staggerStateName);
        }

        yield return new WaitForSeconds(staggerDuration);

        core.IsStaggered = false;

        slimeMovement?.SnapToGroundNow();
        ReturnToIdle();

        transform.rotation = Quaternion.identity;
        GetComponent<BossHealth>()?.UpdateSpriteRotation();
        staggerRoutineInstance = null;
    }

    private float GetGroundYAtX(float targetX)
    {
        if (slimeMovement != null) return slimeMovement.GetGroundYAtX(targetX);

        if (groundPoint != null) return groundPoint.position.y + groundSurfaceOffset;

        Vector2 rayOrigin = new Vector2(targetX, transform.position.y + groundRaycastDistance * 0.5f);
        RaycastHit2D[] hits = Physics2D.RaycastAll(rayOrigin, Vector2.down, groundRaycastDistance, arenaObstacleLayers);
        float closestGroundY = float.NegativeInfinity;

        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null || hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
            if (!string.IsNullOrEmpty(groundTag) && !hit.collider.CompareTag(groundTag)) continue;
            if (hit.point.y > closestGroundY) closestGroundY = hit.point.y;
        }

        if (!float.IsNegativeInfinity(closestGroundY)) return closestGroundY + groundSurfaceOffset;
        if (movement != null && movement.FlightAreaCollider != null) return movement.FlightAreaCollider.bounds.min.y + groundSurfaceOffset;
        return transform.position.y;
    }

    private void SpawnImpactParticlesLine(ParticleSystem prefab, int count, Vector3 centerPos, float spacing)
    {
        if (prefab == null || count <= 0) return;

        float totalWidth = (count - 1) * spacing;
        float startX = centerPos.x - (totalWidth * 0.5f);

        for (int i = 0; i < count; i++)
        {
            Vector3 spawnPos = new Vector3(startX + (i * spacing), centerPos.y, centerPos.z);
            ParticleSystem ps = Instantiate(prefab, spawnPos, Quaternion.identity);
            ps.Play();
            Destroy(ps.gameObject, 2f);
        }
    }
}