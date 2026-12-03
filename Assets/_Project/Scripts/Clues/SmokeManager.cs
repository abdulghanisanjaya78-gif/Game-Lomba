using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Player;
using ApiDiBawahTanah.Audio;

namespace ApiDiBawahTanah.Clues
{
    /// <summary>
    /// Underground peat fire smoke, surface blowout geyser, & open flame VFX manager (100% GDD compliant):
    /// - Membara (0.20..0.69): Subtle grey smoke clues within player visibility radius only (no sparks/flames).
    /// - Surface Ignition Event (OnCellIgnitedVisible at >= 0.70): Dramatic flame blowout + glowing peat clods + short camera trauma shake (GDD 14).
    /// - Terbakar (0.70..0.99): Continuous open flames, rising ember cinders, and thick smoke visible across map.
    /// - Hangus (1.00): Lingering thin charcoal wisps.
    /// </summary>
    public class SmokeManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private FireSimulator simulator;
        [SerializeField] private float cellSize = 2.0f;

        [Header("Materials")]
        [SerializeField] private Material smokeMaterial;
        [SerializeField] private Material flameMaterial;
        [SerializeField] private Material sparkMaterial;
        [SerializeField] private Material dirtClodMaterial;

        [Header("Emission Settings (GDD 10.8 & 14)")]
        [Tooltip("Pengali probabilitas kemunculan asap per detik pada sel Membara")]
        [SerializeField] private float smokeProbabilityMultiplier = 3.2f;
        [SerializeField] private float checkInterval = 0.2f;

        private ParticleSystem _smokePS;
        private ParticleSystem _flamePS;
        private ParticleSystem _emberSparkPS;
        private ParticleSystem _peatClodPS;
        private Camera _mainCam;
        private float _timer = 0f;

        private void Awake()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            _mainCam = Camera.main;
            LoadDefaultMaterialsIfNull();
            SetupParticleSystems();
        }

        private void OnEnable()
        {
            GameEvents.OnCellIgnitedVisible += HandleCellIgnitedVisible;
            GameEvents.OnLevelStarted += HandleLevelStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnCellIgnitedVisible -= HandleCellIgnitedVisible;
            GameEvents.OnLevelStarted -= HandleLevelStarted;
        }

        private void HandleLevelStarted()
        {
            _timer = 0f;
            if (_smokePS != null) _smokePS.Clear();
            if (_flamePS != null) _flamePS.Clear();
            if (_emberSparkPS != null) _emberSparkPS.Clear();
            if (_peatClodPS != null) _peatClodPS.Clear();
        }

        private void LoadDefaultMaterialsIfNull()
        {
            var reg = RuntimeAssetRegistry.Instance;
            if (reg != null)
            {
                if (smokeMaterial == null) smokeMaterial = reg.matSmokeParticle;
                if (flameMaterial == null) flameMaterial = reg.matFlameParticle;
                if (dirtClodMaterial == null) dirtClodMaterial = reg.matDirtParticle;
            }
#if UNITY_EDITOR
            if (smokeMaterial == null)
                smokeMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SmokeParticle.mat");
            if (flameMaterial == null)
                flameMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_FlameParticle.mat");
#endif
            if (sparkMaterial == null || sparkMaterial.name.Contains("EmberSpark"))
            {
                Material baseMat = reg != null ? (reg.matEmberGlow != null ? reg.matEmberGlow : reg.matSteamParticle) : null;
#if UNITY_EDITOR
                if (baseMat == null)
                {
                    baseMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_EmberGlow.mat")
                           ?? UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SteamParticle.mat");
                }
#endif
                if (baseMat == null) baseMat = flameMaterial != null ? flameMaterial : smokeMaterial;
                if (baseMat != null)
                {
                    sparkMaterial = new Material(baseMat) { name = "Runtime_SoftSparkOrb" };
                    var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                    for (int y = 0; y < 32; y++)
                    {
                        float ny = (y / 31f) * 2f - 1f;
                        for (int x = 0; x < 32; x++)
                        {
                            float nx = (x / 31f) * 2f - 1f;
                            float r = Mathf.Sqrt(nx * nx + ny * ny);
                            float a = Mathf.Pow(Mathf.Clamp01(1f - r), 1.8f);
                            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                        }
                    }
                    tex.Apply(false, true);
                    if (sparkMaterial.HasProperty("_BaseMap")) sparkMaterial.SetTexture("_BaseMap", tex);
                    sparkMaterial.mainTexture = tex;
                }
            }
#if UNITY_EDITOR
            if (dirtClodMaterial == null)
                dirtClodMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_DirtParticle.mat");
#endif
            if (sparkMaterial == null) sparkMaterial = flameMaterial;
            if (dirtClodMaterial == null) dirtClodMaterial = smokeMaterial;
        }

        private void Update()
        {
            if (simulator == null || simulator.Grid == null || !simulator.IsRunning) return;

            _timer += Time.deltaTime;
            if (_timer >= checkInterval)
            {
                EmitCluesForGrid(_timer);
                _timer = 0f;
            }
        }

        private void SetupParticleSystems()
        {
            // 1. Stylized Volumetric Smoke Clouds
            var smokeObj = new GameObject("VFX_Smoke_Emitter");
            smokeObj.transform.SetParent(transform);
            smokeObj.transform.localPosition = Vector3.zero;

            _smokePS = smokeObj.AddComponent<ParticleSystem>();
            var smokeMain = _smokePS.main;
            smokeMain.loop = false;
            smokeMain.playOnAwake = false;
            smokeMain.simulationSpace = ParticleSystemSimulationSpace.World;
            smokeMain.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            smokeMain.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.4f);
            smokeMain.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
            smokeMain.startColor = new Color(0.75f, 0.72f, 0.68f, 0.85f);
            smokeMain.gravityModifier = -0.06f;

            var smokeEmission = _smokePS.emission; smokeEmission.enabled = false;
            var smokeShape = _smokePS.shape; smokeShape.enabled = false;

            var smokeRot = _smokePS.rotationOverLifetime;
            smokeRot.enabled = true;
            smokeRot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);

            var smokeColorLifetime = _smokePS.colorOverLifetime;
            smokeColorLifetime.enabled = true;
            Gradient smokeGrad = new Gradient();
            smokeGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.82f, 0.78f, 0.72f), 0f), new GradientColorKey(new Color(0.38f, 0.34f, 0.30f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.15f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0f, 1f) }
            );
            smokeColorLifetime.color = smokeGrad;

            var smokeSizeLifetime = _smokePS.sizeOverLifetime;
            smokeSizeLifetime.enabled = true;
            smokeSizeLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 3.0f));

            var smokeRend = smokeObj.GetComponent<ParticleSystemRenderer>();
            smokeRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (smokeMaterial != null) smokeRend.sharedMaterial = smokeMaterial;

            // 2. Open Wildfire Ember Sparks
            var sparkObj = new GameObject("VFX_Ember_Sparks_Emitter");
            sparkObj.transform.SetParent(transform);
            sparkObj.transform.localPosition = Vector3.zero;

            _emberSparkPS = sparkObj.AddComponent<ParticleSystem>();
            var sparkMain = _emberSparkPS.main;
            sparkMain.loop = false;
            sparkMain.playOnAwake = false;
            sparkMain.simulationSpace = ParticleSystemSimulationSpace.World;
            sparkMain.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            sparkMain.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.4f);
            sparkMain.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.18f);
            sparkMain.startColor = new Color(1.0f, 0.75f, 0.20f, 1.0f);
            sparkMain.gravityModifier = -0.05f;

            var sparkEmission = _emberSparkPS.emission; sparkEmission.enabled = false;
            var sparkShape = _emberSparkPS.shape; sparkShape.enabled = false;

            var sparkColor = _emberSparkPS.colorOverLifetime;
            sparkColor.enabled = true;
            Gradient sparkGrad = new Gradient();
            sparkGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(1f, 0.9f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0f), new GradientAlphaKey(0.9f, 0.7f), new GradientAlphaKey(0f, 1f) }
            );
            sparkColor.color = sparkGrad;

            var sparkSize = _emberSparkPS.sizeOverLifetime;
            sparkSize.enabled = true;
            sparkSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1.0f, 1f, 0.25f));

            var sparkRend = sparkObj.GetComponent<ParticleSystemRenderer>();
            sparkRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (sparkMaterial != null) sparkRend.sharedMaterial = sparkMaterial;

            // 3. Flame / Surface Breach Emitter (Stylized Teardrop Tongues + Hot Golden Core)
            var flameObj = new GameObject("VFX_Flame_Breach_Emitter");
            flameObj.transform.SetParent(transform);
            flameObj.transform.localPosition = Vector3.zero;

            _flamePS = flameObj.AddComponent<ParticleSystem>();
            var flameMain = _flamePS.main;
            flameMain.loop = false;
            flameMain.playOnAwake = false;
            flameMain.simulationSpace = ParticleSystemSimulationSpace.World;
            flameMain.startLifetime = new ParticleSystem.MinMaxCurve(0.48f, 0.88f);
            flameMain.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 1.65f);
            flameMain.startSize = new ParticleSystem.MinMaxCurve(1.15f, 1.90f);
            flameMain.startRotation = new ParticleSystem.MinMaxCurve(-0.28f, 0.28f);
            flameMain.startColor = Color.white;
            flameMain.gravityModifier = -0.18f;

            var flameEmission = _flamePS.emission; flameEmission.enabled = false;
            var flameShape = _flamePS.shape; flameShape.enabled = false;

            var flameSizeLifetime = _flamePS.sizeOverLifetime;
            flameSizeLifetime.enabled = true;
            AnimationCurve flameTapering = new AnimationCurve(
                new Keyframe(0.0f, 0.68f),
                new Keyframe(0.25f, 1.12f),
                new Keyframe(0.75f, 0.55f),
                new Keyframe(1.0f, 0.12f)
            );
            flameSizeLifetime.size = new ParticleSystem.MinMaxCurve(1f, flameTapering);

            var flameNoise = _flamePS.noise;
            flameNoise.enabled = true;
            flameNoise.strength = 0.32f;
            flameNoise.frequency = 1.8f;
            flameNoise.scrollSpeed = 1.5f;

            var flameColorLifetime = _flamePS.colorOverLifetime;
            flameColorLifetime.enabled = true;
            Gradient flameGrad = new Gradient();
            flameGrad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(new Color(1.0f, 0.96f, 0.56f), 0.0f),  // Pangkal bawah: kuning-putih paling panas
                    new GradientColorKey(new Color(1.0f, 0.54f, 0.10f), 0.42f), // Tengah: oranye menyala
                    new GradientColorKey(new Color(0.88f, 0.20f, 0.03f), 0.88f) // Ujung atas: merah bara
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0.82f, 0.0f),
                    new GradientAlphaKey(0.92f, 0.22f),
                    new GradientAlphaKey(0.65f, 0.60f),
                    new GradientAlphaKey(0.0f, 1.0f)
                }
            );
            flameColorLifetime.color = flameGrad;

            var flameRend = flameObj.GetComponent<ParticleSystemRenderer>();
            flameRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (flameMaterial != null) flameRend.sharedMaterial = flameMaterial;
            else if (sparkMaterial != null) flameRend.sharedMaterial = sparkMaterial;

            // 4. Blowout Peat Clods (erupting soil chunks when fire breaches surface)
            var clodObj = new GameObject("VFX_Blowout_PeatClods");
            clodObj.transform.SetParent(transform);
            clodObj.transform.localPosition = Vector3.zero;

            _peatClodPS = clodObj.AddComponent<ParticleSystem>();
            var clodMain = _peatClodPS.main;
            clodMain.loop = false;
            clodMain.playOnAwake = false;
            clodMain.simulationSpace = ParticleSystemSimulationSpace.World;
            clodMain.startLifetime = new ParticleSystem.MinMaxCurve(0.50f, 0.95f);
            clodMain.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5.5f);
            clodMain.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
            clodMain.startColor = new Color(0.32f, 0.20f, 0.12f, 1.0f);
            clodMain.gravityModifier = 1.35f;

            var clodEm = _peatClodPS.emission; clodEm.enabled = false;
            var clodSh = _peatClodPS.shape; clodSh.enabled = false;

            var clodRend = clodObj.GetComponent<ParticleSystemRenderer>();
            clodRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (dirtClodMaterial != null) clodRend.sharedMaterial = dirtClodMaterial;
        }

        private void HandleCellIgnitedVisible(GridCoord coord)
        {
            var tuning = simulator != null ? simulator.Tuning : null;
            float igniteTrauma = tuning != null ? tuning.surfaceIgniteTrauma : 0.24f;
            float maxShakeDist = tuning != null ? tuning.vfxShakeMaxDistance : 24.0f;

            Vector3 centerPos = new Vector3(coord.x * cellSize, 0.12f, coord.z * cellSize);

            // 1. Sudden Vertical Geyser Flame Column
            if (_flamePS != null)
            {
                for (int i = 0; i < 16; i++)
                {
                    var p = new ParticleSystem.EmitParams
                    {
                        position = centerPos + new Vector3(Random.Range(-0.45f, 0.45f), 0.05f, Random.Range(-0.45f, 0.45f)),
                        velocity = new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(2.8f, 5.6f), Random.Range(-0.8f, 0.8f)),
                        startSize = Random.Range(0.75f, 1.45f),
                        startLifetime = Random.Range(0.50f, 0.95f)
                    };
                    _flamePS.Emit(p, 1);
                }
            }

            // 2. Erupting Peat Clods & Glowing Sparks
            if (_peatClodPS != null)
            {
                for (int i = 0; i < 12; i++)
                {
                    var p = new ParticleSystem.EmitParams
                    {
                        position = centerPos + new Vector3(Random.Range(-0.3f, 0.3f), 0.08f, Random.Range(-0.3f, 0.3f)),
                        velocity = new Vector3(Random.Range(-2.6f, 2.6f), Random.Range(2.6f, 5.4f), Random.Range(-2.6f, 2.6f)),
                        startSize = Random.Range(0.18f, 0.36f),
                        startLifetime = Random.Range(0.50f, 0.90f)
                    };
                    _peatClodPS.Emit(p, 1);
                }
            }

            if (_emberSparkPS != null)
            {
                for (int i = 0; i < 18; i++)
                {
                    var p = new ParticleSystem.EmitParams
                    {
                        position = centerPos + Vector3.up * 0.15f,
                        velocity = new Vector3(Random.Range(-2.2f, 2.2f), Random.Range(2.2f, 4.8f), Random.Range(-2.2f, 2.2f)),
                        startSize = Random.Range(0.18f, 0.36f),
                        startLifetime = Random.Range(0.9f, 1.8f)
                    };
                    _emberSparkPS.Emit(p, 1);
                }
            }

            // 3. Dark Smoke Shockwave Ring
            if (_smokePS != null)
            {
                for (int i = 0; i < 8; i++)
                {
                    float ang = i * (360f / 8f) * Mathf.Deg2Rad;
                    var p = new ParticleSystem.EmitParams
                    {
                        position = centerPos + new Vector3(Mathf.Cos(ang) * 0.25f, 0.12f, Mathf.Sin(ang) * 0.25f),
                        velocity = new Vector3(Mathf.Cos(ang) * 1.4f, Random.Range(1.2f, 2.2f), Mathf.Sin(ang) * 1.4f),
                        startSize = Random.Range(1.1f, 2.0f),
                        startLifetime = Random.Range(1.6f, 2.6f)
                    };
                    _smokePS.Emit(p, 1);
                }
            }

            // 4. GDD 14 Line 465: Brief Camera Shake & Blowout SFX when fire breaches surface
            CameraFollow.Instance?.AddTraumaAtPosition(centerPos, igniteTrauma, maxShakeDist);
            AudioManager.Instance?.PlaySurfaceBlowoutSFX(centerPos, maxShakeDist);
        }

        private void EmitCluesForGrid(float dt)
        {
            var grid = simulator.Grid;
            int width = grid.Width;
            int height = grid.Height;
            var tuning = simulator.Tuning;
            float smolderingThreshold = tuning != null ? tuning.smolderingThreshold : 0.20f;
            float burningThreshold = tuning != null ? tuning.burningThreshold : 0.70f;
            float scorchedThreshold = tuning != null ? tuning.scorchedThreshold : 1.00f;

            if (_mainCam == null) _mainCam = Camera.main;
            Vector3 playerPos = Vector3.zero;
            bool hasPlayer = false;
            if (CameraFollow.Instance != null && _mainCam != null)
            {
                playerPos = _mainCam.transform.position - new Vector3(0f, 13.5f, -9.0f);
                hasPlayer = true;
            }

            // Count burning cells for dynamic visibility radius (GDD 10.8: lerp(14m, 7m, burningCount / 40))
            int burningCount = 0;
            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    float h = grid.GetHeat(x, z);
                    if (h >= burningThreshold && h < scorchedThreshold) burningCount++;
                }
            }
            float clueVisibilityRadius = Mathf.Lerp(16f, 8.5f, Mathf.Clamp01(burningCount / 40f));
            float clueVisSq = clueVisibilityRadius * clueVisibilityRadius;

            int activeFlameEmitters = 0;
            int activeSmokeEmitters = 0;

            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    CellType type = grid.GetCellType(x, z);
                    if (type == CellType.Canal || type == CellType.Trench || type == CellType.Obstacle) continue;

                    float heat = grid.GetHeat(x, z);
                    if (heat < smolderingThreshold) continue;

                    Vector3 cellWorld = new Vector3(x * cellSize, 0.12f, z * cellSize);
                    bool isBurnt = (heat >= scorchedThreshold) || (grid.GetHeatStatus(x, z) == CellHeatStatus.Scorched);

                    // 0. Burnt Charcoal Lingering Wisps + Kerak Arang Pecah (sparks & crack-steam while washing)
                    if (isBurnt)
                    {
                        float wash = grid.GetScorchWashProgress(x, z);
                        if (wash > 0.01f)
                        {
                            if (Random.value < 0.70f)
                            {
                                var sparkParams = new ParticleSystem.EmitParams
                                {
                                    position = cellWorld + new Vector3(Random.Range(-0.4f, 0.4f), 0.06f, Random.Range(-0.4f, 0.4f)),
                                    velocity = new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(1.6f, 3.0f), Random.Range(-0.8f, 0.8f)),
                                    startSize = Random.Range(0.11f, 0.21f),
                                    startLifetime = Random.Range(0.9f, 1.6f)
                                };
                                _emberSparkPS.Emit(sparkParams, Random.Range(2, 4));
                            }
                            if (activeSmokeEmitters < 60 && Random.value < 0.55f)
                            {
                                var emitParams = new ParticleSystem.EmitParams
                                {
                                    position = cellWorld + new Vector3(Random.Range(-0.35f, 0.35f), 0.04f, Random.Range(-0.35f, 0.35f)),
                                    velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1.1f, 2.1f), Random.Range(-0.3f, 0.3f)),
                                    startSize = Random.Range(0.9f, 1.55f),
                                    startLifetime = Random.Range(1.2f, 2.0f)
                                };
                                _smokePS.Emit(emitParams, 1);
                                activeSmokeEmitters++;
                            }
                        }
                        else if (activeSmokeEmitters < 60 && Random.value < 0.15f * dt * 4.0f)
                        {
                            var emitParams = new ParticleSystem.EmitParams
                            {
                                position = cellWorld + new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.4f, 0.4f)),
                                velocity = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.5f, 1.0f), Random.Range(-0.2f, 0.2f)),
                                startSize = Random.Range(0.6f, 1.15f),
                                startLifetime = Random.Range(1.7f, 2.5f)
                            };
                            _smokePS.Emit(emitParams, 1);
                            activeSmokeEmitters++;
                        }
                        continue;
                    }

                    // 1. Open Surface Fire (GDD 10.2 & 10.8: heat >= 0.70 — ALWAYS visible across map!)
                    if (heat >= burningThreshold)
                    {
                        if (activeFlameEmitters < 45)
                        {
                            activeFlameEmitters++;
                            int flameBurst = heat > 0.85f ? 7 : 5;
                            for (int f = 0; f < flameBurst; f++)
                            {
                                bool isHotCore = (f < 2);
                                var flameParams = new ParticleSystem.EmitParams
                                {
                                    position = cellWorld + new Vector3(
                                        Random.Range(isHotCore ? -0.24f : -0.55f, isHotCore ? 0.24f : 0.55f),
                                        isHotCore ? 0.08f : 0.12f,
                                        Random.Range(isHotCore ? -0.24f : -0.55f, isHotCore ? 0.24f : 0.55f)),
                                    velocity = new Vector3(Random.Range(-0.20f, 0.20f), Random.Range(1.0f, 1.9f), Random.Range(-0.20f, 0.20f)),
                                    startSize = isHotCore ? Random.Range(0.90f, 1.30f) : Random.Range(1.20f, 1.85f),
                                    startColor = isHotCore ? new Color(1.0f, 0.98f, 0.80f, 1.0f) : new Color(1.0f, 0.88f, 0.65f, 0.92f)
                                };
                                _flamePS.Emit(flameParams, 1);
                            }

                            if (Random.value < 0.65f)
                            {
                                var sparkParams = new ParticleSystem.EmitParams
                                {
                                    position = cellWorld + new Vector3(Random.Range(-0.45f, 0.45f), 0.05f, Random.Range(-0.45f, 0.45f)),
                                    velocity = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(1.4f, 2.8f), Random.Range(-0.5f, 0.5f)),
                                    startSize = Random.Range(0.09f, 0.18f),
                                    startLifetime = Random.Range(1.4f, 2.5f)
                                };
                                _emberSparkPS.Emit(sparkParams, Random.Range(1, 3));
                            }

                            if (Random.value < 0.55f)
                            {
                                var smokeParams = new ParticleSystem.EmitParams
                                {
                                    position = cellWorld + new Vector3(Random.Range(-0.4f, 0.4f), 0.1f, Random.Range(-0.4f, 0.4f)),
                                    velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1.1f, 2.0f), Random.Range(-0.3f, 0.3f)),
                                    startSize = Random.Range(1.1f, 1.9f),
                                    startLifetime = Random.Range(2.0f, 3.0f)
                                };
                                _smokePS.Emit(smokeParams, 1);
                            }
                        }
                        continue;
                    }

                    // 2. Hidden Smoldering Smoke Clue (GDD 10.8: 0.25 <= heat < 0.70, ONLY inside visibility radius!)
                    if (heat >= 0.25f && activeSmokeEmitters < 60)
                    {
                        if (hasPlayer)
                        {
                            float dx = cellWorld.x - playerPos.x;
                            float dz = cellWorld.z - playerPos.z;
                            if ((dx * dx + dz * dz) > clueVisSq) continue;
                        }

                        float prob = (heat * smokeProbabilityMultiplier) * dt;
                        if (Random.value < prob)
                        {
                            var emitParams = new ParticleSystem.EmitParams
                            {
                                position = cellWorld + new Vector3(Random.Range(-0.4f, 0.4f), 0.03f, Random.Range(-0.4f, 0.4f)),
                                velocity = new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(0.75f, 1.55f), Random.Range(-0.22f, 0.22f)),
                                startSize = Mathf.Lerp(0.65f, 1.35f, (heat - 0.25f) / 0.45f),
                                startLifetime = Mathf.Lerp(1.8f, 2.8f, (heat - 0.25f) / 0.45f)
                            };
                            _smokePS.Emit(emitParams, 1);
                            activeSmokeEmitters++;
                        }
                    }
                }
            }
        }
    }
}
