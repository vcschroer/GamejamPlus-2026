using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;

public class TutorialManager : MonoBehaviour
{
    [System.Serializable]
    public class TutorialStage
    {
        public GameObject stageGameObject;
    }

    [SerializeField] private List<TutorialStage> tutorialStages = new List<TutorialStage>();
    [SerializeField] private float fadeDuration = 0.5f;
    [SerializeField] private float loadNextSceneDelay = 2f;

    [SerializeField] private GameObject bombPrefab;
    [SerializeField] private BossController bossController;

    [Header("Texto de Vitória do Tutorial")]
    [SerializeField] private GameObject tutorialVictoryTextObject;

    private enum TutorialStep { ConnectPlayers, Move, Jump, Dash, BombPass, BossStagger, Completed }
    private TutorialStep currentStep = TutorialStep.ConnectPlayers;

    private bool bombSpawned = false;
    private bool bombPassed = false;
    private bool bossStaggerHit = false;

    private void Start()
    {
        for (int i = 0; i < tutorialStages.Count; i++)
        {
            if (tutorialStages[i].stageGameObject != null)
            {
                tutorialStages[i].stageGameObject.SetActive(i == 0);
                SetObjectAlpha(tutorialStages[i].stageGameObject, i == 0 ? 1f : 0f);
            }
        }

        if (tutorialVictoryTextObject != null)
        {
            tutorialVictoryTextObject.SetActive(false);
        }

        if (bossController != null)
        {
            bossController.gameObject.SetActive(false);
        }

        ResetAllPlayersActionFlags();
    }

    private void Update()
    {
        EnforceCurrentStepFlagsOnly();
        CheckTutorialProgress();
    }

    private void ResetAllPlayersActionFlags()
    {
        PlayerMovement[] playersMovement = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        foreach (var p in playersMovement)
        {
            if (p != null)
            {
                p.tutorialMoved = false;
                p.tutorialJumped = false;
                p.tutorialDashed = false;
            }
        }
    }

    private void EnforceCurrentStepFlagsOnly()
    {
        PlayerMovement[] playersMovement = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        foreach (var p in playersMovement)
        {
            if (p == null) continue;

            if (currentStep != TutorialStep.Move) p.tutorialMoved = false;
            if (currentStep != TutorialStep.Jump) p.tutorialJumped = false;
            if (currentStep != TutorialStep.Dash) p.tutorialDashed = false;
        }
    }

    private void CheckTutorialProgress()
    {
        PlayerMovement[] playersMovement = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        PlayerCore[] playersCore = FindObjectsByType<PlayerCore>(FindObjectsSortMode.None);

        switch (currentStep)
        {
            case TutorialStep.ConnectPlayers:
                if (playersCore.Length >= 2)
                {
                    AdvanceToStep(TutorialStep.Move);
                }
                break;

            case TutorialStep.Move:
                if (playersMovement.Length < 2) break;
                bool movedCompleted = true;
                foreach (var p in playersMovement)
                {
                    if (!p.tutorialMoved)
                    {
                        movedCompleted = false;
                        break;
                    }
                }
                if (movedCompleted)
                {
                    AdvanceToStep(TutorialStep.Jump);
                }
                break;

            case TutorialStep.Jump:
                if (playersMovement.Length < 2) break;
                bool jumpedCompleted = true;
                foreach (var p in playersMovement)
                {
                    if (!p.tutorialJumped)
                    {
                        jumpedCompleted = false;
                        break;
                    }
                }
                if (jumpedCompleted)
                {
                    AdvanceToStep(TutorialStep.Dash);
                }
                break;

            case TutorialStep.Dash:
                if (playersMovement.Length < 2) break;
                bool dashedCompleted = true;
                foreach (var p in playersMovement)
                {
                    if (!p.tutorialDashed)
                    {
                        dashedCompleted = false;
                        break;
                    }
                }
                if (dashedCompleted)
                {
                    AdvanceToStep(TutorialStep.BombPass);
                }
                break;

            case TutorialStep.BombPass:
                if (!bombSpawned && bombPrefab != null && playersCore.Length > 0)
                {
                    PlayerCore randomPlayer = playersCore[Random.Range(0, playersCore.Length)];
                    GameObject spawnedBomb = Instantiate(bombPrefab, randomPlayer.transform.position, Quaternion.identity);

                    BombCore bombComponent = spawnedBomb.GetComponent<BombCore>();
                    if (bombComponent != null)
                    {
                        bombComponent.PickUp(randomPlayer.transform);
                    }

                    bombSpawned = true;
                }

                if (bombPassed)
                {
                    AdvanceToStep(TutorialStep.BossStagger);
                }
                break;

            case TutorialStep.BossStagger:
                if (bossController != null && !bossController.gameObject.activeSelf)
                {
                    bossController.gameObject.SetActive(true);
                }
                break;
        }
    }

    public void NotifyBombPassedBetweenPlayers()
    {
        if (currentStep == TutorialStep.BombPass)
        {
            bombPassed = true;
        }
    }

    public void NotifyBossHitByBombInStagger()
    {
        if (currentStep == TutorialStep.BossStagger && !bossStaggerHit)
        {
            bossStaggerHit = true;
            AdvanceToStep(TutorialStep.Completed);
        }
    }

    private void AdvanceToStep(TutorialStep nextStep)
    {
        int previousIndex = (int)currentStep;
        currentStep = nextStep;
        int currentIndex = (int)currentStep;

        ResetAllPlayersActionFlags();

        StartCoroutine(TransitionStepRoutine(previousIndex, currentIndex));
    }

    private string GetDestinationSceneFromBoss()
    {
        if (bossController != null)
        {
            BossCore bossCore = bossController.GetComponent<BossCore>();
            if (bossCore != null && !string.IsNullOrEmpty(bossCore.NextSceneAfterBoss))
            {
                return bossCore.NextSceneAfterBoss;
            }
        }

        return GameManager.Instance != null ? GameManager.Instance.DefaultMapSceneName : "Map";
    }

    private IEnumerator TransitionStepRoutine(int prevIndex, int currIndex)
    {
        if (prevIndex < tutorialStages.Count && tutorialStages[prevIndex].stageGameObject != null)
        {
            yield return StartCoroutine(FadeObjectAlpha(tutorialStages[prevIndex].stageGameObject, 1f, 0f));
            tutorialStages[prevIndex].stageGameObject.SetActive(false);
        }

        if (currIndex < tutorialStages.Count && tutorialStages[currIndex].stageGameObject != null)
        {
            GameObject nextObj = tutorialStages[currIndex].stageGameObject;
            nextObj.SetActive(true);
            SetObjectAlpha(nextObj, 0f);
            yield return StartCoroutine(FadeObjectAlpha(nextObj, 0f, 1f));
        }

        if (currIndex >= tutorialStages.Count)
        {
            if (tutorialVictoryTextObject != null)
            {
                tutorialVictoryTextObject.SetActive(true);
                SetObjectAlpha(tutorialVictoryTextObject, 0f);
                yield return StartCoroutine(FadeObjectAlpha(tutorialVictoryTextObject, 0f, 1f));
            }

            yield return new WaitForSeconds(loadNextSceneDelay);

            string destinationScene = GetDestinationSceneFromBoss();

            if (SceneTransition.Instance != null)
            {
                yield return StartCoroutine(SceneTransition.Instance.PlayOutroAndDoAction(() =>
                {
                    if (GameManager.Instance != null)
                        GameManager.Instance.CompleteTutorialAndGoToMap(destinationScene);
                    else
                        SceneManager.LoadScene(destinationScene);
                }));
            }
            else
            {
                if (GameManager.Instance != null)
                    GameManager.Instance.CompleteTutorialAndGoToMap(destinationScene);
                else
                    SceneManager.LoadScene(destinationScene);
            }
        }
    }

    private void SetObjectAlpha(GameObject obj, float alpha)
    {
        if (obj == null) return;

        Graphic[] graphics = obj.GetComponentsInChildren<Graphic>();
        foreach (Graphic g in graphics)
        {
            Color c = g.color;
            c.a = alpha;
            g.color = c;
        }

        SpriteRenderer[] sprites = obj.GetComponentsInChildren<SpriteRenderer>();
        foreach (SpriteRenderer s in sprites)
        {
            Color c = s.color;
            c.a = alpha;
            s.color = c;
        }
    }

    private IEnumerator FadeObjectAlpha(GameObject obj, float startAlpha, float endAlpha)
    {
        if (obj == null) yield break;

        Graphic[] graphics = obj.GetComponentsInChildren<Graphic>();
        SpriteRenderer[] sprites = obj.GetComponentsInChildren<SpriteRenderer>();

        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float currentAlpha = Mathf.Lerp(startAlpha, endAlpha, elapsed / fadeDuration);

            foreach (Graphic g in graphics)
            {
                if (g != null)
                {
                    Color c = g.color;
                    c.a = currentAlpha;
                    g.color = c;
                }
            }

            foreach (SpriteRenderer s in sprites)
            {
                if (s != null)
                {
                    Color c = s.color;
                    c.a = currentAlpha;
                    s.color = c;
                }
            }

            yield return null;
        }

        SetObjectAlpha(obj, endAlpha);
    }
}