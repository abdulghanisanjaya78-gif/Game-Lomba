using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Fire;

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

        private FireSimulator _simulator;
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
        }

        private void OnDisable()
        {
            GameEvents.OnTrenchCreated -= HandleTrenchCreated;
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

            // Initial scan for pre-existing trenches in the grid
            ScanExistingTrenches();
        }

        private void LoadDefaultPrefabsIfNull()
        {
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
#endif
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
            // Update the new trench and all adjacent neighbors so connections auto-tile
            UpdateTrenchVisual(coord);

            // Neighbors
            UpdateTrenchVisualIfExists(new GridCoord(coord.x, coord.z + 1)); // North
            UpdateTrenchVisualIfExists(new GridCoord(coord.x, coord.z - 1)); // South
            UpdateTrenchVisualIfExists(new GridCoord(coord.x + 1, coord.z)); // East
            UpdateTrenchVisualIfExists(new GridCoord(coord.x - 1, coord.z)); // West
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
