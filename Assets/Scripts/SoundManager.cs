using System.Collections.Generic;
using UnityEngine;

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("Audio Source para Efeitos (SFX)")]
    [SerializeField] private AudioSource sfxAudioSource;

    [Header("Banco de Sons (SFX)")]
    [SerializeField]
    private List<SoundData> soundList =
        new List<SoundData>();

    [System.Serializable]
    public struct SoundData
    {
        public string soundName;
        public AudioClip clip;

        [Range(0f, 1f)]
        public float volume;
    }

    private Dictionary<string, SoundData> soundDictionary =
        new Dictionary<string, SoundData>();

    private Dictionary<string, List<SoundData>> variantGroups =
        new Dictionary<string, List<SoundData>>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        if (sfxAudioSource == null)
        {
            sfxAudioSource = GetComponent<AudioSource>();

            if (sfxAudioSource == null)
                sfxAudioSource = gameObject.AddComponent<AudioSource>();
        }

        soundDictionary.Clear();
        variantGroups.Clear();

        foreach (SoundData sound in soundList)
        {
            if (string.IsNullOrEmpty(sound.soundName)) continue;

            if (!soundDictionary.ContainsKey(sound.soundName))
            {
                soundDictionary.Add(sound.soundName, sound);
            }

            string baseKey = ExtractBaseVariantKey(sound.soundName);
            if (!variantGroups.TryGetValue(baseKey, out List<SoundData> group))
            {
                group = new List<SoundData>();
                variantGroups.Add(baseKey, group);
            }
            group.Add(sound);
        }
    }

    private string ExtractBaseVariantKey(string name)
    {
        int lastSpace = name.LastIndexOf(' ');
        if (lastSpace > 0)
        {
            string suffix = name.Substring(lastSpace + 1);
            if (int.TryParse(suffix, out _))
            {
                return name.Substring(0, lastSpace);
            }
        }
        return name;
    }

    public void PlaySound(string soundName)
    {
        if (soundDictionary.TryGetValue(soundName, out SoundData sound))
        {
            if (sound.clip != null && sfxAudioSource != null)
            {
                sfxAudioSource.pitch = 1f;
                sfxAudioSource.PlayOneShot(sound.clip, sound.volume);
            }
        }
        else
        {
            Debug.LogWarning(
                "SoundManager: Som com o nome '" +
                soundName +
                "' não foi encontrado!");
        }
    }

    public void PlaySoundVaried(string soundName, float minPitch = 0.92f, float maxPitch = 1.08f)
    {
        SoundData chosen;
        bool found = false;

        if (variantGroups.TryGetValue(soundName, out List<SoundData> group) && group.Count > 0)
        {
            chosen = group[Random.Range(0, group.Count)];
            found = true;
        }
        else if (soundDictionary.TryGetValue(soundName, out SoundData direct))
        {
            chosen = direct;
            found = true;
        }
        else
        {
            chosen = default;
        }

        if (!found)
        {
            Debug.LogWarning(
                "SoundManager: Som com o nome '" +
                soundName +
                "' não foi encontrado!");
            return;
        }

        if (chosen.clip == null) return;

        GameObject tempObj = new GameObject("SFX_Variant_" + soundName);
        AudioSource tempSource = tempObj.AddComponent<AudioSource>();
        tempSource.outputAudioMixerGroup = sfxAudioSource != null ? sfxAudioSource.outputAudioMixerGroup : null;
        tempSource.spatialBlend = sfxAudioSource != null ? sfxAudioSource.spatialBlend : 0f;
        tempSource.pitch = Random.Range(minPitch, maxPitch);
        tempSource.volume = chosen.volume;
        tempSource.clip = chosen.clip;
        tempSource.Play();

        float lifeTime = chosen.clip.length / Mathf.Max(0.1f, tempSource.pitch) + 0.1f;
        Destroy(tempObj, lifeTime);
    }
}