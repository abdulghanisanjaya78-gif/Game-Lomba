using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Player;

namespace ApiDiBawahTanah.Grid
{
    /// <summary>
    /// Manages 3D modular trench visuals (sekat bakar gambut).
    /// Instantiates and auto-tiles straight, corner, tee, cross, end, and single trench meshes
    /// when cells become CellType.Trench.
    /// </summary>
    public class TrenchVisualManager : MonoBehaviour
    {
        public static TrenchVisualManager Instance { get; private set; }

        [Header("Modular Trench Prefabs")]
        [SerializeField] private GameObject trenchSinglePrefab;
        [SerializeField] private GameObject trenchEndPrefab;
        [SerializeField] private GameObject trenchStraightPrefab;
        [SerializeField] private GameObject trenchCornerPrefab;
        [SerializeField] private GameObject trenchTeePrefab;
        [SerializeField] private GameObject trenchCrossPrefab;

        [Header("Configuration")]
        [SerializeField] private float cellSize = MapLayoutData.CellSize;
        [SerializeField] private Transform trenchRoot;

        [Header("Excavation VFX Materials")]
        [SerializeField] private Material dirtMaterial;
        [SerializeField] private Material dustMaterial;

        private ParticleSystem _dirtClodPS;
        private ParticleSystem _dirtDustPS;

        private FireSimulator _simulator;
        private ToolController _toolController;
        private float _digSprayStepTimer = 0f;
        private float _lastDigProgress = 0f;
        private readonly Dictionary<GridCoord, GameObject> _spawnedTrenches = new Dictionary<GridCoord, GameObject>();
        private readonly Dictionary<GridCoord, GameObject> _hiddenGroundTiles = new Dictionary<GridCoord, GameObject>();

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }
        }

        private void OnEnable()
        {
            GameEvents.OnTrenchCreated += HandleTrenchCreated;
            GameEvents.OnActionProgress += HandleDigActionProgress;
            GameEvents.OnLevelStarted += HandleLevelStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnTrenchCreated -= HandleTrenchCreated;
            GameEvents.OnActionProgress -= HandleDigActionProgress;
            GameEvents.OnLevelStarted -= HandleLevelStarted;
        }

        private void HandleLevelStarted()
        {
            foreach (var kvp in _spawnedTrenches)
            {
                if (kvp.Value != null) Destroy(kvp.Value);
            }
            _spawnedTrenches.Clear();

            foreach (var kvp in _hiddenGroundTiles)
            {
                if (kvp.Value != null)
                {
                    var rend = kvp.Value.GetComponent<Renderer>();
                    if (rend != null) rend.enabled = true;
                }
            }
            _hiddenGroundTiles.Clear();
            _digSprayStepTimer = 0f;
            _lastDigProgress = 0f;
        }

        private void HandleDigActionProgress(float progress)
        {
            if (_toolController == null) _toolController = Object.FindAnyObjectByType<ToolController>();
            if (_toolController == null || !_toolController.IsActionInProgress || _toolController.CurrentTool != ToolController.ToolType.Trench)
            {
                _lastDigProgress = 0f;
                return;
            }

            if (progress < _lastDigProgress) _digSprayStepTimer = 0f;
            _lastDigProgress = progress;

            _digSprayStepTimer += Time.deltaTime;
            if (_digSprayStepTimer >= 0.28f)
            {
                _digSprayStepTimer = 0f;
                EmitShovelSwingSpurt(_toolController.ActionTargetCoord);
            }
        }

        private void EmitShovelSwingSpurt(GridCoord coord)
        {
            Vector3 centerPos = new Vector3(coord.x * cellSize, 0.10f, coord.z * cellSize);
            if (_dirtClodPS != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    var p = new ParticleSystem.EmitParams
                    {
                        position = centerPos + new Vector3(Random.Range(-0.28f, 0.28f), 0.04f, Random.Range(-0.28f, 0.28f)),
                        velocity = new Vector3(Random.Range(-1.4f, 1.4f), Random.Range(1.8f, 3.2f), Random.Range(-1.4f, 1.4f)),
                        startSize = Random.Range(0.16f, 0.30f),
                        startLifetime = Random.Range(0.35f, 0.58f)
                    };
                    _dirtClodPS.Emit(p, 1);
                }
            }
            if (_dirtDustPS != null)
            {
                for (int i = 0; i < 2; i++)
                {
                    var p = new ParticleSystem.EmitParams
                    {
                        position = centerPos + new Vector3(Random.Range(-0.25f, 0.25f), 0.05f, Random.Range(-0.25f, 0.25f)),
                        velocity = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.5f, 1.1f), Random.Range(-0.5f, 0.5f)),
                        startSize = Random.Range(0.45f, 0.78f),
                        startLifetime = Random.Range(0.45f, 0.70f)
                    };
                    _dirtDustPS.Emit(p, 1);
                }
            }
        }

        private void Start()
        {
            if (_simulator == null)
            {
                _simulator = Object.FindAnyObjectByType<FireSimulator>();
            }

            if (trenchRoot == null)
            {
                var envRoot = GameObject.Find("--- ENVIRONMENT ---");
                var trObj = new GameObject("Trench_Grid");
                if (envRoot != null) trObj.transform.SetParent(envRoot.transform);
                trenchRoot = trObj.transform;
            }

            // Load default prefabs if unassigned
            LoadDefaultPrefabsIfNull();

            // Setup excavation particle emitters
            SetupExcavationParticles();

            // Initial scan for pre-existing trenches in the grid
            ScanExistingTrenches();
        }

        private void LoadDefaultPrefabsIfNull()
        {
            var reg = Core.RuntimeAssetRegistry.Instance;
            if (reg != null)
            {
                if (trenchSinglePrefab == null) trenchSinglePrefab = reg.trenchSinglePrefab;
                if (trenchEndPrefab == null) trenchEndPrefab = reg.trenchEndPrefab;
                if (trenchStraightPrefab == null) trenchStraightPrefab = reg.trenchStraightPrefab;
                if (trenchCornerPrefab == null) trenchCornerPrefab = reg.trenchCornerPrefab;
                if (trenchTeePrefab == null) trenchTeePrefab = reg.trenchTeePrefab;
                if (trenchCrossPrefab == null) trenchCrossPrefab = reg.trenchCrossPrefab;
                if (dirtMaterial == null) dirtMaterial = reg.matDirtParticle;
                if (dustMaterial == null) dustMaterial = reg.matSmokeParticle;
            }
#if UNITY_EDITOR
            if (trenchSinglePrefab == null)
                trenchSinglePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Trench/Trench_Single.prefab");
            if (trenchEndPrefab == null)
                trenchEndPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Trench/Trench_End.prefab");
            if (trenchStraightPrefab == null)
                trenchStraightPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Trench/Trench_Straight.prefab");
            if (trenchCornerPrefab == null)
                trenchCornerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Trench/Trench_Corner.prefab");
            if (trenchTeePrefab == null)
                trenchTeePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Trench/Trench_Tee.prefab");
            if (trenchCrossPrefab == null)
                trenchCrossPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Trench/Trench_Cross.prefab");
            if (dirtMaterial == null)
                dirtMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_DirtParticle.mat");
            if (dustMaterial == null)
                dustMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SmokeParticle.mat");
#endif
            if (dirtMaterial == null) dirtMaterial = dustMaterial;
        }

        private void SetupExcavationParticles()
        {
            if (_dirtClodPS != null) return;

            // 1. Dirt clods
            var clodObj = new GameObject("VFX_Trench_DirtClods");
            clodObj.transform.SetParent(transform);
            clodObj.transform.localPosition = Vector3.zero;

            _dirtClodPS = clodObj.AddComponent<ParticleSystem>();
            var clodMain = _dirtClodPS.main;
            clodMain.loop = false;
            clodMain.playOnAwake = false;
            clodMain.simulationSpace = ParticleSystemSimulationSpace.World;
            clodMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            clodMain.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
            clodMain.startSize = new ParticleSystem.MinMaxCurve(0.20f, 0.45f);
            clodMain.startColor = new Color(0.48f, 0.35f, 0.22f, 1.0f);
            clodMain.gravityModifier = 1.2f;

            var clodEmission = _dirtClodPS.emission;
            clodEmission.enabled = false;
            var clodShape = _dirtClodPS.shape;
            clodShape.enabled = false;

            var clodRot = _dirtClodPS.rotationOverLifetime;
            clodRot.enabled = true;
            clodRot.z = new ParticleSystem.MinMaxCurve(-4.0f, 4.0f);

            var clodRend = clodObj.GetComponent<ParticleSystemRenderer>();
            clodRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (dirtMaterial != null) clodRend.sharedMaterial = dirtMaterial;

            // 2. Dust ring
            var dustObj = new GameObject("VFX_Trench_SoilDust");
            dustObj.transform.SetParent(transform);
            dustObj.transform.localPosition = Vector3.zero;

            _dirtDustPS = dustObj.AddComponent<ParticleSystem>();
            var dustMain = _dirtDustPS.main;
            dustMain.loop = false;
            dustMain.playOnAwake = false;
            dustMain.simulationSpace = ParticleSystemSimulationSpace.World;
            dustMain.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            dustMain.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            dustMain.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            dustMain.startColor = new Color(0.62f, 0.52f, 0.42f, 0.70f);
            dustMain.gravityModifier = -0.05f;

            var dustEmission = _dirtDustPS.emission;
            dustEmission.enabled = false;
            var dustShape = _dirtDustPS.shape;
            dustShape.enabled = false;

            var dustSize = _dirtDustPS.sizeOverLifetime;
            dustSize.enabled = true;
            dustSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.2f));

            var dustColor = _dirtDustPS.colorOverLifetime;
            dustColor.enabled = true;
            Gradient dustGrad = new Gradient();
            dustGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.65f, 0.55f, 0.45f), 0f), new GradientColorKey(new Color(0.45f, 0.38f, 0.30f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.70f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            dustColor.color = dustGrad;

            var dustRend = dustObj.GetComponent<ParticleSystemRenderer>();
            dustRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (dustMaterial != null) dustRend.sharedMaterial = dustMaterial;
        }

        public void ScanExistingTrenches()
        {
            if (_simulator == null || _simulator.Grid == null) return;

            var grid = _simulator.Grid;
            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    if (grid.GetCellType(x, z) == CellType.Trench)
                    {
                        UpdateTrenchVisual(new GridCoord(x, z));
                    }
                }
            }
        }

        private void HandleTrenchCreated(GridCoord coord)
        {
            // Trigger dirt clods and dust burst
            TriggerExcavationVFX(coord);

            // Update the new trench and all adjacent neighbors so connections auto-tile
            UpdateTrenchVisual(coord);

            // Neighbors
            UpdateTrenchVisualIfExists(new GridCoord(coord.x, coord.z + 1)); // North
            UpdateTrenchVisualIfExists(new GridCoord(coord.x, coord.z - 1)); // South
            UpdateTrenchVisualIfExists(new GridCoord(coord.x + 1, coord.z)); // East
            UpdateTrenchVisualIfExists(new GridCoord(coord.x - 1, coord.z)); // West
        }

        private void TriggerExcavationVFX(GridCoord coord)
        {
            Vector3 centerPos = new Vector3(coord.x * cellSize, 0.12f, coord.z * cellSize);

            // Emit dirt clods
            if (_dirtClodPS != null)
            {
                for (int i = 0; i < 20; i++)
                {
                    Vector3 vel = new Vector3(Random.Range(-2.2f, 2.2f), Random.Range(2.2f, 4.8f), Random.Range(-2.2f, 2.2f));
                    var p = new ParticleSystem.EmitParams
                    {
                        position = centerPos + new Vector3(Random.Range(-0.4f, 0.4f), 0.05f, Random.Range(-0.4f, 0.4f)),
                        velocity = vel,
                        startSize = Random.Range(0.22f, 0.45f),
                        startLifetime = Random.Range(0.45f, 0.75f)
                    };
                    _dirtClodPS.Emit(p, 1);
                }
            }

            // Emit dust ring
            if (_dirtDustPS != null)
            {
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * (360f / 12) * Mathf.Deg2Rad;
                    Vector3 vel = new Vector3(Mathf.Cos(angle) * Random.Range(1.4f, 2.6f), Random.Range(0.4f, 1.2f), Mathf.Sin(angle) * Random.Range(1.4f, 2.6f));
                    var p = new ParticleSystem.EmitParams
                    {
                        position = centerPos + new Vector3(Mathf.Cos(angle) * 0.2f, 0.08f, Mathf.Sin(angle) * 0.2f),
                        velocity = vel,
                        startSize = Random.Range(0.6f, 1.2f),
                        startLifetime = Random.Range(0.55f, 0.90f)
                    };
                    _dirtDustPS.Emit(p, 1);
                }
            }

            // Screen micro-shake
            ApiDiBawahTanah.Player.CameraFollow.Instance?.Shake(0.09f, 0.16f);
        }

        private void UpdateTrenchVisualIfExists(GridCoord coord)
        {
            if (_simulator == null || _simulator.Grid == null) return;
            if (!_simulator.Grid.IsValidCoord(coord.x, coord.z)) return;
            if (_simulator.Grid.GetCellType(coord.x, coord.z) == CellType.Trench)
            {
                UpdateTrenchVisual(coord);
            }
        }

        public void UpdateTrenchVisual(GridCoord coord)
        {
            if (_simulator == null || _simulator.Grid == null) return;
            var grid = _simulator.Grid;
            if (!grid.IsValidCoord(coord.x, coord.z)) return;

            // Hide the base flat ground tile at this coord
            HideGroundTile(coord);

            // Determine active connections in 4 directions
            bool n = IsTrenchAt(grid, coord.x, coord.z + 1); // North (+Z)
            bool s = IsTrenchAt(grid, coord.x, coord.z - 1); // South (-Z)
            bool e = IsTrenchAt(grid, coord.x + 1, coord.z); // East (+X)
            bool w = IsTrenchAt(grid, coord.x - 1, coord.z); // West (-X)

            GameObject chosenPrefab = null;
            float rotationY = 0f;

            int count = (n ? 1 : 0) + (s ? 1 : 0) + (e ? 1 : 0) + (w ? 1 : 0);

            switch (count)
            {
                case 0:
                    chosenPrefab = trenchSinglePrefab;
                    rotationY = 0f;
                    break;

                case 1:
                    chosenPrefab = trenchEndPrefab;
                    if (n) rotationY = 0f;
                    else if (e) rotationY = 90f;
                    else if (s) rotationY = 180f;
                    else if (w) rotationY = 270f;
                    break;

                case 2:
                    if (n && s)
                    {
                        chosenPrefab = trenchStraightPrefab;
                        rotationY = 0f;
                    }
                    else if (e && w)
                    {
                        chosenPrefab = trenchStraightPrefab;
                        rotationY = 90f;
                    }
                    else
                    {
                        chosenPrefab = trenchCornerPrefab;
                        if (w && n) rotationY = 0f;
                        else if (n && e) rotationY = 90f;
                        else if (e && s) rotationY = 180f;
                        else if (s && w) rotationY = 270f;
                    }
                    break;

                case 3:
                    chosenPrefab = trenchTeePrefab;
                    if (!e) rotationY = 0f;        // Has N, S, W (missing E)
                    else if (!s) rotationY = 90f;  // Has W, N, E (missing S)
                    else if (!w) rotationY = 180f; // Has S, N, E (missing W)
                    else if (!n) rotationY = 270f; // Has E, S, W (missing N)
                    break;

                case 4:
                    chosenPrefab = trenchCrossPrefab;
                    rotationY = 0f;
                    break;
            }

            if (chosenPrefab == null) return;

            // Spawn or replace existing trench instance
            Vector3 worldPos = new Vector3(coord.x * cellSize, 0f, coord.z * cellSize);
            Quaternion rotation = Quaternion.Euler(0f, rotationY, 0f);

            if (_spawnedTrenches.TryGetValue(coord, out GameObject existing) && existing != null)
            {
                Destroy(existing);
            }

            GameObject instance = Instantiate(chosenPrefab, worldPos, rotation, trenchRoot);
            instance.name = $"Trench_{coord.x}_{coord.z}";
            _spawnedTrenches[coord] = instance;
        }

        private bool IsTrenchAt(FireGrid grid, int x, int z)
        {
            if (!grid.IsValidCoord(x, z)) return false;
            return grid.GetCellType(x, z) == CellType.Trench;
        }

        private void HideGroundTile(GridCoord coord)
        {
            if (_hiddenGroundTiles.ContainsKey(coord)) return;

            var groundTile = GameObject.Find($"--- ENVIRONMENT ---/Ground_Grid/Tile_{coord.x}_{coord.z}");
            if (groundTile != null)
            {
                // Disable renderer so the 3D trench replaces it cleanly
                var rend = groundTile.GetComponent<Renderer>();
                if (rend != null) rend.enabled = false;
                _hiddenGroundTiles[coord] = groundTile;
            }
        }
    }
}
