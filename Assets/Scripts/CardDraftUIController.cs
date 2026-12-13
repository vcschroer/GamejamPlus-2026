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
        public Image artworkImage;
        public TMP_Text titleText;
        public TMP_Text descriptionText;
    }

    [Header("Painel Geral")]
    [SerializeField] private GameObject draftPanel;
    [SerializeField] private OverworldPlayer overworldPlayer;
    [SerializeField] private CanvasGroup mapCanvasGroup;
    [SerializeField] private float stickDeadzone = 0.5f;

    [Header("Efeito Visual de Hover")]
    [SerializeField] private float selectedScale = 1.12f;
    [SerializeField] private float scaleLerpSpeed = 14f;

    [Header("Cartas do Player 1")]
    [SerializeField] private GameObject player1ReadyBadge;
    [SerializeField] private List<CardSlotUI> player1Slots = new List<CardSlotUI>(3);

    [Header("Cartas do Player 2")]
    [SerializeField] private GameObject player2ReadyBadge;
    [SerializeField] private List<CardSlotUI> player2Slots = new List<CardSlotUI>(3);

    private List<PowerUpCardData> p1OfferedCards = new List<PowerUpCardData>();
    private List<PowerUpCardData> p2OfferedCards = new List<PowerUpCardData>();

    private int p1SelectedIndex = 0;
    private int p2SelectedIndex = 0;
    private bool p1HasChosen = false;
    private bool p2HasChosen = false;

    private bool p1StickNeutral = true;
    private bool p2StickNeutral = true;

    private GameObject savedMapSelectedObject;

    public bool IsDraftOpen => draftPanel != null && draftPanel.activeSelf;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (overworldPlayer == null)
            overworldPlayer = FindFirstObjectByType<OverworldPlayer>();

        RegisterPointerTargets(1, player1Slots);
        RegisterPointerTargets(2, player2Slots);

        if (GameManager.Instance != null && GameManager.Instance.pendingCardDraftAfterBoss)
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

    public void OpenDraftForBothPlayers()
    {
        if (GameManager.Instance == null) return;

        p1OfferedCards = GameManager.Instance.DrawRandomCardsForPlayer(1, player1Slots.Count, allowDuplicates: true);
        p2OfferedCards = GameManager.Instance.DrawRandomCardsForPlayer(2, player2Slots.Count, allowDuplicates: true);

        if (p1OfferedCards.Count == 0 && p2OfferedCards.Count == 0)
        {
            GameManager.Instance.CompleteCardDraft();
            SetMapLocked(false);
            if (draftPanel != null) draftPanel.SetActive(false);
            return;
        }

        p1HasChosen = p1OfferedCards.Count == 0;
        p2HasChosen = p2OfferedCards.Count == 0;
        p1SelectedIndex = 0;
        p2SelectedIndex = 0;

        SetMapLocked(true);
        if (draftPanel != null) draftPanel.SetActive(true);

        if (player1ReadyBadge != null) player1ReadyBadge.SetActive(p1HasChosen);
        if (player2ReadyBadge != null) player2ReadyBadge.SetActive(p2HasChosen);

        PopulateSlots(player1Slots, p1OfferedCards);
        PopulateSlots(player2Slots, p2OfferedCards);

        UpdateHighlightVisuals(player1Slots, p1SelectedIndex, p1HasChosen);
        UpdateHighlightVisuals(player2Slots, p2SelectedIndex, p2HasChosen);
    }

    private void SetMapLocked(bool locked)
    {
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
        if (draftPanel == null || !draftPanel.activeSelf) return;

        AnimateHoverScale(player1Slots, p1SelectedIndex, p1HasChosen);
        AnimateHoverScale(player2Slots, p2SelectedIndex, p2HasChosen);

        if (!p1HasChosen && p1OfferedCards.Count > 0)
        {
            InputDevice p1Device = ResolvePlayerDevice(1);
            HandlePlayerDeviceInput(p1Device, ref p1SelectedIndex, p1OfferedCards.Count, ref p1StickNeutral, () =>
            {
                ConfirmPlayerChoice(1, p1SelectedIndex);
            }, () =>
            {
                UpdateHighlightVisuals(player1Slots, p1SelectedIndex, false);
            });
        }

        if (!p2HasChosen && p2OfferedCards.Count > 0)
        {
            InputDevice p2Device = ResolvePlayerDevice(2);
            HandlePlayerDeviceInput(p2Device, ref p2SelectedIndex, p2OfferedCards.Count, ref p2StickNeutral, () =>
            {
                ConfirmPlayerChoice(2, p2SelectedIndex);
            }, () =>
            {
                UpdateHighlightVisuals(player2Slots, p2SelectedIndex, false);
            });
        }
    }

    private InputDevice ResolvePlayerDevice(int playerNumber)
    {
        if (GameManager.Instance != null)
        {
            InputDevice saved = GameManager.Instance.GetDeviceForPlayer(playerNumber);
            if (saved != null) return saved;
        }

        if (playerNumber == 1)
        {
            if (Keyboard.current != null) return Keyboard.current;
            if (Gamepad.all.Count > 0) return Gamepad.all[0];
        }
        else if (playerNumber == 2)
        {
            if (Gamepad.all.Count > 1) return Gamepad.all[1];
            if (Gamepad.all.Count > 0) return Gamepad.all[0];
        }

        return null;
    }

    private bool CanPlayerUseMouse(int playerNumber)
    {
        InputDevice dev = ResolvePlayerDevice(playerNumber);
        return dev is Keyboard || dev is Mouse;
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
        if (draftPanel == null || !draftPanel.activeSelf) return;
        if (!CanPlayerUseMouse(playerNumber)) return;

        if (playerNumber == 1 && !p1HasChosen && slotIndex >= 0 && slotIndex < p1OfferedCards.Count)
        {
            if (p1SelectedIndex != slotIndex)
            {
                p1SelectedIndex = slotIndex;
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("UI_Move");
                UpdateHighlightVisuals(player1Slots, p1SelectedIndex, false);
            }
        }
        else if (playerNumber == 2 && !p2HasChosen && slotIndex >= 0 && slotIndex < p2OfferedCards.Count)
        {
            if (p2SelectedIndex != slotIndex)
            {
                p2SelectedIndex = slotIndex;
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("UI_Move");
                UpdateHighlightVisuals(player2Slots, p2SelectedIndex, false);
            }
        }
    }

    public void OnCardClickedByMouse(int playerNumber, int slotIndex)
    {
        if (draftPanel == null || !draftPanel.activeSelf) return;
        if (!CanPlayerUseMouse(playerNumber)) return;

        if (playerNumber == 1 && !p1HasChosen)
        {
            p1SelectedIndex = slotIndex;
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySound("UI_Confirm");
            ConfirmPlayerChoice(1, slotIndex);
        }
        else if (playerNumber == 2 && !p2HasChosen)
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

    private void PopulateSlots(List<CardSlotUI> slots, List<PowerUpCardData> cards)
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

                if (slots[i].artworkImage != null)
                    slots[i].artworkImage.sprite = card.cardArtwork != null ? card.cardArtwork : card.icon;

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

    private void ConfirmPlayerChoice(int playerNumber, int chosenIndex)
    {
        if (playerNumber == 1)
        {
            if (p1HasChosen || chosenIndex < 0 || chosenIndex >= p1OfferedCards.Count) return;

            p1HasChosen = true;
            GameManager.Instance?.SelectPowerUpCardForPlayer(1, p1OfferedCards[chosenIndex]);

            LockPlayerCards(player1Slots, chosenIndex);
            if (player1ReadyBadge != null) player1ReadyBadge.SetActive(true);
        }
        else if (playerNumber == 2)
        {
            if (p2HasChosen || chosenIndex < 0 || chosenIndex >= p2OfferedCards.Count) return;

            p2HasChosen = true;
            GameManager.Instance?.SelectPowerUpCardForPlayer(2, p2OfferedCards[chosenIndex]);

            LockPlayerCards(player2Slots, chosenIndex);
            if (player2ReadyBadge != null) player2ReadyBadge.SetActive(true);
        }

        if (p1HasChosen && p2HasChosen)
        {
            GameManager.Instance?.CompleteCardDraft();
            if (draftPanel != null) draftPanel.SetActive(false);
            SetMapLocked(false);
        }
    }

    private void LockPlayerCards(List<CardSlotUI> slots, int chosenIndex)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].selectionHighlight != null)
                slots[i].selectionHighlight.SetActive(false);

            if (slots[i].rootObject != null)
            {
                slots[i].rootObject.transform.localScale = Vector3.one;
                if (i != chosenIndex)
                    slots[i].rootObject.SetActive(false);
            }
        }
    }
}