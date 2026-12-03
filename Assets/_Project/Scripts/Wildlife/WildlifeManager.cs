using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.Wildlife
{
    public class WildlifeManager : MonoBehaviour
    {
        public static WildlifeManager Instance { get; private set; }

        [Header("Tracked Wildlife")]
        [SerializeField] private List<WildlifeAgent> trackedAnimals = new List<WildlifeAgent>();

        public int TotalCount => _initialTotalCount;
        public int AliveCount { get; private set; }
        public int AgitatedCount { get; private set; }
        public float SavedPercentage => _initialTotalCount > 0 ? (float)AliveCount / _initialTotalCount : 1f;

        private int _initialTotalCount = 0;
        private float _lastAgitationBroadcastTime = -10f;
        private const float AgitationCooldown = 4.0f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            RefreshAnimals();
        }

        private void OnEnable()
        {
            GameEvents.OnWildlifeAgitated += HandleWildlifeAgitated;
            GameEvents.OnWildlifeLost += HandleWildlifeLost;
        }

        private void OnDisable()
        {
            GameEvents.OnWildlifeAgitated -= HandleWildlifeAgitated;
            GameEvents.OnWildlifeLost -= HandleWildlifeLost;
        }

        public void RefreshAnimals()
        {
            trackedAnimals.Clear();
            var found = Object.FindObjectsByType<WildlifeAgent>();
            trackedAnimals.AddRange(found);
            _initialTotalCount = trackedAnimals.Count;
            AliveCount = _initialTotalCount;
            AgitatedCount = 0;

            Debug.Log($"<color=green>[WildlifeManager] Initialized with {_initialTotalCount} wildlife agents.</color>");
        }

        public void KillAllForDefeatEnding()
        {
            if (trackedAnimals.Count == 0) RefreshAnimals();
            for (int i = 0; i < trackedAnimals.Count; i++)
            {
                if (trackedAnimals[i] != null)
                {
                    trackedAnimals[i].ForceKillForDefeatEnding();
                }
            }
        }

        private void Update()
        {
            // Update counts
            int alive = 0;
            int agitated = 0;
            for (int i = 0; i < trackedAnimals.Count; i++)
            {
                var a = trackedAnimals[i];
                if (a != null && a.IsAlive)
                {
                    alive++;
                    if (a.IsAgitated) agitated++;
                }
            }

            AliveCount = alive;
            AgitatedCount = agitated;
        }

        private void HandleWildlifeAgitated(WildlifeAgent agent, string reason)
        {
            // Throttle notification so we don't spam console every frame
            if (Time.time - _lastAgitationBroadcastTime > AgitationCooldown)
            {
                _lastAgitationBroadcastTime = Time.time;
                Debug.Log($"<color=yellow>[WildlifeManager] ⚠️ PERINGATAN ORGANIK: {reason} ({agent.gameObject.name})</color>");
            }
        }

        private void HandleWildlifeLost(WildlifeAgent agent)
        {
            AliveCount = Mathf.Max(0, AliveCount - 1);
            Debug.LogWarning($"<color=red>[WildlifeManager] Satwa gugur: {agent.SpeciesName}! Sisa satwa hidup: {AliveCount}/{_initialTotalCount}</color>");

            // If sanctuary is completely wiped out
            if (AliveCount == 0 && _initialTotalCount > 0)
            {
                Debug.LogError("<color=red>[WildlifeManager] Seluruh satwa di Cagar Alam telah musnah!</color>");
            }
        }
    }
}
