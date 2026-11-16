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

        [Header("Tile Color Palette (GDD Section 10)")]
        [SerializeField] private Color wetSoilColor = new Color(0.68f, 0.62f, 0.56f);    // Coklat gambut lembap (mempertahankan detail tekstur PBR)
        [SerializeField] private Color drySoilColor = new Color(1.0f, 0.98f, 0.95f);     // Gambut kering alami
        [SerializeField] private Color burningColor = new Color(0.95f, 0.35f, 0.08f);    // Oranye api menyala
        [SerializeField] private Color scorchedColor = new Color(0.18f, 0.16f, 0.15f);   // Hitam hangus terbakar
        [SerializeField] private Color trenchColor = new Color(0.18f, 0.28f, 0.26f);     // Parit sekat
        [SerializeField] private Color canalColor = new Color(0.12f, 0.38f, 0.44f);      // Kanal air
        [SerializeField] private Color bridgeColor = new Color(0.55f, 0.40f, 0.28f);     // Jembatan kayu

        [Header("Probe Revealed Colors (GDD Section 10.2)")]
        [SerializeField] private Color probeColdColor = new Color(0.25f, 0.55f, 1.0f);   // Dingin (< 0.20) - Biru
        [SerializeField] private Color probeWarmColor = new Color(1.0f, 0.85f, 0.20f);   // Hangat (0.20 - 0.45) - Kuning
        [SerializeField] private Color probeHotColor = new Color(1.0f, 0.52f, 0.15f);    // Panas (0.45 - 0.70) - Oranye
        [SerializeField] private Color probeVeryHotColor = new Color(0.95f, 0.22f, 0.18f); // Sangat Panas (>= 0.70) - Merah

        [Header("Debug")]
        [Tooltip("Tekan F1 untuk melihat heat bawah tanah secara langsung")]
        public bool showDebugHeatmap = false;

        private Renderer[] _tileRenderers;
        private MaterialPropertyBlock _propBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public void Initialize(FireSimulator fireSimulator, float size = 2.0f)
        {
            simulator = fireSimulator;
            cellSize = size;
            _propBlock = new MaterialPropertyBlock();

            CacheRenderers();
        }

        private void Start()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();

            CacheRenderers();
        }

        private void Update()
        {
            // Toggle debug heatmap with F1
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
                Debug.Log("<color=yellow>[Debug] Heatmap view: " + (showDebugHeatmap ? "ENABLED" : "DISABLED") + "</color>");
            }

            UpdateVisuals();
        }

        public void CacheRenderers()
        {
            if (simulator == null || simulator.Grid == null) return;

            var grid = simulator.Grid;
            _tileRenderers = new Renderer[grid.TotalCells];

            var groundObj = GameObject.Find("--- ENVIRONMENT ---/Ground_Grid");
            var riverObj = GameObject.Find("--- ENVIRONMENT ---/Serpentine_River");

            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    Transform tileObj = null;
                    if (groundObj != null) tileObj = groundObj.transform.Find($"Tile_{x}_{z}");
                    if (tileObj == null && riverObj != null) tileObj = riverObj.transform.Find($"River_Water_{x}_{z}");

                    if (tileObj != null)
                    {
                        int idx = grid.GetIndex(x, z);
                        _tileRenderers[idx] = tileObj.GetComponent<Renderer>();
                    }
                }
            }
        }

        public void UpdateVisuals()
        {
            if (simulator == null || simulator.Grid == null || _tileRenderers == null) return;

            var grid = simulator.Grid;
            int width = grid.Width;
            int height = grid.Height;

            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    int idx = grid.GetIndex(x, z);
                    var rend = _tileRenderers[idx];
                    if (rend == null) continue;

                    CellType type = grid.GetCellType(x, z);
                    float heat = grid.GetHeat(x, z);
                    float probeTimer = grid.GetProbeTimer(x, z);

                    bool applyCustomColor = false;
                    Color targetColor = Color.white;

                    if (showDebugHeatmap)
                    {
                        applyCustomColor = true;
                        if (heat >= 1.0f) targetColor = scorchedColor;
                        else if (heat >= 0.7f) targetColor = Color.Lerp(Color.red, Color.yellow, (1f - heat) / 0.3f);
                        else if (heat >= 0.2f) targetColor = Color.Lerp(Color.yellow, new Color(1f, 0.5f, 0f), (heat - 0.2f) / 0.5f);
                        else targetColor = Color.Lerp(Color.blue, Color.green, heat / 0.2f);
                    }
                    else if (type == CellType.Trench)
                    {
                        applyCustomColor = true;
                        targetColor = trenchColor;
                    }
                    else if (heat >= 1.0f)
                    {
                        applyCustomColor = true;
                        targetColor = scorchedColor;
                    }
                    else if (heat >= 0.7f)
                    {
                        applyCustomColor = true;
                        targetColor = burningColor;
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

                    if (applyCustomColor)
                    {
                        rend.GetPropertyBlock(_propBlock);
                        _propBlock.SetColor(BaseColorId, targetColor);
                        _propBlock.SetColor(ColorId, targetColor);
                        rend.SetPropertyBlock(_propBlock);
                    }
                    else if (rend.HasPropertyBlock())
                    {
                        rend.SetPropertyBlock(null);
                    }
                }
            }
        }
    }
}
