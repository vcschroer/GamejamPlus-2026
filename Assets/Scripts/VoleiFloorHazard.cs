using UnityEngine;

public class VoleiFloorHazard : MonoBehaviour
{
    [SerializeField] private PlayerCore.PlayerID sideOwner = PlayerCore.PlayerID.Player1;
    [SerializeField] private int damageAmount = 1;
    [SerializeField] private float hitCooldown = 0.8f;

    private float lastHitTime = -99f;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (Time.time - lastHitTime < hitCooldown) return;

        BombCore bomb = other.GetComponentInParent<BombCore>();
        if (bomb == null || bomb.IsHeld) return;

        lastHitTime = Time.time;

        PlayerCore[] players = FindObjectsByType<PlayerCore>(FindObjectsSortMode.None);
        foreach (PlayerCore p in players)
        {
            if (p != null && p.ID == sideOwner)
            {
                PlayerHealth health = p.GetComponent<PlayerHealth>();
                if (health != null)
                {
                    health.TakeDamage(damageAmount);

                    if (health.CurrentHealth > 0)
                    {
                        bomb.ForceReturnToPlayer(p.transform);
                    }
                }
                break;
            }
        }
    }
}