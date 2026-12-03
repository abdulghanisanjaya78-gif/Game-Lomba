using UnityEngine;
using UnityEngine.SceneManagement;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Player;
using ApiDiBawahTanah.Companion;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ApiDiBawahTanah.Core
{
    /// <summary>
    /// Orchestrates the 6-step Interactive Field Tutorial directly inside gameplay.
    /// - Auto-starts once on first-ever session (PlayerPrefs "ApiGambut_TutorialCompleted" == 0),
    ///   unless AutoPlaytestBot is active.
    /// - Can be re-triggered anytime from TutorialModalUI ("Mulai Latihan Interaktif") or DevTools.
    /// - Renders a 100% procedural 3D ground beacon ring on target cells during practice steps.
    /// </summary>
    public class TutorialDirector : MonoBehaviour
    {
        public const string PrefKeyCompleted = "ApiGambut_TutorialCompleted";
        public const int TotalSteps = 6;

        public static TutorialDirector Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null || Object.FindAnyObjectByType<TutorialDirector>() != null) return;
            var go = new GameObject("System_TutorialDirector");
            DontDestroyOnLoad(go);
            go.AddComponent<TutorialDirector>();
        }

        public bool IsTutorialActive { get; private set; }
        public int CurrentStepIndex { get; private set; } = -1;
        public string CurrentTitle { get; private set; } = string.Empty;
        public string CurrentInstruction { get; private set; } = string.Empty;
        public string CurrentProgressHint { get; private set; } = string.Empty;
        public string HighlightTargetName { get; private set; } = string.Empty;

        /// <summary>
        /// Pauses background ember spawns, explosive fire, and the 8-minute mission clock while player learns the ropes.
        /// </summary>
        public bool ShouldPauseEscalation => IsTutorialActive && CurrentStepIndex >= 0 && CurrentStepIndex < TotalSteps;

        private GameManager _gm;
        private FireSimulator _simulator;
        private PlayerController _player;
        private ToolController _tools;
        private WaterTank _waterTank;

        // Step tracking state
        private Vector3 _lastPlayerPos;
        private bool _hasLastPlayerPos;
        private float _walkDistanceAccum;
        private float _sprintTimeAccum;
        private GridCoord _targetBeaconCoord = new GridCoord(-1, -1);
        private float _nearCanalTimer;
        private bool _dogCalledInStep;
        private float _stepAdvanceDelayTimer;
        private bool _pendingStepAdvance;
        private float _refLookupTimer;
        private int _lastStep0Pct = -1;
        private bool _lastStep0SprintOk;

        // 100% Non-AI Procedural 3D Ground Beacon
        private GameObject _beaconRoot;
        private Renderer _outerRingRenderer;
        private Renderer _innerRingRenderer;
        private Material _outerRingMat;
        private Material _innerRingMat;
        private Texture2D _ringTex;
        private Color _beaconColor = new Color(1f, 0.65f, 0.15f, 0.95f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildProceduralBeacon();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            GameEvents.OnLevelStarted += HandleLevelStarted;
            GameEvents.OnLevelEnded += HandleLevelEnded;
            GameEvents.OnCellExtinguished += HandleCellExtinguished;
            GameEvents.OnTrenchCreated += HandleTrenchCreated;
            GameEvents.OnDogCalled += HandleDogCalled;
            GameEvents.OnWaterUltimateLaunched += HandleUltimateLaunched;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            GameEvents.OnLevelStarted -= HandleLevelStarted;
            GameEvents.OnLevelEnded -= HandleLevelEnded;
            GameEvents.OnCellExtinguished -= HandleCellExtinguished;
            GameEvents.OnTrenchCreated -= HandleTrenchCreated;
            GameEvents.OnDogCalled -= HandleDogCalled;
            GameEvents.OnWaterUltimateLaunched -= HandleUltimateLaunched;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _gm = null;
            _simulator = null;
            _player = null;
            _tools = null;
            _waterTank = null;
            _refLookupTimer = 0f;
            _lastStep0Pct = -1;
            _lastStep0SprintOk = false;

            if (IsTutorialActive)
            {
                StopTutorialInternal(markCompleted: false);
            }
            else
            {
                HideBeacon();
            }
        }

        private void Start()
        {
            EnsureChecklistUIExists();
            TryAutoStartIfFirstSession();
        }

        private void HandleLevelStarted()
        {
            ResolveSceneRefs(force: true);
            EnsureChecklistUIExists();
            TryAutoStartIfFirstSession();
        }

        private void HandleLevelEnded(bool won, string reason)
        {
            if (IsTutorialActive)
            {
                StopTutorialInternal(markCompleted: false);
            }
        }

        private void ResolveSceneRefs(bool force = false)
        {
            if (_gm != null && _simulator != null && _player != null && _tools != null && _waterTank != null)
                return;

            if (!force && Time.unscaledTime < _refLookupTimer)
                return;

            _refLookupTimer = Time.unscaledTime + 0.5f;
            if (_gm == null) _gm = GameManager.Instance != null ? GameManager.Instance : Object.FindAnyObjectByType<GameManager>();
            if (_simulator == null) _simulator = _gm != null && _gm.Simulator != null ? _gm.Simulator : Object.FindAnyObjectByType<FireSimulator>();
            if (_player == null) _player = Object.FindAnyObjectByType<PlayerController>();
            if (_tools == null) _tools = _player != null ? _player.ToolController : Object.FindAnyObjectByType<ToolController>();
            if (_waterTank == null) _waterTank = Object.FindAnyObjectByType<WaterTank>();
        }

        private void EnsureChecklistUIExists()
        {
            var hudCanvas = GameObject.Find("HUD_Canvas");
            if (hudCanvas == null) return;
            var ui = hudCanvas.GetComponentInChildren<UI.TutorialChecklistUI>(true);
            if (ui == null)
            {
                ui = UI.TutorialChecklistUI.CreateOnCanvas(hudCanvas.transform);
            }
            ui?.RefreshFromDirector();
        }

        public void NotifyMainMenuClosed()
        {
            if (Cutscenes.IntroCutsceneDirector.Instance != null && Cutscenes.IntroCutsceneDirector.Instance.ShouldPlayBeforeGameplay)
            {
                Cutscenes.IntroCutsceneDirector.Instance.PlayIntroCutscene(force: false);
                return;
            }
            TryAutoStartIfFirstSession();
        }

        public void NotifyIntroCutsceneFinished()
        {
            TryAutoStartIfFirstSession();
        }

        private void TryAutoStartIfFirstSession()
        {
            if (IsTutorialActive) return;
            if (Cutscenes.CutsceneState.IsActive) return;
            if (Cutscenes.IntroCutsceneDirector.Instance != null && Cutscenes.IntroCutsceneDirector.Instance.ShouldPlayBeforeGameplay) return;
            ResolveSceneRefs();
            if (_gm == null || !_gm.IsGameActive) return;

            // Wait cleanly until MainMenu is dismissed by player
            if (UI.MainMenuUI.Instance != null && UI.MainMenuUI.Instance.IsMenuOpen) return;

            // Never interfere with automated headless playtest bots
            if (IsPlaytestBotPresent()) return;

            bool completed = PlayerPrefs.GetInt(PrefKeyCompleted, 0) == 1;
            if (!completed)
            {
                StartInteractiveTutorial(forceRestart: true);
            }
        }

        private static bool IsPlaytestBotPresent()
        {
            if (Testing.PlaytestBotController.Instance != null && Testing.PlaytestBotController.Instance.IsBotActive)
                return true;
            var behaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] != null && behaviours[i].GetType().Name == "AutoPlaytestBot")
                    return true;
            }
            return false;
        }

        public void StartInteractiveTutorial(bool forceRestart = true)
        {
            ResolveSceneRefs();
            EnsureChecklistUIExists();

            if (_gm == null || !_gm.IsGameActive) return;
            if (IsTutorialActive && !forceRestart) return;

            IsTutorialActive = true;
            _pendingStepAdvance = false;
            _stepAdvanceDelayTimer = 0f;
            _hasLastPlayerPos = _player != null;
            if (_player != null) _lastPlayerPos = _player.transform.position;

            CalmDistantFiresForSafeTraining();
            WaterUltimateController.Instance?.DevFillCharge();
            GameEvents.TriggerTutorialStateChanged(true);
            EnterStep(0);
        }

        public void SkipTutorial()
        {
            if (!IsTutorialActive)
            {
                PlayerPrefs.SetInt(PrefKeyCompleted, 1);
                PlayerPrefs.Save();
                return;
            }

            StopTutorialInternal(markCompleted: true);
            WaterUltimateController.Instance?.SetChargeNormalized(0f);
            ResetGridAndIgniteFreshMissionStart();
            GameEvents.TriggerWarningToast("Latihan dilewati. Selamat bertugas menjaga lahan gambut!");
        }

        public void CompleteTutorial()
        {
            if (!IsTutorialActive) return;
            StopTutorialInternal(markCompleted: true);
            if (WaterUltimateController.Instance != null)
            {
                WaterUltimateController.Instance.SetChargeNormalized(0f);
                WaterUltimateController.Instance.AddCharge(20f);
            }
            ResetGridAndIgniteFreshMissionStart();
            GameEvents.TriggerWarningToast("Latihan selesai! (+20% Bom Air) — Jaga Desa & Hutan sampai hujan!");
            UI.TutorialModalUI.Instance?.ShowTutorial(showPracticeButton: false);
        }

        private void ResetGridAndIgniteFreshMissionStart()
        {
            if (_simulator == null || _simulator.Grid == null) return;
            var grid = _simulator.Grid;
            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    CellType ct = grid.GetCellType(x, z);
                    grid.SetHeat(x, z, 0f);
                    grid.SetWasBurning(x, z, false);
                    grid.SetProbeTimer(x, z, 0f);
                    if (ct == CellType.Ground)
                    {
                        grid.SetMoisture(x, z, Mathf.Clamp(grid.GetMoisture(x, z), 0.32f, 0.55f));
                    }
                }
            }

            _simulator.ResetTimersForFreshMission();
            var ig = Object.FindAnyObjectByType<IgnitionDirector>();
            if (ig != null && _gm != null && _gm.CurrentFireTuning != null)
            {
                Transform pT = _player != null ? _player.transform : null;
                ig.Initialize(grid, _gm.CurrentFireTuning, _gm.CurrentSessionSeed, pT);
            }
            var exp = Object.FindAnyObjectByType<ExplosiveFireDirector>();
            exp?.ResetForFreshMission();
        }

        public void ResetTutorialProgressAndStart()
        {
            PlayerPrefs.SetInt(PrefKeyCompleted, 0);
            PlayerPrefs.Save();
            StartInteractiveTutorial(forceRestart: true);
        }

        /// <summary>
        /// Allows automated tests or UI buttons to advance the current step cleanly.
        /// </summary>
        public void AdvanceStepImmediate()
        {
            if (!IsTutorialActive) return;
            if (CurrentStepIndex + 1 >= TotalSteps)
            {
                CompleteTutorial();
            }
            else
            {
                EnterStep(CurrentStepIndex + 1);
            }
        }

        private void StopTutorialInternal(bool markCompleted)
        {
            IsTutorialActive = false;
            CurrentStepIndex = -1;
            HighlightTargetName = string.Empty;
            CurrentProgressHint = string.Empty;
            _pendingStepAdvance = false;
            HideBeacon();

            if (markCompleted)
            {
                PlayerPrefs.SetInt(PrefKeyCompleted, 1);
                PlayerPrefs.Save();
            }

            GameEvents.TriggerTutorialStateChanged(false);
        }

        private void CalmDistantFiresForSafeTraining()
        {
            if (_simulator == null || _simulator.Grid == null) return;
            var grid = _simulator.Grid;
            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    float h = grid.GetHeat(x, z);
                    if (h > 0.38f && h < 1.0f)
                    {
                        grid.SetHeat(x, z, 0.32f);
                        grid.SetWasBurning(x, z, false);
                    }
                }
            }
        }

        private void EnterStep(int stepIdx)
        {
            ResolveSceneRefs();
            CurrentStepIndex = stepIdx;
            _pendingStepAdvance = false;
            _stepAdvanceDelayTimer = 0f;
            HideBeacon();

            switch (stepIdx)
            {
                case 0:
                    _walkDistanceAccum = 0f;
                    _sprintTimeAccum = 0f;
                    if (_player != null)
                    {
                        _lastPlayerPos = _player.transform.position;
                        _hasLastPlayerPos = true;
                    }
                    HighlightTargetName = "Stamina_Bar_Panel";
                    CurrentTitle = "1. Patroli & Lari Cepat";
                    CurrentInstruction = "Gunakan <color=#ffe066>[WASD]</color> untuk bergerak, dan tahan <color=#4ef2ff>[Shift]</color> untuk berlari cepat.";
                    CurrentProgressHint = "Berjalan di sekitar pos pantau (0%)";
                    break;

                case 1:
                    HighlightTargetName = "Tool_Slot_0";
                    if (_tools != null && _tools.CurrentTool != ToolController.ToolType.Water)
                    {
                        _tools.SelectTool(ToolController.ToolType.Water);
                    }
                    _targetBeaconCoord = EnsurePracticeFireNearPlayer();
                    if (_targetBeaconCoord.x >= 0)
                    {
                        ShowBeaconAtCoord(_targetBeaconCoord, new Color(1.0f, 0.52f, 0.12f, 0.95f));
                    }
                    CurrentTitle = "2. Siram Api dengan Selang [1]";
                    CurrentInstruction = "Dekati <color=#ffa94d>lingkaran oranye</color>, arahkan kursor ke api, lalu tahan <color=#ffe066>[Klik Kiri]</color> sampai padam!";
                    CurrentProgressHint = "Padamkan titik api latihan (0/1)";
                    break;

                case 2:
                    HighlightTargetName = "Water_Gauge_Panel";
                    _nearCanalTimer = 0f;
                    if (_waterTank != null && !_waterTank.DevInfiniteWater && _waterTank.CurrentWater > _waterTank.MaxWater * 0.85f)
                    {
                        _waterTank.ConsumeWater(_waterTank.CurrentWater - (_waterTank.MaxWater * 0.72f));
                    }
                    _targetBeaconCoord = FindNearestCanalBankCoord();
                    if (_targetBeaconCoord.x >= 0)
                    {
                        ShowBeaconAtCoord(_targetBeaconCoord, new Color(0.20f, 0.92f, 1.0f, 0.95f));
                    }
                    CurrentTitle = "3. Isi Ulang Air di Sungai";
                    CurrentInstruction = "Berjalanlah mendekat ke <color=#4ef2ff>tepi Sungai atau Jembatan</color> (lingkaran biru) agar tangki terisi otomatis.";
                    CurrentProgressHint = "Dekati aliran sungai untuk isi air";
                    break;

                case 3:
                    HighlightTargetName = "Tool_Slot_1";
                    if (_tools != null && _tools.TrenchCharges <= 0)
                    {
                        _tools.DevRefillTrenches();
                    }
                    _targetBeaconCoord = FindSuggestedTrenchCoord();
                    if (_targetBeaconCoord.x >= 0)
                    {
                        ShowBeaconAtCoord(_targetBeaconCoord, new Color(1.0f, 0.82f, 0.22f, 0.95f));
                    }
                    CurrentTitle = "4. Gali Parit Sekat Bakar [2]";
                    CurrentInstruction = "Tekan <color=#ffe066>[2]</color> (Sekop Parit), lalu <color=#ffe066>[Klik Kiri]</color> di tanah gambut kosong (berdiri diam 2 detik).";
                    CurrentProgressHint = "Gali 1 parit penghalang api (0/1)";
                    break;

                case 4:
                    HighlightTargetName = "Dog_Companion_Slot";
                    _dogCalledInStep = false;
                    DogCompanion.Instance?.DevResetCooldown();
                    EnsureHiddenEmberExists();
                    CurrentTitle = "5. Panggil Anjing Pelacak [F]";
                    CurrentInstruction = "Bara gambut bersembunyi di bawah tanah! Tekan <color=#4ef2ff>[F]</color> agar anjing mengendus & menandai <color=#ffe066>[M] Mini-Map</color>.";
                    CurrentProgressHint = "Tekan [F] untuk melacak bara bawah tanah";
                    break;

                case 5:
                    HighlightTargetName = "Water_Ultimate_Slot";
                    if (WaterUltimateController.Instance != null && !WaterUltimateController.Instance.IsReady)
                    {
                        WaterUltimateController.Instance.DevFillCharge();
                    }
                    CurrentTitle = "6. Bom Air [Q], Buff & Api Letup";
                    CurrentInstruction =
                        "• <color=#4ef2ff>[Q] Bom Air (PENUH)</color>: Tahan <color=#ffe066>Klik Kanan</color> untuk bidik 5x5 lalu Klik Kiri, atau langsung tekan <color=#ffe066>[Q]</color>.\n" +
                        "• <color=#ffe066>Kartu Buff</color> & <color=#ff66cc>Api Letup</color>: Cek detail lengkapnya di Panduan setelah ini.";
                    CurrentProgressHint = "Lempar [Q] Bom Air, atau tekan [Spasi] / 'Siap Bertugas!'";
                    break;
            }

            GameEvents.TriggerTutorialStepChanged(CurrentStepIndex, TotalSteps, CurrentTitle, CurrentInstruction);
        }

        private void ScheduleStepAdvance(float delay = 0.45f)
        {
            if (_pendingStepAdvance) return;
            _pendingStepAdvance = true;
            _stepAdvanceDelayTimer = delay;
        }

        private void Update()
        {
            if (!IsTutorialActive) return;
            ResolveSceneRefs();
            if (_gm == null || !_gm.IsGameActive) return;

            UpdateBeaconAnimation();

            // Protect Village & Forest from accidental premature loss during steps 0..4
            if (ShouldPauseEscalation && _simulator != null && _simulator.Grid != null)
            {
                KeepProtectedZonesSafeDuringBasicSteps(_simulator.Grid);
            }

            if (_pendingStepAdvance)
            {
                _stepAdvanceDelayTimer -= Time.deltaTime;
                if (_stepAdvanceDelayTimer <= 0f)
                {
                    _pendingStepAdvance = false;
                    AdvanceStepImmediate();
                }
                return;
            }

            switch (CurrentStepIndex)
            {
                case 0:
                    UpdateStep0Movement();
                    break;
                case 1:
                    UpdateStep1SprayFire();
                    break;
                case 2:
                    UpdateStep2CanalRefill();
                    break;
                case 4:
                    if (_dogCalledInStep)
                    {
                        ScheduleStepAdvance(0.85f);
                    }
                    break;
                case 5:
                    UpdateStep5FinalBriefing();
                    break;
            }
        }

        private void UpdateStep0Movement()
        {
            if (_player == null) return;
            Vector3 pos = _player.transform.position;
            if (_hasLastPlayerPos)
            {
                Vector3 delta = pos - _lastPlayerPos;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist > 0.001f && dist < 8f)
                {
                    _walkDistanceAccum += dist;
                }
            }
            _lastPlayerPos = pos;
            _hasLastPlayerPos = true;

            if (_player.IsSprinting)
            {
                _sprintTimeAccum += Time.deltaTime;
            }

            bool sprintOk = _sprintTimeAccum >= 0.20f;
            float walkRatio = Mathf.Clamp01(_walkDistanceAccum / 4.2f);
            bool sprintDone = sprintOk || _walkDistanceAccum >= 7.5f;
            int pct = Mathf.RoundToInt(Mathf.Clamp01(walkRatio * 0.7f + (sprintOk ? 0.3f : 0f)) * 100f);
            if (pct != _lastStep0Pct || sprintOk != _lastStep0SprintOk)
            {
                _lastStep0Pct = pct;
                _lastStep0SprintOk = sprintOk;
                string sprintTag = sprintOk ? "<color=#55ff88>OK</color>" : "Tahan [Shift]";
                CurrentProgressHint = $"Gerak: {pct}%  |  Lari: {sprintTag}";
            }

            if (_walkDistanceAccum >= 4.2f && sprintDone)
            {
                CurrentProgressHint = "<color=#55ff88>Mantap! Lanjut ke pemadaman api...</color>";
                ScheduleStepAdvance(0.35f);
            }
        }

        private void UpdateStep1SprayFire()
        {
            if (_simulator == null || _simulator.Grid == null) return;
            var grid = _simulator.Grid;
            if (_targetBeaconCoord.x >= 0 && grid.IsValidCoord(_targetBeaconCoord))
            {
                float h = grid.GetHeat(_targetBeaconCoord);
                // Keep practice fire prevented from scorching permanently before player reaches it
                if (h >= 0.94f)
                {
                    grid.SetHeat(_targetBeaconCoord, 0.88f);
                }

                if (h < 0.20f)
                {
                    CurrentProgressHint = "<color=#55ff88>Api padam! Lanjut isi ulang air...</color>";
                    ScheduleStepAdvance(0.40f);
                }
                else
                {
                    int heatPct = Mathf.Clamp(Mathf.RoundToInt(h * 100f), 1, 99);
                    CurrentProgressHint = $"Suhu titik api: {heatPct}% (Semprot hingga <20%)";
                }
            }
        }

        private void UpdateStep2CanalRefill()
        {
            if (_waterTank == null) return;
            if (_waterTank.IsNearCanal)
            {
                _nearCanalTimer += Time.deltaTime;
                int fillPct = Mathf.RoundToInt((_waterTank.CurrentWater / Mathf.Max(1f, _waterTank.MaxWater)) * 100f);
                CurrentProgressHint = $"<color=#4ef2ff>Mengisi dari sungai... ({fillPct}%)</color>";
                if (_nearCanalTimer >= 0.65f)
                {
                    CurrentProgressHint = "<color=#55ff88>Tangki terisi! Lanjut gali parit...</color>";
                    ScheduleStepAdvance(0.35f);
                }
            }
            else
            {
                CurrentProgressHint = "Berjalanlah ke tepi Sungai / Jembatan biru";
            }
        }

        private void UpdateStep5FinalBriefing()
        {
            bool confirmPressed = false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            {
                confirmPressed = true;
            }
#else
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
            {
                confirmPressed = true;
            }
#endif
            if (confirmPressed)
            {
                CompleteTutorial();
            }
        }

        private void HandleCellExtinguished(GridCoord coord)
        {
            if (!IsTutorialActive || _pendingStepAdvance) return;
            if (CurrentStepIndex == 1)
            {
                CurrentProgressHint = "<color=#55ff88>Api berhasil dipadamkan!</color>";
                ScheduleStepAdvance(0.40f);
            }
        }

        private void HandleTrenchCreated(GridCoord coord)
        {
            if (!IsTutorialActive || _pendingStepAdvance) return;
            if (CurrentStepIndex == 3)
            {
                CurrentProgressHint = "<color=#55ff88>Parit sekat bakar siap menahan api!</color>";
                ScheduleStepAdvance(0.45f);
            }
        }

        private void HandleDogCalled()
        {
            if (!IsTutorialActive || _pendingStepAdvance) return;
            if (CurrentStepIndex == 4)
            {
                _dogCalledInStep = true;
                CurrentProgressHint = "<color=#55ff88>Anjing melacak bara! Cek lingkaran kuning & Mini-Map [M]!</color>";
            }
        }

        private void HandleUltimateLaunched(Vector3 origin, Vector3 target, float duration)
        {
            if (!IsTutorialActive) return;
            if (CurrentStepIndex == 5)
            {
                CurrentProgressHint = "<color=#55ff88>Bom Air meluncur! Latihan segera selesai...</color>";
                ScheduleStepAdvance(Mathf.Max(0.55f, duration + 0.25f));
            }
        }

        private void KeepProtectedZonesSafeDuringBasicSteps(FireGrid grid)
        {
            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    GridCoord c = new GridCoord(x, z);
                    if (c == _targetBeaconCoord) continue;
                    CellType ct = grid.GetCellType(x, z);
                    float h = grid.GetHeat(x, z);
                    if ((ct == CellType.Village || ct == CellType.Forest) && h > 0.35f)
                    {
                        grid.SetHeat(x, z, 0.15f);
                        grid.SetWasBurning(x, z, false);
                    }
                    else if (h > 0.62f && h < 1.0f)
                    {
                        grid.SetHeat(x, z, 0.55f);
                    }
                }
            }
        }

        private GridCoord EnsurePracticeFireNearPlayer()
        {
            if (_simulator == null || _simulator.Grid == null) return new GridCoord(-1, -1);
            var grid = _simulator.Grid;
            GridCoord pCoord = _player != null ? _player.CurrentGridCoord : MapLayoutData.PlayerSpawnCoord;

            // Preferred safe spots near default spawn (15, 14) on open peat away from Village (x>=18, z<=13)
            GridCoord[] preferred = new GridCoord[]
            {
                new GridCoord(pCoord.x + 2, pCoord.z + 2),
                new GridCoord(17, 16),
                new GridCoord(16, 16),
                new GridCoord(14, 16),
                new GridCoord(pCoord.x - 2, pCoord.z + 2)
            };

            for (int i = 0; i < preferred.Length; i++)
            {
                GridCoord c = preferred[i];
                if (IsSafeOpenGround(grid, c))
                {
                    IgnitePracticeCell(grid, c);
                    return c;
                }
            }

            // Fallback spiral search around player
            for (int r = 2; r <= 7; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        GridCoord c = new GridCoord(pCoord.x + dx, pCoord.z + dz);
                        if (IsSafeOpenGround(grid, c))
                        {
                            IgnitePracticeCell(grid, c);
                            return c;
                        }
                    }
                }
            }

            return new GridCoord(-1, -1);
        }

        private static bool IsSafeOpenGround(FireGrid grid, GridCoord c)
        {
            if (!grid.IsValidCoord(c)) return false;
            if (grid.GetCellType(c) != CellType.Ground) return false;
            if (grid.GetHeat(c) >= 0.95f) return false;
            // Keep at least 2 cells buffer from Village
            if (c.x >= MapLayoutData.VillageMinX - 1 && c.z <= MapLayoutData.VillageMaxZ + 1) return false;
            return true;
        }

        private static void IgnitePracticeCell(FireGrid grid, GridCoord c)
        {
            grid.SetMoisture(c, 0.25f);
            grid.SetHeat(c, 0.78f);
            grid.SetWasBurning(c.x, c.z, true);
            GameEvents.TriggerCellIgnitedVisible(c);
        }

        private GridCoord FindNearestCanalBankCoord()
        {
            if (_simulator == null || _simulator.Grid == null) return new GridCoord(-1, -1);
            var grid = _simulator.Grid;
            GridCoord pCoord = _player != null ? _player.CurrentGridCoord : MapLayoutData.PlayerSpawnCoord;

            GridCoord best = new GridCoord(-1, -1);
            float bestDist = float.MaxValue;

            for (int x = 1; x < grid.Width - 1; x++)
            {
                for (int z = 1; z < grid.Height - 1; z++)
                {
                    CellType ct = grid.GetCellType(x, z);
                    if (ct != CellType.Ground && ct != CellType.Bridge) continue;

                    bool touchesCanal = ct == CellType.Bridge;
                    if (!touchesCanal)
                    {
                        for (int i = 0; i < GridCoord.Neighbors8.Length; i++)
                        {
                            GridCoord nb = new GridCoord(x, z) + GridCoord.Neighbors8[i];
                            if (grid.IsValidCoord(nb) && grid.GetCellType(nb) == CellType.Canal)
                            {
                                touchesCanal = true;
                                break;
                            }
                        }
                    }

                    if (!touchesCanal) continue;
                    GridCoord candidate = new GridCoord(x, z);
                    float d = pCoord.DistanceTo(candidate);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = candidate;
                    }
                }
            }

            return best;
        }

        private GridCoord FindSuggestedTrenchCoord()
        {
            if (_simulator == null || _simulator.Grid == null) return new GridCoord(-1, -1);
            var grid = _simulator.Grid;
            GridCoord pCoord = _player != null ? _player.CurrentGridCoord : MapLayoutData.PlayerSpawnCoord;
            float burnThresh = _simulator.Tuning != null ? _simulator.Tuning.burningThreshold : 0.70f;

            for (int r = 1; r <= 4; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        GridCoord c = new GridCoord(pCoord.x + dx, pCoord.z + dz);
                        if (!grid.IsValidCoord(c)) continue;
                        if (grid.GetCellType(c) != CellType.Ground) continue;
                        if (grid.GetHeat(c) >= burnThresh) continue;
                        return c;
                    }
                }
            }

            return new GridCoord(-1, -1);
        }

        private void EnsureHiddenEmberExists()
        {
            if (_simulator == null || _simulator.Grid == null) return;
            var grid = _simulator.Grid;

            for (int x = 1; x < grid.Width - 1; x++)
            {
                for (int z = 1; z < grid.Height - 1; z++)
                {
                    float h = grid.GetHeat(x, z);
                    if (h >= 0.22f && h < 0.68f) return;
                }
            }

            GridCoord emberSpot = new GridCoord(20, 18);
            if (grid.IsValidCoord(emberSpot) && grid.GetCellType(emberSpot) == CellType.Ground)
            {
                grid.SetHeat(emberSpot, 0.44f);
            }
        }

        private void BuildProceduralBeacon()
        {
            _ringTex = CreateSoftRingTexture(128, 0.68f, 0.96f);
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            _outerRingMat = CreateTransparentMat(shader, _ringTex, _beaconColor);
            _innerRingMat = CreateTransparentMat(shader, _ringTex, new Color(1f, 1f, 1f, 0.75f));

            _beaconRoot = new GameObject("Tutorial_3D_TargetBeacon");
            DontDestroyOnLoad(_beaconRoot);

            var outerQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            outerQuad.name = "Outer_Ring";
            outerQuad.transform.SetParent(_beaconRoot.transform, false);
            outerQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var c1 = outerQuad.GetComponent<Collider>();
            if (c1 != null) Destroy(c1);
            _outerRingRenderer = outerQuad.GetComponent<Renderer>();
            _outerRingRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _outerRingRenderer.receiveShadows = false;
            _outerRingRenderer.sharedMaterial = _outerRingMat;

            var innerQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            innerQuad.name = "Inner_Ring";
            innerQuad.transform.SetParent(_beaconRoot.transform, false);
            innerQuad.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            innerQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var c2 = innerQuad.GetComponent<Collider>();
            if (c2 != null) Destroy(c2);
            _innerRingRenderer = innerQuad.GetComponent<Renderer>();
            _innerRingRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _innerRingRenderer.receiveShadows = false;
            _innerRingRenderer.sharedMaterial = _innerRingMat;

            _beaconRoot.SetActive(false);
        }

        private static Material CreateTransparentMat(Shader shader, Texture2D tex, Color col)
        {
            var mat = new Material(shader);
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.color = col;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3015;
            return mat;
        }

        private static Texture2D CreateSoftRingTexture(int size, float innerR, float outerR)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float half = (size - 1) * 0.5f;
            float mid = (innerR + outerR) * 0.5f;
            float halfWidth = (outerR - innerR) * 0.5f;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float dist = Mathf.Abs(r - mid);
                    float alpha = Mathf.Clamp01(1f - (dist / Mathf.Max(0.01f, halfWidth)));
                    alpha = alpha * alpha;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private void ShowBeaconAtCoord(GridCoord coord, Color color)
        {
            if (_beaconRoot == null) return;
            float cellSize = (_simulator != null && _simulator.Tuning != null) ? _simulator.Tuning.cellSize : MapLayoutData.CellSize;
            _beaconColor = color;
            _beaconRoot.transform.position = new Vector3(coord.x * cellSize, 0.11f, coord.z * cellSize);
            if (_outerRingMat != null)
            {
                _outerRingMat.color = color;
                if (_outerRingMat.HasProperty("_BaseColor")) _outerRingMat.SetColor("_BaseColor", color);
            }
            _beaconRoot.SetActive(true);
        }

        private void HideBeacon()
        {
            if (_beaconRoot != null) _beaconRoot.SetActive(false);
            _targetBeaconCoord = new GridCoord(-1, -1);
        }

        private void UpdateBeaconAnimation()
        {
            if (_beaconRoot == null || !_beaconRoot.activeSelf) return;
            float t = Time.unscaledTime;
            float outerScale = 2.85f + 0.32f * Mathf.Sin(t * 4.5f);
            float innerWave = Mathf.Repeat(t * 0.9f, 1f);
            float innerScale = Mathf.Lerp(1.0f, 2.85f, innerWave);

            if (_outerRingRenderer != null)
                _outerRingRenderer.transform.localScale = new Vector3(outerScale, outerScale, 1f);
            if (_innerRingRenderer != null)
                _innerRingRenderer.transform.localScale = new Vector3(innerScale, innerScale, 1f);

            if (_innerRingMat != null)
            {
                Color c = Color.Lerp(Color.white, _beaconColor, 0.45f);
                c.a = (1f - innerWave) * 0.80f;
                _innerRingMat.color = c;
                if (_innerRingMat.HasProperty("_BaseColor")) _innerRingMat.SetColor("_BaseColor", c);
            }
        }

        private void OnDestroy()
        {
            if (_outerRingMat != null) Destroy(_outerRingMat);
            if (_innerRingMat != null) Destroy(_innerRingMat);
            if (_ringTex != null) Destroy(_ringTex);
            if (_beaconRoot != null) Destroy(_beaconRoot);
        }
    }
}
