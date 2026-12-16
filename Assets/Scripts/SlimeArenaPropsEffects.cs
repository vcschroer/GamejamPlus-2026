using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SlimeArenaPropsEffects : MonoBehaviour
{
    public static SlimeArenaPropsEffects Instance { get; private set; }

    [Header("Configuração de Cadeiras e Mesas")]
    [SerializeField] private List<Transform> chairsAndTables = new List<Transform>();
    [SerializeField] private float furnitureHopHeight = 0.22f;
    [SerializeField] private float furnitureHopDuration = 0.28f;
    [SerializeField] private float furnitureShakeIntensity = 0.05f;
    [SerializeField] private float furnitureTiltAngle = 4f;

    [Header("Configuração dos Quadros na Parede")]
    [SerializeField] private List<Transform> wallFrames = new List<Transform>();
    [SerializeField] private float frameShakeDuration = 0.35f;
    [SerializeField] private float frameShakeIntensity = 0.03f;
    [SerializeField] private float frameTiltAngle = 3.5f;

    private readonly Dictionary<Transform, Vector3> initialPositions = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Transform, Quaternion> initialRotations = new Dictionary<Transform, Quaternion>();
    private Coroutine activeImpactCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        CacheInitialTransforms(chairsAndTables);
        CacheInitialTransforms(wallFrames);
    }

    private void CacheInitialTransforms(List<Transform> targets)
    {
        if (targets == null) return;
        for (int i = 0; i < targets.Count; i++)
        {
            Transform t = targets[i];
            if (t == null) continue;
            if (!initialPositions.ContainsKey(t)) initialPositions[t] = t.localPosition;
            if (!initialRotations.ContainsKey(t)) initialRotations[t] = t.localRotation;
        }
    }

    public void TriggerHeavySlimeImpact(float intensityMultiplier = 1f)
    {
        if (activeImpactCoroutine != null)
        {
            StopCoroutine(activeImpactCoroutine);
            ResetAllTransforms();
        }
        activeImpactCoroutine = StartCoroutine(ImpactRoutine(Mathf.Max(0.1f, intensityMultiplier)));
    }

    private void ResetAllTransforms()
    {
        foreach (KeyValuePair<Transform, Vector3> kvp in initialPositions)
        {
            if (kvp.Key != null) kvp.Key.localPosition = kvp.Value;
        }
        foreach (KeyValuePair<Transform, Quaternion> kvp in initialRotations)
        {
            if (kvp.Key != null) kvp.Key.localRotation = kvp.Value;
        }
    }

    private IEnumerator ImpactRoutine(float multiplier)
    {
        CacheInitialTransforms(chairsAndTables);
        CacheInitialTransforms(wallFrames);

        float maxDuration = Mathf.Max(furnitureHopDuration, frameShakeDuration);
        float elapsed = 0f;

        Dictionary<Transform, float> randomDirections = new Dictionary<Transform, float>();
        for (int i = 0; i < chairsAndTables.Count; i++)
        {
            Transform t = chairsAndTables[i];
            if (t != null && !randomDirections.ContainsKey(t))
                randomDirections[t] = Random.value > 0.5f ? 1f : -1f;
        }
        for (int i = 0; i < wallFrames.Count; i++)
        {
            Transform t = wallFrames[i];
            if (t != null && !randomDirections.ContainsKey(t))
                randomDirections[t] = Random.value > 0.5f ? 1f : -1f;
        }

        while (elapsed < maxDuration)
        {
            elapsed += Time.deltaTime;

            for (int i = 0; i < chairsAndTables.Count; i++)
            {
                Transform item = chairsAndTables[i];
                if (item == null) continue;

                Vector3 basePos = initialPositions[item];
                Quaternion baseRot = initialRotations[item];

                if (elapsed < furnitureHopDuration)
                {
                    float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, furnitureHopDuration));
                    float damping = 1f - t;
                    float hopY = Mathf.Sin(t * Mathf.PI) * furnitureHopHeight * multiplier;
                    float shakeX = Mathf.Sin(elapsed * 65f + i) * furnitureShakeIntensity * damping * multiplier;
                    float tiltZ = Mathf.Sin(t * Mathf.PI * 2f) * furnitureTiltAngle * randomDirections[item] * damping * multiplier;

                    item.localPosition = basePos + new Vector3(shakeX, hopY, 0f);
                    item.localRotation = baseRot * Quaternion.Euler(0f, 0f, tiltZ);
                }
                else
                {
                    item.localPosition = basePos;
                    item.localRotation = baseRot;
                }
            }

            for (int i = 0; i < wallFrames.Count; i++)
            {
                Transform frame = wallFrames[i];
                if (frame == null) continue;

                Vector3 basePos = initialPositions[frame];
                Quaternion baseRot = initialRotations[frame];

                if (elapsed < frameShakeDuration)
                {
                    float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, frameShakeDuration));
                    float damping = 1f - t;
                    float shakeX = Mathf.Sin(elapsed * 75f + i * 1.7f) * frameShakeIntensity * damping * multiplier;
                    float shakeY = Mathf.Cos(elapsed * 60f + i) * (frameShakeIntensity * 0.5f) * damping * multiplier;
                    float tiltZ = Mathf.Sin(elapsed * 45f) * frameTiltAngle * randomDirections[frame] * damping * multiplier;

                    frame.localPosition = basePos + new Vector3(shakeX, shakeY, 0f);
                    frame.localRotation = baseRot * Quaternion.Euler(0f, 0f, tiltZ);
                }
                else
                {
                    frame.localPosition = basePos;
                    frame.localRotation = baseRot;
                }
            }

            yield return null;
        }

        ResetAllTransforms();
        activeImpactCoroutine = null;
    }
}