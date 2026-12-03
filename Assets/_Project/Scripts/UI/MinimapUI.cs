using UnityEngine;
using UnityEngine.UI;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Player;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ApiDiBawahTanah.UI
{
    /// <summary>
    /// Live 2D Minimap showing terrain, player position, surface open fires (heat >= 0.70),
    /// scorched ground (>= 1.00), trenches, and temporary Dog [F] bark highlights.
    /// Hidden underground embers (0.20..0.69) remain strictly hidden to keep Dog Companion essential.
    /// Toggleable with M key.
    /// </summary>
    public class MinimapUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject minimapRoot;
        [SerializeField] private RawImage mapTextureDisplay;
        [SerializeField] private RectTransform playerMarker;

        [Header("Base Terrain Colors")]
        [SerializeField] private Color groundColor = new Color(0.24f, 0.22f, 0.16f, 0.95f);
        [SerializeField] private Color canalColor = new Color(0.16f, 0.48f, 0.78f, 1f);
        [SerializeField] private Color villageColor = new Color(0.85f, 0.68f, 0.28f, 1f);
        [SerializeField] private Color forestColor = new Color(0.20f, 0.62f, 0.28f, 1f);
        [SerializeField] private Color bridgeColor = new Color(0.58f, 0.42f, 0.24f, 1f);
        [SerializeField] private Color roadColor = new Color(0.48f, 0.40f, 0.28f, 0.95f);
        [SerializeField] private Color trenchColor = new Color(0.22f, 0.66f, 0.86f, 1f);

        [Header("Fire & Ping Colors")]
        [SerializeField] private Color scorchedColor = new Color(0.11f, 0.09f, 0.09f, 1f);
        [SerializeField] private Color surfaceFireColor = new Color(1.0f, 0.20f, 0.12f, 1f);
        [SerializeField] private Color dogPingColor = new Color(1.0f, 0.88f, 0.20f, 1f);

        [Header("Settings")]
        [SerializeField] private KeyCode toggleKey = KeyCode.M;
        [SerializeField] private bool startVisible = true;
        [SerializeField] private float fireRefreshInterval = 0.35f;

        private Texture2D _mapTexture;
        private Color[] _pixels;
        private Transform _playerTransform;
        private RectTransform _mapRect;
        private float _refreshTimer = 0f;

        private GridCoord _dogPingCoord = new GridCoord(-1, -1);
        private int _dogPingRadius = 2;
        private float _dogPingRemaining = 0f;

        private void Awake()
        {
            if (minimapRoot == null) minimapRoot = gameObject;
            if (mapTextureDisplay != null) _mapRect = mapTextureDisplay.rectTransform;

            InitMapTexture();
        }

        private void OnEnable()
        {
            GameEvents.OnDogAreaMarked += HandleDogAreaMarked;
            GameEvents.OnLevelStarted += HandleLevelStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnDogAreaMarked -= HandleDogAreaMarked;
            GameEvents.OnLevelStarted -= HandleLevelStarted;
        }

        private void Start()
        {
            FindPlayer();
            EnsureMinimapLegend();
            if (minimapRoot != null && minimapRoot != gameObject)
            {
                minimapRoot.SetActive(startVisible);
            }
            RefreshMapPixels();
        }

        private void EnsureMinimapLegend()
        {
            if (minimapRoot == null || minimapRoot.transform.Find("Minimap_Legend") != null) return;

            var panelRt = GetComponent<RectTransform>();
            if (panelRt != null && panelRt.sizeDelta.y < 210f)
            {
                panelRt.sizeDelta = new Vector2(panelRt.sizeDelta.x, 212f);
            }
            if (_mapRect != null && _mapRect.anchoredPosition.y < 28f)
            {
                _mapRect.anchoredPosition = new Vector2(_mapRect.anchoredPosition.x, 29f);
            }

            var reg = RuntimeAssetRegistry.Instance;
            var font = reg != null ? (reg.kalamBoldFont != null ? reg.kalamBoldFont : reg.kalamRegularFont) : null;
            if (font == null) font = Resources.Load<TMPro.TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (font == null) font = TMPro.TMP_Settings.defaultFontAsset;

            var legGo = new GameObject("Minimap_Legend", typeof(RectTransform));
            legGo.transform.SetParent(minimapRoot.transform, false);
            var lrt = legGo.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0.5f, 0f);
            lrt.anchorMax = new Vector2(0.5f, 0f);
            lrt.pivot = new Vector2(0.5f, 0f);
            lrt.anchoredPosition = new Vector2(0f, 10f);
            lrt.sizeDelta = new Vector2(180f, 18f);

            var tmp = legGo.AddComponent<TMPro.TextMeshProUGUI>();
            tmp.text = "<color=#ff4433>■</color>Api  <color=#ffe033>■</color>Anj  <color=#ff44bb>■</color>Ltp  <color=#33ffaa>■</color>Item";
            tmp.fontSize = 12f;
            tmp.fontStyle = TMPro.FontStyles.Bold;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.color = new Color(0.90f, 0.94f, 0.98f, 0.92f);
            tmp.raycastTarget = false;
            if (font != null) tmp.font = font;
        }

        private void HandleLevelStarted()
        {
            _dogPingRemaining = 0f;
            _dogPingCoord = new GridCoord(-1, -1);
            RefreshMapPixels();
        }

        private void HandleDogAreaMarked(GridCoord coord, int radius, float duration)
        {
            _dogPingCoord = coord;
            _dogPingRadius = Mathf.Max(1, radius);
            _dogPingRemaining = Mathf.Max(2f, duration);
            RefreshMapPixels();
        }

        private void Update()
        {
            bool togglePressed = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame)
                togglePressed = true;
#else
            if (Input.GetKeyDown(toggleKey))
                togglePressed = true;
#endif
            if (togglePressed && minimapRoot != null && minimapRoot != gameObject)
            {
                minimapRoot.SetActive(!minimapRoot.activeSelf);
                if (minimapRoot.activeSelf) RefreshMapPixels();
            }

            if (_dogPingRemaining > 0f)
            {
                _dogPingRemaining = Mathf.Max(0f, _dogPingRemaining - Time.deltaTime);
            }

            if (minimapRoot == null || !minimapRoot.activeSelf) return;

            _refreshTimer += Time.deltaTime;
            if (_refreshTimer >= fireRefreshInterval)
            {
                _refreshTimer = 0f;
                RefreshMapPixels();
            }

            UpdatePlayerMarker();
        }

        private void UpdatePlayerMarker()
        {
            if (playerMarker == null || _mapRect == null) return;
            if (_playerTransform == null) FindPlayer();
            if (_playerTransform == null) return;

            Vector3 worldPos = _playerTransform.position;
            float normX = Mathf.Clamp01(worldPos.x / (MapLayoutData.GridWidth * MapLayoutData.CellSize));
            float normZ = Mathf.Clamp01(worldPos.z / (MapLayoutData.GridHeight * MapLayoutData.CellSize));

            float px = (normX - 0.5f) * _mapRect.rect.width;
            float py = (normZ - 0.5f) * _mapRect.rect.height;
            playerMarker.anchoredPosition = new Vector2(px, py);
        }

        private void FindPlayer()
        {
            var p = Object.FindAnyObjectByType<PlayerController>();
            if (p != null) _playerTransform = p.transform;
        }

        private void InitMapTexture()
        {
            int w = MapLayoutData.GridWidth;
            int h = MapLayoutData.GridHeight;

            _mapTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            _pixels = new Color[w * h];

            if (mapTextureDisplay != null)
            {
                mapTextureDisplay.texture = _mapTexture;
                mapTextureDisplay.color = Color.white;
            }
            RefreshMapPixels();
        }

        public void RefreshMapPixels()
        {
            if (_mapTexture == null) return;

            int w = MapLayoutData.GridWidth;
            int h = MapLayoutData.GridHeight;
            if (_pixels == null || _pixels.Length != w * h) _pixels = new Color[w * h];

            var gm = GameManager.Instance;
            var grid = gm != null ? gm.Grid : null;
            var tuning = gm != null ? gm.CurrentFireTuning : null;
            float burnThresh = tuning != null ? tuning.burningThreshold : 0.70f;
            float scorchThresh = tuning != null ? tuning.scorchedThreshold : 1.00f;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
            Color fireBlink = Color.Lerp(surfaceFireColor, new Color(1f, 0.68f, 0.15f, 1f), pulse);
            bool hasDogPing = _dogPingRemaining > 0f && _dogPingCoord.x >= 0;

            var expDir = ExplosiveFireDirector.Instance;
            bool hasExplosive = expDir != null && expDir.HasActiveArmedFire;
            GridCoord expCoord = hasExplosive ? expDir.ArmedCoord : new GridCoord(-1, -1);
            Color expBlink = Color.Lerp(new Color(1f, 0.18f, 0.72f, 1f), new Color(1f, 0.90f, 0.20f, 1f), pulse);

            var itemSpawner = Buffs.ItemPickupSpawner.Instance;
            bool hasPickup = itemSpawner != null && itemSpawner.ActivePickup != null;
            GridCoord pickupCoord = new GridCoord(-1, -1);
            if (hasPickup)
            {
                float cs = tuning != null ? tuning.cellSize : MapLayoutData.CellSize;
                Vector3 ip = itemSpawner.ActivePickup.transform.position;
                pickupCoord = new GridCoord(Mathf.RoundToInt(ip.x / cs), Mathf.RoundToInt(ip.z / cs));
            }
            Color pickupBlink = Color.Lerp(new Color(0.18f, 0.98f, 0.65f, 1f), Color.white, pulse * 0.6f);

            for (int z = 0; z < h; z++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = groundColor;

                    if (grid != null && grid.IsValidCoord(x, z))
                    {
                        CellType ct = grid.GetCellType(x, z);
                        if (ct == CellType.Canal) c = canalColor;
                        else if (ct == CellType.Bridge) c = bridgeColor;
                        else if (ct == CellType.Trench) c = trenchColor;
                        else if (ct == CellType.Village) c = villageColor;
                        else if (ct == CellType.Forest) c = forestColor;
                        else if (MapLayoutData.IsDirtRoad(x, z)) c = roadColor;

                        float heat = grid.GetHeat(x, z);
                        // Strictly ONLY reveal Scorched (>= 1.0) or Surface Burning (>= 0.70); keep hidden embers (< 0.70) secret!
                        if (hasExplosive && Mathf.Abs(x - expCoord.x) + Mathf.Abs(z - expCoord.z) <= 1)
                        {
                            c = expBlink;
                        }
                        else if (hasPickup && Mathf.Abs(x - pickupCoord.x) <= 1 && Mathf.Abs(z - pickupCoord.z) <= 1 && (x == pickupCoord.x || z == pickupCoord.z))
                        {
                            c = pickupBlink;
                        }
                        else if (heat >= scorchThresh)
                        {
                            c = Color.Lerp(c, scorchedColor, 0.85f);
                        }
                        else if (heat >= burnThresh && ct != CellType.Canal && ct != CellType.Bridge)
                        {
                            c = fireBlink;
                        }
                        else if (hasDogPing &&
                                 Mathf.Abs(x - _dogPingCoord.x) <= _dogPingRadius &&
                                 Mathf.Abs(z - _dogPingCoord.z) <= _dogPingRadius)
                        {
                            c = Color.Lerp(c, dogPingColor, 0.45f + 0.35f * pulse);
                        }
                    }
                    else
                    {
                        if (MapLayoutData.IsCanal(x, z)) c = canalColor;
                        else if (MapLayoutData.IsBridge(x, z)) c = bridgeColor;
                        else if (MapLayoutData.IsVillage(x, z)) c = villageColor;
                        else if (MapLayoutData.IsForest(x, z)) c = forestColor;
                        else if (MapLayoutData.IsDirtRoad(x, z)) c = roadColor;
                    }

                    _pixels[z * w + x] = c;
                }
            }

            _mapTexture.SetPixels(_pixels);
            _mapTexture.Apply();
        }

        private void OnDestroy()
        {
            if (_mapTexture != null)
            {
                Destroy(_mapTexture);
            }
        }
    }
}
