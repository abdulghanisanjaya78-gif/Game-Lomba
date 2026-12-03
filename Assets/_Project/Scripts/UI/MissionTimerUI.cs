using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Wildlife;
using ApiDiBawahTanah.Village;
using ApiDiBawahTanah.Buffs;

namespace ApiDiBawahTanah.UI
{
    public class MissionTimerUI : MonoBehaviour
    {
        [Header("Timer Header & Weather Timeline")]
        [SerializeField] private TextMeshProUGUI timerText;
        [SerializeField] private TextMeshProUGUI objectiveTitleText;
        [SerializeField] private Image weatherProgressFill;
        [SerializeField] private Image weatherIconImage;
        [SerializeField] private Sprite weatherSunSprite;
        [SerializeField] private Sprite weatherRainSprite;
        [SerializeField] private TextMeshProUGUI weatherPhaseText;

        [Header("Protected Zones Status & Micro-Bars")]
        [SerializeField] private bool compactPillMode = false;
        [SerializeField] private TextMeshProUGUI villageStatusText;
        [SerializeField] private Image villageFillBar;
        [SerializeField] private TextMeshProUGUI forestHealthText;
        [SerializeField] private Image forestFillBar;
        [SerializeField] private TextMeshProUGUI sanctuaryStatusText;

        [Header("Buff Card Milestone Progress")]
        [SerializeField] private Image draftMilestoneFillBar;
        [SerializeField] private TextMeshProUGUI draftMilestoneText;

        [Header("Timer Colors")]
        [SerializeField] private Color normalColor = Color.white;
        [SerializeField] private Color warningColor = new Color(1.0f, 0.85f, 0.2f, 1.0f);
        [SerializeField] private Color urgentColor = new Color(1.0f, 0.3f, 0.25f, 1.0f);

        private float _agitatedNoticeTimer = 0f;
        private float _forestScanTimer = 0f;
        private bool _isVillageLost = false;
        private float _targetVillageFill = 1f;
        private float _targetForestFill = 1f;
        private float _targetDraftFill = 0f;

        private int _lastTimerMinutes = -1;
        private int _lastTimerSeconds = -1;
        private int _lastWeatherPhase = -1; // 0=tutorial, 1=cerah, 2=mendung, 3=hujan
        private int _lastTimerColorTier = -1; // 0=tutorial, 1=normal, 2=warning, 3=urgent
        private int _lastForestSafePct = -1;
        private int _lastForestTier = -1;
        private bool _lastForestBurning = false;

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += RefreshLevelInfo;
            GameEvents.OnTutorialStateChanged += HandleTutorialStateChanged;
            GameEvents.OnWildlifeAgitated += HandleWildlifeAgitated;
            GameEvents.OnWildlifeLost += HandleWildlifeLost;
            GameEvents.OnProtectedCellLost += HandleProtectedCellLost;
            GameEvents.OnVillageIntegrityChanged += HandleVillageIntegrityChanged;
            GameEvents.OnCellExtinguished += HandleExtinguishedForMilestone;
            GameEvents.OnBuffsChanged += RefreshDraftMilestone;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= RefreshLevelInfo;
            GameEvents.OnTutorialStateChanged -= HandleTutorialStateChanged;
            GameEvents.OnWildlifeAgitated -= HandleWildlifeAgitated;
            GameEvents.OnWildlifeLost -= HandleWildlifeLost;
            GameEvents.OnProtectedCellLost -= HandleProtectedCellLost;
            GameEvents.OnVillageIntegrityChanged -= HandleVillageIntegrityChanged;
            GameEvents.OnCellExtinguished -= HandleExtinguishedForMilestone;
            GameEvents.OnBuffsChanged -= RefreshDraftMilestone;
        }

        private void Start()
        {
            RefreshLevelInfo();
        }

        private void HandleTutorialStateChanged(bool isActive)
        {
            UpdateObjectiveTitle(isActive);
        }

        private void UpdateObjectiveTitle(bool isTutorialActive)
        {
            if (objectiveTitleText != null)
            {
                if (compactPillMode)
                {
                    objectiveTitleText.text = isTutorialActive ? "LATIHAN • PAUSE" : "MENUJU HUJAN";
                }
                else
                {
                    objectiveTitleText.text = isTutorialActive
                        ? "LATIHAN LAPANGAN • TIMER DIJEDA"
                        : "MENUJU HUJAN TURUN";
                }
            }
            if (weatherPhaseText != null)
            {
                if (isTutorialActive)
                {
                    _lastWeatherPhase = 0;
                    weatherPhaseText.text = "LATIHAN";
                    weatherPhaseText.color = new Color(0.32f, 0.92f, 1.0f, 1f);
                }
                else
                {
                    _lastWeatherPhase = -1;
                }
            }
        }

        public void RefreshLevelInfo()
        {
            _isVillageLost = false;
            _targetVillageFill = 1f;
            _targetForestFill = 1f;
            _lastTimerMinutes = -1;
            _lastTimerSeconds = -1;
            _lastWeatherPhase = -1;
            _lastTimerColorTier = -1;
            _lastForestSafePct = -1;
            _lastForestTier = -1;
            _lastForestBurning = false;
            bool inTutorial = TutorialDirector.Instance != null && TutorialDirector.Instance.IsTutorialActive;
            UpdateObjectiveTitle(inTutorial);

            var vi = VillageIntegrity.Instance;
            if (vi != null)
            {
                HandleVillageIntegrityChanged(vi.CurrentIntegrity, vi.MaxIntegrity);
            }
            else
            {
                UpdateVillageDisplay("100%", new Color(0.35f, 0.94f, 0.50f, 1f));
            }

            UpdateForestHealthDisplay();
            UpdateSanctuaryDisplay();
            RefreshDraftMilestone();
        }

        private void HandleExtinguishedForMilestone(GridCoord _)
        {
            RefreshDraftMilestone();
        }

        private void RefreshDraftMilestone()
        {
            var draftDir = CardDraftDirector.Instance;
            if (draftDir == null) return;
            int cnt = draftDir.ExtinguishedCount;
            int target = Mathf.Max(1, draftDir.NextMilestoneTarget);
            _targetDraftFill = Mathf.Clamp01((float)cnt / target);

            if (draftMilestoneText != null)
            {
                draftMilestoneText.text = compactPillMode
                    ? $"<color=#FFE066><b>{cnt}/{target}</b></color>"
                    : $"Kartu Buff: <color=#FFE066><b>{cnt}/{target}</b></color>";
            }
        }

        private void Update()
        {
            // 1. Timer countdown & Frostpunk-style Rain Arrival Timeline
            if (GameManager.Instance != null && timerText != null)
            {
                var gm = GameManager.Instance;
                float time = gm.TimeRemaining;
                float totalDur = gm.CurrentFireTuning != null ? Mathf.Max(1f, gm.CurrentFireTuning.sessionDuration) : 480f;
                float rainProgress = Mathf.Clamp01(gm.SessionTime / totalDur);
                int minutes = Mathf.FloorToInt(time / 60f);
                int seconds = Mathf.FloorToInt(time % 60f);

                bool inTutorial = TutorialDirector.Instance != null && TutorialDirector.Instance.IsTutorialActive;
                if (minutes != _lastTimerMinutes || seconds != _lastTimerSeconds)
                {
                    _lastTimerMinutes = minutes;
                    _lastTimerSeconds = seconds;
                    timerText.text = $"{minutes:00}:{seconds:00}";
                }

                if (inTutorial)
                {
                    if (_lastTimerColorTier != 0)
                    {
                        _lastTimerColorTier = 0;
                        timerText.color = new Color(0.32f, 0.92f, 1.0f, 1f);
                    }
                }
                else if (time > 60f)
                {
                    if (_lastTimerColorTier != 1)
                    {
                        _lastTimerColorTier = 1;
                        timerText.color = normalColor;
                    }
                }
                else if (time > 30f)
                {
                    if (_lastTimerColorTier != 2)
                    {
                        _lastTimerColorTier = 2;
                        timerText.color = warningColor;
                    }
                }
                else
                {
                    _lastTimerColorTier = 3;
                    float pulse = 0.75f + Mathf.PingPong(Time.time * 4f, 0.25f);
                    Color c = urgentColor;
                    c.a = pulse;
                    timerText.color = c;
                }

                if (weatherProgressFill != null)
                {
                    weatherProgressFill.fillAmount = rainProgress;
                    if (inTutorial)
                        weatherProgressFill.color = new Color(0.28f, 0.88f, 1.0f, 1f);
                    else if (time <= 0.1f)
                        weatherProgressFill.color = new Color(0.25f, 0.85f, 1.0f, 1f);
                    else if (time <= 30f)
                        weatherProgressFill.color = new Color(0.50f, 0.78f, 1.0f, 1f);
                    else
                        weatherProgressFill.color = new Color(0.98f, 0.74f, 0.24f, 1f);
                }

                if (weatherPhaseText != null && !inTutorial)
                {
                    int targetPhase = time <= 0.1f ? 3 : (time <= 30f ? 2 : 1);
                    if (targetPhase != _lastWeatherPhase)
                    {
                        _lastWeatherPhase = targetPhase;
                        if (targetPhase == 3)
                        {
                            weatherPhaseText.text = "HUJAN!";
                            weatherPhaseText.color = new Color(0.35f, 0.92f, 1.0f, 1f);
                        }
                        else if (targetPhase == 2)
                        {
                            weatherPhaseText.text = "MENDUNG!";
                            weatherPhaseText.color = new Color(0.62f, 0.85f, 1.0f, 1f);
                        }
                        else
                        {
                            weatherPhaseText.text = "CERAH";
                            weatherPhaseText.color = new Color(1.0f, 0.82f, 0.34f, 1f);
                        }
                    }
                }
            }

            // Smooth fill animations on Sector Card micro-bars
            float dt = Time.deltaTime;
            if (villageFillBar != null)
                villageFillBar.fillAmount = Mathf.Lerp(villageFillBar.fillAmount, _targetVillageFill, dt * 8f);
            if (forestFillBar != null)
                forestFillBar.fillAmount = Mathf.Lerp(forestFillBar.fillAmount, _targetForestFill, dt * 8f);
            if (draftMilestoneFillBar != null)
                draftMilestoneFillBar.fillAmount = Mathf.Lerp(draftMilestoneFillBar.fillAmount, _targetDraftFill, dt * 10f);

            // 2. Refresh Forest Habitat Integrity periodically (tracks real lose condition >= 60% scorched)
            _forestScanTimer += Time.deltaTime;
            if (_forestScanTimer >= 0.5f)
            {
                _forestScanTimer = 0f;
                UpdateForestHealthDisplay();
            }

            // 3. Sanctuary wildlife status timer countdown
            if (_agitatedNoticeTimer > 0f)
            {
                _agitatedNoticeTimer -= Time.deltaTime;
                if (_agitatedNoticeTimer <= 0f)
                {
                    UpdateSanctuaryDisplay();
                }
            }
        }

        private void HandleVillageIntegrityChanged(float current, float max)
        {
            if (_isVillageLost) return;

            _targetVillageFill = Mathf.Clamp01(current / Mathf.Max(1f, max));
            int pct = Mathf.RoundToInt(current);
            if (pct <= 0)
            {
                _isVillageLost = true;
                UpdateVillageDisplay("RUNTUH!", new Color(1f, 0.2f, 0.2f, 1f));
                return;
            }

            Color col;
            if (pct >= 70) col = new Color(0.35f, 0.94f, 0.50f, 1f);
            else if (pct >= 40) col = new Color(1.0f, 0.85f, 0.2f, 1f);
            else
            {
                float flash = Mathf.PingPong(Time.time * 4f, 1f);
                col = Color.Lerp(new Color(1f, 0.25f, 0.25f, 1f), new Color(1f, 0.65f, 0.2f, 1f), flash);
            }

            UpdateVillageDisplay($"{pct}%", col);
        }

        private void UpdateForestHealthDisplay()
        {
            if (forestHealthText == null) return;

            var gm = GameManager.Instance;
            var grid = gm != null ? gm.Grid : null;
            if (grid == null)
            {
                _targetForestFill = 1f;
                if (forestFillBar != null) forestFillBar.color = new Color(0.35f, 0.94f, 0.50f, 1f);
                forestHealthText.text = compactPillMode ? "<color=#4ef289><b>100%</b></color>" : "Hutan: <color=#4ef289><b>100%</b></color>";
                return;
            }

            var tuning = gm.CurrentFireTuning;
            float scorchThresh = tuning != null ? tuning.scorchedThreshold : 1.00f;
            float burnThresh = tuning != null ? tuning.burningThreshold : 0.70f;
            float lossLimit = tuning != null ? tuning.habitatLossLimit : 0.60f;

            int totalForest = 0, scorchedForest = 0, burningForest = 0;
            for (int x = MapLayoutData.ForestMinX; x <= MapLayoutData.ForestMaxX; x++)
            {
                for (int z = MapLayoutData.ForestMinZ; z <= MapLayoutData.ForestMaxZ; z++)
                {
                    if (!grid.IsValidCoord(x, z) || grid.GetCellType(x, z) != CellType.Forest) continue;
                    totalForest++;
                    float h = grid.GetHeat(x, z);
                    if (h >= scorchThresh) scorchedForest++;
                    else if (h >= burnThresh) burningForest++;
                }
            }

            float scorchedFrac = totalForest > 0 ? (float)scorchedForest / totalForest : 0f;
            int scorchedPct = Mathf.RoundToInt(scorchedFrac * 100f);
            int limitPct = Mathf.RoundToInt(lossLimit * 100f);
            int safePct = Mathf.Max(0, 100 - scorchedPct);
            _targetForestFill = Mathf.Clamp01(1f - scorchedFrac);

            bool hasBurning = burningForest > 0;
            int tier = (scorchedFrac >= lossLimit * 0.65f || hasBurning) ? 2 : (scorchedFrac >= 0.15f ? 1 : 0);
            if (safePct == _lastForestSafePct && tier == _lastForestTier && hasBurning == _lastForestBurning)
            {
                return;
            }
            _lastForestSafePct = safePct;
            _lastForestTier = tier;
            _lastForestBurning = hasBurning;

            if (tier == 2)
            {
                if (forestFillBar != null) forestFillBar.color = new Color(1.0f, 0.28f, 0.24f, 1f);
                string tag = hasBurning ? "TERBAKAR!" : $"Kalah {limitPct}%";
                forestHealthText.text = compactPillMode
                    ? $"<color=#ff5252><b>{safePct}% !</b></color>"
                    : $"Hutan: <color=#ff5252><b>{safePct}% ({tag})</b></color>";
            }
            else if (tier == 1)
            {
                if (forestFillBar != null) forestFillBar.color = new Color(1.0f, 0.80f, 0.22f, 1f);
                forestHealthText.text = compactPillMode
                    ? $"<color=#ffcc33><b>{safePct}%</b></color>"
                    : $"Hutan: <color=#ffcc33><b>{safePct}%</b></color>";
            }
            else
            {
                if (forestFillBar != null) forestFillBar.color = new Color(0.35f, 0.94f, 0.50f, 1f);
                forestHealthText.text = compactPillMode
                    ? $"<color=#4ef289><b>{safePct}%</b></color>"
                    : $"Hutan: <color=#4ef289><b>{safePct}%</b></color>";
            }
        }

        private void HandleWildlifeAgitated(WildlifeAgent agent, string reason)
        {
            _agitatedNoticeTimer = 4.0f;
            if (sanctuaryStatusText != null)
            {
                sanctuaryStatusText.text = compactPillMode
                    ? "<color=#ffcc00><b>Gelisah!</b></color>"
                    : "Satwa Hutan: <color=#ffcc00>Gelisah!</color>";
            }
        }

        private void HandleWildlifeLost(WildlifeAgent agent)
        {
            UpdateSanctuaryDisplay();
        }

        private void HandleProtectedCellLost(GridCoord coord, CellType type)
        {
            if (type == CellType.Village && !_isVillageLost)
            {
                _isVillageLost = true;
                UpdateVillageDisplay("RUNTUH!", new Color(1f, 0.2f, 0.2f, 1f));
            }
        }

        private void UpdateSanctuaryDisplay()
        {
            if (sanctuaryStatusText == null) return;

            var wm = WildlifeManager.Instance;
            if (wm != null)
            {
                int alive = wm.AliveCount;
                int total = wm.TotalCount;
                if (alive == total)
                {
                    sanctuaryStatusText.text = compactPillMode
                        ? $"<color=#4ef289><b>{alive}/{total} Aman</b></color>"
                        : $"Satwa: <color=#4ef289><b>{alive}/{total} Aman</b></color>";
                }
                else
                {
                    sanctuaryStatusText.text = compactPillMode
                        ? $"<color=#ff4d4d><b>{alive}/{total} !</b></color>"
                        : $"Satwa: <color=#ff4d4d><b>{alive}/{total} Terancam!</b></color>";
                }
            }
            else
            {
                sanctuaryStatusText.text = compactPillMode
                    ? "<color=#4ef289><b>8/8 Aman</b></color>"
                    : "Satwa: <color=#4ef289><b>8/8 Aman</b></color>";
            }
        }

        private void UpdateVillageDisplay(string status, Color color)
        {
            if (villageFillBar != null)
            {
                villageFillBar.color = color;
            }
            if (villageStatusText != null)
            {
                string hex = ColorUtility.ToHtmlStringRGB(color);
                villageStatusText.text = compactPillMode
                    ? $"<color=#{hex}><b>{status}</b></color>"
                    : $"Desa: <color=#{hex}><b>{status}</b></color>";
            }
        }
    }
}
