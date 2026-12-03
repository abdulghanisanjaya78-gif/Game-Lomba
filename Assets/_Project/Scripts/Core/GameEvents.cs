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
        public static event Action<GridCoord> OnScorchedWashedClean;
        public static event Action<GridCoord, CellType> OnProtectedCellLost;
        public static event Action<GridCoord> OnTrenchCreated;
        public static event Action<GridCoord, float> OnCellDoused;
        public static event Action<UnityEngine.Vector3, UnityEngine.Vector3> OnWaterSprayed;

        // Player & Resource events
        public static event Action<float, float> OnWaterChanged;
        public static event Action<float, float, bool> OnStaminaChanged; // current, max, isExhausted
        public static event Action<int> OnToolChanged;
        public static event Action<int> OnTrenchesLeftChanged;
        public static event Action<int, int, float> OnTrenchChargesChanged; // current, max, regenProgress
        public static event Action OnWaterTankFilled;
        public static event Action<int> OnTrenchChargeRegenerated;
        public static event Action OnWaterUltimateReady;

        // Session & Village events (GDD 10.4, 10.5, 10.10, 10.11)
        public static event Action<float, float> OnVillageIntegrityChanged; // current, max (0..100)
        public static event Action<float, float> OnDrynessRateChanged;      // currentDryRate, percent (0..1)
        public static event Action<float> OnRainWarning;                    // seconds remaining to rain
        public static event Action OnRainStarted;
        public static event Action<GridCoord> OnEmberSpawned;

        // Level & Goal events
        public static event Action OnLevelStarted;
        public static event Action<bool, string> OnLevelEnded;

        // Dog Companion events (GDD 10.6 & GDD 3)
        public static event Action OnDogCalled;
        public static event Action<float, float> OnDogCooldownChanged; // current, max
        public static event Action<GridCoord, int, float> OnDogAreaMarked; // coord, radius, duration

        // Wildlife events (GDD 7.5 Organic Clues)
        public static event Action<Wildlife.WildlifeAgent, string> OnWildlifeAgitated;
        public static event Action<Wildlife.WildlifeAgent> OnWildlifeFleeing;
        public static event Action<Wildlife.WildlifeAgent> OnWildlifeLost;
        public static event Action<Wildlife.WildlifeAgent> OnWildlifeSaved;

        // Action Feedback & Cast Bar events (GDD Bagian 9)
        public static event Action<string, float> OnActionStarted; // actionName, duration
        public static event Action<float> OnActionProgress;       // 0 to 1
        public static event Action OnActionCompleted;
        public static event Action OnActionCancelled;
        public static event Action<string> OnActionFailed;        // failure reason message
        public static event Action<bool> OnCanalRefillStatusChanged;

        // Buff Cards & Item Pickups events
        public static event Action OnBuffsChanged;
        public static event Action<Buffs.BuffCardData[]> OnCardDraftOpened;
        public static event Action OnCardDraftClosed;
        public static event Action<Buffs.BuffItemData> OnItemPickedUp;

        // Water Ultimate (Bom Air Raksasa) events
        public static event Action<float, float> OnWaterUltimateChargeChanged; // current, max
        public static event Action<UnityEngine.Vector3, UnityEngine.Vector3, float> OnWaterUltimateLaunched;
        public static event Action<UnityEngine.Vector3, int> OnWaterUltimateDetonated;

        // Special Explosive Fire (Api Letup - Melompati Sungai & Parit) events
        public static event Action<GridCoord, UnityEngine.Vector3, float> OnExplosiveFireArmed;
        public static event Action<GridCoord> OnExplosiveFireDefused;
        public static event Action<UnityEngine.Vector3, UnityEngine.Vector3[], float> OnExplosiveFireErupted;
        public static event Action<GridCoord, UnityEngine.Vector3> OnExplosiveFireLanded;

        // Interactive Tutorial events
        public static event Action<bool> OnTutorialStateChanged;
        public static event Action<int, int, string, string> OnTutorialStepChanged; // stepIdx, totalSteps, title, body

        // Trigger dispatchers
        public static void TriggerCellIgnitedVisible(GridCoord coord) => OnCellIgnitedVisible?.Invoke(coord);
        public static void TriggerCellHeatRevealed(GridCoord coord, ProbeHeatTier tier, float duration) => OnCellHeatRevealed?.Invoke(coord, tier, duration);
        public static void TriggerCellExtinguished(GridCoord coord) => OnCellExtinguished?.Invoke(coord);
        public static void TriggerScorchedWashedClean(GridCoord coord) => OnScorchedWashedClean?.Invoke(coord);
        public static void TriggerCellDoused(GridCoord coord, float preHeat) => OnCellDoused?.Invoke(coord, preHeat);
        public static void TriggerWaterSprayed(UnityEngine.Vector3 fromPos, UnityEngine.Vector3 toPos) => OnWaterSprayed?.Invoke(fromPos, toPos);
        public static void TriggerProtectedCellLost(GridCoord coord, CellType type) => OnProtectedCellLost?.Invoke(coord, type);
        public static void TriggerTrenchCreated(GridCoord coord) => OnTrenchCreated?.Invoke(coord);

        public static void TriggerWaterChanged(float current, float max) => OnWaterChanged?.Invoke(current, max);
        public static void TriggerStaminaChanged(float current, float max, bool isExhausted) => OnStaminaChanged?.Invoke(current, max, isExhausted);
        public static void TriggerLevelStarted() => OnLevelStarted?.Invoke();
        public static void TriggerToolChanged(int toolIndex) => OnToolChanged?.Invoke(toolIndex);
        public static void TriggerTrenchesLeftChanged(int remaining) => OnTrenchesLeftChanged?.Invoke(remaining);
        public static void TriggerTrenchChargesChanged(int current, int max, float regenProgress) => OnTrenchChargesChanged?.Invoke(current, max, regenProgress);
        public static void TriggerWaterTankFilled() => OnWaterTankFilled?.Invoke();
        public static void TriggerTrenchChargeRegenerated(int current) => OnTrenchChargeRegenerated?.Invoke(current);
        public static void TriggerWaterUltimateReady() => OnWaterUltimateReady?.Invoke();

        public static void TriggerVillageIntegrityChanged(float current, float max) => OnVillageIntegrityChanged?.Invoke(current, max);
        public static void TriggerDrynessRateChanged(float rate, float percent) => OnDrynessRateChanged?.Invoke(rate, percent);
        public static void TriggerRainWarning(float secondsToRain) => OnRainWarning?.Invoke(secondsToRain);
        public static void TriggerRainStarted() => OnRainStarted?.Invoke();
        public static void TriggerEmberSpawned(GridCoord coord) => OnEmberSpawned?.Invoke(coord);

        public static void TriggerLevelEnded(bool won, string reason) => OnLevelEnded?.Invoke(won, reason);

        public static void TriggerDogCalled() => OnDogCalled?.Invoke();
        public static void TriggerDogCooldownChanged(float current, float max) => OnDogCooldownChanged?.Invoke(current, max);
        public static void TriggerDogAreaMarked(GridCoord coord, int radius, float duration) => OnDogAreaMarked?.Invoke(coord, radius, duration);

        public static void TriggerWildlifeAgitated(Wildlife.WildlifeAgent agent, string reason) => OnWildlifeAgitated?.Invoke(agent, reason);
        public static void TriggerWildlifeFleeing(Wildlife.WildlifeAgent agent) => OnWildlifeFleeing?.Invoke(agent);
        public static void TriggerWildlifeLost(Wildlife.WildlifeAgent agent) => OnWildlifeLost?.Invoke(agent);
        public static void TriggerWildlifeSaved(Wildlife.WildlifeAgent agent) => OnWildlifeSaved?.Invoke(agent);

        public static void TriggerActionStarted(string actionName, float duration) => OnActionStarted?.Invoke(actionName, duration);
        public static void TriggerActionProgress(float progress) => OnActionProgress?.Invoke(progress);
        public static void TriggerActionCompleted() => OnActionCompleted?.Invoke();
        public static void TriggerActionCancelled() => OnActionCancelled?.Invoke();
        public static void TriggerActionFailed(string reason) => OnActionFailed?.Invoke(reason);
        public static void TriggerWarningToast(string message) => OnActionFailed?.Invoke(message);
        public static void TriggerCanalRefillStatusChanged(bool isRefilling) => OnCanalRefillStatusChanged?.Invoke(isRefilling);

        public static void TriggerBuffsChanged() => OnBuffsChanged?.Invoke();
        public static void TriggerCardDraftOpened(Buffs.BuffCardData[] choices) => OnCardDraftOpened?.Invoke(choices);
        public static void TriggerCardDraftClosed() => OnCardDraftClosed?.Invoke();
        public static void TriggerItemPickedUp(Buffs.BuffItemData item) => OnItemPickedUp?.Invoke(item);

        public static void TriggerWaterUltimateChargeChanged(float current, float max) => OnWaterUltimateChargeChanged?.Invoke(current, max);
        public static void TriggerWaterUltimateLaunched(UnityEngine.Vector3 origin, UnityEngine.Vector3 target, float duration) => OnWaterUltimateLaunched?.Invoke(origin, target, duration);
        public static void TriggerWaterUltimateDetonated(UnityEngine.Vector3 impactWorld, int radiusCells) => OnWaterUltimateDetonated?.Invoke(impactWorld, radiusCells);

        public static void TriggerExplosiveFireArmed(GridCoord coord, UnityEngine.Vector3 worldPos, float fuseDuration) => OnExplosiveFireArmed?.Invoke(coord, worldPos, fuseDuration);
        public static void TriggerExplosiveFireDefused(GridCoord coord) => OnExplosiveFireDefused?.Invoke(coord);
        public static void TriggerExplosiveFireErupted(UnityEngine.Vector3 originWorld, UnityEngine.Vector3[] landingWorlds, float flightDuration) => OnExplosiveFireErupted?.Invoke(originWorld, landingWorlds, flightDuration);
        public static void TriggerExplosiveFireLanded(GridCoord coord, UnityEngine.Vector3 worldPos) => OnExplosiveFireLanded?.Invoke(coord, worldPos);

        public static void TriggerTutorialStateChanged(bool isActive) => OnTutorialStateChanged?.Invoke(isActive);
        public static void TriggerTutorialStepChanged(int stepIdx, int totalSteps, string title, string body) => OnTutorialStepChanged?.Invoke(stepIdx, totalSteps, title, body);
    }
}
