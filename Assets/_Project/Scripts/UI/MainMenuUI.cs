using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ApiDiBawahTanah.UI
{
    public class MainMenuUI : MonoBehaviour
    {
        public static MainMenuUI Instance { get; private set; }

        [Header("Menu Root Panel")]
        [SerializeField] private GameObject menuPanel;

        [Header("Texts")]
        [SerializeField] private TextMeshProUGUI recordText;

        [Header("Buttons")]
        [SerializeField] private Button playButton;
        [SerializeField] private Button tutorialButton;
        [SerializeField] private Button creditsButton;
        [SerializeField] private Button quitButton;

        public bool IsMenuOpen => menuPanel != null && menuPanel.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (playButton != null) playButton.onClick.AddListener(StartGame);
            if (tutorialButton != null) tutorialButton.onClick.AddListener(OpenTutorial);
            if (creditsButton != null) creditsButton.onClick.AddListener(OpenCredits);
            if (quitButton != null) quitButton.onClick.AddListener(QuitGame);

            UpdateRecordDisplay();
        }

        private void Start()
        {
            // Initial state: menu is inactive during direct gameplay tests, or active if desired
            if (menuPanel != null)
            {
                menuPanel.SetActive(false);
            }
        }

        public void ShowMainMenu()
        {
            Time.timeScale = 0f;
            if (menuPanel != null)
            {
                menuPanel.SetActive(true);
            }
            UpdateRecordDisplay();
        }

        public void StartGame()
        {
            Time.timeScale = 1.0f;
            HideMainMenu();
        }

        public void HideMainMenu()
        {
            if (menuPanel != null)
            {
                menuPanel.SetActive(false);
            }
        }

        private void OpenTutorial()
        {
            if (TutorialModalUI.Instance != null)
            {
                TutorialModalUI.Instance.ShowTutorial();
            }
        }

        private void OpenCredits()
        {
            if (CreditsModalUI.Instance != null)
            {
                CreditsModalUI.Instance.ShowCredits();
            }
        }

        private void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void UpdateRecordDisplay()
        {
            if (recordText != null)
            {
                int s1 = PlayerPrefs.GetInt("Level_1_Stars", 0);
                int s2 = PlayerPrefs.GetInt("Level_2_Stars", 0);
                int s3 = PlayerPrefs.GetInt("Level_3_Stars", 0);

                string FormatStars(int s) => s switch
                {
                    3 => "★★★",
                    2 => "★★☆",
                    1 => "★☆☆",
                    _ => "☆☆☆"
                };

                recordText.text = $"Lvl 1: <color=#ffcc00>{FormatStars(s1)}</color>   |   Lvl 2: <color=#ffcc00>{FormatStars(s2)}</color>   |   Lvl 3: <color=#ffcc00>{FormatStars(s3)}</color>";
            }
        }
    }
}
