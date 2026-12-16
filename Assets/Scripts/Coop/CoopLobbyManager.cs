using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(PlayerInputManager))]
public class CoopLobbyManager : MonoBehaviour
{
    [Header("Pontos de Spawn")]
    [SerializeField] private Transform player1Spawn;
    [SerializeField] private Transform player2Spawn;

    [Header("Configuração de Tutorial")]
    [SerializeField] private string tutorialSceneName = "Tutorial Game";

    [Header("Debug / Teste")]
    [SerializeField] private bool allowSinglePlayerTest = false;

    public bool AllowSinglePlayerTest => allowSinglePlayerTest;

    private PlayerInputManager inputManager;
    private List<PlayerInput> joinedPlayers = new List<PlayerInput>();

    private void Awake()
    {
        inputManager = GetComponent<PlayerInputManager>();
    }

    private void OnEnable()
    {
        if (inputManager != null)
        {
            inputManager.onPlayerJoined += OnPlayerJoined;
            inputManager.onPlayerLeft += OnPlayerLeft;
        }
    }

    private void OnDisable()
    {
        if (inputManager != null)
        {
            inputManager.onPlayerJoined -= OnPlayerJoined;
            inputManager.onPlayerLeft -= OnPlayerLeft;
        }
    }

    private void OnPlayerJoined(PlayerInput playerInput)
    {
        joinedPlayers.Add(playerInput);
        bool isTutorialScene = SceneManager.GetActiveScene().name == tutorialSceneName;

        int resolvedPlayerNumber = ResolvePlayerNumber(playerInput, isTutorialScene);

        PlayerCore playerCore = playerInput.GetComponent<PlayerCore>();
        if (playerCore != null)
        {
            PlayerCore.PlayerID targetID = resolvedPlayerNumber == 2
                ? PlayerCore.PlayerID.Player2
                : PlayerCore.PlayerID.Player1;

            playerCore.SetPlayerID(targetID);
        }

        Transform targetSpawn = resolvedPlayerNumber == 2 ? player2Spawn : player1Spawn;
        if (targetSpawn != null)
        {
            playerInput.transform.position = targetSpawn.position;
            Rigidbody2D rb = playerInput.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.position = targetSpawn.position;
                rb.linearVelocity = Vector2.zero;
            }
            Physics2D.SyncTransforms();
        }

        InputDevice primaryDevice = GetPrimaryDevice(playerInput);

        if (isTutorialScene)
        {
            PlayerMovement playerMovement = playerInput.GetComponent<PlayerMovement>();
            if (playerMovement != null)
            {
                playerMovement.isTutorialMode = true;
            }

            if (GameManager.Instance != null && primaryDevice != null)
            {
                GameManager.Instance.RegisterPlayerDevice(resolvedPlayerNumber, primaryDevice);
            }
        }
        else if (GameManager.Instance != null)
        {
            if (primaryDevice != null && GameManager.Instance.GetDeviceForPlayer(resolvedPlayerNumber) == null)
            {
                GameManager.Instance.RegisterPlayerDevice(resolvedPlayerNumber, primaryDevice);
            }

            GameManager.Instance.ApplyPowerUpsToPlayer(playerInput.gameObject);
        }

        int requiredPlayers = allowSinglePlayerTest ? 1 : 2;
        if (joinedPlayers.Count >= requiredPlayers)
        {
            inputManager.DisableJoining();
        }
    }

    private int ResolvePlayerNumber(PlayerInput playerInput, bool isTutorialScene)
    {
        if (joinedPlayers.Count > 1)
        {
            PlayerCore firstCore = joinedPlayers[0].GetComponent<PlayerCore>();
            if (firstCore != null)
            {
                return firstCore.ID == PlayerCore.PlayerID.Player1 ? 2 : 1;
            }
        }

        if (!isTutorialScene && GameManager.Instance != null)
        {
            int matchedFromSave = GameManager.Instance.MatchPlayerNumberForDevices(playerInput.devices);
            if (matchedFromSave == 1 || matchedFromSave == 2)
            {
                return matchedFromSave;
            }
        }

        return joinedPlayers.Count;
    }

    private InputDevice GetPrimaryDevice(PlayerInput playerInput)
    {
        if (playerInput == null || playerInput.devices.Count == 0) return null;

        for (int i = 0; i < playerInput.devices.Count; i++)
        {
            if (playerInput.devices[i] is Keyboard || playerInput.devices[i] is Gamepad)
            {
                return playerInput.devices[i];
            }
        }

        return playerInput.devices[0];
    }

    private void OnPlayerLeft(PlayerInput playerInput)
    {
        if (joinedPlayers.Contains(playerInput))
        {
            joinedPlayers.Remove(playerInput);
            inputManager.EnableJoining();
        }
    }
}