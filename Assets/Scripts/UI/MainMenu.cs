using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

public class MainMenu : MonoBehaviour
{
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject optionsPanel;
    [SerializeField] private float delayBeforeAcceptInput = 1f;

    private bool canPressAnyKey = false;
    private bool isTransitioning = false;

    private void Start()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (optionsPanel != null) optionsPanel.SetActive(false);

        StartCoroutine(EnableAnyKeyRoutine());
    }

    private SceneTransition GetTransition()
    {
        return SceneTransition.Instance != null
            ? SceneTransition.Instance
            : FindFirstObjectByType<SceneTransition>();
    }

    private bool IsSceneTransitionBusy()
    {
        SceneTransition transition = GetTransition();
        return transition != null && transition.IsTransitioning;
    }

    private IEnumerator EnableAnyKeyRoutine()
    {
        canPressAnyKey = false;

        SceneTransition transition = GetTransition();
        if (transition != null)
        {
            yield return new WaitUntil(() => !transition.IsTransitioning);
        }

        yield return new WaitForSecondsRealtime(delayBeforeAcceptInput);
        canPressAnyKey = true;
    }

    private void Update()
    {
        if (!canPressAnyKey || isTransitioning || IsSceneTransitionBusy()) return;

        if (mainMenuPanel != null && mainMenuPanel.activeInHierarchy && AnyInputPressed())
        {
            OpenOptionsWithCurtains();
        }
    }

    private bool AnyInputPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
            return true;

        if (Mouse.current != null && (
            Mouse.current.leftButton.wasPressedThisFrame ||
            Mouse.current.rightButton.wasPressedThisFrame ||
            Mouse.current.middleButton.wasPressedThisFrame))
            return true;

        if (Gamepad.current != null)
        {
            foreach (InputControl control in Gamepad.current.allControls)
            {
                if (control is ButtonControl button && !button.synthetic && button.wasPressedThisFrame)
                    return true;
            }
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.anyKeyDown || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            return true;
#endif

        return false;
    }

    public void OpenOptionsWithCurtains()
    {
        if (isTransitioning || IsSceneTransitionBusy()) return;
        isTransitioning = true;
        canPressAnyKey = false;

        SceneTransition transition = GetTransition();

        if (transition != null)
        {
            StartCoroutine(OpenOptionsRoutine(transition));
        }
        else
        {
            OpenOptions();
            isTransitioning = false;
        }
    }

    private IEnumerator OpenOptionsRoutine(SceneTransition transition)
    {
        yield return StartCoroutine(transition.PlayCurtainsCloseSwapAndOpen(() =>
        {
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (optionsPanel != null) optionsPanel.SetActive(true);
        }));

        isTransitioning = false;
    }

    public void PlayGame(string levelName)
    {
        if (isTransitioning || IsSceneTransitionBusy()) return;
        isTransitioning = true;

        SceneTransition transition = GetTransition();

        if (transition != null)
        {
            StartCoroutine(transition.PlayOutroAndDoAction(() =>
            {
                SceneManager.LoadScene(levelName);
            }, SceneTransition.TransitionType.Curtains));
        }
        else
        {
            SceneManager.LoadScene(levelName);
        }
    }

    public void OpenOptions()
    {
        if (isTransitioning || IsSceneTransitionBusy()) return;
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (optionsPanel != null) optionsPanel.SetActive(true);
    }

    public void CloseOptions()
    {
        if (isTransitioning || IsSceneTransitionBusy()) return;
        if (optionsPanel != null) optionsPanel.SetActive(false);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        isTransitioning = false;
        StartCoroutine(EnableAnyKeyRoutine());
    }

    public void QuitGame()
    {
        if (isTransitioning || IsSceneTransitionBusy()) return;
        Application.Quit();
    }
}