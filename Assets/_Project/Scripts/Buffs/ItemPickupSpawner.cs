using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Player;

namespace ApiDiBawahTanah.Buffs
{
    public class ItemPickupSpawner : MonoBehaviour
    {
        public static ItemPickupSpawner Instance { get; private set; }

        [Header("Spawn Timing")]
        [SerializeField] private float firstSpawnTime = 60f;
        [SerializeField] private float spawnInterval = 75f;
        [SerializeField] private float itemLifetime = 40f;
        [SerializeField] private int minPlayerDistCells = 4;
        [SerializeField] private int maxPlayerDistCells = 12;

        [Header("Item Pool & Visuals")]
        [SerializeField] private BuffItemData[] itemPool;
        [SerializeField] private Sprite groundRingSprite;

        private float _nextSpawnTime = 60f;
        private ItemPickup _activePickup;
        private PlayerController _player;
        private FireSimulator _simulator;

        public ItemPickup ActivePickup => _activePickup;
        public BuffItemData[] ItemPool => itemPool;

        public void DevSyncToTime(float sessionTime)
        {
            while (_nextSpawnTime < sessionTime)
            {
                _nextSpawnTime += Mathf.Max(5f, spawnInterval);
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (groundRingSprite == null && RuntimeAssetRegistry.Instance != null)
            {
                groundRingSprite = RuntimeAssetRegistry.Instance.ringWhite;
            }
#if UNITY_EDITOR
            if (groundRingSprite == null)
            {
                groundRingSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/ring_white.png");
            }
#endif
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += HandleLevelStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= HandleLevelStarted;
        }

        private void HandleLevelStarted()
        {
            _nextSpawnTime = firstSpawnTime;
            if (_activePickup != null)
            {
                Destroy(_activePickup.gameObject);
                _activePickup = null;
            }
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsGameActive) return;
            if (Time.timeScale <= 0f) return;
            if (itemPool == null || itemPool.Length == 0) return;

            if (_activePickup != null) return;

            if (gm.SessionTime >= _nextSpawnTime)
            {
                _nextSpawnTime = gm.SessionTime + spawnInterval;
                TrySpawnRandomPickup();
            }
        }

        [ContextMenu("Debug Spawn Near Player")]
        public void DebugSpawnNearPlayerContext()
        {
            DebugSpawnNearPlayer(0);
        }

        public ItemPickup DebugSpawnNearPlayer(int poolIndex = 0)
        {
            if (itemPool == null || itemPool.Length == 0) return null;
            if (_player == null) _player = Object.FindAnyObjectByType<PlayerController>();
            if (_simulator == null) _simulator = Object.FindAnyObjectByType<FireSimulator>();

            float cellSize = (_simulator != null && _simulator.Tuning != null) ? _simulator.Tuning.cellSize : 2.0f;
            Vector3 spawnPos = _player != null
                ? _player.transform.position + _player.transform.forward * cellSize * 1.5f
                : MapLayoutData.PlayerSpawnWorldPos + Vector3.right * cellSize;
            spawnPos.y = 0.05f;

            var data = itemPool[Mathf.Clamp(poolIndex, 0, itemPool.Length - 1)];
            return SpawnAtPosition(data, spawnPos);
        }

        public ItemPickup TrySpawnRandomPickup()
        {
            if (itemPool == null || itemPool.Length == 0) return null;
            if (_simulator == null) _simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (_player == null) _player = Object.FindAnyObjectByType<PlayerController>();

            var grid = _simulator != null ? _simulator.Grid : GameManager.Instance?.Grid;
            if (grid == null) return null;

            float cellSize = (_simulator != null && _simulator.Tuning != null) ? _simulator.Tuning.cellSize : 2.0f;
            float smolder = (_simulator != null && _simulator.Tuning != null) ? _simulator.Tuning.smolderingThreshold : 0.20f;

            GridCoord pCoord = _player != null
                ? _player.CurrentGridCoord
                : MapLayoutData.PlayerSpawnCoord;

            var candidates = new List<GridCoord>();
            for (int x = 1; x < grid.Width - 1; x++)
            {
                for (int z = 1; z < grid.Height - 1; z++)
                {
                    CellType t = grid.GetCellType(x, z);
                    if (t != CellType.Ground && t != CellType.Forest) continue;
                    if (grid.GetHeat(x, z) >= smolder) continue;

                    float dist = pCoord.DistanceTo(new GridCoord(x, z));
                    if (dist < minPlayerDistCells || dist > maxPlayerDistCells) continue;

                    candidates.Add(new GridCoord(x, z));
                }
            }

            if (candidates.Count == 0) return null;

            GridCoord chosen = candidates[Random.Range(0, candidates.Count)];
            Vector3 worldPos = new Vector3(chosen.x * cellSize, 0.05f, chosen.z * cellSize);
            BuffItemData itemData = itemPool[Random.Range(0, itemPool.Length)];

            var spawned = SpawnAtPosition(itemData, worldPos);
            if (spawned != null && itemData != null)
            {
                GameEvents.TriggerWarningToast($"Suplai muncul di map: {itemData.title}!");
            }
            return spawned;
        }

        private ItemPickup SpawnAtPosition(BuffItemData data, Vector3 pos)
        {
            if (data == null) return null;
            if (_activePickup != null)
            {
                Destroy(_activePickup.gameObject);
                _activePickup = null;
            }

            var go = new GameObject($"SupplyPickup_{data.id}");
            go.transform.position = pos;
            var pickup = go.AddComponent<ItemPickup>();
            pickup.Initialize(data, itemLifetime, groundRingSprite);
            _activePickup = pickup;
            return pickup;
        }
    }
}
