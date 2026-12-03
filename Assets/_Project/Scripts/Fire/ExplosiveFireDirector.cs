using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Player;
using ApiDiBawahTanah.Audio;

namespace ApiDiBawahTanah.Fire
{
    /// <summary>
    /// Rare Special Explosive Peat Fire ("Api Letup / Kantung Metana"):
    /// - Appears infrequently (~75-105s) on an active open fire cell.
    /// - Telegraphs for ~5.5s so the player can rush to douse/defuse it (bonus +10% Bom Air charge).
    /// - If not defused in time, erupts violently and launches 1-2 airborne fireballs across
    ///   rivers (Canal) and firebreaks (Trench) to ignite spot fires on the opposite side.
    /// </summary>
    public class ExplosiveFireDirector : MonoBehaviour
    {
        public static ExplosiveFireDirector Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null || Object.FindAnyObjectByType<ExplosiveFireDirector>() != null) return;
            var go = new GameObject("System_ExplosiveFireDirector");
            DontDestroyOnLoad(go);
            go.AddComponent<ExplosiveFireDirector>();
        }

        [SerializeField] private FireSimulator simulator;
        [SerializeField] private FireTuning tuning;

        public bool HasActiveArmedFire => _armed;
        public GridCoord ArmedCoord => _armedCoord;
        public float FuseRemaining => _armed ? _fuseTimer : 0f;
        public float FuseDuration => _armedDuration;

        private bool _armed = false;
        private GridCoord _armedCoord = new GridCoord(-1, -1);
        private Vector3 _armedWorldPos;
        private float _fuseTimer = 0f;
        private float _armedDuration = 5.5f;
        private float _nextTriggerSessionTime = 75f;
        private float _refResolveTimer = 0f;
        private readonly List<GridCoord> _barrierAdjacentBuffer = new List<GridCoord>(32);
        private readonly List<GridCoord> _generalBurningBuffer = new List<GridCoord>(64);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            ResolveRefs();
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += HandleLevelStarted;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= HandleLevelStarted;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            simulator = null;
            tuning = null;
            ResetForFreshMission();
        }

        private void ResolveRefs()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (tuning == null && simulator != null) tuning = simulator.Tuning;
            if (tuning == null && GameManager.Instance != null) tuning = GameManager.Instance.CurrentFireTuning;
        }

        private void HandleLevelStarted()
        {
            ResetForFreshMission();
        }

        public void ResetForFreshMission()
        {
            StopAllCoroutines();
            _armed = false;
            _armedCoord = new GridCoord(-1, -1);
            _fuseTimer = 0f;
            ResolveRefs();

            float firstDelay = tuning != null ? tuning.explosiveFireFirstDelay : 115f;
            _nextTriggerSessionTime = firstDelay;
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsGameActive || Cutscenes.CutsceneState.IsActive) return;

            if (simulator == null || tuning == null)
            {
                _refResolveTimer -= Time.unscaledDeltaTime;
                if (_refResolveTimer <= 0f)
                {
                    _refResolveTimer = 0.5f;
                    ResolveRefs();
                }
            }
            var grid = simulator != null ? simulator.Grid : gm.Grid;
            if (grid == null || tuning == null) return;

            if (_armed)
            {
                // Defuse check: if player douses the source cell cool enough (< defuseHeat), cancel eruption!
                float heat = grid.GetHeat(_armedCoord);
                if (heat < tuning.explosiveFireDefuseHeat)
                {
                    GridCoord defusedCoord = _armedCoord;
                    _armed = false;
                    _armedCoord = new GridCoord(-1, -1);
                    GameEvents.TriggerExplosiveFireDefused(defusedCoord);
                    WaterUltimateController.Instance?.AddCharge(10f);
                    GameEvents.TriggerWarningToast("Api Letup dijinakkan! (+10% Bom Air)");
                    return;
                }

                // Keep source alive just below scorched until fuse finishes unless doused
                if (heat >= tuning.scorchedThreshold - 0.02f)
                {
                    grid.SetHeat(_armedCoord, tuning.scorchedThreshold - 0.04f);
                }

                _fuseTimer -= Time.deltaTime;
                if (_fuseTimer <= 0f)
                {
                    DetonateArmedFire(grid);
                }
            }
            else if ((TutorialDirector.Instance == null || !TutorialDirector.Instance.ShouldPauseEscalation)
                     && gm.SessionTime >= _nextTriggerSessionTime && gm.SessionTime < tuning.sessionDuration - 18f)
            {
                if (TryArmRandomBurningCell(grid))
                {
                    float minInt = Mathf.Max(25f, tuning.explosiveFireIntervalMin);
                    float maxInt = Mathf.Max(minInt, tuning.explosiveFireIntervalMax);
                    _nextTriggerSessionTime = gm.SessionTime + Random.Range(minInt, maxInt);
                }
                else
                {
                    // Retry shortly if no open fire exists yet
                    _nextTriggerSessionTime = gm.SessionTime + 12f;
                }
            }
        }

        private bool TryArmRandomBurningCell(FireGrid grid)
        {
            var barrierAdjacentBurning = _barrierAdjacentBuffer;
            var generalBurning = _generalBurningBuffer;
            barrierAdjacentBurning.Clear();
            generalBurning.Clear();

            for (int x = 1; x < grid.Width - 1; x++)
            {
                for (int z = 1; z < grid.Height - 1; z++)
                {
                    CellType ct = grid.GetCellType(x, z);
                    if (ct != CellType.Ground && ct != CellType.Forest) continue;

                    float h = grid.GetHeat(x, z);
                    if (h < tuning.burningThreshold || h >= tuning.scorchedThreshold) continue;

                    GridCoord c = new GridCoord(x, z);
                    if (HasBarrierWithinRange(grid, c, tuning.explosiveFireMaxJumpCells))
                        barrierAdjacentBurning.Add(c);
                    else
                        generalBurning.Add(c);
                }
            }

            List<GridCoord> pool = barrierAdjacentBurning.Count > 0 ? barrierAdjacentBurning : generalBurning;
            if (pool.Count == 0) return false;

            GridCoord pick = pool[Random.Range(0, pool.Count)];
            ArmAtCoord(grid, pick, tuning.explosiveFireFuseDuration);
            return true;
        }

        private void ArmAtCoord(FireGrid grid, GridCoord coord, float fuseDuration)
        {
            float cs = tuning != null ? tuning.cellSize : MapLayoutData.CellSize;
            _armed = true;
            _armedCoord = coord;
            _armedWorldPos = new Vector3(coord.x * cs, 0.25f, coord.z * cs);
            _armedDuration = Mathf.Max(1.0f, fuseDuration);
            _fuseTimer = _armedDuration;

            if (grid.GetHeat(coord) < tuning.burningThreshold)
            {
                grid.SetHeat(coord, 0.85f);
                grid.SetMoisture(coord, Mathf.Min(grid.GetMoisture(coord), 0.15f));
                GameEvents.TriggerCellIgnitedVisible(coord);
            }

            GameEvents.TriggerExplosiveFireArmed(_armedCoord, _armedWorldPos, _armedDuration);
            GameEvents.TriggerWarningToast("API LETUP muncul! Padamkan sebelum meledak nyebrang sungai/parit!");
        }

        public bool DevTriggerExplosiveFire(float customFuse = 3.5f)
        {
            ResolveRefs();
            var gm = GameManager.Instance;
            var grid = simulator != null ? simulator.Grid : gm?.Grid;
            if (grid == null || tuning == null) return false;

            if (_armed) return true;

            if (TryArmRandomBurningCell(grid))
            {
                _fuseTimer = Mathf.Clamp(customFuse, 0.8f, 8f);
                _armedDuration = _fuseTimer;
                GameEvents.TriggerExplosiveFireArmed(_armedCoord, _armedWorldPos, _armedDuration);
                return true;
            }

            // Pick a dramatic river/trench-adjacent cell near center-west (e.g. (16, 15) across river)
            GridCoord fallback = new GridCoord(16, 15);
            if (!grid.IsValidCoord(fallback) || !grid.IsFlammable(fallback))
            {
                fallback = new GridCoord(14, 24);
            }
            if (grid.IsValidCoord(fallback) && grid.IsFlammable(fallback))
            {
                ArmAtCoord(grid, fallback, customFuse);
                return true;
            }
            return false;
        }

        private void DetonateArmedFire(FireGrid grid)
        {
            GridCoord origin = _armedCoord;
            Vector3 originWorld = _armedWorldPos;
            _armed = false;
            _armedCoord = new GridCoord(-1, -1);

            int projectileCount = tuning != null ? Mathf.Clamp(tuning.explosiveFireProjectileCount, 1, 3) : 2;
            List<GridCoord> targets = FindJumpTargets(grid, origin, projectileCount);

            if (targets.Count == 0) return;

            float cs = tuning != null ? tuning.cellSize : MapLayoutData.CellSize;
            float flightDur = tuning != null ? Mathf.Clamp(tuning.explosiveFireFlightDuration, 0.5f, 2.0f) : 1.15f;

            Vector3[] landingWorlds = new Vector3[targets.Count];
            for (int i = 0; i < targets.Count; i++)
            {
                landingWorlds[i] = new Vector3(targets[i].x * cs, 0.15f, targets[i].z * cs);
            }

            GameEvents.TriggerExplosiveFireErupted(originWorld, landingWorlds, flightDur);
            AudioManager.Instance?.PlaySurfaceBlowoutSFX(originWorld, 34f);
            AudioManager.Instance?.PlayThunderRumblingSFX();
            CameraFollow.Instance?.AddTraumaAtPosition(originWorld, 0.38f, 34f);
            GameEvents.TriggerWarningToast($"API LETUP MELEDAK! {targets.Count} bara api melompat melewati sungai/parit!");

            StartCoroutine(LandingSequenceRoutine(grid, targets, landingWorlds, flightDur));
        }

        private IEnumerator LandingSequenceRoutine(FireGrid grid, List<GridCoord> coords, Vector3[] worldPositions, float flightDuration)
        {
            yield return new WaitForSeconds(flightDuration);

            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) yield break;

            for (int i = 0; i < coords.Count; i++)
            {
                GridCoord c = coords[i];
                if (!grid.IsValidCoord(c) || !grid.IsFlammable(c)) continue;

                // Spot fire erupts visibly on landing
                float newHeat = Mathf.Max(grid.GetHeat(c), 0.78f);
                if (newHeat < 1.0f)
                {
                    grid.SetHeat(c, newHeat);
                    grid.SetMoisture(c, Mathf.Min(grid.GetMoisture(c), 0.18f));
                    GameEvents.TriggerCellIgnitedVisible(c);
                }

                // Warm up 1-2 immediate neighbors into hidden embers
                int warmed = 0;
                for (int n = 0; n < GridCoord.Cardinals.Length && warmed < 2; n++)
                {
                    GridCoord nb = c + GridCoord.Cardinals[n];
                    if (grid.IsValidCoord(nb) && grid.IsFlammable(nb) && grid.GetHeat(nb) < tuning.smolderingThreshold)
                    {
                        CellType nbt = grid.GetCellType(nb);
                        if (nbt == CellType.Village) continue;
                        grid.SetHeat(nb, 0.45f);
                        grid.SetMoisture(nb, Mathf.Min(grid.GetMoisture(nb), 0.22f));
                        warmed++;
                    }
                }

                GameEvents.TriggerExplosiveFireLanded(c, worldPositions[i]);
                AudioManager.Instance?.PlaySurfaceBlowoutSFX(worldPositions[i], 28f);
            }
        }

        private List<GridCoord> FindJumpTargets(FireGrid grid, GridCoord origin, int maxCount)
        {
            int minJump = tuning != null ? Mathf.Max(3, tuning.explosiveFireMinJumpCells) : 4;
            int maxJump = tuning != null ? Mathf.Max(minJump + 1, tuning.explosiveFireMaxJumpCells) : 9;

            var barrierCrossCandidates = new List<GridCoord>();
            var fallbackCandidates = new List<GridCoord>();

            for (int x = 1; x < grid.Width - 1; x++)
            {
                for (int z = 1; z < grid.Height - 1; z++)
                {
                    GridCoord c = new GridCoord(x, z);
                    CellType ct = grid.GetCellType(c);
                    if (ct != CellType.Ground && ct != CellType.Forest) continue;
                    if (grid.GetHeat(c) >= tuning.burningThreshold) continue;
                    if (IsNearVillage(grid, c, 3)) continue;

                    float dist = origin.DistanceTo(c);
                    if (dist < minJump || dist > maxJump) continue;

                    if (LineCrossesCanalOrTrench(grid, origin, c))
                        barrierCrossCandidates.Add(c);
                    else
                        fallbackCandidates.Add(c);
                }
            }

            List<GridCoord> pool = barrierCrossCandidates.Count > 0 ? barrierCrossCandidates : fallbackCandidates;
            var picked = new List<GridCoord>();
            if (pool.Count == 0) return picked;

            for (int i = 0; i < maxCount && pool.Count > 0; i++)
            {
                int idx = Random.Range(0, pool.Count);
                GridCoord chosen = pool[idx];
                picked.Add(chosen);

                // Keep multi-projectile landings spread at least 3 cells apart
                for (int j = pool.Count - 1; j >= 0; j--)
                {
                    if (pool[j].DistanceTo(chosen) < 3.0f) pool.RemoveAt(j);
                }
            }

            return picked;
        }

        private static bool HasBarrierWithinRange(FireGrid grid, GridCoord c, int range)
        {
            for (int dx = -range; dx <= range; dx++)
            {
                for (int dz = -range; dz <= range; dz++)
                {
                    GridCoord check = new GridCoord(c.x + dx, c.z + dz);
                    if (!grid.IsValidCoord(check)) continue;
                    CellType t = grid.GetCellType(check);
                    if (t == CellType.Canal || t == CellType.Trench) return true;
                }
            }
            return false;
        }

        private static bool LineCrossesCanalOrTrench(FireGrid grid, GridCoord a, GridCoord b)
        {
            int steps = Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.z - a.z)) * 2;
            if (steps <= 1) return false;
            for (int i = 1; i < steps; i++)
            {
                float t = (float)i / steps;
                int x = Mathf.RoundToInt(Mathf.Lerp(a.x, b.x, t));
                int z = Mathf.RoundToInt(Mathf.Lerp(a.z, b.z, t));
                if (!grid.IsValidCoord(x, z)) continue;
                CellType ct = grid.GetCellType(x, z);
                if (ct == CellType.Canal || ct == CellType.Trench) return true;
            }
            return false;
        }

        private static bool IsNearVillage(FireGrid grid, GridCoord c, int radius)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    GridCoord check = new GridCoord(c.x + dx, c.z + dz);
                    if (grid.IsValidCoord(check) && grid.GetCellType(check) == CellType.Village) return true;
                }
            }
            return false;
        }
    }
}
