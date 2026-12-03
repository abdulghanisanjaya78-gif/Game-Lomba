using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Player;
using ApiDiBawahTanah.Companion;
using ApiDiBawahTanah.Village;
using ApiDiBawahTanah.Buffs;
using ApiDiBawahTanah.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ApiDiBawahTanah.Testing
{
    /// <summary>
    /// Full-featured runtime Playtest AI Bot for Api Di Bawah Tanah.
    /// - Press [F8] anytime (or toggle from DevTools) to let the bot play automatically.
    /// - Supports 2 modes:
    ///   1. TacticalFull: Uses Hose [1], strategic Village/Forest Trenches [2], Dog [F],
    ///      Water Ultimate [Q], Item Pickups, Smart Card Draft picking, and Explosive Fire defusal.
    ///   2. FairBaseline: Hose + Dog only (no Trenches, no [Q] Ultimate) for lower-bound stress testing.
    /// - Supports Single Live Playtest or 3-Session Batch Benchmark with full telemetry log output.
    /// </summary>
    public class PlaytestBotController : MonoBehaviour
    {
        public static PlaytestBotController Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlaytestBotController>() != null) return;
            var go = new GameObject("System_PlaytestBotController");
            DontDestroyOnLoad(go);
            go.AddComponent<PlaytestBotController>();
        }

        public enum BotMode
        {
            TacticalFull = 0,
            FairBaseline = 1
        }

        private enum Objective
        {
            None,
            DefuseExplosive,
            Spray,
            Refill,
            DigTrench,
            Probe,
            WaitDog,
            PickupItem
        }

        public bool IsBotActive { get; private set; }
        public bool IsBatchRunning { get; private set; }
        public BotMode Mode { get; set; } = BotMode.TacticalFull;
        public float BotTimeScale { get; set; } = 1f;
        public string CurrentActionLabel { get; private set; } = "Siaga";
        public string LastBatchSummary { get; private set; } = string.Empty;
        public string LogFilePath => _logPath;

        // Live session stats
        public int ExtinguishedCount => _extinguishedCount;
        public int TrenchesDugCount => _trenchesDugCount;
        public int UltCastsCount => _ultCastsCount;
        public int ExplosiveDefusedCount => _explosiveDefusedCount;
        public int CardsPickedCount => _cardsPickedCount;
        public int DogCallsCount => _dogCallsCount;
        public int RefillsCount => _refillsCount;
        public int BatchSessionIndex => _batchSessionIndex;
        public int BatchTotalSessions => _batchTotalSessions;
        public int BatchWins => _batchWins;

        private const float DecisionInterval = 0.22f;
        private const float ProbeSprayDuration = 0.30f;
        private const int MaxZoneProbes = 15;
        private const float StuckTimeout = 1.4f;
        private const int MaxStuckPerTarget = 3;

        private GameManager _gm;
        private PlayerController _player;
        private ToolController _tools;
        private WaterTank _tank;
        private FireSimulator _sim;
        private DogCompanion _dog;
        private VillageIntegrity _village;
        private FireTuning _tuning;
        private float _cellSize = 2.0f;

        // Player-fair knowledge model
        private readonly HashSet<GridCoord> _visibleFires = new HashSet<GridCoord>();
        private readonly HashSet<GridCoord> _badCells = new HashSet<GridCoord>();
        private readonly Queue<GridCoord> _probeQueue = new Queue<GridCoord>();
        private bool _hasDogZone;
        private float _dogZoneExpiresAt;
        private GridCoord _probeCell;
        private bool _hasProbeCell;
        private float _probeSprayTimer;
        private bool _probeEngaged;

        // Objective & navigation
        private Objective _objective = Objective.None;
        private GridCoord _objectiveCell = new GridCoord(-1, -1);
        private bool _objectiveIsVillage;
        private float _decisionTimer;
        private List<GridCoord> _path;
        private int _pathIndex;
        private GridCoord _pathGoal;
        private bool _hasPath;
        private float _bestDistToGoal = float.MaxValue;
        private float _stuckTimer;
        private int _stuckCount;
        private Vector3 _sidestepDir;
        private float _sidestepTimer;
        private int _sidestepSign = 1;
        private bool _wasRefilling;
        private float _cardPickUnscaledTimer;
        private float _trenchSearchCooldown;

        // Session & batch tracking
        private int _extinguishedCount;
        private int _trenchesDugCount;
        private int _ultCastsCount;
        private int _explosiveDefusedCount;
        private int _cardsPickedCount;
        private int _dogCallsCount;
        private int _refillsCount;
        private int _peakBurning;
        private float _peakBurningTime;
        private float _nextTimelineLog;

        private int _batchTotalSessions = 3;
        private int _batchSessionIndex;
        private int _batchWins;
        private int _baseSeed = 1337;
        private bool _endHandled;
        private bool _pendingNextBatchSession;
        private float _pendingBatchDelay;
        private string _lastEndReason = string.Empty;
        private string _logPath = string.Empty;

        // Compact Status HUD Pill
        private GameObject _hudPillRoot;
        private TextMeshProUGUI _hudHeaderText;
        private TextMeshProUGUI _hudActionText;
        private TextMeshProUGUI _hudStatsText;
        private TextMeshProUGUI _hudSpeedBtnText;
        private TextMeshProUGUI _hudModeBtnText;
        private float _hudRefreshTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += HandleLevelStarted;
            GameEvents.OnLevelEnded += HandleLevelEnded;
            GameEvents.OnCellIgnitedVisible += HandleCellIgnitedVisible;
            GameEvents.OnCellExtinguished += HandleCellExtinguished;
            GameEvents.OnDogAreaMarked += HandleDogAreaMarked;
            GameEvents.OnTrenchCreated += HandleTrenchCreated;
            GameEvents.OnExplosiveFireDefused += HandleExplosiveDefused;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= HandleLevelStarted;
            GameEvents.OnLevelEnded -= HandleLevelEnded;
            GameEvents.OnCellIgnitedVisible -= HandleCellIgnitedVisible;
            GameEvents.OnCellExtinguished -= HandleCellExtinguished;
            GameEvents.OnDogAreaMarked -= HandleDogAreaMarked;
            GameEvents.OnTrenchCreated -= HandleTrenchCreated;
            GameEvents.OnExplosiveFireDefused -= HandleExplosiveDefused;

            if (_player != null) _player.ExternalBotControl = false;
        }

        private void Start()
        {
            RebindRefs();
        }

        public void ToggleBot()
        {
            if (IsBotActive) StopBot();
            else StartSingleBot(BotTimeScale > 0f ? BotTimeScale : 1f);
        }

        public void StartSingleBot(float timeScale = 1f)
        {
            IsBatchRunning = false;
            BotTimeScale = Mathf.Clamp(timeScale, 0.5f, 8f);
            ActivateBotCommon();
            GameEvents.TriggerWarningToast($"Playtest Bot AKTIF ({Mode}, {BotTimeScale:0.#}x) — Tekan [F8] untuk stop");
        }

        public void StartBatchPlaytest(int sessionCount = 3, float timeScale = 4f)
        {
            RebindRefs();
            _batchTotalSessions = Mathf.Max(1, sessionCount);
            _batchSessionIndex = 0;
            _batchWins = 0;
            IsBatchRunning = true;
            BotTimeScale = Mathf.Clamp(timeScale, 1f, 8f);
            LastBatchSummary = string.Empty;

            if (_gm != null && _gm.CurrentLevelData != null)
            {
                _baseSeed = _gm.CurrentLevelData.seed;
            }

            InitBatchLogFile();
            ActivateBotCommon();

            if (_gm != null)
            {
                if (_gm.CurrentLevelData != null) _gm.CurrentLevelData.seed = _baseSeed;
                _gm.StartLevel();
                ScanInitialVisibleFires();
            }

            GameEvents.TriggerWarningToast($"Batch Playtest {sessionCount} sesi dimulai ({BotTimeScale:0.#}x)...");
        }

        public void StopBot()
        {
            IsBotActive = false;
            IsBatchRunning = false;
            _pendingNextBatchSession = false;
            CurrentActionLabel = "Nonaktif";

            if (_player != null)
            {
                _player.ExternalBotControl = false;
                _player.ApplyBotMovement(Vector3.zero, false, Vector3.zero, false, 0f);
            }
            _tools?.StopSpraying();

            if (Time.timeScale > 1.05f && !CardDraftUI.IsOpen && (PauseMenuUI.Instance == null || !PauseMenuUI.Instance.IsPaused))
            {
                Time.timeScale = 1f;
                BotTimeScale = 1f;
            }

            if (_hudPillRoot != null) _hudPillRoot.SetActive(false);
        }

        private void ActivateBotCommon()
        {
            RebindRefs();

            if (MainMenuUI.Instance != null && MainMenuUI.Instance.IsMenuOpen)
            {
                MainMenuUI.Instance.StartGame();
            }
            if (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused)
            {
                PauseMenuUI.Instance.ResumeGame();
            }
            if (TutorialDirector.Instance != null && TutorialDirector.Instance.IsTutorialActive)
            {
                TutorialDirector.Instance.SkipTutorial();
            }

            ResetSessionState();
            ScanInitialVisibleFires();
            IsBotActive = true;

            if (_player != null) _player.ExternalBotControl = true;
            if (Time.timeScale <= 0f || !Mathf.Approximately(Time.timeScale, BotTimeScale))
            {
                Time.timeScale = BotTimeScale;
            }

            EnsureStatusHudPill();
            RefreshStatusHudPill();
        }

        private void RebindRefs()
        {
            if (_gm == null) _gm = GameManager.Instance != null ? GameManager.Instance : FindAnyObjectByType<GameManager>();
            if (_player == null) _player = FindAnyObjectByType<PlayerController>();
            if (_tools == null) _tools = _player != null ? _player.ToolController : FindAnyObjectByType<ToolController>();
            if (_tank == null) _tank = FindAnyObjectByType<WaterTank>();
            if (_sim == null) _sim = _gm != null && _gm.Simulator != null ? _gm.Simulator : FindAnyObjectByType<FireSimulator>();
            if (_dog == null) _dog = DogCompanion.Instance != null ? DogCompanion.Instance : FindAnyObjectByType<DogCompanion>();
            if (_village == null) _village = FindAnyObjectByType<VillageIntegrity>();
            if (_tuning == null && _sim != null) _tuning = _sim.Tuning;
            if (_tuning == null && _gm != null) _tuning = _gm.CurrentFireTuning;
            if (_tuning != null) _cellSize = _tuning.cellSize;
        }

        private void ResetSessionState()
        {
            _visibleFires.Clear();
            _badCells.Clear();
            _probeQueue.Clear();
            _hasDogZone = false;
            _hasProbeCell = false;
            _probeEngaged = false;
            _objective = Objective.None;
            _objectiveCell = new GridCoord(-1, -1);
            _objectiveIsVillage = false;
            _hasPath = false;
            _path = null;
            _stuckCount = 0;
            _stuckTimer = 0f;
            _sidestepTimer = 0f;
            _wasRefilling = false;
            _decisionTimer = 0f;
            _trenchSearchCooldown = 0f;

            _extinguishedCount = 0;
            _trenchesDugCount = 0;
            _ultCastsCount = 0;
            _explosiveDefusedCount = 0;
            _cardsPickedCount = 0;
            _dogCallsCount = 0;
            _refillsCount = 0;
            _peakBurning = 0;
            _peakBurningTime = 0f;
            _nextTimelineLog = 30f;
            _endHandled = false;
            _lastEndReason = string.Empty;
            CurrentActionLabel = "Memindai medan";
        }

        private void ScanInitialVisibleFires()
        {
            if (_sim == null || _sim.Grid == null) return;
            var grid = _sim.Grid;
            float burn = _tuning != null ? _tuning.burningThreshold : 0.70f;
            float scorch = _tuning != null ? _tuning.scorchedThreshold : 1.0f;
            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    float h = grid.GetHeat(x, z);
                    if (h >= burn && h < scorch)
                    {
                        _visibleFires.Add(new GridCoord(x, z));
                    }
                }
            }
        }

        private void HandleLevelStarted()
        {
            RebindRefs();
            if (!IsBotActive) return;

            if (TutorialDirector.Instance != null && TutorialDirector.Instance.IsTutorialActive)
            {
                TutorialDirector.Instance.SkipTutorial();
            }

            ResetSessionState();
            ScanInitialVisibleFires();
            if (_player != null) _player.ExternalBotControl = true;
            Time.timeScale = BotTimeScale;
        }

        private void HandleLevelEnded(bool won, string reason)
        {
            _lastEndReason = won ? "Menang" : reason;
        }

        private void HandleCellIgnitedVisible(GridCoord coord)
        {
            if (!IsBotActive) return;
            _visibleFires.Add(coord);
        }

        private void HandleCellExtinguished(GridCoord coord)
        {
            if (!IsBotActive) return;
            _visibleFires.Remove(coord);
            float rainAt = _tuning != null ? _tuning.sessionDuration : 480f;
            if (_gm != null && _gm.IsGameActive && _gm.SessionTime < rainAt)
            {
                _extinguishedCount++;
            }
        }

        private void HandleDogAreaMarked(GridCoord coord, int radius, float duration)
        {
            if (!IsBotActive) return;
            _hasDogZone = true;
            _dogZoneExpiresAt = (_gm != null ? _gm.SessionTime : 0f) + duration;
            _hasProbeCell = false;
            _probeEngaged = false;
            BuildProbeQueue(coord, radius);
        }

        private void HandleTrenchCreated(GridCoord coord)
        {
            if (!IsBotActive) return;
            _trenchesDugCount++;
        }

        private void HandleExplosiveDefused(GridCoord coord)
        {
            if (!IsBotActive) return;
            _explosiveDefusedCount++;
        }

        private void Update()
        {
            if (WasTogglePressed())
            {
                ToggleBot();
            }

            if (!IsBotActive) return;
            RebindRefs();
            if (_gm == null || _player == null || _sim == null || _sim.Grid == null) return;

            if (_player.ExternalBotControl != true) _player.ExternalBotControl = true;

            // Keep bot speed applied when not paused by modal
            bool modalPause = CardDraftUI.IsOpen
                              || (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused)
                              || (MainMenuUI.Instance != null && MainMenuUI.Instance.IsMenuOpen);
            if (!modalPause && Mathf.Abs(Time.timeScale - BotTimeScale) > 0.05f)
            {
                Time.timeScale = BotTimeScale;
            }

            // Smart Buff Card Draft Picker
            if (CardDraftUI.IsOpen && CardDraftDirector.Instance != null && CardDraftDirector.Instance.IsDraftActive)
            {
                _cardPickUnscaledTimer += Time.unscaledDeltaTime;
                if (_cardPickUnscaledTimer >= 0.25f)
                {
                    _cardPickUnscaledTimer = 0f;
                    int bestIdx = ChooseBestDraftCardIndex(CardDraftDirector.Instance.CurrentChoices);
                    CardDraftDirector.Instance.PickCard(bestIdx);
                    _cardsPickedCount++;
                }
                return;
            }
            _cardPickUnscaledTimer = 0f;

            // Batch next-session transition
            if (_pendingNextBatchSession)
            {
                _pendingBatchDelay -= Time.unscaledDeltaTime;
                if (_pendingBatchDelay <= 0f)
                {
                    _pendingNextBatchSession = false;
                    StartNextBatchSession();
                }
                return;
            }

            if (!_gm.IsGameActive)
            {
                if (!_endHandled)
                {
                    _endHandled = true;
                    HandleSessionFinished();
                }
                return;
            }

            if (Time.timeScale <= 0f) return;

            float dt = Time.deltaTime;
            if (_trenchSearchCooldown > 0f) _trenchSearchCooldown -= dt;

            TrackSessionTelemetry();

            if (_hasDogZone && _gm.SessionTime > _dogZoneExpiresAt)
            {
                _hasDogZone = false;
                _probeQueue.Clear();
                _hasProbeCell = false;
                _probeEngaged = false;
                if (_objective == Objective.Probe) _objective = Objective.None;
            }

            _decisionTimer -= dt;
            if (_decisionTimer <= 0f)
            {
                _decisionTimer = DecisionInterval;
                DecideNextObjective();
            }

            ExecuteObjective(dt);

            _hudRefreshTimer += Time.unscaledDeltaTime;
            if (_hudRefreshTimer >= 0.20f)
            {
                _hudRefreshTimer = 0f;
                RefreshStatusHudPill();
            }
        }

        private void TrackSessionTelemetry()
        {
            int burningNow = CountActiveSurfaceFires();
            if (burningNow > _peakBurning)
            {
                _peakBurning = burningNow;
                _peakBurningTime = _gm.SessionTime;
            }

            if (IsBatchRunning && _gm.SessionTime >= _nextTimelineLog)
            {
                _nextTimelineLog += 30f;
                float hp = _village != null ? _village.CurrentIntegrity : 100f;
                float water = _tank != null ? _tank.CurrentWater : 0f;
                WriteBatchLog($"[t={_gm.SessionTime:F0}s] terbakar={burningNow} | desa={hp:F0}% | air={water:F0} | padam={_extinguishedCount} | parit={_trenchesDugCount} | ult={_ultCastsCount}");
            }
        }

        private void DecideNextObjective()
        {
            var grid = _sim.Grid;
            float water = _tank != null ? _tank.CurrentWater : 0f;
            float maxWater = _tank != null ? Mathf.Max(1f, _tank.MaxWater) : 150f;
            bool freeWater = StatBuffs.FreeWater || (_tank != null && _tank.DevInfiniteWater);

            // Finish ongoing trench dig cleanly before switching unless emergency explosive fire appears
            bool diggingNow = _tools != null && _tools.IsActionInProgress && _objective == Objective.DigTrench;

            // 1. EMERGENCY: Api Letup armed -> sprint to defuse before 5.5s eruption!
            var expDir = ExplosiveFireDirector.Instance;
            if (Mode == BotMode.TacticalFull && expDir != null && expDir.HasActiveArmedFire)
            {
                if (!freeWater && water < 8f)
                {
                    SetObjective(Objective.Refill, FindNearestCanalBankCell(), "Isi air darurat (Letup)");
                    return;
                }
                SetObjective(Objective.DefuseExplosive, expDir.ArmedCoord, $"Jinakkan Api Letup {expDir.ArmedCoord}");
                return;
            }

            if (diggingNow) return;

            // 2. WATER ULTIMATE [Q]: Blast dense fire cluster immediately
            if (Mode == BotMode.TacticalFull && WaterUltimateController.Instance != null && WaterUltimateController.Instance.IsReady)
            {
                if (TryFindBestUltimateTarget(out GridCoord ultCell))
                {
                    Vector3 aimWorld = CellCenter(ultCell);
                    if (WaterUltimateController.Instance.TryCastAtWorldPoint(aimWorld, true))
                    {
                        _ultCastsCount++;
                        CurrentActionLabel = $"Lempar Bom Air [Q] -> {ultCell}";
                    }
                }
            }

            // 3. Low Water -> Refill at nearest river bank
            bool sprayingVillage = _objective == Objective.Spray && _objectiveIsVillage;
            if (!freeWater && water < 32f && !(sprayingVillage && water > 10f))
            {
                SetObjective(Objective.Refill, FindNearestCanalBankCell(), "Isi ulang tangki di Sungai");
                return;
            }

            // 4. Village burning (Highest fire priority)
            GridCoord villageFire = FindBestSurfaceFire(villageOnly: true);
            if (villageFire.x >= 0)
            {
                SetObjective(Objective.Spray, villageFire, $"Padamkan Api Desa {villageFire}", isVillage: true);
                return;
            }

            // 5. Pickup nearby supply item (Coffee / Jerrycan) if helpful and close
            var spawner = ItemPickupSpawner.Instance;
            if (Mode == BotMode.TacticalFull && spawner != null && spawner.ActivePickup != null)
            {
                Vector3 itemPos = spawner.ActivePickup.transform.position;
                float distCells = Vector3.Distance(_player.transform.position, itemPos) / _cellSize;
                if (distCells <= 10f || (!freeWater && water < maxWater * 0.55f))
                {
                    GridCoord itemCoord = new GridCoord(
                        Mathf.Clamp(Mathf.RoundToInt(itemPos.x / _cellSize), 0, grid.Width - 1),
                        Mathf.Clamp(Mathf.RoundToInt(itemPos.z / _cellSize), 0, grid.Height - 1));
                    if (!_badCells.Contains(itemCoord))
                    {
                        SetObjective(Objective.PickupItem, itemCoord, "Ambil Item Suplai");
                        return;
                    }
                }
            }

            // 6. Nearest prioritized surface fire (Village-adjacent / Forest-adjacent / closest)
            GridCoord openFire = FindBestSurfaceFire(villageOnly: false);
            if (openFire.x >= 0)
            {
                SetObjective(Objective.Spray, openFire, $"Padamkan Api {openFire}");
                return;
            }

            // 7. Strategic Trench digging at Village / Forest perimeter (TacticalFull only)
            if (Mode == BotMode.TacticalFull && _trenchSearchCooldown <= 0f && _tools != null && _tools.TrenchCharges >= 2)
            {
                GridCoord trenchSpot = FindStrategicTrenchCell();
                if (trenchSpot.x >= 0)
                {
                    SetObjective(Objective.DigTrench, trenchSpot, $"Gali Parit Sekat {trenchSpot}");
                    return;
                }
                _trenchSearchCooldown = 6f;
            }

            // 8. Probe Dog-marked 5x5 underground zone
            if (_hasDogZone && _probeQueue.Count > 0)
            {
                SetObjective(Objective.Probe, _probeQueue.Peek(), "Periksa zona Anjing [F]");
                return;
            }

            // 9. Call Dog [F] to sniff hidden embers
            if (_dog != null && _dog.IsReady)
            {
                _dog.CallDog();
                _dogCallsCount++;
                _objective = Objective.WaitDog;
                _hasPath = false;
                CurrentActionLabel = "Panggil Anjing Pelacak [F]";
                return;
            }

            // 10. Top up water when idle
            if (!freeWater && water < maxWater * 0.85f)
            {
                SetObjective(Objective.Refill, FindNearestCanalBankCell(), "Isi tangki (Idle)");
                return;
            }

            _objective = Objective.None;
            _hasPath = false;
            CurrentActionLabel = "Patroli Siaga";
        }

        private void SetObjective(Objective obj, GridCoord cell, string label, bool isVillage = false)
        {
            if (_objective != obj || _objectiveCell != cell)
            {
                _objective = obj;
                _objectiveCell = cell;
                _objectiveIsVillage = isVillage;
                _hasPath = false;
                _stuckCount = 0;
                _stuckTimer = 0f;
                _sidestepTimer = 0f;
            }
            CurrentActionLabel = label;
        }

        private void ExecuteObjective(float dt)
        {
            switch (_objective)
            {
                case Objective.None:
                case Objective.WaitDog:
                    _tools?.StopSpraying();
                    _player.ApplyBotMovement(Vector3.zero, false, Vector3.zero, false, dt);
                    return;

                case Objective.Refill:
                    ExecuteRefill(dt);
                    return;

                case Objective.DefuseExplosive:
                    ExecuteDefuseExplosive(dt);
                    return;

                case Objective.Spray:
                    ExecuteSpray(dt);
                    return;

                case Objective.DigTrench:
                    ExecuteDigTrench(dt);
                    return;

                case Objective.Probe:
                    ExecuteProbe(dt);
                    return;

                case Objective.PickupItem:
                    ExecutePickupItem(dt);
                    return;
            }
        }

        private void ExecuteRefill(float dt)
        {
            if (_objectiveCell.x < 0)
            {
                _objective = Objective.None;
                _player.ApplyBotMovement(Vector3.zero, false, Vector3.zero, false, dt);
                return;
            }

            _tools?.StopSpraying();
            float maxWater = _tank != null ? Mathf.Max(1f, _tank.MaxWater) : 150f;
            bool atBank = _tank != null && _tank.IsNearCanal;

            if (atBank || MoveToCell(_objectiveCell, dt, allowSprint: true))
            {
                _player.ApplyBotMovement(Vector3.zero, false, Vector3.zero, false, dt);
                if (_tank != null && _tank.CurrentWater >= maxWater * 0.94f)
                {
                    if (_wasRefilling) { _refillsCount++; _wasRefilling = false; }
                    _objective = Objective.None;
                    _hasPath = false;
                }
                else
                {
                    _wasRefilling = true;
                }
            }
            else
            {
                _wasRefilling = false;
            }
        }

        private void ExecuteDefuseExplosive(float dt)
        {
            var expDir = ExplosiveFireDirector.Instance;
            if (expDir == null || !expDir.HasActiveArmedFire)
            {
                _tools?.StopSpraying();
                _objective = Objective.None;
                _player.ApplyBotMovement(Vector3.zero, false, Vector3.zero, false, dt);
                return;
            }

            _objectiveCell = expDir.ArmedCoord;
            Vector3 targetPos = CellCenter(_objectiveCell);
            float distCells = HorizontalDistance(_player.transform.position, targetPos) / _cellSize;
            float maxRange = _tools != null ? Mathf.Max(1.6f, _tools.GetCurrentHoseRange() - 0.35f) : 3.2f;

            if (_tools != null && _tools.CurrentTool != ToolController.ToolType.Water)
            {
                _tools.SelectTool(ToolController.ToolType.Water);
            }

            if (distCells > maxRange)
            {
                _tools?.StopSpraying();
                MoveToCell(_objectiveCell, dt, allowSprint: true);
                return;
            }

            bool sprayed = _tools != null && _tools.TrySprayHose(_objectiveCell, _sim.Grid, _player.transform.position, _cellSize, dt, targetPos);
            _player.ApplyBotMovement(Vector3.zero, false, targetPos, sprayed, dt);
        }

        private void ExecuteSpray(float dt)
        {
            var grid = _sim.Grid;
            if (_objectiveCell.x < 0 || !grid.IsValidCoord(_objectiveCell))
            {
                _tools?.StopSpraying();
                _objective = Objective.None;
                _player.ApplyBotMovement(Vector3.zero, false, Vector3.zero, false, dt);
                return;
            }

            float heat = grid.GetHeat(_objectiveCell);
            float scorch = _tuning != null ? _tuning.scorchedThreshold : 1.0f;
            float smolder = _tuning != null ? _tuning.smolderingThreshold : 0.20f;
            if (heat < smolder || heat >= scorch)
            {
                _tools?.StopSpraying();
                _visibleFires.Remove(_objectiveCell);
                _objective = Objective.None;
                _hasPath = false;
                _player.ApplyBotMovement(Vector3.zero, false, Vector3.zero, false, dt);
                return;
            }

            if (_tools != null && _tools.CurrentTool != ToolController.ToolType.Water)
            {
                _tools.SelectTool(ToolController.ToolType.Water);
            }

            Vector3 targetPos = CellCenter(_objectiveCell);
            float distCells = HorizontalDistance(_player.transform.position, targetPos) / _cellSize;
            float maxRange = _tools != null ? Mathf.Max(1.6f, _tools.GetCurrentHoseRange() - 0.35f) : 3.2f;

            if (distCells > maxRange)
            {
                _tools?.StopSpraying();
                MoveToCell(_objectiveCell, dt, allowSprint: true);
                return;
            }

            bool freeWater = StatBuffs.FreeWater || (_tank != null && _tank.DevInfiniteWater);
            if (!freeWater && (_tank == null || _tank.CurrentWater <= 0.05f))
            {
                _tools?.StopSpraying();
                _objective = Objective.None;
                _player.ApplyBotMovement(Vector3.zero, false, Vector3.zero, false, dt);
                return;
            }

            bool sprayed = _tools.TrySprayHose(_objectiveCell, grid, _player.transform.position, _cellSize, dt, targetPos);
            _player.ApplyBotMovement(Vector3.zero, false, targetPos, sprayed, dt);
        }

        private void ExecuteDigTrench(float dt)
        {
            var grid = _sim.Grid;
            if (_tools == null || _objectiveCell.x < 0 || !grid.IsValidCoord(_objectiveCell))
            {
                _objective = Objective.None;
                _player.ApplyBotMovement(Vector3.zero, false, Vector3.zero, false, dt);
                return;
            }

            if (_tools.IsActionInProgress)
            {
                _player.ApplyBotMovement(Vector3.zero, false, CellCenter(_objectiveCell), false, dt);
                return;
            }

            CellType ct = grid.GetCellType(_objectiveCell);
            float burn = _tuning != null ? _tuning.burningThreshold : 0.70f;
            if (ct != CellType.Ground || grid.GetHeat(_objectiveCell) >= burn || _tools.TrenchCharges <= 0)
            {
                _objective = Objective.None;
                _hasPath = false;
                _player.ApplyBotMovement(Vector3.zero, false, Vector3.zero, false, dt);
                return;
            }

            GridCoord pCoord = _player.CurrentGridCoord;
            float cellDist = pCoord.DistanceTo(_objectiveCell);
            int maxToolRange = _tuning != null ? _tuning.toolRange : 3;

            if (cellDist > Mathf.Max(1, maxToolRange - 1) || cellDist < 0.25f)
            {
                // Stand adjacent (not on top of the exact tile or out of range)
                GridCoord standSpot = FindAdjacentWalkable(_objectiveCell);
                if (standSpot.x < 0)
                {
                    _badCells.Add(_objectiveCell);
                    _objective = Objective.None;
                    return;
                }
                MoveToCell(standSpot, dt, allowSprint: false);
                return;
            }

            _tools.StopSpraying();
            _tools.SelectTool(ToolController.ToolType.Trench);
            Vector3 targetPos = CellCenter(_objectiveCell);
            _player.ApplyBotMovement(Vector3.zero, false, targetPos, false, dt);
            bool started = _tools.TryUseTool(_objectiveCell, grid, _player.transform.position, _cellSize);
            if (!started)
            {
                _badCells.Add(_objectiveCell);
                _objective = Objective.None;
                _trenchSearchCooldown = 6f;
            }
        }

        private void ExecuteProbe(float dt)
        {
            var grid = _sim.Grid;
            if (!_hasDogZone || _probeQueue.Count == 0)
            {
                _tools?.StopSpraying();
                _objective = Objective.None;
                _hasProbeCell = false;
                _player.ApplyBotMovement(Vector3.zero, false, Vector3.zero, false, dt);
                return;
            }

            if (!_hasProbeCell)
            {
                _probeCell = _probeQueue.Peek();
                _hasProbeCell = true;
                _probeSprayTimer = 0f;
                _probeEngaged = false;
            }

            if (!grid.IsValidCoord(_probeCell))
            {
                _probeQueue.Dequeue();
                _hasProbeCell = false;
                return;
            }

            if (_tools != null && _tools.CurrentTool != ToolController.ToolType.Water)
            {
                _tools.SelectTool(ToolController.ToolType.Water);
            }

            Vector3 targetPos = CellCenter(_probeCell);
            float distCells = HorizontalDistance(_player.transform.position, targetPos) / _cellSize;
            float maxRange = _tools != null ? Mathf.Max(1.6f, _tools.GetCurrentHoseRange() - 0.35f) : 3.2f;

            if (distCells > maxRange)
            {
                _tools?.StopSpraying();
                MoveToCell(_probeCell, dt, allowSprint: true);
                return;
            }

            bool freeWater = StatBuffs.FreeWater || (_tank != null && _tank.DevInfiniteWater);
            if (!freeWater && (_tank == null || _tank.CurrentWater <= 0.05f))
            {
                _tools?.StopSpraying();
                _objective = Objective.None;
                _player.ApplyBotMovement(Vector3.zero, false, Vector3.zero, false, dt);
                return;
            }

            bool sprayed = _tools.TrySprayHose(_probeCell, grid, _player.transform.position, _cellSize, dt, targetPos);
            _player.ApplyBotMovement(Vector3.zero, false, targetPos, sprayed, dt);
            _probeSprayTimer += dt;

            float smolder = _tuning != null ? _tuning.smolderingThreshold : 0.20f;
            if (_probeEngaged)
            {
                if (grid.GetHeat(_probeCell) < smolder)
                {
                    _tools?.StopSpraying();
                    _probeQueue.Clear();
                    _hasDogZone = false;
                    _hasProbeCell = false;
                    _probeEngaged = false;
                    _objective = Objective.None;
                    _hasPath = false;
                }
                return;
            }

            if (_probeSprayTimer >= ProbeSprayDuration)
            {
                if (grid.GetHeat(_probeCell) >= smolder)
                {
                    _probeEngaged = true;
                }
                else
                {
                    _probeQueue.Dequeue();
                    _hasProbeCell = false;
                    _tools?.StopSpraying();
                    if (_probeQueue.Count == 0)
                    {
                        _hasDogZone = false;
                        _objective = Objective.None;
                        _hasPath = false;
                    }
                }
            }
        }

        private void ExecutePickupItem(float dt)
        {
            var spawner = ItemPickupSpawner.Instance;
            if (spawner == null || spawner.ActivePickup == null)
            {
                _objective = Objective.None;
                _player.ApplyBotMovement(Vector3.zero, false, Vector3.zero, false, dt);
                return;
            }

            Vector3 itemWorld = spawner.ActivePickup.transform.position;
            if (HorizontalDistance(_player.transform.position, itemWorld) <= 1.0f)
            {
                _player.ApplyBotMovement(Vector3.zero, false, itemWorld, false, dt);
                return;
            }

            MoveToCell(_objectiveCell, dt, allowSprint: true);
        }

        // ─── Tactical Query Helpers ──────────────────────────────────────────

        private GridCoord FindBestSurfaceFire(bool villageOnly)
        {
            var grid = _sim.Grid;
            Vector3 pp = _player.transform.position;
            float burn = _tuning != null ? _tuning.burningThreshold : 0.70f;
            float scorch = _tuning != null ? _tuning.scorchedThreshold : 1.0f;

            GridCoord best = new GridCoord(-1, -1);
            float bestScore = float.MinValue;

            foreach (var c in _visibleFires)
            {
                if (!grid.IsValidCoord(c) || _badCells.Contains(c)) continue;
                CellType ct = grid.GetCellType(c);
                if (villageOnly && ct != CellType.Village) continue;

                float h = grid.GetHeat(c);
                if (h < burn || h >= scorch) continue;

                float distM = HorizontalDistance(pp, CellCenter(c));
                float urgency = 0f;
                if (ct == CellType.Village) urgency += 90f;
                else if (ct == CellType.Forest) urgency += 45f;
                else if (c.x >= MapLayoutData.VillageMinX - 3 && c.z <= MapLayoutData.VillageMaxZ + 3) urgency += 35f;

                float score = urgency + (h * 20f) - distM;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }

            return best;
        }

        private bool TryFindBestUltimateTarget(out GridCoord bestCenter)
        {
            bestCenter = new GridCoord(-1, -1);
            var grid = _sim.Grid;
            int maxRange = _tuning != null ? _tuning.waterUltimateRangeCells : 10;
            int radius = Mathf.Clamp(Mathf.RoundToInt(StatBuffs.Mod(BuffStat.UltimateRadiusBonus, _tuning != null ? _tuning.waterUltimateRadiusCells : 2)), 1, 4);
            float burn = _tuning != null ? _tuning.burningThreshold : 0.70f;
            float scorch = _tuning != null ? _tuning.scorchedThreshold : 1.0f;

            GridCoord pCoord = _player.CurrentGridCoord;
            float bestScore = 0f;

            foreach (var cand in _visibleFires)
            {
                if (!grid.IsValidCoord(cand)) continue;
                float hCenter = grid.GetHeat(cand);
                if (hCenter < burn || hCenter >= scorch) continue;
                if (pCoord.DistanceTo(cand) > maxRange) continue;

                float clusterScore = 0f;
                int fireCount = 0;
                for (int dx = -radius; dx <= radius; dx++)
                {
                    for (int dz = -radius; dz <= radius; dz++)
                    {
                        GridCoord n = new GridCoord(cand.x + dx, cand.z + dz);
                        if (!grid.IsValidCoord(n)) continue;
                        float nh = grid.GetHeat(n);
                        if (nh >= burn && nh < scorch)
                        {
                            fireCount++;
                            CellType ct = grid.GetCellType(n);
                            clusterScore += (ct == CellType.Village || ct == CellType.Forest) ? 1.8f : 1.0f;
                        }
                    }
                }

                if (fireCount >= 2 && clusterScore > bestScore)
                {
                    bestScore = clusterScore;
                    bestCenter = cand;
                }
            }

            return bestCenter.x >= 0;
        }

        private GridCoord FindStrategicTrenchCell()
        {
            var grid = _sim.Grid;
            float burn = _tuning != null ? _tuning.burningThreshold : 0.70f;
            GridCoord pCoord = _player.CurrentGridCoord;

            // Priority defense ring just outside Village North/West perimeter (x=17, z=2..14 or z=14, x=18..28)
            var perimeterCandidates = new List<GridCoord>();
            for (int z = 2; z <= 14; z++) perimeterCandidates.Add(new GridCoord(17, z));
            for (int x = 18; x <= 26; x++) perimeterCandidates.Add(new GridCoord(x, 14));
            // Also Forest South/East edge (z=18, x=6..12)
            for (int x = 6; x <= 12; x++) perimeterCandidates.Add(new GridCoord(x, 18));

            GridCoord best = new GridCoord(-1, -1);
            float bestDist = float.MaxValue;

            for (int i = 0; i < perimeterCandidates.Count; i++)
            {
                GridCoord c = perimeterCandidates[i];
                if (!grid.IsValidCoord(c) || _badCells.Contains(c)) continue;
                if (grid.GetCellType(c) != CellType.Ground) continue;
                if (MapLayoutData.DirtRoadCoords.Contains(c)) continue; // keep roads visually neat
                if (grid.GetHeat(c) >= burn) continue;
                if (pCoord.DistanceTo(c) > 12) continue;

                if (FindAdjacentWalkable(c).x < 0) continue;

                float d = pCoord.DistanceTo(c);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = c;
                }
            }

            return best;
        }

        private GridCoord FindNearestCanalBankCell()
        {
            var grid = _sim.Grid;
            GridCoord pc = CurrentCell();
            GridCoord best = new GridCoord(-1, -1);
            float bestD = float.MaxValue;

            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    if (grid.GetCellType(x, z) != CellType.Canal) continue;
                    for (int i = 0; i < GridCoord.Neighbors8.Length; i++)
                    {
                        GridCoord n = new GridCoord(x, z) + GridCoord.Neighbors8[i];
                        if (!grid.IsValidCoord(n) || _badCells.Contains(n)) continue;
                        CellType t = grid.GetCellType(n);
                        if (t == CellType.Canal || t == CellType.Obstacle) continue;
                        float d = (n.x - pc.x) * (n.x - pc.x) + (n.z - pc.z) * (n.z - pc.z);
                        if (d < bestD) { bestD = d; best = n; }
                    }
                }
            }

            return best;
        }

        private GridCoord FindAdjacentWalkable(GridCoord target)
        {
            var grid = _sim.Grid;
            GridCoord pc = CurrentCell();
            GridCoord best = new GridCoord(-1, -1);
            float bestD = float.MaxValue;

            for (int i = 0; i < GridCoord.Cardinals.Length; i++)
            {
                GridCoord n = target + GridCoord.Cardinals[i];
                if (!grid.IsValidCoord(n) || IsBlocked(n) || _badCells.Contains(n)) continue;
                float d = (n.x - pc.x) * (n.x - pc.x) + (n.z - pc.z) * (n.z - pc.z);
                if (d < bestD) { bestD = d; best = n; }
            }
            return best;
        }

        private void BuildProbeQueue(GridCoord center, int radius)
        {
            _probeQueue.Clear();
            var grid = _sim.Grid;
            if (grid == null) return;

            var ordered = new List<GridCoord>();
            if (grid.IsValidCoord(center) && grid.IsFlammable(center)) ordered.Add(center);
            for (int r = 1; r <= Mathf.Max(1, radius); r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                        GridCoord c = new GridCoord(center.x + dx, center.z + dz);
                        if (grid.IsValidCoord(c) && grid.IsFlammable(c)) ordered.Add(c);
                    }
                }
            }

            int count = Mathf.Min(ordered.Count, MaxZoneProbes);
            for (int i = 0; i < count; i++) _probeQueue.Enqueue(ordered[i]);
        }

        private int ChooseBestDraftCardIndex(BuffCardData[] choices)
        {
            if (choices == null || choices.Length == 0) return 0;
            int bestIdx = 0;
            float bestScore = float.MinValue;

            for (int i = 0; i < choices.Length; i++)
            {
                var c = choices[i];
                if (c == null) continue;
                float score = c.isTradeOff ? -1.5f : 2.0f;

                if (c.modifiers != null)
                {
                    for (int m = 0; m < c.modifiers.Length; m++)
                    {
                        var mod = c.modifiers[m];
                        switch (mod.stat)
                        {
                            case BuffStat.HoseHeatPower: score += 4.5f; break;
                            case BuffStat.UltimateChargeRate:
                            case BuffStat.UltimateRadiusBonus: score += 3.8f; break;
                            case BuffStat.HoseRange: score += 3.2f; break;
                            case BuffStat.MoveSpeed: score += mod.multiplier >= 1f ? 2.8f : -1.5f; break;
                            case BuffStat.WaterCapacity: score += mod.multiplier >= 1f ? 2.5f : -1.5f; break;
                            case BuffStat.TrenchMaxCharges:
                            case BuffStat.TrenchDigTime: score += 2.0f; break;
                            default: score += 1.5f; break;
                        }
                    }
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            return bestIdx;
        }

        // ─── BFS Navigation ──────────────────────────────────────────────────

        private bool MoveToCell(GridCoord goal, float dt, bool allowSprint)
        {
            if (!_hasPath || _pathGoal != goal)
            {
                _path = FindPath(CurrentCell(), goal);
                _pathIndex = 0;
                _pathGoal = goal;
                _hasPath = _path != null;
                _bestDistToGoal = float.MaxValue;
                _stuckTimer = 0f;

                if (!_hasPath)
                {
                    _badCells.Add(goal);
                    _objective = Objective.None;
                    _player.ApplyBotMovement(Vector3.zero, false, Vector3.zero, false, dt);
                    return false;
                }
            }

            Vector3 pp = _player.transform.position;
            Vector3 goalPos = CellCenter(goal);
            float distToGoal = HorizontalDistance(pp, goalPos);
            if (distToGoal < 0.55f)
            {
                _player.ApplyBotMovement(Vector3.zero, false, goalPos, false, dt);
                return true;
            }

            bool wantSprint = allowSprint && distToGoal > 7.0f && _player.CurrentStamina > 25f;

            if (_sidestepTimer > 0f)
            {
                _sidestepTimer -= dt;
                _player.ApplyBotMovement(_sidestepDir, false, goalPos, false, dt);
                return false;
            }

            if (_pathIndex >= _path.Count)
            {
                Vector3 directDir = goalPos - pp;
                directDir.y = 0f;
                _player.ApplyBotMovement(directDir, wantSprint, goalPos, false, dt);
                return HorizontalDistance(_player.transform.position, goalPos) < 0.55f;
            }

            Vector3 wp = CellCenter(_path[_pathIndex]);
            Vector3 toWp = wp - pp;
            toWp.y = 0f;
            if (toWp.magnitude < 0.45f)
            {
                _pathIndex++;
                return false;
            }

            _player.ApplyBotMovement(toWp.normalized, wantSprint, wp, false, dt);

            float newDist = HorizontalDistance(_player.transform.position, goalPos);
            if (newDist < _bestDistToGoal - 0.05f)
            {
                _bestDistToGoal = newDist;
                _stuckTimer = 0f;
            }
            else
            {
                _stuckTimer += dt;
                if (_stuckTimer >= StuckTimeout)
                {
                    _stuckTimer = 0f;
                    _stuckCount++;
                    if (_stuckCount >= MaxStuckPerTarget)
                    {
                        _badCells.Add(goal);
                        _objective = Objective.None;
                        _hasPath = false;
                        return false;
                    }

                    Vector3 dir = toWp.normalized;
                    _sidestepDir = new Vector3(-dir.z, 0f, dir.x) * _sidestepSign;
                    _sidestepSign = -_sidestepSign;
                    _sidestepTimer = 1.1f;
                }
            }

            return false;
        }

        private List<GridCoord> FindPath(GridCoord from, GridCoord to)
        {
            var grid = _sim.Grid;
            if (grid == null || !grid.IsValidCoord(from) || !grid.IsValidCoord(to)) return null;

            var prev = new Dictionary<GridCoord, GridCoord>();
            var q = new Queue<GridCoord>();
            q.Enqueue(from);
            prev[from] = from;

            while (q.Count > 0)
            {
                GridCoord cur = q.Dequeue();
                if (cur == to) break;
                for (int i = 0; i < GridCoord.Cardinals.Length; i++)
                {
                    GridCoord n = cur + GridCoord.Cardinals[i];
                    if (!grid.IsValidCoord(n) || prev.ContainsKey(n) || IsBlocked(n)) continue;
                    prev[n] = cur;
                    q.Enqueue(n);
                }
            }

            if (!prev.ContainsKey(to)) return null;
            var path = new List<GridCoord>();
            GridCoord c = to;
            while (!(c == from))
            {
                path.Add(c);
                c = prev[c];
            }
            path.Reverse();
            return path;
        }

        private bool IsBlocked(GridCoord c)
        {
            CellType t = _sim.Grid.GetCellType(c);
            return t == CellType.Obstacle || t == CellType.Canal;
        }

        // ─── Batch Completion & Logging ──────────────────────────────────────

        private void HandleSessionFinished()
        {
            bool won = _gm != null && _gm.HasWon;
            if (won) _batchWins++;

            if (!IsBatchRunning)
            {
                // Single live playtest: stay idle until user stops or restarts
                CurrentActionLabel = won ? "Sesi MENANG!" : "Sesi KALAH";
                RefreshStatusHudPill();
                return;
            }

            float hp = _village != null ? _village.CurrentIntegrity : 100f;
            WriteBatchLog($"HASIL Sesi {_batchSessionIndex + 1}/{_batchTotalSessions}: {(won ? "MENANG" : "KALAH")} | {_lastEndReason} | t={_gm.SessionTime:F0}s | desa={hp:F0}% | padam={_extinguishedCount} | parit={_trenchesDugCount} | ult={_ultCastsCount} | letup={_explosiveDefusedCount} | kartu={_cardsPickedCount} | anjing={_dogCallsCount} | peakBurn={_peakBurning}@{_peakBurningTime:F0}s");

            _batchSessionIndex++;
            if (_batchSessionIndex < _batchTotalSessions)
            {
                _pendingNextBatchSession = true;
                _pendingBatchDelay = 0.8f;
                CurrentActionLabel = $"Menyiapkan Sesi {_batchSessionIndex + 1}/{_batchTotalSessions}...";
                RefreshStatusHudPill();
            }
            else
            {
                FinishBatchPlaytest();
            }
        }

        private void StartNextBatchSession()
        {
            if (_gm == null) return;
            int nextSeed = _baseSeed + _batchSessionIndex;
            if (_gm.CurrentLevelData != null) _gm.CurrentLevelData.seed = nextSeed;
            WriteBatchLog($"--- Sesi {_batchSessionIndex + 1}/{_batchTotalSessions} (seed={nextSeed}) ---");
            _gm.StartLevel();
        }

        private void FinishBatchPlaytest()
        {
            LastBatchSummary = $"Batch Selesai: {_batchWins}/{_batchTotalSessions} Menang";
            WriteBatchLog("=== RINGKASAN BATCH ===");
            WriteBatchLog($"{LastBatchSummary} | Mode={Mode}");

            if (_gm != null && _gm.CurrentLevelData != null)
            {
                _gm.CurrentLevelData.seed = _baseSeed;
            }

            Debug.Log($"<color=cyan>[PlaytestBot] {LastBatchSummary}. Log: {_logPath}</color>");
            GameEvents.TriggerWarningToast($"{LastBatchSummary} (lihat DevTools/Console)");
            StopBot();
        }

        private void InitBatchLogFile()
        {
            string dir = Path.Combine(Application.dataPath, "_Project", "Testing");
            try
            {
                Directory.CreateDirectory(dir);
                _logPath = Path.Combine(dir, "PlaytestLog_Latest.txt");
                File.WriteAllText(_logPath, $"=== PlaytestBotController — {DateTime.Now:yyyy-MM-dd HH:mm:ss} | Mode={Mode} | Scale={BotTimeScale}x ===\n");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PlaytestBot] Log init failed: {e.Message}");
            }
        }

        private void WriteBatchLog(string line)
        {
            Debug.Log($"[PlaytestBot] {line}");
            if (!string.IsNullOrEmpty(_logPath))
            {
                try { File.AppendAllText(_logPath, line + "\n"); } catch { }
            }
        }

        // ─── Compact Live HUD Pill (Top-Right under Pause button) ────────────

        private void EnsureStatusHudPill()
        {
            if (_hudPillRoot != null)
            {
                _hudPillRoot.SetActive(true);
                return;
            }

            var hudCanvas = GameObject.Find("HUD_Canvas");
            if (hudCanvas == null) return;

            var font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (font == null) font = TMP_Settings.defaultFontAsset;

            _hudPillRoot = new GameObject("PlaytestBot_Status_Pill", typeof(RectTransform));
            _hudPillRoot.transform.SetParent(hudCanvas.transform, false);
            var rt = _hudPillRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-24f, -96f);
            rt.sizeDelta = new Vector2(336f, 148f);

            var bg = _hudPillRoot.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.14f, 0.12f, 0.92f);

            var stripGo = new GameObject("Top_Strip", typeof(RectTransform));
            stripGo.transform.SetParent(_hudPillRoot.transform, false);
            var srt = stripGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, 1f); srt.anchorMax = new Vector2(1f, 1f); srt.pivot = new Vector2(0.5f, 1f);
            srt.anchoredPosition = Vector2.zero; srt.sizeDelta = new Vector2(0f, 4f);
            stripGo.AddComponent<Image>().color = new Color(0.22f, 0.92f, 0.58f, 1f);

            _hudHeaderText = MakeTMP("Header", _hudPillRoot.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -10f), new Vector2(-20f, 20f), "PLAYTEST BOT [F8]", 12f, FontStyles.Bold, new Color(0.32f, 0.96f, 0.65f), font);

            _hudActionText = MakeTMP("Action", _hudPillRoot.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -34f), new Vector2(-20f, 36f), "Aksi: Siaga", 13.5f, FontStyles.Bold, new Color(1f, 0.92f, 0.45f), font);
            _hudActionText.textWrappingMode = TextWrappingModes.Normal;

            _hudStatsText = MakeTMP("Stats", _hudPillRoot.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -74f), new Vector2(-20f, 24f), "Padam: 0 | Parit: 0 | Ult: 0", 11.5f, FontStyles.Normal, new Color(0.88f, 0.95f, 1f), font);

            // Inline Quick Controls Row
            _hudSpeedBtnText = MakeInlineBtn("Btn_Speed", _hudPillRoot.transform, new Vector2(-108f, 12f), new Vector2(96f, 28f),
                new Color(0.20f, 0.36f, 0.56f, 1f), "Speed: 1x", font, () =>
                {
                    float[] cycle = { 1f, 2f, 4f, 8f };
                    int idx = 0;
                    for (int i = 0; i < cycle.Length; i++)
                    {
                        if (Mathf.Abs(BotTimeScale - cycle[i]) < 0.25f) { idx = (i + 1) % cycle.Length; break; }
                    }
                    BotTimeScale = cycle[idx];
                    Time.timeScale = BotTimeScale;
                    RefreshStatusHudPill();
                });

            _hudModeBtnText = MakeInlineBtn("Btn_Mode", _hudPillRoot.transform, new Vector2(0f, 12f), new Vector2(106f, 28f),
                new Color(0.22f, 0.44f, 0.34f, 1f), "Taktis Penuh", font, () =>
                {
                    Mode = Mode == BotMode.TacticalFull ? BotMode.FairBaseline : BotMode.TacticalFull;
                    RefreshStatusHudPill();
                });

            MakeInlineBtn("Btn_Stop", _hudPillRoot.transform, new Vector2(108f, 12f), new Vector2(92f, 28f),
                new Color(0.68f, 0.20f, 0.20f, 1f), "Stop [F8]", font, StopBot);

            _hudPillRoot.transform.SetSiblingIndex(Mathf.Min(7, hudCanvas.transform.childCount - 1));
        }

        private void RefreshStatusHudPill()
        {
            if (_hudPillRoot == null) return;
            if (!_hudPillRoot.activeSelf && IsBotActive) _hudPillRoot.SetActive(true);

            if (_hudHeaderText != null)
            {
                _hudHeaderText.text = IsBatchRunning
                    ? $"PLAYTEST BOT [F8]  •  Batch {_batchSessionIndex + 1}/{_batchTotalSessions} (Menang {_batchWins})"
                    : "PLAYTEST BOT [F8]  •  Live";
            }
            if (_hudActionText != null) _hudActionText.text = $"Aksi: {CurrentActionLabel}";
            if (_hudStatsText != null)
            {
                _hudStatsText.text = $"Padam: {_extinguishedCount} | Parit: {_trenchesDugCount} | Ult: {_ultCastsCount} | Letup: {_explosiveDefusedCount}";
            }
            if (_hudSpeedBtnText != null) _hudSpeedBtnText.text = $"Speed: {BotTimeScale:0.#}x";
            if (_hudModeBtnText != null) _hudModeBtnText.text = Mode == BotMode.TacticalFull ? "Taktis Penuh" : "Baseline";
        }

        // ─── Utility ─────────────────────────────────────────────────────────

        private int CountActiveSurfaceFires()
        {
            var grid = _sim != null ? _sim.Grid : null;
            if (grid == null) return _visibleFires.Count;
            float burn = _tuning != null ? _tuning.burningThreshold : 0.70f;
            float scorch = _tuning != null ? _tuning.scorchedThreshold : 1.0f;
            int n = 0;
            foreach (var c in _visibleFires)
            {
                if (!grid.IsValidCoord(c)) continue;
                float h = grid.GetHeat(c);
                if (h >= burn && h < scorch) n++;
            }
            return n;
        }

        private GridCoord CurrentCell()
        {
            Vector3 p = _player.transform.position;
            return new GridCoord(Mathf.RoundToInt(p.x / _cellSize), Mathf.RoundToInt(p.z / _cellSize));
        }

        private Vector3 CellCenter(GridCoord c) => new Vector3(c.x * _cellSize, 0.1f, c.z * _cellSize);

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static bool WasTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.f8Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F8);
#endif
        }

        private static TextMeshProUGUI MakeTMP(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot,
            Vector2 pos, Vector2 size, string text, float fontSize, FontStyles style, Color col, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = col;
            tmp.alignment = TextAlignmentOptions.Left;
            tmp.raycastTarget = false;
            if (font != null) tmp.font = font;
            return tmp;
        }

        private static TextMeshProUGUI MakeInlineBtn(string name, Transform parent, Vector2 pos, Vector2 size,
            Color bgCol, string label, TMP_FontAsset font, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f); rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = bgCol;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var lbl = MakeTMP("Label", go.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-4f, -2f), label, 11f, FontStyles.Bold, Color.white, font);
            lbl.alignment = TextAlignmentOptions.Center;
            return lbl;
        }
    }
}
