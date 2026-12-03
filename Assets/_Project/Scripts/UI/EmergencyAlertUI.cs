using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Village;

namespace ApiDiBawahTanah.UI
{
    /// <summary>
    /// Persistent zone emergency banner kept separate from FloatingToastUI so critical
    /// Village/Forest fire alerts are never overwritten by ordinary action toasts ("Terlalu jauh!").
    /// Strictly inspects SURFACE fires (heat >= 0.70) or Forest scorch ratio — never hidden embers.
    /// </summary>
    public class EmergencyAlertUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private TextMeshProUGUI alertText;
        [SerializeField] private float scanInterval = 0.30f;

        private float _scanTimer = 0f;
        private bool _isActiveAlert = false;
        private Color _baseBgColor = new Color(0.85f, 0.16f, 0.14f, 0.94f);

        private void Awake()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (backgroundImage == null) backgroundImage = GetComponent<Image>();
            if (alertText == null) alertText = GetComponentInChildren<TextMeshProUGUI>(true);

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
            }
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += HandleLevelStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= HandleLevelStarted;
        }

        private void HandleLevelStarted()
        {
            _scanTimer = 0f;
            _isActiveAlert = false;
            if (canvasGroup != null) canvasGroup.alpha = 0f;
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsGameActive)
            {
                _isActiveAlert = false;
                if (canvasGroup != null) canvasGroup.alpha = 0f;
                return;
            }

            _scanTimer += Time.deltaTime;
            if (_scanTimer >= scanInterval)
            {
                _scanTimer = 0f;
                EvaluateAlerts(gm);
            }

            if (canvasGroup != null)
            {
                float targetAlpha = _isActiveAlert ? 1f : 0f;
                canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, targetAlpha, Time.unscaledDeltaTime * 6f);
            }

            if (_isActiveAlert && backgroundImage != null)
            {
                float pulse = 0.80f + 0.20f * Mathf.Sin(Time.unscaledTime * 7.5f);
                Color c = _baseBgColor;
                c.a = pulse;
                backgroundImage.color = c;
            }
        }

        private void EvaluateAlerts(GameManager gm)
        {
            var vi = VillageIntegrity.Instance;
            if (vi != null && vi.BurningVillageCells > 0)
            {
                _isActiveAlert = true;
                _baseBgColor = new Color(0.88f, 0.12f, 0.12f, 0.95f);
                if (alertText != null)
                {
                    alertText.text = $"[ ! ] DARURAT DESA! Api membakar pemukiman ({vi.NearestThreatDirectionText}) — Integritas {Mathf.RoundToInt(vi.CurrentIntegrity)}%";
                }
                return;
            }

            if (vi != null && vi.HasSurfaceThreat)
            {
                _isActiveAlert = true;
                _baseBgColor = new Color(0.90f, 0.24f, 0.12f, 0.94f);
                if (alertText != null)
                {
                    string side = string.IsNullOrEmpty(vi.NearestThreatDirectionText) ? "Tenggara" : vi.NearestThreatDirectionText;
                    alertText.text = $"[ ! ] DESA TERANCAM! Api menyala di {side}!";
                }
                return;
            }

            var expDir = ExplosiveFireDirector.Instance;
            if (expDir != null && expDir.HasActiveArmedFire)
            {
                _isActiveAlert = true;
                _baseBgColor = new Color(0.76f, 0.16f, 0.48f, 0.95f);
                if (alertText != null)
                {
                    int secLeft = Mathf.Max(1, Mathf.CeilToInt(expDir.FuseRemaining));
                    alertText.text = $"[ ! ] API LETUP ({secLeft}d)! Padamkan sebelum meledak lompati sungai/parit!";
                }
                return;
            }

            // Check Forest Sanctuary (Northwest) surface fires or high scorched ratio
            var grid = gm.Grid;
            if (grid != null)
            {
                var tuning = gm.CurrentFireTuning;
                float burnThresh = tuning != null ? tuning.burningThreshold : 0.70f;
                float scorchThresh = tuning != null ? tuning.scorchedThreshold : 1.00f;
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

                if (burningForest > 0 || scorchedFrac >= 0.30f)
                {
                    _isActiveAlert = true;
                    _baseBgColor = new Color(0.86f, 0.36f, 0.08f, 0.94f);
                    if (alertText != null)
                    {
                        alertText.text = burningForest > 0
                            ? $"[ ! ] DARURAT HUTAN! Cagar Alam (Barat Laut) terbakar — Hangus {scorchedPct}%/{limitPct}%"
                            : $"[ ! ] PERINGATAN HUTAN! Cagar Alam Barat Laut hangus {scorchedPct}% (Batas kalah {limitPct}%)";
                    }
                    return;
                }
            }

            _isActiveAlert = false;
        }
    }
}
