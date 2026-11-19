using UnityEngine;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.Player
{
    public class ToolController : MonoBehaviour
    {
        public enum ToolType
        {
            Probe = 0,   // 1. Tusuk
            Water = 1,   // 2. Siram
            Trench = 2   // 3. Gali Parit
        }

        [SerializeField] private FireTuning tuning;
        [SerializeField] private WaterTank waterTank;

        public ToolType CurrentTool { get; private set; } = ToolType.Water;
        
        // Trench Charges (GDD 10.6: Mulai 3, Maksimal 5, Pulih 1 per 25 detik)
        public int TrenchCharges { get; private set; } = 3;
        public int MaxTrenchCharges => tuning != null ? tuning.trenchMaxCharges : 5;
        public int RemainingTrenches => TrenchCharges; // Backwards compatible property

        public bool IsActionInProgress { get; private set; }
        public float ActionProgress { get; private set; } // 0 to 1

        private float _actionTimer = 0f;
        private float _requiredActionTime = 0f;
        private GridCoord _actionTargetCoord;
        private float _douseCooldownTimer = 0f;
        private float _trenchRegenTimer = 0f;

        public void Initialize(FireTuning fireTuning, WaterTank tank)
        {
            tuning = fireTuning;
            waterTank = tank;

            TrenchCharges = tuning != null ? tuning.trenchStartCharges : 3;
            _trenchRegenTimer = 0f;
            CurrentTool = ToolType.Water;

            GameEvents.TriggerToolChanged((int)CurrentTool);
            GameEvents.TriggerTrenchesLeftChanged(TrenchCharges);
            GameEvents.TriggerTrenchChargesChanged(TrenchCharges, MaxTrenchCharges, 0f);
        }

        private void Update()
        {
            if (_douseCooldownTimer > 0f)
            {
                _douseCooldownTimer -= Time.deltaTime;
            }

            // Trench charge passive regeneration (GDD 10.6)
            if (tuning != null && TrenchCharges < MaxTrenchCharges)
            {
                _trenchRegenTimer += Time.deltaTime;
                if (_trenchRegenTimer >= tuning.trenchRegenTime)
                {
                    _trenchRegenTimer = 0f;
                    TrenchCharges++;
                    Debug.Log($"<color=green>[ToolController] Trench charge regenerated! Now: {TrenchCharges}/{MaxTrenchCharges}</color>");
                    GameEvents.TriggerTrenchesLeftChanged(TrenchCharges);
                }
                float regenProgress = Mathf.Clamp01(_trenchRegenTimer / tuning.trenchRegenTime);
                GameEvents.TriggerTrenchChargesChanged(TrenchCharges, MaxTrenchCharges, regenProgress);
            }
            else
            {
                _trenchRegenTimer = 0f;
            }

            // Handle ongoing timed actions (Probe & Trench)
            if (IsActionInProgress)
            {
                _actionTimer += Time.deltaTime;
                ActionProgress = Mathf.Clamp01(_actionTimer / _requiredActionTime);
                GameEvents.TriggerActionProgress(ActionProgress);

                if (_actionTimer >= _requiredActionTime)
                {
                    CompleteAction();
                }
            }
        }

        public void SelectTool(ToolType newTool)
        {
            // GDD 3: Probe tidak lagi digunakan sebagai alat pemain
            if (newTool == ToolType.Probe) newTool = ToolType.Water;

            if (IsActionInProgress) CancelAction();

            CurrentTool = newTool;
            GameEvents.TriggerToolChanged((int)CurrentTool);
        }

        public void CycleTool(int direction)
        {
            // GDD 3: Hanya berganti antara 2 alat: [1] Water dan [2] Trench
            if (CurrentTool == ToolType.Water)
            {
                SelectTool(ToolType.Trench);
            }
            else
            {
                SelectTool(ToolType.Water);
            }
        }

        public bool TryUseTool(GridCoord targetCoord, FireGrid grid, Vector3 playerWorldPos, float cellSize)
        {
            if (tuning == null || grid == null || !grid.IsValidCoord(targetCoord)) return false;

            // Jangkauan alat (toolRange sel dari posisi pemain)
            GridCoord playerCoord = new GridCoord(
                Mathf.RoundToInt(playerWorldPos.x / cellSize),
                Mathf.RoundToInt(playerWorldPos.z / cellSize)
            );

            if (playerCoord.DistanceTo(targetCoord) > tuning.toolRange)
            {
                GameEvents.TriggerActionFailed("Terlalu jauh! (Maks 3 Petak)");
                return false;
            }

            CellType cellType = grid.GetCellType(targetCoord);
            if (cellType == CellType.Canal)
            {
                GameEvents.TriggerActionFailed("Kanal air tidak bisa diubah!");
                return false;
            }
            if (cellType == CellType.Bridge)
            {
                GameEvents.TriggerActionFailed("Jembatan tidak bisa diubah!");
                return false;
            }

            switch (CurrentTool)
            {
                case ToolType.Probe:
                    // GDD 3: Probe dihapus, dialihkan ke Parit / Shovel
                    CurrentTool = ToolType.Trench;
                    GameEvents.TriggerToolChanged((int)CurrentTool);
                    StartTimedAction("Menggali Parit...", targetCoord, tuning.trenchDigTime);
                    return true;

                case ToolType.Water:
                    return TryDouse(targetCoord, grid, playerWorldPos, cellSize);

                case ToolType.Trench:
                    if (TrenchCharges <= 0)
                    {
                        GameEvents.TriggerActionFailed("Muatan parit habis! Tunggu pengisian ulang.");
                        return false;
                    }
                    if (cellType == CellType.Trench)
                    {
                        GameEvents.TriggerActionFailed("Petak ini sudah menjadi parit!");
                        return false;
                    }
                    if (cellType == CellType.Village)
                    {
                        GameEvents.TriggerActionFailed("Tidak bisa menggali di area pemukiman!");
                        return false;
                    }

                    // Parit tidak bisa dibuat pada sel yang sedang terbakar atau hangus (GDD 10.6)
                    float heat = grid.GetHeat(targetCoord);
                    if (heat >= tuning.burningThreshold)
                    {
                        GameEvents.TriggerActionFailed("Terlalu panas untuk digali! (Bara terbuka)");
                        return false;
                    }
                    if (heat >= tuning.scorchedThreshold)
                    {
                        GameEvents.TriggerActionFailed("Tanah sudah hangus, tidak perlu diparit!");
                        return false;
                    }

                    StartTimedAction("Menggali Parit...", targetCoord, tuning.trenchDigTime);
                    return true;
            }

            return false;
        }

        public void CancelAction()
        {
            if (IsActionInProgress)
            {
                IsActionInProgress = false;
                _actionTimer = 0f;
                ActionProgress = 0f;
                GameEvents.TriggerActionCancelled();
            }
        }

        private void StartTimedAction(string actionName, GridCoord targetCoord, float duration)
        {
            _actionTargetCoord = targetCoord;
            _requiredActionTime = duration;
            _actionTimer = 0f;
            ActionProgress = 0f;
            IsActionInProgress = true;
            GameEvents.TriggerActionStarted(actionName, duration);
        }

        private void CompleteAction()
        {
            IsActionInProgress = false;
            _actionTimer = 0f;
            ActionProgress = 0f;
            GameEvents.TriggerActionCompleted();

            var sim = Object.FindAnyObjectByType<FireSimulator>();
            if (sim == null || sim.Grid == null) return;
            var grid = sim.Grid;

            if (CurrentTool == ToolType.Probe)
            {
                // 1. Probe (Tusuk) -> Memeriksa tingkat panas selama 8 detik (GDD 10.6)
                ProbeHeatTier tier = grid.GetProbeTier(_actionTargetCoord);
                grid.SetProbeTimer(_actionTargetCoord, tuning.probeRevealDuration);
                GameEvents.TriggerCellHeatRevealed(_actionTargetCoord, tier, tuning.probeRevealDuration);
            }
            else if (CurrentTool == ToolType.Trench)
            {
                // 3. Gali Parit -> Mengubah sel menjadi Parit permanen (GDD 10.6)
                if (TrenchCharges > 0)
                {
                    grid.SetCellType(_actionTargetCoord, CellType.Trench);
                    grid.SetHeat(_actionTargetCoord, 0f);
                    grid.SetMoisture(_actionTargetCoord, 1.0f); // Parit sekat permanen
                    TrenchCharges--;

                    GameEvents.TriggerTrenchCreated(_actionTargetCoord);
                    GameEvents.TriggerTrenchesLeftChanged(TrenchCharges);
                    GameEvents.TriggerTrenchChargesChanged(TrenchCharges, MaxTrenchCharges, 0f);
                }
            }
        }

        private bool TryDouse(GridCoord targetCoord, FireGrid grid, Vector3 playerWorldPos, float cellSize)
        {
            if (_douseCooldownTimer > 0f) return false;
            if (waterTank == null || !waterTank.ConsumeWater(tuning.waterCostPerDouse))
            {
                GameEvents.TriggerActionFailed("Air tangki habis! Isi ulang di kanal.");
                return false;
            }

            _douseCooldownTimer = tuning.douseCooldown;

            // Efek semburan air dari pemain ke petak sasaran
            Vector3 targetWorldPos = new Vector3(targetCoord.x * cellSize, 0.1f, targetCoord.z * cellSize);
            GameEvents.TriggerWaterSprayed(playerWorldPos, targetWorldPos);

            // Sel target: heat -= 0.50, moisture += 0.40 (GDD 10.6)
            float currentHeat = grid.GetHeat(targetCoord);
            float newHeat = Mathf.Max(0f, currentHeat - tuning.centerDouseHeat);
            grid.SetHeat(targetCoord, newHeat);

            float currentMoisture = grid.GetMoisture(targetCoord);
            grid.SetMoisture(targetCoord, Mathf.Min(1.0f, currentMoisture + tuning.centerAddMoisture));

            GameEvents.TriggerCellDoused(targetCoord, currentHeat);

            if (currentHeat >= tuning.smolderingThreshold && newHeat < tuning.smolderingThreshold)
            {
                GameEvents.TriggerCellExtinguished(targetCoord);
            }

            // 4 tetangga: heat -= 0.25, moisture += 0.20 (GDD 10.6)
            for (int i = 0; i < GridCoord.Cardinals.Length; i++)
            {
                GridCoord neighbor = targetCoord + GridCoord.Cardinals[i];
                if (grid.IsValidCoord(neighbor) && grid.GetCellType(neighbor) != CellType.Canal && grid.GetCellType(neighbor) != CellType.Bridge)
                {
                    float nHeat = grid.GetHeat(neighbor);
                    float nNewHeat = Mathf.Max(0f, nHeat - tuning.neighborDouseHeat);
                    grid.SetHeat(neighbor, nNewHeat);

                    float nMoisture = grid.GetMoisture(neighbor);
                    grid.SetMoisture(neighbor, Mathf.Min(1.0f, nMoisture + tuning.neighborAddMoisture));

                    if (nHeat >= tuning.smolderingThreshold && nNewHeat < tuning.smolderingThreshold)
                    {
                        GameEvents.TriggerCellExtinguished(neighbor);
                    }
                }
            }

            return true;
        }
    }
}
