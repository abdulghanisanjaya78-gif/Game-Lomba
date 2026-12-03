using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Audio;
using ApiDiBawahTanah.UI;
using ApiDiBawahTanah.Buffs;

namespace ApiDiBawahTanah.Companion
{
    public class DogCompanion : MonoBehaviour
    {
        public static DogCompanion Instance { get; private set; }

        public enum DogState
        {
            FollowingPlayer,
            MovingToTarget,
            BarkingAtTarget,
            ReturningToPlayer
        }

        [Header("References")]
        [SerializeField] private FireTuning tuning;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Animator dogAnimator;
        [SerializeField] private DogPathfinder pathfinder;
        [SerializeField] private DogAreaMarker areaMarker;

        [Header("VFX & Feedback")]
        [SerializeField] private ParticleSystem scratchDustPS;
        [SerializeField] private ParticleSystem barkShockwavePS;
        [SerializeField] private Material dirtMaterial;
        [SerializeField] private Material shockwaveMaterial;

        private Mesh _runtimeBarkWaveMesh;
        private Material _runtimeBarkWaveMat;
        private Texture2D _runtimeBarkWaveTex;

        public DogState CurrentState { get; private set; } = DogState.FollowingPlayer;
        public float CooldownRemaining => _cooldownTimer;
        public float CooldownMax => Mathf.Max(2f, StatBuffs.Mod(BuffStat.DogCooldown, tuning != null ? tuning.dogCallCooldown : 20.0f));
        public bool IsReady => _cooldownTimer <= 0f && CurrentState == DogState.FollowingPlayer;

        public void DevResetCooldown()
        {
            _cooldownTimer = 0f;
            GameEvents.TriggerDogCooldownChanged(0f, CooldownMax);
        }

        public void PlayCutsceneBarkWave()
        {
            TriggerBarkWavePulse();
        }

        private void TriggerBarkWavePulse()
        {
            if (barkShockwavePS == null) CreateBarkShockwaveEffect();
            if (barkShockwavePS == null) return;
            barkShockwavePS.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            barkShockwavePS.Play();
        }

        public void ResetFromCutscene(Vector3 worldPos, Quaternion worldRot)
        {
            transform.SetPositionAndRotation(worldPos, worldRot);
            CurrentState = DogState.FollowingPlayer;
            SetAnimatorSpeed(0f);
            if (dogAnimator != null)
            {
                dogAnimator.SetBool("IsBarking", false);
                dogAnimator.SetBool("IsAlert", false);
            }
        }

        private FireSimulator _simulator;
        private FireGrid _grid;
        private float _cellSize = 2.0f;
        private float _cooldownTimer = 0f;
        private float _barkTimer = 0f;
        private float _passiveScanTimer = 0f;

        private FireGrid CurrentGrid
        {
            get
            {
                if (_grid == null)
                {
                    if (_simulator == null) _simulator = Object.FindAnyObjectByType<FireSimulator>();
                    if (_simulator != null) _grid = _simulator.Grid;
                    if (_grid != null && pathfinder != null)
                    {
                        pathfinder.Initialize(_grid, _cellSize);
                    }
                }
                return _grid;
            }
        }

        // Path following
        private List<Vector3> _currentPath = null;
        private int _currentPathIndex = 0;
        private Vector3 _targetCellWorldPos;
        private GridCoord _targetGridCoord;

        // Cell highlight cooldown memory (GDD 10.6: bara yang belum disorot dalam 30 detik)
        private readonly Dictionary<GridCoord, float> _cellHighlightCooldowns = new Dictionary<GridCoord, float>();
        private readonly List<GridCoord> _tempCooldownKeys = new List<GridCoord>();
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;

            if (dogAnimator == null) dogAnimator = GetComponentInChildren<Animator>();
            if (pathfinder == null) pathfinder = GetComponent<DogPathfinder>();
            if (areaMarker == null) areaMarker = GetComponentInChildren<DogAreaMarker>();
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += HandleLevelStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= HandleLevelStarted;
        }

        private void OnDestroy()
        {
            if (_runtimeBarkWaveMesh != null) Destroy(_runtimeBarkWaveMesh);
            if (_runtimeBarkWaveMat != null) Destroy(_runtimeBarkWaveMat);
            if (_runtimeBarkWaveTex != null) Destroy(_runtimeBarkWaveTex);
        }

        private void HandleLevelStarted()
        {
            _grid = null;
            _cooldownTimer = 0f;
            _barkTimer = 0f;
            _passiveScanTimer = 0f;
            _currentPath = null;
            _currentPathIndex = 0;
            _cellHighlightCooldowns.Clear();
            CurrentState = DogState.FollowingPlayer;
            transform.position = _spawnPosition;
            transform.rotation = _spawnRotation;
            SetAnimatorSpeed(0f);
            if (dogAnimator != null)
            {
                dogAnimator.SetBool("IsBarking", false);
                dogAnimator.SetBool("IsAlert", false);
            }
            if (areaMarker != null)
            {
                areaMarker.Hide();
            }
            GameEvents.TriggerDogCooldownChanged(0f, CooldownMax);
        }

        private void Start()
        {
            _simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (playerTransform == null)
            {
                var pc = Object.FindAnyObjectByType<Player.PlayerController>();
                if (pc != null) playerTransform = pc.transform;
                else
                {
                    var playerObj = GameObject.FindWithTag("Player");
                    if (playerObj != null) playerTransform = playerObj.transform;
                }
            }

            if (_simulator != null)
            {
                _grid = _simulator.Grid;
                if (tuning == null) tuning = _simulator.Tuning;
            }

            if (tuning != null)
            {
                _cellSize = tuning.cellSize;
            }

            if (pathfinder != null && _grid != null)
            {
                pathfinder.Initialize(_grid, _cellSize);
            }

            CreateScratchDustEffect();
            CreateBarkShockwaveEffect();
            GameEvents.TriggerDogCooldownChanged(0f, CooldownMax);
        }

        private void CreateBarkShockwaveEffect()
        {
            if (barkShockwavePS != null) return;

            var waveObj = new GameObject("VFX_Dog_Bark_Wave");
            waveObj.transform.SetParent(transform, false);
            waveObj.transform.localPosition = new Vector3(0f, 0.70f, 0.62f);
            waveObj.transform.localRotation = Quaternion.identity;

            barkShockwavePS = waveObj.AddComponent<ParticleSystem>();
            barkShockwavePS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = barkShockwavePS.main;
            main.playOnAwake = false;
            main.duration = 0.25f;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 0.26f;
            main.startSpeed = 1.9f;
            main.startSize = 0.28f;
            main.startColor = new Color(1.0f, 0.96f, 0.84f, 0.85f);
            main.gravityModifier = 0f;

            var emission = barkShockwavePS.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1, 1, 2, 0.11f) });

            var shape = barkShockwavePS.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 0.5f;
            shape.radius = 0.01f;

            var sizeOverLifetime = barkShockwavePS.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 1.65f));

            var colorOverLifetime = barkShockwavePS.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(1f, 0.98f, 0.90f), 0f), new GradientColorKey(new Color(1f, 0.86f, 0.45f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.50f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLifetime.color = grad;

            EnsureBarkVisualAssets();

            var psRenderer = barkShockwavePS.GetComponent<ParticleSystemRenderer>();
            psRenderer.renderMode = ParticleSystemRenderMode.Mesh;
            psRenderer.alignment = ParticleSystemRenderSpace.Local;
            psRenderer.mesh = _runtimeBarkWaveMesh;
            psRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psRenderer.receiveShadows = false;
            if (_runtimeBarkWaveMat != null) psRenderer.sharedMaterial = _runtimeBarkWaveMat;
        }

        private void EnsureBarkVisualAssets()
        {
            if (_runtimeBarkWaveTex == null)
            {
                const int w = 16, h = 16;
                _runtimeBarkWaveTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                _runtimeBarkWaveTex.wrapMode = TextureWrapMode.Clamp;
                var pixels = new Color[w * h];
                for (int y = 0; y < h; y++)
                {
                    float v = (y + 0.5f) / h;
                    float edgeV = Mathf.Pow(Mathf.Sin(v * Mathf.PI), 0.8f); // Soft smooth ring thickness
                    for (int x = 0; x < w; x++)
                    {
                        float u = (x + 0.5f) / w;
                        float edgeU = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 0.35f);
                        pixels[y * w + x] = new Color(1f, 1f, 1f, edgeV * edgeU);
                    }
                }
                _runtimeBarkWaveTex.SetPixels(pixels);
                _runtimeBarkWaveTex.Apply(false, true);
            }

            if (_runtimeBarkWaveMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Unlit/Transparent");
                _runtimeBarkWaveMat = new Material(sh);
                _runtimeBarkWaveMat.name = "Mat_DogBark_Wave_Runtime";
                _runtimeBarkWaveMat.SetColor("_BaseColor", Color.white);
                _runtimeBarkWaveMat.SetColor("_Color", Color.white);
                _runtimeBarkWaveMat.SetTexture("_BaseMap", _runtimeBarkWaveTex);
                _runtimeBarkWaveMat.SetTexture("_MainTex", _runtimeBarkWaveTex);
                if (_runtimeBarkWaveMat.HasProperty("_Surface")) _runtimeBarkWaveMat.SetFloat("_Surface", 1f);
                if (_runtimeBarkWaveMat.HasProperty("_Blend")) _runtimeBarkWaveMat.SetFloat("_Blend", 0f); // Alpha blend
                if (_runtimeBarkWaveMat.HasProperty("_Cull")) _runtimeBarkWaveMat.SetFloat("_Cull", 0f); // Double-sided
                if (_runtimeBarkWaveMat.HasProperty("_SrcBlend")) _runtimeBarkWaveMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (_runtimeBarkWaveMat.HasProperty("_DstBlend")) _runtimeBarkWaveMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (_runtimeBarkWaveMat.HasProperty("_ZWrite")) _runtimeBarkWaveMat.SetInt("_ZWrite", 0);
                _runtimeBarkWaveMat.SetOverrideTag("RenderType", "Transparent");
                _runtimeBarkWaveMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _runtimeBarkWaveMat.renderQueue = 3000;
            }

            if (_runtimeBarkWaveMesh == null)
            {
                _runtimeBarkWaveMesh = BuildBarkCrescentMesh();
            }
        }

        private static Mesh BuildBarkCrescentMesh()
        {
            // Open hollow circular sonic ring in XY plane (snout stays completely visible through the center)
            // plus 3 subtle angled outer acoustic ticks around top-left/top/top-right.
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int ringSegs = 24;
            const float rInner = 0.42f;
            const float rOuter = 0.50f;
            for (int i = 0; i <= ringSegs; i++)
            {
                float t = (float)i / ringSegs;
                float a = t * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                verts.Add(new Vector3(ca * rInner, sa * rInner, 0f));
                verts.Add(new Vector3(ca * rOuter, sa * rOuter, 0.04f));
                uvs.Add(new Vector2(0.5f, 0f));
                uvs.Add(new Vector2(0.5f, 1f));
            }
            for (int i = 0; i < ringSegs; i++)
            {
                int b = i * 2;
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
            }

            // 3 sleek radiating sonic accent dashes above upper rim (not blocking snout)
            float[] dashAnglesDeg = { 48f, 90f, 132f };
            foreach (float deg in dashAnglesDeg)
            {
                float a = deg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Vector3 perp = new Vector3(-dir.y, dir.x, 0f) * 0.025f;
                Vector3 p0 = dir * 0.58f;
                Vector3 p1 = dir * 0.78f + new Vector3(0f, 0f, 0.04f);
                int b = verts.Count;
                verts.Add(p0 - perp); verts.Add(p0 + perp);
                verts.Add(p1 - perp * 0.6f); verts.Add(p1 + perp * 0.6f);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0f, 1f));
                uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(1f, 1f));
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
            }

            var mesh = new Mesh { name = "DogBarkSonicRingMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void CreateScratchDustEffect()
        {
            if (scratchDustPS != null) return;

            var dustObj = new GameObject("VFX_Dog_Scratch_Dust");
            dustObj.transform.SetParent(transform);
            dustObj.transform.localPosition = new Vector3(0f, 0.1f, 0.4f);

            scratchDustPS = dustObj.AddComponent<ParticleSystem>();
            var main = scratchDustPS.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            main.startColor = new Color(0.45f, 0.32f, 0.20f, 0.65f); // Brown dirt dust
            main.gravityModifier = 0.2f;

            var emission = scratchDustPS.emission;
            emission.enabled = false;

            var shape = scratchDustPS.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 25f;
            shape.radius = 0.2f;

            var renderer = scratchDustPS.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            if (dirtMaterial == null && RuntimeAssetRegistry.Instance != null)
                dirtMaterial = RuntimeAssetRegistry.Instance.matDirtParticle;
#if UNITY_EDITOR
            if (dirtMaterial == null)
                dirtMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_DirtParticle.mat");
#endif
            if (dirtMaterial != null) renderer.sharedMaterial = dirtMaterial;
        }

        private void Update()
        {
            if (Cutscenes.CutsceneState.IsActive) return;

            // Cooldown ticking
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
                if (_cooldownTimer < 0f) _cooldownTimer = 0f;
                GameEvents.TriggerDogCooldownChanged(_cooldownTimer, CooldownMax);
            }

            // Cell cooldown memory decay (zero GC alloc)
            if (_cellHighlightCooldowns.Count > 0)
            {
                _tempCooldownKeys.Clear();
                foreach (var k in _cellHighlightCooldowns.Keys) _tempCooldownKeys.Add(k);
                for (int i = 0; i < _tempCooldownKeys.Count; i++)
                {
                    GridCoord k = _tempCooldownKeys[i];
                    _cellHighlightCooldowns[k] -= Time.deltaTime;
                    if (_cellHighlightCooldowns[k] <= 0f)
                    {
                        _cellHighlightCooldowns.Remove(k);
                    }
                }
            }

            // State machine execution
            switch (CurrentState)
            {
                case DogState.FollowingPlayer:
                    UpdateFollowingPlayer();
                    UpdatePassiveSense();
                    break;

                case DogState.MovingToTarget:
                    UpdateMovingToTarget();
                    break;

                case DogState.BarkingAtTarget:
                    UpdateBarkingAtTarget();
                    break;

                case DogState.ReturningToPlayer:
                    UpdateReturningToPlayer();
                    break;
            }
        }

        #region Passive Following & Senses
        private void UpdateFollowingPlayer()
        {
            if (playerTransform == null) return;

            float followDist = tuning != null ? tuning.dogFollowDistance : 4.5f;
            float dogSpeed = tuning != null ? tuning.dogSpeed : 5.0f;

            Vector3 diff = playerTransform.position - transform.position;
            diff.y = 0f;
            float distance = diff.magnitude;

            if (distance > followDist)
            {
                Vector3 targetPos = playerTransform.position - diff.normalized * (followDist * 0.8f);
                targetPos.y = 0.05f;

                transform.position = Vector3.MoveTowards(transform.position, targetPos, dogSpeed * Time.deltaTime);
                if (diff.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(diff);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 10f);
                }

                // Animation Speed: 1.5 = Walk, 3.0 = Gallop
                float animSpeed = distance > followDist * 1.8f ? 3.0f : 1.5f;
                SetAnimatorSpeed(animSpeed);
            }
            else
            {
                SetAnimatorSpeed(0f);
            }
        }

        private void UpdatePassiveSense()
        {
            var grid = CurrentGrid;
            if (grid == null || playerTransform == null) return;

            _passiveScanTimer += Time.deltaTime;
            if (_passiveScanTimer < 1.0f) return;
            _passiveScanTimer = 0f;

            float senseRadius = StatBuffs.Mod(BuffStat.DogSenseRadius, tuning != null ? tuning.dogSenseRadius : 12.0f); // 6 cells
            int cellRadius = Mathf.RoundToInt(senseRadius / _cellSize);

            GridCoord pCoord = new GridCoord(
                Mathf.RoundToInt(playerTransform.position.x / _cellSize),
                Mathf.RoundToInt(playerTransform.position.z / _cellSize)
            );

            bool foundSmolderingNearby = false;
            Vector3 closestEmberDir = Vector3.zero;
            float closestDistSqr = float.MaxValue;

            for (int dx = -cellRadius; dx <= cellRadius; dx++)
            {
                for (int dz = -cellRadius; dz <= cellRadius; dz++)
                {
                    GridCoord c = new GridCoord(pCoord.x + dx, pCoord.z + dz);
                    if (!grid.IsValidCoord(c)) continue;

                    float heat = grid.GetHeat(c);
                    // Smoldering: 0.20 <= heat < 0.70
                    if (heat >= 0.20f && heat < 0.70f)
                    {
                        Vector3 cPos = new Vector3(c.x * _cellSize, 0f, c.z * _cellSize);
                        float dSqr = (cPos - transform.position).sqrMagnitude;
                        if (dSqr < closestDistSqr)
                        {
                            closestDistSqr = dSqr;
                            closestEmberDir = (cPos - transform.position).normalized;
                            foundSmolderingNearby = true;
                        }
                    }
                }
            }

            if (dogAnimator != null)
            {
                dogAnimator.SetBool("IsAlert", foundSmolderingNearby);
            }

            // Head subtly tilts/turns toward closest ember if standing still
            if (foundSmolderingNearby && CurrentState == DogState.FollowingPlayer)
            {
                Quaternion alertRot = Quaternion.LookRotation(closestEmberDir);
                transform.rotation = Quaternion.Slerp(transform.rotation, alertRot, Time.deltaTime * 3f);
            }
        }
        #endregion

        #region Active Call (Tombol F)
        public void CallDog()
        {
            if (_cooldownTimer > 0f)
            {
                GameEvents.TriggerActionFailed("Anjing masih beristirahat...");
                AudioManager.Instance?.PlayDogWhimper();
                return;
            }

            var grid = CurrentGrid;
            if (grid == null || playerTransform == null) return;

            // Search for smoldering cells (0.20 <= heat < 0.70)
            GridCoord pCoord = new GridCoord(
                Mathf.RoundToInt(playerTransform.position.x / _cellSize),
                Mathf.RoundToInt(playerTransform.position.z / _cellSize)
            );

            GridCoord bestCoord = new GridCoord(-1, -1);
            float bestDistance = float.MaxValue;

            // Pass 1: Smoldering cells NOT highlighted in last 30s
            for (int z = 0; z < grid.Height; z++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    GridCoord c = new GridCoord(x, z);
                    float heat = grid.GetHeat(c);
                    if (heat >= 0.20f && heat < 0.70f)
                    {
                        if (_cellHighlightCooldowns.ContainsKey(c)) continue;

                        float dist = Mathf.Abs(x - pCoord.x) + Mathf.Abs(z - pCoord.z);
                        if (dist < bestDistance)
                        {
                            bestDistance = dist;
                            bestCoord = c;
                        }
                    }
                }
            }

            // Pass 2: If all smoldering cells were recently highlighted, pick the closest anyway
            if (bestCoord.x < 0)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    for (int x = 0; x < grid.Width; x++)
                    {
                        GridCoord c = new GridCoord(x, z);
                        float heat = grid.GetHeat(c);
                        if (heat >= 0.20f && heat < 0.70f)
                        {
                            float dist = Mathf.Abs(x - pCoord.x) + Mathf.Abs(z - pCoord.z);
                            if (dist < bestDistance)
                            {
                                bestDistance = dist;
                                bestCoord = c;
                            }
                        }
                    }
                }
            }

            // Pass 3: If no hidden embers, guide player to nearest burning active fire
            if (bestCoord.x < 0)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    for (int x = 0; x < grid.Width; x++)
                    {
                        GridCoord c = new GridCoord(x, z);
                        float heat = grid.GetHeat(c);
                        if (heat >= 0.70f && heat < 1.0f)
                        {
                            float dist = Mathf.Abs(x - pCoord.x) + Mathf.Abs(z - pCoord.z);
                            if (dist < bestDistance)
                            {
                                bestDistance = dist;
                                bestCoord = c;
                            }
                        }
                    }
                }
            }

            // If absolutely NO smoldering cells exist on the map (GDD 10.6)
            if (bestCoord.x < 0)
            {
                Debug.Log("<color=yellow>[DogCompanion] Tidak ada bara tersembunyi terdeteksi di grid.</color>");
                GameEvents.TriggerActionFailed("Anjing tidak mengendus bara di sekitar...");
                AudioManager.Instance?.PlayDogWhimper();

                float emptyCd = Mathf.Max(2f, StatBuffs.Mod(BuffStat.DogCooldown, tuning != null ? tuning.dogEmptyCooldown : 10.0f));
                _cooldownTimer = emptyCd;
                GameEvents.TriggerDogCooldownChanged(_cooldownTimer, CooldownMax);
                return;
            }

            // Target found!
            _targetGridCoord = bestCoord;
            _targetCellWorldPos = new Vector3(bestCoord.x * _cellSize, 0.05f, bestCoord.z * _cellSize);


            // Calculate path
            GridCoord dogCoord = new GridCoord(
                Mathf.RoundToInt(transform.position.x / _cellSize),
                Mathf.RoundToInt(transform.position.z / _cellSize)
            );

            if (pathfinder != null)
            {
                _currentPath = pathfinder.FindPath(dogCoord, bestCoord);
            }

            if (_currentPath == null || _currentPath.Count == 0)
            {
                // Fallback direct path
                _currentPath = new List<Vector3> { _targetCellWorldPos };
            }

            _currentPathIndex = 0;
            CurrentState = DogState.MovingToTarget;
            GameEvents.TriggerActionFailed("Anjing mengendus jejak bara!");
            AudioManager.Instance?.PlayDogBark();
            GameEvents.TriggerDogCalled();

            // Cooldown dihitung sejak dipanggil (bukan sejak sampai), supaya F tidak bisa di-spam selagi anjing berlari
            float callCd = Mathf.Max(2f, StatBuffs.Mod(BuffStat.DogCooldown, tuning != null ? tuning.dogCallCooldown : 20.0f));
            _cooldownTimer = callCd;
            GameEvents.TriggerDogCooldownChanged(_cooldownTimer, CooldownMax);
        }

        private void UpdateMovingToTarget()
        {
            if (_currentPath == null || _currentPathIndex >= _currentPath.Count)
            {
                ArrivedAtTarget();
                return;
            }

            float dogSpeed = tuning != null ? tuning.dogSpeed : 5.0f;
            Vector3 targetWayPoint = _currentPath[_currentPathIndex];
            targetWayPoint.y = 0.05f;

            // Stop approximately 2 cells away from final target (GDD 10.6)
            float distToTargetCell = Vector3.Distance(transform.position, _targetCellWorldPos);
            if (distToTargetCell <= (_cellSize * 1.8f))
            {
                ArrivedAtTarget();
                return;
            }

            transform.position = Vector3.MoveTowards(transform.position, targetWayPoint, dogSpeed * Time.deltaTime);
            Vector3 moveDir = targetWayPoint - transform.position;
            moveDir.y = 0f;
            if (moveDir.sqrMagnitude > 0.01f)
            {
                Quaternion rot = Quaternion.LookRotation(moveDir);
                transform.rotation = Quaternion.Slerp(transform.rotation, rot, Time.deltaTime * 12f);
            }

            SetAnimatorSpeed(3.0f); // Gallop running

            if (Vector3.Distance(transform.position, targetWayPoint) < 0.4f)
            {
                _currentPathIndex++;
            }
        }

        private void ArrivedAtTarget()
        {
            CurrentState = DogState.BarkingAtTarget;
            _barkTimer = tuning != null ? tuning.dogBarkDuration : 3.5f;

            SetAnimatorSpeed(0f);
            if (dogAnimator != null)
            {
                dogAnimator.SetBool("IsBarking", true);
            }

            // Face the target ember cell
            Vector3 lookDir = _targetCellWorldPos - transform.position;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(lookDir);
            }

            // Audio & Scratch dust & Bark soundwave pulse
            AudioManager.Instance?.PlayDogBark();
            if (scratchDustPS != null)
            {
                scratchDustPS.Emit(16);
            }
            TriggerBarkWavePulse();

            // Spawn Area Sorot 5x5 sel with random jitter (GDD 10.6: jitter +- 1 sel)
            int jitterX = Random.Range(-1, 2);
            int jitterZ = Random.Range(-1, 2);
            Vector3 jitteredCenter = _targetCellWorldPos + new Vector3(jitterX * _cellSize, 0f, jitterZ * _cellSize);

            int areaRadius = tuning != null ? tuning.dogAreaRadius : 2; // 5x5 cells
            float highlightDur = tuning != null ? tuning.dogHighlightDuration : 10.0f;

            if (areaMarker != null)
            {
                areaMarker.ShowArea(jitteredCenter, areaRadius, highlightDur, _cellSize);
            }

            GameEvents.TriggerDogAreaMarked(_targetGridCoord, areaRadius, highlightDur);
            _cellHighlightCooldowns[_targetGridCoord] = 30.0f; // 30s cell memory cooldown, dihitung sejak area ditampilkan


        }

        private void UpdateBarkingAtTarget()
        {
            _barkTimer -= Time.deltaTime;

            // Occasional second bark during alert
            if (_barkTimer > 1.2f && _barkTimer < 1.3f)
            {
                AudioManager.Instance?.PlayDogBark();
                if (scratchDustPS != null) scratchDustPS.Emit(8);
                TriggerBarkWavePulse();
            }

            if (_barkTimer <= 0f)
            {
                if (dogAnimator != null)
                {
                    dogAnimator.SetBool("IsBarking", false);
                }
                CurrentState = DogState.ReturningToPlayer;
            }
        }

        private void UpdateReturningToPlayer()
        {
            if (playerTransform == null)
            {
                CurrentState = DogState.FollowingPlayer;
                return;
            }

            float dogSpeed = tuning != null ? tuning.dogSpeed : 5.0f;
            float followDist = tuning != null ? tuning.dogFollowDistance : 4.5f;

            Vector3 diff = playerTransform.position - transform.position;
            diff.y = 0f;

            if (diff.magnitude <= followDist)
            {
                CurrentState = DogState.FollowingPlayer;
                SetAnimatorSpeed(0f);
            }
            else
            {
                transform.position = Vector3.MoveTowards(transform.position, playerTransform.position, dogSpeed * Time.deltaTime);
                if (diff.sqrMagnitude > 0.01f)
                {
                    Quaternion rot = Quaternion.LookRotation(diff);
                    transform.rotation = Quaternion.Slerp(transform.rotation, rot, Time.deltaTime * 10f);
                }
                SetAnimatorSpeed(3.0f); // Gallop returning
            }
        }
        #endregion

        private void SetAnimatorSpeed(float speed)
        {
            if (dogAnimator == null) return;
            dogAnimator.SetFloat("Speed", speed);
        }
    }
}
