using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Player;

namespace ApiDiBawahTanah.UI
{
    /// <summary>
    /// HUD slot for the "Bom Air Raksasa" [Q] ultimate skill inside Tool_Selector_Panel.
    /// Shows charge progress fill, percentage, glowing cyan readiness border + "SIAP!" label.
    /// </summary>
    public class UltimateSlotUI : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private Button castButton;
        [SerializeField] private Image chargeOverlay;
        [SerializeField] private Image iconImage;
        [SerializeField] private Graphic readyGlow;
        [SerializeField] private TextMeshProUGUI chargeText;
        [SerializeField] private TextMeshProUGUI hotkeyText;

        private float _current = 0f;
        private float _max = 100f;
        private bool _isReady = false;

        private void Awake()
        {
            if (castButton != null)
            {
                castButton.onClick.AddListener(OnCastButtonClicked);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnWaterUltimateChargeChanged += HandleChargeChanged;
            GameEvents.OnLevelStarted += HandleLevelStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnWaterUltimateChargeChanged -= HandleChargeChanged;
            GameEvents.OnLevelStarted -= HandleLevelStarted;
        }

        private void Start()
        {
            SyncFromController();
        }

        private void HandleLevelStarted()
        {
            _current = 0f;
            _isReady = false;
            UpdateUI();
        }

        private void SyncFromController()
        {
            var ult = WaterUltimateController.Instance ?? Object.FindAnyObjectByType<WaterUltimateController>();
            if (ult != null)
            {
                _current = ult.CurrentCharge;
                _max = ult.MaxCharge;
            }
            UpdateUI();
        }

        private void OnCastButtonClicked()
        {
            var ult = WaterUltimateController.Instance ?? Object.FindAnyObjectByType<WaterUltimateController>();
            if (ult != null)
            {
                ult.TryCastAtWorldPoint(Vector3.zero, false);
            }
        }

        private void HandleChargeChanged(float current, float max)
        {
            _current = current;
            _max = Mathf.Max(1f, max);
            UpdateUI();
        }

        private void UpdateUI()
        {
            float norm = Mathf.Clamp01(_current / _max);
            _isReady = norm >= 0.999f;

            if (chargeOverlay != null)
            {
                // Inverted fill: shrinks as charge increases toward 100%
                chargeOverlay.fillAmount = 1f - norm;
                chargeOverlay.gameObject.SetActive(!_isReady);
            }

            if (chargeText != null)
            {
                if (_isReady)
                {
                    chargeText.text = "SIAP";
                    chargeText.color = new Color(0.35f, 0.95f, 1.0f, 1f);
                }
                else
                {
                    chargeText.text = $"{Mathf.FloorToInt(norm * 100f)}%";
                    chargeText.color = new Color(0.90f, 0.94f, 0.98f, 0.95f);
                }
            }

            if (iconImage != null)
            {
                iconImage.color = _isReady
                    ? new Color(0.32f, 0.95f, 1.0f, 1f)
                    : new Color(0.65f, 0.80f, 0.92f, 0.78f);
            }

            if (readyGlow != null)
            {
                readyGlow.gameObject.SetActive(_isReady);
            }

            if (hotkeyText != null)
            {
                hotkeyText.color = _isReady ? new Color(0.45f, 0.96f, 1.0f, 1f) : new Color(0.85f, 0.88f, 0.92f, 0.9f);
            }
        }

        private void Update()
        {
            if (_isReady && readyGlow != null && readyGlow.gameObject.activeSelf)
            {
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 4.2f);
                Color c = readyGlow.color;
                c.a = pulse;
                readyGlow.color = c;
            }
        }
    }
}
