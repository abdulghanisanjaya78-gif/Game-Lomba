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
        [SerializeField] private float cellSize = 2.0f;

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
            }
#else
            float horizontal = Input.GetAxisRaw("Horizontal");
            float vertical = Input.GetAxisRaw("Vertical");
            inputDir = new Vector3(horizontal, 0f, vertical).normalized;
#endif

            if (inputDir.magnitude > 0.1f)
            {
                // Jika pemain bergerak saat sedang melakukan aksi tusuk/gali, batalkan aksi (GDD 7.3)
                if (toolController != null && toolController.IsActionInProgress)
                {
                    toolController.CancelAction();
                }

                if (_animator != null)
                {
                    _animator.SetBool("IsMoving", true);
                    _animator.SetFloat("Speed", inputDir.magnitude);
                }

                transform.forward = Vector3.Slerp(transform.forward, inputDir, Time.deltaTime * 12f);
                _characterController.Move(inputDir * (moveSpeed * Time.deltaTime));
            }
            else
            {
                if (_animator != null)
                {
                    _animator.SetBool("IsMoving", false);
                    _animator.SetFloat("Speed", 0f);
                }
            }
        }

        private void HandleToolSelectionInput()
        {
            if (toolController == null) return;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) toolController.SelectTool(ToolController.ToolType.Probe);
                if (kb.digit2Key.wasPressedThisFrame) toolController.SelectTool(ToolController.ToolType.Water);
                if (kb.digit3Key.wasPressedThisFrame) toolController.SelectTool(ToolController.ToolType.Trench);
            }
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.1f) toolController.CycleTool(-1);
                else if (scroll < -0.1f) toolController.CycleTool(1);
            }
#else
            if (Input.GetKeyDown(KeyCode.Alpha1)) toolController.SelectTool(ToolController.ToolType.Probe);
            if (Input.GetKeyDown(KeyCode.Alpha2)) toolController.SelectTool(ToolController.ToolType.Water);
            if (Input.GetKeyDown(KeyCode.Alpha3)) toolController.SelectTool(ToolController.ToolType.Trench);

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (scroll > 0.05f) toolController.CycleTool(-1);
            else if (scroll < -0.05f) toolController.CycleTool(1);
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
            bool clickPressed = false;

#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                clickPressed = Mouse.current.leftButton.wasPressedThisFrame;
            }
#else
            clickPressed = Input.GetMouseButtonDown(0);
#endif

            if (clickPressed && _isHoveringGrid && toolController != null && simulator != null)
            {
                toolController.TryUseTool(_hoveredCoord, simulator.Grid, transform.position, cellSize);
            }
        }

        private void CheckCanalAdjacency()
        {
            if (waterTank == null || simulator == null || simulator.Grid == null) return;

            GridCoord pCoord = CurrentGridCoord;
            bool nearCanal = false;

            if (simulator.Grid.IsValidCoord(pCoord) && simulator.Grid.GetCellType(pCoord) == CellType.Canal)
            {
                nearCanal = true;
            }
            else
            {
                for (int i = 0; i < GridCoord.Cardinals.Length; i++)
                {
                    GridCoord check = pCoord + GridCoord.Cardinals[i];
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
            var mat = new Material(shader);
            mat.color = new Color(1f, 1f, 0.4f, 0.45f); // Kuning semi transparan
            mat.SetFloat("_Surface", 1);
            rend.sharedMaterial = mat;

            highlightIndicator.SetActive(false);
        }
    }
}
