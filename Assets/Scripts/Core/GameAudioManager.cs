using UnityEngine;

/// <summary>
/// Manages persistent audio volume settings and lightweight UI click feedback.
/// </summary>
public class GameAudioManager : MonoBehaviour
{
    private const string MusicVolumeKey = "Settings_MusicVolume";
    private const string SfxVolumeKey = "Settings_SfxVolume";

    private static GameAudioManager instance;

    private AudioSource uiSource;
    private AudioClip clickClip;

    public static GameAudioManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<GameAudioManager>();
                if (instance == null)
                {
                    var go = new GameObject("GameAudioManager");
                    instance = go.AddComponent<GameAudioManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    public float MusicVolume { get; private set; } = 0.65f;
    public float SfxVolume { get; private set; } = 0.85f;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, 0.65f));
        SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, 0.85f));
        ApplyAudioSettings();
    }

    public void SetMusicVolume(float value)
    {
        MusicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicVolumeKey, MusicVolume);
        PlayerPrefs.Save();
        ApplyAudioSettings();
    }

    public void SetSfxVolume(float value)
    {
        SfxVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(SfxVolumeKey, SfxVolume);
        PlayerPrefs.Save();
        ApplyAudioSettings();
    }

    public void PlayUiClick()
    {
        if (SfxVolume <= 0.001f || AudioListener.pause)
        {
            return;
        }

        if (uiSource == null)
        {
            uiSource = gameObject.AddComponent<AudioSource>();
            uiSource.playOnAwake = false;
            uiSource.ignoreListenerPause = true;
        }

        if (clickClip == null)
        {
            clickClip = CreateClickClip();
        }

        uiSource.PlayOneShot(clickClip, SfxVolume * 0.35f);
    }

    private void ApplyAudioSettings()
    {
        AudioListener.volume = Mathf.Clamp01(Mathf.Max(SfxVolume, MusicVolume * 0.5f));
    }

    private static AudioClip CreateClickClip()
    {
        const int sampleRate = 22050;
        const int sampleCount = 550;
        float[] samples = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float env = Mathf.Exp(-t * 95f);
            samples[i] = Mathf.Sin(2f * Mathf.PI * 880f * t) * env * 0.5f;
        }

        AudioClip clip = AudioClip.Create("UiClick", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }
}
