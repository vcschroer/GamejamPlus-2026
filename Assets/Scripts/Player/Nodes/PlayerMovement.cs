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

    // =========================================================================
    // MÉTODOS DE PONTE (FACADE) PARA COMPATIBILIDADE COM BOMB, BOSS E TRACKERS
    // =========================================================================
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
    [SerializeField] private float moveSpeed = 12f;
    [SerializeField] private float acceleration = 60f;
    [SerializeField] private float deceleration = 60f;
    private float horizontalInput;

    [Header("Pulos")]
    [SerializeField] private float jumpForce = 14f;
    [SerializeField] private float baseGravity = 4f;
    [SerializeField] private float fallMultiplier = 2.5f;
    [SerializeField] private float lowJumpMultiplier = 2f;
    private int extraJumps;
    [SerializeField] private int maxExtraJumps = 1;

    [Header("Wall Slide & Jump")]
    [SerializeField] private Transform wallCheck;
    [SerializeField] private float wallCheckDistance = 0.4f;
    [SerializeField] private LayerMask wallLayer;
    [SerializeField] private float wallSlidingSpeed = 3f;
    [SerializeField] private Vector2 wallJumpForce = new Vector2(14f, 16f);
    private bool isTouchingWall;
    private bool isWallSliding;
    private Vector3 wallCheckInitialLocalPosition;

    [Header("Dash")]
    [SerializeField] private float dashPower = 24f;
    [SerializeField] private float dashTime = 0.15f;
    [SerializeField] private float dashCooldown = 0.4f;
    private bool canDash = true;
    private bool isDashing;

    [Header("Chão")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundLayer;
    private bool isGrounded;

    [Header("Knockback")]
    private bool isKnockbacked = false;
    private Coroutine knockbackCoroutine;

    [Header("Animação e Efeitos")]
    [SerializeField] private Animator animator;
    [SerializeField] private PlayerEffects playerEffects;

    private void Awake()
    {
        core = GetComponent<PlayerCore>();
        carrier = GetComponent<PlayerCarrier>();
        health = GetComponent<PlayerHealth>();
        ghostDeath = GetComponent<PlayerGhostDeath>();

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (playerEffects == null) playerEffects = GetComponent<PlayerEffects>();

        core.Rb.gravityScale = baseGravity;
        if (wallCheck != null) wallCheckInitialLocalPosition = wallCheck.localPosition;

        carrier.Init(StartKnockback);
    }

    private void OnEnable()
    {
        if (core.JumpAction != null) core.JumpAction.performed += OnJumpPerformed;
        if (core.DashAction != null) core.DashAction.performed += OnDashPerformed;
    }

    private void OnDisable()
    {
        if (core.JumpAction != null) core.JumpAction.performed -= OnJumpPerformed;
        if (core.DashAction != null) core.DashAction.performed -= OnDashPerformed;
    }

    private void Update()
    {
        if (core.IsDead || isDashing) return;

        Vector2 moveInput = core.MoveAction != null ? core.MoveAction.ReadValue<Vector2>() : Vector2.zero;
        if (moveInput.sqrMagnitude > 0.01f) tutorialMoved = true;

        horizontalInput = Mathf.Round(moveInput.x);

        if (!isKnockbacked)
        {
            if (horizontalInput > 0 && !core.FacingRight) core.SetFacing(true, wallCheck, wallCheckInitialLocalPosition);
            else if (horizontalInput < 0 && core.FacingRight) core.SetFacing(false, wallCheck, wallCheckInitialLocalPosition);
        }

        CheckSurroundings();
        HandleWallSlide();
    }

    private void FixedUpdate()
    {
        if (core.IsDead || isDashing) return;

        if (isKnockbacked)
        {
            ApplyCustomGravity();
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

        if (isGrounded) extraJumps = maxExtraJumps;

        if (wallCheck != null)
        {
            Vector2 dir = core.FacingRight ? Vector2.right : Vector2.left;
            isTouchingWall = Physics2D.Raycast(wallCheck.position, dir, wallCheckDistance, wallLayer);
        }
        else { isTouchingWall = false; }
    }

    private void OnJumpPerformed(InputAction.CallbackContext context)
    {
        if (core.IsDead || isDashing || isKnockbacked) return;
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
            if (animator != null) animator.SetBool("IsWallSliding", false);
            core.SetFacing(!core.FacingRight, wallCheck, wallCheckInitialLocalPosition);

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
        bool shouldSlide = isTouchingWall && !isGrounded && !isKnockbacked && !isDashing && core.Rb.linearVelocity.y <= 0f;
        isWallSliding = shouldSlide;
        if (isWallSliding) extraJumps = maxExtraJumps;

        if (animator != null) animator.SetBool("IsWallSliding", isWallSliding);
    }

    private void OnDashPerformed(InputAction.CallbackContext context)
    {
        if (core.IsDead || isDashing || isKnockbacked) return;
        StartCoroutine(PerformDash());
    }

    private IEnumerator PerformDash()
    {
        tutorialDashed = true;
        canDash = false;
        isDashing = true;
        isWallSliding = false;
        if (animator != null) animator.SetBool("IsWallSliding", false);

        float originalGrav = core.Rb.gravityScale;
        core.Rb.gravityScale = 0f;
        PlayDust();

        Vector2 moveInput = core.MoveAction != null ? core.MoveAction.ReadValue<Vector2>() : Vector2.zero;
        Vector2 dashDir = moveInput.sqrMagnitude > 0.01f ? moveInput.normalized : new Vector2(core.FacingRight ? 1f : -1f, 0f);

        if (dashDir.x > 0f && !core.FacingRight) core.SetFacing(true, wallCheck, wallCheckInitialLocalPosition);
        else if (dashDir.x < 0f && core.FacingRight) core.SetFacing(false, wallCheck, wallCheckInitialLocalPosition);

        core.Rb.linearVelocity = dashDir * dashPower;

        yield return new WaitForSeconds(dashTime);

        core.Rb.gravityScale = originalGrav;
        isDashing = false;
        yield return new WaitForSeconds(dashCooldown);
        canDash = true;
    }

    public void StartKnockback(Vector2 dir, float force, float duration)
    {
        if (core.IsDead) return;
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
        if (core.IsDead) return;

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