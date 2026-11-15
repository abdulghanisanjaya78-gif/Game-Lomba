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

            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.value = 1.0f;
                masterVolumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            }
        }

        private void Update()
        {
            // Toggle pause on Escape
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                TogglePause();
            }
#else
            if (Input.GetKeyDown(KeyCode.Escape))
            {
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
            IsPaused = true;
            Time.timeScale = 0f;
            if (pausePanel != null) pausePanel.SetActive(true);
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
            if (MainMenuUI.Instance != null)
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
