using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Player;

namespace ApiDiBawahTanah.Buffs
{
    public class BuffManager : MonoBehaviour
    {
        public static BuffManager Instance { get; private set; }

        public class ActiveTimedItem
        {
            public BuffItemData data;
            public float remainingTime;
            public float duration;
        }

        private readonly List<BuffCardData> _activeCards = new List<BuffCardData>();
        private readonly List<ActiveTimedItem> _activeItems = new List<ActiveTimedItem>();

        public IReadOnlyList<BuffCardData> ActiveCards => _activeCards;
        public IReadOnlyList<ActiveTimedItem> ActiveItems => _activeItems;

        public bool FreeWater { get; private set; }
        public bool InfiniteStamina { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += ResetBuffs;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= ResetBuffs;
        }

        public void ResetBuffs()
        {
            _activeCards.Clear();
            _activeItems.Clear();
            FreeWater = false;
            InfiniteStamina = false;
            GameEvents.TriggerBuffsChanged();
        }

        private void Update()
        {
            if (_activeItems.Count == 0) return;

            bool removedAny = false;
            float dt = Time.deltaTime;
            for (int i = _activeItems.Count - 1; i >= 0; i--)
            {
                _activeItems[i].remainingTime -= dt;
                if (_activeItems[i].remainingTime <= 0f)
                {
                    _activeItems.RemoveAt(i);
                    removedAny = true;
                }
            }

            if (removedAny)
            {
                RecomputeFlags();
                GameEvents.TriggerBuffsChanged();
            }
        }

        public bool HasCard(BuffCardData card)
        {
            return card != null && _activeCards.Contains(card);
        }

        public void RemoveCard(BuffCardData card)
        {
            if (card == null || !_activeCards.Remove(card)) return;
            RecomputeFlags();
            Object.FindAnyObjectByType<ToolController>()?.NotifyBuffUpdated();
            var tank = Object.FindAnyObjectByType<WaterTank>();
            if (tank != null) GameEvents.TriggerWaterChanged(tank.CurrentWater, tank.MaxWater);
            GameEvents.TriggerBuffsChanged();
        }

        public void ClearTimedItems()
        {
            if (_activeItems.Count == 0) return;
            _activeItems.Clear();
            RecomputeFlags();
            GameEvents.TriggerBuffsChanged();
        }

        public void AddCard(BuffCardData card)
        {
            if (card == null || _activeCards.Contains(card)) return;

            float prevWaterCap = ModifyStat(BuffStat.WaterCapacity, 100f);
            _activeCards.Add(card);
            RecomputeFlags();

            float newWaterCap = ModifyStat(BuffStat.WaterCapacity, 100f);
            if (newWaterCap > prevWaterCap)
            {
                var tank = Object.FindAnyObjectByType<WaterTank>();
                if (tank != null)
                {
                    tank.OnCapacityIncreased(newWaterCap - prevWaterCap);
                }
            }

            var tools = Object.FindAnyObjectByType<ToolController>();
            if (tools != null)
            {
                tools.NotifyBuffUpdated();
            }

            GameEvents.TriggerBuffsChanged();
        }

        public void AddTimedItem(BuffItemData item)
        {
            if (item == null) return;

            ActiveTimedItem existing = null;
            for (int i = 0; i < _activeItems.Count; i++)
            {
                if (_activeItems[i].data == item)
                {
                    existing = _activeItems[i];
                    break;
                }
            }

            if (existing != null)
            {
                existing.remainingTime = item.duration;
                existing.duration = item.duration;
            }
            else
            {
                _activeItems.Add(new ActiveTimedItem
                {
                    data = item,
                    remainingTime = item.duration,
                    duration = item.duration
                });
            }

            if (item.refillTankOnPickup)
            {
                var tank = Object.FindAnyObjectByType<WaterTank>();
                if (tank != null) tank.RefillFull();
            }

            RecomputeFlags();
            GameEvents.TriggerItemPickedUp(item);
            GameEvents.TriggerBuffsChanged();
        }

        private void RecomputeFlags()
        {
            bool freeW = false;
            bool infS = false;
            for (int i = 0; i < _activeItems.Count; i++)
            {
                var d = _activeItems[i].data;
                if (d == null) continue;
                if (d.freeWater) freeW = true;
                if (d.infiniteStamina) infS = true;
            }
            FreeWater = freeW;
            InfiniteStamina = infS;
        }

        public float ModifyStat(BuffStat stat, float baseValue)
        {
            float add = 0f;
            float mult = 1f;

            for (int i = 0; i < _activeCards.Count; i++)
            {
                var mods = _activeCards[i]?.modifiers;
                if (mods == null) continue;
                for (int m = 0; m < mods.Length; m++)
                {
                    if (mods[m].stat == stat)
                    {
                        add += mods[m].additive;
                        mult *= (mods[m].multiplier <= 0f ? 1f : mods[m].multiplier);
                    }
                }
            }

            for (int i = 0; i < _activeItems.Count; i++)
            {
                var mods = _activeItems[i].data?.modifiers;
                if (mods == null) continue;
                for (int m = 0; m < mods.Length; m++)
                {
                    if (mods[m].stat == stat)
                    {
                        add += mods[m].additive;
                        mult *= (mods[m].multiplier <= 0f ? 1f : mods[m].multiplier);
                    }
                }
            }

            return (baseValue + add) * mult;
        }
    }
}
