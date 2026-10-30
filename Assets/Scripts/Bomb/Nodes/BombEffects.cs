using System.Collections;
using UnityEngine;

public class BombEffects : MonoBehaviour
{
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private GameObject bombLightObject;
    [SerializeField] private Color startColor = Color.green;
    [SerializeField] private Color middleColor = Color.yellow;
    [SerializeField] private Color endColor = Color.red;
    [SerializeField] private int bombSortingOrder = 10;

    private BombCore bombCore;
    private TrailRenderer bombTrail;
    private Coroutine popUpCoroutine;

    private void Awake()
    {
        bombCore = GetComponent<BombCore>();
        bombTrail = GetComponentInChildren<TrailRenderer>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        if (bombLightObject == null && transform.childCount > 0)
        {
            Transform lightChild = transform.GetChild(0);
            if (lightChild != null) bombLightObject = lightChild.gameObject;
        }

        if (spriteRenderer != null)
            spriteRenderer.sortingOrder = bombSortingOrder;
    }

    public void SetVisualsActive(bool active)
    {
        if (spriteRenderer != null)
            spriteRenderer.enabled = active;

        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (bombTrail != null && child == bombTrail.transform)
                continue;

            child.gameObject.SetActive(active);
        }
    }

    public void ResetVisuals()
    {
        SetVisualsActive(true);
        if (spriteRenderer != null)
            spriteRenderer.color = startColor;

        ToggleTrail(false);
    }

    public void UpdateVisuals(float timeRatio)
    {
        float currentPeriod = Mathf.Lerp(0.2f, 1.0f, timeRatio);
        float speed = 1f / currentPeriod;
        float scaleAmount = Mathf.Sin(Time.time * (speed * Mathf.PI * 2f)) * 0.15f + 1f;

        if (popUpCoroutine == null)
            transform.localScale = Vector3.one * scaleAmount;

        Color targetFlashColor;
        if (timeRatio > 0.5f)
        {
            float t = (timeRatio - 0.5f) * 2f;
            targetFlashColor = Color.Lerp(middleColor, startColor, t);
        }
        else
        {
            float t = timeRatio * 2f;
            targetFlashColor = Color.Lerp(endColor, middleColor, t);
        }

        if (spriteRenderer != null)
        {
            spriteRenderer.color = targetFlashColor;
        }
    }

    public void TriggerPopUp()
    {
        if (popUpCoroutine != null)
            StopCoroutine(popUpCoroutine);

        popUpCoroutine = StartCoroutine(AnimatePopUp());
    }

    private IEnumerator AnimatePopUp()
    {
        float duration = 0.18f;
        float elapsed = 0f;

        Vector3 startScale = Vector3.one * 0.7f;
        Vector3 maxScale = Vector3.one * 1.35f;

        while (elapsed < duration)
        {
            while (Time.timeScale == 0f) yield return null;

            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / duration;
            transform.localScale = Vector3.Lerp(startScale, maxScale, Mathf.Sin(t * Mathf.PI));

            yield return null;
        }

        transform.localScale = Vector3.one;
        popUpCoroutine = null;
    }

    public IEnumerator EnableTrailAfterDelay(float delay)
    {
        ToggleTrail(false);
        yield return new WaitForSecondsRealtime(delay);
        ToggleTrail(true);
    }

    public void ToggleTrail(bool active)
    {
        if (bombTrail != null)
        {
            if (active)
            {
                bombTrail.Clear();
                bombTrail.enabled = true;
            }
            else
            {
                bombTrail.enabled = false;
            }
        }
    }
}