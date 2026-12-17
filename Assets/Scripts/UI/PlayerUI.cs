using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class PlayerUI : MonoBehaviour
{
    public static PlayerUI Instance { get; private set; }

    [Header("Prefabs dos Corações")]
    [SerializeField] private GameObject p1HeartPrefab;
    [SerializeField] private GameObject p2HeartPrefab;

    [Header("Pontos/Containers de Spawn")]
    [SerializeField] private RectTransform p1Container;
    [SerializeField] private RectTransform p2Container;
    [SerializeField] private float iconSpacing = 2f;

    [Header("Cores (Opcional - deixe branco se o prefab já tiver cor)")]
    [SerializeField] private bool overridePrefabColor = false;
    [SerializeField] private Color p1Color = Color.white;
    [SerializeField] private Color p2Color = Color.white;

    [Header("Configuração da Animação Wave")]
    [SerializeField] private float waveSpeed = 4f;
    [SerializeField] private float waveHeight = 0.15f;
    [SerializeField] private float waveFrequency = 0.5f;

    private List<Image> p1LifeIcons = new List<Image>();
    private List<Image> p2LifeIcons = new List<Image>();
    private List<Vector3> p1BasePositions = new List<Vector3>();
    private List<Vector3> p2BasePositions = new List<Vector3>();
    private List<Vector3> p1BaseScales = new List<Vector3>();
    private List<Vector3> p2BaseScales = new List<Vector3>();

    private Dictionary<Transform, Coroutine> activeScaleCoroutines = new Dictionary<Transform, Coroutine>();

    private bool p1SpawnPopUpPlayed = false;
    private bool p2SpawnPopUpPlayed = false;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Update()
    {
        ApplyWaveAnimation();
    }

    public void UpdateHealth(PlayerCore.PlayerID playerID, int currentHealth, int maxHealth)
    {
        if (playerID == PlayerCore.PlayerID.Player1)
        {
            EnsureIconCount(p1LifeIcons, p1BasePositions, p1BaseScales, p1HeartPrefab, p1Container, maxHealth, expandLeft: true, p1Color);

            if (!p1SpawnPopUpPlayed)
            {
                p1SpawnPopUpPlayed = true;
                SetActiveImmediate(p1LifeIcons, p1BaseScales, currentHealth);
                StartCoroutine(SpawnPopUpSequence(p1LifeIcons, p1BaseScales, currentHealth));
            }
            else
            {
                ApplyHealthVisuals(p1LifeIcons, p1BaseScales, currentHealth);
            }
        }
        else if (playerID == PlayerCore.PlayerID.Player2)
        {
            EnsureIconCount(p2LifeIcons, p2BasePositions, p2BaseScales, p2HeartPrefab, p2Container, maxHealth, expandLeft: false, p2Color);

            if (!p2SpawnPopUpPlayed)
            {
                p2SpawnPopUpPlayed = true;
                SetActiveImmediate(p2LifeIcons, p2BaseScales, currentHealth);
                StartCoroutine(SpawnPopUpSequence(p2LifeIcons, p2BaseScales, currentHealth));
            }
            else
            {
                ApplyHealthVisuals(p2LifeIcons, p2BaseScales, currentHealth);
            }
        }
    }

    private void EnsureIconCount(
            List<Image> list,
            List<Vector3> basePositions,
            List<Vector3> baseScales,
            GameObject prefab,
            RectTransform container,
            int neededCount,
            bool expandLeft,
            Color tintColor)
    {
        if (prefab == null || container == null) return;

        float anchorX = expandLeft ? 1f : 0f;
        float dir = expandLeft ? -1f : 1f;

        while (list.Count < neededCount)
        {
            int index = list.Count;
            GameObject obj = Instantiate(prefab, container, false);
            RectTransform rt = obj.GetComponent<RectTransform>();

            rt.anchorMin = new Vector2(anchorX, 0.5f);
            rt.anchorMax = new Vector2(anchorX, 0.5f);
            rt.pivot = new Vector2(anchorX, 0.5f);
            rt.localPosition = Vector3.zero;

            float offset = index * iconSpacing * dir;
            rt.anchoredPosition = new Vector2(offset, 0f);

            Image img = obj.GetComponent<Image>();
            if (img == null) img = obj.GetComponentInChildren<Image>();
            if (img != null)
            {
                if (overridePrefabColor) img.color = tintColor;
                if (img.rectTransform != rt)
                {
                    img.rectTransform.localPosition = Vector3.zero;
                    img.rectTransform.anchoredPosition = Vector2.zero;
                }
            }

            Vector3 originalScale = rt.localScale;
            if (originalScale == Vector3.zero) originalScale = Vector3.one;

            obj.SetActive(true);
            list.Add(img);
            basePositions.Add(rt.anchoredPosition);
            baseScales.Add(originalScale);
        }
    }

    private void SetActiveImmediate(List<Image> icons, List<Vector3> baseScales, int currentHealth)
    {
        for (int i = 0; i < icons.Count; i++)
        {
            if (icons[i] == null) continue;
            bool shouldBeActive = i < currentHealth;
            icons[i].gameObject.SetActive(shouldBeActive);
            icons[i].transform.localScale = shouldBeActive ? baseScales[i] : Vector3.zero;
        }
    }

    private IEnumerator SpawnPopUpSequence(List<Image> icons, List<Vector3> baseScales, int currentHealth)
    {
        if (icons == null || icons.Count == 0) yield break;

        for (int i = 0; i < icons.Count; i++)
        {
            if (icons[i] == null || i >= currentHealth) continue;

            icons[i].gameObject.SetActive(true);
            StartScaleAnimation(icons[i].transform, PopUpInAnimation(icons[i].transform, baseScales[i]));
            yield return new WaitForSeconds(0.08f);
        }
    }

    private void ApplyHealthVisuals(List<Image> icons, List<Vector3> baseScales, int currentHealth)
    {
        for (int i = 0; i < icons.Count; i++)
        {
            if (icons[i] == null) continue;

            bool shouldBeActive = i < currentHealth;

            if (shouldBeActive && !icons[i].gameObject.activeSelf)
            {
                icons[i].gameObject.SetActive(true);
                StartScaleAnimation(icons[i].transform, PopUpInAnimation(icons[i].transform, baseScales[i]));
            }
            else if (!shouldBeActive && icons[i].gameObject.activeSelf)
            {
                StartScaleAnimation(icons[i].transform, PopUpOutAnimation(icons[i].gameObject, baseScales[i]));
            }
        }
    }

    private void StartScaleAnimation(Transform target, IEnumerator routine)
    {
        if (activeScaleCoroutines.TryGetValue(target, out Coroutine running) && running != null)
        {
            StopCoroutine(running);
        }

        activeScaleCoroutines[target] = StartCoroutine(routine);
    }

    private void ApplyWaveAnimation()
    {
        AnimateListWave(p1LifeIcons, p1BasePositions, p1BaseScales);
        AnimateListWave(p2LifeIcons, p2BasePositions, p2BaseScales);
    }

    private void AnimateListWave(List<Image> icons, List<Vector3> basePositions, List<Vector3> baseScales)
    {
        for (int i = 0; i < icons.Count; i++)
        {
            if (icons[i] != null && icons[i].gameObject.activeSelf && icons[i].transform.localScale.x > baseScales[i].x * 0.9f)
            {
                float waveOffset = Mathf.Sin((Time.time * waveSpeed) + (i * waveFrequency)) * waveHeight;
                Vector2 pos = basePositions[i];
                pos.y += waveOffset;
                icons[i].rectTransform.anchoredPosition = pos;
            }
        }
    }

    private IEnumerator PopUpInAnimation(Transform targetTransform, Vector3 baseScale)
    {
        float duration = 0.2f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float scaleMult = Mathf.Lerp(0f, 1.25f, Mathf.Sin(t * Mathf.PI * 0.5f));
            targetTransform.localScale = baseScale * scaleMult;
            yield return null;
        }

        targetTransform.localScale = baseScale;
        activeScaleCoroutines[targetTransform] = null;
    }

    private IEnumerator PopUpOutAnimation(GameObject targetObj, Vector3 baseScale)
    {
        float duration = 0.2f;
        float elapsed = 0f;
        Transform targetTransform = targetObj.transform;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float scaleMult = Mathf.Lerp(1f, 1.4f, Mathf.Sin(t * Mathf.PI));
            targetTransform.localScale = baseScale * (1f - t) * scaleMult;
            yield return null;
        }

        targetTransform.localScale = baseScale;
        targetObj.SetActive(false);
        activeScaleCoroutines[targetTransform] = null;
    }
}