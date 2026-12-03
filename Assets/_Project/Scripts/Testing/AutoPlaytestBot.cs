#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Player;
using ApiDiBawahTanah.Companion;
using ApiDiBawahTanah.Village;

/// <summary>
/// Bot playtest headless untuk Api Di Bawah Tanah (game jam).
/// Ditambahkan saat runtime (GameObject baru), TIDAK mengedit scene.
/// Menjalankan 3 sesi penuh (seed berbeda), lalu berhenti sendiri.
///
/// MODEL INFO (yang bot ketahui — sebisa mungkin setara pemain manusia):
/// - Sel TERBAKAR (heat >= 0.7): diketahui lewat event OnCellIgnitedVisible
///   (ubin oranye muncul di layar) + scan awal khusus sel terbakar saja.
///   Dihapus dari daftar lewat OnCellExtinguished.
/// - Bara tersembunyi: HANYA lewat tanda anjing (event OnDogAreaMarked:
///   pusat + radius 2 sel + durasi 10 dtk). Bot TIDAK memakai
///   OnEmberSpawned dan TIDAK pernah memindai grid untuk sel membara.
/// - Di dalam zona anjing, bot mencari bara dengan "probe": semprot tiap
///   sel dari tengah ke luar 0,3 dtk; kalau sel itu panas (heat >= 0,2
///   sesudah probe) baru disemprot terus sampai padam. Ini meniru pemain
///   yang menyemprot dan melihat uap.
/// - Gerakan: BFS di grid; sel Kanal (kecuali Jembatan) dan Obstacle
///   dianggap tidak bisa dilewati (asumsi konservatif — kalau kanal
///   ternyata bisa dilewati manusia, bot sedikit lebih lambat).
/// - Stamina: VIRTUAL, meniru aturan persis PlayerController (drain 15/dtk,
///   regen 20/dtk sesudah jeda 0,8 dtk, lelah sampai pulih ke 15). Bot
///   bergerak 4 m/dtk jalan, 7 m/dtk sprint, 0,6x saat menyemprot.
/// - Bot TIDAK menggali parit (jadi hasilnya adalah batas bawah: pemain
///   manusia yang memakai parit bisa lebih baik).
/// - Bot memakai API game yang sama dengan pemain: TrySprayHose (air 8/dtk),
///   CallDog (cooldown 12 dtk), isi ulang lewat CheckCanalAdjacency game.
/// - TIDAK mengubah angka tuning / GDD / file game lain.
/// </summary>
public class AutoPlaytestBot : MonoBehaviour
{
    // ---------------- Config ----------------
    private const float TIME_SCALE = 4f;
    private const int TOTAL_SESSIONS = 3;
    private const float REFILL_BELOW = 35f;      // isi ulang kalau air < 35
    private const float REFILL_UNTIL = 145f;     // isi sampai 145
    private const float SPRINT_MIN_DIST = 8f;    // sprint kalau target > 8 m
    private const float SPRINT_MIN_STAMINA = 25f;
    private const float SPRAY_RANGE_M = 3.5f;    // semprot kalau sudah sedekat ini
    private const float DECISION_INTERVAL = 0.25f;
    private const float PROBE_SPRAY_TIME = 0.3f;
    private const int MAX_ZONE_PROBES = 15;
    private const float TIMELINE_EVERY = 30f;    // sampel tiap 30 dtk game time
    private const float STUCK_TIME = 1.5f;
    private const int MAX_STUCK_PER_TARGET = 3;

    // Stamina virtual (meniru PlayerController persis; nilainya hardcode
    // karena field-nya private — sudah dicocokkan ke tuning saat ini)
    private const float V_MAX_STAMINA = 150f;
    private const float V_DRAIN = 15f;
    private const float V_REGEN = 20f;
    private const float V_REGEN_DELAY = 0.8f;
    private const float V_MIN_TO_SPRINT = 15f;

    private const float WALK_SPEED = 4.8f;
    private const float SPRINT_SPEED = 7.8f;

    // ---------------- Refs ----------------
    private GameManager _gm;
    private PlayerController _player;
    private ToolController _tools;
    private WaterTank _tank;
    private FireSimulator _sim;
    private DogCompanion _dog;
    private VillageIntegrity _village;
    private CharacterController _cc;
    private FireTuning _tuning;
    private float _cellSize = 2f;

    // ---------------- State ----------------
    private int _sessionIndex = 0;      // 0-based
    private int _baseSeed = 1337;
    private bool _running = false;
    private bool _endHandled = false;
    private bool _pendingRestart = false;
    private float _restartDelay = 0f;
    private string _lastLoseReason = "";
    private string _logPath = "";
    private float _realStartTime = 0f;

    // Pengetahuan pemain (lihat header)
    private HashSet<GridCoord> _burning = new HashSet<GridCoord>();
    private bool _hasZone = false;
    private GridCoord _zoneCenter;
    private float _zoneExpiresAt = 0f; // SessionTime
    private Queue<GridCoord> _probeQueue = new Queue<GridCoord>();
    private GridCoord _probeCell;
    private bool _hasProbeCell = false;
    private float _probeSprayTimer = 0f;
    private bool _probeEngaged = false;

    // Tujuan saat ini
    private enum Objective { None, Spray, Refill, Probe, WaitDog }
    private Objective _objective = Objective.None;
    private GridCoord _objectiveCell;
    private bool _objectiveIsVillage = false;
    private float _decisionTimer = 0f;

    // Gerakan / pathfinding
    private List<GridCoord> _path = null;
    private int _pathIndex = 0;
    private GridCoord _pathGoal;
    private bool _hasPath = false;
    private float _bestDistToGoal = float.MaxValue;
    private float _stuckTimer = 0f;
    private int _stuckCount = 0;
    private Vector3 _sidestepDir = Vector3.zero;
    private float _sidestepTimer = 0f;
    private int _sidestepSign = 1;

    // Stamina virtual
    private float _vStam = V_MAX_STAMINA;
    private bool _vExhausted = false;
    private float _vRegenTimer = 0f;

    // Statistik per sesi
    private int _extinguishedPreRain = 0;   // via event, sebelum hujan (t<480)
    private int _burningExtinguished = 0;   // sel terbakar yang bot padamkan
    private int _refillCount = 0;
    private int _dogCallCount = 0;
    private int _zoneFound = 0;
    private int _zoneMissed = 0;
    private int _unreachableTargets = 0;
    private int _peakBurning = 0;
    private float _peakBurningTime = 0f;
    private float _firstOver5Time = -1f;
    private float _nextTimeline = TIMELINE_EVERY;
    private bool _wasRefilling = false;
    private HashSet<GridCoord> _engagedBurning = new HashSet<GridCoord>();

    // Statistik global
    private int _wins = 0;

    // Sel yang terbukti tidak bisa dicapai (peta statis — berlaku lintas sesi)
    private HashSet<GridCoord> _badCells = new HashSet<GridCoord>();

    // ---------------- Unity lifecycle ----------------
    private void OnEnable()
    {
        GameEvents.OnCellIgnitedVisible += OnCellIgnited;
        GameEvents.OnCellExtinguished += OnCellExtinguished;
        GameEvents.OnDogAreaMarked += OnDogAreaMarked;
        GameEvents.OnLevelEnded += OnLevelEnded;
    }

    private void OnDisable()
    {
        GameEvents.OnCellIgnitedVisible -= OnCellIgnited;
        GameEvents.OnCellExtinguished -= OnCellExtinguished;
        GameEvents.OnDogAreaMarked -= OnDogAreaMarked;
        GameEvents.OnLevelEnded -= OnLevelEnded;
    }

    private void Start()
    {
        _realStartTime = Time.realtimeSinceStartup;
        _gm = GameManager.Instance ?? FindAnyObjectByType<GameManager>();
        _player = FindAnyObjectByType<PlayerController>();
        _tools = FindAnyObjectByType<ToolController>();
        _tank = FindAnyObjectByType<WaterTank>();
        _sim = FindAnyObjectByType<FireSimulator>();
        _dog = DogCompanion.Instance ?? FindAnyObjectByType<DogCompanion>();
        _village = FindAnyObjectByType<VillageIntegrity>();

        if (_gm == null || _player == null || _tools == null || _tank == null || _sim == null)
        {
            Debug.LogError("[AutoPlaytestBot] Referensi tidak lengkap, bot mati.");
            Destroy(gameObject);
            return;
        }

        _cc = _player.GetComponent<CharacterController>();
        _tuning = _sim.Tuning ?? _gm.CurrentFireTuning;
        if (_tuning != null) _cellSize = _tuning.cellSize;
        if (_gm.CurrentLevelData != null) _baseSeed = _gm.CurrentLevelData.seed;

        string dir = Path.Combine(Application.dataPath, "_Project", "Testing");
        try { Directory.CreateDirectory(dir); } catch (Exception e) { Debug.LogWarning("[AutoPlaytestBot] Gagal buat folder log: " + e.Message); }
        _logPath = Path.Combine(dir, "PlaytestLog_2026-11-25.txt");
        try { File.WriteAllText(_logPath, ""); } catch (Exception e) { Debug.LogWarning("[AutoPlaytestBot] Gagal reset log: " + e.Message); }

        Log("=== AutoPlaytestBot — Api Di Bawah Tanah ===");
        Log("Tanggal: 2026-11-25 WIB. TimeScale: " + TIME_SCALE + ". Sesi: " + TOTAL_SESSIONS + " (seed " + _baseSeed + ", +" + (_baseSeed + 1) + ", +" + (_baseSeed + 2) + ").");
        if (_tuning != null)
        {
            Log(string.Format("Tuning (dari DefaultFireTuning.asset): selfGrowth={0} spreadRate={1} ignitionEnd={2} dryRate0={3} minMoisture={4} tank={5} dogCd={6} hose={7}/{8} desaDmg={9} cap desa, protect={10} dtk, sesi={11} dtk",
                _tuning.selfGrowth, _tuning.spreadRate, _tuning.ignitionIntervalEnd, _tuning.dryRate0, _tuning.minMoisture,
                _tuning.maxWaterCapacity, _tuning.dogCallCooldown, _tuning.hoseHeatCenter, _tuning.hoseHeatNeighbor,
                _tuning.villageDamagePerCell, _tuning.villageProtectTime, _tuning.sessionDuration));
        }
        Log("Model info: info pemain saja — sel terbakar via OnCellIgnitedVisible, bara via tanda anjing (OnDogAreaMarked) + probe 0,3 dtk/sel. TIDAK pakai OnEmberSpawned, TIDAK scan grid untuk bara. Gerakan BFS (kanal/obstacle diblokir). Stamina virtual (drain 15, regen 20, delay 0,8, min 15). TIDAK gali parit. Bot memakai API game yang sama (TrySprayHose, CallDog, isi ulang kanal).");
        Log("");

        Time.timeScale = TIME_SCALE;
        _running = true;

        if (!_gm.IsGameActive)
        {
            // Sesi sudah berakhir sebelum bot ditambah — mulai sesi baru.
            Log("[Bot] Game tidak aktif saat bot mulai — memulai sesi 1 baru.");
            BeginNextSession();
        }
        else
        {
            BeginSessionStats();
            InitialBurningScan();
            Log(string.Format("[Sesi 1] seed {0} — bot bergabung di t={1:F1} dtk (sesi sudah jalan).", _baseSeed, _gm.SessionTime));
        }
    }

    private void Update()
    {
        if (!_running || _gm == null) return;

        if (ApiDiBawahTanah.Buffs.CardDraftUI.IsOpen && ApiDiBawahTanah.Buffs.CardDraftDirector.Instance != null)
        {
            ApiDiBawahTanah.Buffs.CardDraftDirector.Instance.PickCard(0);
            return;
        }

        if (_pendingRestart)
        {
            _restartDelay -= Time.deltaTime;
            if (_restartDelay <= 0f)
            {
                _pendingRestart = false;
                BeginNextSession();
            }
            return;
        }

        if (!_gm.IsGameActive)
        {
            if (!_endHandled)
            {
                _endHandled = true;
                HandleSessionEnd();
            }
            return;
        }

        float dt = Time.deltaTime;
        float sessionTime = _gm.SessionTime;

        // Sampel timeline tiap 30 dtk game time
        if (sessionTime >= _nextTimeline)
        {
            LogTimeline();
            _nextTimeline += TIMELINE_EVERY;
        }

        // Peak burning (hanya sel terbakar aktif, bukan hangus)
        int burningNow = CountBurning();
        if (burningNow > _peakBurning)
        {
            _peakBurning = burningNow;
            _peakBurningTime = sessionTime;
        }
        if (_firstOver5Time < 0f && burningNow >= 5)
        {
            _firstOver5Time = sessionTime;
        }

        // Zona kedaluwarsa
        if (_hasZone && sessionTime > _zoneExpiresAt)
        {
            _hasZone = false;
            _probeQueue.Clear();
            _hasProbeCell = false;
            _probeEngaged = false;
            if (_objective == Objective.Probe) _objective = Objective.None;
        }

        // Keputusan tiap 0,25 dtk
        _decisionTimer -= dt;
        if (_decisionTimer <= 0f)
        {
            _decisionTimer = DECISION_INTERVAL;
            DecideObjective();
        }

        // Eksekusi tujuan
        ExecuteObjective(dt);
    }

    // ---------------- Event handlers (info pemain) ----------------
    private void OnCellIgnited(GridCoord c)
    {
        _burning.Add(c);
    }

    private void OnCellExtinguished(GridCoord c)
    {
        _burning.Remove(c);
        float rainAt = _tuning != null ? _tuning.sessionDuration : 480f;
        if (_gm != null && _gm.IsGameActive && _gm.SessionTime < rainAt)
        {
            _extinguishedPreRain++;
        }
        if (_engagedBurning.Contains(c))
        {
            _engagedBurning.Remove(c);
            _burningExtinguished++;
        }
    }

    private void OnDogAreaMarked(GridCoord coord, int radius, float duration)
    {
        _hasZone = true;
        _zoneCenter = coord;
        _zoneExpiresAt = (_gm != null ? _gm.SessionTime : 0f) + duration;
        _hasProbeCell = false;
        _probeEngaged = false;
        BuildProbeQueue(coord);
        Log(string.Format("[t={0:F0}] Anjing menandai zona di {1} (radius {2} sel, {3:F0} dtk).", _gm != null ? _gm.SessionTime : 0f, coord, radius, duration));
    }

    private void OnLevelEnded(bool won, string reason)
    {
        _lastLoseReason = won ? "Menang" : reason;
    }

    // ---------------- Keputusan ----------------
    private void DecideObjective()
    {
        if (_sim == null || _sim.Grid == null) { _objective = Objective.None; return; }

        float water = _tank != null ? _tank.CurrentWater : 0f;
        bool sprayingVillage = _objective == Objective.Spray && _objectiveIsVillage;

        // 1. Air menipis -> isi ulang (kecuali sedang memadamkan sel desa dan masih ada air)
        if (water < REFILL_BELOW && !(sprayingVillage && water > 10f))
        {
            SetObjective(Objective.Refill, FindRefillCell());
            return;
        }

        // 2. Sel desa terbakar (prioritas tertinggi)
        GridCoord vill = FindNearestBurning(true);
        if (vill.x >= 0)
        {
            SetObjective(Objective.Spray, vill, true);
            return;
        }

        // 3. Sel terbakar lain (terdekat)
        GridCoord burn = FindNearestBurning(false);
        if (burn.x >= 0)
        {
            SetObjective(Objective.Spray, burn, false);
            return;
        }

        // 4. Zona anjing
        if (_hasZone && _probeQueue.Count > 0)
        {
            SetObjective(Objective.Probe, _probeQueue.Peek());
            return;
        }

        // 5. Panggil anjing kalau siap
        if (_dog != null && _dog.IsReady)
        {
            _dog.CallDog();
            _dogCallCount++;
            Log(string.Format("[t={0:F0}] Bot memanggil anjing (ke-{1}).", _gm.SessionTime, _dogCallCount));
            _objective = Objective.WaitDog;
            _hasPath = false;
            return;
        }

        // 6. Idle: top-up air kalau kurang
        if (water < 120f)
        {
            SetObjective(Objective.Refill, FindRefillCell());
            return;
        }

        _objective = Objective.None;
        _hasPath = false;
    }

    private void SetObjective(Objective obj, GridCoord cell, bool isVillage = false)
    {
        if (_objective != obj || _objectiveCell != cell)
        {
            _objective = obj;
            _objectiveCell = cell;
            _objectiveIsVillage = isVillage;
            _hasPath = false;
            _stuckCount = 0;
            _sidestepTimer = 0f;
            if (obj == Objective.Spray && _tools != null)
            {
                _tools.SelectTool(ToolController.ToolType.Water);
            }
        }
    }

    private GridCoord FindNearestBurning(bool villageOnly)
    {
        Vector3 pp = _player.transform.position;
        GridCoord best = new GridCoord(-1, -1);
        float bestD = float.MaxValue;
        var grid = _sim.Grid;
        foreach (var c in _burning)
        {
            if (!grid.IsValidCoord(c)) continue;
            if (_badCells.Contains(c)) continue;
            if (villageOnly && grid.GetCellType(c) != CellType.Village) continue;
            // sel yang sudah padam tapi event belum sampai — cek heat saat ini;
            // sel hangus (>= 1.0) permanen, jangan disemprot
            float hc = grid.GetHeat(c);
            if (hc < 0.7f || hc >= 1.0f) continue;
            float d = (new Vector3(c.x * _cellSize, 0f, c.z * _cellSize) - pp).sqrMagnitude;
            if (d < bestD) { bestD = d; best = c; }
        }
        return best;
    }

    private GridCoord FindRefillCell()
    {
        // Sel darat terdekat yang bersebelahan (8 arah) dengan sel kanal.
        var grid = _sim.Grid;
        GridCoord pc = CurrentCell();
        GridCoord best = new GridCoord(-1, -1);
        float bestD = float.MaxValue;
        for (int x = 0; x < grid.Width; x++)
        {
            for (int z = 0; z < grid.Height; z++)
            {
                if (grid.GetCellType(x, z) != CellType.Canal) continue;
                foreach (var d in GridCoord.Neighbors8)
                {
                    GridCoord n = new GridCoord(x, z) + d;
                    if (!grid.IsValidCoord(n)) continue;
                    if (_badCells.Contains(n)) continue;
                    CellType t = grid.GetCellType(n);
                    if (t == CellType.Canal || t == CellType.Obstacle) continue;
                    float dist = (n.x - pc.x) * (n.x - pc.x) + (n.z - pc.z) * (n.z - pc.z);
                    if (dist < bestD) { bestD = dist; best = n; }
                }
            }
        }
        return best;
    }

    private void BuildProbeQueue(GridCoord center)
    {
        _probeQueue.Clear();
        var grid = _sim.Grid;
        var ordered = new List<GridCoord>();
        if (grid != null && grid.IsValidCoord(center) && grid.IsFlammable(center)) ordered.Add(center);
        for (int r = 1; r <= 2; r++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                    GridCoord c = new GridCoord(center.x + dx, center.z + dz);
                    // Hanya sel yang bisa terbakar — bara tidak mungkin di kanal/jembatan/parit
                    if (grid != null && grid.IsValidCoord(c) && grid.IsFlammable(c)) ordered.Add(c);
                }
            }
        }
        int n = Math.Min(ordered.Count, MAX_ZONE_PROBES);
        for (int i = 0; i < n; i++) _probeQueue.Enqueue(ordered[i]);
    }

    // ---------------- Eksekusi ----------------
    private void ExecuteObjective(float dt)
    {
        switch (_objective)
        {
            case Objective.None:
            case Objective.WaitDog:
                _tools?.StopSpraying();
                return;

            case Objective.Refill:
                if (_objectiveCell.x < 0) { _objective = Objective.None; return; }
                if (MoveToCell(_objectiveCell, dt))
                {
                    // Sudah sampai di tepi kanal — tunggu sampai penuh
                    if (_tank != null && _tank.CurrentWater >= REFILL_UNTIL)
                    {
                        if (_wasRefilling) { _refillCount++; _wasRefilling = false; }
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
                return;

            case Objective.Spray:
                ExecuteSpray(dt);
                return;

            case Objective.Probe:
                ExecuteProbe(dt);
                return;
        }
    }

    private void ExecuteSpray(float dt)
    {
        var grid = _sim.Grid;
        if (_objectiveCell.x < 0 || grid == null || !grid.IsValidCoord(_objectiveCell))
        {
            _objective = Objective.None;
            return;
        }

        // Sel sudah padam atau sudah hangus permanen?
        float targetHeat = grid.GetHeat(_objectiveCell);
        if (targetHeat < 0.2f || targetHeat >= 1.0f)
        {
            _tools?.StopSpraying();
            _objective = Objective.None;
            _hasPath = false;
            return;
        }

        Vector3 targetPos = CellCenter(_objectiveCell);
        float dist = HorizontalDistance(_player.transform.position, targetPos);

        if (dist > SPRAY_RANGE_M)
        {
            _tools?.StopSpraying();
            MoveToCell(_objectiveCell, dt);
            return;
        }

        // Dalam jangkauan — semprot terus sampai padam
        if (_tank == null || _tank.CurrentWater <= 0.05f)
        {
            _tools?.StopSpraying();
            _objective = Objective.None;
            return;
        }
        _engagedBurning.Add(_objectiveCell);
        _tools.TrySprayHose(_objectiveCell, grid, _player.transform.position, _cellSize, dt,
            new Vector3(_objectiveCell.x * _cellSize, 0.1f, _objectiveCell.z * _cellSize));
    }

    private void ExecuteProbe(float dt)
    {
        var grid = _sim.Grid;
        if (!_hasZone || _probeQueue.Count == 0)
        {
            _objective = Objective.None;
            _hasProbeCell = false;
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

        Vector3 targetPos = CellCenter(_probeCell);
        float dist = HorizontalDistance(_player.transform.position, targetPos);

        if (dist > SPRAY_RANGE_M)
        {
            _tools?.StopSpraying();
            MoveToCell(_probeCell, dt);
            return;
        }

        if (_tank == null || _tank.CurrentWater <= 0.05f)
        {
            _tools?.StopSpraying();
            _objective = Objective.None;
            return;
        }

        // Semprot probe 0,3 dtk, lalu cek apakah sel ini panas
        _tools.TrySprayHose(_probeCell, grid, _player.transform.position, _cellSize, dt,
            new Vector3(_probeCell.x * _cellSize, 0.1f, _probeCell.z * _cellSize));
        _probeSprayTimer += dt;

        if (_probeEngaged)
        {
            // Sudah ketemu bara — semprot terus sampai padam
            if (grid.GetHeat(_probeCell) < 0.2f)
            {
                _tools?.StopSpraying();
                _probeQueue.Clear();
                _hasZone = false;
                _hasProbeCell = false;
                _probeEngaged = false;
                _zoneFound++;
                _objective = Objective.None;
                _hasPath = false;
            }
            return;
        }

        if (_probeSprayTimer >= PROBE_SPRAY_TIME)
        {
            if (grid.GetHeat(_probeCell) >= 0.2f)
            {
                // Ketemu bara — lanjut semprot sel ini
                _probeEngaged = true;
            }
            else
            {
                // Dingin — lanjut ke sel berikutnya
                _probeQueue.Dequeue();
                _hasProbeCell = false;
                _tools?.StopSpraying();
                if (_probeQueue.Count == 0)
                {
                    _hasZone = false;
                    _zoneMissed++;
                    Log(string.Format("[t={0:F0}] Zona anjing {1} tidak ketemu bara (probe habis).", _gm.SessionTime, _zoneCenter));
                    _objective = Objective.None;
                    _hasPath = false;
                }
            }
        }
    }

    // ---------------- Gerakan ----------------
    // Menggerakkan pemain ke sel tujuan lewat BFS. Return true kalau sudah
    // sampai (dalam 0,5 m dari pusat sel).
    private bool MoveToCell(GridCoord goal, float dt)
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
                _unreachableTargets++;
                _badCells.Add(goal);
                Log(string.Format("[t={0:F0}] Tidak ada jalur ke {1} — target dilepas.", _gm.SessionTime, goal));
                _objective = Objective.None;
                return false;
            }
        }

        Vector3 pp = _player.transform.position;
        Vector3 goalPos = CellCenter(goal);
        if (HorizontalDistance(pp, goalPos) < 0.5f) return true;

        // Sprint kalau tujuan masih jauh
        _sprintWanted = HorizontalDistance(pp, goalPos) > SPRINT_MIN_DIST;

        // Sidestep saat nyangkut
        if (_sidestepTimer > 0f)
        {
            _sidestepTimer -= dt;
            MoveStep(_sidestepDir, dt, false);
            return false;
        }

        if (_pathIndex >= _path.Count)
        {
            // Jalur habis tapi belum sampai — jalan lurus ke tujuan
            MoveStep((goalPos - pp).normalized, dt, true);
            return HorizontalDistance(_player.transform.position, goalPos) < 0.5f;
        }

        Vector3 wp = CellCenter(_path[_pathIndex]);
        Vector3 to = wp - pp; to.y = 0f;
        if (to.magnitude < 0.4f)
        {
            _pathIndex++;
            return false;
        }

        MoveStep(to.normalized, dt, true);

        // Deteksi nyangkut: jarak ke tujuan tidak berkurang
        float dGoal = HorizontalDistance(_player.transform.position, goalPos);
        if (dGoal < _bestDistToGoal - 0.05f)
        {
            _bestDistToGoal = dGoal;
            _stuckTimer = 0f;
        }
        else
        {
            _stuckTimer += dt;
            if (_stuckTimer > STUCK_TIME)
            {
                _stuckTimer = 0f;
                _stuckCount++;
                if (_stuckCount >= MAX_STUCK_PER_TARGET)
                {
                    _unreachableTargets++;
                    _badCells.Add(goal);
                    Log(string.Format("[t={0:F0}] Nyangkut 3x menuju {1} — target dilepas.", _gm.SessionTime, goal));
                    _objective = Objective.None;
                    _hasPath = false;
                    return false;
                }
                // Sidestep tegak lurus arah gerak, bergantian kiri/kanan
                Vector3 dir = to.normalized;
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x) * _sidestepSign;
                _sidestepSign = -_sidestepSign;
                _sidestepDir = perp;
                _sidestepTimer = 1.5f;
                Log(string.Format("[t={0:F0}] Nyangkut di {1} — sidestep.", _gm.SessionTime, CurrentCell()));
            }
        }
        return false;
    }

    private void MoveStep(Vector3 dir, float dt, bool allowSprint)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;

        bool sprint = false;
        if (allowSprint)
        {
            // Sprint hanya kalau target jauh — dihitung di pemanggil lewat jarak;
            // di sini: sprint kalau stamina virtual mengizinkan dan sedang menuju target jauh.
            // (Keputusan sprint diambil di MoveToCell lewat _sprintWanted.)
            sprint = _sprintWanted && !_vExhausted && _vStam > SPRINT_MIN_STAMINA;
        }

        float speed = sprint ? SPRINT_SPEED : WALK_SPEED;
        if (_tools != null && _tools.IsSpraying) speed *= (_tuning != null ? _tuning.spraySpeedFactor : 0.6f);

        // Stamina virtual
        if (sprint)
        {
            _vStam = Mathf.Max(0f, _vStam - V_DRAIN * dt);
            _vRegenTimer = 0f;
            if (_vStam <= 0f) { _vStam = 0f; _vExhausted = true; }
        }
        else
        {
            _vRegenTimer += dt;
            if (_vRegenTimer >= V_REGEN_DELAY && _vStam < V_MAX_STAMINA)
            {
                _vStam = Mathf.Min(V_MAX_STAMINA, _vStam + V_REGEN * dt);
                if (_vExhausted && _vStam >= V_MIN_TO_SPRINT) _vExhausted = false;
            }
        }

        if (_cc != null)
        {
            _cc.Move(dir * speed * dt);
        }
        else
        {
            _player.transform.position += dir * speed * dt;
        }
    }

    private bool _sprintWanted = false;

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
            foreach (var d in GridCoord.Cardinals)
            {
                GridCoord n = cur + d;
                if (!grid.IsValidCoord(n) || prev.ContainsKey(n)) continue;
                if (IsBlocked(n)) continue;
                prev[n] = cur;
                q.Enqueue(n);
            }
        }
        if (!prev.ContainsKey(to)) return null;
        var path = new List<GridCoord>();
        GridCoord c = to;
        while (!(c == from)) { path.Add(c); c = prev[c]; }
        path.Reverse();
        return path;
    }

    private bool IsBlocked(GridCoord c)
    {
        CellType t = _sim.Grid.GetCellType(c);
        if (t == CellType.Obstacle) return true;
        if (t == CellType.Canal) return true; // Jembatan (Bridge) boleh dilewati
        return false;
    }

    // ---------------- Sesi ----------------
    private void BeginSessionStats()
    {
        _burning.Clear();
        _hasZone = false;
        _probeQueue.Clear();
        _hasProbeCell = false;
        _probeEngaged = false;
        _objective = Objective.None;
        _hasPath = false;
        _path = null;
        _extinguishedPreRain = 0;
        _burningExtinguished = 0;
        _refillCount = 0;
        _dogCallCount = 0;
        _zoneFound = 0;
        _zoneMissed = 0;
        _unreachableTargets = 0;
        _peakBurning = 0;
        _peakBurningTime = 0f;
        _firstOver5Time = -1f;
        _nextTimeline = TIMELINE_EVERY;
        _wasRefilling = false;
        _engagedBurning.Clear();
        _endHandled = false;
        _lastLoseReason = "";
        _vStam = V_MAX_STAMINA;
        _vExhausted = false;
        _vRegenTimer = 0f;
        _sprintWanted = false;
        if (_tools != null) _tools.SelectTool(ToolController.ToolType.Water);
        Time.timeScale = TIME_SCALE;
    }

    private void InitialBurningScan()
    {
        // Hanya sel TERBAKAR (terlihat di layar) — bukan bara tersembunyi.
        var grid = _sim.Grid;
        if (grid == null) return;
        for (int x = 0; x < grid.Width; x++)
        {
            for (int z = 0; z < grid.Height; z++)
            {
                float h = grid.GetHeat(x, z);
                if (h >= 0.7f && h < 1.0f) _burning.Add(new GridCoord(x, z));
            }
        }
    }

    private void BeginNextSession()
    {
        int seed = (_sessionIndex == 0) ? _baseSeed : _baseSeed + _sessionIndex;
        if (_gm.CurrentLevelData != null)
        {
            _gm.CurrentLevelData.seed = seed;
        }
        Log(string.Format("--- Sesi {0} (seed {1}) ---", _sessionIndex + 1, seed));
        BeginSessionStats();
        _gm.StartLevel();
        InitialBurningScan();
        Log(string.Format("[Sesi {0}] Mulai. Seed {1}.", _sessionIndex + 1, seed));
    }

    private void HandleSessionEnd()
    {
        float sessionTime = _gm.SessionTime;
        float remaining = _gm.TimeRemaining;
        bool won = _gm.HasWon;
        if (won) _wins++;

        // Statistik akhir (pengukuran, bukan keputusan)
        var grid = _sim.Grid;
        int scorchedTotal = 0;
        int scorchedForest = 0;
        int totalForest = 0;
        int burningNow = 0;
        if (grid != null)
        {
            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    float h = grid.GetHeat(x, z);
                    CellType t = grid.GetCellType(x, z);
                    if (t == CellType.Forest) totalForest++;
                    if (h >= 1.0f)
                    {
                        scorchedTotal++;
                        if (t == CellType.Forest) scorchedForest++;
                    }
                    if (h >= 0.7f && h < 1.0f) burningNow++;
                }
            }
        }
        float forestPct = totalForest > 0 ? (float)scorchedForest / totalForest * 100f : 0f;
        float villageHp = _village != null ? _village.CurrentIntegrity : -1f;
        string result = won ? "MENANG" : "KALAH";
        string why = won ? "Hujan turun (t=490)" : _lastLoseReason;

        Log(string.Format("HASIL Sesi {0}: {1} | {2} | t={3:F0} dtk (sisa {4:F0} dtk) | desa {5:F0}/100 | hutan hangus {6:F1}% ({7}/{8}) | sel hangus {9} | sel terbakar akhir {10} | sel dipadamkan bot (pra-hujan) {11} | sel terbakar dipadamkan {12} | isi ulang {13}x | panggil anjing {14}x | zona ketemu {15} / gagal {16} | target tak terjangkau {17}x | peak burning {18} sel (t={19:F0}) | pertama >=5 sel terbakar t={20}",
            _sessionIndex + 1, result, why, sessionTime, remaining, villageHp, forestPct, scorchedForest, totalForest,
            scorchedTotal, burningNow, _extinguishedPreRain, _burningExtinguished, _refillCount, _dogCallCount,
            _zoneFound, _zoneMissed, _unreachableTargets, _peakBurning, _peakBurningTime,
            _firstOver5Time < 0f ? -1f : _firstOver5Time));

        _sessionIndex++;
        if (_sessionIndex < TOTAL_SESSIONS)
        {
            _pendingRestart = true;
            _restartDelay = 1.0f;
            Log(string.Format("Sesi {0} berikutnya dalam 1 dtk...", _sessionIndex + 1));
        }
        else
        {
            FinishAll();
        }
    }

    private void FinishAll()
    {
        float realSecs = Time.realtimeSinceStartup - _realStartTime;
        Log("");
        Log("=== RINGKASAN ===");
        Log(string.Format("Sesi: {0} menang / {1} kalah (dari {2}). Waktu real total: {3:F0} dtk (timeScale {4}).",
            _wins, TOTAL_SESSIONS - _wins, TOTAL_SESSIONS, realSecs, TIME_SCALE));
        Log("Catatan: bot TIDAK memakai parit dan TIDAK memakai info bara tersembunyi — hasilnya adalah batas bawah untuk pemain manusia yang memakai semua alat.");
        Log("=== SELESAI ===");

        // Kembalikan seed asset ke nilai awal (di memori; file di disk tidak diubah)
        if (_gm != null && _gm.CurrentLevelData != null)
        {
            _gm.CurrentLevelData.seed = _baseSeed;
        }
        Time.timeScale = 1f;
        _running = false;
        Debug.Log("[AutoPlaytestBot] Semua sesi selesai. Log: " + _logPath);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    // ---------------- Util ----------------
    private void LogTimeline()
    {
        float t = _gm.SessionTime;
        float villageHp = _village != null ? _village.CurrentIntegrity : -1f;
        float water = _tank != null ? _tank.CurrentWater : -1f;
        Log(string.Format("[t={0:F0}] sisa {1:F0} dtk | terbakar {2} sel | desa {3:F0} | air {4:F0} | padam {5} | anjing cd {6:F0} dtk",
            t, _gm.TimeRemaining, CountBurning(), villageHp, water, _extinguishedPreRain,
            _dog != null ? _dog.CooldownRemaining : -1f));
    }

    private int CountBurning()
    {
        var grid = _sim != null ? _sim.Grid : null;
        if (grid == null) return _burning.Count;
        int n = 0;
        foreach (var c in _burning)
        {
            if (!grid.IsValidCoord(c)) continue;
            float h = grid.GetHeat(c);
            if (h >= 0.7f && h < 1.0f) n++;
        }
        return n;
    }

    private void Log(string line)
    {
        Debug.Log("[AutoPlaytestBot] " + line);
        if (!string.IsNullOrEmpty(_logPath))
        {
            try { File.AppendAllText(_logPath, line + "\n"); } catch (Exception) { /* abaikan */ }
        }
    }

    private GridCoord CurrentCell()
    {
        Vector3 p = _player.transform.position;
        return new GridCoord(Mathf.RoundToInt(p.x / _cellSize), Mathf.RoundToInt(p.z / _cellSize));
    }

    private Vector3 CellCenter(GridCoord c)
    {
        return new Vector3(c.x * _cellSize, 0f, c.z * _cellSize);
    }

    private float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
#endif
