using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Companion;

namespace ApiDiBawahTanah.UI
{
    public class DogCooldownUI : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private Button callButton;
        [SerializeField] private Image iconImage;
        [SerializeField] private Image cooldownOverlay;
        [SerializeField] private Graphic readyGlow;
        [SerializeField] private TextMeshProUGUI cooldownText;
        [SerializeField] private TextMeshProUGUI hotkeyText;

        [Header("Polish")]
        [SerializeField] private Color readyColor = new Color(0.2f, 0.85f, 0.4f, 1f);
        [SerializeField] private Color cooldownColor = new Color(0.6f, 0.6f, 0.6f, 0.7f);

        private float _currentCd = 0f;
        private float _maxCd = 20f;
        private bool _isReady = true;

        private void Awake()
        {
            if (callButton != null)
            {
                callButton.onClick.AddListener(OnCallButtonClicked);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnDogCooldownChanged += HandleCooldownChanged;
            GameEvents.OnDogCalled += HandleDogCalled;
        }

        private void OnDisable()
        {
            GameEvents.OnDogCooldownChanged -= HandleCooldownChanged;
            GameEvents.OnDogCalled -= HandleDogCalled;
        }

        private void Start()
        {
            UpdateUI();
        }

        private void OnCallButtonClicked()
        {
            DogCompanion.Instance?.CallDog();
        }

        private void HandleDogCalled()
        {
            // Trigger feedback
            UpdateUI();
        }

        private void HandleCooldownChanged(float current, float max)
        {
            _currentCd = current;
            _maxCd = Mathf.Max(1f, max);
            UpdateUI();
        }

        private void UpdateUI()
        {
            _isReady = _currentCd <= 0.05f;

            if (cooldownOverlay != null)
            {
                cooldownOverlay.fillAmount = Mathf.Clamp01(_currentCd / _maxCd);
                cooldownOverlay.gameObject.SetActive(!_isReady);
            }

            if (cooldownText != null)
            {
                if (!_isReady)
                {
                    cooldownText.gameObject.SetActive(true);
                    cooldownText.text = $"{Mathf.CeilToInt(_currentCd)}s";
                }
                else
                {
                    cooldownText.gameObject.SetActive(false);
                }
            }

            if (readyGlow != null)
            {
                readyGlow.gameObject.SetActive(_isReady);
            }

            if (iconImage != null)
            {
                iconImage.color = _isReady
                    ? new Color(1.0f, 0.90f, 0.58f, 1f)
                    : new Color(0.55f, 0.58f, 0.62f, 0.72f);
            }

            if (hotkeyText != null)
            {
                hotkeyText.color = _isReady ? Color.white : new Color(0.7f, 0.7f, 0.7f, 0.8f);
            }
        }

        private void Update()
        {
            if (_isReady && readyGlow != null && readyGlow.gameObject.activeSelf)
            {
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 3f);
                Color c = readyGlow.color;
                c.a = pulse;
                readyGlow.color = c;
            }
        }
    }
}
