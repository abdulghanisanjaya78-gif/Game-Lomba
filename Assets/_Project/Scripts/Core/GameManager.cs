using UnityEngine;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Level;
using ApiDiBawahTanah.Player;

namespace ApiDiBawahTanah.Core
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Configuration")]
        [SerializeField] private LevelData levelData;
        [SerializeField] private LevelData[] allLevels;
        [SerializeField] private FireTuning fireTuning;

        public LevelData CurrentLevelData => levelData;
        public LevelData[] AllLevels => allLevels;
        public FireTuning CurrentFireTuning => fireTuning;

        [Header("Systems")]
        [SerializeField] private FireSimulator simulator;
        [SerializeField] private GridView gridView;
        [SerializeField] private PlayerController player;
        [SerializeField] private ToolController toolController;
        [SerializeField] private WaterTank waterTank;
        [SerializeField] private GameObject villageArea;

        [Header("Game State")]
        public float TimeRemaining { get; private set; }
        public bool IsGameActive { get; private set; }
        public bool HasWon { get; private set; }
        public bool HasLost { get; private set; }

        public FireGrid Grid => _grid;
        public FireSimulator Simulator => simulator;

        private FireGrid _grid;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            FindComponentsIfMissing();
        }

        private void Start()
        {
            StartLevel();
        }

        private void OnEnable()
        {
            GameEvents.OnProtectedCellLost += HandleProtectedCellLost;
        }

        private void OnDisable()
        {
            GameEvents.OnProtectedCellLost -= HandleProtectedCellLost;
        }

        public void StartLevel()
        {
            if (levelData == null || fireTuning == null)
            {
                Debug.LogWarning("[GameManager] Missing LevelData or FireTuning reference!");
                return;
            }

            TimeRemaining = levelData.timeLimit;
            IsGameActive = true;
            HasWon = false;
            HasLost = false;

            // 1. Initialize Grid from LevelData
            _grid = new FireGrid(levelData.gridWidth, levelData.gridHeight);
            SetupGridFromLevelData(_grid, levelData);

            // 2. Initialize Simulator
            if (simulator != null)
            {
                simulator.Initialize(_grid, fireTuning);
            }

            // 3. Initialize GridView
            if (gridView != null)
            {
                gridView.Initialize(simulator, levelData.cellSize);
            }

            // 4. Initialize Player & Tools
            if (waterTank != null)
            {
                waterTank.Initialize(fireTuning);
            }

            if (toolController != null)
            {
                toolController.Initialize(fireTuning, waterTank);
            }

            // 5. Toggle Village environment objects
            if (villageArea == null)
            {
                villageArea = GameObject.Find("Village_Area");
            }
            if (villageArea != null)
            {
                villageArea.SetActive(levelData.hasVillage);
            }

            Debug.Log("<color=green>[GameManager] Level started successfully with seed: " + levelData.seed + "</color>");
            GameEvents.TriggerLevelStarted();
        }

        public void LoadLevel(int levelIdx)
        {
            if (allLevels != null && allLevels.Length > 0)
            {
                foreach (var lvl in allLevels)
                {
                    if (lvl != null && lvl.levelIndex == levelIdx)
                    {
                        levelData = lvl;
                        break;
                    }
                }
            }
            StartLevel();
        }

        public void LoadNextLevel()
        {
            int currentIdx = levelData != null ? levelData.levelIndex : 1;
            int nextIdx = currentIdx + 1;
            if (nextIdx > 3) nextIdx = 1;
            LoadLevel(nextIdx);
        }

        private void Update()
        {
            if (!IsGameActive) return;

            // Timer countdown
            TimeRemaining -= Time.deltaTime;
            if (TimeRemaining <= 0f)
            {
                TimeRemaining = 0f;
                CheckTimeOutGoal();
            }

            // Check win condition every few frames
            if (Time.frameCount % 15 == 0)
            {
                CheckWinCondition();
            }
        }

        private void SetupGridFromLevelData(FireGrid grid, LevelData data)
        {
            Random.InitState(data.seed);

            int w = data.gridWidth;
            int h = data.gridHeight;

            // 1. Base Ground & Moisture
            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < h; z++)
                {
                    grid.SetCellType(x, z, CellType.Ground);
                    float m = Random.Range(data.minInitialMoisture, data.maxInitialMoisture);
                    grid.SetMoisture(x, z, m);
                    grid.SetHeat(x, z, 0f);
                }
            }

            // 2. Canal
            for (int x = data.canalStartCol; x <= data.canalEndCol; x++)
            {
                for (int z = 0; z < h; z++)
                {
                    grid.SetCellType(x, z, CellType.Canal);
                    grid.SetMoisture(x, z, 1.0f);
                }
            }

            // 3. Village (Protected Cells)
            if (data.hasVillage)
            {
                for (int x = data.villageMinX; x <= data.villageMaxX; x++)
                {
                    for (int z = data.villageMinZ; z <= data.villageMaxZ; z++)
                    {
                        if (grid.IsValidCoord(x, z))
                        {
                            grid.SetCellType(x, z, CellType.Village);
                            grid.SetProtected(x, z, true);
                        }
                    }
                }
            }

            // 4. Forest
            for (int x = data.forestMinX; x <= data.forestMaxX; x++)
            {
                for (int z = data.forestMinZ; z <= data.forestMaxZ; z++)
                {
                    if (grid.IsValidCoord(x, z) && grid.GetCellType(x, z) != CellType.Village)
                    {
                        grid.SetCellType(x, z, CellType.Forest);
                    }
                }
            }

            // 5. Obstacles
            if (data.obstacleCoords != null)
            {
                foreach (var oc in data.obstacleCoords)
                {
                    if (grid.IsValidCoord(oc))
                    {
                        grid.SetCellType(oc, CellType.Obstacle);
                    }
                }
            }

            // 6. Initial underground fires (Heat 0.35..0.55 - Membara di bawah tanah!)
            if (data.initialFireCoords != null && data.initialFireCoords.Length > 0)
            {
                foreach (var fc in data.initialFireCoords)
                {
                    if (grid.IsValidCoord(fc) && grid.GetCellType(fc) != CellType.Canal)
                    {
                        grid.SetHeat(fc, 0.45f); // Membara di bawah tanah (GDD 7.1)
                        grid.SetMoisture(fc, 0.12f); // Kering di titik panas
                    }
                }
            }
            else
            {
                // Default 2 titik api jika tidak di-set
                grid.SetHeat(10, 10, 0.45f);
                grid.SetHeat(15, 18, 0.48f);
            }
        }

        private void CheckWinCondition()
        {
            if (_grid == null || !IsGameActive) return;

            bool anyFireRemaining = false;

            for (int x = 0; x < _grid.Width; x++)
            {
                for (int z = 0; z < _grid.Height; z++)
                {
                    float heat = _grid.GetHeat(x, z);
                    // Api padam jika tidak ada sel dengan heat >= smolderingThreshold (0.2)
                    if (heat >= fireTuning.smolderingThreshold && heat < fireTuning.scorchedThreshold)
                    {
                        anyFireRemaining = true;
                        break;
                    }
                }
                if (anyFireRemaining) break;
            }

            if (!anyFireRemaining)
            {
                TriggerWin();
            }
        }

        private void CheckTimeOutGoal()
        {
            if (!IsGameActive) return;

            // Waktu habis dengan api masih menyala -> Kalah (GDD 7.6)
            TriggerLose("Waktu habis! Api masih menyebar di bawah tanah.");
        }

        private void HandleProtectedCellLost(GridCoord coord, CellType type)
        {
            if (!IsGameActive) return;

            if (type == CellType.Village)
            {
                TriggerLose("Desa terbakar! Kebakaran mencapai pemukiman warga.");
            }
        }

        private void TriggerWin()
        {
            IsGameActive = false;
            HasWon = true;
            if (simulator != null) simulator.IsRunning = false;

            Debug.Log("<color=green>[GameManager] MENANG! Semua titik api bawah tanah berhasil dipadamkan!</color>");
            GameEvents.TriggerLevelEnded(true, "Semua api bawah tanah berhasil dipadamkan!");
        }

        private void TriggerLose(string reason)
        {
            IsGameActive = false;
            HasLost = true;
            if (simulator != null) simulator.IsRunning = false;

            Debug.Log("<color=red>[GameManager] KALAH: " + reason + "</color>");
            GameEvents.TriggerLevelEnded(false, reason);
        }

        private void FindComponentsIfMissing()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (gridView == null) gridView = Object.FindAnyObjectByType<GridView>();
            if (player == null) player = Object.FindAnyObjectByType<PlayerController>();
            if (toolController == null) toolController = Object.FindAnyObjectByType<ToolController>();
            if (waterTank == null) waterTank = Object.FindAnyObjectByType<WaterTank>();
        }
    }
}
