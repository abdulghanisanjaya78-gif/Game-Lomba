using UnityEngine;
using ApiDiBawahTanah.Fire;

namespace ApiDiBawahTanah.Clues
{
    /// <summary>
    /// Screen-space camera-relative ambient ash flakes and floating wildfire cinders.
    /// Scales emission rate smoothly as underground/surface fire spreads across the peatland map.
    /// </summary>
    public class AmbientAshVFX : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private FireSimulator simulator;
        [SerializeField] private Camera targetCamera;

        [Header("Materials")]
        [SerializeField] private Material ashMaterial;
        [SerializeField] private Material cinderMaterial;

        [Header("Dynamic Emission Settings")]
        [SerializeField] private float minAshRate = 8f;     // Sparse flakes during quiet early game
        [SerializeField] private float maxAshRate = 75f;    // Dense drifting ash during critical fire storm
        [SerializeField] private float minCinderRate = 0f;  // Zero phantom cinders when no open fires exist
        [SerializeField] private float maxCinderRate = 20f; // Shower of hot embers in the wind during inferno
        [SerializeField] private float smoothSpeed = 2.5f;

        [Header("Wind Direction")]
        [SerializeField] private Vector3 windVelocity = new Vector3(2.4f, -0.8f, -1.6f);

        private ParticleSystem _ashPS;
        private ParticleSystem _cinderPS;
        private float _currentAshRate;
        private float _currentCinderRate;
        private float _targetAshRate;
        private float _targetCinderRate;
        private float _checkTimer = 0f;

        private void Awake()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (targetCamera == null) targetCamera = Camera.main;

            LoadMaterialsIfNull();
            SetupParticleSystems();

            _currentAshRate = minAshRate;
            _currentCinderRate = minCinderRate;
            _targetAshRate = minAshRate;
            _targetCinderRate = minCinderRate;
        }

        private void LoadMaterialsIfNull()
        {
            var reg = Core.RuntimeAssetRegistry.Instance;
            if (reg != null && ashMaterial == null) ashMaterial = reg.matSmokeParticle;
#if UNITY_EDITOR
            if (ashMaterial == null)
                ashMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SmokeParticle.mat");
#endif
            if (cinderMaterial == null || cinderMaterial.name.Contains("EmberSpark"))
            {
                Material baseMat = reg != null ? (reg.matEmberGlow != null ? reg.matEmberGlow : reg.matSteamParticle) : null;
#if UNITY_EDITOR
                if (baseMat == null)
                {
                    baseMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_EmberGlow.mat")
                           ?? UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SteamParticle.mat");
                }
#endif
                if (baseMat == null) baseMat = ashMaterial;
                if (baseMat != null)
                {
                    cinderMaterial = new Material(baseMat) { name = "Runtime_SoftCinderOrb" };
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
                    if (cinderMaterial.HasProperty("_BaseMap")) cinderMaterial.SetTexture("_BaseMap", tex);
                    cinderMaterial.mainTexture = tex;
                }
            }
            if (cinderMaterial == null) cinderMaterial = ashMaterial;
        }

        private void SetupParticleSystems()
        {
            // ─── 1. Ash Flakes Particle System (Tumbling Charcoal/Grey Flakes) ───
            var ashObj = new GameObject("VFX_Ambient_AshFlakes");
            ashObj.transform.SetParent(transform);
            ashObj.transform.localPosition = Vector3.zero;

            _ashPS = ashObj.AddComponent<ParticleSystem>();
            var ashMain = _ashPS.main;
            ashMain.loop = true;
            ashMain.playOnAwake = true;
            ashMain.simulationSpace = ParticleSystemSimulationSpace.World;
            ashMain.maxParticles = 500;
            ashMain.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
            ashMain.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.2f);
            ashMain.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
            ashMain.startColor = new Color(0.28f, 0.28f, 0.30f, 0.70f); // Dark ash grey

            var ashEmission = _ashPS.emission;
            ashEmission.enabled = true;
            ashEmission.rateOverTime = minAshRate;

            var ashShape = _ashPS.shape;
            ashShape.enabled = true;
            ashShape.shapeType = ParticleSystemShapeType.Box;
            ashShape.scale = new Vector3(32f, 10f, 24f);

            var ashVel = _ashPS.velocityOverLifetime;
            ashVel.enabled = true;
            ashVel.space = ParticleSystemSimulationSpace.World;
            ashVel.x = new ParticleSystem.MinMaxCurve(windVelocity.x - 0.5f, windVelocity.x + 0.5f);
            ashVel.y = new ParticleSystem.MinMaxCurve(windVelocity.y - 0.4f, windVelocity.y + 0.4f);
            ashVel.z = new ParticleSystem.MinMaxCurve(windVelocity.z - 0.5f, windVelocity.z + 0.5f);

            var ashNoise = _ashPS.noise;
            ashNoise.enabled = true;
            ashNoise.strength = 0.45f;
            ashNoise.frequency = 0.35f;
            ashNoise.scrollSpeed = 0.8f;

            var ashRot = _ashPS.rotationOverLifetime;
            ashRot.enabled = true;
            ashRot.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);

            var ashColor = _ashPS.colorOverLifetime;
            ashColor.enabled = true;
            Gradient ashGrad = new Gradient();
            ashGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.35f, 0.35f, 0.38f), 0f), new GradientColorKey(new Color(0.18f, 0.18f, 0.20f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.2f), new GradientAlphaKey(0.70f, 0.8f), new GradientAlphaKey(0f, 1f) }
            );
            ashColor.color = ashGrad;

            var ashRend = ashObj.GetComponent<ParticleSystemRenderer>();
            ashRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (ashMaterial != null) ashRend.sharedMaterial = ashMaterial;

            // ─── 2. Glowing Cinders (Drifting Golden-Orange Micro Embers) ───
            var cinderObj = new GameObject("VFX_Ambient_GlowingCinders");
            cinderObj.transform.SetParent(transform);
            cinderObj.transform.localPosition = Vector3.zero;

            _cinderPS = cinderObj.AddComponent<ParticleSystem>();
            var cinderMain = _cinderPS.main;
            cinderMain.loop = true;
            cinderMain.playOnAwake = true;
            cinderMain.simulationSpace = ParticleSystemSimulationSpace.World;
            cinderMain.maxParticles = 300;
            cinderMain.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 4.8f);
            cinderMain.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.6f);
            cinderMain.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            cinderMain.startColor = new Color(1.0f, 0.65f, 0.15f, 0.95f); // Amber gold ember

            var cinderEmission = _cinderPS.emission;
            cinderEmission.enabled = true;
            cinderEmission.rateOverTime = minCinderRate;

            var cinderShape = _cinderPS.shape;
            cinderShape.enabled = true;
            cinderShape.shapeType = ParticleSystemShapeType.Box;
            cinderShape.scale = new Vector3(30f, 8f, 22f);

            var cinderVel = _cinderPS.velocityOverLifetime;
            cinderVel.enabled = true;
            cinderVel.space = ParticleSystemSimulationSpace.World;
            cinderVel.x = new ParticleSystem.MinMaxCurve(windVelocity.x - 0.4f, windVelocity.x + 0.6f);
            cinderVel.y = new ParticleSystem.MinMaxCurve(windVelocity.y + 0.2f, windVelocity.y + 0.9f); // Upward heat lift
            cinderVel.z = new ParticleSystem.MinMaxCurve(windVelocity.z - 0.4f, windVelocity.z + 0.6f);

            var cinderNoise = _cinderPS.noise;
            cinderNoise.enabled = true;
            cinderNoise.strength = 0.65f;
            cinderNoise.frequency = 0.5f;
            cinderNoise.scrollSpeed = 1.2f;

            var cinderColor = _cinderPS.colorOverLifetime;
            cinderColor.enabled = true;
            Gradient cinderGrad = new Gradient();
            cinderGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(1f, 0.85f, 0.3f), 0f), new GradientColorKey(new Color(0.95f, 0.35f, 0.05f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1.0f, 0.15f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) }
            );
            cinderColor.color = cinderGrad;

            var cinderRend = cinderObj.GetComponent<ParticleSystemRenderer>();
            cinderRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (cinderMaterial != null) cinderRend.sharedMaterial = cinderMaterial;
        }

        private void LateUpdate()
        {
            // Keep emitter positioned in front of and slightly above camera viewport
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera != null)
            {
                Vector3 camPos = targetCamera.transform.position;
                Vector3 camForward = targetCamera.transform.forward;
                // Place box emitter volume centered around the scene focus
                transform.position = camPos + camForward * 14f + Vector3.up * 4f;
            }

            // Periodically recalculate active burning ratio from simulation
            _checkTimer += Time.deltaTime;
            if (_checkTimer >= 0.5f)
            {
                _checkTimer = 0f;
                UpdateFireIntensityRatio();
            }

            // Smoothly lerp particle emission rates
            _currentAshRate = Mathf.Lerp(_currentAshRate, _targetAshRate, Time.deltaTime * smoothSpeed);
            _currentCinderRate = Mathf.Lerp(_currentCinderRate, _targetCinderRate, Time.deltaTime * smoothSpeed);

            if (_ashPS != null)
            {
                var emission = _ashPS.emission;
                emission.rateOverTime = _currentAshRate;
            }

            if (_cinderPS != null)
            {
                var emission = _cinderPS.emission;
                emission.rateOverTime = _currentCinderRate;
            }
        }

        private void UpdateFireIntensityRatio()
        {
            if (simulator == null || simulator.Grid == null) return;

            var grid = simulator.Grid;
            int width = grid.Width;
            int height = grid.Height;
            int totalActiveHotspots = 0;
            int openBurningCells = 0;

            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    float h = grid.GetHeat(x, z);
                    if (h >= 0.20f) totalActiveHotspots++;
                    if (h >= 0.70f && h < 1.00f) openBurningCells++;
                }
            }

            // Benchmark: 1-3 hotspots = low, 8-15 = medium, 20+ = heavy inferno
            float fireIntensityRatio = Mathf.Clamp01(totalActiveHotspots / 20.0f);
            float openFireRatio = Mathf.Clamp01(openBurningCells / 12.0f);

            _targetAshRate = Mathf.Lerp(minAshRate, maxAshRate, fireIntensityRatio);
            _targetCinderRate = openBurningCells > 0 ? Mathf.Lerp(minCinderRate + 2f, maxCinderRate, openFireRatio) : 0f;
        }
    }
}
