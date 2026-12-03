using System;
using UnityEngine;

namespace ApiDiBawahTanah.Grid
{
    public class FireGrid
    {
        public int Width { get; private set; }
        public int Height { get; private set; }
        public int TotalCells => Width * Height;

        // Flat data arrays for cache efficiency (GDD 7.1 & 11.2)
        private float[] _heatCurrent;
        private float[] _heatNext;
        private float[] _moisture;
        private CellType[] _types;
        private bool[] _protectedCells;
        private float[] _probeTimers;
        private bool[] _wasBurning;
        private float[] _scorchWashProgress;

        public FireGrid(int width, int height)
        {
            Width = width;
            Height = height;

            int size = width * height;
            _heatCurrent = new float[size];
            _heatNext = new float[size];
            _moisture = new float[size];
            _types = new CellType[size];
            _protectedCells = new bool[size];
            _probeTimers = new float[size];
            _wasBurning = new bool[size];
            _scorchWashProgress = new float[size];
        }

        public int GetIndex(int x, int z) => z * Width + x;
        public int GetIndex(GridCoord coord) => coord.z * Width + coord.x;

        public bool IsValidCoord(int x, int z) => x >= 0 && x < Width && z >= 0 && z < Height;
        public bool IsValidCoord(GridCoord coord) => coord.x >= 0 && coord.x < Width && coord.z >= 0 && coord.z < Height;

        public GridCoord IndexToCoord(int index) => new GridCoord(index % Width, index / Width);

        // Heat accessors
        public float GetHeat(int x, int z) => _heatCurrent[GetIndex(x, z)];
        public float GetHeat(GridCoord coord) => _heatCurrent[GetIndex(coord)];
        public void SetHeat(int x, int z, float value)
        {
            int idx = GetIndex(x, z);
            float clamped = Mathf.Clamp01(value);
            _heatCurrent[idx] = clamped;
            _heatNext[idx] = clamped;
            if (clamped < 1.0f) _scorchWashProgress[idx] = 0f;
        }
        public void SetHeat(GridCoord coord, float value) => SetHeat(coord.x, coord.z, value);

        public float GetScorchWashProgress(int x, int z) => _scorchWashProgress[GetIndex(x, z)];
        public float GetScorchWashProgress(GridCoord coord) => _scorchWashProgress[GetIndex(coord)];
        public float AddScorchWashProgress(int x, int z, float delta)
        {
            int idx = GetIndex(x, z);
            _scorchWashProgress[idx] = Mathf.Clamp01(_scorchWashProgress[idx] + Mathf.Max(0f, delta));
            return _scorchWashProgress[idx];
        }
        public void ResetScorchWashProgress(int x, int z) => _scorchWashProgress[GetIndex(x, z)] = 0f;

        // Next buffer write (used during tick simulation)
        public float GetNextHeat(int x, int z) => _heatNext[GetIndex(x, z)];
        public void SetNextHeat(int x, int z, float value) => _heatNext[GetIndex(x, z)] = Mathf.Clamp01(value);
        public void AddNextHeat(int x, int z, float delta) => _heatNext[GetIndex(x, z)] = Mathf.Clamp01(_heatNext[GetIndex(x, z)] + delta);

        // Moisture accessors
        public float GetMoisture(int x, int z) => _moisture[GetIndex(x, z)];
        public float GetMoisture(GridCoord coord) => _moisture[GetIndex(coord)];
        public void SetMoisture(int x, int z, float value) => _moisture[GetIndex(x, z)] = Mathf.Clamp01(value);
        public void SetMoisture(GridCoord coord, float value) => SetMoisture(coord.x, coord.z, value);

        // Cell Type accessors
        public CellType GetCellType(int x, int z) => _types[GetIndex(x, z)];
        public CellType GetCellType(GridCoord coord) => _types[GetIndex(coord)];
        public void SetCellType(int x, int z, CellType type) => _types[GetIndex(x, z)] = type;
        public void SetCellType(GridCoord coord, CellType type) => SetCellType(coord.x, coord.z, type);

        // Protected status
        public bool IsProtected(int x, int z) => _protectedCells[GetIndex(x, z)];
        public bool IsProtected(GridCoord coord) => _protectedCells[GetIndex(coord)];
        public void SetProtected(int x, int z, bool isProtected) => _protectedCells[GetIndex(x, z)] = isProtected;
        public void SetProtected(GridCoord coord, bool isProtected) => SetProtected(coord.x, coord.z, isProtected);

        // Probe timer accessors
        public float GetProbeTimer(int x, int z) => _probeTimers[GetIndex(x, z)];
        public float GetProbeTimer(GridCoord coord) => _probeTimers[GetIndex(coord)];
        public void SetProbeTimer(int x, int z, float timer) => _probeTimers[GetIndex(x, z)] = timer;
        public void SetProbeTimer(GridCoord coord, float timer) => SetProbeTimer(coord.x, coord.z, timer);

        public bool WasBurning(int x, int z) => _wasBurning[GetIndex(x, z)];
        public void SetWasBurning(int x, int z, bool burning) => _wasBurning[GetIndex(x, z)] = burning;

        // Double buffer swap
        public void SwapBuffers()
        {
            var temp = _heatCurrent;
            _heatCurrent = _heatNext;
            _heatNext = temp;
        }

        // Copy current to next at the start of a tick
        public void CopyCurrentToNext()
        {
            Array.Copy(_heatCurrent, _heatNext, TotalCells);
        }

        public CellHeatStatus GetHeatStatus(int x, int z)
        {
            float h = GetHeat(x, z);
            if (h >= 1.0f) return CellHeatStatus.Scorched;
            if (h >= 0.7f) return CellHeatStatus.Burning;
            if (h >= 0.2f) return CellHeatStatus.Smoldering;
            return CellHeatStatus.Normal;
        }

        public CellHeatStatus GetHeatStatus(GridCoord coord) => GetHeatStatus(coord.x, coord.z);

        public bool IsFlammable(int x, int z)
        {
            CellType t = GetCellType(x, z);
            return t == CellType.Ground || t == CellType.Village || t == CellType.Forest;
        }
        public bool IsFlammable(GridCoord coord) => IsFlammable(coord.x, coord.z);

        public bool CanConductHeat(int x, int z)
        {
            CellType t = GetCellType(x, z);
            // Kanal, Jembatan, dan Parit tidak bisa terbakar & tidak meneruskan panas (GDD 10.1)
            if (t == CellType.Canal || t == CellType.Bridge || t == CellType.Trench || t == CellType.Obstacle) return false;
            // Sel hangus tidak meneruskan panas (bahan bakar habis)
            if (GetHeat(x, z) >= 1.0f) return false;
            return true;
        }
        public bool CanConductHeat(GridCoord coord) => CanConductHeat(coord.x, coord.z);

        public ProbeHeatTier GetProbeTier(int x, int z)
        {
            float h = GetHeat(x, z);
            if (h >= 0.70f) return ProbeHeatTier.VeryHot; // Merah
            if (h >= 0.45f) return ProbeHeatTier.Hot;     // Oranye
            if (h >= 0.20f) return ProbeHeatTier.Warm;    // Kuning
            return ProbeHeatTier.Cold;                    // Biru
        }

        public ProbeHeatTier GetProbeTier(GridCoord coord) => GetProbeTier(coord.x, coord.z);
    }
}
