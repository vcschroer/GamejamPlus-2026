using System.Collections;
using UnityEngine;
using UnityEngine.UI;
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

    [Header("Animação do Título")]
    [SerializeField] private RectTransform titleImage;
    [SerializeField] private float titleFloatAmplitude = 15f;
    [SerializeField] private float titleFloatSpeed = 2f;

    [Header("Texto de Clique para Jogar")]
    [SerializeField] private Graphic pressAnyKeyGraphic;
    [SerializeField] private float pressAnyKeyFadeDuration = 0.6f;

    private bool canPressAnyKey = false;
    private bool isTransitioning = false;
    private Vector2 titleBasePos;
    private bool titlePosCached = false;
    private float targetPressAnyKeyAlpha = 1f;
    private Coroutine fadeTextCoroutine;

    private void Awake()
    {
        if (titleImage != null)
        {
            titleBasePos = titleImage.anchoredPosition;
            titlePosCached = true;
        }

        if (pressAnyKeyGraphic != null)
        {
            targetPressAnyKeyAlpha = pressAnyKeyGraphic.color.a > 0.01f ? pressAnyKeyGraphic.color.a : 1f;
            SetGraphicAlpha(pressAnyKeyGraphic, 0f);
        }
    }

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

        if (pressAnyKeyGraphic != null)
        {
            if (fadeTextCoroutine != null) StopCoroutine(fadeTextCoroutine);
            SetGraphicAlpha(pressAnyKeyGraphic, 0f);
        }

        SceneTransition transition = GetTransition();
        if (transition != null)
        {
            yield return new WaitUntil(() => !transition.IsTransitioning);
        }

        yield return new WaitForSecondsRealtime(delayBeforeAcceptInput);
        canPressAnyKey = true;

        if (pressAnyKeyGraphic != null)
        {
            if (fadeTextCoroutine != null) StopCoroutine(fadeTextCoroutine);
            fadeTextCoroutine = StartCoroutine(FadeGraphicIn(pressAnyKeyGraphic, targetPressAnyKeyAlpha, pressAnyKeyFadeDuration));
        }
    }

    private IEnumerator FadeGraphicIn(Graphic graphic, float targetAlpha, float duration)
    {
        float dur = Mathf.Max(0.01f, duration);
        float elapsed = 0f;

        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            SetGraphicAlpha(graphic, Mathf.Lerp(0f, targetAlpha, Mathf.SmoothStep(0f, 1f, t)));
            yield return null;
        }

        SetGraphicAlpha(graphic, targetAlpha);
        fadeTextCoroutine = null;
    }

    private void SetGraphicAlpha(Graphic graphic, float alpha)
    {
        if (graphic == null) return;
        Color c = graphic.color;
        c.a = alpha;
        graphic.color = c;
    }

    private void Update()
    {
        AnimateTitleFloat();

        if (!canPressAnyKey || isTransitioning || IsSceneTransitionBusy()) return;

        if (mainMenuPanel != null && mainMenuPanel.activeInHierarchy && AnyInputPressed())
        {
            OpenOptionsWithCurtains();
        }
    }

    private void AnimateTitleFloat()
    {
        if (titleImage == null) return;

        if (!titlePosCached)
        {
            titleBasePos = titleImage.anchoredPosition;
            titlePosCached = true;
        }

        float offsetY = Mathf.Sin(Time.unscaledTime * titleFloatSpeed) * titleFloatAmplitude;
        titleImage.anchoredPosition = new Vector2(titleBasePos.x, titleBasePos.y + offsetY);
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