using System.Collections;
using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.Wildlife
{
    public enum WildlifeState
    {
        Idle,
        Eating,
        Wander,
        Alert,
        Flee,
        Dead
    }

    [RequireComponent(typeof(Animator))]
    public class WildlifeAgent : MonoBehaviour
    {
        [Header("Species Identity")]
        [SerializeField] private string speciesName = "Rusa";

        [Header("Movement Settings")]
        [SerializeField] private float walkSpeed = 1.3f;
        [SerializeField] private float fleeSpeed = 4.2f;
        [SerializeField] private float rotationSpeed = 9.0f;

        [Header("Heat Sensing (GDD 7.5 Organic Clue)")]
        [Tooltip("Radius sensor panas dalam satuan cell grid")]
        [SerializeField] private int heatSenseRadius = 4; // 4 cells = 8 meters
        [Tooltip("Ambang batas panas bawah tanah untuk membuat satwa gelisah (GDD 7.4/7.5: heat >= 0.20)")]
        [Range(0.05f, 0.5f)]
        [SerializeField] private float heatAgitationThreshold = 0.20f;
        [Tooltip("Suhu kritis permukaan yang membakar/mematikan satwa")]
        [Range(0.5f, 1.0f)]
        [SerializeField] private float criticalHeatThreshold = 0.70f;
        [SerializeField] private float senseInterval = 0.35f;

        [Header("Sanctuary Habitat Boundaries (World Coords)")]
        [SerializeField] private Vector2 sanctuaryMin = new Vector2(18f, 28f);
        [SerializeField] private Vector2 sanctuaryMax = new Vector2(46f, 46f);

        [Header("Behaviors & Timing")]
        [SerializeField] private float minIdleDuration = 1.5f;
        [SerializeField] private float maxIdleDuration = 3.5f;
        [SerializeField] private float minEatingDuration = 2.0f;
        [SerializeField] private float maxEatingDuration = 4.5f;
        [SerializeField] private float wanderMinDist = 4.0f;
        [SerializeField] private float wanderMaxDist = 9.0f;
        [SerializeField] private float alertDuration = 0.75f;
        [SerializeField] private float fleeCalmDuration = 3.5f;

        // Current state
        private WildlifeState _state = WildlifeState.Idle;
        public WildlifeState CurrentState => _state;
        public string SpeciesName => speciesName;
        public bool IsAlive => _state != WildlifeState.Dead;
        public bool IsAgitated => _state == WildlifeState.Alert || _state == WildlifeState.Flee;

        // Components & references
        private Animator _animator;
        private FireGrid _grid;
        private float _cellSize = 2.0f;

        // Timers & navigation
        private float _stateTimer = 0f;
        private float _senseTimer = 0f;
        private float _fleeCalmTimer = 0f;
        private Vector3 _destination;
        private Vector3 _threatDirection = Vector3.zero;
        private float _currentSpeed = 0f;

        // Alert visual indicator
        [SerializeField] private Material alertBadgeMaterial;
        private GameObject _alertIndicator;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private Camera _mainCam;

        // Animator hash caching
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int IsAlertHash = Animator.StringToHash("IsAlert");
        private static readonly int IsEatingHash = Animator.StringToHash("IsEating");
        private static readonly int IsDeadHash = Animator.StringToHash("IsDead");

        private void Awake()
        {
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            _mainCam = Camera.main;
            _animator = GetComponent<Animator>();
            _destination = transform.position;
            CreateAlertIndicator();
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += HandleLevelStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= HandleLevelStarted;
        }

        private void HandleLevelStarted()
        {
            _grid = GameManager.Instance != null ? GameManager.Instance.Grid : null;
            _threatDirection = Vector3.zero;
            transform.position = _spawnPosition;
            transform.rotation = _spawnRotation;
            _destination = _spawnPosition;
            _senseTimer = Random.Range(0f, senseInterval);
            EnterState(WildlifeState.Idle);
            if (_animator != null && gameObject.activeInHierarchy)
            {
                _animator.Play("Idle", 0, 0f);
            }
            _stateTimer = Random.Range(1.0f, 3.5f);
        }

        private void Start()
        {
            // Pick random initial idle duration so multiple animals aren't in sync
            EnterState(WildlifeState.Idle);
            if (_animator != null && gameObject.activeInHierarchy)
            {
                _animator.Play("Idle", 0, 0f);
            }
            _stateTimer = Random.Range(1.0f, 3.5f);
            _senseTimer = Random.Range(0f, senseInterval);
        }

        private void Update()
        {
            if (_state == WildlifeState.Dead) return;

            // Ensure grid reference is acquired from GameManager
            if (_grid == null && GameManager.Instance != null)
            {
                _grid = GameManager.Instance.Grid;
            }

            // 1. Check critical kill zone (Surface Fire / Extreme heat at current spot)
            CheckCriticalHeat();
            if (_state == WildlifeState.Dead) return;

            // 2. Periodic heat sensing
            _senseTimer -= Time.deltaTime;
            if (_senseTimer <= 0f)
            {
                _senseTimer = senseInterval;
                SenseNearbyHeat();
            }

            // 3. State update
            UpdateCurrentState(Time.deltaTime);

            // 4. Update Alert Indicator billboard orientation
            UpdateAlertIndicator();
        }

        private void CheckCriticalHeat()
        {
            if (_grid == null) return;

            int gx = Mathf.RoundToInt(transform.position.x / _cellSize);
            int gz = Mathf.RoundToInt(transform.position.z / _cellSize);

            if (_grid.IsValidCoord(gx, gz))
            {
                float currentHeat = _grid.GetHeat(gx, gz);
                if (currentHeat >= criticalHeatThreshold)
                {
                    Die();
                }
            }
        }

        private void SenseNearbyHeat()
        {
            if (_grid == null) return;

            int animalGx = Mathf.RoundToInt(transform.position.x / _cellSize);
            int animalGz = Mathf.RoundToInt(transform.position.z / _cellSize);

            Vector3 threatSum = Vector3.zero;
            float maxDetectedHeat = 0f;

            // Scan cells in heatSenseRadius
            for (int dx = -heatSenseRadius; dx <= heatSenseRadius; dx++)
            {
                for (int dz = -heatSenseRadius; dz <= heatSenseRadius; dz++)
                {
                    int x = animalGx + dx;
                    int z = animalGz + dz;

                    if (!_grid.IsValidCoord(x, z)) continue;

                    float heat = _grid.GetHeat(x, z);
                    if (heat >= heatAgitationThreshold)
                    {
                        Vector3 cellCenter = new Vector3(x * _cellSize, transform.position.y, z * _cellSize);
                        Vector3 diff = transform.position - cellCenter;
                        diff.y = 0;

                        float dist = Mathf.Max(diff.magnitude, 0.5f);
                        // Escape vector points away from the heat source, weighted by heat intensity and inverse distance
                        threatSum += diff.normalized * ((heat - heatAgitationThreshold + 0.1f) / dist);

                        if (heat > maxDetectedHeat)
                        {
                            maxDetectedHeat = heat;
                        }
                    }
                }
            }

            // If smoldering underground heat is detected nearby
            if (threatSum.sqrMagnitude > 0.001f)
            {
                _threatDirection = threatSum.normalized;
                _fleeCalmTimer = fleeCalmDuration;

                if (_state != WildlifeState.Alert && _state != WildlifeState.Flee)
                {
                    BecomeAgitated(_threatDirection, maxDetectedHeat);
                }
            }
            else
            {
                // No heat detected currently
                if (_state == WildlifeState.Flee)
                {
                    _fleeCalmTimer -= senseInterval;
                    if (_fleeCalmTimer <= 0f)
                    {
                        // Safe and calm again
                        EnterState(WildlifeState.Idle);
                    }
                }
            }
        }

        private void BecomeAgitated(Vector3 fleeDir, float heat)
        {
            _threatDirection = fleeDir;
            EnterState(WildlifeState.Alert);

            // Dispatch GameEvents (Organic Early Warning for player)
            GameEvents.TriggerWildlifeAgitated(this, $"{speciesName} gelisah mencium bau gambut panas!");
        }

        private void EnterState(WildlifeState newState)
        {
            _state = newState;

            switch (newState)
            {
                case WildlifeState.Idle:
                    _stateTimer = Random.Range(minIdleDuration, maxIdleDuration);
                    _currentSpeed = 0f;
                    SetAnimatorParameters(0f, false, false, false);
                    SetAlertVisual(false);
                    break;

                case WildlifeState.Eating:
                    _stateTimer = Random.Range(minEatingDuration, maxEatingDuration);
                    _currentSpeed = 0f;
                    SetAnimatorParameters(0f, false, true, false);
                    SetAlertVisual(false);
                    break;

                case WildlifeState.Wander:
                    _destination = PickRandomWanderPoint();
                    _stateTimer = 8.0f; // Timeout if destination unreachable
                    SetAnimatorParameters(walkSpeed, false, false, false);
                    SetAlertVisual(false);
                    break;

                case WildlifeState.Alert:
                    _stateTimer = alertDuration;
                    _currentSpeed = 0f;
                    SetAnimatorParameters(0f, true, false, false);
                    SetAlertVisual(true);
                    break;

                case WildlifeState.Flee:
                    _destination = PickFleePoint(_threatDirection);
                    _fleeCalmTimer = fleeCalmDuration;
                    SetAnimatorParameters(fleeSpeed, false, false, false);
                    SetAlertVisual(true);
                    GameEvents.TriggerWildlifeFleeing(this);
                    break;

                case WildlifeState.Dead:
                    _currentSpeed = 0f;
                    SetAnimatorParameters(0f, false, false, true);
                    SetAlertVisual(false);
                    break;
            }
        }

        private void UpdateCurrentState(float dt)
        {
            switch (_state)
            {
                case WildlifeState.Idle:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        // Decide next calm action: 20% eating, 80% wander
                        if (Random.value < 0.2f)
                            EnterState(WildlifeState.Eating);
                        else
                            EnterState(WildlifeState.Wander);
                    }
                    break;

                case WildlifeState.Eating:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        EnterState(WildlifeState.Idle);
                    }
                    break;

                case WildlifeState.Wander:
                    MoveTowardsDestination(walkSpeed, dt);
                    _stateTimer -= dt;
                    if (Vector3.Distance(transform.position, _destination) < 0.35f || _stateTimer <= 0f)
                    {
                        EnterState(WildlifeState.Idle);
                    }
                    break;

                case WildlifeState.Alert:
                    // Orient quickly towards escape direction during alert pause
                    if (_threatDirection.sqrMagnitude > 0.01f)
                    {
                        Quaternion alertRot = Quaternion.LookRotation(_threatDirection, Vector3.up);
                        transform.rotation = Quaternion.Slerp(transform.rotation, alertRot, rotationSpeed * dt);
                    }

                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        EnterState(WildlifeState.Flee);
                    }
                    break;

                case WildlifeState.Flee:
                    MoveTowardsDestination(fleeSpeed, dt);
                    if (Vector3.Distance(transform.position, _destination) < 0.5f)
                    {
                        // Continue fleeing if threat direction still exists
                        _destination = PickFleePoint(_threatDirection);
                    }
                    break;
            }
        }

        private void MoveTowardsDestination(float targetSpeed, float dt)
        {
            Vector3 diff = _destination - transform.position;
            diff.y = 0;

            if (diff.sqrMagnitude < 0.01f) return;

            Vector3 moveDir = diff.normalized;
            Quaternion targetRotation = Quaternion.LookRotation(moveDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * dt);

            _currentSpeed = Mathf.Lerp(_currentSpeed, targetSpeed, 6f * dt);
            Vector3 nextPos = transform.position + transform.forward * (_currentSpeed * dt);

            // Clamp position within sanctuary limits
            nextPos.x = Mathf.Clamp(nextPos.x, sanctuaryMin.x + 0.5f, sanctuaryMax.x - 0.5f);
            nextPos.z = Mathf.Clamp(nextPos.z, sanctuaryMin.y + 0.5f, sanctuaryMax.y - 0.5f);
            nextPos.y = 0.05f; // Ground level

            transform.position = nextPos;

            if (_animator != null)
            {
                _animator.SetFloat(SpeedHash, _currentSpeed);
            }
        }

        private Vector3 PickRandomWanderPoint()
        {
            for (int i = 0; i < 10; i++)
            {
                float dist = Random.Range(wanderMinDist, wanderMaxDist);
                float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                Vector3 candidate = transform.position + offset;

                // Check bounds
                if (candidate.x >= sanctuaryMin.x + 1f && candidate.x <= sanctuaryMax.x - 1f &&
                    candidate.z >= sanctuaryMin.y + 1f && candidate.z <= sanctuaryMax.y - 1f)
                {
                    // Check heat at candidate point: do not wander into hot peat!
                    if (_grid != null)
                    {
                        int gx = Mathf.FloorToInt(candidate.x / _cellSize);
                        int gz = Mathf.FloorToInt(candidate.z / _cellSize);
                        if (_grid.IsValidCoord(gx, gz) && _grid.GetHeat(gx, gz) > 0.15f)
                        {
                            continue; // Hot cell, skip!
                        }
                    }

                    candidate.y = 0.05f;
                    return candidate;
                }
            }

            // Fallback: stay near current position
            return transform.position;
        }

        private Vector3 PickFleePoint(Vector3 fleeDir)
        {
            if (fleeDir.sqrMagnitude < 0.01f)
            {
                fleeDir = (transform.position - new Vector3(24f, 0f, 24f)).normalized;
            }

            // Flee 6-10 meters in escape direction
            float fleeDist = Random.Range(6.0f, 9.5f);
            Vector3 target = transform.position + fleeDir * fleeDist;

            // Bounce off sanctuary bounds if reaching edge
            if (target.x < sanctuaryMin.x + 1f || target.x > sanctuaryMax.x - 1f ||
                target.z < sanctuaryMin.y + 1f || target.z > sanctuaryMax.y - 1f)
            {
                // Reflect or find safest corner
                target.x = Mathf.Clamp(target.x, sanctuaryMin.x + 1.5f, sanctuaryMax.x - 1.5f);
                target.z = Mathf.Clamp(target.z, sanctuaryMin.y + 1.5f, sanctuaryMax.y - 1.5f);
            }

            // Jitter acak supaya satwa yang kabur ke arah sama tidak numpuk di satu titik (pojok)
            target.x += Random.Range(-2.0f, 2.0f);
            target.z += Random.Range(-2.0f, 2.0f);
            target.x = Mathf.Clamp(target.x, sanctuaryMin.x + 0.5f, sanctuaryMax.x - 0.5f);
            target.z = Mathf.Clamp(target.z, sanctuaryMin.y + 0.5f, sanctuaryMax.y - 0.5f);

            target.y = 0.05f;
            return target;
        }

        private void Die()
        {
            if (_state == WildlifeState.Dead) return;

            EnterState(WildlifeState.Dead);
            Debug.LogWarning($"<color=red>[Wildlife] {speciesName} ({gameObject.name}) gugur akibat panas api gambut!</color>");
            GameEvents.TriggerWildlifeLost(this);
        }

        public void ForceKillForDefeatEnding()
        {
            if (!gameObject.activeInHierarchy) return;
            EnterState(WildlifeState.Dead);
            if (_animator != null)
            {
                _animator.CrossFadeInFixedTime("Death", 0.15f, 0, 0.2f);
            }
        }

        private void SetAnimatorParameters(float speed, bool isAlert, bool isEating, bool isDead)
        {
            if (_animator == null) return;
            _animator.SetFloat(SpeedHash, speed);
            _animator.SetBool(IsAlertHash, isAlert);
            _animator.SetBool(IsEatingHash, isEating);
            _animator.SetBool(IsDeadHash, isDead);
        }

        private void CreateAlertIndicator()
        {
            // Create billboard alert badge object above animal head
            _alertIndicator = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _alertIndicator.name = "Alert_Indicator";
            _alertIndicator.transform.SetParent(transform);

            var col = _alertIndicator.GetComponent<Collider>();
            if (col != null) Destroy(col);

            // Counteract parent scaling so indicator is crisp & consistent in world units
            float sx = Mathf.Abs(transform.localScale.x) > 0.001f ? 1f / Mathf.Abs(transform.localScale.x) : 1f;
            float sy = Mathf.Abs(transform.localScale.y) > 0.001f ? 1f / Mathf.Abs(transform.localScale.y) : 1f;
            float sz = Mathf.Abs(transform.localScale.z) > 0.001f ? 1f / Mathf.Abs(transform.localScale.z) : 1f;
            _alertIndicator.transform.localScale = new Vector3(sx * 0.9f, sy * 0.9f, sz * 0.9f);

            float worldHeight = (speciesName.Contains("Stag") || speciesName.Contains("Jantan")) ? 1.95f : 1.45f;
            _alertIndicator.transform.localPosition = new Vector3(0f, worldHeight * sy, 0f);

            var mr = _alertIndicator.GetComponent<MeshRenderer>();
            if (alertBadgeMaterial == null && RuntimeAssetRegistry.Instance != null)
                alertBadgeMaterial = RuntimeAssetRegistry.Instance.matAlertBadge;
#if UNITY_EDITOR
            if (alertBadgeMaterial == null)
                alertBadgeMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_AlertBadge.mat");
#endif
            if (alertBadgeMaterial != null) mr.sharedMaterial = alertBadgeMaterial;

            _alertIndicator.SetActive(false);
        }

        private void SetAlertVisual(bool active)
        {
            if (_alertIndicator != null)
            {
                _alertIndicator.SetActive(active);
            }
        }

        private void UpdateAlertIndicator()
        {
            if (_alertIndicator != null && _alertIndicator.activeSelf)
            {
                // Billboard face main camera (cached)
                if (_mainCam == null) _mainCam = Camera.main;
                if (_mainCam != null)
                {
                    _alertIndicator.transform.rotation = _mainCam.transform.rotation;
                }

                // Slight floating pulse when agitated
                float bob = Mathf.Sin(Time.time * 8f) * 0.08f;
                float sy = Mathf.Abs(transform.localScale.y) > 0.001f ? 1f / Mathf.Abs(transform.localScale.y) : 1f;
                float baseH = (speciesName.Contains("Stag") || speciesName.Contains("Jantan")) ? 1.85f : 1.45f;
                _alertIndicator.transform.localPosition = new Vector3(0f, (baseH + bob) * sy, 0f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, heatSenseRadius * _cellSize);

            Gizmos.color = Color.cyan;
            Vector3 center = new Vector3((sanctuaryMin.x + sanctuaryMax.x) * 0.5f, 0.1f, (sanctuaryMin.y + sanctuaryMax.y) * 0.5f);
            Vector3 size = new Vector3(sanctuaryMax.x - sanctuaryMin.x, 0.2f, sanctuaryMax.y - sanctuaryMin.y);
            Gizmos.DrawWireCube(center, size);
        }
    }
}
