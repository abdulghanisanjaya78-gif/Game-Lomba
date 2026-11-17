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
        [SerializeField] private TextMeshProUGUI labelText;
        [SerializeField] private TextMeshProUGUI percentText;
        [SerializeField] private Image iconImage;

        [Header("Color Palette")]
        [SerializeField] private Color normalColor = new Color(0.18f, 0.85f, 0.44f, 1f);   // Emerald Green
        [SerializeField] private Color warningColor = new Color(1.0f, 0.72f, 0.12f, 1f);  // Amber Gold
        [SerializeField] private Color exhaustedColor = new Color(0.95f, 0.22f, 0.22f, 1f); // Critical Red
        [SerializeField] private float smoothSpeed = 12f;

        private float _targetFill = 1.0f;
        private float _currentFill = 1.0f;
        private bool _isExhausted = false;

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

            if (labelText != null)
            {
                labelText.text = isExhausted ? "<color=#FF4D4D>[!] LELAH</color>" : "[Shift] LARI";
            }

            if (percentText != null)
            {
                if (isExhausted)
                {
                    percentText.text = "<color=#FF4D4D>PULIH...</color>";
                }
                else
                {
                    percentText.text = $"{Mathf.RoundToInt(_targetFill * 100f)}%";
                }
            }
        }
    }
}
