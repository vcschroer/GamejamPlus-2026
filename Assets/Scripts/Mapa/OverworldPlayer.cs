using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using System.Collections;

[RequireComponent(typeof(RectTransform))]
public class OverworldPlayer : MonoBehaviour
{
    [Header("Configuração de Movimento")]
    public float moveSpeed = 800f;

    [Header("Offset Aleatório ao Redor da Casa")]
    public float minRadius = 40f;
    public float maxRadius = 70f;

    private RectTransform rectTransform;
    private GameObject lastSelectedObject;
    private Coroutine moveRoutine;
    private bool isMovementLocked = false;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
    }

    private void Start()
    {
        GameObject initialSelected = EventSystem.current.currentSelectedGameObject;
        if (initialSelected != null)
        {
            RectTransform targetRect = initialSelected.GetComponent<RectTransform>();
            if (targetRect != null)
            {
                Vector2 randomOffset = Random.insideUnitCircle.normalized * Random.Range(minRadius, maxRadius);
                rectTransform.anchoredPosition = targetRect.anchoredPosition + randomOffset;
            }
        }
        lastSelectedObject = initialSelected;
    }

    public void SetMovementLocked(bool locked)
    {
        isMovementLocked = locked;
    }

    private void Update()
    {
        if (isMovementLocked) return;
        if (CardDraftUIController.Instance != null && CardDraftUIController.Instance.IsDraftOpen) return;

        GameObject currentSelected = EventSystem.current.currentSelectedGameObject;

        if (currentSelected != null && currentSelected != lastSelectedObject)
        {
            lastSelectedObject = currentSelected;
            RectTransform targetRect = currentSelected.GetComponent<RectTransform>();

            if (targetRect != null)
            {
                MoveToTarget(targetRect);
            }
        }

        if (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame))
        {
            if (currentSelected != null)
            {
                Button btn = currentSelected.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.Invoke();
                }
            }
        }
    }

    public void MoveToTarget(RectTransform targetRect)
    {
        if (isMovementLocked) return;
        if (CardDraftUIController.Instance != null && CardDraftUIController.Instance.IsDraftOpen) return;

        lastSelectedObject = targetRect.gameObject;

        Vector2 randomDirection = Random.insideUnitCircle.normalized;
        float randomDist = Random.Range(minRadius, maxRadius);
        Vector2 finalTargetPos = targetRect.anchoredPosition + (randomDirection * randomDist);

        if (moveRoutine != null) StopCoroutine(moveRoutine);
        moveRoutine = StartCoroutine(MoveToPositionInArc(rectTransform.anchoredPosition, finalTargetPos));
    }

    private IEnumerator MoveToPositionInArc(Vector2 startPos, Vector2 targetPos)
    {
        float elapsed = 0f;
        float distance = Vector2.Distance(startPos, targetPos);
        float duration = distance / Mathf.Max(1f, moveSpeed);

        Vector2 midPoint = (startPos + targetPos) * 0.5f;
        Vector2 perpendicular = new Vector2(-(targetPos.y - startPos.y), targetPos.x - startPos.x).normalized;
        float curveOffset = Random.Range(-60f, 60f);
        Vector2 controlPoint = midPoint + (perpendicular * curveOffset);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            Vector2 curvedPos = (1f - t) * (1f - t) * startPos + 2f * (1f - t) * t * controlPoint + t * t * targetPos;

            rectTransform.anchoredPosition = curvedPos;
            yield return null;
        }

        rectTransform.anchoredPosition = targetPos;
    }
}