using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.MainMenu;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class MainMenuManager : MonoBehaviour
{
    [Header("Nama Scene Gameplay")]
    [SerializeField] private string gameplaySceneName = "SampleScene";

    [Header("Referensi Panel")]
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject aboutPanel;

    [Header("Kontrol Pengaturan")]
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private TMP_Text volumePercentText;
    [SerializeField] private TMP_Dropdown qualityDropdown;
    [SerializeField] private Toggle fullscreenToggle;

    [Header("Tutorial Pengaturan (Opsional Auto-Find)")]
    [SerializeField] private TMP_Text tutorialStatusText;

    private const string PREF_VOLUME = "MasterVolume";
    private const string PREF_QUALITY = "GraphicsQuality";
    private const string PREF_FULLSCREEN = "IsFullscreen";
    private const string PREF_WEBGL_FAST = "Graphics_WebGLFastMode";

    private AudioSource _bgmSource;
    private MenuDioramaAnimator _dioramaAnimator;

    private void Start()
    {
        if (string.IsNullOrEmpty(gameplaySceneName) || gameplaySceneName == "gmplayy")
        {
            gameplaySceneName = "SampleScene";
        }

        _dioramaAnimator = FindAnyObjectByType<MenuDioramaAnimator>(FindObjectsInactive.Include);

        SetupSettingsUI();
        StartMenuBGM();

#if UNITY_WEBGL && !UNITY_EDITOR
        var exitObj = GameObject.Find("Exit");
        if (exitObj != null) exitObj.SetActive(false);
#endif

        // Pastikan kedua panel tertutup saat menu pertama kali dibuka
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (aboutPanel != null) aboutPanel.SetActive(false);
    }

    private void StartMenuBGM()
    {
        var reg = RuntimeAssetRegistry.Instance;
        if (reg == null || reg.bgmMenuCalm == null) return;
        _bgmSource = GetComponent<AudioSource>();
        if (_bgmSource == null) _bgmSource = gameObject.AddComponent<AudioSource>();
        _bgmSource.clip = reg.bgmMenuCalm;
        _bgmSource.loop = true;
        _bgmSource.spatialBlend = 0f;
        UpdateBgmVolume();
        if (!_bgmSource.isPlaying) _bgmSource.Play();
    }

    private void UpdateBgmVolume()
    {
        if (_bgmSource == null) return;
        float bgmPref = PlayerPrefs.GetFloat("Audio_BgmVol", 0.6f);
        _bgmSource.volume = 0.42f * Mathf.Clamp01(bgmPref);
    }

    private void Update()
    {
        // Tekan ESC untuk menutup panel yang sedang terbuka
        if (IsEscapePressed())
        {
            CloseAllPanels();
        }
    }

    // --- FUNGSI TOMBOL MAIN MENU ---

    public void StartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(gameplaySceneName);
    }

    public void ToggleSettings()
    {
        if (settingsPanel == null) return;
        bool willOpen = !settingsPanel.activeSelf;

        if (aboutPanel != null) aboutPanel.SetActive(false);
        settingsPanel.SetActive(willOpen);

        if (!willOpen) PlayerPrefs.Save();
    }

    public void CloseSettings()
    {
        PlayerPrefs.Save();
        if (settingsPanel != null) settingsPanel.SetActive(false);
    }

    public void ToggleAbout()
    {
        if (aboutPanel == null) return;
        bool willOpen = !aboutPanel.activeSelf;

        if (settingsPanel != null) settingsPanel.SetActive(false);
        aboutPanel.SetActive(willOpen);
    }

    public void CloseAbout()
    {
        if (aboutPanel != null) aboutPanel.SetActive(false);
    }

    public void CloseAllPanels()
    {
        CloseSettings();
        CloseAbout();
    }

    public void QuitGame()
    {
        PlayerPrefs.Save();
        Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    // --- LOGIKA PENGATURAN ---

    private void SetupSettingsUI()
    {
        if (qualityDropdown != null)
        {
            qualityDropdown.ClearOptions();
            var names = QualitySettings.names;
            var labels = new List<string>(names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                if (i == 0) labels.Add($"{names[i]} (Ringan / WebGL Cepat)");
                else if (i == names.Length - 1) labels.Add($"{names[i]} (Visual Penuh)");
                else labels.Add(names[i]);
            }
            qualityDropdown.AddOptions(labels);
        }

        float savedVol = PlayerPrefs.GetFloat("Audio_MasterVol", PlayerPrefs.GetFloat(PREF_VOLUME, 1f));
        int defaultQual = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
        int savedQual = Mathf.Clamp(PlayerPrefs.GetInt(PREF_QUALITY, defaultQual), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
        bool savedFull = PlayerPrefs.GetInt(PREF_FULLSCREEN, Screen.fullScreen ? 1 : 0) == 1;

        if (volumeSlider != null)
        {
            volumeSlider.onValueChanged.RemoveListener(SetVolume);
            volumeSlider.value = savedVol;
            volumeSlider.onValueChanged.AddListener(SetVolume);
        }
        SetVolume(savedVol);

        if (qualityDropdown != null)
        {
            qualityDropdown.onValueChanged.RemoveListener(SetQuality);
            qualityDropdown.value = savedQual;
            qualityDropdown.RefreshShownValue();
            qualityDropdown.onValueChanged.AddListener(SetQuality);
        }
        SetQuality(savedQual);

        if (fullscreenToggle != null)
        {
            fullscreenToggle.onValueChanged.RemoveListener(SetFullscreen);
            fullscreenToggle.isOn = savedFull;
            fullscreenToggle.onValueChanged.AddListener(SetFullscreen);
        }
        SetFullscreen(savedFull);

        WireResetTutorialButton();
    }

    private void WireResetTutorialButton()
    {
        if (settingsPanel == null) return;
        Button resetBtn = null;
        foreach (var btn in settingsPanel.GetComponentsInChildren<Button>(true))
        {
            if (btn.gameObject.name == "ResetTutorialButton")
            {
                resetBtn = btn;
                break;
            }
        }
        if (resetBtn == null) return;

        if (tutorialStatusText == null)
        {
            tutorialStatusText = resetBtn.GetComponentInChildren<TMP_Text>(true);
        }

        resetBtn.onClick.RemoveListener(ResetTutorialFromMenu);
        resetBtn.onClick.AddListener(ResetTutorialFromMenu);

        if (tutorialStatusText != null)
        {
            bool isDone = PlayerPrefs.GetInt(TutorialDirector.PrefKeyCompleted, 0) == 1;
            tutorialStatusText.text = isDone ? "Ulangi Tutorial Lapangan" : "Tutorial Lapangan Aktif";
        }
    }

    public void ResetTutorialFromMenu()
    {
        PlayerPrefs.SetInt(TutorialDirector.PrefKeyCompleted, 0);
        PlayerPrefs.Save();
        if (tutorialStatusText != null)
        {
            tutorialStatusText.text = "Direset! Tutorial aktif saat Mulai.";
        }
    }

    public void SetVolume(float value)
    {
        value = Mathf.Clamp01(value);
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(PREF_VOLUME, value);
        PlayerPrefs.SetFloat("Audio_MasterVol", value);
        UpdateBgmVolume();
        if (volumePercentText != null)
            volumePercentText.text = Mathf.RoundToInt(value * 100f) + "%";
    }

    public void SetQuality(int index)
    {
        int clamped = Mathf.Clamp(index, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
        QualitySettings.SetQualityLevel(clamped);
        PlayerPrefs.SetInt(PREF_QUALITY, clamped);

        bool fastMode = clamped == 0;
        PlayerPrefs.SetInt(PREF_WEBGL_FAST, fastMode ? 1 : 0);
        _dioramaAnimator?.ApplyQualityMode(fastMode);
    }

    public void SetFullscreen(bool isFullscreen)
    {
        Screen.fullScreen = isFullscreen;
        PlayerPrefs.SetInt(PREF_FULLSCREEN, isFullscreen ? 1 : 0);
    }

    private bool IsEscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape))
            return true;
#endif
        return false;
    }
}