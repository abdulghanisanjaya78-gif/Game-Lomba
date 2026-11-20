using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.UI
{
    public class WaterGaugeUI : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private Image fillBarImage;
        [SerializeField] private TextMeshProUGUI readoutText;
        [SerializeField] private GameObject refillBadgeObject;
        [SerializeField] private TextMeshProUGUI refillText;

        [Header("Styling")]
        [SerializeField] private Color normalColor = Color.white;                             // Natural sprite glossy blue
        [SerializeField] private Color lowWaterColor = new Color(1.0f, 0.7f, 0.3f, 1.0f);    // Warning amber
        [SerializeField] private Color emptyColor = new Color(1.0f, 0.35f, 0.35f, 1.0f);     // Critical red
        [SerializeField] private float smoothSpeed = 10f;

        private float _targetFill = 1.0f;
        private float _currentFill = 1.0f;
        private float _currentAmount = 100f;
        private float _maxAmount = 100f;
        private bool _isRefilling = false;

        private void Awake()
        {
            if (fillBarImage == null)
            {
                var fill = transform.Find("Bar_Fill") ?? transform.Find("Water_Fill");
                if (fill != null) fillBarImage = fill.GetComponent<Image>();
            }
            if (readoutText == null)
            {
                var txt = transform.Find("Readout_Text") ?? transform.Find("Bar_Fill/Readout_Text");
                if (txt != null) readoutText = txt.GetComponent<TextMeshProUGUI>();
            }
            if (refillBadgeObject == null)
            {
                var badge = transform.Find("Refill_Badge");
                if (badge != null)
                {
                    refillBadgeObject = badge.gameObject;
                    if (refillText == null) refillText = badge.GetComponentInChildren<TextMeshProUGUI>();
                }
            }
        }

        private void OnEnable()
        {
            GameEvents.OnWaterChanged += HandleWaterChanged;
            GameEvents.OnCanalRefillStatusChanged += HandleCanalRefillStatusChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnWaterChanged -= HandleWaterChanged;
            GameEvents.OnCanalRefillStatusChanged -= HandleCanalRefillStatusChanged;
        }

        private void Start()
        {
            if (refillBadgeObject != null)
            {
                refillBadgeObject.SetActive(false);
            }
        }

        private void Update()
        {
            // Smooth fill animation
            _currentFill = Mathf.Lerp(_currentFill, _targetFill, Time.deltaTime * smoothSpeed);
            if (fillBarImage != null)
            {
                fillBarImage.fillAmount = _currentFill;

                // Color tint based on water level
                if (_currentFill > 0.35f)
                    fillBarImage.color = normalColor;
                else if (_currentFill > 0.12f)
                    fillBarImage.color = lowWaterColor;
                else
                    fillBarImage.color = emptyColor;
            }

            // Pulse effect when refilling near canal
            if (_isRefilling && refillBadgeObject != null && refillBadgeObject.activeSelf)
            {
                float alpha = 0.65f + Mathf.PingPong(Time.time * 2.5f, 0.35f);
                if (refillText != null)
                {
                    Color c = refillText.color;
                    c.a = alpha;
                    refillText.color = c;
                }
            }
        }

        private void HandleWaterChanged(float current, float max)
        {
            _currentAmount = current;
            _maxAmount = max > 0 ? max : 100f;
            _targetFill = Mathf.Clamp01(_currentAmount / _maxAmount);

            if (readoutText != null)
            {
                readoutText.text = $"{Mathf.CeilToInt(_currentAmount)} / {Mathf.CeilToInt(_maxAmount)} L";
            }
        }

        private void HandleCanalRefillStatusChanged(bool isNear)
        {
            _isRefilling = isNear;
            if (refillBadgeObject != null)
            {
                refillBadgeObject.SetActive(_isRefilling);
            }
        }
    }
}
