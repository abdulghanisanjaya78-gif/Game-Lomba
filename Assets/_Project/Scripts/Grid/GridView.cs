using UnityEngine;
using ApiDiBawahTanah.Fire;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ApiDiBawahTanah.Grid
{
    public class GridView : MonoBehaviour
    {
        [Header("Tuning & Grid References")]
        [SerializeField] private FireSimulator simulator;
        [SerializeField] private float cellSize = 2.0f;

        [Header("Tile Color Palette (GDD Section 10 & 14)")]
        [SerializeField] private Color wetSoilColor = new Color(0.420f, 0.305f, 0.215f);    // Tanah lembab habis disiram (cokelat basah segar, bukan hitam arang!)
        [SerializeField] private Color drySoilColor = new Color(0.760f, 0.635f, 0.435f);    // Gambut mengering pucat gersang (ochre-tan kering)
        [SerializeField] private Color burningColor = new Color(1.450f, 0.500f, 0.110f);    // Bara gambut terbakar oranye-merah menyala di atas tekstur arang
        [SerializeField] private Color scorchedColor = new Color(0.180f, 0.165f, 0.155f);   // Hangus total abu-arang legam (#2E2A27 — fase paling gelap!)
        [SerializeField] private Color trenchColor = new Color(0.361f, 0.251f, 0.157f);     // Parit sekat bakar (#5C4028)
        [SerializeField] private Material charredTileMaterial;

        [Header("Probe Revealed Colors (GDD Section 10.2)")]
        [SerializeField] private Color probeColdColor = new Color(0.25f, 0.55f, 1.0f);
        [SerializeField] private Color probeWarmColor = new Color(1.0f, 0.85f, 0.20f);
        [SerializeField] private Color probeHotColor = new Color(1.0f, 0.52f, 0.15f);
        [SerializeField] private Color probeVeryHotColor = new Color(0.95f, 0.22f, 0.18f);

        [Header("Debug")]
        [Tooltip("Tekan F1 untuk melihat heat bawah tanah secara langsung (GDD 17)")]
        public bool showDebugHeatmap = false;

        private Renderer[] _tileRenderers;
        private Transform[] _tileTransforms;
        private Vector3[] _initialPositions;
        private Quaternion[] _initialRotations;
        private Material[] _originalSharedMaterials;
        private Color[] _originalTileColors;
        private Color[] _lastAppliedColors;
        private float[] _lastAppliedSmoothness;
        private bool[] _hasPropBlock;
        private float[] _subsidenceProgress;
        private float _rainWetness = 0f;
        private float _visualUpdateTimer = VisualUpdateInterval;
        private const float VisualUpdateInterval = 1f / 15f;
        private MaterialPropertyBlock _propBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        public void Initialize(FireSimulator fireSimulator, float size = 2.0f)
        {
            simulator = fireSimulator;
            cellSize = size;
            _rainWetness = 0f;
            _visualUpdateTimer = VisualUpdateInterval;
            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
            EnsureCharredMaterial();

            RestoreSubsidedTiles();
            CacheRenderers();
        }

        private void EnsureCharredMaterial()
        {
            var reg = Core.RuntimeAssetRegistry.Instance;
            if (reg != null && charredTileMaterial == null) charredTileMaterial = reg.matCharredPeat;
#if UNITY_EDITOR
            if (charredTileMaterial == null)
                charredTileMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_CharredPeat.mat");
#endif
        }

        private void Start()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();

            if (_tileRenderers == null)
            {
                CacheRenderers();
            }
        }

        private void Update()
        {
            bool f1Pressed = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                f1Pressed = Keyboard.current.f1Key.wasPressedThisFrame;
            }
#else
            f1Pressed = Input.GetKeyDown(KeyCode.F1);
#endif

            if (f1Pressed)
            {
                showDebugHeatmap = !showDebugHeatmap;
                _visualUpdateTimer = VisualUpdateInterval;
                Debug.Log("<color=yellow>[Debug] Heatmap view: " + (showDebugHeatmap ? "ENABLED" : "DISABLED") + "</color>");
            }

            _visualUpdateTimer += Time.deltaTime;
            if (_visualUpdateTimer >= VisualUpdateInterval)
            {
                float visualDt = _visualUpdateTimer;
                _visualUpdateTimer = 0f;
                UpdateVisuals(visualDt);
            }
        }

        public void CacheRenderers()
        {
            if (simulator == null || simulator.Grid == null) return;

            EnsureCharredMaterial();
            var grid = simulator.Grid;
            int total = grid.TotalCells;
            _tileRenderers = new Renderer[total];
            _tileTransforms = new Transform[total];
            _initialPositions = new Vector3[total];
            _initialRotations = new Quaternion[total];
            _originalSharedMaterials = new Material[total];
            _originalTileColors = new Color[total];
            _lastAppliedColors = new Color[total];
            _lastAppliedSmoothness = new float[total];
            _hasPropBlock = new bool[total];
            _subsidenceProgress = new float[total];

            var groundObj = GameObject.Find("--- ENVIRONMENT ---/Ground_Grid");

            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    Transform tileObj = null;
                    if (groundObj != null) tileObj = groundObj.transform.Find($"Tile_{x}_{z}");

                    if (tileObj != null)
                    {
                        int idx = grid.GetIndex(x, z);
                        var rend = tileObj.GetComponent<Renderer>();
                        _tileTransforms[idx] = tileObj;
                        _tileRenderers[idx] = rend;
                        _initialPositions[idx] = tileObj.localPosition;
                        _initialRotations[idx] = tileObj.localRotation;
                        _subsidenceProgress[idx] = 0f;
                        _lastAppliedSmoothness[idx] = -2f;

                        // Flat ground tiles sit at y=0 and do not need to cast shadows
                        if (rend != null)
                        {
                            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        }

                        Color origCol = drySoilColor;
                        if (rend != null && rend.sharedMaterial != null)
                        {
                            _originalSharedMaterials[idx] = rend.sharedMaterial;
                            if (rend.sharedMaterial.HasProperty(BaseColorId))
                                origCol = rend.sharedMaterial.GetColor(BaseColorId);
                            else if (rend.sharedMaterial.HasProperty(ColorId))
                                origCol = rend.sharedMaterial.GetColor(ColorId);
                        }
                        _originalTileColors[idx] = origCol;
                    }
                }
            }
        }

        private void RestoreSubsidedTiles()
        {
            if (_tileTransforms == null || _initialPositions == null) return;
            for (int i = 0; i < _tileTransforms.Length; i++)
            {
                if (_tileTransforms[i] != null)
                {
                    _tileTransforms[i].localPosition = _initialPositions[i];
                    _tileTransforms[i].localRotation = _initialRotations[i];
                    _subsidenceProgress[i] = 0f;
                }
                if (_tileRenderers != null && _originalSharedMaterials != null && i < _tileRenderers.Length && _tileRenderers[i] != null && _originalSharedMaterials[i] != null)
                {
                    _tileRenderers[i].sharedMaterial = _originalSharedMaterials[i];
                    _tileRenderers[i].SetPropertyBlock(null);
                    if (_hasPropBlock != null && i < _hasPropBlock.Length)
                    {
                        _hasPropBlock[i] = false;
                        _lastAppliedSmoothness[i] = -2f;
                    }
                }
            }
        }

        public void UpdateVisuals(float dt = 0.016f)
        {
            if (simulator == null || simulator.Grid == null || _tileRenderers == null) return;

            var grid = simulator.Grid;
            var tuning = simulator.Tuning;
            float burningThreshold = tuning != null ? tuning.burningThreshold : 0.70f;
            float scorchedThreshold = tuning != null ? tuning.scorchedThreshold : 1.00f;
            float subsidenceDepth = tuning != null ? tuning.peatSubsidenceDepth : 0.042f;

            int width = grid.Width;
            int height = grid.Height;
            float pulse = Mathf.Sin(Time.time * 6.0f) * 0.08f + 0.92f;
            float targetRainWet = (simulator.IsRaining) ? 1f : 0f;
            _rainWetness = Mathf.MoveTowards(_rainWetness, targetRainWet, dt * 0.45f);

            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    int idx = grid.GetIndex(x, z);
                    var rend = _tileRenderers[idx];
                    if (rend == null) continue;

                    CellType type = grid.GetCellType(x, z);
                    if (type == CellType.Canal || type == CellType.Bridge) continue;

                    float heat = grid.GetHeat(x, z);
                    float moisture = grid.GetMoisture(x, z);
                    float probeTimer = grid.GetProbeTimer(x, z);
                    bool isScorched = heat >= scorchedThreshold;

                    // Animate physical Peat Subsidence on Scorched ground tiles (and rebound smoothly if washed cool)
                    if (isScorched && _subsidenceProgress[idx] < 1.0f && _tileTransforms[idx] != null && type != CellType.Trench)
                    {
                        _subsidenceProgress[idx] = Mathf.MoveTowards(_subsidenceProgress[idx], 1.0f, dt * 1.35f);
                        float ease = Mathf.SmoothStep(0f, 1f, _subsidenceProgress[idx]);
                        float tiltX = (((x * 37 + z * 19) % 9) - 4) * 0.55f * ease;
                        float tiltZ = (((x * 53 + z * 29) % 9) - 4) * 0.55f * ease;
                        _tileTransforms[idx].localPosition = _initialPositions[idx] + new Vector3(0f, -subsidenceDepth * ease, 0f);
                        _tileTransforms[idx].localRotation = _initialRotations[idx] * Quaternion.Euler(tiltX, 0f, tiltZ);
                    }
                    else if (!isScorched && _subsidenceProgress[idx] > 0f && _tileTransforms[idx] != null && type != CellType.Trench)
                    {
                        _subsidenceProgress[idx] = Mathf.MoveTowards(_subsidenceProgress[idx], 0f, dt * 1.6f);
                        float ease = Mathf.SmoothStep(0f, 1f, _subsidenceProgress[idx]);
                        float tiltX = (((x * 37 + z * 19) % 9) - 4) * 0.55f * ease;
                        float tiltZ = (((x * 53 + z * 29) % 9) - 4) * 0.55f * ease;
                        _tileTransforms[idx].localPosition = _initialPositions[idx] + new Vector3(0f, -subsidenceDepth * ease, 0f);
                        _tileTransforms[idx].localRotation = _initialRotations[idx] * Quaternion.Euler(tiltX, 0f, tiltZ);
                    }

                    bool applyCustomColor = false;
                    Color targetColor = Color.white;
                    float customSmoothness = -1f;
                    Material desiredMat = (_originalSharedMaterials != null && idx < _originalSharedMaterials.Length && _originalSharedMaterials[idx] != null)
                        ? _originalSharedMaterials[idx]
                        : rend.sharedMaterial;

                    if (showDebugHeatmap)
                    {
                        applyCustomColor = true;
                        if (isScorched) targetColor = scorchedColor;
                        else if (heat >= burningThreshold) targetColor = Color.Lerp(Color.red, Color.yellow, (1f - heat) / 0.3f);
                        else if (heat >= 0.2f) targetColor = Color.Lerp(Color.yellow, new Color(1f, 0.5f, 0f), (heat - 0.2f) / 0.5f);
                        else targetColor = Color.Lerp(Color.blue, Color.green, heat / 0.2f);
                    }
                    else if (type == CellType.Trench)
                    {
                        applyCustomColor = true;
                        targetColor = trenchColor;
                    }
                    else if (isScorched)
                    {
                        // FASE 5 (AKHIR): Hangus Total -> Arang Hitam; jika sedang disemprot (Kerak Arang Pecah), memancarkan pijar bara sesaat
                        if (charredTileMaterial != null) desiredMat = charredTileMaterial;
                        applyCustomColor = true;
                        float wash = grid.GetScorchWashProgress(x, z);
                        if (wash > 0.01f)
                        {
                            float glowCurve = Mathf.Sin(Mathf.Clamp01(wash) * Mathf.PI);
                            Color crustGlow = new Color(0.92f, 0.38f, 0.09f, 1f) * pulse;
                            targetColor = Color.Lerp(scorchedColor, crustGlow, glowCurve * 0.88f);
                            targetColor.a = 1f;
                        }
                        else
                        {
                            targetColor = scorchedColor;
                        }
                        customSmoothness = 0.04f;
                    }
                    else if (heat >= burningThreshold)
                    {
                        // FASE 4: Api Permukaan Terbuka (>= 0.70) -> Tekstur Arang Membara Oranye-Merah Menyala Seragam!
                        if (charredTileMaterial != null) desiredMat = charredTileMaterial;
                        applyCustomColor = true;
                        float burnProgress = Mathf.Clamp01((heat - burningThreshold) / Mathf.Max(0.05f, scorchedThreshold - burningThreshold));
                        // Starts bright glowing ember-orange when igniting (0.70), gradually darkening toward glowing coal as fuel runs out (0.99)
                        Color hotEmber = Color.Lerp(burningColor, new Color(0.65f, 0.22f, 0.06f, 1f), burnProgress * 0.55f);
                        targetColor = hotEmber * pulse;
                        targetColor.a = 1f;
                        customSmoothness = 0.08f;
                    }
                    else if (probeTimer > 0f)
                    {
                        applyCustomColor = true;
                        ProbeHeatTier tier = grid.GetProbeTier(x, z);
                        targetColor = tier switch
                        {
                            ProbeHeatTier.VeryHot => probeVeryHotColor,
                            ProbeHeatTier.Hot => probeHotColor,
                            ProbeHeatTier.Warm => probeWarmColor,
                            _ => probeColdColor
                        };
                    }
                    else if (type == CellType.Ground || type == CellType.Forest)
                    {
                        Color baseCol = (_originalTileColors != null && idx < _originalTileColors.Length)
                            ? _originalTileColors[idx]
                            : drySoilColor;

                        if (moisture >= 0.62f)
                        {
                            // FASE 0: Basah Habis Disiram -> Cokelat/Hijau Lembab Segar Berkilau Air (BUKAN hitam arang!)
                            applyCustomColor = true;
                            float wetT = Mathf.Clamp01((moisture - 0.62f) / 0.38f);
                            targetColor = baseCol * Color.Lerp(Color.white, new Color(0.76f, 0.72f, 0.68f, 1f), wetT * 0.75f);
                            targetColor.a = 1f;
                            customSmoothness = Mathf.Lerp(0.12f, 0.44f, wetT); // Wet sheen!
                        }
                        else if (heat >= 0.32f)
                        {
                            // FASE 3: Membara Panas di Bawah Tanah -> Permukaan Mulai Mengering Kecokelatan Hangat Gersang
                            applyCustomColor = true;
                            float smolderT = Mathf.Clamp01((heat - 0.32f) / 0.38f);
                            Color parchedWarm = new Color(0.64f, 0.46f, 0.28f, 1f);
                            targetColor = Color.Lerp(baseCol, parchedWarm, smolderT * 0.55f);
                            targetColor.a = 1f;
                        }
                        else if (moisture < 0.24f)
                        {
                            // FASE 2: Kemarau Kering -> Memudar ke Cokelat Muda Gersang / Rumput Menguning Tipis
                            applyCustomColor = true;
                            float dryT = Mathf.Clamp01((0.24f - moisture) / 0.19f);
                            Color parchedDry = Color.Lerp(baseCol, drySoilColor, 0.42f);
                            targetColor = Color.Lerp(baseCol, parchedDry, dryT);
                            targetColor.a = 1f;
                        }

                        if (_rainWetness > 0.01f)
                        {
                            Color curBase = applyCustomColor ? targetColor : baseCol;
                            applyCustomColor = true;
                            targetColor = Color.Lerp(curBase, curBase * new Color(0.74f, 0.80f, 0.88f, 1f), _rainWetness * 0.72f);
                            targetColor.a = 1f;
                            customSmoothness = Mathf.Max(customSmoothness, Mathf.Lerp(0.14f, 0.58f, _rainWetness));
                        }
                    }
                    else if (_rainWetness > 0.01f && type == CellType.Village)
                    {
                        Color baseCol = (_originalTileColors != null && idx < _originalTileColors.Length)
                            ? _originalTileColors[idx]
                            : Color.white;
                        applyCustomColor = true;
                        targetColor = Color.Lerp(baseCol, baseCol * new Color(0.76f, 0.82f, 0.90f, 1f), _rainWetness * 0.65f);
                        targetColor.a = 1f;
                        customSmoothness = Mathf.Lerp(0.12f, 0.54f, _rainWetness);
                    }

                    bool matChanged = false;
                    if (desiredMat != null && rend.sharedMaterial != desiredMat)
                    {
                        rend.sharedMaterial = desiredMat;
                        matChanged = true;
                    }

                    if (applyCustomColor)
                    {
                        Color prevCol = _lastAppliedColors[idx];
                        bool colorChanged = !_hasPropBlock[idx] || matChanged
                            || Mathf.Abs(targetColor.r - prevCol.r) > 0.004f
                            || Mathf.Abs(targetColor.g - prevCol.g) > 0.004f
                            || Mathf.Abs(targetColor.b - prevCol.b) > 0.004f
                            || Mathf.Abs(targetColor.a - prevCol.a) > 0.004f
                            || Mathf.Abs(customSmoothness - _lastAppliedSmoothness[idx]) > 0.005f;

                        if (colorChanged)
                        {
                            _propBlock.Clear();
                            _propBlock.SetColor(BaseColorId, targetColor);
                            _propBlock.SetColor(ColorId, targetColor);
                            if (customSmoothness >= 0f) _propBlock.SetFloat(SmoothnessId, customSmoothness);
                            rend.SetPropertyBlock(_propBlock);
                            _lastAppliedColors[idx] = targetColor;
                            _lastAppliedSmoothness[idx] = customSmoothness;
                            _hasPropBlock[idx] = true;
                        }
                    }
                    else if (_hasPropBlock[idx])
                    {
                        rend.SetPropertyBlock(null);
                        _hasPropBlock[idx] = false;
                        _lastAppliedSmoothness[idx] = -2f;
                    }
                }
            }
        }
    }
}
