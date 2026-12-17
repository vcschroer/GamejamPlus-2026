using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(PlayerInput))]
[RequireComponent(typeof(Collider2D))]
public class PlayerCore : MonoBehaviour
{
    public enum PlayerID { Player1, Player2 }

    [Header("Identidade")]
    [SerializeField] private PlayerID playerID = PlayerID.Player1;
    [SerializeField] private Color player1Color = new Color(0.2f, 0.6f, 1f);
    [SerializeField] private Color player2Color = new Color(1f, 0.2f, 0.3f);

    public PlayerID ID => playerID;
    public Color PlayerColor => playerID == PlayerID.Player1 ? player1Color : player2Color;

    [Header("Referências Principais")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Animator animator;
    [SerializeField] private PlayerEffects playerEffects;
    [SerializeField] public ParticleSystem Dust;

    [Header("Sprites e Animações por ID")]
    [SerializeField] private Sprite player1Sprite;
    [SerializeField] private RuntimeAnimatorController player1AnimatorController;
    [SerializeField] private Sprite player2Sprite;
    [SerializeField] private RuntimeAnimatorController player2AnimatorController;

    public Rigidbody2D Rb { get; private set; }
    public PlayerInput PlayerInput { get; private set; }
    public Collider2D PlayerCollider { get; private set; }
    public InputAction MoveAction { get; private set; }
    public InputAction JumpAction { get; private set; }
    public InputAction DashAction { get; private set; }
    public InputAction AttackAction { get; private set; }

    public bool IsDead { get; set; } = false;
    public bool FacingRight { get; set; } = true;
    private bool idAssignedExternally = false;

    private void Awake()
    {
        Rb = GetComponent<Rigidbody2D>();
        PlayerInput = GetComponent<PlayerInput>();
        PlayerCollider = GetComponent<Collider2D>();

        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (playerEffects == null) playerEffects = GetComponentInChildren<PlayerEffects>();

        if (PlayerInput != null && PlayerInput.actions != null)
        {
            MoveAction = PlayerInput.actions["Move"];
            JumpAction = PlayerInput.actions["Jump"];
            DashAction = PlayerInput.actions["Dash"];
            AttackAction = PlayerInput.actions["Attack"];
        }

        if (!idAssignedExternally)
        {
            AutoAssignPlayerID();
        }
    }

    public void SetPlayerID(PlayerID newID)
    {
        idAssignedExternally = true;
        playerID = newID;
        ApplyVisuals();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ApplyPowerUpsToPlayer(gameObject);
        }

        PlayerHealth health = GetComponent<PlayerHealth>();
        if (health != null && PlayerUI.Instance != null)
        {
            PlayerUI.Instance.UpdateHealth(playerID, health.CurrentHealth, health.MaxHealth);
        }
    }

    private void AutoAssignPlayerID()
    {
        PlayerCore[] existingPlayers = FindObjectsByType<PlayerCore>(FindObjectsSortMode.None);
        bool hasPlayer1 = false;

        foreach (PlayerCore p in existingPlayers)
        {
            if (p != this && p.ID == PlayerID.Player1)
            {
                hasPlayer1 = true;
                break;
            }
        }

        playerID = hasPlayer1 ? PlayerID.Player2 : PlayerID.Player1;
        ApplyVisuals();
    }

    public void ApplyVisuals()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        if (playerID == PlayerID.Player1)
        {
            if (player1Sprite != null && animator == null) spriteRenderer.sprite = player1Sprite;
            if (player1AnimatorController != null && animator != null) animator.runtimeAnimatorController = player1AnimatorController;
        }
        else
        {
            if (player2Sprite != null && animator == null) spriteRenderer.sprite = player2Sprite;
            if (player2AnimatorController != null && animator != null) animator.runtimeAnimatorController = player2AnimatorController;
        }

        if (spriteRenderer != null)
        {
            spriteRenderer.color = PlayerColor;
        }
    }

    public void SetFacing(bool faceRight, Transform wallCheck, Vector3 wallCheckInitialLocalPosition)
    {
        FacingRight = faceRight;
        if (spriteRenderer != null)
            spriteRenderer.flipX = !FacingRight;

        if (wallCheck != null)
        {
            Vector3 pos = wallCheckInitialLocalPosition;
            pos.x = Mathf.Abs(wallCheckInitialLocalPosition.x) * (FacingRight ? 1f : -1f);
            wallCheck.localPosition = pos;
        }
    }
}