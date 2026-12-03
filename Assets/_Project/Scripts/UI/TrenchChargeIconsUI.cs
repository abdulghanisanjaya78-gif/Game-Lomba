using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Player;

namespace ApiDiBawahTanah.UI
{
    /// <summary>
    /// Displays 5 trench charge icons (filled / recharging / empty) in the bottom-left HUD.
    /// Subscribes to GameEvents.OnTrenchChargesChanged and GameEvents.OnTrenchesLeftChanged.
    /// </summary>
    public class TrenchChargeIconsUI : MonoBehaviour
    {
        [Header("Icons")]
        [SerializeField] private Image[] chargeIcons = new Image[5];

        [Header("Colors")]
        [SerializeField] private Color filledColor      = new Color(0.3f, 0.85f, 0.5f, 1f);
        [SerializeField] private Color emptyColor       = new Color(0.3f, 0.3f,  0.35f, 0.5f);
        [SerializeField] private Color rechargingColor  = new Color(1f,   0.85f, 0.2f,  1f);

        [Header("Optional UI")]
        [SerializeField] private Image            regenProgressBar = null;
        [SerializeField] private TextMeshProUGUI  countText        = null;

        // ── state ──────────────────────────────────────────────────────────
        private int   _current      = 3;
        private int   _max          = 5;
        private float _regenProgress = 0f;
        private int   _lastCountCurrent = int.MinValue;
        private int   _lastCountMax     = int.MinValue;

        // ── lifecycle ──────────────────────────────────────────────────────
        private void OnEnable()
        {
            GameEvents.OnTrenchChargesChanged  += HandleTrenchChargesChanged;
            GameEvents.OnTrenchesLeftChanged   += HandleTrenchesLeftChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnTrenchChargesChanged  -= HandleTrenchChargesChanged;
            GameEvents.OnTrenchesLeftChanged   -= HandleTrenchesLeftChanged;
        }

        private void Start()
        {
            // Seed initial state from ToolController if available
            var tc = Object.FindAnyObjectByType<ToolController>();
            if (tc != null)
            {
                Refresh(tc.RemainingTrenches, tc.MaxTrenchCharges, 0f);
            }
        }

        private void Update()
        {
            // Pulse the regenProgressBar alpha while recharging
            if (regenProgressBar != null && regenProgressBar.gameObject.activeInHierarchy && _current < _max)
            {
                float alpha = 0.5f + 0.5f * Mathf.PingPong(Time.time * 3f, 1f);
                Color c = regenProgressBar.color;
                c.a = alpha;
                regenProgressBar.color = c;
            }
        }

        // ── event handlers ─────────────────────────────────────────────────
        private void HandleTrenchChargesChanged(int cur, int max, float regen)
        {
            _current      = cur;
            _max          = max;
            _regenProgress = regen;
            Refresh(cur, max, regen);
        }

        private void HandleTrenchesLeftChanged(int remaining)
        {
            Refresh(remaining, _max, _regenProgress);
        }

        // ── core refresh ───────────────────────────────────────────────────
        private void Refresh(int current, int max, float regenProgress)
        {
            if (chargeIcons == null) return;

            for (int i = 0; i < chargeIcons.Length; i++)
            {
                if (chargeIcons[i] == null) continue;

                // Show only slots within [0, max)
                bool active = i < max;
                chargeIcons[i].gameObject.SetActive(active);

                if (!active) continue;

                if (i < current)
                {
                    chargeIcons[i].color = filledColor;
                }
                else if (i == current && current < max)
                {
                    // The next-to-fill slot shows the recharge tint
                    chargeIcons[i].color = rechargingColor;
                }
                else
                {
                    chargeIcons[i].color = emptyColor;
                }
            }

            // Progress bar
            if (regenProgressBar != null)
            {
                regenProgressBar.fillAmount = regenProgress;
            }

            // Count label (update string only when value changes)
            if (countText != null && (_lastCountCurrent != current || _lastCountMax != max))
            {
                _lastCountCurrent = current;
                _lastCountMax = max;
                countText.text = $"{current}/{max}";
            }
        }
    }
}
