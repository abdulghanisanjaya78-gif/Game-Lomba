using UnityEngine;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Buffs;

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
        public int MaxTrenchCharges => tuning != null ? Mathf.Max(1, Mathf.RoundToInt(StatBuffs.Mod(BuffStat.TrenchMaxCharges, tuning.trenchMaxCharges))) : 5;
        public int RemainingTrenches => TrenchCharges; // Backwards compatible property

        public bool IsActionInProgress { get; private set; }
        public float ActionProgress { get; private set; } // 0 to 1
        public bool IsSpraying { get; private set; }
        public GridCoord ActionTargetCoord => _actionTargetCoord;
        public bool DevInstantDig { get; set; }

        public void DevRefillTrenches()
        {
            TrenchCharges = MaxTrenchCharges;
            _trenchRegenTimer = 0f;
            GameEvents.TriggerTrenchesLeftChanged(TrenchCharges);
            GameEvents.TriggerTrenchChargesChanged(TrenchCharges, MaxTrenchCharges, 0f);
        }

        private float _actionTimer = 0f;
        private float _requiredActionTime = 0f;
        private GridCoord _actionTargetCoord;
        private float _douseCooldownTimer = 0f;
        private float _trenchRegenTimer = 0f;
        private float _lastSentRegenProgress = -1f;
        private float _sprayVfxTimer = 0f;
        private float _steamVfxTimer = 0f;
        private float _emptyWaterToastTimer = 0f;
        private FireSimulator _simulator;
        private PlayerToolVisuals _toolVisuals;

        private PlayerToolVisuals GetToolVisuals()
        {
            if (_toolVisuals == null)
            {
                _toolVisuals = GetComponent<PlayerToolVisuals>() ?? GetComponentInChildren<PlayerToolVisuals>();
            }
            return _toolVisuals;
        }

        public void Initialize(FireTuning fireTuning, WaterTank tank)
        {
            tuning = fireTuning;
            waterTank = tank;
            if (_simulator == null) _simulator = Object.FindAnyObjectByType<FireSimulator>();

            TrenchCharges = tuning != null ? tuning.trenchStartCharges : 3;
            _trenchRegenTimer = 0f;
            _lastSentRegenProgress = 0f;
            _emptyWaterToastTimer = 0f;
            IsActionInProgress = false;
            _actionTimer = 0f;
            ActionProgress = 0f;
            IsSpraying = false;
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
            if (_emptyWaterToastTimer > 0f)
            {
                _emptyWaterToastTimer -= Time.deltaTime;
            }

            // Trench charge passive regeneration (GDD 10.6)
            if (tuning != null && TrenchCharges < MaxTrenchCharges)
            {
                float regenTime = Mathf.Max(1f, StatBuffs.Mod(BuffStat.TrenchRegenTime, tuning.trenchRegenTime));
                _trenchRegenTimer += Time.deltaTime;
                bool chargeGained = false;
                if (_trenchRegenTimer >= regenTime)
                {
                    _trenchRegenTimer = 0f;
                    TrenchCharges++;
                    chargeGained = true;
                    Debug.Log($"<color=green>[ToolController] Trench charge regenerated! Now: {TrenchCharges}/{MaxTrenchCharges}</color>");
                    GameEvents.TriggerTrenchesLeftChanged(TrenchCharges);
                    GameEvents.TriggerTrenchChargeRegenerated(TrenchCharges);
                }
                float regenProgress = Mathf.Clamp01(_trenchRegenTimer / regenTime);
                if (chargeGained || Mathf.Abs(regenProgress - _lastSentRegenProgress) >= 0.01f)
                {
                    _lastSentRegenProgress = regenProgress;
                    GameEvents.TriggerTrenchChargesChanged(TrenchCharges, MaxTrenchCharges, regenProgress);
                }
            }
            else
            {
                if (_lastSentRegenProgress > 0f)
                {
                    _lastSentRegenProgress = 0f;
                }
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

        public void NotifyBuffUpdated()
        {
            float regenTime = tuning != null ? Mathf.Max(1f, StatBuffs.Mod(BuffStat.TrenchRegenTime, tuning.trenchRegenTime)) : 25f;
            float regenProgress = TrenchCharges < MaxTrenchCharges ? Mathf.Clamp01(_trenchRegenTimer / regenTime) : 0f;
            GameEvents.TriggerTrenchChargesChanged(TrenchCharges, MaxTrenchCharges, regenProgress);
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
                    StartTimedAction("Menggali Parit...", targetCoord, Mathf.Max(0.25f, StatBuffs.Mod(BuffStat.TrenchDigTime, tuning.trenchDigTime)));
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

                    StartTimedAction("Menggali Parit...", targetCoord, Mathf.Max(0.25f, StatBuffs.Mod(BuffStat.TrenchDigTime, tuning.trenchDigTime)));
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
            if (DevInstantDig) duration = 0.05f;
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

            if (_simulator == null) _simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (_simulator == null || _simulator.Grid == null) return;
            var grid = _simulator.Grid;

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

        public float GetCurrentHoseRange()
        {
            if (tuning == null) return 4.0f;
            float water = waterTank != null ? waterTank.CurrentWater : 0f;
            if (water <= 0.05f && !StatBuffs.FreeWater) return 0f;

            float lowThresh = tuning.lowPressureThreshold > 0f ? tuning.lowPressureThreshold : 25f;
            float baseLowRange = tuning.lowPressureRange > 0f ? tuning.lowPressureRange : 2.5f;
            float baseNormalRange = tuning.hoseRange > 0f ? tuning.hoseRange : 4.0f;
            float normalRange = StatBuffs.Mod(BuffStat.HoseRange, baseNormalRange);
            float lowRange = StatBuffs.Mod(BuffStat.HoseRange, baseLowRange);

            if (water < lowThresh && !StatBuffs.FreeWater)
            {
                return Mathf.Lerp(lowRange, normalRange, water / lowThresh);
            }
            return normalRange;
        }

        public bool TrySprayHose(GridCoord targetCoord, FireGrid grid, Vector3 playerWorldPos, float cellSize, float dt)
        {
            Vector3 rawAim = new Vector3(targetCoord.x * cellSize, 0.1f, targetCoord.z * cellSize);
            return TrySprayHose(targetCoord, grid, playerWorldPos, cellSize, dt, rawAim);
        }

        public bool TrySprayHose(GridCoord targetCoord, FireGrid grid, Vector3 playerWorldPos, float cellSize, float dt, Vector3 rawAimWorldPos)
        {
            if (tuning == null || grid == null)
            {
                IsSpraying = false;
                return false;
            }

            bool freeWater = StatBuffs.FreeWater;
            if (!freeWater && (waterTank == null || waterTank.CurrentWater <= 0.05f))
            {
                IsSpraying = false;
                if (_emptyWaterToastTimer <= 0f)
                {
                    _emptyWaterToastTimer = 1.5f;
                    GameEvents.TriggerActionFailed("Air tangki habis! Dekati kanal untuk isi ulang.");
                }
                return false;
            }

            // Konsumsi air kontinu: 8 L per detik (GDD 10.6)
            if (!freeWater)
            {
                float baseWaterRate = tuning.hoseCostPerSecond > 0f ? tuning.hoseCostPerSecond : 8.0f;
                float waterRate = Mathf.Max(0.1f, StatBuffs.Mod(BuffStat.HoseWaterCost, baseWaterRate));
                if (!waterTank.ConsumeWater(waterRate * dt))
                {
                    IsSpraying = false;
                    return false;
                }
            }

            IsSpraying = true;

            float currentRange = GetCurrentHoseRange();

            // Jika kursor diarahkan melebihi jarak jangkauan selang, semprotan TIDAK mati/nyangkut.
            // Aliran air tetap menyembur lancar ke arah bidikan kursor, dan sel yang terkena air di-clamp pada jangkauan maksimum.
            Vector3 aimOffset = rawAimWorldPos - playerWorldPos;
            aimOffset.y = 0f;
            float aimDistCells = aimOffset.magnitude / cellSize;

            GridCoord effectiveCoord;
            Vector3 streamTargetPos;

            if (aimDistCells > currentRange && aimDistCells > 0.01f)
            {
                Vector3 clampedWorld = playerWorldPos + aimOffset.normalized * (currentRange * cellSize);
                int cx = Mathf.Clamp(Mathf.RoundToInt(clampedWorld.x / cellSize), 0, grid.Width - 1);
                int cz = Mathf.Clamp(Mathf.RoundToInt(clampedWorld.z / cellSize), 0, grid.Height - 1);
                effectiveCoord = new GridCoord(cx, cz);
                streamTargetPos = new Vector3(clampedWorld.x, 0.1f, clampedWorld.z);
            }
            else
            {
                int cx = Mathf.Clamp(targetCoord.x, 0, grid.Width - 1);
                int cz = Mathf.Clamp(targetCoord.z, 0, grid.Height - 1);
                effectiveCoord = new GridCoord(cx, cz);
                streamTargetPos = new Vector3(rawAimWorldPos.x, 0.1f, rawAimWorldPos.z);
            }

            // Trigger semburan air kontinu lurus ke arah kursor tanpa patah-patah
            _sprayVfxTimer += dt;
            if (_sprayVfxTimer >= 0.04f)
            {
                _sprayVfxTimer = 0f;
                Vector3 nozzlePos = (GetToolVisuals() != null) ? GetToolVisuals().GetNozzleWorldPosition() : (playerWorldPos + transform.forward * 0.45f + Vector3.up * 0.50f);
                GameEvents.TriggerWaterSprayed(nozzlePos, streamTargetPos);
            }

            if (!grid.IsValidCoord(effectiveCoord)) return true;

            if (_steamVfxTimer > 0f) _steamVfxTimer -= dt;

            // Pemadaman kontinu di sel target (padam 1-1.5 detik; bekas hangus dicuci langsung ke 0 tanpa nyala ulang)
            float centerHeatReduction = StatBuffs.Mod(BuffStat.HoseHeatPower, tuning.hoseHeatCenter > 0f ? tuning.hoseHeatCenter : 0.52f) * dt;
            float centerMoistureAddition = (tuning.hoseMoistureCenter > 0f ? tuning.hoseMoistureCenter : 0.40f) * dt;
            ApplySprayToCell(grid, effectiveCoord, centerHeatReduction, centerMoistureAddition, isCenterCell: true);

            // 4 tetangga sekitar: reduksi panas & lembapkan
            float neighborHeatReduction = StatBuffs.Mod(BuffStat.HoseHeatPower, tuning.hoseHeatNeighbor > 0f ? tuning.hoseHeatNeighbor : 0.26f) * dt;
            float neighborMoistureAddition = (tuning.hoseMoistureNeighbor > 0f ? tuning.hoseMoistureNeighbor : 0.20f) * dt;

            for (int i = 0; i < GridCoord.Cardinals.Length; i++)
            {
                GridCoord neighbor = effectiveCoord + GridCoord.Cardinals[i];
                if (!grid.IsValidCoord(neighbor)) continue;
                CellType nType = grid.GetCellType(neighbor);
                if (nType == CellType.Canal || nType == CellType.Bridge) continue;

                ApplySprayToCell(grid, neighbor, neighborHeatReduction, neighborMoistureAddition, isCenterCell: false);
            }

            return true;
        }

        private void ApplySprayToCell(FireGrid grid, GridCoord coord, float heatReduction, float moistureAddition, bool isCenterCell)
        {
            float currentHeat = grid.GetHeat(coord);
            float currentMoisture = grid.GetMoisture(coord);

            // Kerak Arang Pecah (Peat Crust Purge):
            // Semua petak hangus (Ground & Forest) bisa disiram untuk memecah kerak arang
            // (pijar + uap tanpa menyalakan api/menyebar), lalu langsung bersih dingin ke 0.00 tanpa farming reward.
            if (currentHeat >= tuning.scorchedThreshold)
            {
                float washProgress = grid.AddScorchWashProgress(coord.x, coord.z, heatReduction * 0.85f);
                if (isCenterCell && _steamVfxTimer <= 0f)
                {
                    _steamVfxTimer = 0.12f;
                    GameEvents.TriggerCellDoused(coord, 0.85f);
                }

                if (washProgress >= 1.0f)
                {
                    grid.SetHeat(coord, 0f);
                    grid.SetWasBurning(coord.x, coord.z, false);
                    grid.SetMoisture(coord, Mathf.Min(1.0f, Mathf.Max(currentMoisture, 0.45f) + moistureAddition));
                    GameEvents.TriggerScorchedWashedClean(coord);
                }
                return;
            }

            float newHeat = Mathf.Max(0f, currentHeat - heatReduction);
            grid.SetHeat(coord, newHeat);
            if (newHeat < tuning.burningThreshold)
            {
                grid.SetWasBurning(coord.x, coord.z, false);
            }

            grid.SetMoisture(coord, Mathf.Min(1.0f, currentMoisture + moistureAddition));

            if (isCenterCell && currentHeat >= tuning.smolderingThreshold && _steamVfxTimer <= 0f)
            {
                _steamVfxTimer = 0.12f;
                GameEvents.TriggerCellDoused(coord, currentHeat);
            }

            if (currentHeat >= tuning.smolderingThreshold && newHeat < tuning.smolderingThreshold)
            {
                GameEvents.TriggerCellExtinguished(coord);
            }
        }

        public void StopSpraying()
        {
            IsSpraying = false;
        }

        private bool TryDouse(GridCoord targetCoord, FireGrid grid, Vector3 playerWorldPos, float cellSize)
        {
            return TrySprayHose(targetCoord, grid, playerWorldPos, cellSize, 0.2f);
        }
    }
}
