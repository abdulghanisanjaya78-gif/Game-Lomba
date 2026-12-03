using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.UI
{
    /// <summary>
    /// Displays the village integrity bar (0-100) with home icon, smooth lerp, and flashing warning states (GDD 10.10 & 12).
    /// </summary>
    public class VillageIntegrityBarUI : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private Image fillBarImage;
        [SerializeField] private TextMeshProUGUI valueText;
        [SerializeField] private Image houseIconImage;

        [Header("Colors")]
        [SerializeField] private Color healthyColor = new Color(0.2f, 0.9f, 0.4f, 1f);
        [SerializeField] private Color warningColor = new Color(1.0f, 0.85f, 0.2f, 1f);
        [SerializeField] private Color criticalColor = new Color(1.0f, 0.25f, 0.25f, 1f);
        [SerializeField] private float smoothSpeed = 10f;

        private float _targetFill = 1f;
        private float _currentFill = 1f;
        private bool _isDestroyed = false;

        private void OnEnable()
        {
            GameEvents.OnVillageIntegrityChanged += HandleIntegrityChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnVillageIntegrityChanged -= HandleIntegrityChanged;
        }

        private void Update()
        {
            _currentFill = Mathf.Lerp(_currentFill, _targetFill, Time.deltaTime * smoothSpeed);

            if (fillBarImage != null)
            {
                fillBarImage.fillAmount = _currentFill;

                if (_isDestroyed)
                {
                    fillBarImage.color = criticalColor;
                }
                else if (_currentFill >= 0.7f)
                {
                    fillBarImage.color = healthyColor;
                }
                else if (_currentFill >= 0.4f)
                {
                    fillBarImage.color = warningColor;
                }
                else
                {
                    // Flash critical when < 40% (GDD 12)
                    float flash = 0.5f + Mathf.PingPong(Time.time * 4f, 0.5f);
                    fillBarImage.color = new Color(criticalColor.r, criticalColor.g, criticalColor.b, flash);
                }
            }

            if (houseIconImage != null && _currentFill < 0.4f && !_isDestroyed)
            {
                float pulse = 0.6f + Mathf.PingPong(Time.time * 4f, 0.4f);
                Color c = criticalColor;
                c.a = pulse;
                houseIconImage.color = c;
            }
        }

        private void HandleIntegrityChanged(float current, float max)
        {
            float maxVal = max > 0f ? max : 100f;
            _targetFill = Mathf.Clamp01(current / maxVal);
            int pct = Mathf.RoundToInt(_targetFill * 100f);

            if (current <= 0f)
            {
                _isDestroyed = true;
                if (valueText != null)
                {
                    valueText.text = "<color=#FF4444>RUNTUH!</color>";
                }
            }
            else
            {
                _isDestroyed = false;
                if (valueText != null)
                {
                    valueText.text = $"{pct}%";
                }
            }
        }
    }
}
