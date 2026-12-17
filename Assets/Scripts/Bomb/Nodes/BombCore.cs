using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class BombCore : MonoBehaviour
{
    [SerializeField] private float bombDuration = 8f;
    [SerializeField] private float bombGravityScale = 4f;
    [SerializeField] private Vector3 headOffset = new Vector3(0f, 1.2f, 0f);

    [SerializeField] private float groundSlowdownFactor = 0.35f;

    [SerializeField] private int shuffleCount = 10;
    [SerializeField] private float shuffleInterval = 0.3f;
    [SerializeField] private bool decelerateShuffle = true;
    [SerializeField] private float respawnDelay = 1f;

    [SerializeField] private GameObject explosionParticlesPrefab;
    [Min(0)][SerializeField] private int explosionParticleCount = 1;
    [Min(0f)][SerializeField] private float explosionDestroyDelay = 2f;

    private float currentTimer;
    private bool isHeld = false;
    private bool isThrown = false;
    private bool isRandomizing = false;
    private bool isExploded = false;
    private bool groundSoundPlayed = false;

    private Transform currentHolder;
    private Transform lastHolder = null;
    private Transform lastThrower = null;

    private Rigidbody2D rb;
    private Collider2D col;
    private BombEffects bombEffects;

    public float CurrentTimer => currentTimer;
    public float BombDuration => bombDuration;
    public bool IsHeld => isHeld;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        bombEffects = GetComponent<BombEffects>();

        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = bombGravityScale;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        col.isTrigger = false;
    }

    private void Start()
    {
        StartCoroutine(RandomizeTargetRoutine());
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return;
        if (isRandomizing || isExploded) return;

        if (isHeld && currentHolder != null)
        {
            transform.position = currentHolder.position + headOffset;
        }

        HandleTimer();
    }

    private void HandleTimer()
    {
        currentTimer -= Time.deltaTime;
        float timeRatio = Mathf.Clamp01(currentTimer / bombDuration);

        if (bombEffects != null)
        {
            bombEffects.UpdateVisuals(timeRatio);
        }

        if (currentTimer <= 0f && !isExploded)
            Explode();
    }

    private void PlayCountdownSound()
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySound("bomb coutdown");
        }
    }

    public void PlayExplosionFeedback()
    {
        if (bombEffects != null)
            bombEffects.ToggleTrail(false);

        if (explosionParticlesPrefab != null)
        {
            for (int i = 0; i < explosionParticleCount; i++)
            {
                GameObject explosion = Instantiate(explosionParticlesPrefab, transform.position, Quaternion.identity);
                if (explosion != null) Destroy(explosion, explosionDestroyDelay);
            }
        }

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("Bomba explode");
        if (GameEffectsManager.Instance != null) GameEffectsManager.Instance.TriggerBombExplosionEffects(transform.position);
    }

    private IEnumerator RandomizeTargetRoutine()
    {
        isRandomizing = true;
        isExploded = false;
        isHeld = false;
        isThrown = false;
        groundSoundPlayed = false;
        lastThrower = null;

        rb.simulated = false;
        col.isTrigger = true;
        transform.localScale = Vector3.one;

        if (bombEffects != null)
            bombEffects.ResetVisuals();

        PlayerMovement[] players = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        while (players == null || players.Length < 2)
        {
            yield return new WaitForSecondsRealtime(0.1f);
            players = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        }

        PlayerMovement[] alivePlayers = GetAlivePlayers();
        if (alivePlayers.Length == 1)
        {
            currentTimer = bombDuration;
            PlayCountdownSound();
            isRandomizing = false;
            PickUp(alivePlayers[0].transform);
            yield break;
        }

        int lastIndex = -1;
        float currentInterval = shuffleInterval;

        for (int i = 0; i < shuffleCount; i++)
        {
            PlayerMovement[] activePlayers = GetAlivePlayers();
            if (activePlayers == null || activePlayers.Length == 0)
                activePlayers = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);

            if (activePlayers == null || activePlayers.Length == 0)
            {
                yield return null;
                continue;
            }

            int randomIndex = Random.Range(0, activePlayers.Length);
            if (activePlayers.Length > 1 && randomIndex == lastIndex)
                randomIndex = (randomIndex + 1) % activePlayers.Length;

            lastIndex = randomIndex;
            Transform targetTransform = activePlayers[randomIndex].transform;

            if (bombEffects != null) bombEffects.TriggerPopUp();

            float elapsed = 0f;
            while (elapsed < currentInterval)
            {
                while (Time.timeScale == 0f) yield return null;
                if (targetTransform != null)
                    transform.position = targetTransform.position + headOffset;

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (decelerateShuffle)
            {
                currentInterval = Mathf.Lerp(shuffleInterval, shuffleInterval * 2f, (float)i / shuffleCount);
            }
        }

        PlayerMovement[] finalAlivePlayers = GetAlivePlayers();
        if (finalAlivePlayers == null || finalAlivePlayers.Length == 0)
            finalAlivePlayers = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);

        if (finalAlivePlayers == null || finalAlivePlayers.Length == 0)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            StartCoroutine(RandomizeTargetRoutine());
            yield break;
        }

        int finalIndex = Random.Range(0, finalAlivePlayers.Length);
        Transform finalTarget = finalAlivePlayers[finalIndex].transform;

        if (bombEffects != null) bombEffects.TriggerPopUp();

        float finalElapsed = 0f;
        while (finalElapsed < currentInterval)
        {
            while (Time.timeScale == 0f) yield return null;
            if (finalTarget != null)
                transform.position = finalTarget.position + headOffset;

            finalElapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        currentTimer = bombDuration;
        PlayCountdownSound();
        isRandomizing = false;
        PickUp(finalTarget);
    }

    private PlayerMovement[] GetAlivePlayers()
    {
        PlayerMovement[] allPlayers = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        List<PlayerMovement> aliveList = new List<PlayerMovement>();

        foreach (PlayerMovement player in allPlayers)
        {
            if (player != null && !player.IsDead)
                aliveList.Add(player);
        }

        return aliveList.ToArray();
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (Time.timeScale == 0f || isRandomizing || isExploded) return;
        if (collision.collider.CompareTag("Projectile") || collision.collider.GetComponent("Projectile") != null) return;

        BossController boss = collision.collider.GetComponent<BossController>() ?? collision.collider.GetComponentInParent<BossController>();
        if (boss != null)
        {
            if (boss.IsStaggered)
            {
                Explode(boss);
            }
            else
            {
                if (SoundManager.Instance != null)
                    SoundManager.Instance.PlaySound("Bomba rebate boss");

                boss.OnBombBounce();

                if (collision.contactCount > 0)
                {
                    Vector2 normal = collision.contacts[0].normal;
                    Vector2 pushAwayDir = (transform.position - boss.transform.position).normalized;
                    if (pushAwayDir.sqrMagnitude < 0.1f) pushAwayDir = Vector2.up;

                    rb.linearVelocity = (Vector2.Reflect(rb.linearVelocity, normal) + pushAwayDir * 5f) * 1.2f;
                }
            }
            return;
        }

        if (!isThrown) return;

        if (collision.contactCount > 0)
        {
            ContactPoint2D contact = collision.contacts[0];
            if (contact.normal.y > 0.5f)
            {
                if (!groundSoundPlayed)
                {
                    if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("Bomba cai no cho");
                    groundSoundPlayed = true;
                }
                rb.linearVelocity *= groundSlowdownFactor;
            }
        }

        PlayerMovement hitPlayer = collision.collider.GetComponent<PlayerMovement>() ?? collision.collider.GetComponentInParent<PlayerMovement>();
        if (hitPlayer != null)
        {
            if (hitPlayer.IsDead)
            {
                hitPlayer.Revive();
                PickUp(hitPlayer.transform);
                return;
            }
            PickUp(hitPlayer.transform);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (Time.timeScale == 0f || isRandomizing || isExploded) return;
        if (collision.CompareTag("Projectile") || collision.GetComponent("Projectile") != null) return;

        BossController boss = collision.GetComponent<BossController>() ?? collision.GetComponentInParent<BossController>();
        if (boss != null && boss.IsStaggered)
        {
            Explode(boss);
            return;
        }

        if (!isThrown) return;

        PlayerMovement hitPlayer = collision.GetComponent<PlayerMovement>() ?? collision.GetComponentInParent<PlayerMovement>();
        if (hitPlayer != null && hitPlayer.IsDead)
        {
            hitPlayer.Revive();
            PickUp(hitPlayer.transform);
        }
    }

    public void ForceReturnToPlayer(Transform playerTransform)
    {
        if (playerTransform == null || isExploded) return;

        isRandomizing = false;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        groundSoundPlayed = false;

        currentTimer = bombDuration;
        PlayCountdownSound();

        if (bombEffects != null)
        {
            bombEffects.ResetVisuals();
        }

        PickUp(playerTransform);
        transform.position = playerTransform.position + headOffset;
    }

    public void PickUp(Transform playerTransform)
    {
        if (playerTransform == null) return;

        if (lastThrower != null && playerTransform != lastThrower)
        {
            FindAnyObjectByType<TutorialManager>()?.NotifyBombPassedBetweenPlayers();
        }

        if (lastHolder != null && playerTransform != lastHolder)
        {
            currentTimer = bombDuration;
            PlayCountdownSound();
        }

        if (currentHolder != null)
        {
            PlayerMovement previousPlayer = currentHolder.GetComponent<PlayerMovement>();
            if (previousPlayer != null) previousPlayer.DropBomb();
        }

        isHeld = true;
        isThrown = false;
        currentHolder = playerTransform;
        lastHolder = playerTransform;

        PlayerMovement newPlayer = playerTransform.GetComponent<PlayerMovement>();
        if (newPlayer != null) newPlayer.HoldBomb(this);

        rb.simulated = false;
        col.isTrigger = true;

        if (bombEffects != null)
        {
            bombEffects.ToggleTrail(false);
            bombEffects.TriggerPopUp();
        }
    }

    public void DropByDeadPlayer()
    {
        isHeld = false;
        currentHolder = null;
        rb.simulated = false;
        col.isTrigger = true;

        if (bombEffects != null)
        {
            bombEffects.SetVisualsActive(false);
            bombEffects.ToggleTrail(false);
        }
    }

    public void DropStraightDown(Collider2D deadPlayerCol)
    {
        isHeld = false;
        isThrown = true;
        groundSoundPlayed = false;
        currentHolder = null;

        rb.simulated = true;
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = bombGravityScale;
        rb.linearVelocity = Vector2.zero;
        col.isTrigger = false;

        if (bombEffects != null)
        {
            bombEffects.SetVisualsActive(true);
            bombEffects.ToggleTrail(false);
        }

        if (deadPlayerCol != null)
        {
            StartCoroutine(IgnoreThrowerTemporarily(deadPlayerCol));
        }
    }

    public void DropByDeadPlayerToward(Vector2 throwDirection, float speed)
    {
        isHeld = false;
        isThrown = true;
        groundSoundPlayed = false;
        currentHolder = null;

        transform.position = (Vector2)transform.position + new Vector2(0f, 0.5f);

        if (bombEffects != null)
            bombEffects.SetVisualsActive(true);

        rb.simulated = true;
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = bombGravityScale;
        col.isTrigger = false;

        if (throwDirection == Vector2.zero) throwDirection = Vector2.right;
        rb.linearVelocity = throwDirection.normalized * speed;

        if (bombEffects != null)
            StartCoroutine(bombEffects.EnableTrailAfterDelay(0.1f));
    }

    public void Throw(Vector2 direction, Collider2D throwerCol, float customSpeed)
    {
        if (!isHeld || isRandomizing || isExploded) return;

        Transform holder = currentHolder;
        if (holder != null) lastThrower = holder;

        isHeld = false;
        isThrown = true;
        groundSoundPlayed = false;
        currentHolder = null;

        if (direction == Vector2.zero) direction = Vector2.right;
        Vector2 normalizedDir = direction.normalized;

        float bombRadius = col != null ? Mathf.Max(col.bounds.extents.x, col.bounds.extents.y) : 0.35f;
        Vector2 origin = holder != null ? (Vector2)holder.position : (Vector2)transform.position;
        Vector2 desiredPos = (Vector2)transform.position;

        RaycastHit2D[] hits = Physics2D.RaycastAll(origin, (desiredPos - origin).normalized, (desiredPos - origin).magnitude + bombRadius);
        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null || hit.collider.isTrigger || hit.collider == col || hit.collider == throwerCol) continue;
            if (hit.normal.y < -0.5f)
            {
                desiredPos.y = hit.point.y - bombRadius - 0.05f;
                if (normalizedDir.y > 0f) normalizedDir.y = -normalizedDir.y;
                break;
            }
        }

        transform.position = new Vector3(desiredPos.x, desiredPos.y, transform.position.z);
        Physics2D.SyncTransforms();

        rb.simulated = true;
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = bombGravityScale;
        col.isTrigger = false;

        rb.linearVelocity = normalizedDir * customSpeed;

        if (throwerCol != null)
            StartCoroutine(IgnoreThrowerTemporarily(throwerCol));

        if (bombEffects != null)
            StartCoroutine(bombEffects.EnableTrailAfterDelay(0.5f));
    }

    private IEnumerator IgnoreThrowerTemporarily(Collider2D throwerCol)
    {
        Physics2D.IgnoreCollision(col, throwerCol, true);
        yield return new WaitForSecondsRealtime(0.25f);
        if (throwerCol != null)
            Physics2D.IgnoreCollision(col, throwerCol, false);
    }

    private void Explode(BossController directBoss = null)
    {
        if (isExploded) return;
        isExploded = true;

        PlayExplosionFeedback();

        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, 1.5f);
        bool hitBoss = false;

        if (directBoss != null && directBoss.IsStaggered)
        {
            directBoss.TakeDamage(1);
            FindAnyObjectByType<TutorialManager>()?.NotifyBossHitByBombInStagger();
            hitBoss = true;
        }
        else
        {
            foreach (Collider2D hit in hits)
            {
                BossController boss = hit.GetComponent<BossController>() ?? hit.GetComponentInParent<BossController>();
                if (boss != null && boss.IsStaggered)
                {
                    boss.TakeDamage(1);
                    FindAnyObjectByType<TutorialManager>()?.NotifyBossHitByBombInStagger();
                    hitBoss = true;
                    break;
                }
            }
        }

        if (hitBoss)
        {
            if (currentHolder != null)
            {
                PlayerMovement holder = currentHolder.GetComponent<PlayerMovement>();
                if (holder != null) holder.DropBomb();
            }
            StartCoroutine(RespawnAndShuffleRoutine());
            return;
        }

        if (isHeld && currentHolder != null)
        {
            PlayerMovement holderPlayer = currentHolder.GetComponent<PlayerMovement>();
            if (holderPlayer != null && !holderPlayer.IsDead)
            {
                holderPlayer.TakeDamage(1);
            }
            holderPlayer?.DropBomb();
        }
        else
        {
            PlayerMovement[] players = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
            HashSet<PlayerMovement> damagedPlayers = new HashSet<PlayerMovement>();

            foreach (PlayerMovement player in players)
            {
                if (player == null || player.IsDead) continue;
                if (damagedPlayers.Add(player)) player.TakeDamage(1);
            }
        }

        StartCoroutine(RespawnRoutine());
    }

    private IEnumerator RespawnAndShuffleRoutine()
    {
        isHeld = false;
        isThrown = false;
        currentHolder = null;
        lastThrower = null;
        rb.simulated = false;
        col.isTrigger = true;

        if (bombEffects != null) bombEffects.SetVisualsActive(false);

        yield return new WaitForSecondsRealtime(respawnDelay);
        StartCoroutine(RandomizeTargetRoutine());
    }

    private IEnumerator RespawnRoutine()
    {
        isHeld = false;
        isThrown = false;
        currentHolder = null;
        lastThrower = null;
        rb.simulated = false;
        col.isTrigger = true;

        if (bombEffects != null) bombEffects.SetVisualsActive(false);

        yield return new WaitForSecondsRealtime(respawnDelay);
        StartCoroutine(RandomizeTargetRoutine());
    }
}