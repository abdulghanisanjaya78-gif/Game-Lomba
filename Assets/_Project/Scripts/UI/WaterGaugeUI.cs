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
        [SerializeField] private Image ghostTrailImage;
        [SerializeField] private TextMeshProUGUI readoutText;
        [SerializeField] private GameObject refillBadgeObject;
        [SerializeField] private TextMeshProUGUI refillText;
        [SerializeField] private ProceduralPanelGraphic panelBorderGraphic;
        [SerializeField] private Graphic panelFrameGraphic;

        [Header("Styling")]
        [SerializeField] private Color normalColor = new Color(0.20f, 0.78f, 1.0f, 1.0f);
        [SerializeField] private Color lowWaterColor = new Color(1.0f, 0.72f, 0.24f, 1.0f);
        [SerializeField] private Color emptyColor = new Color(1.0f, 0.30f, 0.26f, 1.0f);
        [SerializeField] private float smoothSpeed = 11f;
        [SerializeField] private float ghostCatchupSpeed = 2.8f;

        private float _targetFill = 1.0f;
        private float _currentFill = 1.0f;
        private float _ghostFill = 1.0f;
        private float _currentAmount = 100f;
        private float _maxAmount = 100f;
        private bool _isRefilling = false;
        private int _lastDisplayedCurrent = -1;
        private int _lastDisplayedMax = -1;
        private Color _baseBorderColor = new Color(0.24f, 0.78f, 0.96f, 0.92f);

        private void Awake()
        {
            if (fillBarImage == null)
            {
                var fill = transform.Find("Bar_Fill") ?? transform.Find("Water_Fill");
                if (fill != null) fillBarImage = fill.GetComponent<Image>();
            }
            if (ghostTrailImage == null)
            {
                var ghost = transform.Find("Ghost_Fill");
                if (ghost != null) ghostTrailImage = ghost.GetComponent<Image>();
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
            if (panelBorderGraphic != null) _baseBorderColor = panelBorderGraphic.borderColor;
            else if (panelFrameGraphic != null) _baseBorderColor = panelFrameGraphic.color;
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
            // Smooth liquid fill + Hades/Elden Ring trailing ghost bar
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

                if (_currentFill > 0.35f)
                    fillBarImage.color = normalColor;
                else if (_currentFill > 0.14f)
                    fillBarImage.color = lowWaterColor;
                else
                    fillBarImage.color = emptyColor;
            }

            if (panelBorderGraphic != null || panelFrameGraphic != null)
            {
                Color targetBorder = _baseBorderColor;
                if (_isRefilling)
                {
                    float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f);
                    targetBorder = Color.Lerp(_baseBorderColor, new Color(0.25f, 1.0f, 0.78f, 1f), pulse);
                }
                else if (_currentFill <= 0.20f)
                {
                    float pulse = 0.50f + 0.50f * Mathf.Sin(Time.unscaledTime * 8f);
                    targetBorder = Color.Lerp(_baseBorderColor, emptyColor, pulse);
                }

                if (panelBorderGraphic != null) panelBorderGraphic.borderColor = targetBorder;
                if (panelFrameGraphic != null) panelFrameGraphic.color = targetBorder;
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
                int curInt = Mathf.CeilToInt(_currentAmount);
                int maxInt = Mathf.CeilToInt(_maxAmount);
                if (curInt != _lastDisplayedCurrent || maxInt != _lastDisplayedMax)
                {
                    _lastDisplayedCurrent = curInt;
                    _lastDisplayedMax = maxInt;
                    readoutText.text = $"{curInt} / {maxInt} L";
                }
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
