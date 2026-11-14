using System;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.Core
{
    public static class GameEvents
    {
        // Fire & Cell events
        public static event Action<GridCoord> OnCellIgnitedVisible;
        public static event Action<GridCoord, ProbeHeatTier, float> OnCellHeatRevealed;
        public static event Action<GridCoord> OnCellExtinguished;
        public static event Action<GridCoord, CellType> OnProtectedCellLost;
        public static event Action<GridCoord> OnTrenchCreated;
        public static event Action<GridCoord, float> OnCellDoused;
        public static event Action<UnityEngine.Vector3, UnityEngine.Vector3> OnWaterSprayed;

        // Player & Resource events
        public static event Action<float, float> OnWaterChanged;
        public static event Action<int> OnToolChanged;
        public static event Action<int> OnTrenchesLeftChanged;

        // Level & Goal events
        public static event Action<bool, string> OnLevelEnded;

        // Wildlife events (GDD 7.5 Organic Clues)
        public static event Action<Wildlife.WildlifeAgent, string> OnWildlifeAgitated;
        public static event Action<Wildlife.WildlifeAgent> OnWildlifeFleeing;
        public static event Action<Wildlife.WildlifeAgent> OnWildlifeLost;
        public static event Action<Wildlife.WildlifeAgent> OnWildlifeSaved;

        // Trigger dispatchers
        public static void TriggerCellIgnitedVisible(GridCoord coord) => OnCellIgnitedVisible?.Invoke(coord);
        public static void TriggerCellHeatRevealed(GridCoord coord, ProbeHeatTier tier, float duration) => OnCellHeatRevealed?.Invoke(coord, tier, duration);
        public static void TriggerCellExtinguished(GridCoord coord) => OnCellExtinguished?.Invoke(coord);
        public static void TriggerCellDoused(GridCoord coord, float preHeat) => OnCellDoused?.Invoke(coord, preHeat);
        public static void TriggerWaterSprayed(UnityEngine.Vector3 fromPos, UnityEngine.Vector3 toPos) => OnWaterSprayed?.Invoke(fromPos, toPos);
        public static void TriggerProtectedCellLost(GridCoord coord, CellType type) => OnProtectedCellLost?.Invoke(coord, type);
        public static void TriggerTrenchCreated(GridCoord coord) => OnTrenchCreated?.Invoke(coord);

        public static void TriggerWaterChanged(float current, float max) => OnWaterChanged?.Invoke(current, max);
        public static void TriggerToolChanged(int toolIndex) => OnToolChanged?.Invoke(toolIndex);
        public static void TriggerTrenchesLeftChanged(int remaining) => OnTrenchesLeftChanged?.Invoke(remaining);

        public static void TriggerLevelEnded(bool won, string reason) => OnLevelEnded?.Invoke(won, reason);

        public static void TriggerWildlifeAgitated(Wildlife.WildlifeAgent agent, string reason) => OnWildlifeAgitated?.Invoke(agent, reason);
        public static void TriggerWildlifeFleeing(Wildlife.WildlifeAgent agent) => OnWildlifeFleeing?.Invoke(agent);
        public static void TriggerWildlifeLost(Wildlife.WildlifeAgent agent) => OnWildlifeLost?.Invoke(agent);
        public static void TriggerWildlifeSaved(Wildlife.WildlifeAgent agent) => OnWildlifeSaved?.Invoke(agent);
    }
}
