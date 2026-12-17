using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Linq;

public class SceneTransition : MonoBehaviour
{
    public enum TransitionType
    {
        Default = 0,
        Curtains = 1
    }

    [Header("Tipo de Transição Ativa")]
    [SerializeField] private TransitionType transitionType = TransitionType.Curtains;

    [Header("Início de Cena")]
    [SerializeField] private bool playIntroOnEverySceneLoad = true;
    [SerializeField] private bool pauseGameDuringIntro = true;

    [Header("Transição Padrão")]
    [SerializeField] private Image transitionImage;
    [SerializeField] private float frameRate = 0.03f;
    [SerializeField] private string resourcesFolderName = "Transitions";

    [Header("Transição de Cortinas")]
    [SerializeField] private Image firstCurtainImage;
    [SerializeField] private Image secondCurtainImage;
    [SerializeField] private float curtainFrameRate = 0.03f;
    [SerializeField] private float secondCurtainDelay = 0.12f;
    [SerializeField] private string curtainsResourcesFolderName = "Transitions";
    [SerializeField] private Sprite[] curtainFramesOverride;

    [Header("Bounce ao Abrir as Cortinas")]
    [SerializeField] private bool enableOpenBounce = true;
    [SerializeField] private float openBounceAngle = 3.5f;
    [SerializeField] private float openBounceDuration = 0.35f;
    [SerializeField] private float openBounceOscillations = 1.5f;
    [SerializeField] private float openBounceDamping = 4f;

    [Header("Vento das Cortinas (Somente Frame 0)")]
    [SerializeField] private bool enableCurtainWind = true;
    [SerializeField] private float curtainWindSpeed = 0.7f;
    [SerializeField] private float curtainWindAngle = 0.9f;

    private Sprite[] transitionFrames;
    private Sprite[] curtainFrames;

    private Quaternion firstCurtainInitialRotation = Quaternion.identity;
    private Quaternion secondCurtainInitialRotation = Quaternion.identity;

    private bool isTransitioning = false;
    public bool IsTransitioning => isTransitioning;

    private float windClock = 0f;
    private float savedTimeScale = 1f;
    private bool isGamePausedByTransition = false;
    private static bool shouldPlayIntro = false;
    private static TransitionType activeTransitionType = TransitionType.Curtains;

    public static SceneTransition Instance;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadAndSortFrames();
            CacheCurtainInitialRotations();

            if (transitionImage != null)
                transitionImage.gameObject.SetActive(false);

            activeTransitionType = transitionType;
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        RestoreTimeScaleIfPaused();
    }

    private void Update()
    {
        AnimateCurtainsWind();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance != this) return;

        if (playIntroOnEverySceneLoad || shouldPlayIntro)
        {
            TransitionType typeToPlay = shouldPlayIntro ? activeTransitionType : transitionType;
            shouldPlayIntro = false;
            StopAllCoroutines();

            if (typeToPlay == TransitionType.Curtains)
                StartCoroutine(PlayCurtainsIntroAnimation());
            else
                StartCoroutine(PlayIntroAnimation());
        }
        else
        {
            isTransitioning = false;
            RestoreTimeScaleIfPaused();
            if (transitionImage != null)
                transitionImage.gameObject.SetActive(false);
            SetCurtainsToIdleState();
        }
    }

    private void PauseGameForIntro()
    {
        if (!pauseGameDuringIntro || isGamePausedByTransition) return;
        savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        isGamePausedByTransition = true;
    }

    private void RestoreTimeScaleIfPaused()
    {
        if (!isGamePausedByTransition) return;
        Time.timeScale = savedTimeScale;
        isGamePausedByTransition = false;
    }

    private void CacheCurtainInitialRotations()
    {
        if (firstCurtainImage != null)
            firstCurtainInitialRotation = firstCurtainImage.rectTransform.localRotation;

        if (secondCurtainImage != null)
            secondCurtainInitialRotation = secondCurtainImage.rectTransform.localRotation;
    }

    private void LoadAndSortFrames()
    {
        Sprite[] loadedFrames = Resources.LoadAll<Sprite>(resourcesFolderName);
        transitionFrames = SortSpritesByTrailingNumber(loadedFrames);

        if (curtainFramesOverride != null && curtainFramesOverride.Length > 0)
        {
            curtainFrames = curtainFramesOverride;
        }
        else if (!string.IsNullOrEmpty(curtainsResourcesFolderName))
        {
            Sprite[] loadedCurtains = Resources.LoadAll<Sprite>(curtainsResourcesFolderName);
            curtainFrames = SortSpritesByTrailingNumber(loadedCurtains);
        }
    }

    private Sprite[] SortSpritesByTrailingNumber(Sprite[] sprites)
    {
        return sprites.OrderBy(sprite =>
        {
            string name = sprite.name;
            int underscoreIndex = name.LastIndexOf('_');
            if (underscoreIndex >= 0 && int.TryParse(name.Substring(underscoreIndex + 1), out int number))
            {
                return number;
            }
            return 0;
        }).ThenBy(sprite => sprite.name).ToArray();
    }

    private void SetCurtainsToIdleState()
    {
        Sprite idleSprite = (curtainFrames != null && curtainFrames.Length > 0) ? curtainFrames[0] : null;
        windClock = 0f;

        if (firstCurtainImage != null)
        {
            firstCurtainImage.gameObject.SetActive(true);
            firstCurtainImage.raycastTarget = false;
            firstCurtainImage.rectTransform.localRotation = firstCurtainInitialRotation;
            if (idleSprite != null) firstCurtainImage.sprite = idleSprite;
        }

        if (secondCurtainImage != null)
        {
            secondCurtainImage.gameObject.SetActive(true);
            secondCurtainImage.raycastTarget = false;
            secondCurtainImage.rectTransform.localRotation = secondCurtainInitialRotation;
            if (idleSprite != null) secondCurtainImage.sprite = idleSprite;
        }
    }

    private void SetCurtainsToClosedState()
    {
        Sprite closedSprite = (curtainFrames != null && curtainFrames.Length > 0) ? curtainFrames[curtainFrames.Length - 1] : null;
        windClock = 0f;

        if (firstCurtainImage != null)
        {
            firstCurtainImage.gameObject.SetActive(true);
            firstCurtainImage.raycastTarget = true;
            firstCurtainImage.rectTransform.localRotation = firstCurtainInitialRotation;
            if (closedSprite != null) firstCurtainImage.sprite = closedSprite;
        }

        if (secondCurtainImage != null)
        {
            secondCurtainImage.gameObject.SetActive(true);
            secondCurtainImage.raycastTarget = true;
            secondCurtainImage.rectTransform.localRotation = secondCurtainInitialRotation;
            if (closedSprite != null) secondCurtainImage.sprite = closedSprite;
        }
    }

    private bool IsOnFrameZero(Image curtainImage)
    {
        if (curtainImage == null || curtainFrames == null || curtainFrames.Length == 0) return false;
        return curtainImage.sprite == curtainFrames[0];
    }

    private void AnimateCurtainsWind()
    {
        if (isTransitioning) return;

        bool canWind = enableCurtainWind && IsOnFrameZero(firstCurtainImage) && IsOnFrameZero(secondCurtainImage);

        if (!canWind)
        {
            windClock = 0f;
            if (firstCurtainImage != null) firstCurtainImage.rectTransform.localRotation = firstCurtainInitialRotation;
            if (secondCurtainImage != null) secondCurtainImage.rectTransform.localRotation = secondCurtainInitialRotation;
            return;
        }

        windClock += Time.unscaledDeltaTime;
        float zRotation = Mathf.Sin(windClock * curtainWindSpeed) * curtainWindAngle;

        if (firstCurtainImage != null && firstCurtainImage.gameObject.activeInHierarchy)
            firstCurtainImage.rectTransform.localRotation = firstCurtainInitialRotation * Quaternion.Euler(0f, 0f, zRotation);

        if (secondCurtainImage != null && secondCurtainImage.gameObject.activeInHierarchy)
            secondCurtainImage.rectTransform.localRotation = secondCurtainInitialRotation * Quaternion.Euler(0f, 0f, zRotation);
    }

    private IEnumerator PlayOpenBounceRoutine(Image targetImage, Quaternion baseRotation, float directionSign)
    {
        if (!enableOpenBounce || openBounceDuration <= 0f || Mathf.Approximately(openBounceAngle, 0f))
        {
            targetImage.rectTransform.localRotation = baseRotation;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < openBounceDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / openBounceDuration);
            float decay = Mathf.Exp(-openBounceDamping * t);
            float wave = Mathf.Sin(t * openBounceOscillations * Mathf.PI * 2f);
            float angle = directionSign * openBounceAngle * decay * wave;
            targetImage.rectTransform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, angle);
            yield return null;
        }

        targetImage.rectTransform.localRotation = baseRotation;
    }

    public IEnumerator PlayOutroAndDoAction(System.Action onTransitionFinished)
    {
        yield return PlayOutroAndDoAction(onTransitionFinished, transitionType);
    }

    public IEnumerator PlayOutroAndDoAction(System.Action onTransitionFinished, TransitionType type)
    {
        activeTransitionType = type;
        shouldPlayIntro = true;

        if (type == TransitionType.Curtains)
        {
            yield return StartCoroutine(PlayCurtainsOutroAnimation());
        }
        else
        {
            isTransitioning = true;
            if (transitionImage != null && transitionFrames != null && transitionFrames.Length > 0)
            {
                transitionImage.gameObject.SetActive(true);

                for (int i = 0; i < transitionFrames.Length; i++)
                {
                    transitionImage.sprite = transitionFrames[i];
                    yield return new WaitForSecondsRealtime(frameRate);
                }
            }
        }

        onTransitionFinished?.Invoke();
    }

    public IEnumerator PlayCurtainsCloseSwapAndOpen(System.Action onCurtainsClosed)
    {
        if (curtainFrames == null || curtainFrames.Length == 0)
        {
            onCurtainsClosed?.Invoke();
            yield break;
        }

        yield return StartCoroutine(PlayCurtainsOutroAnimation());
        onCurtainsClosed?.Invoke();
        yield return StartCoroutine(PlayCurtainsIntroAnimation());
    }

    private IEnumerator PlayIntroAnimation()
    {
        isTransitioning = true;
        PauseGameForIntro();

        if (transitionImage != null && transitionFrames != null && transitionFrames.Length > 0)
        {
            transitionImage.gameObject.SetActive(true);

            for (int i = transitionFrames.Length - 1; i >= 0; i--)
            {
                transitionImage.sprite = transitionFrames[i];
                yield return new WaitForSecondsRealtime(frameRate);
            }

            transitionImage.gameObject.SetActive(false);
        }

        RestoreTimeScaleIfPaused();
        isTransitioning = false;
    }

    private IEnumerator PlayCurtainsOutroAnimation()
    {
        isTransitioning = true;
        windClock = 0f;

        if (firstCurtainImage != null)
        {
            firstCurtainImage.raycastTarget = true;
            firstCurtainImage.rectTransform.localRotation = firstCurtainInitialRotation;
        }
        if (secondCurtainImage != null)
        {
            secondCurtainImage.raycastTarget = true;
            secondCurtainImage.rectTransform.localRotation = secondCurtainInitialRotation;
        }

        if (curtainFrames == null || curtainFrames.Length == 0)
        {
            isTransitioning = false;
            yield break;
        }

        bool firstDone = firstCurtainImage == null;
        bool secondDone = secondCurtainImage == null;

        if (firstCurtainImage != null)
        {
            firstCurtainImage.gameObject.SetActive(true);
            StartCoroutine(PlaySingleCurtainRoutine(firstCurtainImage, true, 0f, firstCurtainInitialRotation, 1f, () => firstDone = true));
        }

        if (secondCurtainImage != null)
        {
            secondCurtainImage.gameObject.SetActive(true);
            StartCoroutine(PlaySingleCurtainRoutine(secondCurtainImage, true, secondCurtainDelay, secondCurtainInitialRotation, -1f, () => secondDone = true));
        }

        yield return new WaitUntil(() => firstDone && secondDone);
    }

    private IEnumerator PlayCurtainsIntroAnimation()
    {
        isTransitioning = true;
        PauseGameForIntro();

        if (curtainFrames == null || curtainFrames.Length == 0)
        {
            SetCurtainsToIdleState();
            RestoreTimeScaleIfPaused();
            isTransitioning = false;
            yield break;
        }

        SetCurtainsToClosedState();

        bool firstDone = firstCurtainImage == null;
        bool secondDone = secondCurtainImage == null;

        if (firstCurtainImage != null)
        {
            firstCurtainImage.gameObject.SetActive(true);
            StartCoroutine(PlaySingleCurtainRoutine(firstCurtainImage, false, 0f, firstCurtainInitialRotation, 1f, () => firstDone = true));
        }

        if (secondCurtainImage != null)
        {
            secondCurtainImage.gameObject.SetActive(true);
            StartCoroutine(PlaySingleCurtainRoutine(secondCurtainImage, false, secondCurtainDelay, secondCurtainInitialRotation, -1f, () => secondDone = true));
        }

        yield return new WaitUntil(() => firstDone && secondDone);

        SetCurtainsToIdleState();
        RestoreTimeScaleIfPaused();
        isTransitioning = false;
    }

    private IEnumerator PlaySingleCurtainRoutine(Image targetImage, bool closing, float startDelay, Quaternion baseRotation, float bounceDirection, System.Action onComplete)
    {
        if (startDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(startDelay);
        }

        if (closing)
        {
            for (int i = 0; i < curtainFrames.Length; i++)
            {
                targetImage.sprite = curtainFrames[i];
                yield return new WaitForSecondsRealtime(curtainFrameRate);
            }
        }
        else
        {
            for (int i = curtainFrames.Length - 1; i >= 0; i--)
            {
                targetImage.sprite = curtainFrames[i];
                yield return new WaitForSecondsRealtime(curtainFrameRate);
            }

            yield return StartCoroutine(PlayOpenBounceRoutine(targetImage, baseRotation, bounceDirection));
        }

        onComplete?.Invoke();
    }
}