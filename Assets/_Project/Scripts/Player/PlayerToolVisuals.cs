using UnityEngine;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.Player
{
    /// <summary>
    /// Controls the visual items held by the player based on the currently selected tool.
    /// Equips shovel when Trench tool is active, water sprayer when Water tool is active.
    /// </summary>
    public class PlayerToolVisuals : MonoBehaviour
    {
        [Header("Tool Visuals")]
        [Tooltip("The shovel object held in the hand (active when Trench tool is selected)")]
        [SerializeField] private GameObject shovelVisual;

        [Tooltip("The water sprayer nozzle held in the hands (active when Water tool is selected)")]
        [SerializeField] private GameObject waterSprayerVisual;

        [Tooltip("The water tank backpack worn on the back")]
        [SerializeField] private GameObject backpackTankVisual;

        private Animator _animator;

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
        }

        private void OnEnable()
        {
            GameEvents.OnToolChanged += HandleToolChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnToolChanged -= HandleToolChanged;
        }

        private void Start()
        {
            if (_animator == null)
            {
                _animator = GetComponentInChildren<Animator>();
            }

            // Sync with current tool on startup
            var toolController = GetComponent<ToolController>() ?? GetComponentInParent<ToolController>();
            if (toolController != null)
            {
                UpdateVisuals((int)toolController.CurrentTool);
            }
            else
            {
                UpdateVisuals(-1);
            }
        }

        private void HandleToolChanged(int toolIndex)
        {
            UpdateVisuals(toolIndex);
        }

        public void UpdateVisuals(int toolIndex)
        {
            // ToolType.Trench is index 2, ToolType.Water is index 1
            bool isTrench = (toolIndex == (int)ToolController.ToolType.Trench);
            bool isWater = (toolIndex == (int)ToolController.ToolType.Water);

            if (shovelVisual != null)
            {
                shovelVisual.SetActive(isTrench);
            }

            if (waterSprayerVisual != null)
            {
                waterSprayerVisual.SetActive(isWater);
            }

            if (backpackTankVisual != null)
            {
                backpackTankVisual.SetActive(true);
            }

            if (_animator != null)
            {
                _animator.SetBool("IsWaterTool", isWater);
            }
        }

        public void SetShovelVisual(GameObject visual)
        {
            shovelVisual = visual;
        }

        public void SetWaterSprayerVisual(GameObject visual)
        {
            waterSprayerVisual = visual;
        }

        public void SetBackpackTankVisual(GameObject visual)
        {
            backpackTankVisual = visual;
        }
    }
}
