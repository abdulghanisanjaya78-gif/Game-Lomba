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
        [SerializeField] private float selectedScale = 1.06f;

        private ToolController.ToolType _currentTool = ToolController.ToolType.Water;

        private void Awake()
        {
            AutoBindReferencesIfMissing();
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += HandleLevelStarted;
            GameEvents.OnToolChanged += HandleToolChanged;
            GameEvents.OnTrenchesLeftChanged += HandleTrenchesLeftChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= HandleLevelStarted;
            GameEvents.OnToolChanged -= HandleToolChanged;
            GameEvents.OnTrenchesLeftChanged -= HandleTrenchesLeftChanged;
        }

        private void Start()
        {
            var tc = Object.FindAnyObjectByType<ToolController>();
            if (tc != null)
            {
                _currentTool = tc.CurrentTool;
                HandleTrenchesLeftChanged(tc.RemainingTrenches);
            }
            UpdateSlotsVisual();
        }

        private void HandleLevelStarted()
        {
            var tc = Object.FindAnyObjectByType<ToolController>();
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

        public void HandleTrenchesLeftChanged(int remaining)
        {
            if (trenchCountText == null) return;

            var gm = GameManager.Instance;
            if (gm != null && gm.CurrentLevelData != null && !gm.CurrentLevelData.allowTrench)
            {
                trenchCountText.text = "KUNCI";
                trenchCountText.color = new Color(0.7f, 0.7f, 0.7f, 0.8f);
            }
            else
            {
                int max = (gm != null && gm.CurrentLevelData != null) ? gm.CurrentLevelData.maxTrenches : 5;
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

        public void OnSlotClicked(int slotIndex)
        {
            var tc = Object.FindAnyObjectByType<ToolController>();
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
