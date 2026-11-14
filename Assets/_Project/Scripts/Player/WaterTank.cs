using UnityEngine;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.Player
{
    public class WaterTank : MonoBehaviour
    {
        [SerializeField] private FireTuning tuning;

        public float CurrentWater { get; private set; }
        public float MaxWater => tuning != null ? tuning.maxWaterCapacity : 100f;
        public bool IsNearCanal { get; private set; }

        public void Initialize(FireTuning fireTuning)
        {
            tuning = fireTuning;
            CurrentWater = MaxWater;
            GameEvents.TriggerWaterChanged(CurrentWater, MaxWater);
        }

        private void Start()
        {
            if (tuning != null)
            {
                CurrentWater = MaxWater;
                GameEvents.TriggerWaterChanged(CurrentWater, MaxWater);
            }
        }

        public void UpdateWaterRefill(bool nearCanal, float dt)
        {
            if (IsNearCanal != nearCanal)
            {
                IsNearCanal = nearCanal;
                GameEvents.TriggerCanalRefillStatusChanged(IsNearCanal);
            }

            if (IsNearCanal && CurrentWater < MaxWater)
            {
                CurrentWater = Mathf.Min(MaxWater, CurrentWater + (tuning.waterRefillRate * dt));
                GameEvents.TriggerWaterChanged(CurrentWater, MaxWater);
            }
        }

        public bool HasWaterForDouse()
        {
            return tuning != null && CurrentWater >= tuning.waterCostPerDouse;
        }

        public bool ConsumeWater(float amount)
        {
            if (CurrentWater >= amount)
            {
                CurrentWater -= amount;
                GameEvents.TriggerWaterChanged(CurrentWater, MaxWater);
                return true;
            }
            return false;
        }
    }
}
