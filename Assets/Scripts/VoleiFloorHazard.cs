using System.Collections;
using UnityEngine;

public class VoleiFloorHazard : MonoBehaviour
{
    [SerializeField] private PlayerCore.PlayerID sideOwner = PlayerCore.PlayerID.Player1;
    [SerializeField] private int damageAmount = 1;
    [SerializeField] private float graceDelay = 0.06f;
    [SerializeField] private float hitCooldown = 0.25f;

    private float lastHitTime = -99f;
    private Coroutine pendingHitCoroutine;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (Time.time - lastHitTime < hitCooldown) return;

        BombCore bomb = other.GetComponentInParent<BombCore>();
        if (bomb == null || bomb.IsHeld) return;

        if (pendingHitCoroutine != null) return;

        pendingHitCoroutine = StartCoroutine(ResolveFloorHitRoutine(bomb));
    }

    private IEnumerator ResolveFloorHitRoutine(BombCore bomb)
    {
        if (graceDelay > 0f)
        {
            yield return new WaitForSeconds(graceDelay);
        }

        pendingHitCoroutine = null;

        if (bomb == null || bomb.IsHeld)
        {
            yield break;
        }

        lastHitTime = Time.time;

        PlayerCore[] players = FindObjectsByType<PlayerCore>(FindObjectsSortMode.None);
        foreach (PlayerCore p in players)
        {
            if (p != null && p.ID == sideOwner)
            {
                bomb.PlayExplosionFeedback();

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