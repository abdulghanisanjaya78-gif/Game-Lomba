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
        [SerializeField] private float smoothSpeed = 8.0f;

        [Header("Map Clamping (24x24 grid = 48m)")]
        [SerializeField] private bool clampToBounds = true;
        [SerializeField] private Vector2 minBounds = new Vector2(11f, 8f);
        [SerializeField] private Vector2 maxBounds = new Vector2(37f, 36f);

        private void Start()
        {
            if (target == null)
            {
                var p = GameObject.Find("Firefighter_Player");
                if (p != null) target = p.transform;
            }

            // Atur sudut kamera miring top-down
            transform.rotation = Quaternion.Euler(pitchAngle, 0f, 0f);

            if (target != null)
            {
                transform.position = CalculateTargetPosition();
            }
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                var p = GameObject.Find("Firefighter_Player");
                if (p != null) target = p.transform;
                if (target == null) return;
            }

            Vector3 desiredPosition = CalculateTargetPosition();
            transform.position = Vector3.Lerp(transform.position, desiredPosition, Time.deltaTime * smoothSpeed);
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

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
        }
    }
}
