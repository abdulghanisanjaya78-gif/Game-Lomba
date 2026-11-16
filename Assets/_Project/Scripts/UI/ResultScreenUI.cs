using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Wildlife;
using ApiDiBawahTanah.Village;
using ApiDiBawahTanah.Session;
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
            if (nextLevelButton != null) nextLevelButton.gameObject.SetActive(false); // Single session mode (GDD 1)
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
                titleText.text = won ? "MISI BERHASIL! (LESTARI)" : "MISI GAGAL";
                titleText.color = won ? new Color(0.31f, 0.78f, 0.44f) : new Color(0.92f, 0.28f, 0.28f);
            }

            if (reasonText != null)
            {
                reasonText.text = reason;
            }

            // 2. Calculate Evaluation Metrics (GDD 10.12)
            var gm = GameManager.Instance;
            var wm = WildlifeManager.Instance;
            var vi = VillageIntegrity.Instance;
            int extinguished = gm != null ? gm.ExtinguishedCount : 0;
            var grid = gm != null ? gm.Grid : null;

            SessionScoreResult scoreResult = ScoreCalculator.CalculateScore(grid, vi, wm, extinguished, won, reason);

            // 3. Update Star Icons
            UpdateStarIcons(scoreResult.stars);

            // 4. Update Detailed Statistics (GDD 10.12)
            if (landSavedText != null)
            {
                landSavedText.text = $"Lahan Selamat: <b>{Mathf.RoundToInt(scoreResult.landSavedPercent * 100f)}%</b> ({scoreResult.savedCells}/{scoreResult.totalFlammableCells} petak)";
            }

            if (wildlifeSavedText != null)
            {
                wildlifeSavedText.text = $"Satwa Dilindungi: <b>{Mathf.RoundToInt(scoreResult.wildlifeSavedPercent * 100f)}%</b> ({scoreResult.aliveWildlife}/{scoreResult.totalWildlife} ekor)";
            }

            if (timeRemainingText != null)
            {
                timeRemainingText.text = $"Integritas Desa: <b>{Mathf.RoundToInt(scoreResult.villageSavedPercent * 100f)}%</b> | Skor: <b>{scoreResult.totalScore} Poin</b>";
            }

            if (bestRecordText != null)
            {
                int bestScore = PlayerPrefs.GetInt("BestScore", scoreResult.totalScore);
                int bestStars = PlayerPrefs.GetInt("BestStars", scoreResult.stars);
                string bestStarStr = bestStars switch
                {
                    3 => "[ ★ ★ ★ ] (Sempurna)",
                    2 => "[ ★ ★ ☆ ] (Bagus)",
                    1 => "[ ★ ☆ ☆ ] (Lolos)",
                    _ => "[ ☆ ☆ ☆ ]"
                };
                bestRecordText.text = $"Bara Dipadamkan: <b>{scoreResult.extinguishedCount}</b> | Rekor: <b>{bestScore} Poin {bestStarStr}</b>";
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
