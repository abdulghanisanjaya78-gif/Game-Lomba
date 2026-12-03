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

        [SerializeField] private Animator _animator;

        private Transform _torso;
        private Transform _nozzleTip;
        private PlayerController _playerController;
        private bool _isWaterToolActive;
        private bool _isDigging;
        private bool _cutsceneHideHandTools;

        // Clean right-hand grip poses relative to root/torso/arm-right
        private static readonly Vector3 ShovelCarryPos = new Vector3(0.140f, 0.045f, 0.020f);
        private static readonly Quaternion ShovelCarryRot = Quaternion.Euler(324.80f, 81.90f, 330.25f);
        private static readonly Vector3 ShovelDigPos = new Vector3(0.120f, 0.139f, -0.030f);
        private static readonly Quaternion ShovelDigRot = Quaternion.Euler(359.37f, 210.97f, 174.88f);
        private static readonly Vector3 ShovelTargetScale = new Vector3(0.018f, 0.018f, 0.018f);

        private void FindKeyTransforms()
        {
            if (_torso == null)
            {
                _torso = transform.Find("root/torso");
                if (_torso == null)
                {
                    foreach (var t in GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "torso")
                        {
                            _torso = t;
                            break;
                        }
                    }
                }
            }

            if (_playerController == null)
            {
                _playerController = GetComponent<PlayerController>() ?? GetComponentInParent<PlayerController>();
            }

            if (_nozzleTip == null && waterSprayerVisual != null)
            {
                foreach (var t in waterSprayerVisual.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.Contains("DiffuserTip") || t.name.Contains("FrontBarrel") || t.name.Contains("Water_Spray_FX"))
                    {
                        _nozzleTip = t;
                        break;
                    }
                }
            }
        }

        public Vector3 GetNozzleWorldPosition()
        {
            FindKeyTransforms();

            Vector3 aimPoint = (_playerController != null) ? _playerController.AimWorldPoint : Vector3.zero;

            // Arah bidikan horizontal dari pemain menuju kursor
            Vector3 aimDir = transform.forward;
            if (aimPoint != Vector3.zero)
            {
                Vector3 dir = aimPoint - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    aimDir = dir.normalized;
                }
            }

            // Jika model 3D alat semprot ada di tangan kanan, gunakan posisi tangan sebagai titik awal
            if (waterSprayerVisual != null && waterSprayerVisual.activeInHierarchy)
            {
                Vector3 handPos = waterSprayerVisual.transform.position;
                // Proyeksikan moncong maju ke depan searah bidikan kursor
                return handPos + aimDir * 0.45f + Vector3.up * 0.04f;
            }

            // Fallback ketinggian tangan di depan badan searah bidikan kursor
            Vector3 rightOffset = Vector3.Cross(Vector3.up, aimDir).normalized * 0.20f;
            return transform.position + Vector3.up * 0.52f + aimDir * 0.55f + rightOffset;
        }

        private Animator GetAnimator()
        {
            if (_animator == null)
            {
                _animator = GetComponent<Animator>() ?? GetComponentInChildren<Animator>();
            }
            return _animator;
        }

        private void Awake()
        {
            GetAnimator();
        }

        private void OnEnable()
        {
            GameEvents.OnToolChanged += HandleToolChanged;
            GameEvents.OnActionStarted += HandleActionStarted;
            GameEvents.OnActionCompleted += HandleActionEnded;
            GameEvents.OnActionCancelled += HandleActionEnded;
        }

        private void OnDisable()
        {
            GameEvents.OnToolChanged -= HandleToolChanged;
            GameEvents.OnActionStarted -= HandleActionStarted;
            GameEvents.OnActionCompleted -= HandleActionEnded;
            GameEvents.OnActionCancelled -= HandleActionEnded;
        }

        private void HandleActionStarted(string actionName, float duration)
        {
            if (!string.IsNullOrEmpty(actionName) && (actionName.Contains("Gali") || actionName.Contains("Parit") || actionName.Contains("Dig") || actionName.Contains("Tusuk") || actionName.Contains("Menusuk")))
            {
                _isDigging = true;
                var anim = GetAnimator();
                if (anim != null)
                {
                    anim.SetBool("IsDigging", true);
                    anim.CrossFadeInFixedTime("Dig_Shovel", 0.12f);
                }
            }
        }

        private void HandleActionEnded()
        {
            _isDigging = false;
            var anim = GetAnimator();
            if (anim != null)
            {
                anim.SetBool("IsDigging", false);
                anim.CrossFadeInFixedTime("Idle", 0.18f);
            }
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
                bool showShovel = isTrench && !_cutsceneHideHandTools;
                shovelVisual.SetActive(showShovel);
                if (showShovel)
                {
                    shovelVisual.transform.localScale = ShovelTargetScale;
                    if (!_isDigging)
                    {
                        shovelVisual.transform.localPosition = ShovelCarryPos;
                        shovelVisual.transform.localRotation = ShovelCarryRot;
                    }
                }
            }

            if (waterSprayerVisual != null)
            {
                waterSprayerVisual.SetActive(isWater && !_cutsceneHideHandTools);
            }

            if (backpackTankVisual != null)
            {
                backpackTankVisual.SetActive(true);
            }

            GetAnimator()?.SetBool("IsWaterTool", isWater);
            _isWaterToolActive = isWater;
            FindKeyTransforms();
        }

        public void SetCutsceneHideHandTools(bool hide)
        {
            _cutsceneHideHandTools = hide;
            if (hide)
            {
                if (shovelVisual != null) shovelVisual.SetActive(false);
                if (waterSprayerVisual != null) waterSprayerVisual.SetActive(false);
            }
            else if (_playerController != null && _playerController.ToolController != null)
            {
                UpdateVisuals((int)_playerController.ToolController.CurrentTool);
            }
        }

        private void LateUpdate()
        {
            if (Cutscenes.CutsceneState.IsActive ||
                (Cutscenes.EndingCutsceneDirector.Instance != null && Cutscenes.EndingCutsceneDirector.Instance.IsEndingPlaying))
            {
                return;
            }

            if (shovelVisual != null && shovelVisual.activeSelf)
            {
                Vector3 targetPos = _isDigging ? ShovelDigPos : ShovelCarryPos;
                Quaternion targetRot = _isDigging ? ShovelDigRot : ShovelCarryRot;
                float blend = Time.deltaTime * 16f;
                shovelVisual.transform.localPosition = Vector3.Lerp(shovelVisual.transform.localPosition, targetPos, blend);
                shovelVisual.transform.localRotation = Quaternion.Slerp(shovelVisual.transform.localRotation, targetRot, blend);
                shovelVisual.transform.localScale = ShovelTargetScale;
            }

            if (!_isWaterToolActive || _torso == null) return;

            Vector3 aimPoint = (_playerController != null) ? _playerController.AimWorldPoint : Vector3.zero;
            if (aimPoint == Vector3.zero) return;

            Vector3 aimDir = aimPoint - _torso.position;
            aimDir.y = 0f;
            if (aimDir.sqrMagnitude < 0.001f) return;

            Quaternion targetTorsoRot = Quaternion.LookRotation(aimDir.normalized, Vector3.up);

            bool isSpraying = (_playerController != null && _playerController.ToolController != null && _playerController.ToolController.IsSpraying);
            bool isMoving = (_animator != null && _animator.GetBool("IsMoving"));

            if (isSpraying)
            {
                // Saat menyemprot / mouse drag: senjata & torso membidik langsung ke arah kursor tanpa clamp yang mengunci
                _torso.rotation = targetTorsoRot;
            }
            else if (!isMoving)
            {
                // Saat berdiri diam membawa alat semprot: torso mengikuti arah mouse secara halus
                _torso.rotation = Quaternion.Slerp(_torso.rotation, targetTorsoRot, Time.deltaTime * 18f);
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
