using UnityEngine;
using System.Collections.Generic;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Player;
using ApiDiBawahTanah.Audio;

namespace ApiDiBawahTanah.Clues
{
    /// <summary>
    /// Manages GDD-compliant 4-phase physical tree & vegetation wildfire VFX (100% Non-AI / Kenney CC0 + Unity Particles):
    /// - Hidden Smoldering (< 0.70): Strictly NO visible tree fire/sway so underground embers remain hidden (GDD 23.6).
    /// - Burning & Root Sway (0.70..0.99): Flames lick trunk, cinders fall, trunk creaks & leans as peat roots burn.
    /// - Gravity Collapse (>= 1.00 / Scorched): Snaps off a Kenney CC0 stump, falls with gravity acceleration + heavy bounce,
    ///   shatters leaf canopy into 30+ glowing embers & radial ash shockwave, disables blocking colliders, triggers trauma shake.
    /// - Fallen Charred Log: Bare blackened trunk rests on ground with lingering smoke wisps. Supports full Retry reset.
    /// </summary>
    public class TreeFireVisualManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private FireSimulator simulator;
        [SerializeField] private float cellSize = 2.0f;

        [Header("Materials & CC0 Prefabs")]
        [SerializeField] private Material flameMaterial;
        [SerializeField] private Material cinderMaterial;
        [SerializeField] private Material smokeMaterial;
        [SerializeField] private Material charredBarkMaterial;
        [SerializeField] private GameObject stumpPrefab;

        [Header("Tuning")]
        [SerializeField] private float checkInterval = 0.18f;

        private enum CollapseState
        {
            Intact,
            QueuedToFall,
            Falling,
            Fallen
        }

        private class RendererMatBackup
        {
            public Renderer renderer;
            public Material[] originalMaterials;
        }

        private class TreeEntry
        {
            public GameObject treeObject;
            public Vector3 initialPosition;
            public Quaternion initialRotation;
            public Vector3 initialScale;
            public Vector3 basePivotWorld;
            public Vector3 fallDirectionWorld;
            public Vector3 fallAxisWorld;
            public int gridX;
            public int gridZ;
            public List<RendererMatBackup> rendererBackups;
            public Collider[] colliders;
            public float treeHeight;
            public bool canCollapse;
            public bool isCharred;
            public CollapseState state;
            public float currentAngle;
            public float stateTimer;
            public float queueDelay;
            public bool impactTriggered;
            public float swayPhaseOffset;
            public GameObject spawnedStump;
        }

        private readonly List<TreeEntry> _trackedTrees = new List<TreeEntry>();
        private readonly List<GameObject> _spawnedStumps = new List<GameObject>();

        private ParticleSystem _trunkFlamePS;
        private ParticleSystem _fallingCindersPS;
        private ParticleSystem _treeSmokePS;
        private ParticleSystem _impactDustPS;
        private ParticleSystem _impactEmberBurstPS;
        private Material _hiddenLeafMaterial;
        private float _emitTimer = 0f;

        private void Awake()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();

            LoadAssetsIfNull();
            CreateHiddenLeafMaterial();
            SetupParticleSystems();
            DiscoverAndRegisterTrees();
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += HandleLevelStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= HandleLevelStarted;
        }

        private void LoadAssetsIfNull()
        {
            var reg = RuntimeAssetRegistry.Instance;
            if (reg != null)
            {
                if (flameMaterial == null) flameMaterial = reg.matFlameParticle;
                if (cinderMaterial == null) cinderMaterial = reg.matEmberSpark;
                if (smokeMaterial == null) smokeMaterial = reg.matSmokeParticle;
                if (charredBarkMaterial == null) charredBarkMaterial = reg.matCharredPeat;
                if (stumpPrefab == null) stumpPrefab = reg.stumpOldPrefab;
            }
#if UNITY_EDITOR
            if (flameMaterial == null)
                flameMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_FlameParticle.mat");
            if (cinderMaterial == null)
                cinderMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_EmberSpark.mat");
            if (smokeMaterial == null)
                smokeMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SmokeParticle.mat");
            if (charredBarkMaterial == null)
                charredBarkMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_CharredPeat.mat");
            if (stumpPrefab == null)
                stumpPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/stump_old.fbx");
#endif
            if (cinderMaterial == null) cinderMaterial = flameMaterial;
        }

        private void CreateHiddenLeafMaterial()
        {
            // Zero-alpha transparent material to shatter/hide foliage submeshes when canopy hits the ground
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            _hiddenLeafMaterial = new Material(sh) { name = "Mat_ShatteredCanopyHidden" };
            if (_hiddenLeafMaterial.HasProperty("_Surface")) _hiddenLeafMaterial.SetFloat("_Surface", 1f);
            if (_hiddenLeafMaterial.HasProperty("_SrcBlend")) _hiddenLeafMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            if (_hiddenLeafMaterial.HasProperty("_DstBlend")) _hiddenLeafMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            if (_hiddenLeafMaterial.HasProperty("_ZWrite")) _hiddenLeafMaterial.SetInt("_ZWrite", 0);
            if (_hiddenLeafMaterial.HasProperty("_BaseColor")) _hiddenLeafMaterial.SetColor("_BaseColor", new Color(0, 0, 0, 0));
            _hiddenLeafMaterial.color = new Color(0, 0, 0, 0);
            _hiddenLeafMaterial.renderQueue = 3000;
        }

        private void SetupParticleSystems()
        {
            // 1. Trunk Licking Flames
            var flameObj = new GameObject("VFX_Tree_TrunkFlames");
            flameObj.transform.SetParent(transform);
            flameObj.transform.localPosition = Vector3.zero;

            _trunkFlamePS = flameObj.AddComponent<ParticleSystem>();
            var flameMain = _trunkFlamePS.main;
            flameMain.loop = false;
            flameMain.playOnAwake = false;
            flameMain.simulationSpace = ParticleSystemSimulationSpace.World;
            flameMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            flameMain.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.0f);
            flameMain.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.25f);
            flameMain.startColor = new Color(1.0f, 0.65f, 0.15f, 0.95f);
            flameMain.gravityModifier = -0.25f;

            var flameEmission = _trunkFlamePS.emission; flameEmission.enabled = false;
            var flameShape = _trunkFlamePS.shape; flameShape.enabled = false;

            var flameColor = _trunkFlamePS.colorOverLifetime;
            flameColor.enabled = true;
            Gradient flameGrad = new Gradient();
            flameGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(1f, 0.85f, 0.3f), 0f), new GradientColorKey(new Color(0.95f, 0.30f, 0.05f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.85f, 0.4f), new GradientAlphaKey(0f, 1f) }
            );
            flameColor.color = flameGrad;

            var flameRend = flameObj.GetComponent<ParticleSystemRenderer>();
            flameRend.renderMode = ParticleSystemRenderMode.Stretch;
            flameRend.velocityScale = 0.14f;
            flameRend.lengthScale = 1.9f;
            if (flameMaterial != null) flameRend.sharedMaterial = flameMaterial;

            // 2. Falling Cinders from Canopy
            var cinderObj = new GameObject("VFX_Tree_FallingCinders");
            cinderObj.transform.SetParent(transform);
            cinderObj.transform.localPosition = Vector3.zero;

            _fallingCindersPS = cinderObj.AddComponent<ParticleSystem>();
            var cinderMain = _fallingCindersPS.main;
            cinderMain.loop = false;
            cinderMain.playOnAwake = false;
            cinderMain.simulationSpace = ParticleSystemSimulationSpace.World;
            cinderMain.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            cinderMain.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
            cinderMain.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
            cinderMain.startColor = new Color(1.0f, 0.60f, 0.10f, 0.95f);
            cinderMain.gravityModifier = 0.38f;

            var cinderEmission = _fallingCindersPS.emission; cinderEmission.enabled = false;
            var cinderShape = _fallingCindersPS.shape; cinderShape.enabled = false;

            var cinderColor = _fallingCindersPS.colorOverLifetime;
            cinderColor.enabled = true;
            Gradient cinderGrad = new Gradient();
            cinderGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(1f, 0.82f, 0.22f), 0f), new GradientColorKey(new Color(0.85f, 0.25f, 0.02f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) }
            );
            cinderColor.color = cinderGrad;

            var cinderRend = cinderObj.GetComponent<ParticleSystemRenderer>();
            cinderRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (cinderMaterial != null) cinderRend.sharedMaterial = cinderMaterial;

            // 3. Dense Tree Smoke
            var smokeObj = new GameObject("VFX_Tree_CanopySmoke");
            smokeObj.transform.SetParent(transform);
            smokeObj.transform.localPosition = Vector3.zero;

            _treeSmokePS = smokeObj.AddComponent<ParticleSystem>();
            var smokeMain = _treeSmokePS.main;
            smokeMain.loop = false;
            smokeMain.playOnAwake = false;
            smokeMain.simulationSpace = ParticleSystemSimulationSpace.World;
            smokeMain.startLifetime = new ParticleSystem.MinMaxCurve(2.0f, 3.4f);
            smokeMain.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            smokeMain.startSize = new ParticleSystem.MinMaxCurve(1.0f, 2.2f);
            smokeMain.startColor = new Color(0.60f, 0.56f, 0.52f, 0.85f);
            smokeMain.gravityModifier = -0.10f;

            var smokeEmission = _treeSmokePS.emission; smokeEmission.enabled = false;
            var smokeShape = _treeSmokePS.shape; smokeShape.enabled = false;

            var smokeRot = _treeSmokePS.rotationOverLifetime;
            smokeRot.enabled = true;
            smokeRot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);

            var smokeColor = _treeSmokePS.colorOverLifetime;
            smokeColor.enabled = true;
            Gradient smokeGrad = new Gradient();
            smokeGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.68f, 0.64f, 0.58f), 0f), new GradientColorKey(new Color(0.30f, 0.27f, 0.24f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.2f, 0f), new GradientAlphaKey(0.82f, 0.3f), new GradientAlphaKey(0f, 1f) }
            );
            smokeColor.color = smokeGrad;

            var smokeRend = smokeObj.GetComponent<ParticleSystemRenderer>();
            smokeRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (smokeMaterial != null) smokeRend.sharedMaterial = smokeMaterial;

            // 4. Tree Collapse Ground Impact Ash & Dust Shockwave
            var dustObj = new GameObject("VFX_Tree_ImpactDust");
            dustObj.transform.SetParent(transform);
            dustObj.transform.localPosition = Vector3.zero;

            _impactDustPS = dustObj.AddComponent<ParticleSystem>();
            var dustMain = _impactDustPS.main;
            dustMain.loop = false;
            dustMain.playOnAwake = false;
            dustMain.simulationSpace = ParticleSystemSimulationSpace.World;
            dustMain.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            dustMain.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.8f);
            dustMain.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.9f);
            dustMain.startColor = new Color(0.45f, 0.38f, 0.32f, 0.82f);
            dustMain.gravityModifier = -0.04f;

            var dustEm = _impactDustPS.emission; dustEm.enabled = false;
            var dustSh = _impactDustPS.shape; dustSh.enabled = false;

            var dustSize = _impactDustPS.sizeOverLifetime;
            dustSize.enabled = true;
            dustSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 2.4f));

            var dustCol = _impactDustPS.colorOverLifetime;
            dustCol.enabled = true;
            Gradient dustGrad = new Gradient();
            dustGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.55f, 0.46f, 0.38f), 0f), new GradientColorKey(new Color(0.28f, 0.24f, 0.20f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.80f, 0f), new GradientAlphaKey(0.45f, 0.45f), new GradientAlphaKey(0f, 1f) }
            );
            dustCol.color = dustGrad;

            var dustRend = dustObj.GetComponent<ParticleSystemRenderer>();
            dustRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (smokeMaterial != null) dustRend.sharedMaterial = smokeMaterial;

            // 5. Tree Collapse Shattered Canopy Ember Explosion
            var burstObj = new GameObject("VFX_Tree_ImpactEmberBurst");
            burstObj.transform.SetParent(transform);
            burstObj.transform.localPosition = Vector3.zero;

            _impactEmberBurstPS = burstObj.AddComponent<ParticleSystem>();
            var burstMain = _impactEmberBurstPS.main;
            burstMain.loop = false;
            burstMain.playOnAwake = false;
            burstMain.simulationSpace = ParticleSystemSimulationSpace.World;
            burstMain.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.45f);
            burstMain.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
            burstMain.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.36f);
            burstMain.startColor = new Color(1.0f, 0.72f, 0.18f, 1.0f);
            burstMain.gravityModifier = 1.15f;

            var burstEm = _impactEmberBurstPS.emission; burstEm.enabled = false;
            var burstSh = _impactEmberBurstPS.shape; burstSh.enabled = false;

            var burstCol = _impactEmberBurstPS.colorOverLifetime;
            burstCol.enabled = true;
            burstCol.color = cinderGrad;

            var burstRend = burstObj.GetComponent<ParticleSystemRenderer>();
            burstRend.renderMode = ParticleSystemRenderMode.Stretch;
            burstRend.velocityScale = 0.08f;
            burstRend.lengthScale = 1.6f;
            if (cinderMaterial != null) burstRend.sharedMaterial = cinderMaterial;
        }

        private void DiscoverAndRegisterTrees()
        {
            _trackedTrees.Clear();
            var allRenderers = Object.FindObjectsByType<Renderer>();

            foreach (var r in allRenderers)
            {
                if (r == null || r.transform == null) continue;
                string n = r.gameObject.name.ToLower();
                Transform p = r.transform.parent;
                string pn = p != null ? p.gameObject.name.ToLower() : "";

                bool isTreeOrStump = n.Contains("tree") || n.Contains("pohon") || n.Contains("stump")
                                  || pn.Contains("tree") || pn.Contains("pohon") || pn.Contains("stump");
                if (!isTreeOrStump) continue;

                GameObject rootGo = r.gameObject;
                if (p != null && (pn.Contains("tree") || pn.Contains("pohon") || pn.Contains("stump")))
                {
                    rootGo = p.gameObject;
                }

                bool alreadyTracked = false;
                for (int i = 0; i < _trackedTrees.Count; i++)
                {
                    if (_trackedTrees[i].treeObject == rootGo)
                    {
                        alreadyTracked = true;
                        break;
                    }
                }
                if (alreadyTracked) continue;

                Vector3 pos = rootGo.transform.position;
                // Strictly filter out decorative cliff/border trees outside the playable 32x32 grid (0..62m)
                if (pos.x < 0.4f || pos.x > 61.6f || pos.z < 0.4f || pos.z > 61.6f)
                {
                    continue;
                }

                int gx = Mathf.Clamp(Mathf.RoundToInt(pos.x / cellSize), 0, 31);
                int gz = Mathf.Clamp(Mathf.RoundToInt(pos.z / cellSize), 0, 31);

                var childRends = rootGo.GetComponentsInChildren<Renderer>(true);
                Bounds combinedBounds = r.bounds;
                var backups = new List<RendererMatBackup>(childRends.Length);
                foreach (var cr in childRends)
                {
                    if (cr == null) continue;
                    combinedBounds.Encapsulate(cr.bounds);
                    var shared = cr.sharedMaterials;
                    var copy = new Material[shared.Length];
                    System.Array.Copy(shared, copy, shared.Length);
                    backups.Add(new RendererMatBackup { renderer = cr, originalMaterials = copy });
                }

                float approxHeight = Mathf.Max(0.8f, combinedBounds.size.y);
                string rootLower = rootGo.name.ToLower();
                bool isStump = rootLower.Contains("stump");
                bool canCollapse = !isStump && approxHeight >= 1.65f;

                // Deterministic fall direction based on position so seeded sessions feel consistent
                float angleRad = ((gx * 73 + gz * 137) % 360) * Mathf.Deg2Rad;
                Vector3 fallDir = new Vector3(Mathf.Cos(angleRad), 0f, Mathf.Sin(angleRad)).normalized;
                if (fallDir.sqrMagnitude < 0.01f) fallDir = Vector3.right;
                Vector3 fallAxis = Vector3.Cross(Vector3.up, fallDir).normalized;

                Vector3 basePivot = new Vector3(pos.x, combinedBounds.min.y + 0.05f, pos.z);

                _trackedTrees.Add(new TreeEntry
                {
                    treeObject = rootGo,
                    initialPosition = pos,
                    initialRotation = rootGo.transform.rotation,
                    initialScale = rootGo.transform.localScale,
                    basePivotWorld = basePivot,
                    fallDirectionWorld = fallDir,
                    fallAxisWorld = fallAxis,
                    gridX = gx,
                    gridZ = gz,
                    rendererBackups = backups,
                    colliders = rootGo.GetComponentsInChildren<Collider>(true),
                    treeHeight = approxHeight,
                    canCollapse = canCollapse,
                    isCharred = false,
                    state = CollapseState.Intact,
                    currentAngle = 0f,
                    stateTimer = 0f,
                    queueDelay = 0f,
                    impactTriggered = false,
                    swayPhaseOffset = (gx * 1.7f + gz * 2.3f)
                });
            }

            Debug.Log($"<color=green>[TreeFireVisualManager] Registered {_trackedTrees.Count} playable-grid trees/stumps for dynamic fire & collapse.</color>");
        }

        private void HandleLevelStarted()
        {
            // Full clean restore on Retry / Restart Session
            for (int i = 0; i < _spawnedStumps.Count; i++)
            {
                if (_spawnedStumps[i] != null) Destroy(_spawnedStumps[i]);
            }
            _spawnedStumps.Clear();

            for (int i = 0; i < _trackedTrees.Count; i++)
            {
                var e = _trackedTrees[i];
                if (e.treeObject == null) continue;

                e.treeObject.transform.position = e.initialPosition;
                e.treeObject.transform.rotation = e.initialRotation;
                e.treeObject.transform.localScale = e.initialScale;

                foreach (var b in e.rendererBackups)
                {
                    if (b.renderer != null && b.originalMaterials != null)
                        b.renderer.sharedMaterials = b.originalMaterials;
                }
                if (e.colliders != null)
                {
                    foreach (var c in e.colliders)
                        if (c != null) c.enabled = true;
                }

                e.isCharred = false;
                e.state = CollapseState.Intact;
                e.currentAngle = 0f;
                e.stateTimer = 0f;
                e.impactTriggered = false;
                e.spawnedStump = null;
            }
        }

        private void Update()
        {
            if (simulator == null || simulator.Grid == null || !simulator.IsRunning) return;

            float dt = Time.deltaTime;
            AnimateTreeKinematics(dt);

            _emitTimer += dt;
            if (_emitTimer >= checkInterval)
            {
                EmitTreeParticles();
                _emitTimer = 0f;
            }
        }

        private void AnimateTreeKinematics(float dt)
        {
            var grid = simulator.Grid;
            var tuning = simulator.Tuning;
            float burningThreshold = tuning != null ? tuning.burningThreshold : 0.70f;
            float scorchedThreshold = tuning != null ? tuning.scorchedThreshold : 1.00f;
            float maxSwayDeg = tuning != null ? tuning.treeSwayAngle : 7.5f;
            float fallDuration = tuning != null ? Mathf.Max(0.4f, tuning.treeFallDuration) : 1.05f;
            int maxSimultaneous = tuning != null ? Mathf.Max(1, tuning.maxSimultaneousTreeFalls) : 4;
            float collapseTrauma = tuning != null ? tuning.treeCollapseTrauma : 0.45f;
            float maxShakeDist = tuning != null ? tuning.vfxShakeMaxDistance : 24.0f;

            // Count currently falling trees for domino quota
            int activeFallingCount = 0;
            for (int i = 0; i < _trackedTrees.Count; i++)
            {
                if (_trackedTrees[i].state == CollapseState.Falling) activeFallingCount++;
            }

            for (int i = 0; i < _trackedTrees.Count; i++)
            {
                var entry = _trackedTrees[i];
                if (entry.treeObject == null) continue;

                float heat = grid.GetHeat(entry.gridX, entry.gridZ);
                // Fast skip intact cool trees
                if (entry.state == CollapseState.Intact && heat < burningThreshold && Mathf.Abs(entry.currentAngle) <= 0.01f)
                {
                    continue;
                }

                bool isBurnt = (heat >= scorchedThreshold) || (grid.GetHeatStatus(entry.gridX, entry.gridZ) == CellHeatStatus.Scorched);

                // Non-collapsible stumps simply char in place when burnt
                if (!entry.canCollapse)
                {
                    if (isBurnt && !entry.isCharred)
                    {
                        entry.isCharred = true;
                        ApplyCharredMaterial(entry, hideLeaves: false);
                    }
                    continue;
                }

                // State transitions
                if (entry.state == CollapseState.Intact)
                {
                    if (isBurnt)
                    {
                        entry.state = CollapseState.QueuedToFall;
                        entry.stateTimer = 0f;
                        entry.queueDelay = Random.Range(0.04f, 0.65f);
                        DisableTreeColliders(entry);
                    }
                    else if (heat >= burningThreshold)
                    {
                        // Active Crown Fire: Root-burn creak & lean (strictly >= 0.70 so hidden embers stay hidden!)
                        float intensity = Mathf.Clamp01((heat - burningThreshold) / Mathf.Max(0.05f, scorchedThreshold - burningThreshold));
                        float t = Time.time + entry.swayPhaseOffset;
                        float creakOsc = Mathf.Sin(t * 5.8f) * 2.1f + Mathf.Sin(t * 13.5f) * 0.65f;
                        float targetAngle = Mathf.Lerp(2.5f, maxSwayDeg, intensity) + creakOsc * (0.5f + 0.5f * intensity);
                        entry.currentAngle = Mathf.MoveTowards(entry.currentAngle, targetAngle, dt * 28f);
                        ApplyPivotPose(entry, entry.currentAngle, 1f, 0f);
                    }
                    else if (Mathf.Abs(entry.currentAngle) > 0.01f)
                    {
                        // Fire was extinguished before scorching -> settle smoothly back upright
                        entry.currentAngle = Mathf.MoveTowards(entry.currentAngle, 0f, dt * 18f);
                        ApplyPivotPose(entry, entry.currentAngle, 1f, 0f);
                    }
                }
                else if (entry.state == CollapseState.QueuedToFall)
                {
                    entry.stateTimer += dt;
                    if (entry.stateTimer >= entry.queueDelay && activeFallingCount < maxSimultaneous)
                    {
                        entry.state = CollapseState.Falling;
                        entry.stateTimer = 0f;
                        activeFallingCount++;
                        SpawnCharredStump(entry);
                    }
                }
                else if (entry.state == CollapseState.Falling)
                {
                    entry.stateTimer += dt;
                    float u = Mathf.Clamp01(entry.stateTimer / fallDuration);

                    // 0..0.82: Quadratic gravity acceleration down to 83 deg ground strike
                    // 0.82..1.0: Heavy damped log bounce (83 -> 79 -> 83 deg)
                    const float strikeU = 0.82f;
                    const float groundAngle = 83.0f;
                    float startAngle = Mathf.Max(4f, maxSwayDeg * 0.8f);
                    float angle;

                    if (u < strikeU)
                    {
                        float f = u / strikeU;
                        angle = Mathf.Lerp(startAngle, groundAngle, f * f);
                    }
                    else
                    {
                        if (!entry.impactTriggered)
                        {
                            entry.impactTriggered = true;
                            TriggerGroundImpactVFX(entry, collapseTrauma, maxShakeDist);
                        }
                        float b = (u - strikeU) / (1f - strikeU);
                        float bounce = Mathf.Sin(b * Mathf.PI) * 3.8f * (1f - b * 0.4f);
                        angle = groundAngle - bounce;
                    }

                    // Gently compact overly tall snags (> 5.2m) as branches shatter so fallen trunk stays neat (~1.5-2 cells)
                    float maxFallenLen = 4.6f;
                    float targetLenScale = entry.treeHeight > maxFallenLen ? (maxFallenLen / entry.treeHeight) : 1.0f;
                    float scaleFactor = Mathf.Lerp(1.0f, targetLenScale, Mathf.SmoothStep(0.3f, 0.9f, u));
                    float sinkOffset = Mathf.Lerp(0f, -0.05f, Mathf.SmoothStep(0.75f, 1.0f, u));

                    entry.currentAngle = angle;
                    ApplyPivotPose(entry, angle, scaleFactor, sinkOffset);

                    if (u >= 1.0f)
                    {
                        if (!entry.impactTriggered)
                        {
                            entry.impactTriggered = true;
                            TriggerGroundImpactVFX(entry, collapseTrauma, maxShakeDist);
                        }
                        entry.state = CollapseState.Fallen;
                    }
                }
            }
        }

        private void ApplyPivotPose(TreeEntry entry, float angleDeg, float uniformScaleFactor, float sinkY)
        {
            Quaternion rotDelta = Quaternion.AngleAxis(angleDeg, entry.fallAxisWorld);
            Vector3 scaledOffset = (entry.initialPosition - entry.basePivotWorld) * uniformScaleFactor;
            entry.treeObject.transform.localScale = entry.initialScale * uniformScaleFactor;
            entry.treeObject.transform.rotation = rotDelta * entry.initialRotation;
            entry.treeObject.transform.position = entry.basePivotWorld + rotDelta * scaledOffset + new Vector3(0f, sinkY, 0f);
        }

        private void DisableTreeColliders(TreeEntry entry)
        {
            if (entry.colliders == null) return;
            foreach (var col in entry.colliders)
            {
                if (col != null) col.enabled = false;
            }
        }

        private void SpawnCharredStump(TreeEntry entry)
        {
            if (stumpPrefab == null || entry.spawnedStump != null) return;

            GameObject stump = Instantiate(
                stumpPrefab,
                new Vector3(entry.basePivotWorld.x, 0.03f, entry.basePivotWorld.z),
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f),
                transform
            );
            stump.name = $"Collapsed_Stump_{entry.gridX}_{entry.gridZ}";
            stump.transform.localScale = Vector3.one * Random.Range(1.35f, 1.75f);

            var cols = stump.GetComponentsInChildren<Collider>(true);
            foreach (var c in cols) if (c != null) c.enabled = false;

            if (charredBarkMaterial != null)
            {
                var rends = stump.GetComponentsInChildren<Renderer>(true);
                foreach (var r in rends)
                {
                    if (r != null) r.sharedMaterial = charredBarkMaterial;
                }
            }

            entry.spawnedStump = stump;
            _spawnedStumps.Add(stump);
        }

        private void TriggerGroundImpactVFX(TreeEntry entry, float collapseTrauma, float maxShakeDist)
        {
            entry.isCharred = true;
            ApplyCharredMaterial(entry, hideLeaves: true);

            float reach = Mathf.Min(entry.treeHeight, 4.6f);
            Vector3 tipPos = entry.basePivotWorld + entry.fallDirectionWorld * (reach * 0.75f) + Vector3.up * 0.15f;

            // 1. Radial Dust & Peat Ash Shockwave along the trunk length
            if (_impactDustPS != null)
            {
                for (int i = 0; i < 18; i++)
                {
                    float along = Random.Range(0.15f, 0.95f) * reach;
                    Vector3 spawnPos = entry.basePivotWorld + entry.fallDirectionWorld * along + Vector3.up * 0.12f;
                    Vector3 sideDir = Quaternion.Euler(0f, Random.Range(-90f, 90f), 0f) * entry.fallAxisWorld;
                    Vector3 vel = sideDir * Random.Range(1.4f, 3.4f) + Vector3.up * Random.Range(0.5f, 1.5f);

                    var p = new ParticleSystem.EmitParams
                    {
                        position = spawnPos,
                        velocity = vel,
                        startSize = Random.Range(0.95f, 1.95f),
                        startLifetime = Random.Range(0.85f, 1.55f)
                    };
                    _impactDustPS.Emit(p, 1);
                }
            }

            // 2. Shattered Canopy Glowing Ember Burst (32 bouncing sparks)
            if (_impactEmberBurstPS != null)
            {
                for (int i = 0; i < 32; i++)
                {
                    float along = Random.Range(0.35f, 1.05f) * reach;
                    Vector3 spawnPos = entry.basePivotWorld + entry.fallDirectionWorld * along + new Vector3(Random.Range(-0.5f, 0.5f), 0.2f, Random.Range(-0.5f, 0.5f));
                    Vector3 vel = new Vector3(Random.Range(-3.2f, 3.2f), Random.Range(2.4f, 6.2f), Random.Range(-3.2f, 3.2f));

                    var p = new ParticleSystem.EmitParams
                    {
                        position = spawnPos,
                        velocity = vel,
                        startSize = Random.Range(0.16f, 0.35f),
                        startLifetime = Random.Range(0.65f, 1.40f)
                    };
                    _impactEmberBurstPS.Emit(p, 1);
                }
            }

            // 3. Distance-attenuated Trauma Camera Shake & CC0 Wood Crash SFX
            CameraFollow.Instance?.AddTraumaAtPosition(tipPos, collapseTrauma, maxShakeDist);
            AudioManager.Instance?.PlayTreeCollapseSFX(tipPos, maxShakeDist + 4f);
        }

        private void EmitTreeParticles()
        {
            var grid = simulator.Grid;
            var tuning = simulator.Tuning;
            float burningThreshold = tuning != null ? tuning.burningThreshold : 0.70f;
            float scorchedThreshold = tuning != null ? tuning.scorchedThreshold : 1.00f;

            Vector3 camFocus = Vector3.zero;
            Camera cam = Camera.main;
            if (cam != null)
            {
                camFocus = CameraFollow.Instance != null
                    ? (cam.transform.position - new Vector3(0f, 13.5f, -9.0f))
                    : cam.transform.position;
            }
            const float maxVfxRangeSq = 34f * 34f;
            int burningEmitBudget = 24;
            int smokeEmitBudget = 14;

            for (int i = 0; i < _trackedTrees.Count; i++)
            {
                var entry = _trackedTrees[i];
                if (entry.treeObject == null) continue;

                float heat = grid.GetHeat(entry.gridX, entry.gridZ);
                if (heat < burningThreshold && entry.state != CollapseState.Fallen) continue;

                if (cam != null)
                {
                    Vector3 delta = entry.basePivotWorld - camFocus;
                    delta.y = 0f;
                    if (delta.sqrMagnitude > maxVfxRangeSq) continue;
                }

                bool isBurnt = (heat >= scorchedThreshold) || (grid.GetHeatStatus(entry.gridX, entry.gridZ) == CellHeatStatus.Scorched);

                // Burnt / Fallen lingering charcoal wisps
                if (isBurnt || entry.state == CollapseState.Fallen)
                {
                    if (smokeEmitBudget > 0 && Random.value < 0.22f)
                    {
                        smokeEmitBudget--;
                        float along = entry.state == CollapseState.Fallen ? Random.Range(0f, Mathf.Min(entry.treeHeight, 3.6f) * 0.7f) : 0f;
                        Vector3 smokePos = entry.basePivotWorld + entry.fallDirectionWorld * along + new Vector3(Random.Range(-0.25f, 0.25f), 0.25f, Random.Range(-0.25f, 0.25f));
                        var emitParams = new ParticleSystem.EmitParams
                        {
                            position = smokePos,
                            velocity = new Vector3(Random.Range(-0.18f, 0.18f), Random.Range(0.55f, 1.15f), Random.Range(-0.18f, 0.18f)),
                            startSize = Random.Range(0.65f, 1.25f),
                            startLifetime = Random.Range(1.8f, 2.7f)
                        };
                        _treeSmokePS.Emit(emitParams, 1);
                    }
                    continue;
                }

                // Strictly ONLY emit visible tree flames/cinders when openly Burning (heat >= 0.70, GDD 23.6)
                if (heat >= burningThreshold && burningEmitBudget > 0)
                {
                    burningEmitBudget--;
                    int flameCount = heat > 0.85f ? 3 : 2;
                    for (int f = 0; f < flameCount; f++)
                    {
                        float flameHeight = Random.Range(0.45f, Mathf.Min(entry.treeHeight * 0.85f, 3.4f));
                        var flameParams = new ParticleSystem.EmitParams
                        {
                            position = entry.basePivotWorld + new Vector3(Random.Range(-0.25f, 0.25f), flameHeight, Random.Range(-0.25f, 0.25f)),
                            velocity = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(1.8f, 3.2f), Random.Range(-0.2f, 0.2f)),
                            startSize = Random.Range(0.7f, 1.35f)
                        };
                        _trunkFlamePS.Emit(flameParams, 1);
                    }

                    if (Random.value < 0.70f)
                    {
                        float canopyH = Random.Range(entry.treeHeight * 0.55f, Mathf.Min(entry.treeHeight, 4.8f));
                        var cinderParams = new ParticleSystem.EmitParams
                        {
                            position = entry.basePivotWorld + new Vector3(Random.Range(-0.7f, 0.7f), canopyH, Random.Range(-0.7f, 0.7f)),
                            velocity = new Vector3(Random.Range(-0.6f, 0.8f), Random.Range(-0.8f, 0.3f), Random.Range(-0.6f, 0.6f)),
                            startSize = Random.Range(0.14f, 0.28f)
                        };
                        _fallingCindersPS.Emit(cinderParams, Random.Range(1, 4));
                    }

                    if (Random.value < 0.55f)
                    {
                        var smokeParams = new ParticleSystem.EmitParams
                        {
                            position = entry.basePivotWorld + Vector3.up * Mathf.Min(entry.treeHeight * 0.85f, 4.5f),
                            velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1.2f, 2.2f), Random.Range(-0.3f, 0.3f)),
                            startSize = Random.Range(1.2f, 2.3f),
                            startLifetime = Random.Range(2.1f, 3.2f)
                        };
                        _treeSmokePS.Emit(smokeParams, 1);
                    }
                }
            }
        }

        private void ApplyCharredMaterial(TreeEntry entry, bool hideLeaves)
        {
            if (charredBarkMaterial == null || entry.rendererBackups == null) return;

            foreach (var backup in entry.rendererBackups)
            {
                if (backup.renderer == null || backup.originalMaterials == null) continue;
                var newMats = new Material[backup.originalMaterials.Length];
                for (int m = 0; m < newMats.Length; m++)
                {
                    Material orig = backup.originalMaterials[m];
                    string matName = orig != null ? orig.name.ToLower() : "";
                    bool isLeafSlot = hideLeaves && _hiddenLeafMaterial != null &&
                                      (matName.Contains("leaf") || matName.Contains("leaves") || matName.Contains("foliage"));
                    newMats[m] = isLeafSlot ? _hiddenLeafMaterial : charredBarkMaterial;
                }
                backup.renderer.sharedMaterials = newMats;
            }
        }
    }
}
