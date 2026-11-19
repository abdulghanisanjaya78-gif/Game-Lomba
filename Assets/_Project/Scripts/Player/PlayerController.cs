using UnityEngine;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Fire;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ApiDiBawahTanah.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement (GDD 7.3)")]
        [SerializeField] private float moveSpeed = 4.0f; // 4 m per detik
        [SerializeField] private float sprintSpeed = 7.0f; // 7 m per detik (Sprint Lari)
        [SerializeField] private float cellSize = 2.0f;

        [Header("Sprint & Stamina")]
        [SerializeField] private float maxStamina = 100f;
        [SerializeField] private float staminaDrainRate = 25f; // Habis dalam 4 detik sprint kontinu
        [SerializeField] private float staminaRegenRate = 20f; // Pulih penuh dalam 5 detik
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
        private Material _highlightMaterial;
        private float _footstepTimer = 0.35f;
        private float _verticalVelocity = -3.0f;

        private float _currentStamina = 100f;
        private float _regenTimer = 0f;
        private bool _isSprinting = false;
        private bool _isExhausted = false;

        public float CurrentStamina => _currentStamina;
        public float MaxStamina => maxStamina;
        public bool IsSprinting => _isSprinting;
        public bool IsExhausted => _isExhausted;

        public GridCoord CurrentGridCoord => new GridCoord(
            Mathf.RoundToInt(transform.position.x / cellSize),
            Mathf.RoundToInt(transform.position.z / cellSize)
        );

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _animator = GetComponentInChildren<Animator>();
            _mainCamera = Camera.main;

            if (toolController == null) toolController = GetComponent<ToolController>();
            if (waterTank == null) waterTank = GetComponent<WaterTank>();
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
        }

        private void Start()
        {
            CreateHighlightIndicator();
            Core.GameEvents.TriggerStaminaChanged(_currentStamina, maxStamina, _isExhausted);
        }

        private void Update()
        {
            HandleMovement();
            HandleToolSelectionInput();
            HandleMouseHoverAndAim();
            HandleToolActionInput();
            CheckCanalAdjacency();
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

            // Evaluasi status lelah (bisa lari lagi jika stamina sudah pulih di atas ambang batas)
            if (_isExhausted && _currentStamina >= minStaminaToSprint)
            {
                _isExhausted = false;
            }

            // Logika Sprint & Konsumsi Stamina
            if (sprintInput && isMoving && !_isExhausted && _currentStamina > 0f)
            {
                _isSprinting = true;
                _currentStamina = Mathf.Max(0f, _currentStamina - staminaDrainRate * Time.deltaTime);
                _regenTimer = 0f;

                if (_currentStamina <= 0f)
                {
                    _currentStamina = 0f;
                    _isSprinting = false;
                    _isExhausted = true;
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

            // Kirim notifikasi event stamina ke UI
            Core.GameEvents.TriggerStaminaChanged(_currentStamina, maxStamina, _isExhausted);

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

                transform.forward = Vector3.Slerp(transform.forward, inputDir, Time.deltaTime * 14f);
                float activeSpeed = _isSprinting ? sprintSpeed : moveSpeed;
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
                if (kb.digit3Key.wasPressedThisFrame && toolController != null) toolController.SelectTool(ToolController.ToolType.Probe);

                // GDD 3: Tombol F memanggil Anjing Pelacak
                if (kb.fKey.wasPressedThisFrame)
                {
                    Companion.DogCompanion.Instance?.CallDog();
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
                if (Input.GetKeyDown(KeyCode.Alpha3)) toolController.SelectTool(ToolController.ToolType.Probe);
            }

            // GDD 3: Tombol F memanggil Anjing Pelacak
            if (Input.GetKeyDown(KeyCode.F))
            {
                Companion.DogCompanion.Instance?.CallDog();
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

            Ray ray = _mainCamera.ScreenPointToRay(mousePos);
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);

            if (groundPlane.Raycast(ray, out float enter))
            {
                Vector3 hitPoint = ray.GetPoint(enter);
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
                        highlightIndicator.transform.position = new Vector3(_hoveredCoord.x * cellSize, 0.08f, _hoveredCoord.z * cellSize);

                        int toolRange = (simulator != null && simulator.Tuning != null) ? simulator.Tuning.toolRange : 3;
                        bool inRange = CurrentGridCoord.DistanceTo(_hoveredCoord) <= toolRange;

                        Color cursorCol;
                        if (!inRange)
                        {
                            cursorCol = new Color(0.85f, 0.2f, 0.2f, 0.35f); // Merah jika di luar jangkauan
                        }
                        else if (toolController != null && toolController.CurrentTool == ToolController.ToolType.Water)
                        {
                            cursorCol = new Color(0.20f, 0.85f, 1.0f, 0.65f); // Biru terang untuk Siram
                        }
                        else if (toolController != null && toolController.CurrentTool == ToolController.ToolType.Trench)
                        {
                            cursorCol = new Color(0.85f, 0.45f, 0.2f, 0.65f); // Oranye coklat untuk Parit
                        }
                        else
                        {
                            cursorCol = new Color(1.0f, 0.85f, 0.2f, 0.65f); // Kuning emas untuk Tusuk
                        }

                        if (_highlightMaterial != null)
                        {
                            _highlightMaterial.color = cursorCol;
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

            if (toolController == null || simulator == null) return;

            // Untuk Siram (Water), pemain bisa tahan klik untuk terus menyiram sesuai cooldown!
            // Untuk Probe & Trench, dipicu saat pertama kali ditekan (clickDown)
            bool shouldTrigger = (toolController.CurrentTool == ToolController.ToolType.Water) ? clickHeld : clickDown;

            if (shouldTrigger && _isHoveringGrid)
            {
                // Arahkan badan pemain ke arah petak sasaran
                Vector3 targetWorld = new Vector3(_hoveredCoord.x * cellSize, transform.position.y, _hoveredCoord.z * cellSize);
                Vector3 lookDir = (targetWorld - transform.position).normalized;
                if (lookDir.sqrMagnitude > 0.01f)
                {
                    transform.forward = lookDir;
                }

                toolController.TryUseTool(_hoveredCoord, simulator.Grid, transform.position, cellSize);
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

        private void CreateHighlightIndicator()
        {
            if (highlightIndicator != null) return;

            highlightIndicator = GameObject.CreatePrimitive(PrimitiveType.Quad);
            highlightIndicator.name = "Tile_Highlight_Indicator";
            highlightIndicator.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            highlightIndicator.transform.localScale = Vector3.one * (cellSize * 0.95f);

            var col = highlightIndicator.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var rend = highlightIndicator.GetComponent<Renderer>();
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            _highlightMaterial = new Material(shader);
            _highlightMaterial.color = new Color(0.20f, 0.85f, 1.0f, 0.65f);
            _highlightMaterial.SetFloat("_Surface", 1);
            rend.sharedMaterial = _highlightMaterial;

            highlightIndicator.SetActive(false);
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
            float maxWater = waterTank != null ? waterTank.MaxWater : 100f;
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
