using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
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

    [Header("Confirmação de Exclusão (Opcional)")]
    [SerializeField] private GameObject confirmDeletePanel;
    [SerializeField] private Button confirmDeleteYesButton;
    [SerializeField] private Button confirmDeleteNoButton;

    private int pendingDeleteSlotIndex = -1;

    private void OnEnable()
    {
        if (confirmDeletePanel != null) confirmDeletePanel.SetActive(false);
        SetupConfirmButtons();
        RefreshAllSlots();
    }

    private void SetupConfirmButtons()
    {
        if (confirmDeleteYesButton != null)
        {
            confirmDeleteYesButton.onClick.RemoveAllListeners();
            confirmDeleteYesButton.onClick.AddListener(ConfirmDeleteSlot);
        }

        if (confirmDeleteNoButton != null)
        {
            confirmDeleteNoButton.onClick.RemoveAllListeners();
            confirmDeleteNoButton.onClick.AddListener(CancelDeleteSlot);
        }
    }

    public void RefreshAllSlots()
    {
        for (int i = 0; i < slotsUI.Count; i++)
        {
            int slotIndex = i;
            SaveSlotVisual ui = slotsUI[i];
            SaveData data = GameManager.Instance != null ? GameManager.Instance.PeekSaveSlot(slotIndex) : null;

            if (ui.slotHeaderText != null)
                ui.slotHeaderText.text = $"SLOT {slotIndex + 1}";

            if (data == null)
            {
                if (ui.statusText != null)
                    ui.statusText.text = "Vazio — Clique para Iniciar Novo Jogo";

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
                    ui.statusText.text = $"Chefes: {bossesCount}  |  Cartas P1: {p1Cards} • P2: {p2Cards}";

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
        if (GameManager.Instance != null)
        {
            GameManager.Instance.StartNewGame(slotIndex);
        }
    }

    private void OnLoadExistingSave(int slotIndex)
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.LoadGame(slotIndex);
        }
    }

    private void RequestDeleteSlot(int slotIndex)
    {
        if (confirmDeletePanel == null)
        {
            GameManager.Instance?.DeleteSaveSlot(slotIndex);
            RefreshAllSlots();
            return;
        }

        pendingDeleteSlotIndex = slotIndex;
        confirmDeletePanel.SetActive(true);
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
    }

    private void CancelDeleteSlot()
    {
        pendingDeleteSlotIndex = -1;
        if (confirmDeletePanel != null) confirmDeletePanel.SetActive(false);
    }
}