using UnityEngine;
using UnityEngine.UI;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.UI
{
    /// <summary>
    /// Diegetic World-Space Water (Left Arc) & Stamina (Right Arc) ground halo around Firefighter_Player.
    /// Brightens during active spraying/refilling/sprinting or low reserves, and stays faint/unobtrusive when full & idle.
    /// </summary>
    public class PlayerDiegeticMetersUI : MonoBehaviour
    {
        [Header("World-Space Arcs")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image waterTrackArc;
        [SerializeField] private Image waterFillArc;
        [SerializeField] private Image staminaTrackArc;
        [SerializeField] private Image staminaFillArc;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Vector3 worldOffset = new Vector3(0f, 0.14f, 0f);

        private float _waterTarget = 1f;
        private float _waterCurrent = 1f;
        private float _staminaTarget = 1f;
        private float _staminaCurrent = 1f;
        private bool _isRefilling = false;
        private bool _isExhausted = false;
        private float _waterActivityTimer = 0f;
        private float _staminaActivityTimer = 0f;

        private const float MaxArcFill = 0.43f; // 154 deg per side so top/bottom gaps stay clean

        private void Awake()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (waterFillArc != null) waterFillArc.fillAmount = MaxArcFill;
            if (staminaFillArc != null) staminaFillArc.fillAmount = MaxArcFill;
        }

        private void Start()
        {
            FindPlayer();
        }

        private void OnEnable()
        {
            GameEvents.OnWaterChanged += HandleWaterChanged;
            GameEvents.OnCanalRefillStatusChanged += HandleRefillChanged;
            GameEvents.OnStaminaChanged += HandleStaminaChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnWaterChanged -= HandleWaterChanged;
            GameEvents.OnCanalRefillStatusChanged -= HandleRefillChanged;
            GameEvents.OnStaminaChanged -= HandleStaminaChanged;
        }

        private void FindPlayer()
        {
            if (playerTransform == null)
            {
                var p = GameObject.Find("Firefighter_Player");
                if (p != null) playerTransform = p.transform;
            }
        }

        private void HandleWaterChanged(float cur, float max)
        {
            float next = Mathf.Clamp01(cur / Mathf.Max(1f, max));
            if (Mathf.Abs(next - _waterTarget) > 0.002f) _waterActivityTimer = 2.0f;
            _waterTarget = next;
        }

        private void HandleRefillChanged(bool near)
        {
            _isRefilling = near;
            if (near) _waterActivityTimer = 1.5f;
        }

        private void HandleStaminaChanged(float cur, float max, bool exhausted)
        {
            float next = Mathf.Clamp01(cur / Mathf.Max(1f, max));
            if (Mathf.Abs(next - _staminaTarget) > 0.002f || next < 0.99f) _staminaActivityTimer = 1.8f;
            _staminaTarget = next;
            _isExhausted = exhausted;
        }

        private void LateUpdate()
        {
            if (playerTransform == null)
            {
                FindPlayer();
                if (playerTransform == null) return;
            }

            transform.position = playerTransform.position + worldOffset;
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            float dt = Time.deltaTime;
            _waterCurrent = Mathf.Lerp(_waterCurrent, _waterTarget, dt * 12f);
            _staminaCurrent = Mathf.Lerp(_staminaCurrent, _staminaTarget, dt * 12f);
            if (_waterActivityTimer > 0f) _waterActivityTimer -= dt;
            if (_staminaActivityTimer > 0f) _staminaActivityTimer -= dt;

            bool showWater = _waterActivityTimer > 0f || _isRefilling || _waterCurrent < 0.45f;
            bool showStamina = _staminaActivityTimer > 0f || _isExhausted || _staminaCurrent < 0.96f;

            float waterAlpha = showWater ? 0.94f : 0.24f;
            float staminaAlpha = showStamina ? 0.94f : 0.0f;

            if (waterTrackArc != null)
            {
                waterTrackArc.fillAmount = MaxArcFill;
                waterTrackArc.color = new Color(0.05f, 0.08f, 0.08f, waterAlpha * 0.78f);
            }
            if (waterFillArc != null)
            {
                waterFillArc.fillAmount = MaxArcFill * _waterCurrent;
                Color c = _isRefilling
                    ? new Color(0.28f, 1.0f, 0.76f, waterAlpha)
                    : (_waterCurrent > 0.35f
                        ? new Color(0.22f, 0.80f, 1.0f, waterAlpha)
                        : (_waterCurrent > 0.14f
                            ? new Color(1.0f, 0.74f, 0.24f, waterAlpha)
                            : new Color(1.0f, 0.28f, 0.24f, waterAlpha)));
                waterFillArc.color = c;
            }

            if (staminaTrackArc != null)
            {
                staminaTrackArc.fillAmount = MaxArcFill;
                staminaTrackArc.color = new Color(0.05f, 0.08f, 0.08f, staminaAlpha * 0.78f);
            }
            if (staminaFillArc != null)
            {
                staminaFillArc.fillAmount = MaxArcFill * _staminaCurrent;
                Color c = _isExhausted
                    ? new Color(1.0f, 0.35f, 0.28f, staminaAlpha)
                    : (_staminaCurrent > 0.35f
                        ? new Color(0.32f, 0.90f, 0.52f, staminaAlpha)
                        : new Color(1.0f, 0.78f, 0.25f, staminaAlpha));
                staminaFillArc.color = c;
            }
        }
    }
}
