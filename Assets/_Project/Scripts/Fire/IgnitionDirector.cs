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

            // 1. Spawn 2 initial hidden embers at t = 0 (GDD 10.4)
            SpawnInitialEmbers();

            // 2. Schedule first subsequent ignition
            _nextIgnitionTime = GetNextInterval(0f);
        }

        private void Update()
        {
            if (!IsActive || _grid == null || tuning == null) return;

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

            // Target the two distinct smoldering peat zones from the concept map:
            // Ember 1: Southwest Smoldering Zone (5, 5)
            GridCoord ember1 = new GridCoord(5, 5);
            if (!_grid.IsValidCoord(ember1) || !_grid.IsFlammable(ember1))
            {
                GridCoord playerCoord = GetPlayerGridCoord();
                ember1 = FindCandidateCell(playerCoord, 8, 12, checkExistingEmbers: false, checkVillageSafe: true);
            }
            if (_grid.IsValidCoord(ember1))
            {
                IgniteCellCluster(ember1, 0.35f, 2);
            }

            // Ember 2: Northeast Smoldering Zone (24, 24)
            GridCoord ember2 = new GridCoord(24, 24);
            if (!_grid.IsValidCoord(ember2) || !_grid.IsFlammable(ember2))
            {
                GridCoord playerCoord = GetPlayerGridCoord();
                ember2 = FindCandidateCell(playerCoord, 15, 30, checkExistingEmbers: true, checkVillageSafe: true);
            }
            if (_grid.IsValidCoord(ember2))
            {
                IgniteCellCluster(ember2, 0.35f, 3);
            }

            Debug.Log($"<color=orange>[IgnitionDirector] Initial embers ignited: {ember1} (SW Zone) and {ember2} (NE Zone)</color>");
        }

        private void SpawnSubsequentEmber()
        {
            GridCoord playerCoord = GetPlayerGridCoord();
            bool checkVillageSafe = (_sessionTimer < tuning.villageProtectTime);

            GridCoord candidate = FindCandidateCell(playerCoord, tuning.ignitionMinDistancePlayer, 35, checkExistingEmbers: true, checkVillageSafe: checkVillageSafe);

            if (_grid.IsValidCoord(candidate))
            {
                int clusterSize = _rng.Next(1, 4); // 1 to 3 cells
                IgniteCellCluster(candidate, tuning.ignitionHeat, clusterSize);
                Debug.Log($"<color=orange>[IgnitionDirector] New ember cluster spawned at {candidate} (t={_sessionTimer:F1}s, cluster={clusterSize})</color>");
                GameEvents.TriggerEmberSpawned(candidate);
            }
        }

        private GridCoord FindCandidateCell(GridCoord playerCoord, int minPlayerDist, int maxPlayerDist, bool checkExistingEmbers, bool checkVillageSafe)
        {
            List<GridCoord> candidates = new List<GridCoord>();

            for (int x = 0; x < _grid.Width; x++)
            {
                for (int z = 0; z < _grid.Height; z++)
                {
                    GridCoord c = new GridCoord(x, z);

                    // Must be flammable (Ground or Forest)
                    if (!_grid.IsFlammable(c)) continue;

                    // Must not already be smoldering or burnt
                    if (_grid.GetHeat(c) >= tuning.smolderingThreshold) continue;

                    // Moisture constraint (< 0.35)
                    if (_grid.GetMoisture(c) >= 0.35f) continue;

                    // Distance to player
                    float pDist = c.DistanceTo(playerCoord);
                    if (pDist < minPlayerDist || pDist > maxPlayerDist) continue;

                    // Distance to village during protection period
                    if (checkVillageSafe)
                    {
                        if (IsNearVillage(c, 4)) continue;
                    }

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
