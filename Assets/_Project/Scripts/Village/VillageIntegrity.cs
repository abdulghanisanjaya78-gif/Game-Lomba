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

        private FireGrid _grid;
        private List<GridCoord> _villageCells = new List<GridCoord>();
        private float _warnCooldownTimer = 0f;
        private const float WarnCooldown = 15f;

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

            // 2. Damage calculation: 4 points per second per burning cell (GDD 10.10)
            if (burning > 0)
            {
                float damage = burning * tuning.villageDamagePerCell * Time.deltaTime;
                CurrentIntegrity = Mathf.Max(0f, CurrentIntegrity - damage);
                GameEvents.TriggerVillageIntegrityChanged(CurrentIntegrity, MaxIntegrity);

                if (CurrentIntegrity <= 0f)
                {
                    CurrentIntegrity = 0f;
                    Debug.LogError("<color=red>[VillageIntegrity] Desa runtuh! Integritas mencapai 0.</color>");
                    GameEvents.TriggerProtectedCellLost(new GridCoord(-1, -1), CellType.Village);
                }
            }

            // 3. Early Warning: Heat >= 0.45 within 3 cells of village (GDD 10.10)
            if (_warnCooldownTimer > 0f)
            {
                _warnCooldownTimer -= Time.deltaTime;
            }
            else
            {
                CheckNearbyThreat();
            }
        }

        private void CheckNearbyThreat()
        {
            if (_villageCells.Count == 0) return;

            for (int i = 0; i < _villageCells.Count; i++)
            {
                GridCoord vc = _villageCells[i];
                for (int dx = -3; dx <= 3; dx++)
                {
                    for (int dz = -3; dz <= 3; dz++)
                    {
                        GridCoord check = new GridCoord(vc.x + dx, vc.z + dz);
                        if (_grid.IsValidCoord(check) && _grid.GetCellType(check) != CellType.Village)
                        {
                            if (_grid.GetHeat(check) >= tuning.villageWarnThreshold)
                            {
                                _warnCooldownTimer = WarnCooldown;
                                GameEvents.TriggerWarningToast("Desa Terancam! Bara panas mendekati pemukiman!");
                                return;
                            }
                        }
                    }
                }
            }
        }
    }
}
