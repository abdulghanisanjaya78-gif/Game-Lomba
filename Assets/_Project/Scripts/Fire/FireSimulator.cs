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

        private float _tickTimer = 0f;

        public void Initialize(FireGrid grid, FireTuning fireTuning)
        {
            Grid = grid;
            tuning = fireTuning;
            _tickTimer = 0f;
            IsRunning = true;
        }

        private void Update()
        {
            if (Grid == null || tuning == null || !IsRunning) return;

            // Update probe reveal timers continuously
            UpdateProbeTimers(Time.deltaTime);

            // Discrete simulation tick with time accumulator (GDD 7.2 & 11.2)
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

            // 2. Fire growth & 4-way spread calculation (GDD 7.2)
            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    CellType type = Grid.GetCellType(x, z);

                    // Parit dan Kanal tidak bisa terbakar & tidak meneruskan panas
                    if (type == CellType.Trench || type == CellType.Canal) continue;

                    float currentHeat = Grid.GetHeat(x, z);
                    float currentMoisture = Grid.GetMoisture(x, z);

                    // Hanya sel dengan heat >= 0.2 (Membara/Terbakar) yang bertumbuh & merambat
                    if (currentHeat >= tuning.smolderingThreshold)
                    {
                        // S.heat += selfGrowth * (1 - S.moisture) * dt
                        float growthDelta = tuning.selfGrowth * (1.0f - currentMoisture) * dt;
                        Grid.AddNextHeat(x, z, growthDelta);

                        // Merambat ke 4 tetangga: atas, bawah, kiri, kanan
                        for (int i = 0; i < GridCoord.Cardinals.Length; i++)
                        {
                            GridCoord neighborCoord = new GridCoord(x, z) + GridCoord.Cardinals[i];
                            if (!Grid.IsValidCoord(neighborCoord)) continue;

                            CellType neighborType = Grid.GetCellType(neighborCoord);
                            if (neighborType == CellType.Trench || neighborType == CellType.Canal) continue;

                            // Jika tetangga sudah hangus, tidak perlu dipanaskan lagi
                            if (Grid.GetHeat(neighborCoord) >= tuning.scorchedThreshold) continue;

                            float neighborMoisture = Grid.GetMoisture(neighborCoord);
                            // N.heat += spreadRate * (1 - N.moisture) * S.heat * dt
                            float spreadDelta = tuning.spreadRate * (1.0f - neighborMoisture) * currentHeat * dt;
                            Grid.AddNextHeat(neighborCoord.x, neighborCoord.z, spreadDelta);
                        }
                    }
                }
            }

            // 3. Natural soil drying & swap buffers
            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    CellType type = Grid.GetCellType(x, z);
                    if (type == CellType.Trench || type == CellType.Canal) continue;

                    // moisture -= dryRate * dt
                    float currentMoisture = Grid.GetMoisture(x, z);
                    float newMoisture = Mathf.Max(tuning.minMoisture, currentMoisture - (tuning.dryRate * dt));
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

                        // Cek jika sel yang terbakar adalah sel yang dilindungi (Desa / Hutan)
                        if (Grid.IsProtected(coord))
                        {
                            GameEvents.TriggerProtectedCellLost(coord, Grid.GetCellType(coord));
                        }
                    }
                    else if (!isBurning && wasBurning)
                    {
                        Grid.SetWasBurning(x, z, false);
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
