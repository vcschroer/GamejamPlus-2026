using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

public class CardDraftUIController : MonoBehaviour
{
    public static CardDraftUIController Instance { get; private set; }

    [System.Serializable]
    public class CardSlotUI
    {
        public GameObject rootObject;
        public GameObject selectionHighlight;
        public Image iconImage;
        public TMP_Text titleText;
        public TMP_Text descriptionText;

        [HideInInspector] public RectTransform rectTransform;
        [HideInInspector] public Vector2 baseAnchoredPosition;
        [HideInInspector] public bool layoutCached;
    }

    [Header("Teste na Cena do Mapa")]
    [SerializeField] private bool testDraftOnStart = false;

    [Header("Painel Geral")]
    [SerializeField] private GameObject draftPanel;
    [SerializeField] private Image draftBackgroundPanel;
    [SerializeField] private Image dividerImage;
    [SerializeField] private OverworldPlayer overworldPlayer;
    [SerializeField] private CanvasGroup mapCanvasGroup;
    [SerializeField] private float stickDeadzone = 0.5f;

    [Header("Animações de Entrada e Escolha")]
    [SerializeField] private float backgroundFadeDuration = 0.3f;
    [SerializeField] private float dividerFadeOutDuration = 0.4f;
    [SerializeField] private float cardEntranceDuration = 0.55f;
    [SerializeField] private float cardStaggerDelay = 0.08f;
    [SerializeField] private float boxesEntranceDuration = 0.45f;
    [SerializeField] private float offscreenTopOffset = 650f;
    [SerializeField] private float offscreenBottomOffset = 950f;
    [SerializeField] private float cardExitDuration = 0.38f;
    [SerializeField] private float chosenMoveToCenterDuration = 0.45f;
    [SerializeField] private float chosenCardScale = 1.32f;
    [SerializeField] private float chosenBoxesPushOffset = 38f;
    [SerializeField] private float postBothChosenHoldDuration = 0.85f;

    [Header("Textos e Game Feel")]
    [SerializeField] private string selectingHeaderString = "SELECIONE UM DOCE";
    [SerializeField] private string selectedHeaderString = "DOCE SELECIONADO";
    [SerializeField] private float textPopScale = 1.16f;
    [SerializeField] private float textPopDuration = 0.38f;

    [Header("Efeito Visual de Hover")]
    [SerializeField] private float selectedScale = 1.12f;
    [SerializeField] private float scaleLerpSpeed = 14f;

    [Header("UI do Player 1")]
    [SerializeField] private GameObject player1HeaderContainer;
    [SerializeField] private TMP_Text player1HeaderText;
    [SerializeField] private GameObject player1DescriptionContainer;
    [SerializeField] private TMP_Text player1SharedDescriptionText;
    [SerializeField] private List<CardSlotUI> player1Slots = new List<CardSlotUI>(3);

    [Header("UI do Player 2")]
    [SerializeField] private GameObject player2HeaderContainer;
    [SerializeField] private TMP_Text player2HeaderText;
    [SerializeField] private GameObject player2DescriptionContainer;
    [SerializeField] private TMP_Text player2SharedDescriptionText;
    [SerializeField] private List<CardSlotUI> player2Slots = new List<CardSlotUI>(3);

    private List<PowerUpCardData> p1OfferedCards = new List<PowerUpCardData>();
    private List<PowerUpCardData> p2OfferedCards = new List<PowerUpCardData>();

    private int p1SelectedIndex = 0;
    private int p2SelectedIndex = 0;
    private int p1ChosenIndex = -1;
    private int p2ChosenIndex = -1;
    private bool p1HasChosen = false;
    private bool p2HasChosen = false;
    private bool p1Active = true;
    private bool p2Active = true;
    private bool isEntering = false;
    private bool isClosing = false;

    private bool p1StickNeutral = true;
    private bool p2StickNeutral = true;

    private InputDevice activeP1Device;
    private InputDevice activeP2Device;

    private float targetBackgroundAlpha = 0.75f;
    private float targetDividerAlpha = 1f;
    private GameObject savedMapSelectedObject;
    private Coroutine entranceCoroutine;
    private Coroutine p1ConfirmCoroutine;
    private Coroutine p2ConfirmCoroutine;
    private Coroutine closeSequenceCoroutine;
    private Coroutine p1HeaderPopCoroutine;
    private Coroutine p2HeaderPopCoroutine;
    private Coroutine p1DescPopCoroutine;
    private Coroutine p2DescPopCoroutine;

    private RectTransform p1HeaderRect;
    private RectTransform p1DescRect;
    private RectTransform p2HeaderRect;
    private RectTransform p2DescRect;

    private Vector2 p1HeaderBasePos;
    private Vector2 p1DescBasePos;
    private Vector2 p2HeaderBasePos;
    private Vector2 p2DescBasePos;
    private bool boxPositionsCached = false;

    public bool IsDraftOpen => draftPanel != null && draftPanel.activeSelf;

    private void Awake()
    {
        Instance = this;
        CacheSlotsLayout(player1Slots);
        CacheSlotsLayout(player2Slots);
        ResolveBoxContainers();

        if (draftBackgroundPanel == null && draftPanel != null)
        {
            draftBackgroundPanel = draftPanel.GetComponent<Image>();
        }

        if (draftBackgroundPanel != null)
        {
            targetBackgroundAlpha = draftBackgroundPanel.color.a > 0.01f ? draftBackgroundPanel.color.a : 0.75f;
        }

        if (dividerImage != null)
        {
            targetDividerAlpha = dividerImage.color.a > 0.01f ? dividerImage.color.a : 1f;
        }
    }

    private void ResolveBoxContainers()
    {
        if (player1HeaderContainer == null && player1HeaderText != null && player1HeaderText.transform.parent != null && player1HeaderText.transform.parent.gameObject != draftPanel)
            player1HeaderContainer = player1HeaderText.transform.parent.gameObject;

        if (player1DescriptionContainer == null && player1SharedDescriptionText != null && player1SharedDescriptionText.transform.parent != null && player1SharedDescriptionText.transform.parent.gameObject != draftPanel)
            player1DescriptionContainer = player1SharedDescriptionText.transform.parent.gameObject;

        if (player2HeaderContainer == null && player2HeaderText != null && player2HeaderText.transform.parent != null && player2HeaderText.transform.parent.gameObject != draftPanel)
            player2HeaderContainer = player2HeaderText.transform.parent.gameObject;

        if (player2DescriptionContainer == null && player2SharedDescriptionText != null && player2SharedDescriptionText.transform.parent != null && player2SharedDescriptionText.transform.parent.gameObject != draftPanel)
            player2DescriptionContainer = player2SharedDescriptionText.transform.parent.gameObject;

        p1HeaderRect = GetBoxRectTransform(player1HeaderContainer, player1HeaderText);
        p1DescRect = GetBoxRectTransform(player1DescriptionContainer, player1SharedDescriptionText);
        p2HeaderRect = GetBoxRectTransform(player2HeaderContainer, player2HeaderText);
        p2DescRect = GetBoxRectTransform(player2DescriptionContainer, player2SharedDescriptionText);

        if (!boxPositionsCached)
        {
            if (p1HeaderRect != null) p1HeaderBasePos = p1HeaderRect.anchoredPosition;
            if (p1DescRect != null) p1DescBasePos = p1DescRect.anchoredPosition;
            if (p2HeaderRect != null) p2HeaderBasePos = p2HeaderRect.anchoredPosition;
            if (p2DescRect != null) p2DescBasePos = p2DescRect.anchoredPosition;
            boxPositionsCached = true;
        }
    }

    private RectTransform GetBoxRectTransform(GameObject container, TMP_Text fallbackText)
    {
        if (container != null) return container.GetComponent<RectTransform>();
        if (fallbackText != null) return fallbackText.GetComponent<RectTransform>();
        return null;
    }

    private Transform GetBoxTargetTransform(GameObject container, TMP_Text fallbackText)
    {
        if (container != null) return container.transform;
        if (fallbackText != null) return fallbackText.transform;
        return null;
    }

    private void Start()
    {
        if (overworldPlayer == null)
            overworldPlayer = FindFirstObjectByType<OverworldPlayer>();

        RegisterPointerTargets(1, player1Slots);
        RegisterPointerTargets(2, player2Slots);

        bool shouldOpenOnStart = testDraftOnStart ||
                                  (GameManager.Instance != null && GameManager.Instance.pendingCardDraftAfterBoss);

        if (shouldOpenOnStart)
        {
            OpenDraftForBothPlayers();
        }
        else
        {
            SetMapLocked(false);
            if (draftPanel != null) draftPanel.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.sendNavigationEvents = true;
        }
    }

    private void CacheSlotsLayout(List<CardSlotUI> slots)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].rootObject == null) continue;
            RectTransform rt = slots[i].rootObject.GetComponent<RectTransform>();
            if (rt != null && !slots[i].layoutCached)
            {
                slots[i].rectTransform = rt;
                slots[i].baseAnchoredPosition = rt.anchoredPosition;
                slots[i].layoutCached = true;
            }
        }
    }

    private void RegisterPointerTargets(int playerNumber, List<CardSlotUI> slots)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].rootObject == null) continue;

            CardPointerTarget target = slots[i].rootObject.GetComponent<CardPointerTarget>();
            if (target == null)
            {
                target = slots[i].rootObject.AddComponent<CardPointerTarget>();
            }
            target.Init(this, playerNumber, i);
        }
    }

    private void SetPlayerSideActive(int playerNumber, bool active)
    {
        GameObject headerObj = playerNumber == 1
            ? (player1HeaderContainer != null ? player1HeaderContainer : (player1HeaderText != null ? player1HeaderText.gameObject : null))
            : (player2HeaderContainer != null ? player2HeaderContainer : (player2HeaderText != null ? player2HeaderText.gameObject : null));

        GameObject descObj = playerNumber == 1
            ? (player1DescriptionContainer != null ? player1DescriptionContainer : (player1SharedDescriptionText != null ? player1SharedDescriptionText.gameObject : null))
            : (player2DescriptionContainer != null ? player2DescriptionContainer : (player2SharedDescriptionText != null ? player2SharedDescriptionText.gameObject : null));

        if (headerObj != null) headerObj.SetActive(active);
        if (descObj != null) descObj.SetActive(active);

        if (!active)
        {
            List<CardSlotUI> slots = playerNumber == 1 ? player1Slots : player2Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].rootObject != null) slots[i].rootObject.SetActive(false);
            }
        }
    }

    [ContextMenu("Testar Abertura do Draft")]
    public void OpenDraftForBothPlayers()
    {
        if (GameManager.Instance == null) return;

        CacheSlotsLayout(player1Slots);
        CacheSlotsLayout(player2Slots);
        ResolveBoxContainers();

        if (entranceCoroutine != null) StopCoroutine(entranceCoroutine);
        if (p1ConfirmCoroutine != null) StopCoroutine(p1ConfirmCoroutine);
        if (p2ConfirmCoroutine != null) StopCoroutine(p2ConfirmCoroutine);
        if (closeSequenceCoroutine != null) StopCoroutine(closeSequenceCoroutine);

        int voleiWinner = PlayerPrefs.GetInt("VoleiWinner", 0);
        if (PlayerPrefs.HasKey("VoleiWinner"))
        {
            PlayerPrefs.DeleteKey("VoleiWinner");
            PlayerPrefs.Save();
        }

        p1Active = voleiWinner == 0 || voleiWinner == 1;
        p2Active = voleiWinner == 0 || voleiWinner == 2;

        AssignPlayerDevices();

        p1OfferedCards = p1Active ? GameManager.Instance.DrawRandomCardsForPlayer(1, player1Slots.Count, allowDuplicates: true) : new List<PowerUpCardData>();
        p2OfferedCards = p2Active ? GameManager.Instance.DrawRandomCardsForPlayer(2, player2Slots.Count, allowDuplicates: true) : new List<PowerUpCardData>();

        if (p1OfferedCards.Count == 0 && p2OfferedCards.Count == 0)
        {
            GameManager.Instance.CompleteCardDraft();
            SetMapLocked(false);
            if (draftPanel != null) draftPanel.SetActive(false);
            return;
        }

        p1HasChosen = !p1Active || p1OfferedCards.Count == 0;
        p2HasChosen = !p2Active || p2OfferedCards.Count == 0;
        p1SelectedIndex = 0;
        p2SelectedIndex = 0;
        p1ChosenIndex = -1;
        p2ChosenIndex = -1;
        isClosing = false;

        SetMapLocked(true);
        if (draftPanel != null) draftPanel.SetActive(true);

        SetPlayerSideActive(1, p1Active);
        SetPlayerSideActive(2, p2Active);

        if (dividerImage != null)
        {
            bool showDivider = p1Active && p2Active;
            dividerImage.gameObject.SetActive(showDivider);
            dividerImage.enabled = showDivider;
            if (showDivider)
            {
                SetGraphicAlpha(dividerImage, targetDividerAlpha);
            }
        }

        if (p1Active)
        {
            SetupBoxInitialState(player1HeaderContainer, player1HeaderText, p1HasChosen ? selectedHeaderString : selectingHeaderString);
            PopulateSlots(1, player1Slots, p1OfferedCards);
            UpdateHighlightVisuals(player1Slots, p1SelectedIndex, p1HasChosen);
            SetDescriptionBoxImmediate(player1DescriptionContainer, player1SharedDescriptionText, p1OfferedCards, p1SelectedIndex);
        }

        if (p2Active)
        {
            SetupBoxInitialState(player2HeaderContainer, player2HeaderText, p2HasChosen ? selectedHeaderString : selectingHeaderString);
            PopulateSlots(2, player2Slots, p2OfferedCards);
            UpdateHighlightVisuals(player2Slots, p2SelectedIndex, p2HasChosen);
            SetDescriptionBoxImmediate(player2DescriptionContainer, player2SharedDescriptionText, p2OfferedCards, p2SelectedIndex);
        }

        entranceCoroutine = StartCoroutine(PlayEntranceAnimationRoutine());
    }

    private void AssignPlayerDevices()
    {
        InputDevice savedP1 = GameManager.Instance != null ? GameManager.Instance.GetDeviceForPlayer(1) : null;
        InputDevice savedP2 = GameManager.Instance != null ? GameManager.Instance.GetDeviceForPlayer(2) : null;

        activeP1Device = (savedP1 != null && savedP1.added) ? savedP1 : null;
        activeP2Device = (savedP2 != null && savedP2.added) ? savedP2 : null;

        if (activeP1Device != null && activeP2Device != null && activeP1Device == activeP2Device)
        {
            activeP2Device = null;
        }

        if (activeP1Device == null)
        {
            foreach (var pad in Gamepad.all)
            {
                if (pad != null && pad != activeP2Device)
                {
                    activeP1Device = pad;
                    break;
                }
            }
        }

        if (activeP2Device == null)
        {
            foreach (var pad in Gamepad.all)
            {
                if (pad != null && pad != activeP1Device)
                {
                    activeP2Device = pad;
                    break;
                }
            }
        }

        if (activeP1Device == null && Keyboard.current != null && activeP2Device != Keyboard.current)
        {
            activeP1Device = Keyboard.current;
        }

        if (activeP2Device == null && Keyboard.current != null && activeP1Device != Keyboard.current)
        {
            activeP2Device = Keyboard.current;
        }
    }

    private void SetupBoxInitialState(GameObject container, TMP_Text targetText, string content)
    {
        if (targetText != null)
        {
            targetText.text = content;
            SetGraphicAlpha(targetText, 1f);
        }

        Transform boxTransform = GetBoxTargetTransform(container, targetText);
        if (boxTransform != null)
        {
            boxTransform.localScale = Vector3.one;
        }
    }

    private void SetDescriptionBoxImmediate(GameObject container, TMP_Text descriptionTarget, List<PowerUpCardData> offeredCards, int selectedIndex)
    {
        if (descriptionTarget != null)
        {
            if (offeredCards != null && selectedIndex >= 0 && selectedIndex < offeredCards.Count && offeredCards[selectedIndex] != null)
            {
                descriptionTarget.text = offeredCards[selectedIndex].description;
            }
            else
            {
                descriptionTarget.text = string.Empty;
            }
            SetGraphicAlpha(descriptionTarget, 1f);
        }

        Transform boxTransform = GetBoxTargetTransform(container, descriptionTarget);
        if (boxTransform != null)
        {
            boxTransform.localScale = Vector3.one;
        }
    }

    private IEnumerator PlayEntranceAnimationRoutine()
    {
        isEntering = true;

        if (draftBackgroundPanel != null)
        {
            SetGraphicAlpha(draftBackgroundPanel, 0f);
        }

        if (p1Active) PrepareSlotsOffscreen(player1Slots, p1OfferedCards.Count);
        if (p2Active) PrepareSlotsOffscreen(player2Slots, p2OfferedCards.Count);
        PrepareBoxesOffscreen();

        float bgElapsed = 0f;
        float bgDur = Mathf.Max(0.01f, backgroundFadeDuration);
        while (bgElapsed < bgDur)
        {
            bgElapsed += Time.unscaledDeltaTime;
            if (draftBackgroundPanel != null)
            {
                float alpha = Mathf.Lerp(0f, targetBackgroundAlpha, Mathf.Clamp01(bgElapsed / bgDur));
                SetGraphicAlpha(draftBackgroundPanel, alpha);
            }
            yield return null;
        }
        if (draftBackgroundPanel != null) SetGraphicAlpha(draftBackgroundPanel, targetBackgroundAlpha);

        int maxSlots = Mathf.Max(p1OfferedCards.Count, p2OfferedCards.Count);
        float totalCardsDuration = cardEntranceDuration + Mathf.Max(0, maxSlots - 1) * cardStaggerDelay;
        float totalEntranceDuration = Mathf.Max(totalCardsDuration, boxesEntranceDuration);
        float entranceElapsed = 0f;

        while (entranceElapsed < totalEntranceDuration)
        {
            entranceElapsed += Time.unscaledDeltaTime;
            if (p1Active) AnimateSlotsSlideIn(player1Slots, p1OfferedCards.Count, entranceElapsed);
            if (p2Active) AnimateSlotsSlideIn(player2Slots, p2OfferedCards.Count, entranceElapsed);
            AnimateBoxesSlideIn(entranceElapsed);
            yield return null;
        }

        if (p1Active) SnapSlotsToBasePosition(player1Slots, p1OfferedCards.Count);
        if (p2Active) SnapSlotsToBasePosition(player2Slots, p2OfferedCards.Count);
        SnapBoxesToBasePosition();

        isEntering = false;
        entranceCoroutine = null;
    }

    private void PrepareBoxesOffscreen()
    {
        if (p1Active && p1HeaderRect != null) p1HeaderRect.anchoredPosition = p1HeaderBasePos + Vector2.up * offscreenTopOffset;
        if (p2Active && p2HeaderRect != null) p2HeaderRect.anchoredPosition = p2HeaderBasePos + Vector2.up * offscreenTopOffset;
        if (p1Active && p1DescRect != null) p1DescRect.anchoredPosition = p1DescBasePos + Vector2.down * offscreenBottomOffset;
        if (p2Active && p2DescRect != null) p2DescRect.anchoredPosition = p2DescBasePos + Vector2.down * offscreenBottomOffset;
    }

    private void AnimateBoxesSlideIn(float elapsed)
    {
        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, boxesEntranceDuration));
        float easedT = EaseOutBack(t);

        if (p1Active && p1HeaderRect != null)
        {
            Vector2 start = p1HeaderBasePos + Vector2.up * offscreenTopOffset;
            p1HeaderRect.anchoredPosition = Vector2.LerpUnclamped(start, p1HeaderBasePos, easedT);
        }

        if (p2Active && p2HeaderRect != null)
        {
            Vector2 start = p2HeaderBasePos + Vector2.up * offscreenTopOffset;
            p2HeaderRect.anchoredPosition = Vector2.LerpUnclamped(start, p2HeaderBasePos, easedT);
        }

        if (p1Active && p1DescRect != null)
        {
            Vector2 start = p1DescBasePos + Vector2.down * offscreenBottomOffset;
            p1DescRect.anchoredPosition = Vector2.LerpUnclamped(start, p1DescBasePos, easedT);
        }

        if (p2Active && p2DescRect != null)
        {
            Vector2 start = p2DescBasePos + Vector2.down * offscreenBottomOffset;
            p2DescRect.anchoredPosition = Vector2.LerpUnclamped(start, p2DescBasePos, easedT);
        }
    }

    private void SnapBoxesToBasePosition()
    {
        if (p1HeaderRect != null) p1HeaderRect.anchoredPosition = p1HeaderBasePos;
        if (p2HeaderRect != null) p2HeaderRect.anchoredPosition = p2HeaderBasePos;
        if (p1DescRect != null) p1DescRect.anchoredPosition = p1DescBasePos;
        if (p2DescRect != null) p2DescRect.anchoredPosition = p2DescBasePos;
    }

    private void PrepareSlotsOffscreen(List<CardSlotUI> slots, int activeCount)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (i >= activeCount || slots[i].rectTransform == null) continue;
            slots[i].rectTransform.anchoredPosition = slots[i].baseAnchoredPosition + Vector2.down * offscreenBottomOffset;
        }
    }

    private void AnimateSlotsSlideIn(List<CardSlotUI> slots, int activeCount, float elapsed)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (i >= activeCount || slots[i].rectTransform == null) continue;

            float localElapsed = elapsed - (i * cardStaggerDelay);
            float t = Mathf.Clamp01(localElapsed / Mathf.Max(0.01f, cardEntranceDuration));
            float easedT = EaseOutBack(t);

            Vector2 startPos = slots[i].baseAnchoredPosition + Vector2.down * offscreenBottomOffset;
            slots[i].rectTransform.anchoredPosition = Vector2.LerpUnclamped(startPos, slots[i].baseAnchoredPosition, easedT);
        }
    }

    private void SnapSlotsToBasePosition(List<CardSlotUI> slots, int activeCount)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (i >= activeCount || slots[i].rectTransform == null) continue;
            slots[i].rectTransform.anchoredPosition = slots[i].baseAnchoredPosition;
        }
    }

    private float EaseOutBack(float t)
    {
        const float c1 = 1.35f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }

    private void SetGraphicAlpha(Graphic graphic, float alpha)
    {
        if (graphic == null) return;
        Color c = graphic.color;
        c.a = alpha;
        graphic.color = c;
    }

    private void SetMapLocked(bool locked)
    {
        if (overworldPlayer == null)
            overworldPlayer = FindFirstObjectByType<OverworldPlayer>();

        if (overworldPlayer != null)
        {
            overworldPlayer.SetMovementLocked(locked);
        }

        if (mapCanvasGroup != null)
        {
            mapCanvasGroup.interactable = !locked;
            mapCanvasGroup.blocksRaycasts = !locked;
        }

        if (EventSystem.current != null)
        {
            if (locked)
            {
                if (EventSystem.current.currentSelectedGameObject != null)
                {
                    savedMapSelectedObject = EventSystem.current.currentSelectedGameObject;
                }
                EventSystem.current.SetSelectedGameObject(null);
                EventSystem.current.sendNavigationEvents = false;
            }
            else
            {
                EventSystem.current.sendNavigationEvents = true;
                if (savedMapSelectedObject != null)
                {
                    EventSystem.current.SetSelectedGameObject(savedMapSelectedObject);
                }
            }
        }
    }

    private void Update()
    {
        if (draftPanel == null || !draftPanel.activeSelf || isEntering || isClosing) return;

        if (activeP1Device == null || !activeP1Device.added || activeP2Device == null || !activeP2Device.added || activeP1Device == activeP2Device)
        {
            AssignPlayerDevices();
        }

        if (p1Active && !p1HasChosen)
        {
            AnimateHoverScale(player1Slots, p1SelectedIndex, false);
        }
        if (p2Active && !p2HasChosen)
        {
            AnimateHoverScale(player2Slots, p2SelectedIndex, false);
        }

        if (p1Active && !p1HasChosen && p1OfferedCards.Count > 0)
        {
            HandlePlayerDeviceInput(activeP1Device, ref p1SelectedIndex, p1OfferedCards.Count, ref p1StickNeutral, () =>
            {
                ConfirmPlayerChoice(1, p1SelectedIndex);
            }, () =>
            {
                UpdateHighlightVisuals(player1Slots, p1SelectedIndex, false);
                UpdateSharedDescriptionWithPop(1, player1SharedDescriptionText, p1OfferedCards, p1SelectedIndex);
            });
        }

        if (p2Active && !p2HasChosen && p2OfferedCards.Count > 0)
        {
            HandlePlayerDeviceInput(activeP2Device, ref p2SelectedIndex, p2OfferedCards.Count, ref p2StickNeutral, () =>
            {
                ConfirmPlayerChoice(2, p2SelectedIndex);
            }, () =>
            {
                UpdateHighlightVisuals(player2Slots, p2SelectedIndex, false);
                UpdateSharedDescriptionWithPop(2, player2SharedDescriptionText, p2OfferedCards, p2SelectedIndex);
            });
        }
    }

    private void AnimateHoverScale(List<CardSlotUI> slots, int selectedIndex, bool isLocked)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].rootObject == null || !slots[i].rootObject.activeSelf) continue;

            bool isHovered = !isLocked && i == selectedIndex;
            Vector3 targetScale = isHovered ? Vector3.one * selectedScale : Vector3.one;
            slots[i].rootObject.transform.localScale = Vector3.Lerp(
                slots[i].rootObject.transform.localScale,
                targetScale,
                Time.unscaledDeltaTime * scaleLerpSpeed
            );
        }
    }

    public void OnCardHoveredByMouse(int playerNumber, int slotIndex)
    {
        if (draftPanel == null || !draftPanel.activeSelf || isEntering || isClosing) return;

        if (playerNumber == 1 && p1Active && !p1HasChosen && slotIndex >= 0 && slotIndex < p1OfferedCards.Count)
        {
            if (p1SelectedIndex != slotIndex)
            {
                p1SelectedIndex = slotIndex;
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("UI_Move");
                UpdateHighlightVisuals(player1Slots, p1SelectedIndex, false);
                UpdateSharedDescriptionWithPop(1, player1SharedDescriptionText, p1OfferedCards, p1SelectedIndex);
            }
        }
        else if (playerNumber == 2 && p2Active && !p2HasChosen && slotIndex >= 0 && slotIndex < p2OfferedCards.Count)
        {
            if (p2SelectedIndex != slotIndex)
            {
                p2SelectedIndex = slotIndex;
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("UI_Move");
                UpdateHighlightVisuals(player2Slots, p2SelectedIndex, false);
                UpdateSharedDescriptionWithPop(2, player2SharedDescriptionText, p2OfferedCards, p2SelectedIndex);
            }
        }
    }

    public void OnCardClickedByMouse(int playerNumber, int slotIndex)
    {
        if (draftPanel == null || !draftPanel.activeSelf || isEntering || isClosing) return;

        if (playerNumber == 1 && p1Active && !p1HasChosen && slotIndex >= 0 && slotIndex < p1OfferedCards.Count)
        {
            p1SelectedIndex = slotIndex;
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("UI_Confirm");
            ConfirmPlayerChoice(1, slotIndex);
        }
        else if (playerNumber == 2 && p2Active && !p2HasChosen && slotIndex >= 0 && slotIndex < p2OfferedCards.Count)
        {
            p2SelectedIndex = slotIndex;
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("UI_Confirm");
            ConfirmPlayerChoice(2, slotIndex);
        }
    }

    private void HandlePlayerDeviceInput(
        InputDevice device,
        ref int currentIndex,
        int maxCount,
        ref bool stickNeutral,
        System.Action onConfirm,
        System.Action onMoved)
    {
        if (device == null) return;

        int moveDir = 0;
        bool confirmPressed = false;

        if (device is Keyboard kb)
        {
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) moveDir = -1;
            else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) moveDir = 1;

            if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                confirmPressed = true;
        }
        else if (device is Gamepad pad)
        {
            float stickX = pad.leftStick.x.ReadValue();
            bool dpadLeft = pad.dpad.left.wasPressedThisFrame;
            bool dpadRight = pad.dpad.right.wasPressedThisFrame;

            if (dpadLeft || (stickX < -stickDeadzone && stickNeutral))
            {
                moveDir = -1;
                stickNeutral = false;
            }
            else if (dpadRight || (stickX > stickDeadzone && stickNeutral))
            {
                moveDir = 1;
                stickNeutral = false;
            }
            else if (Mathf.Abs(stickX) < stickDeadzone * 0.6f)
            {
                stickNeutral = true;
            }

            if (pad.buttonSouth.wasPressedThisFrame)
                confirmPressed = true;
        }

        if (moveDir != 0)
        {
            currentIndex = (currentIndex + moveDir + maxCount) % maxCount;
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("UI_Move");
            onMoved?.Invoke();
        }

        if (confirmPressed)
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("UI_Confirm");
            onConfirm?.Invoke();
        }
    }

    private void PopulateSlots(int playerNumber, List<CardSlotUI> slots, List<PowerUpCardData> cards)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (i < cards.Count)
            {
                PowerUpCardData card = cards[i];
                if (slots[i].rootObject != null)
                {
                    slots[i].rootObject.SetActive(true);
                    slots[i].rootObject.transform.localScale = Vector3.one;
                }

                if (slots[i].iconImage != null)
                    slots[i].iconImage.sprite = card.GetIconForPlayer(playerNumber);

                if (slots[i].titleText != null)
                    slots[i].titleText.text = card.cardName;

                if (slots[i].descriptionText != null)
                    slots[i].descriptionText.text = card.description;
            }
            else
            {
                if (slots[i].rootObject != null) slots[i].rootObject.SetActive(false);
            }
        }
    }

    private void UpdateHighlightVisuals(List<CardSlotUI> slots, int selectedIndex, bool isLocked)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].selectionHighlight != null)
            {
                slots[i].selectionHighlight.SetActive(!isLocked && i == selectedIndex);
            }
        }
    }

    private void UpdateSharedDescriptionWithPop(int playerNumber, TMP_Text descriptionTarget, List<PowerUpCardData> offeredCards, int selectedIndex)
    {
        if (descriptionTarget == null) return;

        string newText = (offeredCards != null && selectedIndex >= 0 && selectedIndex < offeredCards.Count && offeredCards[selectedIndex] != null)
            ? offeredCards[selectedIndex].description
            : string.Empty;

        if (descriptionTarget.text != newText)
        {
            descriptionTarget.text = newText;
            TriggerBoxPop(playerNumber, isHeader: false);
        }
    }

    private void TriggerBoxPop(int playerNumber, bool isHeader)
    {
        if (playerNumber == 1)
        {
            if (isHeader)
            {
                Transform target = GetBoxTargetTransform(player1HeaderContainer, player1HeaderText);
                if (target == null) return;
                if (p1HeaderPopCoroutine != null) StopCoroutine(p1HeaderPopCoroutine);
                p1HeaderPopCoroutine = StartCoroutine(PopBoxRoutine(target));
            }
            else
            {
                Transform target = GetBoxTargetTransform(player1DescriptionContainer, player1SharedDescriptionText);
                if (target == null) return;
                if (p1DescPopCoroutine != null) StopCoroutine(p1DescPopCoroutine);
                p1DescPopCoroutine = StartCoroutine(PopBoxRoutine(target));
            }
        }
        else if (playerNumber == 2)
        {
            if (isHeader)
            {
                Transform target = GetBoxTargetTransform(player2HeaderContainer, player2HeaderText);
                if (target == null) return;
                if (p2HeaderPopCoroutine != null) StopCoroutine(p2HeaderPopCoroutine);
                p2HeaderPopCoroutine = StartCoroutine(PopBoxRoutine(target));
            }
            else
            {
                Transform target = GetBoxTargetTransform(player2DescriptionContainer, player2SharedDescriptionText);
                if (target == null) return;
                if (p2DescPopCoroutine != null) StopCoroutine(p2DescPopCoroutine);
                p2DescPopCoroutine = StartCoroutine(PopBoxRoutine(target));
            }
        }
    }

    private IEnumerator PopBoxRoutine(Transform targetTransform)
    {
        if (targetTransform == null) yield break;

        float expandDuration = Mathf.Max(0.01f, textPopDuration * 0.4f);
        float settleDuration = Mathf.Max(0.01f, textPopDuration * 0.6f);
        Vector3 peakScale = Vector3.one * textPopScale;

        float elapsed = 0f;
        while (elapsed < expandDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / expandDuration);
            targetTransform.localScale = Vector3.Lerp(Vector3.one, peakScale, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < settleDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / settleDuration);
            float easedT = EaseOutBack(t);
            targetTransform.localScale = Vector3.LerpUnclamped(peakScale, Vector3.one, easedT);
            yield return null;
        }

        targetTransform.localScale = Vector3.one;
    }

    private void ConfirmPlayerChoice(int playerNumber, int chosenIndex)
    {
        if (playerNumber == 1)
        {
            if (p1HasChosen || chosenIndex < 0 || chosenIndex >= p1OfferedCards.Count) return;

            p1HasChosen = true;
            p1ChosenIndex = chosenIndex;
            GameManager.Instance?.SelectPowerUpCardForPlayer(1, p1OfferedCards[chosenIndex]);

            if (player1HeaderText != null && player1HeaderText.text != selectedHeaderString)
            {
                player1HeaderText.text = selectedHeaderString;
                TriggerBoxPop(1, isHeader: true);
            }

            UpdateSharedDescriptionWithPop(1, player1SharedDescriptionText, p1OfferedCards, chosenIndex);

            if (p1ConfirmCoroutine != null) StopCoroutine(p1ConfirmCoroutine);
            p1ConfirmCoroutine = StartCoroutine(AnimatePlayerSelectionRoutine(player1Slots, chosenIndex, p1HeaderRect, p1HeaderBasePos, p1DescRect, p1DescBasePos, () =>
            {
                p1ConfirmCoroutine = null;
                CheckBothPlayersReady();
            }));
        }
        else if (playerNumber == 2)
        {
            if (p2HasChosen || chosenIndex < 0 || chosenIndex >= p2OfferedCards.Count) return;

            p2HasChosen = true;
            p2ChosenIndex = chosenIndex;
            GameManager.Instance?.SelectPowerUpCardForPlayer(2, p2OfferedCards[chosenIndex]);

            if (player2HeaderText != null && player2HeaderText.text != selectedHeaderString)
            {
                player2HeaderText.text = selectedHeaderString;
                TriggerBoxPop(2, isHeader: true);
            }

            UpdateSharedDescriptionWithPop(2, player2SharedDescriptionText, p2OfferedCards, chosenIndex);

            if (p2ConfirmCoroutine != null) StopCoroutine(p2ConfirmCoroutine);
            p2ConfirmCoroutine = StartCoroutine(AnimatePlayerSelectionRoutine(player2Slots, chosenIndex, p2HeaderRect, p2HeaderBasePos, p2DescRect, p2DescBasePos, () =>
            {
                p2ConfirmCoroutine = null;
                CheckBothPlayersReady();
            }));
        }
    }

    private IEnumerator AnimatePlayerSelectionRoutine(
        List<CardSlotUI> slots,
        int chosenIndex,
        RectTransform headerRect,
        Vector2 headerBasePos,
        RectTransform descRect,
        Vector2 descBasePos,
        System.Action onComplete)
    {
        int centerSlotIndex = slots.Count / 2;
        Vector2 centerTargetPos = (centerSlotIndex >= 0 && centerSlotIndex < slots.Count && slots[centerSlotIndex].layoutCached)
            ? slots[centerSlotIndex].baseAnchoredPosition
            : Vector2.zero;

        List<Vector2> startPositions = new List<Vector2>(slots.Count);
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].selectionHighlight != null)
                slots[i].selectionHighlight.SetActive(false);

            if (slots[i].rectTransform != null)
                startPositions.Add(slots[i].rectTransform.anchoredPosition);
            else
                startPositions.Add(Vector2.zero);
        }

        RectTransform chosenRect = (chosenIndex >= 0 && chosenIndex < slots.Count) ? slots[chosenIndex].rectTransform : null;
        Vector2 chosenStartPos = chosenRect != null ? chosenRect.anchoredPosition : Vector2.zero;
        Vector3 chosenStartScale = chosenRect != null ? chosenRect.localScale : Vector3.one;
        Vector3 chosenTargetScale = Vector3.one * chosenCardScale;

        Vector2 headerStartPos = headerRect != null ? headerRect.anchoredPosition : headerBasePos;
        Vector2 headerPushedPos = headerBasePos + Vector2.up * chosenBoxesPushOffset;
        Vector2 descStartPos = descRect != null ? descRect.anchoredPosition : descBasePos;
        Vector2 descPushedPos = descBasePos + Vector2.down * chosenBoxesPushOffset;

        if (chosenRect != null)
        {
            chosenRect.SetAsLastSibling();
        }

        float exitDur = Mathf.Max(0.01f, cardExitDuration);
        float centerDur = Mathf.Max(0.01f, chosenMoveToCenterDuration);
        float totalDur = Mathf.Max(exitDur, centerDur);
        float elapsed = 0f;

        while (elapsed < totalDur)
        {
            elapsed += Time.unscaledDeltaTime;

            float exitT = Mathf.Clamp01(elapsed / exitDur);
            float exitEased = exitT * exitT;

            for (int i = 0; i < slots.Count; i++)
            {
                if (i == chosenIndex || slots[i].rootObject == null || !slots[i].rootObject.activeSelf || slots[i].rectTransform == null)
                    continue;

                Vector2 endPos = slots[i].baseAnchoredPosition + Vector2.down * offscreenBottomOffset;
                slots[i].rectTransform.anchoredPosition = Vector2.Lerp(startPositions[i], endPos, exitEased);
            }

            float moveT = Mathf.Clamp01(elapsed / centerDur);
            float smoothMoveT = Mathf.SmoothStep(0f, 1f, moveT);

            if (chosenRect != null)
            {
                chosenRect.anchoredPosition = Vector2.Lerp(chosenStartPos, centerTargetPos, smoothMoveT);
                chosenRect.localScale = Vector3.Lerp(chosenStartScale, chosenTargetScale, smoothMoveT);
            }

            if (headerRect != null)
            {
                headerRect.anchoredPosition = Vector2.Lerp(headerStartPos, headerPushedPos, smoothMoveT);
            }

            if (descRect != null)
            {
                descRect.anchoredPosition = Vector2.Lerp(descStartPos, descPushedPos, smoothMoveT);
            }

            yield return null;
        }

        for (int i = 0; i < slots.Count; i++)
        {
            if (i != chosenIndex && slots[i].rootObject != null)
            {
                slots[i].rootObject.SetActive(false);
            }
        }

        if (chosenRect != null)
        {
            chosenRect.anchoredPosition = centerTargetPos;
            chosenRect.localScale = chosenTargetScale;
        }

        if (headerRect != null) headerRect.anchoredPosition = headerPushedPos;
        if (descRect != null) descRect.anchoredPosition = descPushedPos;

        onComplete?.Invoke();
    }

    private void CheckBothPlayersReady()
    {
        if (p1HasChosen && p2HasChosen && p1ConfirmCoroutine == null && p2ConfirmCoroutine == null && !isClosing)
        {
            closeSequenceCoroutine = StartCoroutine(CloseDraftAfterHoldRoutine());
        }
    }

    private IEnumerator CloseDraftAfterHoldRoutine()
    {
        isClosing = true;
        yield return new WaitForSecondsRealtime(postBothChosenHoldDuration);

        Vector2 p1HeaderCloseStart = p1HeaderRect != null ? p1HeaderRect.anchoredPosition : p1HeaderBasePos;
        Vector2 p2HeaderCloseStart = p2HeaderRect != null ? p2HeaderRect.anchoredPosition : p2HeaderBasePos;
        Vector2 p1DescCloseStart = p1DescRect != null ? p1DescRect.anchoredPosition : p1DescBasePos;
        Vector2 p2DescCloseStart = p2DescRect != null ? p2DescRect.anchoredPosition : p2DescBasePos;

        RectTransform p1ChosenRect = (p1Active && p1ChosenIndex >= 0 && p1ChosenIndex < player1Slots.Count) ? player1Slots[p1ChosenIndex].rectTransform : null;
        RectTransform p2ChosenRect = (p2Active && p2ChosenIndex >= 0 && p2ChosenIndex < player2Slots.Count) ? player2Slots[p2ChosenIndex].rectTransform : null;

        Vector2 p1ChosenStartPos = p1ChosenRect != null ? p1ChosenRect.anchoredPosition : Vector2.zero;
        Vector2 p2ChosenStartPos = p2ChosenRect != null ? p2ChosenRect.anchoredPosition : Vector2.zero;

        float exitDur = Mathf.Max(0.01f, backgroundFadeDuration * 0.8f);
        float divDur = Mathf.Max(0.01f, dividerFadeOutDuration);
        float totalDur = Mathf.Max(exitDur, divDur);
        float elapsed = 0f;

        while (elapsed < totalDur)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / exitDur);
            float easeOut = t * t;

            if (draftBackgroundPanel != null)
            {
                float alpha = Mathf.Lerp(targetBackgroundAlpha, 0f, t);
                SetGraphicAlpha(draftBackgroundPanel, alpha);
            }

            if (dividerImage != null && p1Active && p2Active)
            {
                float divT = Mathf.Clamp01(elapsed / divDur);
                float divAlpha = Mathf.Lerp(targetDividerAlpha, 0f, Mathf.SmoothStep(0f, 1f, divT));
                SetGraphicAlpha(dividerImage, divAlpha);
            }

            if (p1ChosenRect != null)
                p1ChosenRect.anchoredPosition = Vector2.Lerp(p1ChosenStartPos, p1ChosenStartPos + Vector2.down * offscreenBottomOffset, easeOut);
            if (p2ChosenRect != null)
                p2ChosenRect.anchoredPosition = Vector2.Lerp(p2ChosenStartPos, p2ChosenStartPos + Vector2.down * offscreenBottomOffset, easeOut);

            if (p1Active && p1HeaderRect != null)
                p1HeaderRect.anchoredPosition = Vector2.Lerp(p1HeaderCloseStart, p1HeaderBasePos + Vector2.up * offscreenTopOffset, easeOut);
            if (p2Active && p2HeaderRect != null)
                p2HeaderRect.anchoredPosition = Vector2.Lerp(p2HeaderCloseStart, p2HeaderBasePos + Vector2.up * offscreenTopOffset, easeOut);
            if (p1Active && p1DescRect != null)
                p1DescRect.anchoredPosition = Vector2.Lerp(p1DescCloseStart, p1DescBasePos + Vector2.down * offscreenBottomOffset, easeOut);
            if (p2Active && p2DescRect != null)
                p2DescRect.anchoredPosition = Vector2.Lerp(p2DescCloseStart, p2DescBasePos + Vector2.down * offscreenBottomOffset, easeOut);

            yield return null;
        }

        if (dividerImage != null)
        {
            SetGraphicAlpha(dividerImage, 0f);
        }

        SnapBoxesToBasePosition();

        GameManager.Instance?.CompleteCardDraft();
        if (draftPanel != null) draftPanel.SetActive(false);
        SetMapLocked(false);
        isClosing = false;
        closeSequenceCoroutine = null;
    }
}