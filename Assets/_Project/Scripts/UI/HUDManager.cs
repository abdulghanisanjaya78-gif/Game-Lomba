using UnityEngine;
using UnityEngine.UI;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.UI
{
    public class HUDManager : MonoBehaviour
    {
        public static HUDManager Instance { get; private set; }

        [Header("Sub-Systems")]
        [SerializeField] private ToolSelectorUI toolSelector;
        [SerializeField] private WaterGaugeUI waterGauge;
        [SerializeField] private StaminaBarUI staminaBar;
        [SerializeField] private MissionTimerUI missionTimer;
        [SerializeField] private FloatingToastUI floatingToast;
        [SerializeField] private ActionCastBarUI castBar;
        [SerializeField] private ResultScreenUI resultScreen;
        [SerializeField] private PauseMenuUI pauseMenu;
        [SerializeField] private MainMenuUI mainMenu;
        [SerializeField] private TutorialModalUI tutorialModal;
        [SerializeField] private CreditsModalUI creditsModal;

        [Header("Quick HUD Buttons")]
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button guideButton;

        public ToolSelectorUI ToolSelector => toolSelector;
        public WaterGaugeUI WaterGauge => waterGauge;
        public StaminaBarUI StaminaBar => staminaBar;
        public MissionTimerUI MissionTimer => missionTimer;
        public FloatingToastUI FloatingToast => floatingToast;
        public ActionCastBarUI CastBar => castBar;
        public ResultScreenUI ResultScreen => resultScreen;
        public PauseMenuUI PauseMenu => pauseMenu;
        public MainMenuUI MainMenu => mainMenu;
        public TutorialModalUI TutorialModal => tutorialModal;
        public CreditsModalUI CreditsModal => creditsModal;

        public void HideAllOverlays()
        {
            if (resultScreen != null) resultScreen.HideResultScreen();
            if (pauseMenu != null) pauseMenu.ResumeGame();
            if (tutorialModal != null) tutorialModal.HideTutorial();
            if (creditsModal != null) creditsModal.HideCredits();
            if (mainMenu != null) mainMenu.HideMainMenu();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            FindSubSystemsIfMissing();
            WireQuickButtons();
        }

        private void WireQuickButtons()
        {
            if (pauseButton == null)
            {
                var pTr = transform.Find("HUD_Pause_Button");
                if (pTr != null) pauseButton = pTr.GetComponent<Button>();
            }
            if (guideButton == null)
            {
                var gTr = transform.Find("HUD_Guide_Button");
                if (gTr != null) guideButton = gTr.GetComponent<Button>();
            }

            if (pauseButton != null)
            {
                pauseButton.onClick.RemoveListener(HandlePauseClicked);
                pauseButton.onClick.AddListener(HandlePauseClicked);
            }
            if (guideButton != null)
            {
                guideButton.onClick.RemoveListener(HandleGuideClicked);
                guideButton.onClick.AddListener(HandleGuideClicked);
            }
        }

        private void HandlePauseClicked()
        {
            pauseMenu?.PauseGame();
        }

        private void HandleGuideClicked()
        {
            tutorialModal?.ShowTutorial();
        }

        private void FindSubSystemsIfMissing()
        {
            if (toolSelector == null) toolSelector = GetComponentInChildren<ToolSelectorUI>(true);
            if (waterGauge == null) waterGauge = GetComponentInChildren<WaterGaugeUI>(true);
            if (staminaBar == null) staminaBar = GetComponentInChildren<StaminaBarUI>(true);
            if (missionTimer == null) missionTimer = GetComponentInChildren<MissionTimerUI>(true);
            if (floatingToast == null) floatingToast = GetComponentInChildren<FloatingToastUI>(true);
            if (castBar == null) castBar = Object.FindAnyObjectByType<ActionCastBarUI>(FindObjectsInactive.Include);
            if (resultScreen == null) resultScreen = GetComponentInChildren<ResultScreenUI>(true);
            if (pauseMenu == null) pauseMenu = GetComponentInChildren<PauseMenuUI>(true);
            if (mainMenu == null) mainMenu = GetComponentInChildren<MainMenuUI>(true);
            if (tutorialModal == null) tutorialModal = GetComponentInChildren<TutorialModalUI>(true);
            if (creditsModal == null) creditsModal = GetComponentInChildren<CreditsModalUI>(true);
        }
    }
}
