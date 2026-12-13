using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using System.Collections;

public class CutsceneManager : MonoBehaviour
{
    [Header("Configuração dos Quadros")]
    [SerializeField] private Image[] cutsceneImages;

    [Header("Configurações de Tempo e Cena")]
    [SerializeField] private float lockoutTime = 3f;
    [SerializeField] private string mapSceneName = "Map";
    [SerializeField] private bool marksTutorialAsCompleted = false;
    [SerializeField] private float curlDuration = 0.5f;

    private int currentIndex = 0;
    private bool canAdvance = false;
    private bool isTransitioning = false;

    private Material[] pageMaterials;

    private void Start()
    {
        if (cutsceneImages == null || cutsceneImages.Length == 0) return;

        pageMaterials = new Material[cutsceneImages.Length];

        for (int i = 0; i < cutsceneImages.Length; i++)
        {
            if (cutsceneImages[i] != null)
            {
                pageMaterials[i] = new Material(cutsceneImages[i].material);
                cutsceneImages[i].material = pageMaterials[i];

                pageMaterials[i].SetFloat("_Progress", 0f);
                cutsceneImages[i].gameObject.SetActive(i == 0);
            }
        }

        StartCoroutine(CutsceneRoutine());
    }

    private IEnumerator CutsceneRoutine()
    {
        while (currentIndex < cutsceneImages.Length)
        {
            canAdvance = false;
            float timer = 0f;

            while (timer < lockoutTime)
            {
                timer += Time.deltaTime;
                yield return null;
            }

            canAdvance = true;

            while (!CheckAnyInputPressed())
            {
                yield return null;
            }

            if (currentIndex < cutsceneImages.Length - 1)
            {
                yield return StartCoroutine(AnimatePageCurl(pageMaterials[currentIndex], cutsceneImages[currentIndex], cutsceneImages[currentIndex + 1]));
                currentIndex++;
            }
            else
            {
                break;
            }
        }

        if (GameManager.Instance != null)
        {
            if (marksTutorialAsCompleted)
            {
                GameManager.Instance.CompleteTutorialAndGoToMap(mapSceneName);
            }
            else
            {
                string destination = GameManager.Instance.ConsumeNextSceneAfterCutscene(mapSceneName);
                SceneManager.LoadScene(destination);
            }
        }
        else
        {
            SceneManager.LoadScene(mapSceneName);
        }
    }

    private bool CheckAnyInputPressed()
    {
        if (isTransitioning) return false;

        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
            return true;

        if (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame))
            return true;

        if (Gamepad.current != null)
        {
            if (Gamepad.current.buttonSouth.wasPressedThisFrame ||
                Gamepad.current.buttonNorth.wasPressedThisFrame ||
                Gamepad.current.buttonEast.wasPressedThisFrame ||
                Gamepad.current.buttonWest.wasPressedThisFrame ||
                Gamepad.current.leftShoulder.wasPressedThisFrame ||
                Gamepad.current.rightShoulder.wasPressedThisFrame ||
                Gamepad.current.startButton.wasPressedThisFrame ||
                Gamepad.current.selectButton.wasPressedThisFrame)
            {
                return true;
            }
        }

        return false;
    }

    private IEnumerator AnimatePageCurl(Material currentMat, Image currentImg, Image nextImg)
    {
        isTransitioning = true;

        nextImg.gameObject.SetActive(true);
        currentImg.transform.SetAsLastSibling();

        float elapsed = 0f;
        currentMat.SetFloat("_Progress", 0f);

        while (elapsed < curlDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / curlDuration);

            currentMat.SetFloat("_Progress", t);
            yield return null;
        }

        currentMat.SetFloat("_Progress", 1f);
        currentImg.gameObject.SetActive(false);

        isTransitioning = false;
    }
}