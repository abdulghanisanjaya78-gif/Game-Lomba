using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Audio;

namespace ApiDiBawahTanah.Buffs
{
    public class CardDraftDirector : MonoBehaviour
    {
        public static CardDraftDirector Instance { get; private set; }

        [Header("Extinguish Milestones (Cells Extinguished)")]
        [SerializeField] private int[] draftExtinguishMilestones = new int[] { 14, 34, 60, 92, 130, 175, 225 };

        [Header("Card Pool")]
        [SerializeField] private BuffCardData[] cardPool;

        private int _nextDraftIndex = 0;
        private int _extinguishedCount = 0;
        private BuffCardData[] _currentChoices;
        private float _savedTimeScale = 1f;
        private bool _isDraftActive = false;
        private bool _pendingDraftOpen = false;
        private readonly List<BuffCardData> _availableBuffer = new List<BuffCardData>(16);

        public bool IsDraftActive => _isDraftActive;
        public BuffCardData[] CurrentChoices => _currentChoices;
        public BuffCardData[] CardPool => cardPool;
        public int ExtinguishedCount => _extinguishedCount;
        public int NextMilestoneTarget => (draftExtinguishMilestones != null && _nextDraftIndex < draftExtinguishMilestones.Length)
            ? draftExtinguishMilestones[_nextDraftIndex]
            : -1;

        public void DevSyncToTime(float sessionTime)
        {
            // Drafts are now earned by extinguishing fires rather than fixed session timestamps.
        }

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
            GameEvents.OnLevelStarted += HandleLevelStarted;
            GameEvents.OnLevelEnded += HandleLevelEnded;
            GameEvents.OnCellExtinguished += HandleCellExtinguished;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= HandleLevelStarted;
            GameEvents.OnLevelEnded -= HandleLevelEnded;
            GameEvents.OnCellExtinguished -= HandleCellExtinguished;
        }

        private void OnDestroy()
        {
            if (_isDraftActive)
            {
                _isDraftActive = false;
                Time.timeScale = _savedTimeScale > 0f ? _savedTimeScale : 1f;
            }
            if (Instance == this) Instance = null;
        }

        private void HandleLevelStarted()
        {
            _nextDraftIndex = 0;
            _extinguishedCount = 0;
            _pendingDraftOpen = false;
            CancelActiveDraftIfOpen();
            _currentChoices = null;
            GameEvents.TriggerBuffsChanged();
        }

        private void HandleLevelEnded(bool won, string reason)
        {
            _pendingDraftOpen = false;
            CancelActiveDraftIfOpen();
        }

        private void CancelActiveDraftIfOpen()
        {
            if (!_isDraftActive) return;
            _isDraftActive = false;
            _currentChoices = null;
            Time.timeScale = _savedTimeScale > 0f ? _savedTimeScale : 1f;
            GameEvents.TriggerCardDraftClosed();
        }

        private void HandleCellExtinguished(Grid.GridCoord coord)
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsGameActive) return;

            _extinguishedCount++;
            GameEvents.TriggerBuffsChanged();

            if (draftExtinguishMilestones != null && _nextDraftIndex < draftExtinguishMilestones.Length)
            {
                if (_extinguishedCount >= draftExtinguishMilestones[_nextDraftIndex])
                {
                    _nextDraftIndex++;
                    _pendingDraftOpen = true;
                }
            }
        }

        private void Update()
        {
            if (!_pendingDraftOpen || _isDraftActive) return;

            var gm = GameManager.Instance;
            if (gm == null || !gm.IsGameActive) return;
            if (Time.timeScale <= 0f) return;

            _pendingDraftOpen = false;
            OpenDraft();
        }

        [ContextMenu("Debug Open Draft")]
        public void DebugOpenDraft()
        {
            if (_isDraftActive) return;
            OpenDraft();
        }

        public void OpenDraft()
        {
            if (cardPool == null || cardPool.Length == 0)
            {
                Debug.LogWarning("[CardDraftDirector] cardPool kosong, lewati draft.");
                return;
            }

            var available = _availableBuffer;
            available.Clear();
            for (int i = 0; i < cardPool.Length; i++)
            {
                var c = cardPool[i];
                if (c == null) continue;
                if (BuffManager.Instance != null && BuffManager.Instance.HasCard(c)) continue;
                available.Add(c);
            }

            if (available.Count == 0)
            {
                Debug.Log("[CardDraftDirector] Semua kartu sudah diambil.");
                return;
            }

            // Fisher-Yates shuffle
            for (int i = available.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                var tmp = available[i];
                available[i] = available[j];
                available[j] = tmp;
            }

            int pickCount = Mathf.Min(3, available.Count);
            _currentChoices = new BuffCardData[pickCount];
            for (int i = 0; i < pickCount; i++)
            {
                _currentChoices[i] = available[i];
            }

            _savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            _isDraftActive = true;

            GameEvents.TriggerCardDraftOpened(_currentChoices);
        }

        public void PickCard(int index)
        {
            if (!_isDraftActive || _currentChoices == null) return;
            if (index < 0 || index >= _currentChoices.Length) return;

            BuffCardData picked = _currentChoices[index];
            _isDraftActive = false;
            _currentChoices = null;

            if (BuffManager.Instance != null && picked != null)
            {
                BuffManager.Instance.AddCard(picked);
            }

            Time.timeScale = _savedTimeScale > 0f ? _savedTimeScale : 1f;
            GameEvents.TriggerCardDraftClosed();

            AudioManager.Instance?.PlayBuffChime();
            if (picked != null)
            {
                GameEvents.TriggerWarningToast($"Kartu Aktif: {picked.title}");
            }
        }
    }
}
