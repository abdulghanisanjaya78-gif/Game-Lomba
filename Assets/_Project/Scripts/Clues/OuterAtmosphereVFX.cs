using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Session;

namespace ApiDiBawahTanah.Clues
{
    /// <summary>
    /// Subtle, grounded outer-world atmosphere & perimeter wildfire reaction (100% Non-AI, zero clutter, zero birds):
    /// - Calm Mode: Sparse natural falling leaves & soft swamp motes strictly outside the playable grid, gentle 2.8° canopy breeze,
    ///   and light water ripples/mist on the outer river extensions.
    /// - Wildfire Reaction (strictly open surface fire heat >= 0.70, preserving GDD 23.6 hidden-ember integrity):
    ///   1. Adjacent outer border trees & ferns naturally dry out -> char (Mat_CharredPeat) with stronger heat breeze (~5.5°).
    ///   2. Subtle drifting outer smoke & sparse tiny cinders strictly outside the playable grid (never blocking gameplay).
    ///   3. Gentle horizon fog warmth shift that clears cleanly when fire is extinguished or on Retry.
    /// </summary>
    public class OuterAtmosphereVFX : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private FireSimulator simulator;
        [SerializeField] private RainEvent rainEvent;
        [SerializeField] private FireTuning tuning;
        [SerializeField] private Light directionalLight;

        [Header("Non-AI Particle & Surface Materials")]
        [SerializeField] private Material leafMaterial;
        [SerializeField] private Material fireflyMaterial;
        [SerializeField] private Material hazeMaterial;
        [SerializeField] private Material mistMaterial;
        [SerializeField] private Material rippleMaterial;
        [SerializeField] private Material charredMaterial;

        private class OuterPropEntry
        {
            public Transform transform;
            public Quaternion initialRotation;
            public Vector3 worldPos;
            public float phase;
            public bool isLush;
            public bool isFernOrSmall;
            public Renderer[] renderers;
            public Material[][] originalMaterials;
            public float scorchProgress;
            public int visualScorchStage; // 0 = Lush, 1 = Wilted Brown, 2 = Charred
            public float localFireHeat;
            public Vector3 pushAwayDir;
        }

        private readonly List<OuterPropEntry> _outerProps = new List<OuterPropEntry>();
        private readonly List<Vector3> _lushTreeAnchors = new List<Vector3>();
        private readonly List<Vector3> _burntHorizonAnchors = new List<Vector3>();
        private readonly List<Vector3> _outerSmokeAnchors = new List<Vector3>();
        private readonly List<Vector3> _riverExtAnchors = new List<Vector3>();

        private readonly List<int> _visLushIdx = new List<int>(64);
        private readonly List<int> _visBurntIdx = new List<int>(64);
        private readonly List<int> _visSmokeIdx = new List<int>(64);
        private readonly List<int> _visRiverIdx = new List<int>(64);

        private ParticleSystem _leafPS;
        private ParticleSystem _fireflyPS;
        private ParticleSystem _horizonHazePS;
        private ParticleSystem _wildfireSmokeWallPS;
        private ParticleSystem _scorchedEmberPS;
        private ParticleSystem _riverMistPS;
        private ParticleSystem _riverRipplePS;

        private Material _runtimeLeafMat;
        private Material _runtimeFireflyMat;
        private Material _wiltedCanopyMat;
        private Texture2D _leafTex;
        private Texture2D _orbTex;

        private float _scanTimer = 0f;
        private float _targetGlobalFireRatio = 0f;
        private float _smoothedFireRatio = 0f;
        private int _activeSurfaceFireCells = 0;
        private int _scorchedOuterPropCount = 0;

        private float _leafAccum = 0f;
        private float _fireflyAccum = 0f;
        private float _hazeAccum = 0f;
        private float _smokeWallAccum = 0f;
        private float _riverAccum = 0f;

        private bool _capturedBaseAtmosphere = false;
        private bool _baseFogEnabled;
        private Color _baseFogColor;
        private float _baseFogStart;
        private float _baseFogEnd;
        private Color _baseLightColor;
        private float _baseLightIntensity;
        private Camera _mainCam;

        public float CurrentWildfireRatio => _smoothedFireRatio;
        public int ActiveSurfaceFireCells => _activeSurfaceFireCells;
        public int ScorchedOuterPropCount => _scorchedOuterPropCount;

        public void Initialize(FireSimulator sim, RainEvent rain, FireTuning fireTuning)
        {
            simulator = sim;
            rainEvent = rain;
            tuning = fireTuning;
        }

        private void Awake()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (rainEvent == null) rainEvent = Object.FindAnyObjectByType<RainEvent>();
            if (tuning == null && simulator != null) tuning = simulator.Tuning;

            FindDirectionalLightIfNull();
            CaptureBaseAtmosphere();
            LoadAssetsIfNull();
            CreateRuntimeMaterialsAndTextures();
            SetupParticleSystems();
            DiscoverOuterAnchorsAndProps();
            ScanFireAndViewportState(GetCameraFocusPoint());
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += HandleLevelStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= HandleLevelStarted;
            RestoreBaseAtmosphere();
        }

        private void OnDestroy()
        {
            RestoreBaseAtmosphere();
            if (_runtimeLeafMat != null) Destroy(_runtimeLeafMat);
            if (_runtimeFireflyMat != null) Destroy(_runtimeFireflyMat);
            if (_wiltedCanopyMat != null) Destroy(_wiltedCanopyMat);
            if (_leafTex != null) Destroy(_leafTex);
            if (_orbTex != null) Destroy(_orbTex);
        }

        private void FindDirectionalLightIfNull()
        {
            if (directionalLight != null) return;
            var lights = Object.FindObjectsByType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    directionalLight = lights[i];
                    break;
                }
            }
        }

        private void CaptureBaseAtmosphere()
        {
            if (_capturedBaseAtmosphere) return;
            _capturedBaseAtmosphere = true;
            _baseFogEnabled = RenderSettings.fog;
            _baseFogColor = RenderSettings.fogColor;
            _baseFogStart = RenderSettings.fogStartDistance > 1f ? RenderSettings.fogStartDistance : 50f;
            _baseFogEnd = RenderSettings.fogEndDistance > 5f ? RenderSettings.fogEndDistance : 105f;

            if (directionalLight != null)
            {
                _baseLightColor = directionalLight.color;
                _baseLightIntensity = directionalLight.intensity;
            }
        }

        private void RestoreBaseAtmosphere()
        {
            if (!_capturedBaseAtmosphere) return;
            RenderSettings.fog = _baseFogEnabled;
            RenderSettings.fogColor = _baseFogColor;
            RenderSettings.fogStartDistance = _baseFogStart;
            RenderSettings.fogEndDistance = _baseFogEnd;

            if (directionalLight != null && (rainEvent == null || (!rainEvent.IsRainWarningTriggered && !rainEvent.IsRaining)))
            {
                directionalLight.color = _baseLightColor;
                directionalLight.intensity = _baseLightIntensity;
            }
        }

        private void LoadAssetsIfNull()
        {
            var reg = RuntimeAssetRegistry.Instance;
            if (reg != null)
            {
                if (leafMaterial == null) leafMaterial = reg.matWaterSplash;
                if (fireflyMaterial == null) fireflyMaterial = reg.matEmberSpark;
                if (hazeMaterial == null) hazeMaterial = reg.matSmokeParticle;
                if (mistMaterial == null) mistMaterial = reg.matSteamParticle;
                if (rippleMaterial == null) rippleMaterial = reg.matWaterRipple;
                if (charredMaterial == null) charredMaterial = reg.matCharredPeat;
            }
#if UNITY_EDITOR
            if (leafMaterial == null)
                leafMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_WaterSplash.mat");
            if (fireflyMaterial == null)
                fireflyMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_EmberSpark.mat");
            if (hazeMaterial == null)
                hazeMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SmokeParticle.mat");
            if (mistMaterial == null)
                mistMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SteamParticle.mat");
            if (rippleMaterial == null)
                rippleMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_WaterRipple.mat");
            if (charredMaterial == null)
                charredMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_CharredPeat.mat");
#endif
            if (mistMaterial == null) mistMaterial = hazeMaterial;
        }

        private void CreateRuntimeMaterialsAndTextures()
        {
            Material baseMat = mistMaterial != null ? mistMaterial : leafMaterial;
            if (baseMat != null)
            {
                _leafTex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 32; y++)
                {
                    float ny = (y / 31f) * 2f - 1f;
                    for (int x = 0; x < 32; x++)
                    {
                        float nx = (x / 31f) * 2f - 1f;
                        float width = Mathf.Max(0.01f, 0.58f * (1f - ny * ny));
                        float dist = Mathf.Abs(nx) / width;
                        float alpha = (Mathf.Abs(ny) <= 0.92f && dist <= 1f) ? Mathf.SmoothStep(1f, 0.25f, dist) : 0f;
                        _leafTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                }
                _leafTex.Apply(false, true);

                _runtimeLeafMat = new Material(baseMat) { name = "Runtime_OuterLeaf" };
                AssignWhiteParticleTexture(_runtimeLeafMat, _leafTex);

                _orbTex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 32; y++)
                {
                    float ny = (y / 31f) * 2f - 1f;
                    for (int x = 0; x < 32; x++)
                    {
                        float nx = (x / 31f) * 2f - 1f;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float alpha = Mathf.Pow(Mathf.Clamp01(1f - r), 1.8f);
                        _orbTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                }
                _orbTex.Apply(false, true);

                _runtimeFireflyMat = new Material(baseMat) { name = "Runtime_OuterFirefly" };
                AssignWhiteParticleTexture(_runtimeFireflyMat, _orbTex);
            }

            Shader litShader = charredMaterial != null ? charredMaterial.shader : Shader.Find("Universal Render Pipeline/Lit");
            if (litShader != null)
            {
                _wiltedCanopyMat = new Material(litShader) { name = "Runtime_WiltedOuterCanopy" };
                Color wiltedCol = new Color(0.48f, 0.28f, 0.12f, 1f); // Natural heat-dried brown foliage
                if (_wiltedCanopyMat.HasProperty("_BaseColor")) _wiltedCanopyMat.SetColor("_BaseColor", wiltedCol);
                if (_wiltedCanopyMat.HasProperty("_Color")) _wiltedCanopyMat.SetColor("_Color", wiltedCol);
                if (_wiltedCanopyMat.HasProperty("_Smoothness")) _wiltedCanopyMat.SetFloat("_Smoothness", 0.06f);
            }
        }

        private static void AssignWhiteParticleTexture(Material mat, Texture2D tex)
        {
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        }

        private void SetupParticleSystems()
        {
            // 1. Subtle Natural Falling Leaves (strictly outside playable grid, ~12-18 max on screen)
            _leafPS = CreateWorldEmitter("VFX_Outer_FallingLeaves", _runtimeLeafMat != null ? _runtimeLeafMat : leafMaterial, ParticleSystemRenderMode.Billboard, 80);
            var lm = _leafPS.main;
            lm.startLifetime = new ParticleSystem.MinMaxCurve(3.0f, 4.4f);
            lm.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            lm.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
            lm.gravityModifier = 0.05f;
            var lcol = _leafPS.colorOverLifetime;
            lcol.enabled = true;
            Gradient leafGrad = new Gradient();
            leafGrad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(0.90f, 0.82f, 0.55f), 1f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.80f, 0.15f),
                    new GradientAlphaKey(0.75f, 0.78f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            lcol.color = leafGrad;
            var lrot = _leafPS.rotationOverLifetime;
            lrot.enabled = true;
            lrot.z = new ParticleSystem.MinMaxCurve(-2.2f, 2.2f);
            var lnoise = _leafPS.noise;
            lnoise.enabled = true;
            lnoise.strength = 0.45f;
            lnoise.frequency = 0.45f;

            // 2. Sparse Soft Swamp Fireflies / Forest Motes
            _fireflyPS = CreateWorldEmitter("VFX_Outer_SwampFireflies", _runtimeFireflyMat != null ? _runtimeFireflyMat : fireflyMaterial, ParticleSystemRenderMode.Billboard, 50);
            var fm = _fireflyPS.main;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.0f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.40f);
            fm.startSize = new ParticleSystem.MinMaxCurve(0.13f, 0.22f);
            fm.gravityModifier = -0.01f;
            var fcol = _fireflyPS.colorOverLifetime;
            fcol.enabled = true;
            Gradient ffGrad = new Gradient();
            ffGrad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(new Color(0.76f, 0.96f, 0.42f), 0f),
                    new GradientColorKey(new Color(0.95f, 0.92f, 0.52f), 1f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.62f, 0.25f),
                    new GradientAlphaKey(0.58f, 0.75f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            fcol.color = ffGrad;
            var fnoise = _fireflyPS.noise;
            fnoise.enabled = true;
            fnoise.strength = 0.55f;
            fnoise.frequency = 0.55f;

            // 3. Subtle Horizon Drought Haze (Northeast Burnt Fringe)
            _horizonHazePS = CreateWorldEmitter("VFX_Outer_HorizonDroughtHaze", hazeMaterial, ParticleSystemRenderMode.Billboard, 60);
            var hm = _horizonHazePS.main;
            hm.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 6.5f);
            hm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            hm.startSize = new ParticleSystem.MinMaxCurve(4.0f, 6.5f);
            var hcol = _horizonHazePS.colorOverLifetime;
            hcol.enabled = true;
            Gradient hazeGrad = new Gradient();
            hazeGrad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(new Color(0.74f, 0.65f, 0.52f), 0f),
                    new GradientColorKey(new Color(0.55f, 0.48f, 0.40f), 1f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.16f, 0.30f),
                    new GradientAlphaKey(0.14f, 0.70f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            hcol.color = hazeGrad;

            // 4. Grounded Outer Wildfire Drift Smoke (Soft translucent charcoal-brown strictly in deep outer trees)
            _wildfireSmokeWallPS = CreateWorldEmitter("VFX_Outer_WildfireSmokeWall", hazeMaterial, ParticleSystemRenderMode.Billboard, 80);
            var wm = _wildfireSmokeWallPS.main;
            wm.startLifetime = new ParticleSystem.MinMaxCurve(3.8f, 5.6f);
            wm.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            wm.startSize = new ParticleSystem.MinMaxCurve(3.8f, 6.4f);
            wm.gravityModifier = -0.03f;
            var wcol = _wildfireSmokeWallPS.colorOverLifetime;
            wcol.enabled = true;
            Gradient wallGrad = new Gradient();
            wallGrad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(new Color(0.45f, 0.34f, 0.26f), 0f),
                    new GradientColorKey(new Color(0.24f, 0.21f, 0.19f), 1f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.28f, 0.28f),
                    new GradientAlphaKey(0.22f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            wcol.color = wallGrad;

            // 5. Sparse Tiny Cinders from Actively Scorching Border Trees ONLY (uses soft orb, not giant '+' stars)
            _scorchedEmberPS = CreateWorldEmitter("VFX_Outer_ScorchedEmbers", _runtimeFireflyMat != null ? _runtimeFireflyMat : fireflyMaterial, ParticleSystemRenderMode.Billboard, 60);
            var sem = _scorchedEmberPS.main;
            sem.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.9f);
            sem.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            sem.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.18f);
            sem.gravityModifier = 0.15f;
            var seCol = _scorchedEmberPS.colorOverLifetime;
            seCol.enabled = true;
            Gradient seGrad = new Gradient();
            seGrad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(new Color(1.0f, 0.72f, 0.22f), 0f),
                    new GradientColorKey(new Color(0.85f, 0.28f, 0.08f), 1f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.85f, 0.15f),
                    new GradientAlphaKey(0.65f, 0.75f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            seCol.color = seGrad;

            // 6. Light River Mouth Mist (low alpha so it never blocks bottom HUD)
            _riverMistPS = CreateWorldEmitter("VFX_Outer_RiverMouthMist", mistMaterial, ParticleSystemRenderMode.Billboard, 50);
            var mm = _riverMistPS.main;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.4f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            mm.startSize = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            var mcol = _riverMistPS.colorOverLifetime;
            mcol.enabled = true;
            Gradient mistGrad = new Gradient();
            mistGrad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(new Color(0.85f, 0.97f, 1.0f), 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.16f, 0.30f),
                    new GradientAlphaKey(0.12f, 0.70f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            mcol.color = mistGrad;

            // 7. Clean River Extension Water Ripples
            _riverRipplePS = CreateWorldEmitter("VFX_Outer_RiverRipples", rippleMaterial, ParticleSystemRenderMode.HorizontalBillboard, 60);
            var rm = _riverRipplePS.main;
            rm.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.9f);
            rm.startSpeed = 0f;
            rm.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.0f);
            var rsize = _riverRipplePS.sizeOverLifetime;
            rsize.enabled = true;
            rsize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.35f, 1f, 2.1f));
            var rcol = _riverRipplePS.colorOverLifetime;
            rcol.enabled = true;
            Gradient ripGrad = new Gradient();
            ripGrad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(new Color(0.78f, 0.97f, 1.0f), 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0.42f, 0f),
                    new GradientAlphaKey(0.22f, 0.5f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            rcol.color = ripGrad;
        }

        private ParticleSystem CreateWorldEmitter(string name, Material mat, ParticleSystemRenderMode mode, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform);
            go.transform.localPosition = Vector3.zero;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;

            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = mode;
            if (mat != null) rend.sharedMaterial = mat;
            return ps;
        }

        private void DiscoverOuterAnchorsAndProps()
        {
            _outerProps.Clear();
            _lushTreeAnchors.Clear();
            _burntHorizonAnchors.Clear();
            _outerSmokeAnchors.Clear();
            _riverExtAnchors.Clear();

            // 1. Ring 2 Outer Forest Trees (deep outside playable grid: x < -3.8 or x > 65.8 or z > 65.8)
            var forestRoot = GameObject.Find("--- ENVIRONMENT ---/Outer_Contextual_Border/Ring2_Organic_Outer_Forest");
            if (forestRoot != null)
            {
                for (int i = 0; i < forestRoot.transform.childCount; i++)
                {
                    Transform t = forestRoot.transform.GetChild(i);
                    if (t == null) continue;
                    Vector3 p = t.position;
                    bool isBurntFringe = (p.x > 34f && p.z > 30f);

                    RegisterOuterProp(t, !isBurntFringe, false);
                    _outerSmokeAnchors.Add(p);
                    if (isBurntFringe) _burntHorizonAnchors.Add(p);
                    else _lushTreeAnchors.Add(p);
                }
            }

            // 2. Ring 1 Close Perimeter Ferns, Logs & Fences (sway & scorch when fire hits border, without emitting leaves onto grid)
            var ring1Root = GameObject.Find("--- ENVIRONMENT ---/Outer_Contextual_Border/Ring1_Close_Perimeter");
            if (ring1Root != null)
            {
                for (int i = 0; i < ring1Root.transform.childCount; i++)
                {
                    Transform t = ring1Root.transform.GetChild(i);
                    if (t == null) continue;
                    string n = t.name.ToLowerInvariant();
                    Vector3 p = t.position;
                    bool isBurntSide = (p.x > 33f && p.z > 30f);

                    if (n.Contains("grass") || n.Contains("fence") || n.Contains("log") || n.Contains("stump"))
                    {
                        RegisterOuterProp(t, !isBurntSide, true);
                    }
                }
            }

            // 3. Decorative North & South River Extensions
            var riverExtRoot = GameObject.Find("--- ENVIRONMENT ---/Outer_Contextual_Border/Decorative_River_Extensions");
            if (riverExtRoot != null)
            {
                for (int i = 0; i < riverExtRoot.transform.childCount; i++)
                {
                    Transform c = riverExtRoot.transform.GetChild(i);
                    if (c != null && c.name.StartsWith("River_Ext_"))
                    {
                        _riverExtAnchors.Add(c.position);
                    }
                }
            }
        }

        private void RegisterOuterProp(Transform t, bool isLush, bool isFernOrSmall)
        {
            var rends = t.GetComponentsInChildren<Renderer>(true);
            var origMats = new Material[rends.Length][];
            for (int r = 0; r < rends.Length; r++)
            {
                rends[r].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var shared = rends[r].sharedMaterials;
                origMats[r] = new Material[shared.Length];
                System.Array.Copy(shared, origMats[r], shared.Length);
            }

            Vector3 p = t.position;
            _outerProps.Add(new OuterPropEntry
            {
                transform = t,
                initialRotation = t.rotation,
                worldPos = p,
                phase = p.x * 0.21f + p.z * 0.17f,
                isLush = isLush,
                isFernOrSmall = isFernOrSmall,
                renderers = rends,
                originalMaterials = origMats,
                scorchProgress = 0f,
                visualScorchStage = 0,
                localFireHeat = 0f,
                pushAwayDir = Vector3.forward
            });
        }

        private void HandleLevelStarted()
        {
            _targetGlobalFireRatio = 0f;
            _smoothedFireRatio = 0f;
            _activeSurfaceFireCells = 0;
            _scorchedOuterPropCount = 0;

            for (int i = 0; i < _outerProps.Count; i++)
            {
                var p = _outerProps[i];
                p.scorchProgress = 0f;
                p.localFireHeat = 0f;
                if (p.visualScorchStage != 0)
                {
                    p.visualScorchStage = 0;
                    for (int r = 0; r < p.renderers.Length; r++)
                    {
                        if (p.renderers[r] != null)
                            p.renderers[r].sharedMaterials = p.originalMaterials[r];
                    }
                }
                if (p.transform != null) p.transform.rotation = p.initialRotation;
            }

            RestoreBaseAtmosphere();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 camFocus = GetCameraFocusPoint();
            bool isRaining = (simulator != null && simulator.IsRaining) || (rainEvent != null && rainEvent.IsRaining);
            bool isStormWarning = rainEvent != null && rainEvent.IsRainWarningTriggered;

            _scanTimer += dt;
            if (_scanTimer >= 0.25f)
            {
                float scanDt = _scanTimer;
                _scanTimer = 0f;
                ScanFireAndViewportState(camFocus);
                UpdatePerimeterScorching(scanDt, isRaining);
            }

            _smoothedFireRatio = Mathf.MoveTowards(_smoothedFireRatio, isRaining ? 0f : _targetGlobalFireRatio, dt * 0.65f);

            UpdateWildfireAtmosphereShift(isRaining, isStormWarning);
            UpdateOuterPropWindAndHeatSway(camFocus, isRaining, isStormWarning);
            EmitViewportOuterParticles(dt, isRaining, isStormWarning);
        }

        private Vector3 GetCameraFocusPoint()
        {
            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null) return new Vector3(31f, 0f, 31f);
            return _mainCam.transform.position - new Vector3(0f, 13.5f, -9.0f);
        }

        private static bool IsInsideExpandedViewport(Vector3 p, Vector3 camFocus)
        {
            float dx = p.x - camFocus.x;
            float dz = p.z - camFocus.z;
            return (dx >= -17.5f && dx <= 17.5f && dz >= -7.5f && dz <= 18.5f);
        }

        private static Vector3 ClampOutsidePlayableGrid(Vector3 pos)
        {
            // Prevent outer particles from drifting over the playable 0..62m grid
            if (pos.x > -2.2f && pos.x < 64.2f && pos.z > -2.2f && pos.z < 64.2f)
            {
                float dWest = Mathf.Abs(pos.x - (-2.2f));
                float dEast = Mathf.Abs(64.2f - pos.x);
                float dSouth = Mathf.Abs(pos.z - (-2.2f));
                float dNorth = Mathf.Abs(64.2f - pos.z);
                float min = Mathf.Min(Mathf.Min(dWest, dEast), Mathf.Min(dSouth, dNorth));
                if (min == dWest) pos.x = -2.2f;
                else if (min == dEast) pos.x = 64.2f;
                else if (min == dSouth) pos.z = -2.2f;
                else pos.z = 64.2f;
            }
            return pos;
        }

        private void ScanFireAndViewportState(Vector3 camFocus)
        {
            _visLushIdx.Clear();
            for (int i = 0; i < _lushTreeAnchors.Count; i++)
                if (IsInsideExpandedViewport(_lushTreeAnchors[i], camFocus)) _visLushIdx.Add(i);

            _visBurntIdx.Clear();
            for (int i = 0; i < _burntHorizonAnchors.Count; i++)
                if (IsInsideExpandedViewport(_burntHorizonAnchors[i], camFocus)) _visBurntIdx.Add(i);

            _visSmokeIdx.Clear();
            for (int i = 0; i < _outerSmokeAnchors.Count; i++)
                if (IsInsideExpandedViewport(_outerSmokeAnchors[i], camFocus)) _visSmokeIdx.Add(i);

            _visRiverIdx.Clear();
            for (int i = 0; i < _riverExtAnchors.Count; i++)
                if (IsInsideExpandedViewport(_riverExtAnchors[i], camFocus)) _visRiverIdx.Add(i);

            if (simulator == null || simulator.Grid == null)
            {
                _targetGlobalFireRatio = 0f;
                _activeSurfaceFireCells = 0;
                return;
            }

            FireGrid grid = simulator.Grid;
            float burnThresh = tuning != null ? tuning.burningThreshold : 0.70f;
            int w = grid.Width;
            int h = grid.Height;
            int burningSurfaceCount = 0;
            int scorchedSurfaceCount = 0;

            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < h; z++)
                {
                    float heat = grid.GetHeat(x, z);
                    if (heat >= burnThresh)
                    {
                        if (heat < 1.0f) burningSurfaceCount++;
                        else scorchedSurfaceCount++;
                    }
                }
            }

            _activeSurfaceFireCells = burningSurfaceCount;
            float effectiveFireScore = burningSurfaceCount > 0 ? (burningSurfaceCount + scorchedSurfaceCount * 0.45f) : 0f;
            _targetGlobalFireRatio = Mathf.Clamp01(effectiveFireScore / 12.0f);
        }

        private void UpdatePerimeterScorching(float scanDt, bool isRaining)
        {
            if (simulator == null || simulator.Grid == null) return;
            FireGrid grid = simulator.Grid;
            float burnThresh = tuning != null ? tuning.burningThreshold : 0.70f;

            int scorchedTotal = 0;
            for (int i = 0; i < _outerProps.Count; i++)
            {
                var prop = _outerProps[i];
                if (prop.transform == null) continue;

                float clampedX = Mathf.Clamp(prop.worldPos.x, 0f, 62f);
                float clampedZ = Mathf.Clamp(prop.worldPos.z, 0f, 62f);
                float distToGridSq = (prop.worldPos.x - clampedX) * (prop.worldPos.x - clampedX)
                                   + (prop.worldPos.z - clampedZ) * (prop.worldPos.z - clampedZ);

                float maxLocalHeat = 0f;
                Vector3 hottestCellPos = new Vector3(clampedX, 0f, clampedZ);

                if (distToGridSq <= 9.6f * 9.6f)
                {
                    int cx = Mathf.Clamp(Mathf.RoundToInt(clampedX / 2.0f), 0, 31);
                    int cz = Mathf.Clamp(Mathf.RoundToInt(clampedZ / 2.0f), 0, 31);

                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int gx = cx + dx;
                        if (gx < 0 || gx > 31) continue;
                        for (int dz = -2; dz <= 2; dz++)
                        {
                            int gz = cz + dz;
                            if (gz < 0 || gz > 31) continue;
                            float h = grid.GetHeat(gx, gz);
                            if (h >= burnThresh && h > maxLocalHeat)
                            {
                                Vector3 cellWorld = new Vector3(gx * 2f, 0f, gz * 2f);
                                float dSq = (prop.worldPos.x - cellWorld.x) * (prop.worldPos.x - cellWorld.x)
                                          + (prop.worldPos.z - cellWorld.z) * (prop.worldPos.z - cellWorld.z);
                                if (dSq <= 9.3f * 9.3f)
                                {
                                    maxLocalHeat = h;
                                    hottestCellPos = cellWorld;
                                }
                            }
                        }
                    }
                }

                prop.localFireHeat = isRaining ? 0f : maxLocalHeat;
                if (prop.localFireHeat >= burnThresh && prop.isLush)
                {
                    Vector3 push = prop.worldPos - hottestCellPos;
                    push.y = 0f;
                    if (push.sqrMagnitude > 0.01f) prop.pushAwayDir = push.normalized;

                    prop.scorchProgress = Mathf.Clamp01(prop.scorchProgress + scanDt * 0.55f);
                    ApplyPropScorchMaterialStage(prop);

                    // Only 1 subtle soft ember wisp occasionally from actively scorching outer trees
                    if (_scorchedEmberPS != null && !prop.isFernOrSmall && Random.value < 0.45f)
                    {
                        var ep = new ParticleSystem.EmitParams
                        {
                            position = prop.worldPos + new Vector3(Random.Range(-0.9f, 0.9f), Random.Range(2.0f, 3.8f), Random.Range(-0.9f, 0.9f)),
                            velocity = prop.pushAwayDir * Random.Range(0.9f, 1.8f) + Vector3.up * Random.Range(0.5f, 1.2f),
                            startSize = Random.Range(0.10f, 0.17f)
                        };
                        _scorchedEmberPS.Emit(ep, 1);
                    }
                }

                if (prop.visualScorchStage > 0) scorchedTotal++;
            }
            _scorchedOuterPropCount = scorchedTotal;
        }

        private void ApplyPropScorchMaterialStage(OuterPropEntry prop)
        {
            int targetStage = prop.scorchProgress >= 0.72f ? 2 : (prop.scorchProgress >= 0.28f ? 1 : 0);
            if (targetStage <= prop.visualScorchStage) return;
            prop.visualScorchStage = targetStage;

            Material targetMat = (targetStage == 2 && charredMaterial != null) ? charredMaterial : _wiltedCanopyMat;
            if (targetMat == null) return;

            for (int r = 0; r < prop.renderers.Length; r++)
            {
                Renderer rend = prop.renderers[r];
                if (rend == null) continue;
                var mats = rend.sharedMaterials;
                var updated = new Material[mats.Length];
                for (int m = 0; m < mats.Length; m++)
                {
                    if (targetStage == 2)
                    {
                        updated[m] = charredMaterial != null ? charredMaterial : targetMat;
                    }
                    else
                    {
                        string mn = mats[m] != null ? mats[m].name.ToLowerInvariant() : "";
                        bool isFoliage = mn.Contains("canopy") || mn.Contains("moss") || mn.Contains("leaf") || mn.Contains("sanctuary") || prop.isFernOrSmall;
                        updated[m] = isFoliage ? targetMat : mats[m];
                    }
                }
                rend.sharedMaterials = updated;
            }
        }

        private void UpdateWildfireAtmosphereShift(bool isRaining, bool isStormWarning)
        {
            if (!_capturedBaseAtmosphere) return;

            if (isRaining || isStormWarning)
            {
                float step = Time.deltaTime * 1.5f;
                float nextStart = Mathf.Lerp(RenderSettings.fogStartDistance, _baseFogStart, step);
                float nextEnd = Mathf.Lerp(RenderSettings.fogEndDistance, _baseFogEnd, step);
                Color nextFog = Color.Lerp(RenderSettings.fogColor, new Color(0.55f, 0.62f, 0.70f), step);
                if (Mathf.Abs(RenderSettings.fogStartDistance - nextStart) > 0.01f) RenderSettings.fogStartDistance = nextStart;
                if (Mathf.Abs(RenderSettings.fogEndDistance - nextEnd) > 0.01f) RenderSettings.fogEndDistance = nextEnd;
                if (!ColorsNearlyEqual(RenderSettings.fogColor, nextFog)) RenderSettings.fogColor = nextFog;
                return;
            }

            float maxPull = tuning != null ? tuning.outerMaxFogWildfirePull : 0.38f;
            float pull = Mathf.Clamp01(_smoothedFireRatio * maxPull);

            Color wildfireFogColor = new Color(0.62f, 0.46f, 0.34f, 1f);
            Color targetFog = Color.Lerp(_baseFogColor, wildfireFogColor, _smoothedFireRatio * 0.65f);
            float targetStart = Mathf.Lerp(_baseFogStart, 30.0f, pull);
            float targetEnd = Mathf.Lerp(_baseFogEnd, 68.0f, pull);

            if (!RenderSettings.fog) RenderSettings.fog = true;
            if (!ColorsNearlyEqual(RenderSettings.fogColor, targetFog)) RenderSettings.fogColor = targetFog;
            if (Mathf.Abs(RenderSettings.fogStartDistance - targetStart) > 0.01f) RenderSettings.fogStartDistance = targetStart;
            if (Mathf.Abs(RenderSettings.fogEndDistance - targetEnd) > 0.01f) RenderSettings.fogEndDistance = targetEnd;

            if (directionalLight != null)
            {
                Color wildfireSun = new Color(1.0f, 0.80f, 0.60f, 1f);
                Color targetSun = Color.Lerp(_baseLightColor, wildfireSun, _smoothedFireRatio * 0.20f);
                if (!ColorsNearlyEqual(directionalLight.color, targetSun))
                    directionalLight.color = targetSun;
            }
        }

        private static bool ColorsNearlyEqual(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.002f
                && Mathf.Abs(a.g - b.g) < 0.002f
                && Mathf.Abs(a.b - b.b) < 0.002f
                && Mathf.Abs(a.a - b.a) < 0.002f;
        }

        private void UpdateOuterPropWindAndHeatSway(Vector3 camFocus, bool isRaining, bool isStormWarning)
        {
            float baseDeg = tuning != null ? tuning.outerWindSwayDegrees : 2.8f;
            float stormMult = tuning != null ? tuning.outerStormSwayMultiplier : 1.65f;
            float fireMult = tuning != null ? tuning.outerFireThermalSwayMultiplier : 2.0f;

            float weatherMult = (isRaining || isStormWarning) ? stormMult : 1.0f;
            float baseSpeed = (isRaining || isStormWarning) ? 2.2f : 1.45f;
            float now = Time.time;

            for (int i = 0; i < _outerProps.Count; i++)
            {
                var p = _outerProps[i];
                if (p.transform == null) continue;
                if (!IsInsideExpandedViewport(p.worldPos, camFocus)) continue;

                bool nearFire = p.localFireHeat >= 0.70f;
                float mult = nearFire ? fireMult : weatherMult;
                float freq = nearFire ? 3.4f : baseSpeed;

                float gustWave = 0.7f + 0.3f * Mathf.Sin(now * 0.8f + p.worldPos.x * 0.10f - p.worldPos.z * 0.08f);
                float amp = baseDeg * mult * gustWave;
                if (!p.isLush && !nearFire) amp *= 0.45f;
                if (p.isFernOrSmall) amp *= 1.25f;

                float swX = Mathf.Sin(now * freq + p.phase) * amp;
                float swZ = Mathf.Cos(now * (freq * 0.85f) + p.phase * 1.3f) * (amp * 0.75f);

                if (nearFire)
                {
                    swX += p.pushAwayDir.z * 2.5f;
                    swZ -= p.pushAwayDir.x * 2.5f;
                }

                p.transform.rotation = Quaternion.Euler(swX, 0f, swZ) * p.initialRotation;
            }
        }

        private void EmitViewportOuterParticles(float dt, bool isRaining, bool isStormWarning)
        {
            float leafRate = tuning != null ? tuning.outerLeafEmissionRate : 4.5f;
            float fireflyRate = tuning != null ? tuning.outerFireflyEmissionRate : 2.5f;
            float hazeRate = tuning != null ? tuning.outerHorizonHazeRate : 2.5f;
            float smokeWallMax = tuning != null ? tuning.outerWildfireSmokeWallRate : 5.5f;

            if (isRaining)
            {
                fireflyRate = 0f;
                hazeRate *= 0.2f;
                leafRate *= 1.3f;
            }
            else if (isStormWarning)
            {
                fireflyRate *= 0.3f;
                leafRate *= 1.35f;
            }
            else
            {
                fireflyRate *= Mathf.Clamp01(1f - _smoothedFireRatio * 1.2f);
                leafRate *= (1f + _smoothedFireRatio * 0.4f);
            }

            // 1. Sparse Natural Falling Leaves & Soft Motes (strictly outside playable 0..62m!)
            if (_visLushIdx.Count > 0)
            {
                if (_leafPS != null)
                {
                    _leafAccum += leafRate * dt;
                    int c = Mathf.Min(2, Mathf.FloorToInt(_leafAccum));
                    _leafAccum -= c;
                    for (int i = 0; i < c; i++)
                    {
                        Vector3 a = _lushTreeAnchors[_visLushIdx[Random.Range(0, _visLushIdx.Count)]];
                        Vector3 spawnPos = ClampOutsidePlayableGrid(a + new Vector3(Random.Range(-1.4f, 1.4f), Random.Range(2.4f, 4.4f), Random.Range(-1.4f, 1.4f)));
                        bool fieryMood = _smoothedFireRatio > 0.4f && Random.value < _smoothedFireRatio;
                        Color leafCol = fieryMood
                            ? Color.Lerp(new Color(0.76f, 0.42f, 0.16f, 1f), new Color(0.32f, 0.24f, 0.18f, 1f), Random.value * 0.5f)
                            : Color.Lerp(new Color(0.55f, 0.78f, 0.26f, 1f), new Color(0.86f, 0.74f, 0.24f, 1f), Random.value);

                        var p = new ParticleSystem.EmitParams
                        {
                            position = spawnPos,
                            velocity = new Vector3(Random.Range(-0.25f, 0.35f), Random.Range(-0.75f, -0.35f), Random.Range(-0.35f, 0.25f)),
                            startSize = Random.Range(0.22f, 0.35f),
                            startColor = leafCol
                        };
                        _leafPS.Emit(p, 1);
                    }
                }

                if (_fireflyPS != null && fireflyRate > 0.05f)
                {
                    _fireflyAccum += fireflyRate * dt;
                    int c = Mathf.Min(2, Mathf.FloorToInt(_fireflyAccum));
                    _fireflyAccum -= c;
                    for (int i = 0; i < c; i++)
                    {
                        Vector3 a = _lushTreeAnchors[_visLushIdx[Random.Range(0, _visLushIdx.Count)]];
                        Vector3 spawnPos = ClampOutsidePlayableGrid(a + new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(0.8f, 2.2f), Random.Range(-1.6f, 1.6f)));
                        var p = new ParticleSystem.EmitParams
                        {
                            position = spawnPos,
                            velocity = new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.05f, 0.22f), Random.Range(-0.25f, 0.25f)),
                            startSize = Random.Range(0.13f, 0.21f)
                        };
                        _fireflyPS.Emit(p, 1);
                    }
                }
            }

            // 2. Subtle Northeast Horizon Drought Haze
            if (_visBurntIdx.Count > 0 && _horizonHazePS != null)
            {
                _hazeAccum += hazeRate * dt;
                int c = Mathf.Min(2, Mathf.FloorToInt(_hazeAccum));
                _hazeAccum -= c;
                for (int i = 0; i < c; i++)
                {
                    Vector3 a = _burntHorizonAnchors[_visBurntIdx[Random.Range(0, _visBurntIdx.Count)]];
                    var p = new ParticleSystem.EmitParams
                    {
                        position = ClampOutsidePlayableGrid(a + new Vector3(Random.Range(-2.0f, 2.0f), Random.Range(0.8f, 1.6f), Random.Range(-2.0f, 2.0f))),
                        velocity = new Vector3(Random.Range(0.5f, 1.0f), Random.Range(-0.02f, 0.05f), Random.Range(-0.7f, -0.3f)),
                        startSize = Random.Range(4.0f, 6.2f)
                    };
                    _horizonHazePS.Emit(p, 1);
                }
            }

            // 3. Grounded Outer Wildfire Drift Smoke (only in deep outer forest when surface fire spreads)
            if (!isRaining && _smoothedFireRatio > 0.08f && _visSmokeIdx.Count > 0 && _wildfireSmokeWallPS != null)
            {
                _smokeWallAccum += (smokeWallMax * _smoothedFireRatio) * dt;
                int c = Mathf.Min(2, Mathf.FloorToInt(_smokeWallAccum));
                _smokeWallAccum -= c;
                for (int i = 0; i < c; i++)
                {
                    Vector3 a = _outerSmokeAnchors[_visSmokeIdx[Random.Range(0, _visSmokeIdx.Count)]];
                    var p = new ParticleSystem.EmitParams
                    {
                        position = ClampOutsidePlayableGrid(a + new Vector3(Random.Range(-1.8f, 1.8f), Random.Range(1.2f, 2.6f), Random.Range(-1.8f, 1.8f))),
                        velocity = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.25f, 0.65f), Random.Range(-0.6f, 0.4f)),
                        startSize = Random.Range(3.8f, 6.2f)
                    };
                    _wildfireSmokeWallPS.Emit(p, 1);
                }
            }

            // 4. Clean Light River Mouth Ripples & Subtle Mist
            if (_visRiverIdx.Count > 0)
            {
                float riverRate = isRaining ? 7.5f : 3.8f;
                _riverAccum += riverRate * dt;
                int c = Mathf.Min(2, Mathf.FloorToInt(_riverAccum));
                _riverAccum -= c;
                for (int i = 0; i < c; i++)
                {
                    Vector3 a = _riverExtAnchors[_visRiverIdx[Random.Range(0, _visRiverIdx.Count)]];
                    float waterY = Mathf.Max(0.05f, a.y + 0.18f);

                    if (_riverRipplePS != null)
                    {
                        var rp = new ParticleSystem.EmitParams
                        {
                            position = new Vector3(a.x + Random.Range(-0.75f, 0.75f), waterY, a.z + Random.Range(-0.75f, 0.75f)),
                            velocity = Vector3.zero,
                            startSize = Random.Range(0.55f, 0.95f)
                        };
                        _riverRipplePS.Emit(rp, 1);
                    }

                    if (_riverMistPS != null && Random.value < 0.35f)
                    {
                        var mp = new ParticleSystem.EmitParams
                        {
                            position = new Vector3(a.x + Random.Range(-0.8f, 0.8f), waterY + 0.2f, a.z + Random.Range(-0.8f, 0.8f)),
                            velocity = new Vector3(Random.Range(-0.15f, 0.15f), 0.06f, -0.65f),
                            startSize = Random.Range(1.6f, 2.4f)
                        };
                        _riverMistPS.Emit(mp, 1);
                    }
                }
            }
        }
    }
}
