using UnityEngine;
using UnityEngine.EventSystems;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Buffs;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ApiDiBawahTanah.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement (GDD 7.3)")]
        [SerializeField] private float moveSpeed = 4.8f; // Balanced patrol speed
        [SerializeField] private float sprintSpeed = 7.8f; // Balanced Sprint speed
        [SerializeField] private float cellSize = 2.0f;

        [Header("Sprint & Stamina")]
        [SerializeField] private float maxStamina = 150f;
        [SerializeField] private float staminaDrainRate = 15f; // Habis dalam 10 detik sprint kontinu
        [SerializeField] private float staminaRegenRate = 20f; // Pulih penuh dalam 7,5 detik
        [SerializeField] private float staminaRegenDelay = 0.8f; // Delay sebelum mulai pulih
        [SerializeField] private float minStaminaToSprint = 15f; // Syarat stamina minimal setelah lelah

        [Header("Components")]
        [SerializeField] private ToolController toolController;
        [SerializeField] private WaterTank waterTank;
        [SerializeField] private FireSimulator simulator;

        [Header("Targeting Indicator")]
        [SerializeField] private GameObject highlightIndicator;

        private CharacterController _characterController;
        private Animator _animator;
        private Camera _mainCamera;
        private GridCoord _hoveredCoord;
        private bool _isHoveringGrid;
        private Vector3 _aimWorldPoint;
        private Material _highlightMaterial;
        private Texture2D _bracketTexture;
        private GameObject _ultimatePreviewIndicator;
        private Material _ultimatePreviewMaterial;
        private Texture2D _ultimatePreviewTexture;
        private bool _isAimingUltimate;
        private float _footstepTimer = 0.35f;
        private float _verticalVelocity = -3.0f;

        private float _currentStamina = 150f;
        private float _regenTimer = 0f;
        private bool _isSprinting = false;
        private bool _isExhausted = false;
        private float _lastSentStamina = -1f;
        private bool _lastSentExhausted = false;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private Color _lastHighlightColor = new Color(-1f, -1f, -1f, -1f);
        private static readonly Plane GroundPlane = new Plane(Vector3.up, Vector3.zero);

        public float CurrentStamina => _currentStamina;
        public float MaxStamina => maxStamina;
        public bool IsSprinting => _isSprinting;
        public bool IsExhausted => _isExhausted;
        public Vector3 AimWorldPoint => _aimWorldPoint;
        public ToolController ToolController => toolController;
        public bool DevInfiniteStamina { get; set; }
        public bool ExternalBotControl { get; set; }

        public void DevRefillStamina()
        {
            _currentStamina = maxStamina;
            _isExhausted = false;
            _lastSentStamina = _currentStamina;
            _lastSentExhausted = false;
            Core.GameEvents.TriggerStaminaChanged(_currentStamina, maxStamina, false);
        }

        public void DevTeleport(Vector3 worldPos)
        {
            if (_characterController != null) _characterController.enabled = false;
            transform.position = worldPos;
            if (_characterController != null) _characterController.enabled = true;
        }

        public GridCoord CurrentGridCoord => new GridCoord(
            Mathf.RoundToInt(transform.position.x / cellSize),
            Mathf.RoundToInt(transform.position.z / cellSize)
        );

        private void Awake()
        {
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            _characterController = GetComponent<CharacterController>();
            _animator = GetComponentInChildren<Animator>();
            _mainCamera = Camera.main;

            if (toolController == null) toolController = GetComponent<ToolController>();
            if (waterTank == null) waterTank = GetComponent<WaterTank>();
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (GetComponent<WaterUltimateController>() == null) gameObject.AddComponent<WaterUltimateController>();
        }

        private void OnEnable()
        {
            Core.GameEvents.OnLevelStarted += HandleLevelStarted;
        }

        private void OnDisable()
        {
            Core.GameEvents.OnLevelStarted -= HandleLevelStarted;
        }

        private void HandleLevelStarted()
        {
            _currentStamina = maxStamina;
            _regenTimer = 0f;
            _isSprinting = false;
            _isExhausted = false;
            _lastSentStamina = -1f;
            _verticalVelocity = -3.0f;

            if (_characterController != null) _characterController.enabled = false;
            transform.position = _spawnPosition;
            transform.rotation = _spawnRotation;
            if (_characterController != null) _characterController.enabled = true;

            if (_animator != null)
            {
                _animator.SetBool("IsMoving", false);
                _animator.SetFloat("Speed", 0f);
                _animator.speed = 1f;
            }
            Core.GameEvents.TriggerStaminaChanged(_currentStamina, maxStamina, _isExhausted);
        }

        private void Start()
        {
            CreateHighlightIndicator();
            _lastSentStamina = _currentStamina;
            _lastSentExhausted = _isExhausted;
            Core.GameEvents.TriggerStaminaChanged(_currentStamina, maxStamina, _isExhausted);
        }

        private void Update()
        {
            if (Cutscenes.CutsceneState.IsActive || Time.timeScale <= 0f || (Core.GameManager.Instance != null && !Core.GameManager.Instance.IsGameActive))
            {
                if (toolController != null)
                {
                    toolController.StopSpraying();
                    toolController.CancelAction();
                }
                if (highlightIndicator != null && highlightIndicator.activeSelf)
                    highlightIndicator.SetActive(false);
                if (_ultimatePreviewIndicator != null && _ultimatePreviewIndicator.activeSelf)
                    _ultimatePreviewIndicator.SetActive(false);
                _isAimingUltimate = false;
                if (_animator != null && !Cutscenes.CutsceneState.IsActive)
                {
                    _animator.SetBool("IsMoving", false);
                    _animator.SetFloat("Speed", 0f);
                    _animator.speed = 1f;
                }
                return;
            }

            if (ExternalBotControl)
            {
                if (highlightIndicator != null && highlightIndicator.activeSelf)
                    highlightIndicator.SetActive(false);
                if (_ultimatePreviewIndicator != null && _ultimatePreviewIndicator.activeSelf)
                    _ultimatePreviewIndicator.SetActive(false);
                _isAimingUltimate = false;
                CheckCanalAdjacency();
                return;
            }

            HandleMovement();
            HandleToolSelectionInput();
            HandleMouseHoverAndAim();
            HandleToolActionInput();
            CheckCanalAdjacency();
        }

        /// <summary>
        /// Drives movement, sprint stamina, rotation, footsteps, and animations using the exact
        /// same stats and buff modifiers as human keyboard/mouse input.
        /// </summary>
        public void ApplyBotMovement(Vector3 worldMoveDir, bool wantSprint, Vector3 aimTargetWorld, bool isSpraying, float dt)
        {
            if (_characterController == null) return;

            worldMoveDir.y = 0f;
            bool isMoving = worldMoveDir.sqrMagnitude > 0.01f;
            Vector3 inputDir = isMoving ? worldMoveDir.normalized : Vector3.zero;

            bool infiniteStamina = StatBuffs.InfiniteStamina || DevInfiniteStamina;
            if (infiniteStamina)
            {
                _isExhausted = false;
                _currentStamina = maxStamina;
            }

            if (_isExhausted && _currentStamina >= minStaminaToSprint)
            {
                _isExhausted = false;
            }

            if (wantSprint && isMoving && !_isExhausted && (_currentStamina > 0f || infiniteStamina))
            {
                _isSprinting = true;
                if (!infiniteStamina)
                {
                    float drain = Mathf.Max(0f, StatBuffs.Mod(BuffStat.StaminaDrain, staminaDrainRate));
                    _currentStamina = Mathf.Max(0f, _currentStamina - drain * dt);
                    _regenTimer = 0f;
                    if (_currentStamina <= 0f)
                    {
                        _currentStamina = 0f;
                        _isSprinting = false;
                        _isExhausted = true;
                    }
                }
            }
            else
            {
                _isSprinting = false;
                _regenTimer += dt;
                if (_regenTimer >= staminaRegenDelay && _currentStamina < maxStamina)
                {
                    _currentStamina = Mathf.Min(maxStamina, _currentStamina + staminaRegenRate * dt);
                    if (_isExhausted && _currentStamina >= minStaminaToSprint)
                    {
                        _isExhausted = false;
                    }
                }
            }

            if (Mathf.Abs(_currentStamina - _lastSentStamina) > 0.01f || _isExhausted != _lastSentExhausted)
            {
                _lastSentStamina = _currentStamina;
                _lastSentExhausted = _isExhausted;
                Core.GameEvents.TriggerStaminaChanged(_currentStamina, maxStamina, _isExhausted);
            }

            Vector3 moveVelocity = Vector3.zero;
            if (isMoving)
            {
                if (toolController != null && toolController.IsActionInProgress)
                {
                    toolController.CancelAction();
                }

                if (_animator != null)
                {
                    _animator.SetBool("IsMoving", true);
                    _animator.SetFloat("Speed", _isSprinting ? 2.0f : 1.0f);
                    _animator.speed = _isSprinting ? 1.6f : 1.0f;
                }

                float stepInterval = _isSprinting ? 0.20f : 0.36f;
                _footstepTimer += dt;
                if (_footstepTimer >= stepInterval)
                {
                    _footstepTimer = 0f;
                    Audio.AudioManager.Instance?.PlayFootstep();
                }

                if (isSpraying && aimTargetWorld != Vector3.zero)
                {
                    Vector3 aimDir = aimTargetWorld - transform.position;
                    aimDir.y = 0f;
                    if (aimDir.sqrMagnitude > 0.01f)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(aimDir.normalized, Vector3.up);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 540f * dt);
                    }
                }
                else
                {
                    Quaternion targetRot = Quaternion.LookRotation(inputDir, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 720f * dt);
                }

                float activeSpeed = StatBuffs.Mod(BuffStat.MoveSpeed, _isSprinting ? sprintSpeed : moveSpeed);
                if (isSpraying)
                {
                    float factor = (simulator != null && simulator.Tuning != null) ? simulator.Tuning.spraySpeedFactor : 0.60f;
                    activeSpeed *= factor;
                }
                moveVelocity = inputDir * activeSpeed;
            }
            else
            {
                _footstepTimer = 0.30f;
                if (_animator != null)
                {
                    _animator.SetBool("IsMoving", false);
                    _animator.SetFloat("Speed", 0f);
                    _animator.speed = 1.0f;
                }

                if (aimTargetWorld != Vector3.zero && (isSpraying || (toolController != null && toolController.IsActionInProgress)))
                {
                    Vector3 aimDir = aimTargetWorld - transform.position;
                    aimDir.y = 0f;
                    if (aimDir.sqrMagnitude > 0.01f)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(aimDir.normalized, Vector3.up);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 720f * dt);
                    }
                }
            }

            if (_characterController.isGrounded)
            {
                _verticalVelocity = -3.0f;
            }
            else
            {
                _verticalVelocity += -9.81f * dt;
            }

            moveVelocity.y = _verticalVelocity;
            _characterController.Move(moveVelocity * dt);
        }

        private void HandleMovement()
        {
            Vector3 inputDir = Vector3.zero;
            bool sprintInput = false;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                float h = 0f;
                float v = 0f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
                inputDir = new Vector3(h, 0f, v).normalized;
                sprintInput = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            }
#else
            float horizontal = Input.GetAxisRaw("Horizontal");
            float vertical = Input.GetAxisRaw("Vertical");
            inputDir = new Vector3(horizontal, 0f, vertical).normalized;
            sprintInput = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif

            bool isMoving = inputDir.magnitude > 0.1f;

            bool infiniteStamina = StatBuffs.InfiniteStamina || DevInfiniteStamina;
            if (infiniteStamina)
            {
                _isExhausted = false;
                _currentStamina = maxStamina;
            }

            // Evaluasi status lelah (bisa lari lagi jika stamina sudah pulih di atas ambang batas)
            if (_isExhausted && _currentStamina >= minStaminaToSprint)
            {
                _isExhausted = false;
            }

            // Logika Sprint & Konsumsi Stamina
            if (sprintInput && isMoving && !_isExhausted && (_currentStamina > 0f || infiniteStamina))
            {
                _isSprinting = true;
                if (!infiniteStamina)
                {
                    float drain = Mathf.Max(0f, StatBuffs.Mod(BuffStat.StaminaDrain, staminaDrainRate));
                    _currentStamina = Mathf.Max(0f, _currentStamina - drain * Time.deltaTime);
                    _regenTimer = 0f;

                    if (_currentStamina <= 0f)
                    {
                        _currentStamina = 0f;
                        _isSprinting = false;
                        _isExhausted = true;
                    }
                }
            }
            else
            {
                _isSprinting = false;
                _regenTimer += Time.deltaTime;
                if (_regenTimer >= staminaRegenDelay && _currentStamina < maxStamina)
                {
                    _currentStamina = Mathf.Min(maxStamina, _currentStamina + staminaRegenRate * Time.deltaTime);
                    if (_isExhausted && _currentStamina >= minStaminaToSprint)
                    {
                        _isExhausted = false;
                    }
                }
            }

            // Kirim notifikasi event stamina ke UI hanya saat nilai atau status berubah
            if (Mathf.Abs(_currentStamina - _lastSentStamina) > 0.01f || _isExhausted != _lastSentExhausted)
            {
                _lastSentStamina = _currentStamina;
                _lastSentExhausted = _isExhausted;
                Core.GameEvents.TriggerStaminaChanged(_currentStamina, maxStamina, _isExhausted);
            }

            Vector3 moveVelocity = Vector3.zero;

            if (isMoving)
            {
                // Jika pemain bergerak saat sedang melakukan aksi tusuk/gali, batalkan aksi (GDD 7.3)
                if (toolController != null && toolController.IsActionInProgress)
                {
                    toolController.CancelAction();
                }

                if (_animator != null)
                {
                    _animator.SetBool("IsMoving", true);
                    _animator.SetFloat("Speed", _isSprinting ? 2.0f : 1.0f);
                    _animator.speed = _isSprinting ? 1.6f : 1.0f;
                }

                float stepInterval = _isSprinting ? 0.20f : 0.36f;
                _footstepTimer += Time.deltaTime;
                if (_footstepTimer >= stepInterval)
                {
                    _footstepTimer = 0f;
                    Audio.AudioManager.Instance?.PlayFootstep();
                }

                // Jika sedang menyemprot air, badan berputar halus mengikuti arah aim (senjata mendahului kursor);
                // jika jalan biasa, badan menghadap arah input gerakan WASD
                if (toolController != null && toolController.IsSpraying && _aimWorldPoint != Vector3.zero)
                {
                    Vector3 aimDir = (_aimWorldPoint - transform.position);
                    aimDir.y = 0f;
                    if (aimDir.sqrMagnitude > 0.01f)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(aimDir.normalized, Vector3.up);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 540f * Time.deltaTime);
                    }
                }
                else
                {
                    Quaternion targetRot = Quaternion.LookRotation(inputDir, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 720f * Time.deltaTime);
                }

                float activeSpeed = StatBuffs.Mod(BuffStat.MoveSpeed, _isSprinting ? sprintSpeed : moveSpeed);
                if (toolController != null && toolController.IsSpraying)
                {
                    float factor = (simulator != null && simulator.Tuning != null) ? simulator.Tuning.spraySpeedFactor : 0.60f;
                    activeSpeed *= factor;
                }
                moveVelocity = inputDir * activeSpeed;
            }
            else
            {
                _footstepTimer = 0.30f;
                if (_animator != null)
                {
                    _animator.SetBool("IsMoving", false);
                    _animator.SetFloat("Speed", 0f);
                    _animator.speed = 1.0f;
                }

                // Rotasi badan menghadap sasaran kursor saat berdiri diam dan menyemprot air
                if (toolController != null && toolController.IsSpraying && _aimWorldPoint != Vector3.zero)
                {
                    Vector3 aimDir = (_aimWorldPoint - transform.position);
                    aimDir.y = 0f;
                    if (aimDir.sqrMagnitude > 0.01f)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(aimDir.normalized, Vector3.up);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 720f * Time.deltaTime);
                    }
                }
            }

            // Gaya tekan grounding kontinu agar CharacterController tidak melayang atau tersangkut di celah lantai
            if (_characterController.isGrounded)
            {
                _verticalVelocity = -3.0f;
            }
            else
            {
                _verticalVelocity += -9.81f * Time.deltaTime;
            }

            moveVelocity.y = _verticalVelocity;
            _characterController.Move(moveVelocity * Time.deltaTime);
        }

        private void HandleToolSelectionInput()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null)
            {
                // GDD 3: Tombol 1 (Selang), Tombol 2 (Parit)
                if (kb.digit1Key.wasPressedThisFrame && toolController != null) toolController.SelectTool(ToolController.ToolType.Water);
                if (kb.digit2Key.wasPressedThisFrame && toolController != null) toolController.SelectTool(ToolController.ToolType.Trench);

                // GDD 3: Tombol F memanggil Anjing Pelacak
                if (kb.fKey.wasPressedThisFrame)
                {
                    Companion.DogCompanion.Instance?.CallDog();
                }

                // Ultimate Skill: Tombol Q melempar Bom Air Raksasa ke area kursor
                if (kb.qKey.wasPressedThisFrame)
                {
                    WaterUltimateController.Instance?.TryCastAtWorldPoint(_aimWorldPoint, _isHoveringGrid);
                }
            }
            if (mouse != null && toolController != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.1f) toolController.CycleTool(-1);
                else if (scroll < -0.1f) toolController.CycleTool(1);
            }
#else
            if (toolController != null)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) toolController.SelectTool(ToolController.ToolType.Water);
                if (Input.GetKeyDown(KeyCode.Alpha2)) toolController.SelectTool(ToolController.ToolType.Trench);
            }

            // GDD 3: Tombol F memanggil Anjing Pelacak
            if (Input.GetKeyDown(KeyCode.F))
            {
                Companion.DogCompanion.Instance?.CallDog();
            }

            // Ultimate Skill: Tombol Q melempar Bom Air Raksasa ke area kursor
            if (Input.GetKeyDown(KeyCode.Q))
            {
                WaterUltimateController.Instance?.TryCastAtWorldPoint(_aimWorldPoint, _isHoveringGrid);
            }

            if (toolController != null)
            {
                float scroll = Input.GetAxis("Mouse ScrollWheel");
                if (scroll > 0.05f) toolController.CycleTool(-1);
                else if (scroll < -0.05f) toolController.CycleTool(1);
            }
#endif
        }

        private void HandleMouseHoverAndAim()
        {
            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera == null) return;

            Vector2 mousePos = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                mousePos = Mouse.current.position.ReadValue();
            }
#else
            mousePos = Input.mousePosition;
#endif

            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera == null) return;
            Ray ray = _mainCamera.ScreenPointToRay(mousePos);

            if (GroundPlane.Raycast(ray, out float enter))
            {
                Vector3 hitPoint = ray.GetPoint(enter);
                _aimWorldPoint = hitPoint;
                int gx = Mathf.RoundToInt(hitPoint.x / cellSize);
                int gz = Mathf.RoundToInt(hitPoint.z / cellSize);

                _hoveredCoord = new GridCoord(gx, gz);

                var grid = simulator != null ? simulator.Grid : null;
                _isHoveringGrid = grid != null && grid.IsValidCoord(_hoveredCoord);

                if (highlightIndicator != null)
                {
                    highlightIndicator.SetActive(_isHoveringGrid);
                    if (_isHoveringGrid)
                    {
                        float pulseScale = cellSize * (0.94f + 0.025f * Mathf.Sin(Time.time * 5.0f));
                        highlightIndicator.transform.position = new Vector3(_hoveredCoord.x * cellSize, 0.072f, _hoveredCoord.z * cellSize);
                        highlightIndicator.transform.localScale = new Vector3(pulseScale, pulseScale, 1f);

                        float maxRange = (toolController != null && toolController.CurrentTool == ToolController.ToolType.Water)
                            ? toolController.GetCurrentHoseRange()
                            : ((simulator != null && simulator.Tuning != null) ? simulator.Tuning.toolRange : 3.0f);
                        bool inRange = CurrentGridCoord.DistanceTo(_hoveredCoord) <= maxRange;
                        CellType hoveredType = grid.GetCellType(_hoveredCoord);
                        bool invalidCell = (hoveredType == CellType.Canal || hoveredType == CellType.Bridge);

                        Color cursorCol;
                        if (!inRange || invalidCell)
                        {
                            cursorCol = new Color(0.95f, 0.30f, 0.25f, 0.45f); // Siku merah tipis transparan jika luar jangkauan / kanal
                        }
                        else if (toolController != null && toolController.IsActionInProgress)
                        {
                            cursorCol = new Color(1.0f, 0.88f, 0.25f, 0.95f);  // Kuning terang saat sedang menggali parit
                        }
                        else if (toolController != null && toolController.CurrentTool == ToolController.ToolType.Water)
                        {
                            float scorchT = (simulator != null && simulator.Tuning != null) ? simulator.Tuning.scorchedThreshold : 1.0f;
                            cursorCol = grid.GetHeat(_hoveredCoord) >= scorchT
                                ? new Color(0.64f, 0.84f, 0.96f, 0.86f) // Pecah kerak arang hangus -> dingin
                                : new Color(0.30f, 0.92f, 1.0f, 0.88f); // Cyan bersih untuk Siram Air
                        }
                        else if (toolController != null && toolController.CurrentTool == ToolController.ToolType.Trench)
                        {
                            cursorCol = new Color(1.0f, 0.68f, 0.22f, 0.88f);  // Amber hangat untuk Gali Parit
                        }
                        else
                        {
                            cursorCol = new Color(1.0f, 0.85f, 0.2f, 0.85f);
                        }

                        if (_highlightMaterial != null && cursorCol != _lastHighlightColor)
                        {
                            _lastHighlightColor = cursorCol;
                            _highlightMaterial.color = cursorCol;
                            if (_highlightMaterial.HasProperty("_BaseColor"))
                                _highlightMaterial.SetColor("_BaseColor", cursorCol);
                        }
                    }
                }
            }
            else
            {
                _isHoveringGrid = false;
                if (highlightIndicator != null) highlightIndicator.SetActive(false);
            }
        }

        private void HandleToolActionInput()
        {
            // Check Right-Mouse Hold for Bom Air [Q] 5x5 Aim Preview
            bool rightHeld = false;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) rightHeld = Mouse.current.rightButton.isPressed;
#else
            rightHeld = Input.GetMouseButton(1);
#endif
            bool canAimUlt = rightHeld && WaterUltimateController.Instance != null && WaterUltimateController.Instance.IsReady
                && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject());
            _isAimingUltimate = canAimUlt;
            UpdateUltimatePreviewVisual();

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                if (toolController != null) toolController.StopSpraying();
                return;
            }

            bool clickDown = false;
            bool clickHeld = false;

#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                clickDown = Mouse.current.leftButton.wasPressedThisFrame;
                clickHeld = Mouse.current.leftButton.isPressed;
            }
#else
            clickDown = Input.GetMouseButtonDown(0);
            clickHeld = Input.GetMouseButton(0);
#endif

            if (_isAimingUltimate)
            {
                if (toolController != null) toolController.StopSpraying();
                if (clickDown && WaterUltimateController.Instance != null)
                {
                    WaterUltimateController.Instance.TryCastAtWorldPoint(_aimWorldPoint, _isHoveringGrid);
                    _isAimingUltimate = false;
                    UpdateUltimatePreviewVisual();
                }
                return;
            }

            if (toolController == null || simulator == null) return;

            // Selang Semprot (Water): Tahan klik kiri untuk menyemprot aliran air kontinu lurus ke arah kursor
            if (toolController.CurrentTool == ToolController.ToolType.Water)
            {
                if (clickHeld && _aimWorldPoint != Vector3.zero)
                {
                    // Arahkan badan pemain secara halus ke arah petak sasaran (senjata mendahului kursor, badan menyusul)
                    Vector3 targetWorld = _aimWorldPoint;
                    Vector3 lookDir = (targetWorld - transform.position);
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.01f)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 540f * Time.deltaTime);
                    }

                    toolController.TrySprayHose(_hoveredCoord, simulator.Grid, transform.position, cellSize, Time.deltaTime, targetWorld);
                }
                else
                {
                    toolController.StopSpraying();
                }
            }
            else
            {
                toolController.StopSpraying();

                // Parit / Alat lain: dipicu per klik pertama (clickDown)
                if (clickDown && _isHoveringGrid)
                {
                    Vector3 targetWorld = new Vector3(_hoveredCoord.x * cellSize, transform.position.y, _hoveredCoord.z * cellSize);
                    Vector3 lookDir = (targetWorld - transform.position).normalized;
                    if (lookDir.sqrMagnitude > 0.01f)
                    {
                        transform.forward = lookDir;
                    }

                    toolController.TryUseTool(_hoveredCoord, simulator.Grid, transform.position, cellSize);
                }
            }
        }

        private void CheckCanalAdjacency()
        {
            if (waterTank == null || simulator == null || simulator.Grid == null) return;

            GridCoord pCoord = CurrentGridCoord;
            bool nearCanal = false;

            if (simulator.Grid.IsValidCoord(pCoord))
            {
                CellType currentType = simulator.Grid.GetCellType(pCoord);
                if (currentType == CellType.Canal || currentType == CellType.Bridge)
                {
                    nearCanal = true;
                }
            }

            if (!nearCanal)
            {
                for (int i = 0; i < GridCoord.Neighbors8.Length; i++)
                {
                    GridCoord check = pCoord + GridCoord.Neighbors8[i];
                    if (simulator.Grid.IsValidCoord(check) && simulator.Grid.GetCellType(check) == CellType.Canal)
                    {
                        nearCanal = true;
                        break;
                    }
                }
            }

            waterTank.UpdateWaterRefill(nearCanal, Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (_highlightMaterial != null) Destroy(_highlightMaterial);
            if (_bracketTexture != null) Destroy(_bracketTexture);
            if (_ultimatePreviewMaterial != null) Destroy(_ultimatePreviewMaterial);
            if (_ultimatePreviewTexture != null) Destroy(_ultimatePreviewTexture);
        }

        private void UpdateUltimatePreviewVisual()
        {
            var ult = WaterUltimateController.Instance;
            if (!_isAimingUltimate || ult == null || !ult.IsReady)
            {
                if (_ultimatePreviewIndicator != null && _ultimatePreviewIndicator.activeSelf)
                    _ultimatePreviewIndicator.SetActive(false);
                return;
            }

            if (_ultimatePreviewIndicator == null) CreateUltimatePreviewIndicator();
            if (_ultimatePreviewIndicator == null) return;

            ult.ComputeClampedImpactCoord(_aimWorldPoint, _isHoveringGrid, out Vector3 impactWorld, out int radiusCells);
            float diameter = (radiusCells * 2 + 1) * cellSize;
            float pulse = 1.0f + 0.02f * Mathf.Sin(Time.unscaledTime * 7f);

            _ultimatePreviewIndicator.SetActive(true);
            _ultimatePreviewIndicator.transform.position = new Vector3(impactWorld.x, 0.09f, impactWorld.z);
            _ultimatePreviewIndicator.transform.localScale = new Vector3(diameter * pulse, diameter * pulse, 1f);
        }

        private void CreateUltimatePreviewIndicator()
        {
            if (_ultimatePreviewIndicator != null) return;

            _ultimatePreviewIndicator = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _ultimatePreviewIndicator.name = "BomAir_AOE_Preview";
            _ultimatePreviewIndicator.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var col = _ultimatePreviewIndicator.GetComponent<Collider>();
            if (col != null) Destroy(col);

            _ultimatePreviewTexture = GenerateUltimatePreviewTexture(128);
            var rend = _ultimatePreviewIndicator.GetComponent<Renderer>();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _ultimatePreviewMaterial = new Material(shader) { name = "Runtime_BomAirAOEPreview" };
            _ultimatePreviewMaterial.mainTexture = _ultimatePreviewTexture;
            if (_ultimatePreviewMaterial.HasProperty("_BaseMap")) _ultimatePreviewMaterial.SetTexture("_BaseMap", _ultimatePreviewTexture);

            Color previewCol = new Color(0.28f, 0.90f, 1.0f, 0.92f);
            _ultimatePreviewMaterial.color = previewCol;
            if (_ultimatePreviewMaterial.HasProperty("_BaseColor")) _ultimatePreviewMaterial.SetColor("_BaseColor", previewCol);

            _ultimatePreviewMaterial.SetFloat("_Surface", 1f);
            _ultimatePreviewMaterial.SetFloat("_Blend", 0f);
            _ultimatePreviewMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _ultimatePreviewMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _ultimatePreviewMaterial.SetInt("_ZWrite", 0);
            _ultimatePreviewMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _ultimatePreviewMaterial.renderQueue = 3006;
            rend.sharedMaterial = _ultimatePreviewMaterial;

            _ultimatePreviewIndicator.SetActive(false);
        }

        private static Texture2D GenerateUltimatePreviewTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            int border = 5;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool onBorder = x < border || x >= size - border || y < border || y >= size - border;
                    bool onCross = Mathf.Abs(x - size / 2) <= 1 && Mathf.Abs(y - size / 2) <= 14
                                   || Mathf.Abs(y - size / 2) <= 1 && Mathf.Abs(x - size / 2) <= 14;
                    if (onBorder || onCross)
                    {
                        pixels[y * size + x] = Color.white;
                    }
                    else
                    {
                        pixels[y * size + x] = new Color(0.55f, 0.95f, 1.0f, 0.16f);
                    }
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private void CreateHighlightIndicator()
        {
            if (highlightIndicator != null) return;

            highlightIndicator = GameObject.CreatePrimitive(PrimitiveType.Quad);
            highlightIndicator.name = "Tile_Highlight_Indicator";
            highlightIndicator.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            highlightIndicator.transform.localScale = Vector3.one * (cellSize * 0.95f);

            var col = highlightIndicator.GetComponent<Collider>();
            if (col != null) Destroy(col);

            _bracketTexture = GenerateTacticalBracketsTexture(128);

            var rend = highlightIndicator.GetComponent<Renderer>();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _highlightMaterial = new Material(shader) { name = "Runtime_TacticalCursorBrackets" };
            _highlightMaterial.mainTexture = _bracketTexture;
            if (_highlightMaterial.HasProperty("_BaseMap")) _highlightMaterial.SetTexture("_BaseMap", _bracketTexture);

            Color initCol = new Color(0.30f, 0.92f, 1.0f, 0.88f);
            _highlightMaterial.color = initCol;
            if (_highlightMaterial.HasProperty("_BaseColor")) _highlightMaterial.SetColor("_BaseColor", initCol);

            _highlightMaterial.SetFloat("_Surface", 1f);
            _highlightMaterial.SetFloat("_Blend", 0f);
            _highlightMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _highlightMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _highlightMaterial.SetInt("_ZWrite", 0);
            _highlightMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _highlightMaterial.renderQueue = 3005;
            rend.sharedMaterial = _highlightMaterial;

            highlightIndicator.SetActive(false);
        }

        private static Texture2D GenerateTacticalBracketsTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];

            int margin = 6;
            int thick = 7;
            int arm = 30;

            for (int y = 0; y < size; y++)
            {
                int dy = Mathf.Min(y, size - 1 - y);
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Min(x, size - 1 - x);

                    bool inOuterBounds = (dx >= margin && dy >= margin);
                    bool onHorizArm = inOuterBounds && (dy < margin + thick) && (dx < margin + arm);
                    bool onVertArm = inOuterBounds && (dx < margin + thick) && (dy < margin + arm);

                    if (onHorizArm || onVertArm)
                    {
                        // Subtle dark outline border on the outermost 1px for contrast over bright water/sand
                        bool isEdgeOutline = (dx == margin || dy == margin);
                        pixels[y * size + x] = isEdgeOutline
                            ? new Color(0.15f, 0.20f, 0.24f, 0.75f)
                            : Color.white;
                    }
                    else
                    {
                        pixels[y * size + x] = Color.clear;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        [Header("Debug UI")]
        [SerializeField] private bool showDebugGui = false;

        private void OnGUI()
        {
            if (!showDebugGui) return;

            float w = 340f;
            float h = 135f;
            Rect panelRect = new Rect(20, Screen.height - h - 20, w, h);

            GUI.Box(panelRect, "");

            GUILayout.BeginArea(new Rect(panelRect.x + 12, panelRect.y + 8, w - 24, h - 16));

            // 1. Tool Aktif
            string toolName = toolController != null ? toolController.CurrentTool switch
            {
                ToolController.ToolType.Water => "<color=#4deeea><b>[2] Siram Air 💧</b></color>",
                ToolController.ToolType.Trench => "<color=#ffaa4d><b>[3] Gali Parit ⛏️</b></color>",
                _ => "<color=#ffd700><b>[1] Tusuk Panas 🔍</b></color>"
            } : "-";

            GUIStyle titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true };
            GUILayout.Label(toolName, titleStyle);

            // 2. Bar Kapasitas Air
            float water = waterTank != null ? waterTank.CurrentWater : 0f;
            float maxWater = waterTank != null ? waterTank.MaxWater : 150f;
            bool isRefilling = waterTank != null && waterTank.IsNearCanal;

            string refillText = isRefilling ? " <color=#00ffff><b>(MENGISI DARI KANAL...)</b></color>" : "";
            GUIStyle subStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true };
            GUILayout.Label($"Air Tangki: <b>{Mathf.CeilToInt(water)} / {Mathf.CeilToInt(maxWater)}</b>{refillText}", subStyle);

            // 3. Sisa Parit & Petunjuk
            int trenches = toolController != null ? toolController.RemainingTrenches : 0;
            GUILayout.Label($"Sisa Kuota Parit: <b>{trenches}</b> | Jangkauan: <b>3 Sel</b>", subStyle);

            // 4. Petunjuk Tombol
            GUIStyle hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Italic };
            GUILayout.Label("Pilih: [1] Tusuk  [2] Siram  [3] Parit | Tahan Klik Kiri untuk Siram", hintStyle);

            GUILayout.EndArea();

            // Progress bar jika sedang menusuk/menggali
            if (toolController != null && toolController.IsActionInProgress)
            {
                float barW = 260f;
                float barH = 28f;
                Rect barRect = new Rect((Screen.width - barW) / 2f, Screen.height / 2f + 80f, barW, barH);
                GUI.Box(barRect, $"Melakukan Aksi... {Mathf.RoundToInt(toolController.ActionProgress * 100)}%");
            }
        }
    }
}
