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

        private bool _isAnimatingReveal;
        private float _revealElapsed;
        private float _villageSavedPct;
        private int _targetScore;
        private int _earnedStars;
        private bool _styleApplied;
        private int _lastDisplayedScore = -1;
        private int _lastDisplayedVillagePct = -1;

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
            _isAnimatingReveal = false;
            if (resultPanel != null)
            {
                resultPanel.SetActive(false);
            }
        }

        private void Update()
        {
            if (!_isAnimatingReveal || resultPanel == null || !resultPanel.activeSelf) return;

            _revealElapsed += Time.unscaledDeltaTime;
            float scoreT = Mathf.Clamp01(_revealElapsed / 0.85f);
            float eased = 1f - Mathf.Pow(1f - scoreT, 3f);
            int displayScore = Mathf.RoundToInt(_targetScore * eased);
            int villagePctInt = Mathf.RoundToInt(_villageSavedPct * 100f);

            if (timeRemainingText != null && (displayScore != _lastDisplayedScore || villagePctInt != _lastDisplayedVillagePct))
            {
                _lastDisplayedScore = displayScore;
                _lastDisplayedVillagePct = villagePctInt;
                timeRemainingText.text = $"Integritas Desa: <b>{villagePctInt}%</b> | Skor: <b>{displayScore} Poin</b>";
            }

            if (starImages != null)
            {
                for (int i = 0; i < starImages.Length; i++)
                {
                    if (starImages[i] == null) continue;
                    bool earned = i < _earnedStars;
                    if (!earned)
                    {
                        starImages[i].rectTransform.localScale = Vector3.one * 0.85f;
                        continue;
                    }

                    float delay = 0.22f * i;
                    float localT = Mathf.Clamp01((_revealElapsed - delay) / 0.32f);
                    float pop = localT <= 0f ? 0.01f : (localT < 0.7f
                        ? Mathf.Lerp(0.1f, 1.24f, localT / 0.7f)
                        : Mathf.Lerp(1.24f, 1.0f, (localT - 0.7f) / 0.3f));
                    starImages[i].rectTransform.localScale = Vector3.one * pop;
                }
            }

            if (_revealElapsed >= 1.15f)
            {
                _isAnimatingReveal = false;
            }
        }

        private void ApplyCozyResultStyleIfNeeded()
        {
            if (_styleApplied || resultPanel == null) return;
            _styleApplied = true;

            var reg = RuntimeAssetRegistry.Instance;
            TMP_FontAsset kalam = reg != null ? (reg.kalamBoldFont != null ? reg.kalamBoldFont : reg.kalamRegularFont) : null;
#if UNITY_EDITOR
            if (kalam == null) kalam = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Font/Kalam-Bold SDF.asset");
#endif
            if (kalam != null)
            {
                var tmps = resultPanel.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    if (tmps[i] != null) tmps[i].font = kalam;
                }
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

            ApplyCozyResultStyleIfNeeded();
            resultPanel.transform.SetAsLastSibling();
            resultPanel.SetActive(true);

            // 1. Title & Header
            if (titleText != null)
            {
                titleText.text = won ? "MISI BERHASIL! (LESTARI)" : "MISI GAGAL";
                titleText.color = won ? new Color(0.31f, 0.78f, 0.44f) : new Color(0.92f, 0.28f, 0.28f);
            }

            // 2. Calculate Evaluation Metrics (GDD 10.12)
            var gm = GameManager.Instance;
            var wm = WildlifeManager.Instance;
            var vi = VillageIntegrity.Instance;
            int extinguished = gm != null ? gm.ExtinguishedCount : 0;
            var grid = gm != null ? gm.Grid : null;

            SessionScoreResult scoreResult = ScoreCalculator.CalculateScore(grid, vi, wm, extinguished, won, reason);

            if (reasonText != null)
            {
                if (!won && grid != null)
                {
                    int totalForest = 0, scorchedForest = 0;
                    var tuning = gm != null ? gm.CurrentFireTuning : null;
                    float scorchT = tuning != null ? tuning.scorchedThreshold : 1.00f;
                    int limitPct = Mathf.RoundToInt((tuning != null ? tuning.habitatLossLimit : 0.60f) * 100f);
                    for (int x = MapLayoutData.ForestMinX; x <= MapLayoutData.ForestMaxX; x++)
                    {
                        for (int z = MapLayoutData.ForestMinZ; z <= MapLayoutData.ForestMaxZ; z++)
                        {
                            if (!grid.IsValidCoord(x, z) || grid.GetCellType(x, z) != CellType.Forest) continue;
                            totalForest++;
                            if (grid.GetHeat(x, z) >= scorchT) scorchedForest++;
                        }
                    }
                    int forestScorchedPct = totalForest > 0 ? Mathf.RoundToInt((float)scorchedForest / totalForest * 100f) : 0;
                    int vilPct = vi != null ? Mathf.RoundToInt(vi.CurrentIntegrity) : 100;
                    reasonText.text = $"{reason}\n<size=14><color=#ffcc88>(Desa: {vilPct}% | Hutan Barat Laut Hangus: {forestScorchedPct}% / Batas {limitPct}%)</color></size>";
                }
                else
                {
                    reasonText.text = reason;
                }
            }

            // 3. Update Star Icons & Reveal Animation State
            _villageSavedPct = scoreResult.villageSavedPercent;
            _targetScore = scoreResult.totalScore;
            _earnedStars = scoreResult.stars;
            _revealElapsed = 0f;
            _isAnimatingReveal = true;
            _lastDisplayedScore = 0;
            _lastDisplayedVillagePct = Mathf.RoundToInt(_villageSavedPct * 100f);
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
                timeRemainingText.text = $"Integritas Desa: <b>{Mathf.RoundToInt(scoreResult.villageSavedPercent * 100f)}%</b> | Skor: <b>0 Poin</b>";
            }

            if (bestRecordText != null)
            {
                int bestScore = PlayerPrefs.GetInt("BestScore", scoreResult.totalScore);
                int bestStars = PlayerPrefs.GetInt("BestStars", scoreResult.stars);
                bool isNewRecord = won && gm != null && gm.LastRunWasNewBestScore;
                int buffCount = Buffs.BuffManager.Instance != null ? Buffs.BuffManager.Instance.ActiveCards.Count : 0;
                string newRecordPrefix = isNewRecord ? "<color=#ffd94a><b>[REKOR BARU!]</b></color> " : "";
                string bestStarStr = bestStars switch
                {
                    3 => "[3/3 Bintang]",
                    2 => "[2/3 Bintang]",
                    1 => "[1/3 Bintang]",
                    _ => "[Belum Ada]"
                };
                bestRecordText.text = $"{newRecordPrefix}Bara Padam: <b>{scoreResult.extinguishedCount}</b> | Buff: <b>{buffCount}</b> | Rekor: <b>{bestScore} Poin {bestStarStr}</b>";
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
            Cutscenes.EndingCutsceneDirector.Instance?.ResetForNewRun();
            if (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused)
            {
                PauseMenuUI.Instance.ResumeGame();
            }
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
            Cutscenes.EndingCutsceneDirector.Instance?.ResetForNewRun();
            if (Application.CanStreamedLevelBeLoaded("MainMenu"))
            {
                SceneManager.LoadScene("MainMenu");
            }
            else if (MainMenuUI.Instance != null)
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
