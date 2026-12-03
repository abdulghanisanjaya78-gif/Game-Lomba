using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Player;
using ApiDiBawahTanah.Village;

namespace ApiDiBawahTanah.UI
{
    /// <summary>
    /// Off-screen directional arrows pointing to SURFACE fires (heat >= 0.70) threatening
    /// Village (Southeast) or Forest Sanctuary (Northwest). Never reveals hidden embers (< 0.70).
    /// </summary>
    public class OffscreenThreatIndicatorUI : MonoBehaviour
    {
        [Header("Village Threat Marker")]
        [SerializeField] private RectTransform villageMarkerRoot;
        [SerializeField] private RectTransform villageArrowGraphic;
        [SerializeField] private TextMeshProUGUI villageDistanceText;

        [Header("Forest Threat Marker")]
        [SerializeField] private RectTransform forestMarkerRoot;
        [SerializeField] private RectTransform forestArrowGraphic;
        [SerializeField] private TextMeshProUGUI forestDistanceText;

        [Header("Tuning")]
        [SerializeField] private float scanInterval = 0.35f;
        [SerializeField] private float edgePaddingPx = 68f;

        private RectTransform _layerRect;
        private Camera _mainCam;
        private Transform _playerTransform;
        private float _scanTimer = 0f;
        private float _playerLookupTimer = 0f;

        private bool _hasForestFire = false;
        private Vector3 _nearestForestFireWorld;

        private int _lastVillageMeters = int.MinValue;
        private string _lastVillageTitle;
        private int _lastForestMeters = int.MinValue;
        private string _lastForestTitle;

        private void Awake()
        {
            _layerRect = GetComponent<RectTransform>();
            _mainCam = Camera.main;
            if (villageMarkerRoot != null) villageMarkerRoot.gameObject.SetActive(false);
            if (forestMarkerRoot != null) forestMarkerRoot.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += HandleLevelStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= HandleLevelStarted;
        }

        private void HandleLevelStarted()
        {
            _hasForestFire = false;
            _lastVillageMeters = int.MinValue;
            _lastVillageTitle = null;
            _lastForestMeters = int.MinValue;
            _lastForestTitle = null;
            if (villageMarkerRoot != null) villageMarkerRoot.gameObject.SetActive(false);
            if (forestMarkerRoot != null) forestMarkerRoot.gameObject.SetActive(false);
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsGameActive)
            {
                if (villageMarkerRoot != null && villageMarkerRoot.gameObject.activeSelf) villageMarkerRoot.gameObject.SetActive(false);
                if (forestMarkerRoot != null && forestMarkerRoot.gameObject.activeSelf) forestMarkerRoot.gameObject.SetActive(false);
                return;
            }

            if (_mainCam == null) _mainCam = Camera.main;
            if (_playerTransform == null)
            {
                _playerLookupTimer -= Time.unscaledDeltaTime;
                if (_playerLookupTimer <= 0f)
                {
                    _playerLookupTimer = 0.5f;
                    var pc = Object.FindAnyObjectByType<PlayerController>();
                    if (pc != null) _playerTransform = pc.transform;
                }
            }

            _scanTimer += Time.deltaTime;
            if (_scanTimer >= scanInterval)
            {
                _scanTimer = 0f;
                ScanForestSurfaceFire(gm);
            }

            // 1. Update Village Off-Screen Marker
            var vi = VillageIntegrity.Instance;
            if (vi != null && vi.HasSurfaceThreat)
            {
                string labelPrefix = vi.BurningVillageCells > 0 ? "DESA TERBAKAR!" : "API KE DESA!";
                UpdateMarker(villageMarkerRoot, villageArrowGraphic, villageDistanceText, vi.NearestThreatWorldPos, labelPrefix, ref _lastVillageMeters, ref _lastVillageTitle);
            }
            else if (villageMarkerRoot != null && villageMarkerRoot.gameObject.activeSelf)
            {
                villageMarkerRoot.gameObject.SetActive(false);
            }

            // 2. Update Forest Sanctuary Off-Screen Marker (ONLY open surface fire >= 0.70, not hidden embers!)
            if (_hasForestFire)
            {
                UpdateMarker(forestMarkerRoot, forestArrowGraphic, forestDistanceText, _nearestForestFireWorld, "HUTAN TERBAKAR!", ref _lastForestMeters, ref _lastForestTitle);
            }
            else if (forestMarkerRoot != null && forestMarkerRoot.gameObject.activeSelf)
            {
                forestMarkerRoot.gameObject.SetActive(false);
            }
        }

        private void ScanForestSurfaceFire(GameManager gm)
        {
            _hasForestFire = false;
            var grid = gm.Grid;
            if (grid == null) return;

            var tuning = gm.CurrentFireTuning;
            float burnThresh = tuning != null ? tuning.burningThreshold : 0.70f;
            float scorchThresh = tuning != null ? tuning.scorchedThreshold : 1.00f;
            float cs = tuning != null ? tuning.cellSize : MapLayoutData.CellSize;
            Vector3 refPos = _playerTransform != null ? _playerTransform.position : new Vector3(30f, 0f, 28f);

            float bestSq = float.MaxValue;
            GridCoord bestCoord = new GridCoord(-1, -1);

            for (int x = MapLayoutData.ForestMinX; x <= MapLayoutData.ForestMaxX; x++)
            {
                for (int z = MapLayoutData.ForestMinZ; z <= MapLayoutData.ForestMaxZ; z++)
                {
                    if (!grid.IsValidCoord(x, z) || grid.GetCellType(x, z) != CellType.Forest) continue;
                    float h = grid.GetHeat(x, z);
                    if (h >= burnThresh && h < scorchThresh)
                    {
                        Vector3 wp = new Vector3(x * cs, 0.25f, z * cs);
                        float dSq = (wp - refPos).sqrMagnitude;
                        if (dSq < bestSq)
                        {
                            bestSq = dSq;
                            bestCoord = new GridCoord(x, z);
                        }
                    }
                }
            }

            if (bestCoord.x >= 0)
            {
                _hasForestFire = true;
                _nearestForestFireWorld = new Vector3(bestCoord.x * cs, 0.25f, bestCoord.z * cs);
            }
        }

        private void UpdateMarker(RectTransform root, RectTransform arrowGraphic, TextMeshProUGUI label, Vector3 targetWorld, string title, ref int lastMeters, ref string lastTitle)
        {
            if (root == null || _mainCam == null || _layerRect == null) return;

            Vector3 vp = _mainCam.WorldToViewportPoint(targetWorld);
            bool inFront = vp.z > 0f;
            bool isOnScreen = inFront && vp.x >= 0.04f && vp.x <= 0.96f && vp.y >= 0.08f && vp.y <= 0.94f;

            if (isOnScreen)
            {
                if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
                return;
            }

            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);

            // Convert viewport offset relative to screen center; flip if behind camera
            Vector2 dir = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (!inFront) dir = -dir;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.up;
            dir.Normalize();

            float halfW = Mathf.Max(200f, _layerRect.rect.width * 0.5f - edgePaddingPx);
            float topLimit = Mathf.Max(140f, _layerRect.rect.height * 0.5f - edgePaddingPx);
            float bottomLimit = Mathf.Max(110f, _layerRect.rect.height * 0.5f - Mathf.Max(edgePaddingPx, 128f));

            float tX = Mathf.Abs(dir.x) > 0.001f ? halfW / Mathf.Abs(dir.x) : float.MaxValue;
            float tY = dir.y >= 0f
                ? (Mathf.Abs(dir.y) > 0.001f ? topLimit / dir.y : float.MaxValue)
                : (Mathf.Abs(dir.y) > 0.001f ? bottomLimit / (-dir.y) : float.MaxValue);
            float t = Mathf.Min(tX, tY);

            Vector2 anchored = dir * t;
            root.anchoredPosition = anchored;

            if (arrowGraphic != null)
            {
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                arrowGraphic.localRotation = Quaternion.Euler(0f, 0f, angle);
            }

            if (label != null)
            {
                int meters = _playerTransform != null
                    ? Mathf.RoundToInt(Vector3.Distance(_playerTransform.position, targetWorld))
                    : 0;
                if (meters != lastMeters || title != lastTitle)
                {
                    lastMeters = meters;
                    lastTitle = title;
                    label.text = $"{title}\n{meters}m";
                }
            }

            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 7f);
            root.localScale = Vector3.one * pulse;
        }
    }
}
