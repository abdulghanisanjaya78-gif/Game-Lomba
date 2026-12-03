using UnityEngine;

namespace ApiDiBawahTanah.Player
{
    public class CameraFollow : MonoBehaviour
    {
        public static CameraFollow Instance { get; private set; }

        [Header("Target")]
        [SerializeField] private Transform target;

        [Header("Camera Offset & Angle")]
        [Tooltip("Jarak kamera relatif terhadap pemain (x, y, z)")]
        [SerializeField] private Vector3 offset = new Vector3(0f, 13.5f, -9.0f);
        [SerializeField] private float pitchAngle = 52.0f;

        [Header("Camera Smoothing (Critically Damped Spring)")]
        [Tooltip("Waktu redaman pegas (detik) - 0.12s sampai 0.18s sangat mulus bebas jitter")]
        [SerializeField] private float smoothTime = 0.14f;
        [SerializeField] private float maxSpeed = 35.0f;

        [Header("Trauma Screen Shake (Game Feel - GDD 14)")]
        [SerializeField] private float traumaDecay = 1.35f;
        [SerializeField] private Vector3 maxShakeOffset = new Vector3(0.42f, 0.28f, 0.35f);
        [SerializeField] private float maxShakeRollDegrees = 1.6f;
        [Range(0f, 1f)] [SerializeField] private float shakeStrength = 1.0f;

        [Header("Map Clamping (32x32 grid = 64m)")]
        [Tooltip("Aktifkan pembatasan kamera ke batas peta")]
        [SerializeField] private bool clampToBounds = false;
        [SerializeField] private Vector2 minBounds = new Vector2(2f, 2f);
        [SerializeField] private Vector2 maxBounds = new Vector2(62f, 62f);

        private Vector3 _currentVelocity;
        private float _targetSearchTimer = 0f;
        private float _trauma = 0f;
        private float _shakePhase = 0f;

        public float CurrentTrauma => _trauma;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else if (Instance != this) Destroy(gameObject);
        }

        public void AddTrauma(float amount)
        {
            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        public void AddTraumaAtPosition(Vector3 worldPos, float maxTrauma, float maxDistance = 24f)
        {
            Vector3 refPos = target != null ? target.position : (transform.position - offset);
            float dist = Vector3.Distance(refPos, worldPos);
            if (dist >= maxDistance) return;

            float falloff = 1f - Mathf.Clamp01(dist / Mathf.Max(0.1f, maxDistance));
            AddTrauma(maxTrauma * falloff * falloff);
        }

        public void Shake(float intensity = 0.12f, float duration = 0.15f)
        {
            // Backward-compatible wrapper mapped to smooth trauma curve
            float mappedTrauma = Mathf.Clamp(intensity * 2.6f, 0.12f, 0.65f);
            AddTrauma(mappedTrauma);
        }

        private void Start()
        {
            FindPlayerTarget();

            transform.rotation = Quaternion.Euler(pitchAngle, 0f, 0f);

            if (maxBounds.x < 50f || maxBounds.y < 50f)
            {
                minBounds = new Vector2(2f, 2f);
                maxBounds = new Vector2(62f, 62f);
            }

            if (target != null)
            {
                transform.position = CalculateTargetPosition();
                _currentVelocity = Vector3.zero;
            }
        }

        public void SnapToTargetImmediate()
        {
            FindPlayerTarget();
            transform.rotation = Quaternion.Euler(pitchAngle, 0f, 0f);
            if (target != null)
            {
                transform.position = CalculateTargetPosition();
                _currentVelocity = Vector3.zero;
            }
        }

        private void LateUpdate()
        {
            if (Cutscenes.CutsceneState.IsActive) return;

            if (target == null)
            {
                _targetSearchTimer += Time.deltaTime;
                if (_targetSearchTimer >= 0.5f)
                {
                    _targetSearchTimer = 0f;
                    FindPlayerTarget();
                }
                if (target == null) return;
            }

            Vector3 desiredPosition = CalculateTargetPosition();

            if (Vector3.Distance(transform.position, desiredPosition) > 20.0f)
            {
                transform.position = desiredPosition;
                _currentVelocity = Vector3.zero;
                return;
            }

            Vector3 basePos = Vector3.SmoothDamp(
                transform.position,
                desiredPosition,
                ref _currentVelocity,
                smoothTime,
                maxSpeed,
                Time.deltaTime
            );

            // Smooth decaying trauma shake (shake = trauma^2, multi-frequency sines, real-time decay)
            if (_trauma > 0f)
            {
                float realDt = Time.unscaledDeltaTime;
                _trauma = Mathf.Max(0f, _trauma - traumaDecay * realDt);
                float shake = _trauma * _trauma * shakeStrength;
                _shakePhase += realDt * 28.0f;

                Vector3 shakeOffset = new Vector3(
                    maxShakeOffset.x * shake * Mathf.Sin(_shakePhase * 1.7f),
                    maxShakeOffset.y * shake * Mathf.Sin(_shakePhase * 2.3f),
                    maxShakeOffset.z * shake * Mathf.Cos(_shakePhase * 1.3f)
                );
                float rollZ = maxShakeRollDegrees * shake * Mathf.Sin(_shakePhase * 1.1f);

                transform.position = basePos + shakeOffset;
                transform.rotation = Quaternion.Euler(pitchAngle, 0f, rollZ);
            }
            else
            {
                transform.position = basePos;
                transform.rotation = Quaternion.Euler(pitchAngle, 0f, 0f);
            }
        }

        private Vector3 CalculateTargetPosition()
        {
            Vector3 targetPos = target.position;

            if (clampToBounds)
            {
                targetPos.x = Mathf.Clamp(targetPos.x, minBounds.x, maxBounds.x);
                targetPos.z = Mathf.Clamp(targetPos.z, minBounds.y, maxBounds.y);
            }

            return targetPos + offset;
        }

        private void FindPlayerTarget()
        {
            if (target != null) return;
            var p = GameObject.Find("Firefighter_Player");
            if (p != null) target = p.transform;
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            _currentVelocity = Vector3.zero;
        }
    }
}
