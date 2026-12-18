using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;

public class CreditsSequenceController : MonoBehaviour
{
    [Header("Créditos Subindo")]
    [SerializeField] private RectTransform creditsRect;
    [SerializeField] private float scrollSpeed = 55f;
    [SerializeField] private float endAnchoredY = 950f;
    [SerializeField] private float startDelay = 0.5f;

    [Header("Imagem Lateral")]
    [SerializeField] private Graphic sideImageGraphic;
    [SerializeField] private float sideImageFadeDuration = 0.8f;

    [Header("Encerramento")]
    [SerializeField] private RectTransform thankYouTextRect;
    [SerializeField] private TMP_Text thankYouText;
    [SerializeField] private RectTransform bottomImageRect;
    [SerializeField] private Graphic bottomImageGraphic;
    [SerializeField] private float endingScrollSpeed = 55f;
    [SerializeField] private float endingEndAnchoredY = 950f;
    [SerializeField] private float endingFadeInDuration = 0.6f;

    [Header("Retorno ao Menu")]
    [SerializeField] private string menuSceneName = "MainMenu";
    [SerializeField] private float waitBeforeReturnAllowed = 3f;
    [SerializeField] private bool allowKeyboardOrGamepadSubmit = true;

    private bool canReturnToMenu = false;
    private bool isLoadingMenu = false;

    private void Awake()
    {
        if (thankYouText != null) SetGraphicAlpha(thankYouText, 0f);
        if (bottomImageGraphic != null) SetGraphicAlpha(bottomImageGraphic, 0f);
    }

    private void Start()
    {
        StartCoroutine(PlayCreditsSequenceRoutine());
    }

    private void Update()
    {
        if (!canReturnToMenu || isLoadingMenu) return;

        bool clicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        bool submitted = false;

        if (allowKeyboardOrGamepadSubmit)
        {
            if (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame))
            {
                submitted = true;
            }
            if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame)
            {
                submitted = true;
            }
        }

        if (clicked || submitted)
        {
            ReturnToMenu();
        }
    }

    private IEnumerator PlayCreditsSequenceRoutine()
    {
        if (startDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(startDelay);
        }

        if (creditsRect != null)
        {
            while (creditsRect.anchoredPosition.y < endAnchoredY)
            {
                Vector2 pos = creditsRect.anchoredPosition;
                pos.y += scrollSpeed * Time.unscaledDeltaTime;
                creditsRect.anchoredPosition = pos;
                yield return null;
            }
        }

        yield return StartCoroutine(FadeOutSideImageRoutine());
        yield return StartCoroutine(ScrollEndingTogetherRoutine());

        if (waitBeforeReturnAllowed > 0f)
        {
            yield return new WaitForSecondsRealtime(waitBeforeReturnAllowed);
        }

        canReturnToMenu = true;
    }

    private IEnumerator FadeOutSideImageRoutine()
    {
        if (sideImageGraphic == null) yield break;

        float startAlpha = sideImageGraphic.color.a;
        float duration = Mathf.Max(0.01f, sideImageFadeDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            SetGraphicAlpha(sideImageGraphic, Mathf.Lerp(startAlpha, 0f, t));
            yield return null;
        }

        SetGraphicAlpha(sideImageGraphic, 0f);
        sideImageGraphic.gameObject.SetActive(false);
    }

    private IEnumerator ScrollEndingTogetherRoutine()
    {
        float fadeElapsed = 0f;
        float fadeDuration = Mathf.Max(0.01f, endingFadeInDuration);

        while (true)
        {
            float dt = Time.unscaledDeltaTime;

            if (fadeElapsed < fadeDuration)
            {
                fadeElapsed += dt;
                float a = Mathf.Clamp01(fadeElapsed / fadeDuration);
                if (thankYouText != null) SetGraphicAlpha(thankYouText, a);
                if (bottomImageGraphic != null) SetGraphicAlpha(bottomImageGraphic, a);
            }
            else
            {
                if (thankYouText != null) SetGraphicAlpha(thankYouText, 1f);
                if (bottomImageGraphic != null) SetGraphicAlpha(bottomImageGraphic, 1f);
            }

            float step = endingScrollSpeed * dt;
            bool reachedEnd = true;

            if (thankYouTextRect != null)
            {
                Vector2 pos = thankYouTextRect.anchoredPosition;
                if (pos.y < endingEndAnchoredY)
                {
                    pos.y = Mathf.Min(endingEndAnchoredY, pos.y + step);
                    thankYouTextRect.anchoredPosition = pos;
                    reachedEnd = false;
                }
            }

            if (bottomImageRect != null)
            {
                Vector2 pos = bottomImageRect.anchoredPosition;
                if (pos.y < endingEndAnchoredY)
                {
                    pos.y = Mathf.Min(endingEndAnchoredY, pos.y + step);
                    bottomImageRect.anchoredPosition = pos;
                    reachedEnd = false;
                }
            }

            if (reachedEnd && fadeElapsed >= fadeDuration)
            {
                break;
            }

            yield return null;
        }
    }

    public void ReturnToMenu()
    {
        if (isLoadingMenu) return;
        isLoadingMenu = true;

        SceneTransition transition = SceneTransition.Instance != null
            ? SceneTransition.Instance
            : FindFirstObjectByType<SceneTransition>();

        if (transition != null)
        {
            StartCoroutine(transition.PlayOutroAndDoAction(() =>
            {
                SceneManager.LoadScene(menuSceneName);
            }, SceneTransition.TransitionType.Curtains));
        }
        else
        {
            SceneManager.LoadScene(menuSceneName);
        }
    }

    private void SetGraphicAlpha(Graphic graphic, float alpha)
    {
        if (graphic == null) return;
        Color c = graphic.color;
        c.a = alpha;
        graphic.color = c;
    }
}