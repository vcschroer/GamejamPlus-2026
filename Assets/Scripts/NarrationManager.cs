using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class NarrationManager : MonoBehaviour
{
    public static NarrationManager Instance { get; private set; }

    [System.Serializable]
    public class SubtitleLine
    {
        [TextArea(2, 4)]
        public string text;
        [Min(0.1f)]
        public float duration = 3f;
    }

    [System.Serializable]
    public class NarrationEntry
    {
        public string signalName;
        public string soundManagerName;
        public AudioClip directAudioClip;
        [Range(0f, 1f)] public float directVolume = 1f;
        public List<SubtitleLine> subtitles = new List<SubtitleLine>();
    }

    [Header("Referências de UI")]
    [SerializeField] private GameObject subtitlePanel;
    [SerializeField] private TMP_Text subtitleText;

    [Header("Áudio Direto (Opcional)")]
    [SerializeField] private AudioSource directAudioSource;

    [Header("Volume (3x Original)")]
    [SerializeField, Min(1)] private int narrationVolumeLayers = 3;
    [SerializeField, Min(1f)] private float directBoostMultiplier = 3f;

    [Header("Início Automático na Cena")]
    [SerializeField] private bool playOnStart = true;
    [SerializeField] private string startSignalName;
    [SerializeField] private float startDelay = 0.5f;

    [Header("Narrações desta Cena")]
    [SerializeField] private List<NarrationEntry> narrations = new List<NarrationEntry>();

    private Dictionary<string, NarrationEntry> narrationDictionary = new Dictionary<string, NarrationEntry>();
    private Coroutine currentNarrationCoroutine;
    private AudioSource boostAudioSource;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        if (directAudioSource == null)
        {
            directAudioSource = GetComponent<AudioSource>();
            if (directAudioSource == null)
            {
                directAudioSource = gameObject.AddComponent<AudioSource>();
            }
        }

        boostAudioSource = gameObject.AddComponent<AudioSource>();
        boostAudioSource.playOnAwake = false;
        boostAudioSource.outputAudioMixerGroup = directAudioSource.outputAudioMixerGroup;
        boostAudioSource.spatialBlend = directAudioSource.spatialBlend;

        narrationDictionary.Clear();
        foreach (NarrationEntry entry in narrations)
        {
            if (string.IsNullOrEmpty(entry.signalName)) continue;
            if (!narrationDictionary.ContainsKey(entry.signalName))
            {
                narrationDictionary.Add(entry.signalName, entry);
            }
        }

        HideSubtitle();
    }

    private void Start()
    {
        if (playOnStart && !string.IsNullOrEmpty(startSignalName))
        {
            StartCoroutine(PlayStartNarration());
        }
    }

    private IEnumerator PlayStartNarration()
    {
        if (startDelay > 0f)
        {
            yield return new WaitForSeconds(startDelay);
        }

        PlayNarration(startSignalName);
    }

    public void PlayNarration(string signalName)
    {
        if (string.IsNullOrEmpty(signalName)) return;

        if (!narrationDictionary.TryGetValue(signalName, out NarrationEntry entry))
        {
            Debug.LogWarning("NarrationManager: Sinal '" + signalName + "' não encontrado nesta cena.");
            return;
        }

        if (currentNarrationCoroutine != null)
        {
            StopCoroutine(currentNarrationCoroutine);
        }

        currentNarrationCoroutine = StartCoroutine(NarrationRoutine(entry));
    }

    public void StopNarration()
    {
        if (currentNarrationCoroutine != null)
        {
            StopCoroutine(currentNarrationCoroutine);
            currentNarrationCoroutine = null;
        }

        if (directAudioSource != null && directAudioSource.isPlaying)
        {
            directAudioSource.Stop();
        }

        if (boostAudioSource != null && boostAudioSource.isPlaying)
        {
            boostAudioSource.Stop();
        }

        HideSubtitle();
    }

    private IEnumerator NarrationRoutine(NarrationEntry entry)
    {
        int layers = Mathf.Max(1, narrationVolumeLayers);

        if (!string.IsNullOrEmpty(entry.soundManagerName) && SoundManager.Instance != null)
        {
            for (int i = 0; i < layers; i++)
            {
                SoundManager.Instance.PlaySound(entry.soundManagerName);
            }
        }
        else if (entry.directAudioClip != null && directAudioSource != null)
        {
            float baseVol = Mathf.Clamp01(entry.directVolume);
            float boostedTotal = baseVol * directBoostMultiplier;

            int fullOnes = Mathf.FloorToInt(boostedTotal);
            float remainder = boostedTotal - fullOnes;

            for (int i = 0; i < fullOnes; i++)
            {
                AudioSource targetSource = i == 0 ? directAudioSource : boostAudioSource;
                targetSource.PlayOneShot(entry.directAudioClip, 1f);
            }

            if (remainder > 0.001f && boostAudioSource != null)
            {
                boostAudioSource.PlayOneShot(entry.directAudioClip, remainder);
            }
        }

        if (entry.subtitles != null && entry.subtitles.Count > 0)
        {
            if (subtitlePanel != null) subtitlePanel.SetActive(true);

            foreach (SubtitleLine line in entry.subtitles)
            {
                if (subtitleText != null)
                {
                    subtitleText.text = line.text;
                }

                yield return new WaitForSeconds(Mathf.Max(0.1f, line.duration));
            }
        }

        HideSubtitle();
        currentNarrationCoroutine = null;
    }

    private void HideSubtitle()
    {
        if (subtitleText != null) subtitleText.text = string.Empty;
        if (subtitlePanel != null) subtitlePanel.SetActive(false);
    }
}