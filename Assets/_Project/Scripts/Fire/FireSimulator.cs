using UnityEngine;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.Fire
{
    public class FireSimulator : MonoBehaviour
    {
        [SerializeField] private FireTuning tuning;
        
        public FireGrid Grid { get; private set; }
        public FireTuning Tuning => tuning;
        public bool IsRunning { get; set; } = true;
        public bool IsRaining { get; set; } = false;

        public void DevAdvanceTimer(float deltaSeconds)
        {
            _sessionTimer = Mathf.Max(0f, _sessionTimer + deltaSeconds);
        }

        private float _tickTimer = 0f;
        private float _sessionTimer = 0f;

        public void Initialize(FireGrid grid, FireTuning fireTuning)
        {
            Grid = grid;
            tuning = fireTuning;
            ResetTimersForFreshMission();
            IsRunning = true;
        }

        public void ResetTimersForFreshMission()
        {
            _tickTimer = 0f;
            _sessionTimer = 0f;
            IsRaining = false;
        }

        private void Update()
        {
            if (Grid == null || tuning == null || !IsRunning) return;

            // Update probe reveal timers continuously
            UpdateProbeTimers(Time.deltaTime);

            // Freeze passive fire growth, spreading, soil drying, and session escalation during cutscene or interactive tutorial
            if (Cutscenes.CutsceneState.IsActive || (TutorialDirector.Instance != null && TutorialDirector.Instance.ShouldPauseEscalation))
            {
                return;
            }

            _sessionTimer += Time.deltaTime;

            // If raining, apply continuous rain cooldown (GDD 10.11)
            if (IsRaining)
            {
                ApplyRainEffect(Time.deltaTime);
            }

            // Discrete simulation tick with time accumulator (GDD 10.3 & 16.4)
            _tickTimer += Time.deltaTime;
            while (_tickTimer >= tuning.tickInterval)
            {
                _tickTimer -= tuning.tickInterval;
                SimulateTick(tuning.tickInterval);
            }
        }

        public void SimulateTick(float dt)
        {
            if (Grid == null || tuning == null) return;

            // 1. Prepare next buffer by copying current heat
            Grid.CopyCurrentToNext();

            int width = Grid.Width;
            int height = Grid.Height;
            float escalationMult = tuning.GetFireEscalationMultiplier(_sessionTimer);
            float effectiveSelfGrowth = tuning.selfGrowth * escalationMult;
            float effectiveSpreadRate = tuning.spreadRate * escalationMult;

            // 2. Fire growth & 4-way spread calculation (GDD 10.3 & 16.4 + 3-phase escalation)
            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    // Hanya sel yang bisa meneruskan panas
                    if (!Grid.CanConductHeat(x, z)) continue;

                    float currentHeat = Grid.GetHeat(x, z);
                    float currentMoisture = Grid.GetMoisture(x, z);

                    // Sumber panas: sel yang 0.2 <= heat < 1.0 (Membara/Terbakar), bukan hangus!
                    if (currentHeat >= tuning.smolderingThreshold && currentHeat < tuning.scorchedThreshold)
                    {
                        // Burning surface cells burn steadily (~20s) before scorching: threatening yet satisfying to chase
                        float burnOutFactor = currentHeat >= tuning.burningThreshold ? 0.75f : 1.0f;
                        // S.heat += effectiveSelfGrowth * (1 - S.moisture) * burnOutFactor * dt
                        float growthDelta = effectiveSelfGrowth * (1.0f - currentMoisture) * burnOutFactor * dt;
                        Grid.AddNextHeat(x, z, growthDelta);

                        // Merambat ke 4 tetangga (atas, bawah, kiri, kanan)
                        for (int i = 0; i < GridCoord.Cardinals.Length; i++)
                        {
                            GridCoord neighborCoord = new GridCoord(x, z) + GridCoord.Cardinals[i];
                            if (!Grid.IsValidCoord(neighborCoord)) continue;

                            // Tetangga harus bisa terbakar dan belum hangus
                            if (!Grid.IsFlammable(neighborCoord)) continue;
                            if (Grid.GetHeat(neighborCoord) >= tuning.scorchedThreshold) continue;

                            float neighborMoisture = Grid.GetMoisture(neighborCoord);
                            // N.heat += effectiveSpreadRate * (1 - N.moisture) * S.heat * dt
                            float spreadDelta = effectiveSpreadRate * (1.0f - neighborMoisture) * currentHeat * dt;
                            Grid.AddNextHeat(neighborCoord.x, neighborCoord.z, spreadDelta);
                        }
                    }
                }
            }

            // 3. Natural soil drying (GDD 10.5 DrynessCurve: dryRate(t) = dryRate0 * (1 + 0.8 * t / 480))
            float currentDryRate = tuning.GetDynamicDryRate(_sessionTimer);
            GameEvents.TriggerDrynessRateChanged(currentDryRate, Mathf.Clamp01(_sessionTimer / tuning.sessionDuration));

            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    CellType type = Grid.GetCellType(x, z);
                    if (type == CellType.Trench || type == CellType.Canal || type == CellType.Bridge) continue;

                    float currentMoisture = Grid.GetMoisture(x, z);
                    float newMoisture = Mathf.Max(tuning.minMoisture, currentMoisture - (currentDryRate * dt));
                    Grid.SetMoisture(x, z, newMoisture);
                }
            }

            // 4. Swap buffer so next heat becomes current heat
            Grid.SwapBuffers();

            // 5. Post-tick checks (Surface Ignition & Protected Cell Lost)
            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    float heat = Grid.GetHeat(x, z);
                    bool wasBurning = Grid.WasBurning(x, z);
                    bool isBurning = heat >= tuning.burningThreshold;

                    if (isBurning && !wasBurning)
                    {
                        Grid.SetWasBurning(x, z, true);
                        GridCoord coord = new GridCoord(x, z);
                        GameEvents.TriggerCellIgnitedVisible(coord);
                    }
                    else if (!isBurning && wasBurning)
                    {
                        Grid.SetWasBurning(x, z, false);
                    }
                }
            }
        }

        private void ApplyRainEffect(float dt)
        {
            if (Grid == null || tuning == null) return;

            int width = Grid.Width;
            int height = Grid.Height;

            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    float heat = Grid.GetHeat(x, z);
                    // Sel hangus tetap hangus (GDD 10.11)
                    if (heat < tuning.scorchedThreshold && heat > 0f)
                    {
                        float cooled = Mathf.Max(0f, heat - tuning.rainHeatDrop * dt);
                        Grid.SetHeat(x, z, cooled);
                        if (heat >= tuning.smolderingThreshold && cooled < tuning.smolderingThreshold)
                        {
                            GameEvents.TriggerCellExtinguished(new GridCoord(x, z));
                        }
                    }

                    float moisture = Grid.GetMoisture(x, z);
                    if (moisture < 1.0f)
                    {
                        Grid.SetMoisture(x, z, Mathf.Min(1.0f, moisture + tuning.rainMoistureGain * dt));
                    }
                }
            }
        }

        private void UpdateProbeTimers(float dt)
        {
            int width = Grid.Width;
            int height = Grid.Height;

            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    float timer = Grid.GetProbeTimer(x, z);
                    if (timer > 0f)
                    {
                        Grid.SetProbeTimer(x, z, Mathf.Max(0f, timer - dt));
                    }
                }
            }
        }
    }
}
