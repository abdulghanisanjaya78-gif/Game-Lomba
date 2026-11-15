using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Wildlife;
using UnityEngine.SceneManagement;

namespace ApiDiBawahTanah.UI
{
    public class ResultScreenUI : MonoBehaviour
    {
        [Header("Root Panel")]
        [SerializeField] private GameObject resultPanel;

        [Header("Header Elements")]
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI reasonText;

        [Header("Star Rating")]
        [SerializeField] private Image[] starImages; // 3 stars
        [SerializeField] private Sprite starGoldSprite;
        [SerializeField] private Sprite starEmptySprite;

        [Header("Statistics Texts")]
        [SerializeField] private TextMeshProUGUI landSavedText;
        [SerializeField] private TextMeshProUGUI wildlifeSavedText;
        [SerializeField] private TextMeshProUGUI timeRemainingText;
        [SerializeField] private TextMeshProUGUI bestRecordText;

        [Header("Action Buttons")]
        [SerializeField] private Button retryButton;
        [SerializeField] private Button nextLevelButton;
        [SerializeField] private Button mainMenuButton;

        private void Awake()
        {
            if (resultPanel != null)
            {
                resultPanel.SetActive(false);
            }

            if (retryButton != null) retryButton.onClick.AddListener(OnRetryClicked);
            if (nextLevelButton != null) nextLevelButton.onClick.AddListener(OnNextLevelClicked);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        }

        public void HideResultScreen()
        {
            if (resultPanel != null)
            {
                resultPanel.SetActive(false);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnLevelEnded += HandleLevelEnded;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelEnded -= HandleLevelEnded;
        }

        private void HandleLevelEnded(bool won, string reason)
        {
            ShowResultScreen(won, reason);
        }

        public void ShowResultScreen(bool won, string reason)
        {
            if (resultPanel == null) return;

            resultPanel.SetActive(true);

            // 1. Title & Header
            if (titleText != null)
            {
                titleText.text = won ? "MISI BERHASIL!" : "MISI GAGAL";
                titleText.color = won ? new Color(0.31f, 0.78f, 0.44f) : new Color(0.92f, 0.28f, 0.28f);
            }

            if (reasonText != null)
            {
                reasonText.text = reason;
            }

            // 2. Calculate Evaluation Metrics (GDD 7.6)
            var gm = GameManager.Instance;
            var wm = WildlifeManager.Instance;
            var levelData = gm != null ? gm.CurrentLevelData : null;

            float landSavedPercent = 1.0f;
            int totalBurnable = 0;
            int scorchedCount = 0;

            if (gm != null && gm.Grid != null)
            {
                var grid = gm.Grid;
                for (int x = 0; x < grid.Width; x++)
                {
                    for (int z = 0; z < grid.Height; z++)
                    {
                        var t = grid.GetCellType(x, z);
                        if (t != CellType.Canal && t != CellType.Obstacle)
                        {
                            totalBurnable++;
                            if (grid.GetHeat(x, z) >= 1.0f)
                            {
                                scorchedCount++;
                            }
                        }
                    }
                }
                landSavedPercent = totalBurnable > 0 ? (float)(totalBurnable - scorchedCount) / totalBurnable : 1f;
            }

            float wildlifeSavedPercent = (wm != null) ? wm.SavedPercentage : 1.0f;
            int wildlifeAlive = (wm != null) ? wm.AliveCount : 0;
            int wildlifeTotal = (wm != null) ? wm.TotalCount : 0;

            float timeRemaining = (gm != null) ? gm.TimeRemaining : 0f;
            float timeLimit = (levelData != null) ? levelData.timeLimit : 180f;
            float timeRemainingPercent = timeLimit > 0f ? timeRemaining / timeLimit : 0f;

            // 3. Star Calculation (GDD 7.6)
            int stars = 0;
            if (won)
            {
                stars = 1; // 1 star for winning
                float twoStarLand = levelData != null ? levelData.twoStarLandSaved : 0.70f;
                float twoStarWild = levelData != null ? levelData.twoStarWildlifeSaved : 0.70f;
                float threeStarLand = levelData != null ? levelData.threeStarLandSaved : 0.90f;
                float threeStarWild = levelData != null ? levelData.threeStarWildlifeSaved : 0.90f;
                float threeStarTime = levelData != null ? levelData.threeStarTimeRemainingPercent : 0.20f;

                if (landSavedPercent >= twoStarLand && wildlifeSavedPercent >= twoStarWild)
                {
                    stars = 2;
                }
                if (landSavedPercent >= threeStarLand && wildlifeSavedPercent >= threeStarWild && timeRemainingPercent >= threeStarTime)
                {
                    stars = 3;
                }
            }

            // Save high score to PlayerPrefs
            int currentLevel = levelData != null ? levelData.levelIndex : 1;
            string levelKey = $"Level_{currentLevel}_Stars";
            int previousBest = PlayerPrefs.GetInt(levelKey, 0);
            if (stars > previousBest)
            {
                PlayerPrefs.SetInt(levelKey, stars);
                PlayerPrefs.Save();
                previousBest = stars;
            }

            // 4. Update UI Displays
            UpdateStarIcons(stars);

            if (landSavedText != null)
            {
                int savedCells = totalBurnable - scorchedCount;
                landSavedText.text = $"Lahan Gambut: <b>{Mathf.RoundToInt(landSavedPercent * 100f)}%</b> ({savedCells}/{totalBurnable} petak)";
            }

            if (wildlifeSavedText != null)
            {
                wildlifeSavedText.text = $"Satwa Terlindungi: <b>{Mathf.RoundToInt(wildlifeSavedPercent * 100f)}%</b> ({wildlifeAlive}/{wildlifeTotal} ekor)";
            }

            if (timeRemainingText != null)
            {
                int min = Mathf.FloorToInt(timeRemaining / 60f);
                int sec = Mathf.FloorToInt(timeRemaining % 60f);
                timeRemainingText.text = $"Sisa Waktu: <b>{min:00}:{sec:00}</b> ({Mathf.RoundToInt(timeRemainingPercent * 100f)}%)";
            }

            if (bestRecordText != null)
            {
                string bestStarStr = previousBest switch
                {
                    3 => "[ ★ ★ ★ ] (Sempurna)",
                    2 => "[ ★ ★ ☆ ] (Bagus)",
                    1 => "[ ★ ☆ ☆ ] (Lolos)",
                    _ => "[ ☆ ☆ ☆ ] (Belum Ada)"
                };
                bestRecordText.text = $"Rekor Terbaik: <b>{bestStarStr}</b>";
            }

            // Buttons state
            if (nextLevelButton != null)
            {
                nextLevelButton.interactable = won;
            }
        }

        private void UpdateStarIcons(int stars)
        {
            if (starImages == null) return;

            for (int i = 0; i < starImages.Length; i++)
            {
                if (starImages[i] == null) continue;

                bool isEarned = (i < stars);
                if (isEarned && starGoldSprite != null)
                {
                    starImages[i].sprite = starGoldSprite;
                    starImages[i].color = Color.white;
                }
                else if (starEmptySprite != null)
                {
                    starImages[i].sprite = starEmptySprite;
                    starImages[i].color = new Color(0.5f, 0.5f, 0.5f, 0.65f);
                }
            }
        }

        private void OnRetryClicked()
        {
            Time.timeScale = 1.0f;
            HideResultScreen();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.StartLevel();
            }
            else
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }

        private void OnNextLevelClicked()
        {
            Time.timeScale = 1.0f;
            HideResultScreen();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.LoadNextLevel();
            }
            else
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }

        private void OnMainMenuClicked()
        {
            Time.timeScale = 1.0f;
            if (MainMenuUI.Instance != null)
            {
                if (resultPanel != null) resultPanel.SetActive(false);
                MainMenuUI.Instance.ShowMainMenu();
            }
            else
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }
    }
}
