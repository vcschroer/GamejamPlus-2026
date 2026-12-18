using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BossCore))]
public class BossFlightMovement : MonoBehaviour, IBossMovement
{
    private BossCore core;

    [Header("Introdução / Início do Jogo")]
    [SerializeField] private float introDelay = 2f;
    [SerializeField] private Vector2 startIntroPosition = new Vector2(0f, 10f);
    [SerializeField] private Vector2 endIntroPosition = new Vector2(0f, 5f);
    [SerializeField] private float introMoveDuration = 1.5f;
    [SerializeField] private float introScreamDuration = 1.5f;
    [SerializeField] private float introShakeDuration = 0.4f;
    [SerializeField] private float introShakeIntensity = 0.2f;

    [Header("Narração")]
    [SerializeField] private string introNarrationId = "Intro";

    [Header("Áudio")]
    [SerializeField, Min(1)] private int audioVolumeLayers = 2;

    [Header("Movimentação & Área de Voo")]
    [SerializeField] private Collider2D flightAreaCollider;
    [SerializeField] private float minFlySpeed = 3f;
    [SerializeField] private float maxFlySpeed = 8f;
    [SerializeField] private float waypointReachDistance = 0.8f;

    [Header("Cooldown de Movimento")]
    [SerializeField] private float maxMoveCooldown = 2f;
    [SerializeField] private float minMoveCooldown = 0.4f;
    private float moveCooldownTimer;

    [Header("Efeito Visual de Flutuação")]
    [SerializeField] private float hoverFrequency = 2f;
    [SerializeField] private float hoverAmountX = 0.25f;
    [SerializeField] private float hoverAmountY = 0.4f;

    [Header("Comportamento de Perseguição")]
    [Range(0f, 1f)]
    [SerializeField] private float chasePlayerChance = 0.5f;

    private Vector2 currentBaseTarget;
    private float hoverTimer;
    private Coroutine introRoutineInstance;

    public Collider2D FlightAreaCollider => flightAreaCollider;

    private void Awake()
    {
        core = GetComponent<BossCore>();
    }

    private void PlayBossSound(string soundName)
    {
        if (SoundManager.Instance == null || string.IsNullOrEmpty(soundName)) return;
        int layers = Mathf.Max(1, audioVolumeLayers);
        for (int i = 0; i < layers; i++)
        {
            SoundManager.Instance.PlaySound(soundName);
        }
    }

    private void OnEnable()
    {
        core.IsIntroFinished = false;
        transform.position = startIntroPosition;
        if (introRoutineInstance != null) StopCoroutine(introRoutineInstance);
        introRoutineInstance = StartCoroutine(BossIntroRoutine());
    }

    private int GetRequiredPlayersCount()
    {
        CoopLobbyManager lobby = FindFirstObjectByType<CoopLobbyManager>();
        return (lobby != null && lobby.AllowSinglePlayerTest) ? 1 : 2;
    }

    private IEnumerator BossIntroRoutine()
    {
        if (core.Animator != null) core.Animator.SetBool("IsIntro", true);

        while (FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None).Length < GetRequiredPlayersCount())
        {
            yield return null;
        }

        yield return new WaitForSeconds(introDelay);

        float elapsed = 0f;
        while (elapsed < introMoveDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / introMoveDuration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            transform.position = Vector2.Lerp(startIntroPosition, endIntroPosition, smoothT);
            yield return null;
        }
        transform.position = endIntroPosition;

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsIntro", false);
            core.Animator.SetBool("IsRangedAttacking", true);
        }

        PlayBossSound("boss morte");
        if (GameEffectsManager.Instance != null) GameEffectsManager.Instance.TriggerCameraShake(introShakeDuration, introShakeIntensity);
        if (core.BossEffects != null) core.BossEffects.TriggerImpact();

        Vector3 originalPos = transform.position;
        float shakeElapsed = 0f;
        while (shakeElapsed < introShakeDuration)
        {
            shakeElapsed += Time.deltaTime;
            Vector2 shakeOffset = Random.insideUnitCircle * introShakeIntensity;
            transform.position = (Vector2)originalPos + shakeOffset;
            yield return null;
        }
        transform.position = originalPos;

        yield return new WaitForSeconds(introScreamDuration - introShakeDuration);

        if (core.Animator != null)
        {
            core.Animator.SetBool("IsRangedAttacking", false);
            core.Animator.SetBool("IsIdle", true);
        }

        core.IsIntroFinished = true;

        if (!string.IsNullOrEmpty(introNarrationId))
        {
            NarrationManager.Instance?.PlayNarration(introNarrationId);
        }

        if (flightAreaCollider != null) ChooseNextFlightTarget();

        GetComponent<BossCombat>()?.StartBehaviorLoop();
    }

    public void InitializeMovement() { }

    public void UpdateMovement()
    {
        if (!core.IsIntroFinished) return;

        hoverTimer += Time.fixedDeltaTime;

        if (core.IsStaggered) return;

        if (!core.IsActing)
        {
            if (core.Animator != null) core.Animator.SetBool("IsIdle", true);
            FlyInArea();
        }
        else
        {
            if (core.Animator != null) core.Animator.SetBool("IsIdle", false);
            ApplyHoverOnly();
        }
    }

    private void FlyInArea()
    {
        if (flightAreaCollider == null || core.Rb == null) return;

        Bounds bounds = flightAreaCollider.bounds;
        float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        float rageFactor = 1f - healthRatio;

        float currentSpeed = Mathf.Lerp(minFlySpeed, maxFlySpeed, rageFactor);
        float currentHoverFreq = Mathf.Lerp(1f, 1.8f, rageFactor);

        Vector2 hoverOffset = GetCurrentHoverOffset(currentHoverFreq, 1f);
        Vector2 targetWithHover = currentBaseTarget + hoverOffset;

        targetWithHover.x = Mathf.Clamp(targetWithHover.x, bounds.min.x, bounds.max.x);
        targetWithHover.y = Mathf.Clamp(targetWithHover.y, bounds.min.y, bounds.max.y);

        Vector2 smoothPos = Vector2.Lerp(core.Rb.position, targetWithHover, currentSpeed * Time.fixedDeltaTime * 2.5f);
        core.Rb.MovePosition(smoothPos);

        Transform nearestPlayer = GetNearestPlayerTransform();
        if (core.SpriteRenderer != null && nearestPlayer != null)
        {
            core.SpriteRenderer.flipX = nearestPlayer.position.x < transform.position.x;
        }

        moveCooldownTimer -= Time.fixedDeltaTime;
        if (Vector2.Distance(core.Rb.position, currentBaseTarget) < waypointReachDistance && moveCooldownTimer <= 0f)
        {
            ChooseNextFlightTarget();
            moveCooldownTimer = Mathf.Lerp(maxMoveCooldown, minMoveCooldown, rageFactor);
        }
    }

    private void ApplyHoverOnly()
    {
        if (core.Rb == null) return;
        Vector2 hoverOffset = GetCurrentHoverOffset(1f, 0.5f);
        Vector2 smoothPos = Vector2.Lerp(core.Rb.position, core.Rb.position + hoverOffset, Time.fixedDeltaTime * 2f);
        core.Rb.MovePosition(smoothPos);
    }

    private Vector2 GetCurrentHoverOffset(float freqMultiplier = 1f, float amountMultiplier = 1f)
    {
        float freq = hoverFrequency * freqMultiplier;
        float offsetX = Mathf.Sin(hoverTimer * freq * 0.8f) * hoverAmountX * amountMultiplier;
        float offsetY = Mathf.Cos(hoverTimer * freq) * hoverAmountY * amountMultiplier;
        return new Vector2(offsetX, offsetY);
    }

    public void ChooseNextFlightTarget()
    {
        if (flightAreaCollider == null) return;

        Bounds bounds = flightAreaCollider.bounds;
        List<PlayerMovement> alivePlayers = GetAlivePlayersList();

        float healthRatio = (float)core.CurrentHealth / Mathf.Max(1, core.MaxHealth);
        float adjustedChaseChance = Mathf.Lerp(chasePlayerChance * 1.5f, chasePlayerChance, healthRatio);

        bool shouldChasePlayer = alivePlayers.Count > 0 && Random.value < adjustedChaseChance;

        if (shouldChasePlayer)
        {
            PlayerMovement targetPlayer = GetNearestPlayer();
            if (targetPlayer == null) targetPlayer = alivePlayers[Random.Range(0, alivePlayers.Count)];

            Vector2 playerPos = targetPlayer.transform.position;
            Vector2 desiredPos = playerPos + new Vector2(Random.Range(-2f, 2f), Random.Range(1.5f, 3.5f));

            currentBaseTarget = new Vector2(
                Mathf.Clamp(desiredPos.x, bounds.min.x, bounds.max.x),
                Mathf.Clamp(desiredPos.y, bounds.min.y, bounds.max.y));
        }
        else
        {
            currentBaseTarget = new Vector2(
                Random.Range(bounds.min.x, bounds.max.x),
                Random.Range(bounds.min.y, bounds.max.y));
        }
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