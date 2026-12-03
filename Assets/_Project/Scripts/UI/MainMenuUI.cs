using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Audio;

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

        [Header("Optional Settings Override")]
        [SerializeField] private bool showMenuOnGameStart = false;

        public bool IsMenuOpen => menuPanel != null && menuPanel.activeSelf;

        private Button _settingsButton;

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

            EnhanceVisualLayoutForWebGL();
            UpdateRecordDisplay();
        }

        private void Start()
        {
            bool hasBot = HasActiveBotInScene();
            bool hasDedicatedMainMenuScene = UnityEngine.SceneManagement.SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/MainMenu.unity") >= 0
                                             || Application.CanStreamedLevelBeLoaded("MainMenu");
            if (showMenuOnGameStart && !hasBot && !hasDedicatedMainMenuScene && menuPanel != null)
            {
                ShowMainMenu();
            }
            else if (menuPanel != null)
            {
                menuPanel.SetActive(false);
                if (Time.timeScale <= 0f) Time.timeScale = 1.0f;
            }
        }

        private static bool HasActiveBotInScene()
        {
            var behaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] == null) continue;
                string n = behaviours[i].GetType().Name;
                if (n == "AutoPlaytestBot") return true;
            }
            return false;
        }

        public void ShowMainMenu()
        {
            Time.timeScale = 0f;
            if (menuPanel != null)
            {
                menuPanel.SetActive(true);
            }
            UpdateRecordDisplay();
            AudioManager.Instance?.RefreshBgmState();
        }

        public void StartGame()
        {
            Time.timeScale = 1.0f;
            HideMainMenu();
            AudioManager.Instance?.RefreshBgmState();
            TutorialDirector.Instance?.NotifyMainMenuClosed();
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

        private void OpenSettings()
        {
            SettingsModalUI.GetOrCreate()?.ShowSettings();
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
#elif !UNITY_WEBGL
            Application.Quit();
#endif
        }

        private void UpdateRecordDisplay()
        {
            if (recordText == null) return;

            int bestScore = PlayerPrefs.GetInt("BestScore", 0);
            int bestStars = PlayerPrefs.GetInt("BestStars", 0);

            string starBadge = bestStars switch
            {
                3 => "[3/3 Bintang]",
                2 => "[2/3 Bintang]",
                1 => "[1/3 Bintang]",
                _ => "Belum Selesai"
            };

            recordText.text = bestScore > 0
                ? $"Rekor Terbaik: <color=#ffcc33><b>{bestScore} Poin</b>  {starBadge}</color>"
                : "Misi: <color=#88eeff><b>Bertahan 8 Menit</b></color> — Lindungi Desa & Cagar Alam!";
        }

        private void EnhanceVisualLayoutForWebGL()
        {
            if (menuPanel == null) return;

            var overlayImg = menuPanel.GetComponent<Image>();
            if (overlayImg != null)
            {
                // Semi-transparent warm dark vignette so live 3D peatland diorama shows behind the menu!
                overlayImg.color = new Color(0.04f, 0.06f, 0.09f, 0.72f);
            }

            var reg = RuntimeAssetRegistry.Instance;
            Sprite logoSp = reg != null ? reg.mainMenuLogo : null;
            Sprite plaqueSp = reg != null ? reg.mainMenuBoardTools : null;

            // 1. Replace plain title text with authentic artwork logo if available
            Transform oldTitle = menuPanel.transform.Find("Main_Title");
            if (logoSp != null && menuPanel.transform.Find("Main_Logo_Art") == null)
            {
                var logoGo = new GameObject("Main_Logo_Art", typeof(RectTransform));
                logoGo.transform.SetParent(menuPanel.transform, false);
                var lrt = logoGo.GetComponent<RectTransform>();
                lrt.anchorMin = new Vector2(0.5f, 1f);
                lrt.anchorMax = new Vector2(0.5f, 1f);
                lrt.pivot = new Vector2(0.5f, 1f);
                lrt.anchoredPosition = new Vector2(0f, -44f);
                lrt.sizeDelta = new Vector2(540f, 196f);
                var lImg = logoGo.AddComponent<Image>();
                lImg.sprite = logoSp;
                lImg.preserveAspect = true;
                lImg.raycastTarget = false;

                if (oldTitle != null) oldTitle.gameObject.SetActive(false);
            }

            // Nudge subtitle/tagline/record cleanly beneath the logo
            NudgeAnchoredY(menuPanel.transform.Find("Main_Subtitle"), -248f);
            NudgeAnchoredY(menuPanel.transform.Find("Main_Tagline"), -282f);
            if (menuPanel.transform.Find("Main_Tagline")?.GetComponent<TextMeshProUGUI>() is TextMeshProUGUI tagTmp)
            {
                tagTmp.text = "Gimersia Inspire 2026 — Tema: Melestarikan (100% Bebas AI Generatif)";
            }
            NudgeAnchoredY(menuPanel.transform.Find("Record_Display"), -322f);

            // 2. Add stylized wooden card frame behind buttons if not already present
            if (menuPanel.transform.Find("Menu_Card_Backing") == null)
            {
                var cardGo = new GameObject("Menu_Card_Backing", typeof(RectTransform));
                cardGo.transform.SetParent(menuPanel.transform, false);
                cardGo.transform.SetSiblingIndex(0);
                var crt = cardGo.GetComponent<RectTransform>();
                crt.anchorMin = new Vector2(0.5f, 1f);
                crt.anchorMax = new Vector2(0.5f, 1f);
                crt.pivot = new Vector2(0.5f, 1f);
                crt.anchoredPosition = new Vector2(0f, -365f);
                crt.sizeDelta = new Vector2(410f, 360f);
                var cImg = cardGo.AddComponent<Image>();
                if (reg != null && reg.panelBlue != null)
                {
                    cImg.sprite = reg.panelBlue;
                    cImg.type = Image.Type.Sliced;
                }
                cImg.color = new Color(0.08f, 0.11f, 0.17f, 0.90f);
                cImg.raycastTarget = false;
            }

            // Optional decorative Gimersia crest badge above Play button if loaded
            if (plaqueSp != null && menuPanel.transform.Find("Menu_Badge_Plaque") == null)
            {
                var pGo = new GameObject("Menu_Badge_Plaque", typeof(RectTransform));
                pGo.transform.SetParent(menuPanel.transform, false);
                var prt = pGo.GetComponent<RectTransform>();
                prt.anchorMin = new Vector2(0.5f, 1f);
                prt.anchorMax = new Vector2(0.5f, 1f);
                prt.pivot = new Vector2(0.5f, 1f);
                prt.anchoredPosition = new Vector2(0f, -356f);
                prt.sizeDelta = new Vector2(210f, 52f);
                var pImg = pGo.AddComponent<Image>();
                pImg.sprite = plaqueSp;
                pImg.preserveAspect = true;
                pImg.raycastTarget = false;
            }

            // 3. Stack buttons neatly & inject Settings button between Tutorial and Credits
            NudgeAnchoredY(playButton != null ? playButton.transform : null, -412f);
            NudgeAnchoredY(tutorialButton != null ? tutorialButton.transform : null, -478f);

            if (_settingsButton == null && menuPanel.transform.Find("Settings_Button") == null && creditsButton != null)
            {
                var setGo = Instantiate(creditsButton.gameObject, menuPanel.transform);
                setGo.name = "Settings_Button";
                _settingsButton = setGo.GetComponent<Button>();
                _settingsButton.onClick.RemoveAllListeners();
                _settingsButton.onClick.AddListener(OpenSettings);
                var lbl = setGo.GetComponentInChildren<TextMeshProUGUI>(true);
                if (lbl != null) lbl.text = "Pengaturan";
            }
            NudgeAnchoredY(_settingsButton != null ? _settingsButton.transform : menuPanel.transform.Find("Settings_Button"), -544f);
            NudgeAnchoredY(creditsButton != null ? creditsButton.transform : null, -610f);

            if (quitButton != null)
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                quitButton.gameObject.SetActive(false);
#else
                NudgeAnchoredY(quitButton.transform, -676f);
#endif
            }

            var backing = menuPanel.transform.Find("Menu_Card_Backing")?.GetComponent<RectTransform>();
            if (backing != null)
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                backing.sizeDelta = new Vector2(410f, 326f);
#else
                backing.sizeDelta = new Vector2(410f, 392f);
#endif
            }
        }

        private static void NudgeAnchoredY(Transform tr, float targetY)
        {
            if (tr == null) return;
            var rt = tr as RectTransform;
            if (rt != null)
            {
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, targetY);
            }
        }
    }
}
