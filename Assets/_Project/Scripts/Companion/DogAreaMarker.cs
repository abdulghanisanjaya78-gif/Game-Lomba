using UnityEngine;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.Companion
{
    public class DogAreaMarker : MonoBehaviour
    {
        [Header("Appearance Settings")]
        [SerializeField] private Color ringColor = new Color(1.0f, 1.0f, 1.0f, 0.85f);
        [SerializeField] private Color glowColor = new Color(0.95f, 0.98f, 1.0f, 0.25f);
        [SerializeField] private float pulseSpeed = 2.4f;

        private GameObject _markerObj;
        private LineRenderer _lineRenderer;
        private MeshRenderer _discRenderer;
        private float _activeTimer = 0f;
        private float _duration = 10f;
        private float _baseRadius = 5.0f; // 5x5 cells = 10m diameter -> radius 5m
        private Vector3 _centerPos;

        private void Awake()
        {
            SetupMarkerVisual();
            Hide();
        }

        private void SetupMarkerVisual()
        {
            _markerObj = new GameObject("Dog_Highlight_Ring_Visual");
            _markerObj.transform.SetParent(transform);
            _markerObj.transform.localPosition = Vector3.zero;

            // 1. LineRenderer for the outer crisp perimeter
            _lineRenderer = _markerObj.AddComponent<LineRenderer>();
            _lineRenderer.useWorldSpace = true;
            _lineRenderer.loop = true;
            _lineRenderer.positionCount = 64;
            _lineRenderer.startWidth = 0.22f;
            _lineRenderer.endWidth = 0.22f;

            // Simple additive or unlit shader
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material lineMat = new Material(shader);
            lineMat.color = ringColor;
            _lineRenderer.material = lineMat;
            _lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _lineRenderer.receiveShadows = false;

            // 2. Translucent disc quad on ground for soft interior fill
            var discObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            discObj.name = "Soft_Disc_Fill";
            discObj.transform.SetParent(_markerObj.transform);
            discObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(discObj.GetComponent<Collider>());

            _discRenderer = discObj.GetComponent<MeshRenderer>();
            Material discMat = new Material(shader);
            discMat.color = glowColor;
            _discRenderer.material = discMat;
            _discRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _discRenderer.receiveShadows = false;
        }

        public void ShowArea(Vector3 center, int cellRadius, float duration, float cellSize = 2.0f)
        {
            _centerPos = new Vector3(center.x, 0.08f, center.z);
            _duration = duration;
            _activeTimer = duration;

            // Calculate world radius (cellRadius 2 = 5x5 cells = diameter 10m -> radius 5m)
            _baseRadius = (cellRadius + 0.5f) * cellSize;

            if (_markerObj != null)
            {
                _markerObj.SetActive(true);
            }

            UpdateRingGeometry(_baseRadius);
        }

        public void Hide()
        {
            if (_markerObj != null)
            {
                _markerObj.SetActive(false);
            }
            _activeTimer = 0f;
        }

        private void Update()
        {
            if (_activeTimer <= 0f) return;

            _activeTimer -= Time.deltaTime;
            if (_activeTimer <= 0f)
            {
                Hide();
                return;
            }

            // Pulse radius & alpha
            float pulse = Mathf.Sin(Time.time * pulseSpeed) * 0.06f;
            float currentRadius = _baseRadius * (1.0f + pulse);
            UpdateRingGeometry(currentRadius);

            // Fade out in last 1.5 seconds
            float alphaMod = _activeTimer < 1.5f ? (_activeTimer / 1.5f) : 1.0f;
            if (_lineRenderer != null && _lineRenderer.material != null)
            {
                Color c = ringColor;
                c.a = ringColor.a * alphaMod * (0.85f + 0.15f * Mathf.Sin(Time.time * pulseSpeed));
                _lineRenderer.material.color = c;
            }

            if (_discRenderer != null && _discRenderer.material != null)
            {
                Color c = glowColor;
                c.a = glowColor.a * alphaMod;
                _discRenderer.material.color = c;
            }
        }

        private void UpdateRingGeometry(float radius)
        {
            if (_lineRenderer == null) return;

            int count = _lineRenderer.positionCount;
            float angleStep = 360f / count;

            for (int i = 0; i < count; i++)
            {
                float angle = i * angleStep * Mathf.Deg2Rad;
                float x = _centerPos.x + Mathf.Cos(angle) * radius;
                float z = _centerPos.z + Mathf.Sin(angle) * radius;
                _lineRenderer.SetPosition(i, new Vector3(x, _centerPos.y, z));
            }

            if (_discRenderer != null)
            {
                _discRenderer.transform.position = _centerPos;
                _discRenderer.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
            }
        }
    }
}
