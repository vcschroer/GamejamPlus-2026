using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class VoleiObjectiveTextController : MonoBehaviour
{
    [Header("Cena e Texto")]
    [SerializeField] private string targetSceneName = "Volei";
    [SerializeField] private TextMeshProUGUI objectiveText;
    [SerializeField] private GameObject connectTextObject;
    [SerializeField, TextArea] private string defaultInstructionText = "Jogue a bola para o lado adversário sem deixar cair no seu chão!";

    [Header("Fade do Texto")]
    [SerializeField] private float fadeInDuration = 0.35f;
    [SerializeField] private float fadeOutDuration = 0.35f;
    [SerializeField] private float minThrowSpeedToDetect = 0.5f;

    private CoopLobbyManager lobbyManager;
    private BombCore trackedBomb;
    private bool objectiveShown = false;
    private bool wasBombHeld = false;
    private bool dismissed = false;
    private Coroutine fadeRoutine;

    private void Awake()
    {
        if (SceneManager.GetActiveScene().name != targetSceneName)
        {
            gameObject.SetActive(false);
            return;
        }

        if (objectiveText == null)
        {
            objectiveText = GetComponent<TextMeshProUGUI>();
        }

        if (objectiveText != null)
        {
            if (!string.IsNullOrEmpty(defaultInstructionText))
            {
                objectiveText.text = defaultInstructionText;
            }

            SetTextAlpha(0f);
            objectiveText.gameObject.SetActive(false);
        }

        if (connectTextObject == null)
        {
            WaitPlayersAndFadeOutText waitText = FindFirstObjectByType<WaitPlayersAndFadeOutText>(FindObjectsInactive.Include);
            if (waitText != null)
            {
                connectTextObject = waitText.gameObject;
            }
        }

        lobbyManager = FindFirstObjectByType<CoopLobbyManager>();
    }

    private void Update()
    {
        if (dismissed) return;
        if (SceneManager.GetActiveScene().name != targetSceneName) return;

        if (!objectiveShown)
        {
            if (AreRequiredPlayersConnected() && IsConnectTextFinished())
            {
                objectiveShown = true;
                trackedBomb = FindFirstObjectByType<BombCore>();
                if (trackedBomb != null)
                {
                    wasBombHeld = trackedBomb.IsHeld;
                }

                ShowObjectiveText();
            }
            return;
        }

        if (trackedBomb == null)
        {
            trackedBomb = FindFirstObjectByType<BombCore>();
            if (trackedBomb != null)
            {
                wasBombHeld = trackedBomb.IsHeld;
            }
            return;
        }

        bool isHeldNow = trackedBomb.IsHeld;

        if (wasBombHeld && !isHeldNow)
        {
            DismissObjectiveText();
            return;
        }

        if (!isHeldNow)
        {
            Rigidbody2D rb = trackedBomb.GetComponent<Rigidbody2D>();
            if (rb != null && rb.linearVelocity.magnitude >= minThrowSpeedToDetect)
            {
                DismissObjectiveText();
                return;
            }
        }

        wasBombHeld = isHeldNow;
    }

    private bool IsConnectTextFinished()
    {
        return connectTextObject == null || !connectTextObject.activeInHierarchy;
    }

    private bool AreRequiredPlayersConnected()
    {
        if (lobbyManager == null)
        {
            lobbyManager = FindFirstObjectByType<CoopLobbyManager>();
        }

        int requiredPlayers = (lobbyManager != null && lobbyManager.AllowSinglePlayerTest) ? 1 : 2;
        int connectedCount = FindObjectsByType<PlayerCore>(FindObjectsSortMode.None).Length;

        if (connectedCount < requiredPlayers)
        {
            int taggedCount = GameObject.FindGameObjectsWithTag("Player").Length;
            if (taggedCount > connectedCount)
            {
                connectedCount = taggedCount;
            }
        }

        return connectedCount >= requiredPlayers;
    }

    public void ShowObjectiveText()
    {
        if (objectiveText == null || dismissed) return;

        objectiveText.gameObject.SetActive(true);

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeTextRoutine(0f, 1f, fadeInDuration, disableOnFinish: false));
    }

    public void DismissObjectiveText()
    {
        if (dismissed) return;
        dismissed = true;

        if (objectiveText == null) return;

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeTextRoutine(objectiveText.color.a, 0f, fadeOutDuration, disableOnFinish: true));
    }

    private IEnumerator FadeTextRoutine(float startAlpha, float targetAlpha, float duration, bool disableOnFinish)
    {
        if (duration <= 0f)
        {
            SetTextAlpha(targetAlpha);
            if (disableOnFinish) objectiveText.gameObject.SetActive(false);
            fadeRoutine = null;
            yield break;
        }

        float elapsed = 0f;
        SetTextAlpha(startAlpha);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            SetTextAlpha(Mathf.Lerp(startAlpha, targetAlpha, t));
            yield return null;
        }

        SetTextAlpha(targetAlpha);
        if (disableOnFinish)
        {
            objectiveText.gameObject.SetActive(false);
        }

        fadeRoutine = null;
    }

    private void SetTextAlpha(float alpha)
    {
        if (objectiveText == null) return;
        Color c = objectiveText.color;
        c.a = alpha;
        objectiveText.color = c;
    }
}