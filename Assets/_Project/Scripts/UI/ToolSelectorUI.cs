using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Player;

namespace ApiDiBawahTanah.UI
{
    public class ToolSelectorUI : MonoBehaviour
    {
        [System.Serializable]
        public class ToolSlot
        {
            public ToolController.ToolType toolType;
            public GameObject rootObject;
            public Image backgroundBorder;
            public Image iconImage;
            public TextMeshProUGUI hotkeyText;
            public TextMeshProUGUI nameText;
            public TextMeshProUGUI badgeText; // Used for trench count
            public Color normalColor = new Color(0.25f, 0.25f, 0.28f, 0.85f);
            public Color selectedColor = new Color(1.0f, 0.75f, 0.15f, 1.0f);
        }

        [Header("Slots Setup")]
        [SerializeField] private ToolSlot[] slots;

        [Header("Audio or Visual Polish")]
        [SerializeField] private float selectedScaleMultiplier = 1.08f;

        private int _currentToolIndex = 1; // Default water

        private void OnEnable()
        {
            GameEvents.OnToolChanged += HandleToolChanged;
            GameEvents.OnTrenchesLeftChanged += HandleTrenchesLeftChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnToolChanged -= HandleToolChanged;
            GameEvents.OnTrenchesLeftChanged -= HandleTrenchesLeftChanged;
        }

        public void Initialize(int startingTool, int maxTrenches)
        {
            _currentToolIndex = startingTool;
            UpdateSlotsVisual();
            HandleTrenchesLeftChanged(maxTrenches);
        }

        private void HandleToolChanged(int toolIndex)
        {
            _currentToolIndex = toolIndex;
            UpdateSlotsVisual();
        }

        private void HandleTrenchesLeftChanged(int remaining)
        {
            // Update trench slot badge (Slot 2 = Trench)
            if (slots != null && slots.Length > 2 && slots[2].badgeText != null)
            {
                slots[2].badgeText.text = $"{remaining}/6";
                slots[2].badgeText.color = remaining > 0 ? Color.white : new Color(1f, 0.35f, 0.35f, 1f);
            }
        }

        public void UpdateSlotsVisual()
        {
            if (slots == null) return;

            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot.rootObject == null) continue;

                bool isSelected = (int)slot.toolType == _currentToolIndex;

                if (slot.backgroundBorder != null)
                {
                    slot.backgroundBorder.color = isSelected ? slot.selectedColor : slot.normalColor;
                }

                // Smooth scale punch
                slot.rootObject.transform.localScale = isSelected ? Vector3.one * selectedScaleMultiplier : Vector3.one;

                if (slot.nameText != null)
                {
                    slot.nameText.color = isSelected ? Color.white : new Color(0.8f, 0.8f, 0.8f, 0.8f);
                    slot.nameText.fontStyle = isSelected ? FontStyles.Bold : FontStyles.Normal;
                }
            }
        }

        // OnClick handler if player clicks a slot with mouse
        public void OnSlotClicked(int toolIndex)
        {
            var tc = Object.FindAnyObjectByType<ToolController>();
            if (tc != null)
            {
                tc.SelectTool((ToolController.ToolType)toolIndex);
            }
        }
    }
}
