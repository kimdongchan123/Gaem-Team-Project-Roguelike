using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class TitleSceneController : MonoBehaviour
{
    private const string SaveKey = "LastShelter.Player.v1";

    [SerializeField] private string lobbySceneName = "LobbyScene";
    [SerializeField] private Button startButton;
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private TextMeshProUGUI promptText;

    [Header("Settings Panel")]
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private Slider musicVolumeSlider;
    [SerializeField] private Slider sfxVolumeSlider;
    [SerializeField] private Toggle fullscreenToggle;
    [SerializeField] private Button settingsCloseButton;

    private float sceneEnteredTime;
    private bool isLoadingLobby;

    private void Awake()
    {
        Time.timeScale = 1f;
        sceneEnteredTime = Time.unscaledTime;

        bool hasSave = HasSaveData();

        if (startButton != null)
        {
            startButton.onClick.RemoveAllListeners();
            startButton.onClick.AddListener(StartGame);
            TextMeshProUGUI startLabel = startButton.GetComponentInChildren<TextMeshProUGUI>();
            if (startLabel != null)
            {
                startLabel.text = hasSave ? "이어하기" : "게임 시작";
            }
        }

        if (newGameButton != null)
        {
            newGameButton.onClick.RemoveAllListeners();
            newGameButton.onClick.AddListener(StartNewGame);
            newGameButton.gameObject.SetActive(hasSave);
            TextMeshProUGUI newGameLabel = newGameButton.GetComponentInChildren<TextMeshProUGUI>();
            if (newGameLabel != null)
            {
                newGameLabel.text = "새로 시작";
            }
        }

        if (settingsButton != null)
        {
            settingsButton.onClick.RemoveAllListeners();
            settingsButton.onClick.AddListener(OpenSettings);
            TextMeshProUGUI settingsLabel = settingsButton.GetComponentInChildren<TextMeshProUGUI>();
            if (settingsLabel != null)
            {
                settingsLabel.text = "게임 설정";
            }
        }

        if (quitButton != null)
        {
            quitButton.onClick.RemoveAllListeners();
            quitButton.onClick.AddListener(QuitGame);
            TextMeshProUGUI quitLabel = quitButton.GetComponentInChildren<TextMeshProUGUI>();
            if (quitLabel != null)
            {
                quitLabel.text = "게임 종료";
            }
        }

        SetupSettingsPanel();
    }

    private static bool HasSaveData()
    {
        if (!PlayerPrefs.HasKey(SaveKey))
        {
            return false;
        }

        PlayerProgression progression = new PlayerProgression(SaveKey);
        PlayerProgressionData data = progression.Data;
        if (data == null)
        {
            return false;
        }

        if (data.inventoryInitialized || data.crystals > 0)
        {
            return true;
        }

        if (data.levels != null)
        {
            for (int i = 0; i < data.levels.Length; i++)
            {
                if (data.levels[i] > 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void SetupSettingsPanel()
    {
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }

        float savedMusic = PlayerPrefs.GetFloat("Settings_MusicVolume", GameAudioManager.Instance.MusicVolume);
        float savedSfx = PlayerPrefs.GetFloat("Settings_SfxVolume", GameAudioManager.Instance.SfxVolume);
        bool savedFullscreen = PlayerPrefs.GetInt("Settings_Fullscreen", Screen.fullScreen ? 1 : 0) == 1;
        Screen.fullScreen = savedFullscreen;

        if (musicVolumeSlider != null)
        {
            musicVolumeSlider.SetValueWithoutNotify(savedMusic);
            musicVolumeSlider.onValueChanged.RemoveAllListeners();
            musicVolumeSlider.onValueChanged.AddListener(val =>
            {
                GameAudioManager.Instance.SetMusicVolume(val);
            });
        }

        if (sfxVolumeSlider != null)
        {
            sfxVolumeSlider.SetValueWithoutNotify(savedSfx);
            sfxVolumeSlider.onValueChanged.RemoveAllListeners();
            sfxVolumeSlider.onValueChanged.AddListener(val =>
            {
                GameAudioManager.Instance.SetSfxVolume(val);
            });
        }

        if (fullscreenToggle != null)
        {
            fullscreenToggle.SetIsOnWithoutNotify(savedFullscreen);
            fullscreenToggle.onValueChanged.RemoveAllListeners();
            fullscreenToggle.onValueChanged.AddListener(isOn =>
            {
                Screen.fullScreen = isOn;
                PlayerPrefs.SetInt("Settings_Fullscreen", isOn ? 1 : 0);
                PlayerPrefs.Save();
            });
        }

        if (settingsCloseButton != null)
        {
            settingsCloseButton.onClick.RemoveAllListeners();
            settingsCloseButton.onClick.AddListener(CloseSettings);
        }
    }

    private void Update()
    {
        if (promptText != null)
        {
            Color c = promptText.color;
            c.a = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f));
            promptText.color = c;
        }

        if (isLoadingLobby || Time.unscaledTime - sceneEnteredTime < 0.25f)
        {
            return;
        }

        Keyboard kb = Keyboard.current;
        if (settingsPanel != null && settingsPanel.activeSelf)
        {
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                CloseSettings();
            }
            return;
        }

        if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
        {
            StartGame();
        }
    }

    public void StartGame()
    {
        if (isLoadingLobby)
        {
            return;
        }

        isLoadingLobby = true;
        Time.timeScale = 1f;
        GameAudioManager.Instance.PlayUiClick();
        SceneManager.LoadScene(lobbySceneName);
    }

    public void StartNewGame()
    {
        if (isLoadingLobby)
        {
            return;
        }

        isLoadingLobby = true;
        Time.timeScale = 1f;
        GameAudioManager.Instance.PlayUiClick();
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
        SceneManager.LoadScene(lobbySceneName);
    }

    public void OpenSettings()
    {
        GameAudioManager.Instance.PlayUiClick();
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(true);
        }
    }

    public void CloseSettings()
    {
        GameAudioManager.Instance.PlayUiClick();
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }
    }

    public void QuitGame()
    {
        GameAudioManager.Instance.PlayUiClick();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void AssignReferences(Button startBtn, Button newGameBtn, Button quitBtn, TextMeshProUGUI promptLbl)
    {
        startButton = startBtn;
        newGameButton = newGameBtn;
        quitButton = quitBtn;
        promptText = promptLbl;
    }

    public void AssignSettingsReferences(
        Button settingsBtn,
        GameObject settingsPnl,
        Slider musicSlider,
        Slider sfxSlider,
        Toggle fullscreenTgl,
        Button closeBtn)
    {
        settingsButton = settingsBtn;
        settingsPanel = settingsPnl;
        musicVolumeSlider = musicSlider;
        sfxVolumeSlider = sfxSlider;
        fullscreenToggle = fullscreenTgl;
        settingsCloseButton = closeBtn;
    }
}
