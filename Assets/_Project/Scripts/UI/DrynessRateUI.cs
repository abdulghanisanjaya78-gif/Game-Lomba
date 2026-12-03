using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.UI
{
    public class DrynessRateUI : MonoBehaviour
    {
        [SerializeField] private Image fillBarImage;
        [SerializeField] private TextMeshProUGUI labelText;
        [SerializeField] private TextMeshProUGUI percentText;
        [SerializeField] private float smoothSpeed = 8f;

        private float _targetFill;
        private float _currentFill;
        private float _currentPercent;

        private void Start()
        {
            if (labelText != null)
                labelText.text = "Kekeringan";
        }

        private void OnEnable()
        {
            GameEvents.OnDrynessRateChanged += HandleDrynessChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnDrynessRateChanged -= HandleDrynessChanged;
        }

        private void Update()
        {
            _currentFill = Mathf.Lerp(_currentFill, _targetFill, Time.deltaTime * smoothSpeed);

            if (fillBarImage != null)
            {
                fillBarImage.fillAmount = _currentFill;

                if (_currentPercent <= 0.3f)
                {
                    fillBarImage.color = new Color(0.2f, 0.85f, 0.4f, 1f);
                }
                else if (_currentPercent <= 0.6f)
                {
                    fillBarImage.color = new Color(1f, 0.85f, 0.2f, 1f);
                }
                else
                {
                    float alpha = 0.6f + Mathf.PingPong(Time.time * 3f, 0.4f);
                    fillBarImage.color = new Color(1f, 0.1f, 0.1f, alpha);
                }
            }
        }

        private void HandleDrynessChanged(float rate, float percent)
        {
            _targetFill = percent;
            _currentPercent = percent;

            if (percentText != null)
                percentText.text = $"{Mathf.RoundToInt(percent * 100f)}%";
        }
    }
}
