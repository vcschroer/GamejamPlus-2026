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
    [SerializeField] private float inputDeadzone = 0.5f;
    [SerializeField] private float navigationCooldown = 0.22f;

    [Header("Offset Aleatório ao Redor da Casa")]
    public float minRadius = 40f;
    public float maxRadius = 70f;

    [Header("Casa Inicial")]
    [SerializeField] private RectTransform defaultStartNode;

    private RectTransform rectTransform;
    private GameObject lastSelectedObject;
    private Coroutine moveRoutine;
    private bool isMovementLocked = false;
    private float nextMoveInputTime = 0f;
    private MapButtonHover[] allNodes;
    private float nextBlockLogTime = 0f;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
    }

    private IEnumerator Start()
    {
        yield return null;

        allNodes = FindObjectsByType<MapButtonHover>(FindObjectsSortMode.None);
        Debug.Log($"[OverworldPlayer] Start | Nodes encontrados: {allNodes.Length} | Gamepad.current: {(Gamepad.current != null ? Gamepad.current.displayName : "NULL")} | Gamepads conectados: {Gamepad.all.Count}");

        GameObject initialSelected = null;

        if (GameManager.Instance != null && GameManager.Instance.currentSave != null && !string.IsNullOrEmpty(GameManager.Instance.currentSave.currentNodeId))
        {
            string savedNodeId = GameManager.Instance.currentSave.currentNodeId;
            Debug.Log($"[OverworldPlayer] Tentando spawnar no NodeId salvo: '{savedNodeId}'");
            foreach (MapButtonHover node in allNodes)
            {
                if (node != null && node.NodeId == savedNodeId)
                {
                    initialSelected = node.gameObject;
                    break;
                }
            }
        }

        if (initialSelected == null && defaultStartNode != null)
        {
            Debug.Log($"[OverworldPlayer] Usando defaultStartNode: {defaultStartNode.name}");
            initialSelected = defaultStartNode.gameObject;
        }

        if (initialSelected == null && allNodes.Length > 0 && allNodes[0] != null)
        {
            Debug.Log($"[OverworldPlayer] Usando primeiro node encontrado: {allNodes[0].name}");
            initialSelected = allNodes[0].gameObject;
        }

        if (initialSelected != null)
        {
            RectTransform targetRect = initialSelected.GetComponent<RectTransform>();
            if (targetRect != null)
            {
                Vector3 localTarget = GetTargetLocalPosition(targetRect);
                Vector3 randomOffset = (Vector3)(Random.insideUnitCircle.normalized * Random.Range(minRadius, maxRadius));
                Vector3 finalPos = localTarget + randomOffset;
                finalPos.z = rectTransform.localPosition.z;
                rectTransform.localPosition = finalPos;
                Debug.Log($"[OverworldPlayer] Spawnou em '{initialSelected.name}' | localPos: {finalPos}");
            }

            lastSelectedObject = initialSelected;

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(initialSelected);
            }
        }
        else
        {
            Debug.LogError("[OverworldPlayer] Nenhum node inicial encontrado!");
        }
    }

    private Vector3 GetTargetLocalPosition(RectTransform targetRect)
    {
        Transform parent = rectTransform.parent;
        if (parent != null)
        {
            return parent.InverseTransformPoint(targetRect.position);
        }
        return targetRect.localPosition;
    }

    public void SetMovementLocked(bool locked)
    {
        isMovementLocked = locked;
        Debug.Log($"[OverworldPlayer] SetMovementLocked({locked}) chamado por:\n{System.Environment.StackTrace}");
    }

    private void Update()
    {
        if (isMovementLocked)
        {
            if (Time.unscaledTime >= nextBlockLogTime)
            {
                Debug.LogWarning("[OverworldPlayer] Update bloqueado: isMovementLocked == true");
                nextBlockLogTime = Time.unscaledTime + 1f;
            }
            return;
        }

        if (CardDraftUIController.Instance != null && CardDraftUIController.Instance.IsDraftOpen)
        {
            if (Time.unscaledTime >= nextBlockLogTime)
            {
                Debug.LogWarning("[OverworldPlayer] Update bloqueado: CardDraftUIController.Instance.IsDraftOpen == true");
                nextBlockLogTime = Time.unscaledTime + 1f;
            }
            return;
        }

        HandleDirectNavigationInput();

        GameObject currentSelected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;

        if (currentSelected != null && currentSelected != lastSelectedObject)
        {
            Debug.Log($"[OverworldPlayer] EventSystem mudou selecao para: {currentSelected.name}");
            RectTransform targetRect = currentSelected.GetComponent<RectTransform>();
            if (targetRect != null)
            {
                MoveToTarget(targetRect);
            }
        }

        bool submitPressed = false;
        if (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame))
        {
            submitPressed = true;
        }
        if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame)
        {
            submitPressed = true;
        }

        if (submitPressed && lastSelectedObject != null)
        {
            Debug.Log($"[OverworldPlayer] Submit pressionado em: {lastSelectedObject.name}");
            MapButtonHover hover = lastSelectedObject.GetComponent<MapButtonHover>();
            if (hover != null)
            {
                hover.EnterHouse();
            }
            else
            {
                Button btn = lastSelectedObject.GetComponent<Button>();
                if (btn != null) btn.onClick.Invoke();
            }
        }
    }

    private void HandleDirectNavigationInput()
    {
        if (Time.unscaledTime < nextMoveInputTime) return;

        Vector2 dir = Vector2.zero;

        if (Gamepad.current != null)
        {
            Vector2 stick = Gamepad.current.leftStick.ReadValue();
            Vector2 dpad = Gamepad.current.dpad.ReadValue();
            if (dpad.sqrMagnitude > 0.1f) dir = dpad;
            else if (stick.sqrMagnitude > inputDeadzone * inputDeadzone) dir = stick;
        }

        if (dir == Vector2.zero && Keyboard.current != null)
        {
            if (Keyboard.current.rightArrowKey.isPressed || Keyboard.current.dKey.isPressed) dir.x += 1f;
            if (Keyboard.current.leftArrowKey.isPressed || Keyboard.current.aKey.isPressed) dir.x -= 1f;
            if (Keyboard.current.upArrowKey.isPressed || Keyboard.current.wKey.isPressed) dir.y += 1f;
            if (Keyboard.current.downArrowKey.isPressed || Keyboard.current.sKey.isPressed) dir.y -= 1f;
        }

        if (dir.sqrMagnitude < inputDeadzone * inputDeadzone) return;

        dir.Normalize();
        Debug.Log($"[OverworldPlayer] Input de direcao detectado: {dir}");

        if (allNodes == null || allNodes.Length == 0)
        {
            allNodes = FindObjectsByType<MapButtonHover>(FindObjectsSortMode.None);
        }

        if (lastSelectedObject == null)
        {
            Debug.LogWarning("[OverworldPlayer] lastSelectedObject e NULL!");
            return;
        }

        RectTransform currentRect = lastSelectedObject.GetComponent<RectTransform>();
        if (currentRect == null) return;

        Vector2 currentPos = GetTargetLocalPosition(currentRect);
        MapButtonHover bestNode = null;
        float bestScore = float.MaxValue;

        foreach (MapButtonHover node in allNodes)
        {
            if (node == null || !node.gameObject.activeInHierarchy || node.gameObject == lastSelectedObject) continue;

            RectTransform nodeRect = node.GetComponent<RectTransform>();
            if (nodeRect == null) continue;

            Vector2 nodePos = GetTargetLocalPosition(nodeRect);
            Vector2 toNode = nodePos - currentPos;
            float dist = toNode.magnitude;
            if (dist < 0.01f) continue;

            float dot = Vector2.Dot(dir, toNode / dist);
            if (dot < 0.3f) continue;

            float score = dist / dot;
            if (score < bestScore)
            {
                bestScore = score;
                bestNode = node;
            }
        }

        if (bestNode != null)
        {
            Debug.Log($"[OverworldPlayer] Indo para '{bestNode.name}' (score: {bestScore:F1})");
            nextMoveInputTime = Time.unscaledTime + navigationCooldown;
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(bestNode.gameObject);
            }
            MoveToTarget(bestNode.GetComponent<RectTransform>());
        }
        else
        {
            Debug.LogWarning($"[OverworldPlayer] Nenhum node encontrado na direcao {dir} a partir de '{lastSelectedObject.name}'");
        }
    }

    public void MoveToTarget(RectTransform targetRect)
    {
        if (isMovementLocked || targetRect == null) return;
        if (CardDraftUIController.Instance != null && CardDraftUIController.Instance.IsDraftOpen) return;

        lastSelectedObject = targetRect.gameObject;

        Vector3 localTarget = GetTargetLocalPosition(targetRect);
        Vector3 randomDirection = (Vector3)Random.insideUnitCircle.normalized;
        float randomDist = Random.Range(minRadius, maxRadius);
        Vector3 finalTargetPos = localTarget + (randomDirection * randomDist);
        finalTargetPos.z = rectTransform.localPosition.z;

        Debug.Log($"[OverworldPlayer] MoveToTarget '{targetRect.name}' | de {rectTransform.localPosition} para {finalTargetPos} | moveSpeed: {moveSpeed}");

        if (moveRoutine != null) StopCoroutine(moveRoutine);
        moveRoutine = StartCoroutine(MoveToPositionInArc(rectTransform.localPosition, finalTargetPos));
    }

    private IEnumerator MoveToPositionInArc(Vector3 startPos, Vector3 targetPos)
    {
        float elapsed = 0f;
        float distance = Vector2.Distance(startPos, targetPos);
        float duration = distance / Mathf.Max(1f, moveSpeed);

        Vector3 midPoint = (startPos + targetPos) * 0.5f;
        Vector3 perpendicular = new Vector3(-(targetPos.y - startPos.y), targetPos.x - startPos.x, 0f).normalized;
        float curveOffset = Random.Range(-60f, 60f);
        Vector3 controlPoint = midPoint + (perpendicular * curveOffset);
        controlPoint.z = startPos.z;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            Vector3 curvedPos = (1f - t) * (1f - t) * startPos + 2f * (1f - t) * t * controlPoint + t * t * targetPos;
            curvedPos.z = startPos.z;

            rectTransform.localPosition = curvedPos;
            yield return null;
        }

        rectTransform.localPosition = targetPos;
        moveRoutine = null;
    }
}