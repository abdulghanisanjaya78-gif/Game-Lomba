using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.Village
{
    public class VillageIntegrity : MonoBehaviour
    {
        public static VillageIntegrity Instance { get; private set; }

        [Header("Tuning Reference")]
        [SerializeField] private FireTuning tuning;

        public float CurrentIntegrity { get; private set; } = 100f;
        public float MaxIntegrity => 100f;
        public bool IsDestroyed => CurrentIntegrity <= 0f;
        public int BurningVillageCells { get; private set; } = 0;
        public bool HasSurfaceThreat { get; private set; } = false;
        public GridCoord NearestThreatCoord { get; private set; } = new GridCoord(-1, -1);
        public Vector3 NearestThreatWorldPos { get; private set; }
        public string NearestThreatDirectionText { get; private set; } = "";
        public bool DevInvulnerable { get; set; }

        public void DevSetIntegrity(float val)
        {
            CurrentIntegrity = Mathf.Clamp(val, 0f, MaxIntegrity);
            GameEvents.TriggerVillageIntegrityChanged(CurrentIntegrity, MaxIntegrity);
        }

        private FireGrid _grid;
        private List<GridCoord> _villageCells = new List<GridCoord>();
        private float _warnCooldownTimer = 0f;
        private float _threatScanTimer = 0f;
        private const float WarnCooldown = 15f;
        private const float ThreatScanInterval = 0.5f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize(FireGrid grid, FireTuning fireTuning)
        {
            _grid = grid;
            tuning = fireTuning;
            CurrentIntegrity = 100f;
            _warnCooldownTimer = 0f;
            _threatScanTimer = 0f;
            BurningVillageCells = 0;
            HasSurfaceThreat = false;
            NearestThreatCoord = new GridCoord(-1, -1);
            NearestThreatDirectionText = "";
            _villageCells.Clear();

            if (_grid != null)
            {
                for (int x = 0; x < _grid.Width; x++)
                {
                    for (int z = 0; z < _grid.Height; z++)
                    {
                        if (_grid.GetCellType(x, z) == CellType.Village)
                        {
                            _villageCells.Add(new GridCoord(x, z));
                        }
                    }
                }
            }

            Debug.Log($"<color=green>[VillageIntegrity] Initialized with {_villageCells.Count} village cells.</color>");
            GameEvents.TriggerVillageIntegrityChanged(CurrentIntegrity, MaxIntegrity);
        }

        private void Update()
        {
            if (_grid == null || tuning == null || IsDestroyed) return;

            // 1. Count burning village cells (heat >= 0.70)
            int burning = 0;
            for (int i = 0; i < _villageCells.Count; i++)
            {
                GridCoord c = _villageCells[i];
                if (_grid.GetHeat(c) >= tuning.burningThreshold)
                {
                    burning++;
                }
            }
            BurningVillageCells = burning;

            // 2. Damage calculation: capped at 3.0 pts/sec so player always has >= ~33 seconds to rescue village
            bool tutorialPaused = Cutscenes.CutsceneState.IsActive || (TutorialDirector.Instance != null && TutorialDirector.Instance.ShouldPauseEscalation);
            if (burning > 0 && !DevInvulnerable && !tutorialPaused)
            {
                float damageRate = Mathf.Min(3.0f, burning * tuning.villageDamagePerCell);
                float damage = damageRate * Time.deltaTime;
                CurrentIntegrity = Mathf.Max(0f, CurrentIntegrity - damage);
                GameEvents.TriggerVillageIntegrityChanged(CurrentIntegrity, MaxIntegrity);

                if (CurrentIntegrity <= 0f)
                {
                    CurrentIntegrity = 0f;
                    Debug.LogError("<color=red>[VillageIntegrity] Desa runtuh! Integritas mencapai 0.</color>");
                    GameEvents.TriggerProtectedCellLost(new GridCoord(-1, -1), CellType.Village);
                }
            }

            // 3. Scan surface & nearby threats every 0.5s (updates directional state continuously, toast throttled)
            if (_warnCooldownTimer > 0f)
            {
                _warnCooldownTimer -= Time.deltaTime;
            }
            _threatScanTimer += Time.deltaTime;
            if (_threatScanTimer >= ThreatScanInterval)
            {
                _threatScanTimer = 0f;
                CheckNearbyThreat();
            }
        }

        private void CheckNearbyThreat()
        {
            if (_villageCells.Count == 0)
            {
                HasSurfaceThreat = false;
                return;
            }

            bool foundWarnToastTrigger = false;
            bool foundSurface = false;
            int bestDistSq = int.MaxValue;
            GridCoord bestCoord = new GridCoord(-1, -1);
            bool bestInsideVillage = false;

            float burnThresh = tuning.burningThreshold;
            float warnThresh = tuning.villageWarnThreshold;

            for (int i = 0; i < _villageCells.Count; i++)
            {
                GridCoord vc = _villageCells[i];

                // Burning directly inside village takes highest priority
                if (_grid.GetHeat(vc) >= burnThresh)
                {
                    foundSurface = true;
                    bestInsideVillage = true;
                    bestCoord = vc;
                    bestDistSq = 0;
                    break;
                }

                for (int dx = -4; dx <= 4; dx++)
                {
                    for (int dz = -4; dz <= 4; dz++)
                    {
                        GridCoord check = new GridCoord(vc.x + dx, vc.z + dz);
                        if (!_grid.IsValidCoord(check) || _grid.GetCellType(check) == CellType.Village) continue;

                        float h = _grid.GetHeat(check);
                        if (h >= warnThresh && Mathf.Abs(dx) <= 3 && Mathf.Abs(dz) <= 3)
                        {
                            foundWarnToastTrigger = true;
                        }
                        if (h >= burnThresh)
                        {
                            foundSurface = true;
                            int dSq = dx * dx + dz * dz;
                            if (!bestInsideVillage && dSq < bestDistSq)
                            {
                                bestDistSq = dSq;
                                bestCoord = check;
                            }
                        }
                    }
                }
            }

            HasSurfaceThreat = foundSurface;
            NearestThreatCoord = bestCoord;
            if (foundSurface && bestCoord.x >= 0)
            {
                float cs = tuning.cellSize > 0f ? tuning.cellSize : MapLayoutData.CellSize;
                NearestThreatWorldPos = new Vector3(bestCoord.x * cs, 0.2f, bestCoord.z * cs);
                NearestThreatDirectionText = bestInsideVillage
                    ? "Di Dalam Pemukiman"
                    : DescribeVillageSide(bestCoord);
            }
            else
            {
                NearestThreatDirectionText = "";
            }

            if (foundWarnToastTrigger && _warnCooldownTimer <= 0f)
            {
                _warnCooldownTimer = WarnCooldown;
                GameEvents.TriggerWarningToast("Desa Terancam! Bara panas mendekati pemukiman!");
            }
        }

        private static string DescribeVillageSide(GridCoord coord)
        {
            if (coord.x < MapLayoutData.VillageMinX)
            {
                return (coord.z >= 7 && coord.z <= 11) ? "Gerbang Barat" : "Sisi Barat Desa";
            }
            if (coord.z > MapLayoutData.VillageMaxZ) return "Sisi Utara Desa";
            if (coord.z < MapLayoutData.VillageMinZ) return "Sisi Selatan Desa";
            return "Sisi Timur Desa";
        }
    }
}
