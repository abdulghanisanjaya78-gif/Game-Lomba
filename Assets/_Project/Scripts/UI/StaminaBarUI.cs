using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.UI
{
    public class StaminaBarUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private Image fillBarImage;
        [SerializeField] private Image ghostTrailImage;
        [SerializeField] private TextMeshProUGUI labelText;
        [SerializeField] private TextMeshProUGUI percentText;
        [SerializeField] private Image iconImage;

        [Header("Color Palette")]
        [SerializeField] private Color normalColor = new Color(0.22f, 0.88f, 0.48f, 1f);   // Emerald Green
        [SerializeField] private Color warningColor = new Color(1.0f, 0.72f, 0.16f, 1f);  // Amber Gold
        [SerializeField] private Color exhaustedColor = new Color(0.95f, 0.24f, 0.24f, 1f); // Critical Red
        [SerializeField] private float smoothSpeed = 12f;
        [SerializeField] private float ghostCatchupSpeed = 3.2f;

        private float _targetFill = 1.0f;
        private float _currentFill = 1.0f;
        private float _ghostFill = 1.0f;
        private bool _isExhausted = false;
        private int _lastDisplayedPct = -1;
        private int _lastLabelState = -1;

        private void Awake()
        {
            if (fillBarImage != null)
            {
                fillBarImage.fillAmount = 1.0f;
                fillBarImage.color = normalColor;
            }
            if (ghostTrailImage != null)
            {
                ghostTrailImage.fillAmount = 1.0f;
            }
            if (labelText != null)
            {
                labelText.text = "[Shift] Lari";
            }
            if (percentText != null)
            {
                percentText.text = "100%";
            }
        }

        private void OnEnable()
        {
            GameEvents.OnStaminaChanged += HandleStaminaChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnStaminaChanged -= HandleStaminaChanged;
        }

        private void Update()
        {
            _currentFill = Mathf.Lerp(_currentFill, _targetFill, Time.deltaTime * smoothSpeed);
            _ghostFill = _currentFill > _ghostFill
                ? _currentFill
                : Mathf.Lerp(_ghostFill, _currentFill, Time.deltaTime * ghostCatchupSpeed);

            if (ghostTrailImage != null)
            {
                ghostTrailImage.fillAmount = _ghostFill;
            }

            if (fillBarImage != null)
            {
                fillBarImage.fillAmount = _currentFill;

                if (_isExhausted)
                {
                    // Flash red warning pulse when exhausted
                    float pulse = 0.55f + Mathf.PingPong(Time.time * 6f, 0.45f);
                    fillBarImage.color = new Color(exhaustedColor.r, exhaustedColor.g, exhaustedColor.b, pulse);
                }
                else if (_currentFill > 0.35f)
                {
                    fillBarImage.color = normalColor;
                }
                else
                {
                    fillBarImage.color = warningColor;
                }
            }
        }

        private void HandleStaminaChanged(float current, float max, bool isExhausted)
        {
            _isExhausted = isExhausted;
            _targetFill = max > 0f ? Mathf.Clamp01(current / max) : 0f;

            int labelState = isExhausted ? 1 : 0;
            bool stateChanged = labelState != _lastLabelState;
            if (stateChanged)
            {
                _lastLabelState = labelState;
                if (labelText != null)
                {
                    labelText.text = isExhausted ? "<color=#FF4D4D>[!] LELAH</color>" : "[Shift] LARI";
                }
            }

            if (percentText != null)
            {
                if (isExhausted)
                {
                    if (stateChanged)
                    {
                        _lastDisplayedPct = -1;
                        percentText.text = "<color=#FF4D4D>PULIH...</color>";
                    }
                }
                else
                {
                    int pct = Mathf.RoundToInt(_targetFill * 100f);
                    if (stateChanged || pct != _lastDisplayedPct)
                    {
                        _lastDisplayedPct = pct;
                        percentText.text = $"{pct}%";
                    }
                }
            }
        }
    }
}
