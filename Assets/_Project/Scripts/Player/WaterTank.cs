using UnityEngine;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Buffs;

namespace ApiDiBawahTanah.Player
{
    public class WaterTank : MonoBehaviour
    {
        [SerializeField] private FireTuning tuning;

        public float CurrentWater { get; private set; }
        public float MaxWater => StatBuffs.Mod(BuffStat.WaterCapacity, tuning != null ? tuning.maxWaterCapacity : 100f);
        public bool IsNearCanal { get; private set; }
        public bool DevInfiniteWater { get; set; }

        private void Awake()
        {
            if (GetComponent<CanalRefillVFX>() == null)
            {
                gameObject.AddComponent<CanalRefillVFX>();
            }
        }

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
                float prevWater = CurrentWater;
                float refillRate = StatBuffs.Mod(BuffStat.WaterRefillRate, tuning.waterRefillRate);
                CurrentWater = Mathf.Min(MaxWater, CurrentWater + (refillRate * dt));
                GameEvents.TriggerWaterChanged(CurrentWater, MaxWater);

                if (prevWater < MaxWater - 0.05f && CurrentWater >= MaxWater - 0.05f)
                {
                    CurrentWater = MaxWater;
                    GameEvents.TriggerWaterTankFilled();
                    GameEvents.TriggerWarningToast("Tangki air terisi PENUH!");
                }
            }
        }

        public void RefillFull()
        {
            CurrentWater = MaxWater;
            GameEvents.TriggerWaterChanged(CurrentWater, MaxWater);
        }

        public void OnCapacityIncreased(float addedCapacity)
        {
            if (addedCapacity > 0f)
            {
                CurrentWater = Mathf.Min(MaxWater, CurrentWater + addedCapacity);
            }
            GameEvents.TriggerWaterChanged(CurrentWater, MaxWater);
        }

        public bool HasWaterForDouse()
        {
            return tuning != null && CurrentWater >= tuning.waterCostPerDouse;
        }

        public bool ConsumeWater(float amount)
        {
            if (DevInfiniteWater)
            {
                if (CurrentWater < MaxWater) RefillFull();
                return true;
            }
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
