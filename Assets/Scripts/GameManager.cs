using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.SceneManagement;

[Serializable]
public class SaveData
{
    public int slotIndex = -1;
    public string mapSceneName = "Map";
    public string lastPlayedDate = "";

    public bool isTutorialCompleted = false;
    public string currentNodeId = "";
    public List<string> completedNodes = new List<string>();

    public int player1DeviceId = -1;
    public string player1DeviceName = "";
    public bool player1IsKeyboard = false;

    public int player2DeviceId = -1;
    public string player2DeviceName = "";
    public bool player2IsKeyboard = false;

    public List<string> player1CardIDs = new List<string>();
    public List<string> player2CardIDs = new List<string>();
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Configuração de Cenas e Nós")]
    [SerializeField] private string mainMenuSceneName;
    [SerializeField] private string tutorialSceneName;
    [SerializeField] private string tutorialNodeId;
    [SerializeField] private string startHomeNodeId;
    [SerializeField] private string defaultMapSceneName;

    [Header("Catálogo de Todas as Cartas do Jogo")]
    [SerializeField] private List<PowerUpCardData> allAvailableCards = new List<PowerUpCardData>();

    [Header("Estado Atual da Run")]
    public SaveData currentSave;
    public string activeBossNodeId { get; private set; }
    public bool pendingCardDraftAfterBoss { get; set; } = false;
    public string nextSceneAfterCutscene { get; private set; } = "";

    public InputDevice Player1Device { get; private set; }
    public InputDevice Player2Device { get; private set; }

    public string DefaultMapSceneName => defaultMapSceneName;

    private const string SAVE_FILE_TEMPLATE = "save_slot_{0}.json";

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void RegisterPlayerDevice(int playerNumber, InputDevice device)
    {
        if (device == null) return;
        EnsureFallbackSave();

        bool isKbOrMouse = device is Keyboard || device is Mouse;

        if (playerNumber == 1)
        {
            Player1Device = device;
            currentSave.player1DeviceId = device.deviceId;
            currentSave.player1DeviceName = device.displayName;
            currentSave.player1IsKeyboard = isKbOrMouse;
        }
        else if (playerNumber == 2)
        {
            Player2Device = device;
            currentSave.player2DeviceId = device.deviceId;
            currentSave.player2DeviceName = device.displayName;
            currentSave.player2IsKeyboard = isKbOrMouse;
        }

        SaveGame();
    }

    public int MatchPlayerNumberForDevices(ReadOnlyArray<InputDevice> devices)
    {
        if (devices.Count == 0) return -1;

        InputDevice savedP1 = GetDeviceForPlayer(1);
        InputDevice savedP2 = GetDeviceForPlayer(2);

        for (int i = 0; i < devices.Count; i++)
        {
            if (savedP1 != null && devices[i] == savedP1) return 1;
            if (savedP2 != null && devices[i] == savedP2) return 2;
        }

        bool incomingHasKbOrMouse = false;
        for (int i = 0; i < devices.Count; i++)
        {
            if (devices[i] is Keyboard || devices[i] is Mouse)
            {
                incomingHasKbOrMouse = true;
                break;
            }
        }

        if (currentSave != null)
        {
            if (incomingHasKbOrMouse)
            {
                if (currentSave.player1IsKeyboard) return 1;
                if (currentSave.player2IsKeyboard) return 2;
            }
            else
            {
                if (!currentSave.player1IsKeyboard && currentSave.player1DeviceId != -1) return 1;
                if (!currentSave.player2IsKeyboard && currentSave.player2DeviceId != -1) return 2;
            }
        }

        return -1;
    }

    public InputDevice GetDeviceForPlayer(int playerNumber)
    {
        InputDevice cached = playerNumber == 2 ? Player2Device : Player1Device;
        if (cached != null && cached.added) return cached;

        if (currentSave != null)
        {
            int savedId = playerNumber == 2 ? currentSave.player2DeviceId : currentSave.player1DeviceId;
            string savedName = playerNumber == 2 ? currentSave.player2DeviceName : currentSave.player1DeviceName;
            bool savedIsKb = playerNumber == 2 ? currentSave.player2IsKeyboard : currentSave.player1IsKeyboard;

            if (savedIsKb && Keyboard.current != null)
            {
                if (playerNumber == 2) Player2Device = Keyboard.current;
                else Player1Device = Keyboard.current;
                return Keyboard.current;
            }

            foreach (var dev in InputSystem.devices)
            {
                if (dev.deviceId == savedId)
                {
                    if (playerNumber == 2) Player2Device = dev;
                    else Player1Device = dev;
                    return dev;
                }
            }

            foreach (var dev in InputSystem.devices)
            {
                if (dev.displayName == savedName)
                {
                    if (playerNumber == 2 && dev != Player1Device)
                    {
                        Player2Device = dev;
                        return dev;
                    }
                    if (playerNumber == 1 && dev != Player2Device)
                    {
                        Player1Device = dev;
                        return dev;
                    }
                }
            }
        }

        return null;
    }

    public void StartNewGame(int slotIndex)
    {
        Player1Device = null;
        Player2Device = null;

        currentSave = new SaveData
        {
            slotIndex = slotIndex,
            mapSceneName = defaultMapSceneName,
            lastPlayedDate = DateTime.Now.ToString("dd/MM/yyyy HH:mm"),
            isTutorialCompleted = false,
            currentNodeId = startHomeNodeId,
            completedNodes = new List<string>(),
            player1CardIDs = new List<string>(),
            player2CardIDs = new List<string>()
        };

        pendingCardDraftAfterBoss = false;
        nextSceneAfterCutscene = "";
        activeBossNodeId = "";
        SaveGame();

        SceneManager.LoadScene(defaultMapSceneName);
    }

    public bool LoadGame(int slotIndex)
    {
        SaveData loaded = PeekSaveSlot(slotIndex);
        if (loaded == null) return false;

        currentSave = loaded;
        currentSave.slotIndex = slotIndex;
        Player1Device = null;
        Player2Device = null;

        pendingCardDraftAfterBoss = false;
        nextSceneAfterCutscene = "";
        activeBossNodeId = "";

        string targetMap = string.IsNullOrEmpty(currentSave.mapSceneName) ? defaultMapSceneName : currentSave.mapSceneName;
        SceneManager.LoadScene(targetMap);
        return true;
    }

    public void CompleteTutorialAndGoToMap(string overrideMapScene = "")
    {
        EnsureFallbackSave();

        currentSave.isTutorialCompleted = true;
        currentSave.currentNodeId = tutorialNodeId;

        if (!string.IsNullOrEmpty(tutorialNodeId) && !currentSave.completedNodes.Contains(tutorialNodeId))
        {
            currentSave.completedNodes.Add(tutorialNodeId);
        }

        string targetMap = !string.IsNullOrEmpty(overrideMapScene)
            ? overrideMapScene
            : (!string.IsNullOrEmpty(currentSave.mapSceneName) ? currentSave.mapSceneName : defaultMapSceneName);

        currentSave.mapSceneName = targetMap;
        pendingCardDraftAfterBoss = true;
        nextSceneAfterCutscene = "";
        SaveGame();

        SceneManager.LoadScene(targetMap);
    }

    public SaveData PeekSaveSlot(int slotIndex)
    {
        string path = GetSavePath(slotIndex);
        if (!File.Exists(path)) return null;

        try
        {
            string json = File.ReadAllText(path);
            return JsonUtility.FromJson<SaveData>(json);
        }
        catch
        {
            return null;
        }
    }

    public bool HasSaveInSlot(int slotIndex) => File.Exists(GetSavePath(slotIndex));

    public void DeleteSaveSlot(int slotIndex)
    {
        string path = GetSavePath(slotIndex);
        if (File.Exists(path)) File.Delete(path);

        if (currentSave != null && currentSave.slotIndex == slotIndex)
        {
            currentSave = null;
            Player1Device = null;
            Player2Device = null;
        }
    }

    public void SaveGame()
    {
        if (currentSave == null || currentSave.slotIndex < 0) return;

        currentSave.lastPlayedDate = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
        string json = JsonUtility.ToJson(currentSave, true);
        File.WriteAllText(GetSavePath(currentSave.slotIndex), json);
    }

    public void OnPartyDefeatedPermadeath()
    {
        if (currentSave != null && currentSave.slotIndex >= 0)
        {
            DeleteSaveSlot(currentSave.slotIndex);
        }

        currentSave = null;
        Player1Device = null;
        Player2Device = null;
        pendingCardDraftAfterBoss = false;
        nextSceneAfterCutscene = "";
        activeBossNodeId = "";

        SceneManager.LoadScene(mainMenuSceneName);
    }

    private string GetSavePath(int slotIndex)
    {
        return Path.Combine(Application.persistentDataPath, string.Format(SAVE_FILE_TEMPLATE, slotIndex));
    }

    public bool IsNodeCompleted(string nodeId)
    {
        return currentSave != null && !string.IsNullOrEmpty(nodeId) && currentSave.completedNodes.Contains(nodeId);
    }

    public bool AreAllNodesCompleted(List<string> nodeIds)
    {
        if (nodeIds == null || nodeIds.Count == 0) return true;
        if (currentSave == null) return false;

        foreach (string id in nodeIds)
        {
            if (string.IsNullOrEmpty(id)) continue;
            if (!currentSave.completedNodes.Contains(id))
            {
                return false;
            }
        }

        return true;
    }

    public bool TryEnterMapNode(string nodeId, string targetSceneName)
    {
        EnsureFallbackSave();

        if (IsNodeCompleted(nodeId))
        {
            return false;
        }

        activeBossNodeId = nodeId;
        currentSave.currentNodeId = nodeId;
        pendingCardDraftAfterBoss = false;
        SaveGame();

        SceneManager.LoadScene(targetSceneName);
        return true;
    }

    public void OnBossDefeated(string nextSceneFromBoss, string mapSceneAfterCutscene = "")
    {
        EnsureFallbackSave();

        if (!string.IsNullOrEmpty(activeBossNodeId))
        {
            currentSave.currentNodeId = activeBossNodeId;
            if (!currentSave.completedNodes.Contains(activeBossNodeId))
            {
                currentSave.completedNodes.Add(activeBossNodeId);
            }
            if (activeBossNodeId == tutorialNodeId)
            {
                currentSave.isTutorialCompleted = true;
            }
        }

        string targetMap = !string.IsNullOrEmpty(mapSceneAfterCutscene)
            ? mapSceneAfterCutscene
            : (!string.IsNullOrEmpty(currentSave.mapSceneName) ? currentSave.mapSceneName : defaultMapSceneName);

        currentSave.mapSceneName = targetMap;
        nextSceneAfterCutscene = targetMap;
        pendingCardDraftAfterBoss = true;
        SaveGame();

        SceneManager.LoadScene(nextSceneFromBoss);
    }

    public string ConsumeNextSceneAfterCutscene(string fallbackScene)
    {
        string target = !string.IsNullOrEmpty(nextSceneAfterCutscene)
            ? nextSceneAfterCutscene
            : (!string.IsNullOrEmpty(fallbackScene) ? fallbackScene : defaultMapSceneName);

        nextSceneAfterCutscene = "";
        return target;
    }

    public List<string> GetPlayerCardList(int playerNumber)
    {
        EnsureFallbackSave();
        return playerNumber == 2 ? currentSave.player2CardIDs : currentSave.player1CardIDs;
    }

    public List<PowerUpCardData> DrawRandomCardsForPlayer(int playerNumber, int count = 3, bool allowDuplicates = true)
    {
        List<PowerUpCardData> pool = new List<PowerUpCardData>(allAvailableCards);
        List<string> ownedIDs = GetPlayerCardList(playerNumber);

        pool.RemoveAll(c => c == null);

        if (!allowDuplicates && ownedIDs != null)
        {
            pool.RemoveAll(c => ownedIDs.Contains(c.cardID));
        }

        List<PowerUpCardData> drawn = new List<PowerUpCardData>();
        int draws = Mathf.Min(count, pool.Count);

        for (int i = 0; i < draws; i++)
        {
            int randIndex = UnityEngine.Random.Range(0, pool.Count);
            drawn.Add(pool[randIndex]);
            pool.RemoveAt(randIndex);
        }

        return drawn;
    }

    public void SelectPowerUpCardForPlayer(int playerNumber, PowerUpCardData chosenCard)
    {
        EnsureFallbackSave();

        if (chosenCard != null && !string.IsNullOrEmpty(chosenCard.cardID))
        {
            List<string> targetList = GetPlayerCardList(playerNumber);
            targetList.Add(chosenCard.cardID);
        }

        SaveGame();
        ApplyPowerUpsToAllPlayersInScene();
    }

    public int GetCardCountForPlayer(int playerNumber, PowerUpType type)
    {
        List<string> ownedIDs = GetPlayerCardList(playerNumber);
        int count = 0;

        foreach (string id in ownedIDs)
        {
            PowerUpCardData card = allAvailableCards.Find(c => c != null && c.cardID == id);
            if (card != null && card.powerUpType == type)
            {
                count++;
            }
        }

        return count;
    }

    public void ApplyPowerUpsToAllPlayersInScene()
    {
        PlayerCore[] players = FindObjectsByType<PlayerCore>(FindObjectsSortMode.None);
        foreach (PlayerCore p in players)
        {
            ApplyPowerUpsToPlayer(p.gameObject);
        }
    }

    public void ApplyPowerUpsToPlayer(GameObject playerObject)
    {
        if (playerObject == null) return;
        EnsureFallbackSave();

        PlayerCore core = playerObject.GetComponent<PlayerCore>();
        int playerNumber = (core != null && core.ID == PlayerCore.PlayerID.Player2) ? 2 : 1;

        List<string> ownedIDs = GetPlayerCardList(playerNumber);

        int bonusHealth = 0;
        int bonusJumps = 0;
        bool hasInvulnerableDash = false;
        float invulnerableDashCooldown = 2.5f;

        foreach (string id in ownedIDs)
        {
            PowerUpCardData card = allAvailableCards.Find(c => c != null && c.cardID == id);
            if (card == null) continue;

            switch (card.powerUpType)
            {
                case PowerUpType.ExtraHealth:
                    bonusHealth += Mathf.Max(1, card.intValue);
                    break;

                case PowerUpType.ExtraJump:
                    bonusJumps += Mathf.Max(1, card.intValue);
                    break;

                case PowerUpType.InvulnerableDash:
                    hasInvulnerableDash = true;
                    invulnerableDashCooldown = card.cooldownValue > 0f ? card.cooldownValue : 2.5f;
                    break;
            }
        }

        PlayerHealth health = playerObject.GetComponent<PlayerHealth>();
        if (health != null && !health.isTutorialMode)
        {
            health.ApplyExtraHealthBonus(bonusHealth);
        }

        PlayerMovement movement = playerObject.GetComponent<PlayerMovement>();
        if (movement != null)
        {
            movement.ApplyPowerUpModifiers(bonusJumps, hasInvulnerableDash, invulnerableDashCooldown);
        }
    }

    public void CompleteCardDraft()
    {
        pendingCardDraftAfterBoss = false;
        SaveGame();
    }

    private void EnsureFallbackSave()
    {
        if (currentSave == null)
        {
            currentSave = new SaveData { slotIndex = 0, mapSceneName = defaultMapSceneName };
        }
    }
}