using UnityEngine;

[RequireComponent(typeof(BossCore))]
[RequireComponent(typeof(BossHealth))]
public class BossController : MonoBehaviour
{
    private BossCore core;
    private IBossMovement movement;
    private IBossCombat combat;
    private BossHealth health;

    public bool IsStaggered => core != null && core.IsStaggered;
    public bool IsIntroFinished => core != null && core.IsIntroFinished;
    public bool IsActing => core != null && core.IsActing;

    [Header("Debug / Teste de Stagger")]
    [SerializeField] private bool forceStaggerTest;

    private void Awake()
    {
        core = GetComponent<BossCore>();
        movement = GetComponent<IBossMovement>();
        combat = GetComponent<IBossCombat>();
        health = GetComponent<BossHealth>();

        movement?.InitializeMovement();
    }

    private void Update()
    {
        if (forceStaggerTest && !core.IsStaggered)
        {
            forceStaggerTest = false;
            combat?.TriggerStagger();
        }
    }

    private void FixedUpdate()
    {
        movement?.UpdateMovement();

        if (core != null && !core.IsDead && !core.IsPaperFlipping)
        {
            health.UpdateSpriteRotation();
        }
    }

    public void OnBombBounce()
    {
        if (core != null && core.IsDead) return;
            core.BossEffects.TriggerImpact();
    }

    public void TakeDamage(int damageAmount)
    {
        health.TakeDamage(damageAmount);
    }
}