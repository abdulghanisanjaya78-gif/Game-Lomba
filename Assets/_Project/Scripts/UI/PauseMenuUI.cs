using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using ApiDiBawahTanah.Audio;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ApiDiBawahTanah.UI
{
    public class PauseMenuUI : MonoBehaviour
    {
        public static PauseMenuUI Instance { get; private set; }

        [Header("Pause Root Panel")]
        [SerializeField] private GameObject pausePanel;

        [Header("Controls")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button tutorialButton;
        [SerializeField] private Button mainMenuButton;

        public bool IsPaused { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (pausePanel != null) pausePanel.SetActive(false);

            if (resumeButton != null) resumeButton.onClick.AddListener(ResumeGame);
            if (retryButton != null) retryButton.onClick.AddListener(RetryGame);
            if (tutorialButton != null) tutorialButton.onClick.AddListener(OpenTutorial);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OpenMainMenu);

            var reg = ApiDiBawahTanah.Core.RuntimeAssetRegistry.Instance;
            TMPro.TMP_FontAsset kalam = reg != null ? (reg.kalamBoldFont != null ? reg.kalamBoldFont : reg.kalamRegularFont) : null;
            if (kalam != null && pausePanel != null)
            {
                var tmps = pausePanel.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    if (tmps[i] != null) tmps[i].font = kalam;
                }
            }

            EnsureSettingsButtonInPauseDialog();

            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.value = AudioManager.Instance != null ? AudioManager.Instance.MasterVolume : 1.0f;
                masterVolumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            }
        }

        private void EnsureSettingsButtonInPauseDialog()
        {
            if (tutorialButton == null) return;
            Transform dialogTr = tutorialButton.transform.parent;
            if (dialogTr == null || dialogTr.Find("Pause_Settings_Button") != null) return;

            var setGo = Instantiate(tutorialButton.gameObject, dialogTr);
            setGo.name = "Pause_Settings_Button";
            var setBtn = setGo.GetComponent<Button>();
            setBtn.onClick.RemoveAllListeners();
            setBtn.onClick.AddListener(() => SettingsModalUI.GetOrCreate()?.ShowSettings());
            var lbl = setGo.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            if (lbl != null) lbl.text = "Pengaturan";

            var rt = setGo.GetComponent<RectTransform>();
            var tutRt = tutorialButton.GetComponent<RectTransform>();
            var menuRt = mainMenuButton != null ? mainMenuButton.GetComponent<RectTransform>() : null;
            if (rt != null && tutRt != null)
            {
                rt.anchoredPosition = new Vector2(tutRt.anchoredPosition.x, tutRt.anchoredPosition.y - 54f);
            }
            if (menuRt != null && tutRt != null && Mathf.Abs(menuRt.anchoredPosition.y - (tutRt.anchoredPosition.y - 54f)) < 25f)
            {
                menuRt.anchoredPosition = new Vector2(menuRt.anchoredPosition.x, menuRt.anchoredPosition.y - 54f);
                var dlgRt = dialogTr as RectTransform;
                if (dlgRt != null && dlgRt.sizeDelta.y < 520f) dlgRt.sizeDelta = new Vector2(dlgRt.sizeDelta.x, 520f);
            }
        }

        private void Update()
        {
            if (Buffs.CardDraftUI.IsOpen) return;
            if (MainMenuUI.Instance != null && MainMenuUI.Instance.IsMenuOpen) return;

            // Toggle pause on Escape
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (SettingsModalUI.Instance != null && SettingsModalUI.Instance.IsOpen)
                {
                    SettingsModalUI.Instance.HideSettings();
                    return;
                }
                if (TutorialModalUI.Instance != null && TutorialModalUI.Instance.IsOpen)
                {
                    TutorialModalUI.Instance.HideTutorial();
                    return;
                }
                TogglePause();
            }
#else
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (SettingsModalUI.Instance != null && SettingsModalUI.Instance.IsOpen)
                {
                    SettingsModalUI.Instance.HideSettings();
                    return;
                }
                if (TutorialModalUI.Instance != null && TutorialModalUI.Instance.IsOpen)
                {
                    TutorialModalUI.Instance.HideTutorial();
                    return;
                }
                TogglePause();
            }
#endif
        }

        public void TogglePause()
        {
            if (IsPaused) ResumeGame();
            else PauseGame();
        }

        public void PauseGame()
        {
            if (Buffs.CardDraftUI.IsOpen) return;
            if (MainMenuUI.Instance != null && MainMenuUI.Instance.IsMenuOpen) return;
            IsPaused = true;
            Time.timeScale = 0f;
            if (pausePanel != null)
            {
                pausePanel.transform.SetAsLastSibling();
                pausePanel.SetActive(true);
            }
        }

        public void ResumeGame()
        {
            IsPaused = false;
            Time.timeScale = 1.0f;
            if (pausePanel != null) pausePanel.SetActive(false);
        }

        private void RetryGame()
        {
            Time.timeScale = 1.0f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void OpenTutorial()
        {
            if (TutorialModalUI.Instance != null)
            {
                TutorialModalUI.Instance.ShowTutorial();
            }
        }

        private void OpenMainMenu()
        {
            Time.timeScale = 1.0f;
            if (pausePanel != null) pausePanel.SetActive(false);
            if (Application.CanStreamedLevelBeLoaded("MainMenu"))
            {
                SceneManager.LoadScene("MainMenu");
            }
            else if (MainMenuUI.Instance != null)
            {
                MainMenuUI.Instance.ShowMainMenu();
            }
            else
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }

        private void OnVolumeChanged(float val)
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SetMasterVolume(val);
            }
        }
    }
}
