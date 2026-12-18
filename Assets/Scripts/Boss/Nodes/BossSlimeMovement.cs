using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BossCore))]
public class BossSlimeMovement : MonoBehaviour, IBossMovement
{
    private BossCore core;

    [Header("Nomes Exatos dos Estados no Animator")]
    [SerializeField] private string idleStateName = "Boss Idle";

    [Header("Introdução do Slime")]
    [SerializeField] private float introDelay = 2f;
    [SerializeField] private Vector2 startIntroPosition = new Vector2(0f, 10f);
    [SerializeField] private Vector2 endIntroPosition = new Vector2(0f, -2f);
    [SerializeField] private float introDropDuration = 0.65f;
    [SerializeField] private float introRoarDuration = 1.2f;
    [SerializeField] private float introShakeDuration = 0.45f;
    [SerializeField] private float introShakeIntensity = 0.25f;
    [SerializeField] private float introPropsImpactMultiplier = 1.4f;

    [Header("Narração")]
    [SerializeField] private string introNarrationId = "Intro";

    [Header("Aviso de Queda (Exclamações)")]
    [SerializeField] private GameObject introWarningObject;
    [SerializeField] private float introWarningYOffset = 0f;
    [SerializeField] private bool overrideWarningPosition = true;
    [SerializeField] private float warningFloatAmplitude = 0.25f;
    [SerializeField] private float warningFloatSpeed = 4.5f;

    [Header("Área da Arena & Chão")]
    [SerializeField] private Collider2D arenaAreaCollider;
    [SerializeField] private Transform groundPoint;
    [SerializeField] private LayerMask groundLayers = ~0;
    [SerializeField] private string groundTag = "Ground";
    [SerializeField] private float groundRaycastDistance = 50f;
    [SerializeField] private bool autoDetectHalfHeight = true;
    [SerializeField] private float groundSurfaceOffset = 0.0f;

    [Header("Saltos de Movimentação")]
    [SerializeField] private float minHopDuration = 0.4f;
    [SerializeField] private float maxHopDuration = 0.7f;
    [SerializeField] private float minHopHeight = 1.6f;
    [SerializeField] private float maxHopHeight = 3.2f;
    [SerializeField] private float maxHopCooldown = 1.4f;
    [SerializeField] private float minHopCooldown = 0.4f;
    [SerializeField] private float minHopHorizontalDistance = 2.8f;
    [SerializeField] private float maxHopHorizontalDistance = 6.5f;
    [SerializeField] private float hopPropsImpactMultiplier = 0.75f;
    [Range(0.05f, 0.9f)]
    [SerializeField] private float hopAirFreezeNormalizedTime = 0.45f;
    [SerializeField] private float hopLandingAnimDuration = 0.18f;

    [Header("Troca de Alvo ao Acertar Player")]
    [SerializeField] private float retargetJumpCooldown = 0.35f;

    [Header("Squash & Stretch do Slime")]
    [SerializeField] private Vector2 jumpStretchScale = new Vector2(0.82f, 1.22f);
    [SerializeField] private Vector2 landSquashScale = new Vector2(1.28f, 0.74f);
    [SerializeField] private float scaleRecoverySpeed = 12f;

    [Header("Comportamento de Perseguição")]
    [Range(0f, 1f)]
    [SerializeField] private float chasePlayerChance = 0.65f;

    [Header("Variação e Volume do Áudio do Slime")]
    [SerializeField] private Vector2 slimeAudioPitchRange = new Vector2(0.9f, 1.12f);
    [SerializeField, Min(1)] private int slimeAudioVolumeLayers = 2;
    [SerializeField, Min(1)] private int slimeAudioRepeatCount = 2;
    [SerializeField, Min(0f)] private float slimeAudioRepeatDelay = 0.045f;

    private Vector2 currentTargetPos;
    private float hopCooldownTimer;
    private bool isHopping = false;
    private bool introNarrationPlayed = false;
    private Vector3 baseVisualScale = Vector3.one;
    private Coroutine introRoutineInstance;
    private Coroutine hopRoutineInstance;

    private Transform forcedTargetPlayer;
    private float lastRetargetTime = -10f;

    public Collider2D FlightAreaCollider => arenaAreaCollider;
    public bool IsHopping => isHopping;

    private void Awake()
    {
        core = GetComponent<BossCore>();
        if (core.SpriteRenderer != null)
        {
            baseVisualScale = core.SpriteRenderer.transform.localScale;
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

    private void OnEnable()
    {
        core.IsIntroFinished = false;
        introNarrationPlayed = false;
        isHopping = false;
        forcedTargetPlayer = null;
        transform.position = startIntroPosition;

        if (introWarningObject != null)
        {
            introWarningObject.SetActive(false);
        }

        if (introRoutineInstance != null) StopCoroutine(introRoutineInstance);
        introRoutineInstance = StartCoroutine(SlimeIntroRoutine());
    }

    private void OnDisable()
    {
        if (introRoutineInstance != null) StopCoroutine(introRoutineInstance);
        if (hopRoutineInstance != null) StopCoroutine(hopRoutineInstance);
        if (introWarningObject != null) introWarningObject.SetActive(false);
        isHopping = false;
        EnsureAnimatorPlaying();
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        HandlePlayerContact(collision.collider);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        HandlePlayerContact(collision.collider);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HandlePlayerContact(other);
    }

    private void HandlePlayerContact(Collider2D col)
    {
        if (col == null || !core.IsIntroFinished || core.IsStaggered || core.CurrentHealth <= 0) return;

        PlayerCore hitPlayer = col.GetComponent<PlayerCore>() ?? col.GetComponentInParent<PlayerCore>();
        if (hitPlayer != null && !hitPlayer.IsDead)
        {
            NotifyHitPlayer(hitPlayer.transform);
        }
    }

    public void NotifyHitPlayer(Transform hitPlayer)
    {
        if (hitPlayer == null || !core.IsIntroFinished || core.IsStaggered || core.CurrentHealth <= 0) return;
        if (Time.time - lastRetargetTime < retargetJumpCooldown) return;
        lastRetargetTime = Time.time;

        List<PlayerMovement> alivePlayers = GetAlivePlayersList();
        PlayerMovement otherPlayer = null;

        foreach (PlayerMovement p in alivePlayers)
        {
            if (p != null && p.transform != hitPlayer)
            {
                otherPlayer = p;
                break;
            }
        }

        if (otherPlayer != null)
        {
            forcedTargetPlayer = otherPlayer.transform;
            currentTargetPos = new Vector2(otherPlayer.transform.position.x, GetGroundYAtX(otherPlayer.transform.position.x));
        }
        else
        {
            forcedTargetPlayer = null;
            float awayDir = transform.position.x >= hitPlayer.position.x ? 1f : -1f;
            float escapeX = transform.position.x + awayDir * Mathf.Max(minHopHorizontalDistance, 3.5f);
            if (arenaAreaCollider != null)
            {
                Bounds b = arenaAreaCollider.bounds;
                float halfW = GetSlimeHalfWidth();
                escapeX = Mathf.Clamp(escapeX, b.min.x + halfW, b.max.x - halfW);
            }
            currentTargetPos = new Vector2(escapeX, GetGroundYAtX(escapeX));
        }

        if (!core.IsActing && !isHopping)
        {
            hopCooldownTimer = 0f;
            hopRoutineInstance = StartCoroutine(SlimeHopRoutine(currentTargetPos));
        }
    }

    public void SnapToGroundNow()
    {
        float x = core.Rb != null ? core.Rb.position.x : transform.position.x;
        float groundY = GetGroundYAtX(x);
        Vector2 groundedPos = new Vector2(x, groundY);

        if (core.Rb != null)
            core.Rb.MovePosition(groundedPos);
        else
            transform.position = groundedPos;

        EnsureAnimatorPlaying();
    }

    private void EnsureAnimatorPlaying()
    {
        if (core.Animator == null) return;
        core.Animator.enabled = true;
        core.Animator.speed = 1f;
    }

    private void EnterIdle()
    {
        EnsureAnimatorPlaying();
        if (core.Animator == null) return;

        core.Animator.SetBool("IsIdle", true);
        if (!string.IsNullOrEmpty(idleStateName))
        {
            int hash = Animator.StringToHash(idleStateName);
            if (core.Animator.HasState(0, hash))
            {
                AnimatorStateInfo info = core.Animator.GetCurrentAnimatorStateInfo(0);
                if (info.shortNameHash != hash)
                {
                    core.Animator.Play(hash, 0, 0f);
                }
            }
        }
    }

    private int GetRequiredPlayersCount()
    {
        CoopLobbyManager lobby = FindFirstObjectByType<CoopLobbyManager>();
        return (lobby != null && lobby.AllowSinglePlayerTest) ? 1 : 2;
    }

    private IEnumerator SlimeIntroRoutine()
    {
        if (core.Animator != null)
        {
            EnsureAnimatorPlaying();
            core.Animator.SetBool("IsRangedAttacking", false);
            core.Animator.SetBool("IsStaggered", false);
            core.Animator.SetBool("IsIdle", false);
            core.Animator.SetBool("IsStaggerCharging", false);
            core.Animator.SetBool("IsIntro", true);
        }

        while (FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None).Length < GetRequiredPlayersCount())
        {
            yield return null;
        }

        float landingY = GetGroundYAtX(endIntroPosition.x);
        Vector2 finalIntroPos = new Vector2(endIntroPosition.x, landingY);

        Vector3 warningBasePos = Vector3.zero;
        if (introWarningObject != null)
        {
            if (overrideWarningPosition)
            {
                float bottomY = landingY - GetSlimeHalfHeight();
                warningBasePos = new Vector3(
                    endIntroPosition.x,
                    bottomY + introWarningYOffset,
                    introWarningObject.transform.position.z
                );
                introWarningObject.transform.position = warningBasePos;
            }
            else
            {
                warningBasePos = introWarningObject.transform.position;
            }
            introWarningObject.SetActive(true);
        }

        float floatTime = 0f;
        float delayElapsed = 0f;
        while (delayElapsed < introDelay)
        {
            delayElapsed += Time.deltaTime;
            floatTime += Time.deltaTime;

            if (introWarningObject != null)
            {
                float yOffset = Mathf.Sin(floatTime * warningFloatSpeed) * warningFloatAmplitude;
                introWarningObject.transform.position = warningBasePos + Vector3.up * yOffset;
            }

            yield return null;
        }

        float elapsed = 0f;
        while (elapsed < introDropDuration)
        {
            elapsed += Time.deltaTime;
            floatTime += Time.deltaTime;

            if (introWarningObject != null)
            {
                float yOffset = Mathf.Sin(floatTime * warningFloatSpeed) * warningFloatAmplitude;
                introWarningObject.transform.position = warningBasePos + Vector3.up * yOffset;
            }

            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, introDropDuration));
            float fallT = t * t;
            transform.position = Vector2.Lerp(startIntroPosition, finalIntroPos, fallT);
            yield return null;
        }
        transform.position = finalIntroPos;

        if (introWarningObject != null)
        {
            introWarningObject.transform.position = warningBasePos;
            introWarningObject.SetActive(false);
        }

        ApplyVisualSquash(landSquashScale);

        PlaySlimeSound("slime boss morte", -0.07f, -0.02f);
        if (GameEffectsManager.Instance != null) GameEffectsManager.Instance.TriggerCameraShake(introShakeDuration, introShakeIntensity);
        if (core.BossEffects != null) core.BossEffects.TriggerImpact();
        if (SlimeArenaPropsEffects.Instance != null) SlimeArenaPropsEffects.Instance.TriggerHeavySlimeImpact(introPropsImpactMultiplier);

        yield return new WaitForSeconds(introRoarDuration);

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsIntro", false);
        }
        EnterIdle();

        core.IsIntroFinished = true;

        if (!introNarrationPlayed && !string.IsNullOrEmpty(introNarrationId))
        {
            introNarrationPlayed = true;
            NarrationManager.Instance?.PlayNarration(introNarrationId);
        }

        ChooseNextFlightTarget();

        GetComponent<IBossCombat>()?.StartBehaviorLoop();
    }

    public void InitializeMovement() { }

    public void UpdateMovement()
    {
        RecoverVisualScale();

        if (!core.IsIntroFinished) return;

        if (core.IsStaggered || core.IsActing)
        {
            return;
        }

        Transform nearestPlayer = GetNearestPlayerTransform();
        if (core.SpriteRenderer != null && nearestPlayer != null)
        {
            core.SpriteRenderer.flipX = nearestPlayer.position.x < transform.position.x;
        }

        if (!isHopping)
        {
            if (core.Animator != null && !core.Animator.GetBool("IsIdle"))
            {
                EnterIdle();
            }

            hopCooldownTimer -= Time.fixedDeltaTime;
            if (hopCooldownTimer <= 0f)
            {
                ChooseNextFlightTarget();
                hopRoutineInstance = StartCoroutine(SlimeHopRoutine(currentTargetPos));
            }
        }
    }

    private IEnumerator SlimeHopRoutine(Vector2 targetPos)
    {
        isHopping = true;

        float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        float rageFactor = 1f - healthRatio;
        Vector2 startPos = core.Rb != null ? core.Rb.position : (Vector2)transform.position;
        Vector2 finalGroundPos = new Vector2(targetPos.x, GetGroundYAtX(targetPos.x));

        try
        {
            int previousStateHash = 0;
            if (core.Animator != null)
            {
                EnsureAnimatorPlaying();
                previousStateHash = core.Animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
                core.Animator.SetBool("IsIdle", false);
                core.Animator.ResetTrigger("TriggerJump");
                core.Animator.SetTrigger("TriggerJump");
            }

            float duration = Mathf.Lerp(maxHopDuration, minHopDuration, rageFactor);
            float arcHeight = Mathf.Lerp(minHopHeight, maxHopHeight, rageFactor);

            ApplyVisualSquash(jumpStretchScale);
            PlaySlimeSound("slime boss meelee", 0f, 0.08f);

            bool enteredJumpState = false;
            bool frozenInAir = false;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (core.CurrentHealth <= 0)
                {
                    yield break;
                }

                elapsed += Time.fixedDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));

                if (!frozenInAir && core.Animator != null && !core.Animator.IsInTransition(0))
                {
                    AnimatorStateInfo stateInfo = core.Animator.GetCurrentAnimatorStateInfo(0);
                    if (!enteredJumpState && stateInfo.shortNameHash != previousStateHash)
                    {
                        enteredJumpState = true;
                    }

                    if (enteredJumpState && stateInfo.normalizedTime >= hopAirFreezeNormalizedTime)
                    {
                        core.Animator.speed = 0f;
                        frozenInAir = true;
                    }
                }

                Vector2 linearPos = Vector2.Lerp(startPos, finalGroundPos, t);
                float verticalArc = Mathf.Sin(t * Mathf.PI) * arcHeight;
                Vector2 nextPos = new Vector2(linearPos.x, linearPos.y + verticalArc);

                if (core.Rb != null)
                    core.Rb.MovePosition(nextPos);
                else
                    transform.position = nextPos;

                yield return new WaitForFixedUpdate();
            }

            if (core.Rb != null)
                core.Rb.MovePosition(finalGroundPos);
            else
                transform.position = finalGroundPos;

            EnsureAnimatorPlaying();

            ApplyVisualSquash(landSquashScale);
            if (core.BossEffects != null) core.BossEffects.TriggerImpact();
            if (SlimeArenaPropsEffects.Instance != null) SlimeArenaPropsEffects.Instance.TriggerHeavySlimeImpact(hopPropsImpactMultiplier);

            yield return new WaitForSeconds(Mathf.Max(0.08f, hopLandingAnimDuration));
        }
        finally
        {
            SnapToGroundNow();
            hopCooldownTimer = Mathf.Lerp(maxHopCooldown, minHopCooldown, rageFactor);
            isHopping = false;
            hopRoutineInstance = null;

            if (!core.IsStaggered && !core.IsActing && core.CurrentHealth > 0)
            {
                EnterIdle();
            }
        }
    }

    public void ChooseNextFlightTarget()
    {
        float currentX = core.Rb != null ? core.Rb.position.x : transform.position.x;
        float halfWidth = GetSlimeHalfWidth();
        float minX = currentX - maxHopHorizontalDistance;
        float maxX = currentX + maxHopHorizontalDistance;

        if (arenaAreaCollider != null)
        {
            Bounds bounds = arenaAreaCollider.bounds;
            minX = bounds.min.x + halfWidth;
            maxX = bounds.max.x - halfWidth;
        }

        float minStep = Mathf.Max(0.5f, minHopHorizontalDistance);
        float maxStep = Mathf.Max(minStep, maxHopHorizontalDistance);

        List<PlayerMovement> alivePlayers = GetAlivePlayersList();
        float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        float adjustedChaseChance = Mathf.Lerp(chasePlayerChance * 1.4f, chasePlayerChance, healthRatio);

        float chosenDirection = Random.value > 0.5f ? 1f : -1f;
        float stepDistance = Random.Range(minStep, maxStep);

        if (forcedTargetPlayer != null)
        {
            PlayerMovement forcedPm = forcedTargetPlayer.GetComponent<PlayerMovement>();
            if (forcedPm != null && !forcedPm.IsDead)
            {
                float deltaToForced = forcedTargetPlayer.position.x - currentX;
                chosenDirection = deltaToForced >= 0f ? 1f : -1f;
                stepDistance = Mathf.Clamp(Mathf.Abs(deltaToForced), minStep, maxStep);
            }
            else
            {
                forcedTargetPlayer = null;
            }
        }
        else if (alivePlayers.Count > 0 && Random.value < adjustedChaseChance)
        {
            PlayerMovement targetPlayer = GetNearestPlayer();
            if (targetPlayer == null) targetPlayer = alivePlayers[Random.Range(0, alivePlayers.Count)];

            float deltaToPlayer = targetPlayer.transform.position.x - currentX;
            if (Mathf.Abs(deltaToPlayer) >= minStep)
            {
                chosenDirection = Mathf.Sign(deltaToPlayer);
                stepDistance = Mathf.Clamp(Mathf.Abs(deltaToPlayer), minStep, maxStep);
            }
            else
            {
                chosenDirection = deltaToPlayer >= 0f ? -1f : 1f;
                stepDistance = minStep;
            }
        }

        float desiredX = currentX + (chosenDirection * stepDistance);

        if (desiredX < minX)
        {
            desiredX = Mathf.Min(maxX, currentX + stepDistance);
        }
        else if (desiredX > maxX)
        {
            desiredX = Mathf.Max(minX, currentX - stepDistance);
        }

        desiredX = Mathf.Clamp(desiredX, minX, maxX);
        float groundY = GetGroundYAtX(desiredX);

        currentTargetPos = new Vector2(desiredX, groundY);
    }

    public float GetSlimeHalfHeight()
    {
        if (!autoDetectHalfHeight) return groundSurfaceOffset;

        Collider2D col = GetComponent<Collider2D>();
        if (col != null && col.bounds.extents.y > 0.05f)
        {
            return col.bounds.extents.y + groundSurfaceOffset;
        }

        if (core.SpriteRenderer != null && core.SpriteRenderer.bounds.extents.y > 0.05f)
        {
            return core.SpriteRenderer.bounds.extents.y + groundSurfaceOffset;
        }

        return 0.8f + groundSurfaceOffset;
    }

    public float GetSlimeHalfWidth()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null && col.bounds.extents.x > 0.05f)
        {
            return col.bounds.extents.x;
        }

        if (core.SpriteRenderer != null && core.SpriteRenderer.bounds.extents.x > 0.05f)
        {
            return core.SpriteRenderer.bounds.extents.x;
        }

        return 0.8f;
    }

    public float GetGroundYAtX(float targetX)
    {
        float heightOffset = GetSlimeHalfHeight();

        if (groundPoint != null) return groundPoint.position.y + heightOffset;

        Vector2 rayOrigin = new Vector2(targetX, transform.position.y + groundRaycastDistance * 0.5f);
        RaycastHit2D[] hits = Physics2D.RaycastAll(rayOrigin, Vector2.down, groundRaycastDistance, groundLayers);
        float closestGroundY = float.NegativeInfinity;

        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null || hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
            if (!string.IsNullOrEmpty(groundTag) && !hit.collider.CompareTag(groundTag)) continue;
            if (hit.point.y > closestGroundY) closestGroundY = hit.point.y;
        }

        if (!float.IsNegativeInfinity(closestGroundY)) return closestGroundY + heightOffset;
        if (arenaAreaCollider != null) return arenaAreaCollider.bounds.min.y + heightOffset;
        return transform.position.y;
    }

    private void ApplyVisualSquash(Vector2 scaleMultiplier)
    {
        if (core.SpriteRenderer == null) return;
        core.SpriteRenderer.transform.localScale = new Vector3(
            baseVisualScale.x * scaleMultiplier.x,
            baseVisualScale.y * scaleMultiplier.y,
            baseVisualScale.z
        );
    }

    private void RecoverVisualScale()
    {
        if (core.SpriteRenderer == null) return;
        core.SpriteRenderer.transform.localScale = Vector3.Lerp(
            core.SpriteRenderer.transform.localScale,
            baseVisualScale,
            Time.fixedDeltaTime * scaleRecoverySpeed
        );
    }

    public List<PlayerMovement> GetAlivePlayersList()
    {
        PlayerMovement[] players = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        List<PlayerMovement> aliveList = new List<PlayerMovement>();
        foreach (PlayerMovement p in players)
        {
            if (p != null && !p.IsDead) aliveList.Add(p);
        }
        return aliveList;
    }

    public PlayerMovement GetNearestPlayer()
    {
        if (forcedTargetPlayer != null)
        {
            PlayerMovement forcedPm = forcedTargetPlayer.GetComponent<PlayerMovement>();
            if (forcedPm != null && !forcedPm.IsDead) return forcedPm;
            forcedTargetPlayer = null;
        }

        List<PlayerMovement> alivePlayers = GetAlivePlayersList();
        if (alivePlayers.Count == 0) return null;

        PlayerMovement nearest = alivePlayers[0];
        float minDst = Vector2.Distance(transform.position, nearest.transform.position);

        for (int i = 1; i < alivePlayers.Count; i++)
        {
            float dst = Vector2.Distance(transform.position, alivePlayers[i].transform.position);
            if (dst < minDst)
            {
                minDst = dst;
                nearest = alivePlayers[i];
            }
        }
        return nearest;
    }

    public Transform GetNearestPlayerTransform()
    {
        PlayerMovement nearest = GetNearestPlayer();
        return nearest != null ? nearest.transform : null;
    }
}