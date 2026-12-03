using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Fire;

namespace ApiDiBawahTanah.Clues
{
    /// <summary>
    /// Sizzling steam & extinguishing triumph VFX.
    /// Features:
    /// - Explosive high-velocity buoyant steam plumes when water hits hot peat (heat >= 0.20)
    /// - Boiling micro-mist droplets sizzle
    /// - Rewarding "Extinguished Triumph" puff & vapor shockwave when a fire is completely put out
    /// </summary>
    public class SteamEffectManager : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private float cellSize = 2.0f;
        [SerializeField] private Material steamMaterial;
        [SerializeField] private Material sparkMaterial;
        [SerializeField] private Material rippleMaterial;

        private FireSimulator _simulator;
        private ParticleSystem _steamPS;
        private ParticleSystem _extinguishPS;
        private ParticleSystem _sizzleBoilPS;
        private ParticleSystem _rainRipplePS;
        private Camera _mainCam;
        private float _periodicTimer = 0f;

        private void Awake()
        {
            _simulator = Object.FindAnyObjectByType<FireSimulator>();
            _mainCam = Camera.main;
            LoadDefaultMaterialsIfNull();
            SetupSteamParticleSystems();
        }

        private void LoadDefaultMaterialsIfNull()
        {
            var reg = RuntimeAssetRegistry.Instance;
            if (reg != null)
            {
                if (steamMaterial == null) steamMaterial = reg.matSteamParticle;
                if (sparkMaterial == null) sparkMaterial = reg.matEmberSpark;
                if (rippleMaterial == null) rippleMaterial = reg.matWaterRipple;
            }
#if UNITY_EDITOR
            if (steamMaterial == null)
                steamMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SteamParticle.mat");
            if (sparkMaterial == null)
                sparkMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_EmberSpark.mat");
            if (rippleMaterial == null)
                rippleMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_WaterRipple.mat");
#endif
            if (sparkMaterial == null) sparkMaterial = steamMaterial;
        }

        private void OnEnable()
        {
            GameEvents.OnCellDoused += HandleCellDoused;
            GameEvents.OnCellExtinguished += HandleCellExtinguished;
            GameEvents.OnScorchedWashedClean += HandleCellExtinguished;
            GameEvents.OnLevelStarted += HandleLevelStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnCellDoused -= HandleCellDoused;
            GameEvents.OnCellExtinguished -= HandleCellExtinguished;
            GameEvents.OnScorchedWashedClean -= HandleCellExtinguished;
            GameEvents.OnLevelStarted -= HandleLevelStarted;
        }

        private void HandleLevelStarted()
        {
            _periodicTimer = 0f;
            if (_steamPS != null) _steamPS.Clear();
            if (_extinguishPS != null) _extinguishPS.Clear();
            if (_sizzleBoilPS != null) _sizzleBoilPS.Clear();
            if (_rainRipplePS != null) _rainRipplePS.Clear();
        }

        private void SetupSteamParticleSystems()
        {
            // 1. Sizzling Steam Plumes (Continuous douse on hot ground)
            var steamObj = new GameObject("VFX_Steam_Sizzle_Emitter");
            steamObj.transform.SetParent(transform);
            steamObj.transform.localPosition = Vector3.zero;

            _steamPS = steamObj.AddComponent<ParticleSystem>();
            var main = _steamPS.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
            main.startColor = new Color(0.96f, 0.98f, 1.0f, 0.85f);
            main.gravityModifier = -0.22f; // Buoyant hot steam rising fast

            var emission = _steamPS.emission;
            emission.enabled = false;
            var shape = _steamPS.shape;
            shape.enabled = false;

            var rotLifetime = _steamPS.rotationOverLifetime;
            rotLifetime.enabled = true;
            rotLifetime.z = new ParticleSystem.MinMaxCurve(-1.8f, 1.8f);

            var colorLifetime = _steamPS.colorOverLifetime;
            colorLifetime.enabled = true;
            Gradient steamGrad = new Gradient();
            steamGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.98f, 0.98f, 1f), 0f), new GradientColorKey(new Color(0.85f, 0.88f, 0.92f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.88f, 0f), new GradientAlphaKey(0.65f, 0.35f), new GradientAlphaKey(0f, 1f) }
            );
            colorLifetime.color = steamGrad;

            var sizeLifetime = _steamPS.sizeOverLifetime;
            sizeLifetime.enabled = true;
            sizeLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.6f));

            var rend = steamObj.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            if (steamMaterial != null) rend.sharedMaterial = steamMaterial;

            // 2. Boiling Micro-Mist / Sizzle Droplets
            var boilObj = new GameObject("VFX_Steam_BoilDroplets");
            boilObj.transform.SetParent(transform);
            boilObj.transform.localPosition = Vector3.zero;

            _sizzleBoilPS = boilObj.AddComponent<ParticleSystem>();
            var boilMain = _sizzleBoilPS.main;
            boilMain.loop = false;
            boilMain.playOnAwake = false;
            boilMain.simulationSpace = ParticleSystemSimulationSpace.World;
            boilMain.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            boilMain.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 4.5f);
            boilMain.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            boilMain.startColor = new Color(1.0f, 1.0f, 1.0f, 0.95f);
            boilMain.gravityModifier = 0.6f;

            var boilEmission = _sizzleBoilPS.emission;
            boilEmission.enabled = false;
            var boilShape = _sizzleBoilPS.shape;
            boilShape.enabled = false;

            var boilRend = boilObj.GetComponent<ParticleSystemRenderer>();
            boilRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (steamMaterial != null) boilRend.sharedMaterial = steamMaterial;

            // 3. Extinguish Triumph Burst (Celebratory steam cloud & cooling ring)
            var extObj = new GameObject("VFX_Steam_ExtinguishTriumph");
            extObj.transform.SetParent(transform);
            extObj.transform.localPosition = Vector3.zero;

            _extinguishPS = extObj.AddComponent<ParticleSystem>();
            var extMain = _extinguishPS.main;
            extMain.loop = false;
            extMain.playOnAwake = false;
            extMain.simulationSpace = ParticleSystemSimulationSpace.World;
            extMain.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            extMain.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            extMain.startSize = new ParticleSystem.MinMaxCurve(1.0f, 2.2f);
            extMain.startColor = new Color(1.0f, 1.0f, 1.0f, 0.90f);
            extMain.gravityModifier = -0.10f;

            var extEmission = _extinguishPS.emission;
            extEmission.enabled = false;
            var extShape = _extinguishPS.shape;
            extShape.enabled = false;

            var extRot = _extinguishPS.rotationOverLifetime;
            extRot.enabled = true;
            extRot.z = new ParticleSystem.MinMaxCurve(-2.2f, 2.2f);

            var extColor = _extinguishPS.colorOverLifetime;
            extColor.enabled = true;
            Gradient extGrad = new Gradient();
            extGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.90f, 0.92f, 0.95f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.92f, 0f), new GradientAlphaKey(0.60f, 0.4f), new GradientAlphaKey(0f, 1f) }
            );
            extColor.color = extGrad;

            var extSize = _extinguishPS.sizeOverLifetime;
            extSize.enabled = true;
            extSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.2f));

            var extRend = extObj.GetComponent<ParticleSystemRenderer>();
            extRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (steamMaterial != null) extRend.sharedMaterial = steamMaterial;

            // 4. Rain Surface Water Ripples (Active at t=480 when RainEvent quenches the peatland)
            var ripObj = new GameObject("VFX_Rain_SurfaceRipples");
            ripObj.transform.SetParent(transform);
            ripObj.transform.localPosition = Vector3.zero;

            _rainRipplePS = ripObj.AddComponent<ParticleSystem>();
            var rm = _rainRipplePS.main;
            rm.loop = false;
            rm.playOnAwake = false;
            rm.simulationSpace = ParticleSystemSimulationSpace.World;
            rm.maxParticles = 100;
            rm.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
            rm.startSpeed = 0f;
            rm.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.68f);
            var re = _rainRipplePS.emission; re.enabled = false;
            var rs = _rainRipplePS.shape; rs.enabled = false;

            var rSize = _rainRipplePS.sizeOverLifetime;
            rSize.enabled = true;
            rSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.35f, 1f, 2.0f));

            var rCol = _rainRipplePS.colorOverLifetime;
            rCol.enabled = true;
            Gradient rg = new Gradient();
            rg.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.80f, 0.96f, 1f), 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.48f, 0f), new GradientAlphaKey(0.22f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            rCol.color = rg;

            var rRend = ripObj.GetComponent<ParticleSystemRenderer>();
            rRend.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            if (rippleMaterial != null) rRend.sharedMaterial = rippleMaterial;
        }

        private void Update()
        {
            if (_simulator == null) _simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (_simulator == null || _simulator.Grid == null) return;

            _periodicTimer += Time.deltaTime;
            if (_periodicTimer >= 0.45f)
            {
                _periodicTimer = 0f;
                EmitFirebreakSizzleAndRainCooling();
            }
        }

        private void EmitFirebreakSizzleAndRainCooling()
        {
            var grid = _simulator.Grid;
            var tuning = _simulator.Tuning;
            float burnThresh = tuning != null ? tuning.burningThreshold : 0.70f;
            bool isRaining = _simulator.IsRaining;

            if (_mainCam == null) _mainCam = Camera.main;
            Vector3 camFocus = new Vector3(31f, 0f, 31f);
            if (_mainCam != null)
                camFocus = _mainCam.transform.position - new Vector3(0f, 13.5f, -9.0f);

            int w = grid.Width;
            int h = grid.Height;

            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < h; z++)
                {
                    float wx = x * cellSize;
                    float wz = z * cellSize;
                    // Viewport culling so only visible tiles emit micro-VFX
                    if (Mathf.Abs(wx - camFocus.x) > 16f || (wz - camFocus.z) < -6f || (wz - camFocus.z) > 17f)
                        continue;

                    CellType type = grid.GetCellType(x, z);
                    float heat = grid.GetHeat(x, z);

                    // A. Firebreak Sizzle: Trench blocking an adjacent open burning cell!
                    if (type == CellType.Trench && _steamPS != null)
                    {
                        for (int i = 0; i < GridCoord.Cardinals.Length; i++)
                        {
                            GridCoord nb = new GridCoord(x, z) + GridCoord.Cardinals[i];
                            if (!grid.IsValidCoord(nb)) continue;
                            float nbHeat = grid.GetHeat(nb);
                            if (nbHeat >= burnThresh && nbHeat < 1.0f)
                            {
                                // Emit subtle crisp white sizzle puff right at the shared trench rim
                                Vector3 rimPos = new Vector3(
                                    (x + nb.x) * 0.5f * cellSize + Random.Range(-0.26f, 0.26f),
                                    0.12f,
                                    (z + nb.z) * 0.5f * cellSize + Random.Range(-0.26f, 0.26f)
                                );
                                var p = new ParticleSystem.EmitParams
                                {
                                    position = rimPos,
                                    velocity = new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(1.1f, 1.9f), Random.Range(-0.22f, 0.22f)),
                                    startSize = Random.Range(0.28f, 0.46f),
                                    startLifetime = Random.Range(0.45f, 0.80f),
                                    startColor = new Color(0.96f, 0.98f, 1.0f, 0.62f)
                                };
                                _steamPS.Emit(p, 1);
                            }
                        }
                    }

                    // B. Rain Climax (t=480): Ripples on Canal/Wet Ground + Subtle Cooling Steam Wisps on Hot Peat
                    if (isRaining)
                    {
                        float ripChance = (type == CellType.Canal) ? 0.36f : 0.025f;
                        if (_rainRipplePS != null && Random.value < ripChance)
                        {
                            float ry = (type == CellType.Canal) ? -0.02f : 0.07f;
                            var rp = new ParticleSystem.EmitParams
                            {
                                position = new Vector3(wx + Random.Range(-0.7f, 0.7f), ry, wz + Random.Range(-0.7f, 0.7f)),
                                velocity = Vector3.zero,
                                startSize = Random.Range(0.30f, 0.56f)
                            };
                            _rainRipplePS.Emit(rp, 1);
                        }

                        if (_steamPS != null && heat >= 0.35f && heat < 1.0f && Random.value < 0.24f)
                        {
                            var sp = new ParticleSystem.EmitParams
                            {
                                position = new Vector3(wx + Random.Range(-0.40f, 0.40f), 0.14f, wz + Random.Range(-0.40f, 0.40f)),
                                velocity = new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(1.2f, 2.1f), Random.Range(-0.22f, 0.22f)),
                                startSize = Random.Range(0.22f, 0.38f),
                                startLifetime = Random.Range(0.55f, 0.95f),
                                startColor = new Color(0.95f, 0.97f, 1.0f, 0.46f)
                            };
                            _steamPS.Emit(sp, 1);
                        }
                    }
                }
            }
        }

        private void HandleCellDoused(GridCoord coord, float preHeat)
        {
            if (preHeat < 0.20f) return;

            Vector3 centerPos = new Vector3(coord.x * cellSize, 0.15f, coord.z * cellSize);
            int puffCount = Mathf.RoundToInt(Mathf.Lerp(10, 24, preHeat));

            // Emit sizzling steam puffs
            for (int i = 0; i < puffCount; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = centerPos + new Vector3(Random.Range(-0.45f, 0.45f), 0f, Random.Range(-0.45f, 0.45f)),
                    velocity = new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(2.6f, 5.2f), Random.Range(-0.8f, 0.8f)),
                    startSize = Random.Range(0.8f, 1.8f) * Mathf.Lerp(0.8f, 1.3f, preHeat),
                    startLifetime = Random.Range(0.7f, 1.3f)
                };
                _steamPS.Emit(p, 1);
            }

            // Emit boiling droplets
            for (int i = 0; i < 8; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = centerPos + new Vector3(Random.Range(-0.3f, 0.3f), 0.05f, Random.Range(-0.3f, 0.3f)),
                    velocity = new Vector3(Random.Range(-1.8f, 1.8f), Random.Range(2.0f, 4.5f), Random.Range(-1.8f, 1.8f)),
                    startSize = Random.Range(0.18f, 0.32f),
                    startLifetime = Random.Range(0.25f, 0.45f)
                };
                _sizzleBoilPS.Emit(p, 1);
            }
        }

        private void HandleCellExtinguished(GridCoord coord)
        {
            Vector3 centerPos = new Vector3(coord.x * cellSize, 0.18f, coord.z * cellSize);

            // Triumph extinguish burst: 18 clouds expanding outward in a puff
            for (int i = 0; i < 18; i++)
            {
                float angle = i * (360f / 18) * Mathf.Deg2Rad;
                Vector3 outwardVel = new Vector3(Mathf.Cos(angle) * 1.8f, Random.Range(1.8f, 3.5f), Mathf.Sin(angle) * 1.8f);

                var p = new ParticleSystem.EmitParams
                {
                    position = centerPos + new Vector3(Mathf.Cos(angle) * 0.25f, 0.05f, Mathf.Sin(angle) * 0.25f),
                    velocity = outwardVel,
                    startSize = Random.Range(1.2f, 2.4f),
                    startLifetime = Random.Range(1.0f, 1.7f)
                };
                _extinguishPS.Emit(p, 1);
            }

            if (_simulator != null && !_simulator.IsRaining)
            {
                Player.CameraFollow.Instance?.AddTraumaAtPosition(centerPos, 0.07f, 16f);
            }
        }
    }
}
