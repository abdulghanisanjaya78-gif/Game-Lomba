using UnityEngine;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.Player
{
    /// <summary>
    /// Controls the visual items held by the player based on the currently selected tool.
    /// Equips shovel when Trench tool is active, unequips when switching to other tools.
    /// </summary>
    public class PlayerToolVisuals : MonoBehaviour
    {
        [Header("Tool Visuals")]
        [Tooltip("The shovel object held in the hand (active when Trench tool is selected)")]
        [SerializeField] private GameObject shovelVisual;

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
            // ToolType.Trench is index 2
            bool isTrench = (toolIndex == (int)ToolController.ToolType.Trench);
            if (shovelVisual != null)
            {
                shovelVisual.SetActive(isTrench);
            }
        }

        public void SetShovelVisual(GameObject visual)
        {
            shovelVisual = visual;
        }
    }
}
