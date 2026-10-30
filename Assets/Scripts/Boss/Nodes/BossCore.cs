using UnityEngine;
using UnityEngine.UI;

public class BossCore : MonoBehaviour
{
    public enum BossAttackType
    {
        ArcProjectile = 0,
        TargetedBurst = 1,
        CircleRing = 2,
        ArcWave = 3,
        CircleWave = 4
    }

    public enum BossStaggerAttackType
    {
        QueenBeeDash = 0,
        FivePointJump = 1
    }

    [Header("Referências Principais")]
    public Rigidbody2D Rb { get; private set; }
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Animator animator;
    [SerializeField] private BossEffects bossEffects;
    [SerializeField] private PuppetStringsController puppetStrings;

    public SpriteRenderer SpriteRenderer => spriteRenderer;
    public Animator Animator => animator;
    public BossEffects BossEffects => bossEffects;
    public PuppetStringsController PuppetStrings => puppetStrings;

    [Header("Estados do Boss")]
    public bool IsIntroFinished { get; set; } = false;
    public bool IsStaggered { get; set; } = false;
    public bool IsActing { get; set; } = false;

    [Header("Configurações de Vida")]
    [SerializeField] private int maxHealth = 10;
    private int currentHealth;
    public int MaxHealth => maxHealth;
    public int CurrentHealth { get => currentHealth; set => currentHealth = value; }

    [Header("Colliders Específicos de Ataque")]
    [SerializeField] private Collider2D defaultCollider;
    [SerializeField] private Collider2D dashCollider;
    [SerializeField] private Collider2D jumpCollider;

    [Header("Materiais de Outline")]
    [SerializeField] private Material normalOutlineMaterial;
    [SerializeField] private Material thinOutlineMaterial;
    public Material NormalOutlineMaterial => normalOutlineMaterial;
    public Material ThinOutlineMaterial => thinOutlineMaterial;

    [Header("Tela de Vitória")]
    [SerializeField] private Image victoryFadePanel;
    [SerializeField] private float victoryFadeDuration = 1.5f;
    [SerializeField] private string victorySceneName = "VictoryScene";
    public Image VictoryFadePanel => victoryFadePanel;
    public float VictoryFadeDuration => victoryFadeDuration;
    public string VictorySceneName => victorySceneName;

    private void Awake()
    {
        Rb = GetComponent<Rigidbody2D>();
        if (Rb != null)
        {
            Rb.bodyType = RigidbodyType2D.Kinematic;
            Rb.simulated = true;
        }

        if (bossEffects == null) bossEffects = GetComponent<BossEffects>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (puppetStrings == null) puppetStrings = GetComponent<PuppetStringsController>();

        currentHealth = maxHealth;
        SetActiveCollider(defaultCollider);
    }

    public void SetActiveCollider(Collider2D targetCollider)
    {
        if (defaultCollider != null) defaultCollider.enabled = (defaultCollider == targetCollider);
        if (dashCollider != null) dashCollider.enabled = (dashCollider == targetCollider);
        if (jumpCollider != null) jumpCollider.enabled = (jumpCollider == targetCollider);
    }

    public void SetSpriteMaterial(Material targetMaterial)
    {
        if (spriteRenderer != null && targetMaterial != null)
        {
            spriteRenderer.material = targetMaterial;
        }
    }
}