using System;

namespace ApiDiBawahTanah.Buffs
{
    public enum BuffStat
    {
        HoseRange,
        HoseHeatPower,
        HoseWaterCost,
        WaterCapacity,
        WaterRefillRate,
        MoveSpeed,
        StaminaDrain,
        TrenchDigTime,
        TrenchRegenTime,
        TrenchMaxCharges,
        DogCooldown,
        DogSenseRadius,
        UltimateChargeRate,
        UltimateRadiusBonus
    }

    [Serializable]
    public struct BuffModifier
    {
        public BuffStat stat;
        public float multiplier;
        public float additive;

        public BuffModifier(BuffStat stat, float multiplier = 1f, float additive = 0f)
        {
            this.stat = stat;
            this.multiplier = multiplier;
            this.additive = additive;
        }
    }

    /// <summary>
    /// Null-safe static facade so gameplay systems can read buff modifiers with one call.
    /// </summary>
    public static class StatBuffs
    {
        public static float Mod(BuffStat stat, float baseValue)
        {
            return BuffManager.Instance != null
                ? BuffManager.Instance.ModifyStat(stat, baseValue)
                : baseValue;
        }

        public static bool FreeWater =>
            BuffManager.Instance != null && BuffManager.Instance.FreeWater;

        public static bool InfiniteStamina =>
            BuffManager.Instance != null && BuffManager.Instance.InfiniteStamina;
    }
}
