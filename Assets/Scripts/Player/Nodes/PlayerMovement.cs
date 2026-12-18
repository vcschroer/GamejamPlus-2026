using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerCore))]
[RequireComponent(typeof(PlayerCarrier))]
[RequireComponent(typeof(PlayerHealth))]
[RequireComponent(typeof(PlayerGhostDeath))]
public class PlayerMovement : MonoBehaviour
{
    private PlayerCore core;
    private PlayerCarrier carrier;
    private PlayerHealth health;
    private PlayerGhostDeath ghostDeath;

    public enum PlayerID { Player1, Player2 }

    public PlayerID ID => core != null && core.ID == PlayerCore.PlayerID.Player2 ? PlayerID.Player2 : PlayerID.Player1;
    public bool IsDead => core != null && core.IsDead;
    public bool IsHoldingBomb => carrier != null && carrier.IsHoldingBomb;

    public void TakeDamage(int damageAmount) => health?.TakeDamage(damageAmount);

    public void TakeBossDamage(int damageAmount, Vector2 bossPosition)
    {
        health?.TakeBossDamage(damageAmount, bossPosition, StartKnockback);
    }

    public void Revive() => ghostDeath?.Revive();
    public void DropBomb() => carrier?.DropBomb();
    public void HoldBomb(BombCore bomb) => carrier?.HoldBomb(bomb);

    public bool isTutorialMode = false;
    public bool tutorialMoved = false;
    public bool tutorialJumped = false;
    public bool tutorialDashed = false;

    [Header("Movimentação")]
    [SerializeField] public float moveSpeed = 12f;
    [SerializeField] public float acceleration = 60f;
    [SerializeField] public float deceleration = 60f;
    private float horizontalInput;

    [Header("Flip")]
    [SerializeField] private Transform visualTransform;
    [SerializeField] private float paperFlipDuration = 0.14f;
    private Coroutine flipCoroutine;

    [Header("Pulos")]
    [SerializeField] public float jumpForce = 14f;
    [SerializeField] public float baseGravity = 4f;
    [SerializeField] public float fallMultiplier = 2.5f;
    [SerializeField] public float lowJumpMultiplier = 2f;
    private int extraJumps;
    [SerializeField] public int maxExtraJumps = 2;
    private int baseMaxExtraJumps;
    private bool baseJumpsInitialized = false;

    [Header("Wall Slide & Jump")]
    [SerializeField] public Transform wallCheck;
    [SerializeField] public float wallCheckDistance = 0.4f;
    [SerializeField] public LayerMask wallLayer;
    [SerializeField] public float wallSlidingSpeed = 3f;
    [SerializeField] public Vector2 wallJumpForce = new Vector2(14f, 16f);
    [SerializeField] private float wallJumpControlLockDuration = 0.16f;
    private bool isTouchingWall;
    private bool isWallSliding;
    private float wallJumpLockTimer = 0f;
    private Vector3 wallCheckInitialLocalPosition;

    [Header("Dash")]
    [SerializeField] public float dashPower = 24f;
    [SerializeField] public float dashTime = 0.15f;
    [SerializeField] public float dashCooldown = 0.4f;
    private bool canDash = true;
    private bool isDashing;
    private bool hasDashCharge = true;

    [Header("Power-Up: Dash Invulnerável")]
    [SerializeField] private bool hasInvulnerableDash = false;
    [SerializeField] private float invulnerableDashCooldown = 2.5f;
    [SerializeField] private string bossLayerName = "Boss";
    [SerializeField] private float bossCollisionRestoreDelay = 0.5f;
    private float nextInvulnerableDashTime = 0f;
    private Coroutine restoreBossCollisionCoroutine;
    private bool isIgnoringBossLayer = false;

    public bool IsInvulnerableDashReady => hasInvulnerableDash && Time.time >= nextInvulnerableDashTime;
    public float InvulnerableDashCooldownRemaining => Mathf.Max(0f, nextInvulnerableDashTime - Time.time);

    [Header("Chão")]
    [SerializeField] public Transform groundCheck;
    [SerializeField] public float groundCheckRadius = 0.2f;
    [SerializeField] public LayerMask groundLayer;
    private bool isGrounded;

    [Header("Knockback")]
    private bool isKnockbacked = false;
    private Coroutine knockbackCoroutine;

    [Header("Animação e Efeitos")]
    [SerializeField] public Animator animator;
    [SerializeField] public PlayerEffects playerEffects;

    private bool isSubscribed = false;

    private void EnsureBaseJumpsInitialized()
    {
        if (!baseJumpsInitialized)
        {
            baseMaxExtraJumps = Mathf.Max(1, maxExtraJumps);
            baseJumpsInitialized = true;
        }
    }

    private void Awake()
    {
        core = GetComponent<PlayerCore>();
        carrier = GetComponent<PlayerCarrier>();
        health = GetComponent<PlayerHealth>();
        ghostDeath = GetComponent<PlayerGhostDeath>();

        EnsureBaseJumpsInitialized();

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (playerEffects == null) playerEffects = GetComponentInChildren<PlayerEffects>();

        if (visualTransform == null)
        {
            SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null && sr.transform != transform)
            {
                visualTransform = sr.transform;
            }
        }
    }

    private void Start()
    {
        if (core != null && core.Rb != null)
        {
            core.Rb.gravityScale = baseGravity;
        }

        if (wallCheck != null)
        {
            wallCheckInitialLocalPosition = wallCheck.localPosition;
        }

        if (carrier != null)
        {
            carrier.Init(StartKnockback);
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ApplyPowerUpsToPlayer(gameObject);
        }
    }

    public void ApplyPowerUpModifiers(int bonusExtraJumps, bool enableInvulnerableDash, float invulnCooldown)
    {
        EnsureBaseJumpsInitialized();

        maxExtraJumps = baseMaxExtraJumps + Mathf.Max(0, bonusExtraJumps);
        extraJumps = maxExtraJumps;

        hasInvulnerableDash = enableInvulnerableDash;
        invulnerableDashCooldown = invulnCooldown;
    }

    private void OnEnable()
    {
        isSubscribed = false;
    }

    private void OnDisable()
    {
        UnsubscribeInputs();
        SetBossLayerCollisionIgnored(false);
    }

    private void UnsubscribeInputs()
    {
        if (isSubscribed && core != null)
        {
            if (core.JumpAction != null) core.JumpAction.performed -= OnJumpPerformed;
            if (core.DashAction != null) core.DashAction.performed -= OnDashPerformed;
            isSubscribed = false;
        }
    }

    private void Update()
    {
        if (!isSubscribed && core != null)
        {
            if (core.JumpAction != null && core.DashAction != null)
            {
                core.JumpAction.performed += OnJumpPerformed;
                core.DashAction.performed += OnDashPerformed;
                isSubscribed = true;
            }
        }

        if (wallJumpLockTimer > 0f)
        {
            wallJumpLockTimer -= Time.deltaTime;
        }

        if (core == null || core.IsDead || isDashing) return;

        bool isAiming = carrier != null && carrier.IsAiming;

        if (isAiming)
        {
            horizontalInput = 0f;
            CheckSurroundings();
            isWallSliding = false;
            if (animator != null) animator.SetBool("IsWallSliding", false);
            return;
        }

        Vector2 moveInput = core.MoveAction != null ? core.MoveAction.ReadValue<Vector2>() : Vector2.zero;
        if (moveInput.sqrMagnitude > 0.01f) tutorialMoved = true;

        horizontalInput = Mathf.Round(moveInput.x);

        if (!isKnockbacked && wallJumpLockTimer <= 0f)
        {
            if (horizontalInput > 0 && !core.FacingRight) FlipPlayer(true);
            else if (horizontalInput < 0 && core.FacingRight) FlipPlayer(false);
        }

        CheckSurroundings();
        HandleWallSlide();
    }

    private void FixedUpdate()
    {
        if (core == null || core.IsDead || isDashing) return;

        bool isAiming = carrier != null && carrier.IsAiming;

        if (isAiming)
        {
            core.Rb.linearVelocity = new Vector2(0f, core.Rb.linearVelocity.y);
            if (animator != null) animator.SetFloat("Speed", 0f);
            return;
        }

        if (isKnockbacked)
        {
            ApplyCustomGravity();
            return;
        }

        if (wallJumpLockTimer > 0f)
        {
            ApplyCustomGravity();
            if (animator != null) animator.SetFloat("Speed", Mathf.Abs(core.Rb.linearVelocity.x));
            return;
        }

        if (isWallSliding)
        {
            core.Rb.linearVelocity = new Vector2(0f, -wallSlidingSpeed);
        }
        else
        {
            float targetSpeed = horizontalInput * moveSpeed;
            float speedDif = targetSpeed - core.Rb.linearVelocity.x;
            float accelRate = Mathf.Abs(targetSpeed) > 0.01f ? acceleration : deceleration;
            core.Rb.AddForce((speedDif * accelRate) * Vector2.right, ForceMode2D.Force);
        }

        ApplyCustomGravity();

        if (animator != null)
        {
            animator.SetFloat("Speed", Mathf.Abs(core.Rb.linearVelocity.x));
        }
    }

    private void FlipPlayer(bool faceRight)
    {
        core.SetFacing(faceRight, wallCheck, wallCheckInitialLocalPosition);

        if (visualTransform != null)
        {
            if (flipCoroutine != null) StopCoroutine(flipCoroutine);
            flipCoroutine = StartCoroutine(PaperFlipRoutine(faceRight));
        }
    }

    private IEnumerator PaperFlipRoutine(bool faceRight)
    {
        float targetYAngle = faceRight ? 0f : 180f;

        Vector3 currentScale = visualTransform.localScale;
        visualTransform.localScale = new Vector3(Mathf.Abs(currentScale.x), currentScale.y, currentScale.z);

        SpriteRenderer sr = visualTransform.GetComponent<SpriteRenderer>();
        if (sr != null) sr.flipX = false;

        Quaternion startRot = visualTransform.localRotation;
        Quaternion endRot = Quaternion.Euler(0f, targetYAngle, 0f);

        float elapsed = 0f;
        while (elapsed < paperFlipDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / paperFlipDuration);

            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            visualTransform.localRotation = Quaternion.Slerp(startRot, endRot, smoothT);

            yield return null;
        }

        visualTransform.localRotation = endRot;
        flipCoroutine = null;
    }

    private void ApplyCustomGravity()
    {
        if (core.Rb.linearVelocity.y < 0f && !isWallSliding)
        {
            core.Rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (fallMultiplier - 1f) * Time.fixedDeltaTime;
        }
        else if (core.Rb.linearVelocity.y > 0f && core.JumpAction != null && !core.JumpAction.IsPressed() && !isWallSliding)
        {
            core.Rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (lowJumpMultiplier - 1f) * Time.fixedDeltaTime;
        }
    }

    private void CheckSurroundings()
    {
        bool wasGrounded = isGrounded;
        isGrounded = groundCheck != null && Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);

        if (!wasGrounded && isGrounded)
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("Pouso");
            if (playerEffects != null) playerEffects.TriggerLand();
            PlayDust();
        }

        if (isGrounded)
        {
            extraJumps = maxExtraJumps;
            hasDashCharge = true;
        }

        if (wallCheck != null)
        {
            Vector2 dir = core.FacingRight ? Vector2.right : Vector2.left;
            isTouchingWall = Physics2D.Raycast(wallCheck.position, dir, wallCheckDistance, wallLayer);
        }
        else
        {
            isTouchingWall = false;
        }

        if (isTouchingWall)
        {
            hasDashCharge = true;
        }
    }

    private void OnJumpPerformed(InputAction.CallbackContext context)
    {
        if (core == null || core.IsDead || isDashing || isKnockbacked) return;
        if (carrier != null && carrier.IsAiming) return;
        Jump();
    }

    private void Jump()
    {
        tutorialJumped = true;

        if (SoundManager.Instance != null)
        {
            int r = Random.Range(0, 3);
            string sound = r == 1 ? "Pulo 2" : (r == 2 ? "Pulo 3" : "Pulo");
            SoundManager.Instance.PlaySound(sound);
        }

        if (isWallSliding || (isTouchingWall && !isGrounded))
        {
            int wallDir = core.FacingRight ? -1 : 1;
            core.Rb.linearVelocity = new Vector2(wallJumpForce.x * wallDir, wallJumpForce.y);
            isWallSliding = false;
            wallJumpLockTimer = wallJumpControlLockDuration;
            if (animator != null) animator.SetBool("IsWallSliding", false);
            FlipPlayer(!core.FacingRight);

            if (playerEffects != null) playerEffects.TriggerJump();
            PlayDust();
            return;
        }

        if (isGrounded || extraJumps > 0)
        {
            if (!isGrounded) extraJumps--;
            core.Rb.linearVelocity = new Vector2(core.Rb.linearVelocity.x, jumpForce);
            if (playerEffects != null) playerEffects.TriggerJump();
            PlayDust();
        }
    }

    private void HandleWallSlide()
    {
        if (wallJumpLockTimer > 0f)
        {
            isWallSliding = false;
            if (animator != null) animator.SetBool("IsWallSliding", false);
            return;
        }

        bool shouldSlide = isTouchingWall && !isGrounded && !isKnockbacked && !isDashing && core.Rb.linearVelocity.y <= 0f;
        isWallSliding = shouldSlide;
        if (isWallSliding)
        {
            extraJumps = maxExtraJumps;
            hasDashCharge = true;
        }

        if (animator != null) animator.SetBool("IsWallSliding", isWallSliding);
    }

    private void OnDashPerformed(InputAction.CallbackContext context)
    {
        if (core == null || core.IsDead || isDashing || isKnockbacked || !canDash || !hasDashCharge) return;
        if (carrier != null && carrier.IsAiming) return;
        StartCoroutine(PerformDash());
    }

    private IEnumerator PerformDash()
    {
        tutorialDashed = true;
        canDash = false;
        hasDashCharge = false;
        isDashing = true;
        isWallSliding = false;
        if (animator != null) animator.SetBool("IsWallSliding", false);
        if (carrier != null) carrier.NotifyDashState(true);

        bool activatedInvulnerability = false;
        if (hasInvulnerableDash && Time.time >= nextInvulnerableDashTime)
        {
            activatedInvulnerability = true;
            nextInvulnerableDashTime = Time.time + invulnerableDashCooldown;
            if (health != null) health.SetDashInvulnerable(true);

            if (restoreBossCollisionCoroutine != null)
            {
                StopCoroutine(restoreBossCollisionCoroutine);
                restoreBossCollisionCoroutine = null;
            }
            SetBossLayerCollisionIgnored(true);
        }

        float originalGrav = core.Rb.gravityScale;
        core.Rb.gravityScale = 0f;
        PlayDust();

        Vector2 moveInput = core.MoveAction != null ? core.MoveAction.ReadValue<Vector2>() : Vector2.zero;
        Vector2 dashDir = moveInput.sqrMagnitude > 0.01f ? moveInput.normalized : new Vector2(core.FacingRight ? 1f : -1f, 0f);

        if (dashDir.x > 0f && !core.FacingRight) FlipPlayer(true);
        else if (dashDir.x < 0f && core.FacingRight) FlipPlayer(false);

        core.Rb.linearVelocity = dashDir * dashPower;

        yield return new WaitForSeconds(dashTime);

        if (activatedInvulnerability)
        {
            if (health != null) health.SetDashInvulnerable(false);
            restoreBossCollisionCoroutine = StartCoroutine(RestoreBossLayerCollisionAfterDelay(bossCollisionRestoreDelay));
        }

        core.Rb.gravityScale = originalGrav;
        isDashing = false;
        if (carrier != null) carrier.NotifyDashState(false);

        if (isGrounded || isTouchingWall || isWallSliding)
        {
            hasDashCharge = true;
        }

        yield return new WaitForSeconds(dashCooldown);
        canDash = true;
    }

    private IEnumerator RestoreBossLayerCollisionAfterDelay(float delay)
    {
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        SetBossLayerCollisionIgnored(false);
        restoreBossCollisionCoroutine = null;
    }

    private void SetBossLayerCollisionIgnored(bool ignore)
    {
        int bossLayer = LayerMask.NameToLayer(bossLayerName);
        if (bossLayer < 0) return;

        int playerLayer = gameObject.layer;
        if (ignore == isIgnoringBossLayer) return;

        Physics2D.IgnoreLayerCollision(playerLayer, bossLayer, ignore);
        isIgnoringBossLayer = ignore;
    }

    public void StartKnockback(Vector2 dir, float force, float duration)
    {
        if (core == null || core.IsDead) return;
        if (knockbackCoroutine != null) StopCoroutine(knockbackCoroutine);
        knockbackCoroutine = StartCoroutine(KnockbackRoutine(dir, force, duration));
    }

    private IEnumerator KnockbackRoutine(Vector2 dir, float force, float duration)
    {
        isKnockbacked = true;
        isWallSliding = false;
        if (animator != null) animator.SetBool("IsWallSliding", false);

        core.Rb.linearVelocity = dir.normalized * force;
        yield return new WaitForSeconds(duration);
        isKnockbacked = false;
        knockbackCoroutine = null;
    }

    private void PlayDust()
    {
        if (core.Dust != null) core.Dust.Play();
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (core == null || core.IsDead) return;

        PlayerMovement otherPlayer = collision.collider.GetComponent<PlayerMovement>() ?? collision.collider.GetComponentInParent<PlayerMovement>();
        if (otherPlayer != null && otherPlayer != this)
        {
            if (!otherPlayer.IsDead)
            {
                health.ApplyContactKnockback(otherPlayer.transform, StartKnockback);
            }
            return;
        }

        BossController boss = collision.collider.GetComponent<BossController>() ?? collision.collider.GetComponentInParent<BossController>();
        if (boss != null)
        {
            health.TakeBossDamage(1, boss.transform.position, StartKnockback);
        }
    }
}