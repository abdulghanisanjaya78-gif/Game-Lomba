using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Player;

namespace ApiDiBawahTanah.UI
{
    public class ToolSelectorUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private Button[] toolButtons;
        [SerializeField] private GameObject[] activeFrames;
        [SerializeField] private TextMeshProUGUI trenchCountText;
        [SerializeField] private ToolController.ToolType[] slotToolTypes = new ToolController.ToolType[] { ToolController.ToolType.Water, ToolController.ToolType.Trench };

        [Header("Polish")]
        [SerializeField] private float selectedScale = 1.12f;
        [SerializeField] private float selectedLiftY = 10f;

        private ToolController.ToolType _currentTool = ToolController.ToolType.Water;
        private float[] _baseSlotY;
        private RectTransform[] _buttonRects;
        private ToolController _cachedToolController;
        private int _lastDisplayedRemaining = int.MinValue;
        private int _lastDisplayedMax = int.MinValue;
        private bool _lastDisplayedTrenchAllowed = true;

        private void Awake()
        {
            AutoBindReferencesIfMissing();
            CacheBasePositions();
        }

        private void CacheBasePositions()
        {
            if (toolButtons == null) return;
            _baseSlotY = new float[toolButtons.Length];
            _buttonRects = new RectTransform[toolButtons.Length];
            for (int i = 0; i < toolButtons.Length; i++)
            {
                if (toolButtons[i] != null)
                {
                    var rt = toolButtons[i].GetComponent<RectTransform>();
                    _buttonRects[i] = rt;
                    _baseSlotY[i] = rt != null ? rt.anchoredPosition.y : 0f;
                }
            }
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += HandleLevelStarted;
            GameEvents.OnToolChanged += HandleToolChanged;
            GameEvents.OnTrenchesLeftChanged += HandleTrenchesLeftChanged;
            GameEvents.OnTrenchChargesChanged += HandleTrenchChargesChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= HandleLevelStarted;
            GameEvents.OnToolChanged -= HandleToolChanged;
            GameEvents.OnTrenchesLeftChanged -= HandleTrenchesLeftChanged;
            GameEvents.OnTrenchChargesChanged -= HandleTrenchChargesChanged;
        }

        private ToolController GetToolController()
        {
            if (_cachedToolController == null)
            {
                _cachedToolController = Object.FindAnyObjectByType<ToolController>();
            }
            return _cachedToolController;
        }

        private void Start()
        {
            var tc = GetToolController();
            if (tc != null)
            {
                _currentTool = tc.CurrentTool;
                HandleTrenchesLeftChanged(tc.RemainingTrenches);
            }
            UpdateSlotsVisual();
        }

        private void HandleLevelStarted()
        {
            _lastDisplayedRemaining = int.MinValue;
            _lastDisplayedMax = int.MinValue;
            var tc = GetToolController();
            if (tc != null)
            {
                _currentTool = tc.CurrentTool;
                HandleTrenchesLeftChanged(tc.RemainingTrenches);
            }
            UpdateSlotsVisual();
        }

        public void Initialize(int startingTool, int maxTrenches)
        {
            _currentTool = (ToolController.ToolType)startingTool;
            UpdateSlotsVisual();
            HandleTrenchesLeftChanged(maxTrenches);
        }

        private void HandleToolChanged(int toolIndex)
        {
            _currentTool = (ToolController.ToolType)toolIndex;
            UpdateSlotsVisual();
        }

        private void HandleTrenchChargesChanged(int current, int max, float regen)
        {
            HandleTrenchesLeftChanged(current);
        }

        public void HandleTrenchesLeftChanged(int remaining)
        {
            if (trenchCountText == null) return;

            var gm = GameManager.Instance;
            bool trenchAllowed = (gm == null || gm.CurrentLevelData == null || gm.CurrentLevelData.allowTrench);
            if (!trenchAllowed)
            {
                if (_lastDisplayedTrenchAllowed || _lastDisplayedRemaining == int.MinValue)
                {
                    _lastDisplayedTrenchAllowed = false;
                    _lastDisplayedRemaining = -1;
                    _lastDisplayedMax = -1;
                    trenchCountText.text = "KUNCI";
                    trenchCountText.color = new Color(0.7f, 0.7f, 0.7f, 0.8f);
                }
            }
            else
            {
                var tc = GetToolController();
                int max = tc != null ? tc.MaxTrenchCharges : ((gm != null && gm.CurrentLevelData != null) ? gm.CurrentLevelData.maxTrenches : 5);
                if (_lastDisplayedTrenchAllowed && _lastDisplayedRemaining == remaining && _lastDisplayedMax == max)
                {
                    return;
                }
                _lastDisplayedTrenchAllowed = true;
                _lastDisplayedRemaining = remaining;
                _lastDisplayedMax = max;
                trenchCountText.text = $"{remaining}/{max}";
                trenchCountText.color = remaining > 0 ? Color.white : new Color(1f, 0.35f, 0.35f, 1f);
            }
        }

        public void UpdateSlotsVisual()
        {
            if (toolButtons == null) return;

            var gm = GameManager.Instance;
            bool trenchAllowed = (gm == null || gm.CurrentLevelData == null || gm.CurrentLevelData.allowTrench);

            for (int i = 0; i < toolButtons.Length; i++)
            {
                var btn = toolButtons[i];
                if (btn == null) continue;

                ToolController.ToolType assignedType = (slotToolTypes != null && i < slotToolTypes.Length) ? slotToolTypes[i] : (ToolController.ToolType)i;
                bool isSelected = (assignedType == _currentTool);
                bool isTrench = (assignedType == ToolController.ToolType.Trench);

                // Highlight border frame
                if (activeFrames != null && i < activeFrames.Length && activeFrames[i] != null)
                {
                    activeFrames[i].SetActive(isSelected);
                }

                // Scale punch on selected
                btn.transform.localScale = isSelected ? Vector3.one * selectedScale : Vector3.one;

                // Color tint on button label & image
                var lbl = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null)
                {
                    if (isTrench && !trenchAllowed)
                    {
                        lbl.color = new Color(0.55f, 0.55f, 0.55f, 0.7f);
                    }
                    else
                    {
                        lbl.color = isSelected ? Color.white : new Color(0.85f, 0.85f, 0.9f, 0.9f);
                    }
                }
            }
        }

        private void Update()
        {
            if (toolButtons == null) return;
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < toolButtons.Length; i++)
            {
                var btn = toolButtons[i];
                if (btn == null) continue;
                ToolController.ToolType assignedType = (slotToolTypes != null && i < slotToolTypes.Length) ? slotToolTypes[i] : (ToolController.ToolType)i;
                bool isSelected = (assignedType == _currentTool);

                Vector3 targetScale = isSelected ? Vector3.one * selectedScale : Vector3.one * 0.96f;
                btn.transform.localScale = Vector3.Lerp(btn.transform.localScale, targetScale, dt * 14f);

                if (_baseSlotY != null && i < _baseSlotY.Length && _buttonRects != null && i < _buttonRects.Length)
                {
                    var rt = _buttonRects[i];
                    if (rt != null)
                    {
                        float targetY = _baseSlotY[i] + (isSelected ? selectedLiftY : 0f);
                        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, Mathf.Lerp(rt.anchoredPosition.y, targetY, dt * 14f));
                    }
                }
            }
        }

        public void OnSlotClicked(int slotIndex)
        {
            var tc = GetToolController();
            if (tc != null)
            {
                ToolController.ToolType targetTool = (slotToolTypes != null && slotIndex < slotToolTypes.Length) ? slotToolTypes[slotIndex] : (ToolController.ToolType)slotIndex;
                tc.SelectTool(targetTool);
            }
        }

        private void AutoBindReferencesIfMissing()
        {
            if (toolButtons == null || toolButtons.Length == 0)
            {
                toolButtons = new Button[3];
                activeFrames = new GameObject[3];

                for (int i = 0; i < 3; i++)
                {
                    var slotObj = transform.Find($"Tool_Slot_{i}");
                    if (slotObj != null)
                    {
                        toolButtons[i] = slotObj.GetComponent<Button>();
                        var frame = slotObj.Find("Highlight_Frame");
                        if (frame != null)
                        {
                            activeFrames[i] = frame.gameObject;
                            var img = frame.GetComponent<Image>();
                            if (img != null)
                            {
                                img.fillCenter = false;
                                img.raycastTarget = false;
                            }
                        }

                        if (i == 2)
                        {
                            var badge = slotObj.Find("Trench_Badge");
                            if (badge != null)
                            {
                                trenchCountText = badge.GetComponentInChildren<TextMeshProUGUI>();
                            }
                        }

                        int slotIdx = i;
                        if (toolButtons[i] != null)
                        {
                            toolButtons[i].onClick.RemoveAllListeners();
                            toolButtons[i].onClick.AddListener(() => OnSlotClicked(slotIdx));
                        }
                    }
                }
            }
        }
    }
}
