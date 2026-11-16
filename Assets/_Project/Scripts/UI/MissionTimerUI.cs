using UnityEngine;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Wildlife;
using ApiDiBawahTanah.Village;

namespace ApiDiBawahTanah.UI
{
    public class MissionTimerUI : MonoBehaviour
    {
        [Header("Timer Header")]
        [SerializeField] private TextMeshProUGUI timerText;
        [SerializeField] private TextMeshProUGUI objectiveTitleText;

        [Header("Protected Zones Status")]
        [SerializeField] private TextMeshProUGUI villageStatusText;
        [SerializeField] private TextMeshProUGUI sanctuaryStatusText;

        [Header("Timer Colors")]
        [SerializeField] private Color normalColor = Color.white;
        [SerializeField] private Color warningColor = new Color(1.0f, 0.85f, 0.2f, 1.0f);
        [SerializeField] private Color urgentColor = new Color(1.0f, 0.3f, 0.25f, 1.0f);

        private float _agitatedNoticeTimer = 0f;
        private bool _isVillageLost = false;

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += RefreshLevelInfo;
            GameEvents.OnWildlifeAgitated += HandleWildlifeAgitated;
            GameEvents.OnWildlifeLost += HandleWildlifeLost;
            GameEvents.OnProtectedCellLost += HandleProtectedCellLost;
            GameEvents.OnVillageIntegrityChanged += HandleVillageIntegrityChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= RefreshLevelInfo;
            GameEvents.OnWildlifeAgitated -= HandleWildlifeAgitated;
            GameEvents.OnWildlifeLost -= HandleWildlifeLost;
            GameEvents.OnProtectedCellLost -= HandleProtectedCellLost;
            GameEvents.OnVillageIntegrityChanged -= HandleVillageIntegrityChanged;
        }

        private void Start()
        {
            RefreshLevelInfo();
        }

        public void RefreshLevelInfo()
        {
            _isVillageLost = false;
            if (objectiveTitleText != null)
            {
                objectiveTitleText.text = "MISI: BERTAHAN SAMPAI HUJAN (8 MENIT)";
            }

            var vi = VillageIntegrity.Instance;
            if (vi != null)
            {
                HandleVillageIntegrityChanged(vi.CurrentIntegrity, vi.MaxIntegrity);
            }
            else
            {
                UpdateVillageDisplay("100%", new Color(0.3f, 0.9f, 0.4f, 1f));
            }

            UpdateSanctuaryDisplay();
        }

        private void Update()
        {
            // 1. Timer countdown from GameManager
            if (GameManager.Instance != null && timerText != null)
            {
                float time = GameManager.Instance.TimeRemaining;
                int minutes = Mathf.FloorToInt(time / 60f);
                int seconds = Mathf.FloorToInt(time % 60f);

                timerText.text = $"{minutes:00}:{seconds:00}";

                if (time > 60f)
                {
                    timerText.color = normalColor;
                }
                else if (time > 30f)
                {
                    timerText.color = warningColor;
                }
                else
                {
                    // Pulse red in last 30s
                    float pulse = 0.75f + Mathf.PingPong(Time.time * 4f, 0.25f);
                    Color c = urgentColor;
                    c.a = pulse;
                    timerText.color = c;
                }
            }

            // 2. Sanctuary status timer countdown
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

            int pct = Mathf.RoundToInt(current);
            if (pct <= 0)
            {
                _isVillageLost = true;
                UpdateVillageDisplay("RUNTUH!", new Color(1f, 0.2f, 0.2f, 1f));
                return;
            }

            Color col;
            if (pct >= 70) col = new Color(0.3f, 0.9f, 0.4f, 1f);
            else if (pct >= 40) col = new Color(1.0f, 0.85f, 0.2f, 1f);
            else
            {
                // Flashing red when < 40% (GDD 12)
                float flash = Mathf.PingPong(Time.time * 4f, 1f);
                col = Color.Lerp(new Color(1f, 0.25f, 0.25f, 1f), new Color(1f, 0.65f, 0.2f, 1f), flash);
            }

            UpdateVillageDisplay($"{pct}%", col);
        }

        private void HandleWildlifeAgitated(WildlifeAgent agent, string reason)
        {
            _agitatedNoticeTimer = 4.0f;
            if (sanctuaryStatusText != null)
            {
                sanctuaryStatusText.text = "Cagar Alam: <color=#ffcc00>Satwa Gelisah!</color>";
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
                    sanctuaryStatusText.text = $"Cagar Alam: <color=#4ef289>{alive}/{total} Aman</color>";
                }
                else
                {
                    sanctuaryStatusText.text = $"Cagar Alam: <color=#ff4d4d>{alive}/{total} Terancam!</color>";
                }
            }
            else
            {
                sanctuaryStatusText.text = "Cagar Alam: <color=#4ef289>8/8 Aman</color>";
            }
        }

        private void UpdateVillageDisplay(string status, Color color)
        {
            if (villageStatusText == null) return;
            string hex = ColorUtility.ToHtmlStringRGB(color);
            villageStatusText.text = $"Integritas Desa: <color=#{hex}><b>{status}</b></color>";
        }
    }
}
