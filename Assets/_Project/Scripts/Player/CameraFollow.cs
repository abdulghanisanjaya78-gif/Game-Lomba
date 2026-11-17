using UnityEngine;

namespace ApiDiBawahTanah.Player
{
    public class CameraFollow : MonoBehaviour
    {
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

        [Header("Map Clamping (32x32 grid = 64m)")]
        [Tooltip("Aktifkan pembatasan kamera ke batas peta")]
        [SerializeField] private bool clampToBounds = false;
        [SerializeField] private Vector2 minBounds = new Vector2(2f, 2f);
        [SerializeField] private Vector2 maxBounds = new Vector2(62f, 62f);

        private Vector3 _currentVelocity;
        private float _targetSearchTimer = 0f;

        private void Start()
        {
            FindPlayerTarget();

            // Atur sudut kamera miring top-down
            transform.rotation = Quaternion.Euler(pitchAngle, 0f, 0f);

            // Perbaiki nilai clamping jika tersimpan nilai lama dari scene yang memotong peta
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

        private void LateUpdate()
        {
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

            // Jika target tiba-tiba lompat jauh (misal teleport / restart ronde), snap langsung tanpa lag
            if (Vector3.Distance(transform.position, desiredPosition) > 20.0f)
            {
                transform.position = desiredPosition;
                _currentVelocity = Vector3.zero;
                return;
            }

            // SmoothDamp: pegas teredam kritis (critically damped), 100% bebas jitter dan independen dari framerate
            transform.position = Vector3.SmoothDamp(
                transform.position,
                desiredPosition,
                ref _currentVelocity,
                smoothTime,
                maxSpeed,
                Time.deltaTime
            );

            // Pastikan rotasi kamera konsisten
            transform.rotation = Quaternion.Euler(pitchAngle, 0f, 0f);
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
