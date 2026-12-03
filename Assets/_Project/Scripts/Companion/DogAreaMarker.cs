using UnityEngine;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.Companion
{
    /// <summary>
    /// Displays a sleek, pulsating circular detection ring when the dog barks at an underground ember.
    /// Follows GDD 3: ~5x5 cell rough area highlight, 10s duration, subtle pulse, fully transparent interior.
    /// </summary>
    public class DogAreaMarker : MonoBehaviour
    {
        [Header("Appearance Settings")]
        [SerializeField] private Color ringColor = new Color(0.3f, 0.9f, 1.0f, 0.85f); // Cyan glowing ring
        [SerializeField] private Color discColor = new Color(0.2f, 0.8f, 1.0f, 0.04f); // Very soft translucent fill
        [SerializeField] private float pulseSpeed = 2.0f;
        [SerializeField] private float lineWidth = 0.18f;

        private GameObject _markerObj;
        private LineRenderer _lineRenderer;
        private MeshRenderer _discRenderer;
        private MeshFilter _discFilter;
        private Material _lineMat;
        private Material _discMat;
        private bool _lineHasBaseColor;
        private bool _lineHasColor;
        private bool _discHasBaseColor;
        private bool _discHasColor;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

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
            if (_markerObj != null) return;

            _markerObj = new GameObject("Dog_Highlight_Ring_Visual");
            _markerObj.transform.SetParent(transform);
            _markerObj.transform.localPosition = Vector3.zero;

            // URP Transparent Unlit Material setup
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            // 1. LineRenderer for crisp pulsating perimeter ring
            _lineRenderer = _markerObj.AddComponent<LineRenderer>();
            _lineRenderer.useWorldSpace = true;
            _lineRenderer.loop = true;
            _lineRenderer.positionCount = 64;
            _lineRenderer.startWidth = lineWidth;
            _lineRenderer.endWidth = lineWidth;

            _lineMat = CreateTransparentMaterial(shader, ringColor);
            _lineHasBaseColor = _lineMat.HasProperty(BaseColorId);
            _lineHasColor = _lineMat.HasProperty(ColorId);
            _lineRenderer.material = _lineMat;
            _lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _lineRenderer.receiveShadows = false;

            // 2. Procedural circular disc mesh for soft ground highlight (NOT a square Quad!)
            var discObj = new GameObject("Soft_Circle_Disc");
            discObj.transform.SetParent(_markerObj.transform);
            discObj.transform.localPosition = Vector3.zero;

            _discFilter = discObj.AddComponent<MeshFilter>();
            _discFilter.sharedMesh = GenerateCircleMesh(32, 1.0f);

            _discRenderer = discObj.AddComponent<MeshRenderer>();
            _discMat = CreateTransparentMaterial(shader, discColor);
            _discHasBaseColor = _discMat.HasProperty(BaseColorId);
            _discHasColor = _discMat.HasProperty(ColorId);
            _discRenderer.material = _discMat;
            _discRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _discRenderer.receiveShadows = false;
        }

        private Material CreateTransparentMaterial(Shader shader, Color col)
        {
            Material mat = new Material(shader);
            
            // Set both URP _BaseColor and legacy _Color
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);

            // Explicitly enable alpha transparency in Universal Render Pipeline
            mat.SetFloat("_Surface", 1f); // 1 = Transparent
            mat.SetFloat("_Blend", 0f);   // 0 = Alpha
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetOverrideTag("RenderType", "Transparent");

            return mat;
        }

        private Mesh GenerateCircleMesh(int segments, float radius)
        {
            Mesh mesh = new Mesh();
            mesh.name = "Detection_Circle_Mesh";

            Vector3[] vertices = new Vector3[segments + 1];
            int[] triangles = new int[segments * 3];
            Vector2[] uvs = new Vector2[segments + 1];

            // Center vertex
            vertices[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);

            float angleStep = 360f / segments;
            for (int i = 0; i < segments; i++)
            {
                float rad = i * angleStep * Mathf.Deg2Rad;
                float x = Mathf.Cos(rad) * radius;
                float z = Mathf.Sin(rad) * radius;

                vertices[i + 1] = new Vector3(x, 0f, z);
                uvs[i + 1] = new Vector2((x / radius + 1f) * 0.5f, (z / radius + 1f) * 0.5f);

                int next = (i + 1) % segments;
                triangles[i * 3 + 0] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = next + 1;
            }

            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.uv = uvs;
            mesh.RecalculateNormals();

            return mesh;
        }

        public void ShowArea(Vector3 center, int cellRadius, float duration, float cellSize = 2.0f)
        {
            // Position slightly above ground to prevent z-fighting with peat tiles
            _centerPos = new Vector3(center.x, 0.04f, center.z);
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

            // Pulse radius subtly (between 96% and 104% of base radius)
            float pulse = Mathf.Sin(Time.time * pulseSpeed) * 0.04f;
            float currentRadius = _baseRadius * (1.0f + pulse);
            UpdateRingGeometry(currentRadius);

            // Fade out in last 2 seconds
            float alphaMod = _activeTimer < 2.0f ? (_activeTimer / 2.0f) : 1.0f;

            if (_lineMat != null)
            {
                Color c = ringColor;
                c.a = ringColor.a * alphaMod * (0.80f + 0.20f * Mathf.Sin(Time.time * (pulseSpeed * 1.5f)));
                if (_lineHasBaseColor) _lineMat.SetColor(BaseColorId, c);
                if (_lineHasColor) _lineMat.SetColor(ColorId, c);
            }

            if (_discMat != null)
            {
                Color c = discColor;
                c.a = discColor.a * alphaMod;
                if (_discHasBaseColor) _discMat.SetColor(BaseColorId, c);
                if (_discHasColor) _discMat.SetColor(ColorId, c);
            }
        }

        private void UpdateRingGeometry(float radius)
        {
            if (_lineRenderer != null)
            {
                int count = _lineRenderer.positionCount;
                float angleStep = 360f / count;

                for (int i = 0; i < count; i++)
                {
                    float angle = i * angleStep * Mathf.Deg2Rad;
                    float x = _centerPos.x + Mathf.Cos(angle) * radius;
                    float z = _centerPos.z + Mathf.Sin(angle) * radius;
                    _lineRenderer.SetPosition(i, new Vector3(x, _centerPos.y, z));
                }
            }

            if (_discRenderer != null)
            {
                _discRenderer.transform.position = _centerPos;
                _discRenderer.transform.localScale = new Vector3(radius, 1f, radius);
            }
        }

        private void OnDestroy()
        {
            if (_lineMat != null) Destroy(_lineMat);
            if (_discMat != null) Destroy(_discMat);
        }
    }
}
