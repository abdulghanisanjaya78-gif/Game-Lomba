using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.Fire
{
    public class IgnitionDirector : MonoBehaviour
    {
        [SerializeField] private FireTuning tuning;

        public bool IsActive { get; set; } = true;

        public void DevAdvanceTimer(float deltaSeconds)
        {
            _sessionTimer = Mathf.Max(0f, _sessionTimer + deltaSeconds);
            _nextIgnitionTime = _sessionTimer + GetNextInterval(_sessionTimer);
        }

        public bool DevSpawnRandomEmber()
        {
            if (_grid == null || tuning == null) return false;
            GridCoord playerCoord = GetPlayerGridCoord();
            GridCoord candidate = FindCandidateCell(playerCoord, 3, 25, checkExistingEmbers: false, checkVillageSafe: false);
            if (_grid.IsValidCoord(candidate))
            {
                IgniteCellCluster(candidate, 0.45f, 2);
                GameEvents.TriggerEmberSpawned(candidate);
                return true;
            }
            return false;
        }

        private FireGrid _grid;
        private System.Random _rng;
        private float _sessionTimer = 0f;
        private float _nextIgnitionTime = 0f;
        private Transform _playerTransform;

        public void Initialize(FireGrid grid, FireTuning fireTuning, int seed, Transform player)
        {
            _grid = grid;
            tuning = fireTuning;
            _rng = new System.Random(seed);
            _playerTransform = player;
            _sessionTimer = 0f;
            IsActive = true;

            // 1. Spawn initial ember clusters at t = 0
            SpawnInitialEmbers();

            // 2. Schedule next ember smoothly on the ignition curve (no abrupt 15s spike)
            _nextIgnitionTime = GetNextInterval(0f);
        }

        private void Update()
        {
            if (!IsActive || _grid == null || tuning == null) return;
            if (Cutscenes.CutsceneState.IsActive) return;
            if (TutorialDirector.Instance != null && TutorialDirector.Instance.ShouldPauseEscalation) return;

            _sessionTimer += Time.deltaTime;

            // Stop spawning when rain arrives (t >= 480s)
            if (_sessionTimer >= tuning.sessionDuration)
            {
                IsActive = false;
                return;
            }

            if (_sessionTimer >= _nextIgnitionTime)
            {
                SpawnSubsequentEmber();
                _nextIgnitionTime = _sessionTimer + GetNextInterval(_sessionTimer);
            }
        }

        private float GetNextInterval(float t)
        {
            // interval(t) = lerp(40s, 15s, t / 420)
            float norm = Mathf.Clamp01(t / 420f);
            return Mathf.Lerp(tuning.ignitionIntervalStart, tuning.ignitionIntervalEnd, norm);
        }

        private void SpawnInitialEmbers()
        {
            if (_grid == null) return;

            // Front 1 (Readable NE Patrol Zone ~8 cells from spawn): starts smoldering visibly on approach, breaches surface ~10-14s in
            GridCoord neEmber = new GridCoord(20, 20);
            if (!_grid.IsValidCoord(neEmber) || !_grid.IsFlammable(neEmber))
            {
                GridCoord playerCoord = GetPlayerGridCoord();
                neEmber = FindCandidateCell(playerCoord, 7, 13, checkExistingEmbers: false, checkVillageSafe: true);
            }
            if (_grid.IsValidCoord(neEmber))
            {
                IgniteCellCluster(neEmber, 0.50f, 3);
            }

            // Front 2 (SW Secondary Zone across river): staggered cooler start so threats escalate sequentially
            GridCoord swEmber = new GridCoord(6, 6);
            if (!_grid.IsValidCoord(swEmber) || !_grid.IsFlammable(swEmber))
            {
                GridCoord playerCoord = GetPlayerGridCoord();
                swEmber = FindCandidateCell(playerCoord, 8, 18, checkExistingEmbers: true, checkVillageSafe: true);
            }
            if (_grid.IsValidCoord(swEmber))
            {
                IgniteCellCluster(swEmber, 0.36f, 2);
            }

            Debug.Log($"<color=orange>[IgnitionDirector] Initial ember clusters ignited at {neEmber} (NE) and {swEmber} (SW)</color>");
        }

        private void SpawnSubsequentEmber()
        {
            GridCoord playerCoord = GetPlayerGridCoord();
            bool checkVillageSafe = (_sessionTimer < tuning.villageProtectTime);
            int maxDist = (_sessionTimer < 120f) ? 16 : 35;

            GridCoord candidate = FindCandidateCell(playerCoord, tuning.ignitionMinDistancePlayer, maxDist, checkExistingEmbers: true, checkVillageSafe: checkVillageSafe);
            if (!_grid.IsValidCoord(candidate) && maxDist < 35)
            {
                candidate = FindCandidateCell(playerCoord, tuning.ignitionMinDistancePlayer, 35, checkExistingEmbers: true, checkVillageSafe: checkVillageSafe);
            }

            if (_grid.IsValidCoord(candidate))
            {
                // Late-game escalation (t >= 270s / Menit 4:30+): larger ember clusters (2 to 4 cells)
                int clusterSize = (_sessionTimer >= 270f) ? _rng.Next(2, 5) : _rng.Next(1, 4);
                IgniteCellCluster(candidate, tuning.ignitionHeat, clusterSize);
                Debug.Log($"<color=orange>[IgnitionDirector] New ember cluster spawned at {candidate} (t={_sessionTimer:F1}s, cluster={clusterSize})</color>");
                GameEvents.TriggerEmberSpawned(candidate);
            }
        }

        private GridCoord FindCandidateCell(GridCoord playerCoord, int minPlayerDist, int maxPlayerDist, bool checkExistingEmbers, bool checkVillageSafe)
        {
            // First pass: spawn new embers only on open peat Ground (so fires must spread into Forest naturally)
            GridCoord pick = SearchCandidates(playerCoord, minPlayerDist, maxPlayerDist, checkExistingEmbers, checkVillageSafe, allowForest: false);
            if (_grid.IsValidCoord(pick)) return pick;

            // Emergency fallback if all dry open ground is unavailable
            return SearchCandidates(playerCoord, minPlayerDist, maxPlayerDist, checkExistingEmbers, checkVillageSafe, allowForest: true);
        }

        private GridCoord SearchCandidates(GridCoord playerCoord, int minPlayerDist, int maxPlayerDist, bool checkExistingEmbers, bool checkVillageSafe, bool allowForest)
        {
            List<GridCoord> candidates = new List<GridCoord>();

            for (int x = 0; x < _grid.Width; x++)
            {
                for (int z = 0; z < _grid.Height; z++)
                {
                    GridCoord c = new GridCoord(x, z);

                    // Must be flammable
                    if (!_grid.IsFlammable(c)) continue;

                    // Do not materialize embers inside protected Village or (on primary pass) directly inside Forest sanctuary
                    CellType ct = _grid.GetCellType(c);
                    if (ct == CellType.Village) continue;
                    if (!allowForest && ct == CellType.Forest) continue;

                    // Must not already be smoldering or burnt
                    if (_grid.GetHeat(c) >= tuning.smolderingThreshold) continue;

                    // Moisture constraint (< 0.35)
                    if (_grid.GetMoisture(c) >= 0.35f) continue;

                    // Distance to player
                    float pDist = c.DistanceTo(playerCoord);
                    if (pDist < minPlayerDist || pDist > maxPlayerDist) continue;

                    // Safe distance from village: 7 cells early session (0-2m), 6 cells mid, minimum 5 cells afterwards
                    int villageBuffer = checkVillageSafe ? (_sessionTimer < 120f ? 7 : 6) : 5;
                    if (IsNearVillage(c, villageBuffer)) continue;

                    // Distance to other active embers (>= 6)
                    if (checkExistingEmbers)
                    {
                        if (IsNearActiveEmbers(c, tuning.ignitionMinDistanceEmber)) continue;
                    }

                    candidates.Add(c);
                }
            }

            if (candidates.Count > 0)
            {
                int idx = _rng.Next(0, candidates.Count);
                return candidates[idx];
            }

            return new GridCoord(-1, -1);
        }

        private bool IsNearVillage(GridCoord c, int radius)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    GridCoord check = new GridCoord(c.x + dx, c.z + dz);
                    if (_grid.IsValidCoord(check) && _grid.GetCellType(check) == CellType.Village)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private bool IsNearActiveEmbers(GridCoord c, int radius)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    GridCoord check = new GridCoord(c.x + dx, c.z + dz);
                    if (_grid.IsValidCoord(check) && _grid.GetHeat(check) >= tuning.smolderingThreshold)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void IgniteCellCluster(GridCoord center, float heat, int clusterSize)
        {
            if (!_grid.IsValidCoord(center)) return;

            _grid.SetHeat(center, heat);
            _grid.SetMoisture(center, Mathf.Min(_grid.GetMoisture(center), 0.18f));

            if (clusterSize <= 1) return;

            // Pick adjacent cells
            List<GridCoord> adj = new List<GridCoord>();
            for (int i = 0; i < GridCoord.Cardinals.Length; i++)
            {
                GridCoord n = center + GridCoord.Cardinals[i];
                if (_grid.IsValidCoord(n) && _grid.IsFlammable(n) && _grid.GetHeat(n) < tuning.smolderingThreshold)
                {
                    adj.Add(n);
                }
            }

            int added = 1;
            while (added < clusterSize && adj.Count > 0)
            {
                int pick = _rng.Next(0, adj.Count);
                GridCoord target = adj[pick];
                adj.RemoveAt(pick);

                _grid.SetHeat(target, heat * 0.9f);
                _grid.SetMoisture(target, Mathf.Min(_grid.GetMoisture(target), 0.22f));
                added++;
            }
        }

        private GridCoord GetPlayerGridCoord()
        {
            if (_playerTransform != null)
            {
                return new GridCoord(
                    Mathf.RoundToInt(_playerTransform.position.x / tuning.cellSize),
                    Mathf.RoundToInt(_playerTransform.position.z / tuning.cellSize)
                );
            }
            return new GridCoord(15, 17); // Default spawn
        }
    }
}
