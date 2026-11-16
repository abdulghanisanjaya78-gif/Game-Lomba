using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Level;
using ApiDiBawahTanah.Player;
using ApiDiBawahTanah.Village;
using ApiDiBawahTanah.Session;
using ApiDiBawahTanah.Wildlife;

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
        [SerializeField] private IgnitionDirector ignitionDirector;
        [SerializeField] private VillageIntegrity villageIntegrity;
        [SerializeField] private RainEvent rainEvent;
        [SerializeField] private GridView gridView;
        [SerializeField] private PlayerController player;
        [SerializeField] private ToolController toolController;
        [SerializeField] private WaterTank waterTank;
        [SerializeField] private GameObject villageArea;

        [Header("Game State")]
        public float SessionTime { get; private set; }
        public float TimeRemaining { get; private set; }
        public bool IsGameActive { get; private set; }
        public bool HasWon { get; private set; }
        public bool HasLost { get; private set; }

        public FireGrid Grid => _grid;
        public FireSimulator Simulator => simulator;
        public int ExtinguishedCount => _extinguishedByPlayer;

        private FireGrid _grid;
        private int _extinguishedByPlayer = 0;
        private int _totalForestCells = 0;
        private int _sessionSeed = 1337;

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
            GameEvents.OnCellExtinguished += HandleCellExtinguished;
        }

        private void OnDisable()
        {
            GameEvents.OnProtectedCellLost -= HandleProtectedCellLost;
            GameEvents.OnCellExtinguished -= HandleCellExtinguished;
        }

        public void StartLevel()
        {
            if (fireTuning == null)
            {
                fireTuning = Resources.Load<FireTuning>("Data/FireTuning");
                if (fireTuning == null)
                {
                    Debug.LogWarning("[GameManager] Missing FireTuning reference!");
                    return;
                }
            }

            int width = fireTuning.gridWidth;
            int height = fireTuning.gridHeight;
            float duration = fireTuning.sessionDuration;

            if (levelData != null)
            {
                _sessionSeed = levelData.seed;
            }

            SessionTime = 0f;
            TimeRemaining = duration;
            IsGameActive = true;
            HasWon = false;
            HasLost = false;
            _extinguishedByPlayer = 0;

            // 1. Initialize 32x32 Grid
            _grid = new FireGrid(width, height);
            SetupGrid32x32(_grid, _sessionSeed);

            // 2. Initialize Simulator
            if (simulator != null)
            {
                simulator.Initialize(_grid, fireTuning);
            }

            // 3. Initialize GridView
            if (gridView != null)
            {
                gridView.Initialize(simulator, fireTuning.cellSize);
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

            // 5. Initialize Village Integrity
            if (villageIntegrity != null)
            {
                villageIntegrity.Initialize(_grid, fireTuning);
            }

            // 6. Initialize Ignition Director (Spawns initial 2 embers & schedules pressure)
            if (ignitionDirector != null)
            {
                Transform playerT = player != null ? player.transform : null;
                ignitionDirector.Initialize(_grid, fireTuning, _sessionSeed, playerT);
            }

            // 7. Initialize Rain Event
            if (rainEvent != null)
            {
                rainEvent.Initialize(fireTuning, simulator, ignitionDirector);
            }

            // 8. Refresh Wildlife Agents
            if (WildlifeManager.Instance != null)
            {
                WildlifeManager.Instance.RefreshAnimals();
            }

            Debug.Log($"<color=green>[GameManager] Single 8-Minute Session Started! Grid: {width}x{height}, Duration: {duration}s, Seed: {_sessionSeed}</color>");
            GameEvents.TriggerLevelStarted();
        }

        public void LoadLevel(int levelIdx)
        {
            StartLevel();
        }

        public void LoadNextLevel()
        {
            StartLevel();
        }

        private void Update()
        {
            if (!IsGameActive) return;

            SessionTime += Time.deltaTime;
            TimeRemaining = Mathf.Max(0f, fireTuning.sessionDuration - SessionTime);

            // Update Rain Event Progression (Awan mendung at 450s, Hujan at 480s)
            if (rainEvent != null)
            {
                rainEvent.UpdateRainProgression(SessionTime);
            }

            // Check Session Victory: Surviving until Detik 490 (480s rain + 10s cooldown)
            if (SessionTime >= (fireTuning.sessionDuration + fireTuning.resultDelay))
            {
                TriggerWin();
                return;
            }

            // Periodic checks for Defeat conditions
            if (Time.frameCount % 10 == 0)
            {
                CheckDefeatConditions();
            }
        }

        private void SetupGrid32x32(FireGrid grid, int seed)
        {
            Random.InitState(seed);

            int w = grid.Width;
            int h = grid.Height;
            _totalForestCells = 0;

            // 1. Base Ground & Moisture
            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < h; z++)
                {
                    grid.SetCellType(x, z, CellType.Ground);
                    float m = Random.Range(0.25f, 0.45f);
                    grid.SetMoisture(x, z, m);
                    grid.SetHeat(x, z, 0f);
                }
            }

            // 2. Serpentine River (Canal cells)
            foreach (var rc in MapLayoutData.RiverCoords)
            {
                if (grid.IsValidCoord(rc))
                {
                    grid.SetCellType(rc, CellType.Canal);
                    grid.SetMoisture(rc, 1.0f);
                }
            }

            // 3. Wooden Bridges
            foreach (var bc in MapLayoutData.BridgeCoords)
            {
                if (grid.IsValidCoord(bc))
                {
                    grid.SetCellType(bc, CellType.Bridge);
                    grid.SetMoisture(bc, 0.5f);
                }
            }

            // 4. Village (Southeast: x=18..30, z=1..13)
            for (int x = MapLayoutData.VillageMinX; x <= MapLayoutData.VillageMaxX; x++)
            {
                for (int z = MapLayoutData.VillageMinZ; z <= MapLayoutData.VillageMaxZ; z++)
                {
                    if (grid.IsValidCoord(x, z) && !MapLayoutData.IsCanal(x, z) && !MapLayoutData.IsBridge(x, z))
                    {
                        grid.SetCellType(x, z, CellType.Village);
                        grid.SetProtected(x, z, true);
                    }
                }
            }

            // 5. Wildlife Sanctuary / Forest (Northwest: x=1..11, z=19..31)
            for (int x = MapLayoutData.ForestMinX; x <= MapLayoutData.ForestMaxX; x++)
            {
                for (int z = MapLayoutData.ForestMinZ; z <= MapLayoutData.ForestMaxZ; z++)
                {
                    if (grid.IsValidCoord(x, z) && !MapLayoutData.IsCanal(x, z) && !MapLayoutData.IsBridge(x, z))
                    {
                        grid.SetCellType(x, z, CellType.Forest);
                        _totalForestCells++;
                    }
                }
            }

            // 6. Natural Obstacles (Batu besar / Big Rocks)
            GridCoord[] obstacles = new GridCoord[]
            {
                new GridCoord(3, 27),   // Lookout rock in forest
                new GridCoord(17, 21),  // Rock near puddle in northeast
                new GridCoord(27, 16),  // Rock along eastern path
                new GridCoord(10, 3),   // Rock near southern river bend
                new GridCoord(7, 18)    // Rock near west bridge bank
            };
            foreach (var o in obstacles)
            {
                if (grid.IsValidCoord(o) && grid.GetCellType(o) == CellType.Ground)
                {
                    grid.SetCellType(o, CellType.Obstacle);
                }
            }
        }

        private void CheckDefeatConditions()
        {
            if (_grid == null || !IsGameActive) return;

            // 1. Village Integrity check (handled via VillageIntegrity or fallback)
            if (villageIntegrity != null && villageIntegrity.IsDestroyed)
            {
                TriggerLose("Desa runtuh! Api melalap habis pemukiman warga.");
                return;
            }

            // 2. Forest Habitat Loss (>= 60% scorched, GDD 10.13)
            if (_totalForestCells > 0)
            {
                int scorchedForest = 0;
                for (int x = 0; x < _grid.Width; x++)
                {
                    for (int z = 0; z < _grid.Height; z++)
                    {
                        if (_grid.GetCellType(x, z) == CellType.Forest && _grid.GetHeat(x, z) >= fireTuning.scorchedThreshold)
                        {
                            scorchedForest++;
                        }
                    }
                }

                float scorchedPercent = (float)scorchedForest / _totalForestCells;
                if (scorchedPercent >= fireTuning.habitatLossLimit)
                {
                    TriggerLose($"Hutan habitat hilang! Lebih dari {Mathf.RoundToInt(fireTuning.habitatLossLimit * 100)}% cagar alam hangus terbakar.");
                    return;
                }
            }
        }

        private void HandleProtectedCellLost(GridCoord coord, CellType type)
        {
            if (!IsGameActive) return;

            if (type == CellType.Village)
            {
                TriggerLose("Desa runtuh! Api melalap pemukiman warga.");
            }
        }

        private void HandleCellExtinguished(GridCoord coord)
        {
            _extinguishedByPlayer++;
        }

        public void TriggerWin()
        {
            if (!IsGameActive) return;
            IsGameActive = false;
            HasWon = true;

            if (simulator != null) simulator.IsRunning = false;
            if (ignitionDirector != null) ignitionDirector.IsActive = false;

            Debug.Log("<color=green>[GameManager] MENANG! Hujan turun, desa dan cagar alam berhasil dilestarikan!</color>");

            var result = ScoreCalculator.CalculateScore(_grid, villageIntegrity, WildlifeManager.Instance, _extinguishedByPlayer, true, "Hujan turun. Desa dan cagar alam selamat!");
            SaveBestScore(result.totalScore, result.stars);

            GameEvents.TriggerLevelEnded(true, "Hujan turun. Desa dan cagar alam selamat!");
        }

        public void TriggerLose(string reason)
        {
            if (!IsGameActive) return;
            IsGameActive = false;
            HasLost = true;

            if (simulator != null) simulator.IsRunning = false;
            if (ignitionDirector != null) ignitionDirector.IsActive = false;

            Debug.Log("<color=red>[GameManager] KALAH: " + reason + "</color>");

            var result = ScoreCalculator.CalculateScore(_grid, villageIntegrity, WildlifeManager.Instance, _extinguishedByPlayer, false, reason);

            GameEvents.TriggerLevelEnded(false, reason);
        }

        private void SaveBestScore(int score, int stars)
        {
            int bestScore = PlayerPrefs.GetInt("BestScore", 0);
            if (score > bestScore)
            {
                PlayerPrefs.SetInt("BestScore", score);
            }
            int bestStars = PlayerPrefs.GetInt("BestStars", 0);
            if (stars > bestStars)
            {
                PlayerPrefs.SetInt("BestStars", stars);
            }
            PlayerPrefs.Save();
        }

        private void FindComponentsIfMissing()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (ignitionDirector == null) ignitionDirector = Object.FindAnyObjectByType<IgnitionDirector>();
            if (villageIntegrity == null) villageIntegrity = Object.FindAnyObjectByType<VillageIntegrity>();
            if (rainEvent == null) rainEvent = Object.FindAnyObjectByType<RainEvent>();
            if (gridView == null) gridView = Object.FindAnyObjectByType<GridView>();
            if (player == null) player = Object.FindAnyObjectByType<PlayerController>();
            if (toolController == null) toolController = Object.FindAnyObjectByType<ToolController>();
            if (waterTank == null) waterTank = Object.FindAnyObjectByType<WaterTank>();
        }
    }
}
