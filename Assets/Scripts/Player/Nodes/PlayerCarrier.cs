using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerCore))]
public class PlayerCarrier : MonoBehaviour
{
    private PlayerCore core;
    private BombCore heldBomb = null;
    public bool IsHoldingBomb => heldBomb != null;
    public bool IsAiming => isAiming;

    [Header("Mira e Arremesso")]
    [SerializeField] private GameObject aimArrow;
    [SerializeField] private float aimOrbitRadius = 1.2f;
    [SerializeField] private float maxAimTime = 3f;
    [SerializeField] private float minThrowSpeed = 18f;
    [SerializeField] private float maxThrowSpeed = 36f;
    [SerializeField] private float throwKnockbackForce = 12f;
    [SerializeField] private float knockbackDuration = 0.2f;
    [SerializeField] private bool scaleKnockbackWithCharge = true;
    [SerializeField] private float aimGravityScale = 0.2f;
    [SerializeField] private float maxAimFallSpeed = 0.6f;

    [Header("Cooldown Pós-Dash")]
    [SerializeField] private float postDashAimCooldown = 0.5f;
    private bool isOwnerDashing = false;
    private float nextAimAllowedTime = 0f;

    private bool isAiming = false;
    private float aimTimer = 0f;
    private float originalGravity;
    private Vector2 currentAimDir;

    [Header("Efeitos Visuais")]
    [SerializeField] private PlayerEffects playerEffects;

    private System.Action<Vector2, float, float> requestKnockbackCallback;

    private void Awake()
    {
        core = GetComponent<PlayerCore>();
        if (playerEffects == null) playerEffects = GetComponentInChildren<PlayerEffects>();
        if (aimArrow != null) aimArrow.SetActive(false);
    }

    public void Init(System.Action<Vector2, float, float> knockbackCallback)
    {
        requestKnockbackCallback = knockbackCallback;
    }

    public void NotifyDashState(bool dashing)
    {
        isOwnerDashing = dashing;
        if (dashing)
        {
            CancelAimingImmediate();
        }
        else
        {
            nextAimAllowedTime = Time.time + postDashAimCooldown;
        }
    }

    private void CancelAimingImmediate()
    {
        if (!isAiming) return;
        isAiming = false;
        if (aimArrow != null) aimArrow.SetActive(false);
    }

    private void Update()
    {
        if (core.IsDead) return;
        HandleBombAiming();
    }

    private void HandleBombAiming()
    {
        if (!IsHoldingBomb || core.AttackAction == null) return;

        if (isOwnerDashing || Time.time < nextAimAllowedTime)
        {
            if (isAiming) CancelAimingImmediate();
            return;
        }

        if (core.AttackAction.IsPressed())
        {
            if (!isAiming) StartAiming();
            UpdateAiming();
        }
        else if (isAiming)
        {
            ReleaseAim();
        }
    }

    private void StartAiming()
    {
        isAiming = true;
        aimTimer = 0f;
        originalGravity = core.Rb.gravityScale;
        currentAimDir = new Vector2(core.FacingRight ? 1f : -1f, 0f);
        core.Rb.linearVelocity = new Vector2(0f, core.Rb.linearVelocity.y);

        if (aimArrow != null)
        {
            aimArrow.SetActive(true);
            aimArrow.transform.position = transform.position + (Vector3)(currentAimDir * aimOrbitRadius);
        }
    }

    private void UpdateAiming()
    {
        aimTimer += Time.deltaTime;

        if (core.Rb.linearVelocity.y < 0f)
        {
            core.Rb.gravityScale = aimGravityScale;
            float clampedY = Mathf.Max(core.Rb.linearVelocity.y, -maxAimFallSpeed);
            core.Rb.linearVelocity = new Vector2(0f, clampedY);
        }
        else
        {
            core.Rb.linearVelocity = new Vector2(0f, core.Rb.linearVelocity.y);
        }

        bool isKeyboard = core.PlayerInput != null && core.PlayerInput.currentControlScheme != null &&
                          core.PlayerInput.currentControlScheme.ToLower().Contains("keyboard");

        if (isKeyboard && Mouse.current != null && Camera.main != null)
        {
            Vector3 mouseScreen = Mouse.current.position.ReadValue();
            Vector3 mouseWorld = Camera.main.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, -Camera.main.transform.position.z));
            Vector2 dir = (Vector2)mouseWorld - (Vector2)transform.position;
            if (dir.sqrMagnitude > 0.01f) currentAimDir = dir.normalized;
        }
        else
        {
            Vector2 moveInput = core.MoveAction != null ? core.MoveAction.ReadValue<Vector2>() : Vector2.zero;
            if (moveInput.sqrMagnitude > 0.01f) currentAimDir = moveInput.normalized;
        }

        Vector3 targetPos = transform.position + (Vector3)(currentAimDir * aimOrbitRadius);
        if (aimArrow != null)
        {
            aimArrow.transform.position = Vector3.Lerp(aimArrow.transform.position, targetPos, Time.deltaTime * 20f);
            float angle = Mathf.Atan2(currentAimDir.y, currentAimDir.x) * Mathf.Rad2Deg;
            aimArrow.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        if (aimTimer >= maxAimTime) ReleaseAim();
    }

    private void ReleaseAim()
    {
        if (!isAiming) return;

        isAiming = false;
        core.Rb.gravityScale = originalGravity;
        if (aimArrow != null) aimArrow.SetActive(false);

        if (heldBomb != null)
        {
            float chargeRatio = Mathf.Clamp01(aimTimer / maxAimTime);
            float finalSpeed = Mathf.Lerp(minThrowSpeed, maxThrowSpeed, chargeRatio);

            if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("Arremesar bomba");

            heldBomb.Throw(currentAimDir, core.PlayerCollider, finalSpeed);
            heldBomb = null;

            ApplyThrowKnockback(currentAimDir, chargeRatio);
        }
    }

    private void ApplyThrowKnockback(Vector2 throwDir, float chargeRatio)
    {
        if (throwKnockbackForce <= 0f) return;
        Vector2 knockbackDir = -throwDir.normalized;
        float finalForce = scaleKnockbackWithCharge ? throwKnockbackForce * Mathf.Lerp(0.5f, 1f, chargeRatio) : throwKnockbackForce;

        if (playerEffects != null) playerEffects.TriggerThrow();
        requestKnockbackCallback?.Invoke(knockbackDir, finalForce, knockbackDuration);
    }

    public void HoldBomb(BombCore bomb)
    {
        heldBomb = bomb;
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("Pegar bomba");
    }

    public void DropBomb()
    {
        heldBomb = null;
        if (isAiming)
        {
            isAiming = false;
            core.Rb.gravityScale = originalGravity;
            if (aimArrow != null) aimArrow.SetActive(false);
        }
    }

    public void CancelAimingOnDeath()
    {
        isAiming = false;
        if (aimArrow != null) aimArrow.SetActive(false);

        if (heldBomb != null)
        {
            BombCore bombToDrop = heldBomb;
            heldBomb = null;
            bombToDrop.DropStraightDown(core.PlayerCollider);
        }
    }
}