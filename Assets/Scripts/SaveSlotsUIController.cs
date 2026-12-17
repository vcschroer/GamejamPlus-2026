using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class SaveSlotsUIController : MonoBehaviour
{
    [System.Serializable]
    public class SaveSlotVisual
    {
        [Header("Botões do Slot")]
        public Button playOrCreateButton;
        public Button deleteButton;

        [Header("Textos Informativos")]
        public TMP_Text slotHeaderText;
        public TMP_Text statusText;
        public TMP_Text dateText;
    }

    [Header("Configuração dos 3 Slots")]
    [SerializeField] private List<SaveSlotVisual> slotsUI = new List<SaveSlotVisual>(3);

    [Header("Confirmação de Exclusão")]
    [SerializeField] private GameObject confirmDeletePanel;
    [SerializeField] private Button confirmDeleteYesButton;
    [SerializeField] private Button confirmDeleteNoButton;

    [Header("Efeito de Seleção (Controle / Mouse)")]
    [SerializeField] private float selectedScaleMultiplier = 1.08f;
    [SerializeField] private float scaleLerpSpeed = 14f;

    private int pendingDeleteSlotIndex = -1;
    private GameObject lastSelectedBeforeConfirm;
    private bool isStartingGame = false;

    private void OnEnable()
    {
        isStartingGame = false;
        if (confirmDeletePanel != null) confirmDeletePanel.SetActive(false);
        SetupConfirmButtons();
        RefreshAllSlots();
        StartCoroutine(SelectFirstSlotNextFrame());
    }

    private SceneTransition GetTransition()
    {
        return SceneTransition.Instance != null
            ? SceneTransition.Instance
            : FindFirstObjectByType<SceneTransition>();
    }

    private IEnumerator SelectFirstSlotNextFrame()
    {
        yield return null;
        SelectFirstAvailableButton();
    }

    private void SelectButton(Button btn)
    {
        if (btn == null || !btn.gameObject.activeInHierarchy || !btn.interactable) return;
        if (EventSystem.current == null) return;

        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(btn.gameObject);
    }

    private void SelectFirstAvailableButton()
    {
        for (int i = 0; i < slotsUI.Count; i++)
        {
            if (slotsUI[i].playOrCreateButton != null && slotsUI[i].playOrCreateButton.gameObject.activeInHierarchy)
            {
                SelectButton(slotsUI[i].playOrCreateButton);
                return;
            }
        }
    }

    private void EnsureScaleEffect(Button btn)
    {
        if (btn == null) return;

        UIButtonScaleOnSelect scaler = btn.GetComponent<UIButtonScaleOnSelect>();
        if (scaler == null)
        {
            scaler = btn.gameObject.AddComponent<UIButtonScaleOnSelect>();
        }
        scaler.Configure(selectedScaleMultiplier, scaleLerpSpeed);
    }

    private void SetupConfirmButtons()
    {
        if (confirmDeleteYesButton != null)
        {
            confirmDeleteYesButton.onClick.RemoveAllListeners();
            confirmDeleteYesButton.onClick.AddListener(ConfirmDeleteSlot);
            EnsureScaleEffect(confirmDeleteYesButton);
        }

        if (confirmDeleteNoButton != null)
        {
            confirmDeleteNoButton.onClick.RemoveAllListeners();
            confirmDeleteNoButton.onClick.AddListener(CancelDeleteSlot);
            EnsureScaleEffect(confirmDeleteNoButton);
        }
    }

    public void RefreshAllSlots()
    {
        for (int i = 0; i < slotsUI.Count; i++)
        {
            int slotIndex = i;
            SaveSlotVisual ui = slotsUI[i];
            SaveData data = GameManager.Instance != null ? GameManager.Instance.PeekSaveSlot(slotIndex) : null;

            EnsureScaleEffect(ui.playOrCreateButton);
            EnsureScaleEffect(ui.deleteButton);

            if (ui.slotHeaderText != null)
                ui.slotHeaderText.text = $"SLOT {slotIndex + 1}";

            if (data == null)
            {
                if (ui.statusText != null)
                    ui.statusText.text = "SAVE VAZIO";

                if (ui.dateText != null)
                    ui.dateText.text = "";

                if (ui.deleteButton != null)
                    ui.deleteButton.gameObject.SetActive(false);

                if (ui.playOrCreateButton != null)
                {
                    ui.playOrCreateButton.onClick.RemoveAllListeners();
                    ui.playOrCreateButton.onClick.AddListener(() => OnCreateNewSave(slotIndex));
                }
            }
            else
            {
                int bossesCount = data.completedNodes != null ? data.completedNodes.Count : 0;
                int p1Cards = data.player1CardIDs != null ? data.player1CardIDs.Count : 0;
                int p2Cards = data.player2CardIDs != null ? data.player2CardIDs.Count : 0;

                if (ui.statusText != null)
                    ui.statusText.text = $"BOSSES DERROTADOS: {bossesCount}                CARTAS P1: {p1Cards} • P2: {p2Cards}";

                if (ui.dateText != null)
                    ui.dateText.text = data.lastPlayedDate;

                if (ui.deleteButton != null)
                {
                    ui.deleteButton.gameObject.SetActive(true);
                    ui.deleteButton.onClick.RemoveAllListeners();
                    ui.deleteButton.onClick.AddListener(() => RequestDeleteSlot(slotIndex));
                }

                if (ui.playOrCreateButton != null)
                {
                    ui.playOrCreateButton.onClick.RemoveAllListeners();
                    ui.playOrCreateButton.onClick.AddListener(() => OnLoadExistingSave(slotIndex));
                }
            }
        }
    }

    private void OnCreateNewSave(int slotIndex)
    {
        if (isStartingGame) return;
        isStartingGame = true;

        SceneTransition transition = GetTransition();
        if (transition != null)
        {
            if (transition.IsTransitioning)
            {
                isStartingGame = false;
                return;
            }

            StartCoroutine(transition.PlayOutroAndDoAction(() =>
            {
                GameManager.Instance?.StartNewGame(slotIndex);
            }, SceneTransition.TransitionType.Curtains));
        }
        else
        {
            GameManager.Instance?.StartNewGame(slotIndex);
        }
    }

    private void OnLoadExistingSave(int slotIndex)
    {
        if (isStartingGame) return;
        isStartingGame = true;

        SceneTransition transition = GetTransition();
        if (transition != null)
        {
            if (transition.IsTransitioning)
            {
                isStartingGame = false;
                return;
            }

            StartCoroutine(transition.PlayOutroAndDoAction(() =>
            {
                GameManager.Instance?.LoadGame(slotIndex);
            }, SceneTransition.TransitionType.Curtains));
        }
        else
        {
            GameManager.Instance?.LoadGame(slotIndex);
        }
    }

    private void RequestDeleteSlot(int slotIndex)
    {
        if (isStartingGame) return;

        if (confirmDeletePanel == null)
        {
            GameManager.Instance?.DeleteSaveSlot(slotIndex);
            RefreshAllSlots();
            SelectFirstAvailableButton();
            return;
        }

        lastSelectedBeforeConfirm = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        pendingDeleteSlotIndex = slotIndex;
        confirmDeletePanel.SetActive(true);

        if (confirmDeleteNoButton != null)
            SelectButton(confirmDeleteNoButton);
        else if (confirmDeleteYesButton != null)
            SelectButton(confirmDeleteYesButton);
    }

    private void ConfirmDeleteSlot()
    {
        if (pendingDeleteSlotIndex >= 0)
        {
            GameManager.Instance?.DeleteSaveSlot(pendingDeleteSlotIndex);
            pendingDeleteSlotIndex = -1;
        }

        if (confirmDeletePanel != null) confirmDeletePanel.SetActive(false);
        RefreshAllSlots();
        SelectFirstAvailableButton();
    }

    private void CancelDeleteSlot()
    {
        pendingDeleteSlotIndex = -1;
        if (confirmDeletePanel != null) confirmDeletePanel.SetActive(false);

        if (lastSelectedBeforeConfirm != null && lastSelectedBeforeConfirm.activeInHierarchy && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(lastSelectedBeforeConfirm);
        }
        else
        {
            SelectFirstAvailableButton();
        }
    }
}

public class UIButtonScaleOnSelect : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
{
    private Vector3 baseScale;
    private float selectedMultiplier = 1.08f;
    private float lerpSpeed = 14f;
    private bool isSelected = false;
    private bool isHovered = false;
    private bool initialized = false;

    private void Awake()
    {
        if (!initialized)
        {
            baseScale = transform.localScale;
            initialized = true;
        }
    }

    private void OnEnable()
    {
        if (initialized)
        {
            transform.localScale = baseScale;
        }
        isSelected = false;
        isHovered = false;
    }

    public void Configure(float multiplier, float speed)
    {
        if (!initialized)
        {
            baseScale = transform.localScale;
            initialized = true;
        }
        selectedMultiplier = multiplier;
        lerpSpeed = speed;
    }

    private void Update()
    {
        Vector3 target = (isSelected || isHovered) ? baseScale * selectedMultiplier : baseScale;
        transform.localScale = Vector3.Lerp(transform.localScale, target, Time.unscaledDeltaTime * lerpSpeed);
    }

    public void OnSelect(BaseEventData eventData)
    {
        isSelected = true;
    }

    public void OnDeselect(BaseEventData eventData)
    {
        isSelected = false;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
    }
}