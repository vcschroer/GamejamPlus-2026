using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;

[RequireComponent(typeof(RectTransform))]
public class MapButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, IPointerClickHandler
{
    [Header("Configuração da Fase / Casa")]
    [SerializeField] private string nodeId;
    [SerializeField] private string targetSceneName;
    [SerializeField] private List<string> requiredCompletedNodeIds = new List<string>();
    [SerializeField] private bool isHomeOnlyNode = false;

    [Header("Sprites e Cadeado da Casa")]
    [SerializeField] private Image houseIconImage;
    [SerializeField] private Sprite unlockedHouseSprite;
    [SerializeField] private Sprite lockedHouseSprite;
    [SerializeField] private GameObject padlockObject;
    [SerializeField] private GameObject lockedVisualObject;
    [SerializeField] private Color lockedColor = new Color(0.55f, 0.55f, 0.55f, 1f);

    [Header("Card do Local")]
    public GameObject cardObject;
    public CanvasGroup cardCanvasGroup;

    [Header("Configurações de Animação do Card")]
    public float cardAnimDuration = 0.3f;
    public float cardSlideDistance = 30f;

    [Header("Configurações Visuais da Casa")]
    public float selectedScale = 1.2f;
    public float scaleSpeed = 10f;

    private Vector3 initialScale;
    private Vector2 cardInitialAnchoredPos;
    private Coroutine scaleRoutine;
    private Coroutine cardAnimRoutine;
    private Button cachedButton;
    private Color initialHouseColor = Color.white;
    private bool isCompletedAndLocked = false;

    private static MapButtonHover activeCardButton;
    private static bool isEnteringHouse = false;

    public string NodeId => nodeId;
    public bool IsCompletedAndLocked => isCompletedAndLocked;

    private void Awake()
    {
        initialScale = transform.localScale;
        cachedButton = GetComponent<Button>();

        if (houseIconImage == null)
        {
            houseIconImage = GetComponent<Image>();
        }

        if (houseIconImage != null)
        {
            initialHouseColor = houseIconImage.color;
            if (unlockedHouseSprite == null)
            {
                unlockedHouseSprite = houseIconImage.sprite;
            }
        }

        if (cachedButton != null)
        {
            cachedButton.onClick.RemoveListener(EnterHouse);
            cachedButton.onClick.AddListener(EnterHouse);
        }

        if (cardObject != null)
        {
            RectTransform cardRect = cardObject.GetComponent<RectTransform>();
            if (cardRect != null)
            {
                cardInitialAnchoredPos = cardRect.anchoredPosition;
            }

            if (cardCanvasGroup != null) cardCanvasGroup.alpha = 0f;
            cardObject.SetActive(false);
        }
    }

    private void Start()
    {
        isEnteringHouse = false;
        RefreshNodeLockState();
    }

    private SceneTransition GetTransition()
    {
        return SceneTransition.Instance != null
            ? SceneTransition.Instance
            : FindFirstObjectByType<SceneTransition>();
    }

    public void RefreshNodeLockState()
    {
        bool isCompleted = GameManager.Instance != null && GameManager.Instance.IsNodeCompleted(nodeId);
        bool requirementsMet = GameManager.Instance == null || GameManager.Instance.AreAllNodesCompleted(requiredCompletedNodeIds);
        bool isLockedByRequirement = !requirementsMet;

        isCompletedAndLocked = isHomeOnlyNode || isCompleted || isLockedByRequirement;

        if (cachedButton != null)
        {
            cachedButton.interactable = true;
        }

        if (padlockObject != null)
        {
            padlockObject.SetActive(isLockedByRequirement);
        }

        if (lockedVisualObject != null)
        {
            lockedVisualObject.SetActive(isCompleted || isLockedByRequirement);
        }

        if (houseIconImage != null)
        {
            if (isCompletedAndLocked)
            {
                if (lockedHouseSprite != null)
                {
                    houseIconImage.sprite = lockedHouseSprite;
                }
                houseIconImage.color = lockedColor;
            }
            else
            {
                if (unlockedHouseSprite != null)
                {
                    houseIconImage.sprite = unlockedHouseSprite;
                }
                houseIconImage.color = initialHouseColor;
            }
        }

        if (isCompletedAndLocked && activeCardButton == this)
        {
            ResetVisuals();
        }
    }

    public void EnterHouse()
    {
        if (isEnteringHouse) return;
        if (CardDraftUIController.Instance != null && CardDraftUIController.Instance.IsDraftOpen) return;

        SceneTransition transition = GetTransition();
        if (transition != null && transition.IsTransitioning) return;

        RefreshNodeLockState();

        if (isCompletedAndLocked)
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("UI_Blocked");
            return;
        }

        if (string.IsNullOrEmpty(targetSceneName))
        {
            Debug.LogWarning($"[MapButtonHover] A casa '{gameObject.name}' está sem Target Scene Name preenchido!");
            return;
        }

        isEnteringHouse = true;

        if (transition != null)
        {
            StartCoroutine(transition.PlayOutroAndDoAction(() =>
            {
                isEnteringHouse = false;
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.TryEnterMapNode(nodeId, targetSceneName);
                }
                else
                {
                    SceneManager.LoadScene(targetSceneName);
                }
            }, SceneTransition.TransitionType.Curtains));
        }
        else
        {
            isEnteringHouse = false;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.TryEnterMapNode(nodeId, targetSceneName);
            }
            else
            {
                SceneManager.LoadScene(targetSceneName);
            }
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && cachedButton == null)
        {
            EnterHouse();
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        TriggerSelectionAction();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
    }

    public void OnSelect(BaseEventData eventData)
    {
        TriggerSelectionAction();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        ResetVisuals();
    }

    private void TriggerSelectionAction()
    {
        if (isEnteringHouse) return;
        if (CardDraftUIController.Instance != null && CardDraftUIController.Instance.IsDraftOpen) return;

        SceneTransition transition = GetTransition();
        if (transition != null && transition.IsTransitioning) return;

        OverworldPlayer player = FindFirstObjectByType<OverworldPlayer>();
        if (player != null)
        {
            player.MoveToTarget(GetComponent<RectTransform>());
        }

        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != gameObject)
        {
            EventSystem.current.SetSelectedGameObject(gameObject);
        }

        if (isCompletedAndLocked)
        {
            if (activeCardButton != null && activeCardButton != this)
            {
                activeCardButton.ResetVisuals();
            }
            return;
        }

        if (activeCardButton == this) return;

        if (activeCardButton != null && activeCardButton != this)
        {
            activeCardButton.ResetVisuals();
        }

        activeCardButton = this;

        ShowCard();
        AnimateScale(initialScale * selectedScale);
    }

    public void ShowCard()
    {
        if (cardObject == null || cardCanvasGroup == null) return;

        if (cardAnimRoutine != null) StopCoroutine(cardAnimRoutine);
        cardAnimRoutine = StartCoroutine(AnimateCard(true));
    }

    public void HideCard()
    {
        if (cardObject == null || cardCanvasGroup == null) return;

        if (cardAnimRoutine != null) StopCoroutine(cardAnimRoutine);
        cardAnimRoutine = StartCoroutine(AnimateCard(false));
    }

    public void ResetVisuals()
    {
        if (activeCardButton == this)
        {
            activeCardButton = null;
        }

        HideCard();
        AnimateScale(initialScale);
    }

    private IEnumerator AnimateCard(bool fadeIn)
    {
        RectTransform cardRect = cardObject.GetComponent<RectTransform>();
        float elapsed = 0f;
        float startAlpha = cardCanvasGroup.alpha;
        float targetAlpha = fadeIn ? 1f : 0f;

        Vector2 hiddenPos = cardInitialAnchoredPos - new Vector2(0f, cardSlideDistance);
        Vector2 startPos = cardRect != null ? cardRect.anchoredPosition : cardInitialAnchoredPos;
        Vector2 targetPos = fadeIn ? cardInitialAnchoredPos : hiddenPos;

        if (fadeIn)
        {
            cardObject.SetActive(true);
        }

        while (elapsed < cardAnimDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / cardAnimDuration);

            cardCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            if (cardRect != null)
            {
                cardRect.anchoredPosition = Vector2.Lerp(startPos, targetPos, t);
            }

            yield return null;
        }

        cardCanvasGroup.alpha = targetAlpha;
        if (cardRect != null)
        {
            cardRect.anchoredPosition = targetPos;
        }

        if (!fadeIn)
        {
            cardObject.SetActive(false);
        }
    }

    private void AnimateScale(Vector3 targetScale)
    {
        if (scaleRoutine != null) StopCoroutine(scaleRoutine);
        scaleRoutine = StartCoroutine(ScaleRoutine(targetScale));
    }

    private IEnumerator ScaleRoutine(Vector3 target)
    {
        while (Vector3.Distance(transform.localScale, target) > 0.01f)
        {
            transform.localScale = Vector3.Lerp(transform.localScale, target, Time.deltaTime * scaleSpeed);
            yield return null;
        }
        transform.localScale = target;
    }

    private void OnDisable()
    {
        transform.localScale = initialScale;
        if (cardObject != null)
        {
            cardObject.SetActive(false);
        }
        if (activeCardButton == this)
        {
            activeCardButton = null;
        }
    }
}