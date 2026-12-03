using UnityEngine;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Player;

namespace ApiDiBawahTanah.Clues
{
    /// <summary>
    /// Displays Voronoi soil crack decals (Mat_CrackDecal / tex_crack_decal) on dry, smoldering, or burning peat:
    /// - Hidden Smoldering (0.38..0.69): Visible only within the player's local clue radius (GDD 10.8 compliant).
    /// - Surface Burning (0.70..0.99): Visible across map beneath active flames.
    /// </summary>
    public class CrackDecalManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private FireSimulator simulator;
        [SerializeField] private Material crackMaterial;
        [SerializeField] private float cellSize = 2.0f;
        [SerializeField] private float dryMoistureThreshold = 0.15f; // GDD 7.4

        private GameObject[] _crackDecals;
        private GameObject _decalsRoot;
        private Transform _playerTransform;
        private Camera _mainCam;
        private float _updateTimer = 0f;
        private const float UpdateInterval = 0.25f;

        private void Start()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (pc != null) _playerTransform = pc.transform;
            _mainCam = Camera.main;
            LoadDefaultMaterialIfNull();
            if (simulator != null && simulator.Grid != null)
            {
                InitializeDecals();
            }
        }

        private void OnEnable()
        {
            ApiDiBawahTanah.Core.GameEvents.OnLevelStarted += HandleLevelStarted;
        }

        private void OnDisable()
        {
            ApiDiBawahTanah.Core.GameEvents.OnLevelStarted -= HandleLevelStarted;
        }

        private void HandleLevelStarted()
        {
            _updateTimer = 0f;
            if (_crackDecals == null) return;
            for (int i = 0; i < _crackDecals.Length; i++)
            {
                if (_crackDecals[i] != null && _crackDecals[i].activeSelf)
                {
                    _crackDecals[i].SetActive(false);
                }
            }
        }

        private void OnDestroy()
        {
            if (_decalsRoot != null) Destroy(_decalsRoot);
        }

        private void LoadDefaultMaterialIfNull()
        {
            var reg = Core.RuntimeAssetRegistry.Instance;
            if (reg != null && crackMaterial == null) crackMaterial = reg.matCrackDecal;
#if UNITY_EDITOR
            if (crackMaterial == null)
            {
                crackMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_CrackDecal.mat");
            }
#endif
        }

        private void Update()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (simulator == null || simulator.Grid == null) return;

            if (_crackDecals == null)
            {
                LoadDefaultMaterialIfNull();
                InitializeDecals();
            }

            _updateTimer += Time.deltaTime;
            if (_updateTimer >= UpdateInterval)
            {
                UpdateDecalVisibility();
                _updateTimer = 0f;
            }
        }

        private void InitializeDecals()
        {
            if (simulator == null || simulator.Grid == null) return;

            var grid = simulator.Grid;
            int total = grid.TotalCells;
            _crackDecals = new GameObject[total];

            _decalsRoot = new GameObject("VFX_Crack_Decals_Root");
            _decalsRoot.transform.position = Vector3.zero;
            _decalsRoot.transform.rotation = Quaternion.identity;
            _decalsRoot.transform.localScale = Vector3.one;

            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    CellType type = grid.GetCellType(x, z);
                    if (type == CellType.Canal) continue;

                    int idx = grid.GetIndex(x, z);
                    var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    quad.name = $"Crack_{x}_{z}";
                    quad.transform.SetParent(_decalsRoot.transform, false);
                    quad.transform.position = new Vector3(x * cellSize, 0.068f, z * cellSize);
                    quad.transform.rotation = Quaternion.Euler(90f, ((x * 7 + z * 13) % 4) * 90f, 0f);
                    quad.transform.localScale = Vector3.one * (cellSize * 0.90f);

                    var col = quad.GetComponent<Collider>();
                    if (col != null) Destroy(col);

                    var rend = quad.GetComponent<Renderer>();
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                    if (crackMaterial != null) rend.sharedMaterial = crackMaterial;

                    quad.SetActive(false);
                    _crackDecals[idx] = quad;
                }
            }
        }

        private void UpdateDecalVisibility()
        {
            var grid = simulator.Grid;
            var tuning = simulator.Tuning;
            float burnThresh = tuning != null ? tuning.burningThreshold : 0.70f;
            float scorchThresh = tuning != null ? tuning.scorchedThreshold : 1.00f;

            if (_playerTransform == null)
            {
                var pc = Object.FindAnyObjectByType<PlayerController>();
                if (pc != null) _playerTransform = pc.transform;
            }
            if (_mainCam == null) _mainCam = Camera.main;
            Vector3 playerPos = new Vector3(31f, 0f, 31f);
            if (_playerTransform != null)
            {
                playerPos = _playerTransform.position;
            }
            else if (CameraFollow.Instance != null && _mainCam != null)
            {
                playerPos = _mainCam.transform.position - new Vector3(0f, 13.5f, -9.0f);
            }
            const float localClueRadiusSq = 14.5f * 14.5f;

            int width = grid.Width;
            int height = grid.Height;

            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    int idx = grid.GetIndex(x, z);
                    var quad = _crackDecals[idx];
                    if (quad == null) continue;

                    CellType type = grid.GetCellType(x, z);
                    float moisture = grid.GetMoisture(x, z);
                    float heat = grid.GetHeat(x, z);

                    bool validTerrain = (type != CellType.Canal && type != CellType.Trench && type != CellType.Bridge);
                    bool shouldShow = false;

                    if (validTerrain && heat < scorchThresh)
                    {
                        if (heat >= burnThresh)
                        {
                            shouldShow = true;
                        }
                        else if ((moisture < dryMoistureThreshold && heat >= 0.25f) || heat >= 0.38f)
                        {
                            float wx = x * cellSize - playerPos.x;
                            float wz = z * cellSize - playerPos.z;
                            shouldShow = (wx * wx + wz * wz) <= localClueRadiusSq;
                        }
                    }

                    if (quad.activeSelf != shouldShow)
                    {
                        quad.SetActive(shouldShow);
                    }
                }
            }
        }
    }
}
