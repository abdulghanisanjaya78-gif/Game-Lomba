using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Session;

namespace ApiDiBawahTanah.Clues
{
    /// <summary>
    /// Drives the rain climax visuals (t=480 & Victory):
    /// 1. Camera-attached Custom/RainScreenURP procedural shader (parallax streaks, lens droplets, storm mist).
    /// 2. Fixes & upgrades Rain_Particle_System to slanted downward StretchedBillboard rain following camera view.
    /// 3. Spawns crisp ground impact splash droplets across the wet peatland.
    /// </summary>
    public class RainVisualDirector : MonoBehaviour
    {
        public static RainVisualDirector Instance { get; private set; }

        [Header("Shader & Materials")]
        [SerializeField] private Shader rainScreenShader;
        [SerializeField] private Material dropletParticleMaterial;
        [SerializeField] private Material rippleParticleMaterial;
        [SerializeField] private Material mistParticleMaterial;

        [Header("Timing")]
        [SerializeField] private float rampUpSpeed = 0.85f;
        [SerializeField] private float rampDownSpeed = 1.4f;

        private Camera _mainCam;
        private FireSimulator _simulator;
        private RainEvent _rainEvent;

        private GameObject _screenQuadGo;
        private Material _screenMat;
        private ParticleSystem _rainPS;
        private ParticleSystem _splashPS;
        private ParticleSystem _puddleRipplePS;
        private ParticleSystem _groundMistPS;

        private float _rainIntensity = 0f;
        private float _flashBoost = 0f;
        private float _unscaledRainTime = 0f;

        private static readonly int RainIntensityId = Shader.PropertyToID("_RainIntensity");
        private static readonly int RainTimeId = Shader.PropertyToID("_RainTime");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int FlashBoostId = Shader.PropertyToID("_FlashBoost");

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _mainCam = Camera.main;
            _simulator = Object.FindAnyObjectByType<FireSimulator>();
            _rainEvent = Object.FindAnyObjectByType<RainEvent>();

            LoadDefaultAssets();
            SetupScreenOverlayQuad();
            UpgradeWorldRainParticles();
            SetupGroundSplashParticles();
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += HandleLevelStarted;
            GameEvents.OnRainStarted += HandleRainStarted;
            GameEvents.OnRainWarning += HandleRainWarning;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= HandleLevelStarted;
            GameEvents.OnRainStarted -= HandleRainStarted;
            GameEvents.OnRainWarning -= HandleRainWarning;
        }

        private void OnDestroy()
        {
            if (_screenMat != null) Destroy(_screenMat);
            if (_screenQuadGo != null) Destroy(_screenQuadGo);
        }

        private void LoadDefaultAssets()
        {
            var reg = RuntimeAssetRegistry.Instance;
            if (reg != null)
            {
                if (rainScreenShader == null) rainScreenShader = reg.rainScreenShader;
                if (dropletParticleMaterial == null) dropletParticleMaterial = reg.matWaterSplash;
                if (rippleParticleMaterial == null) rippleParticleMaterial = reg.matWaterRipple;
                if (mistParticleMaterial == null) mistParticleMaterial = reg.matSmokeParticle;
            }
            if (rainScreenShader == null)
                rainScreenShader = Shader.Find("Custom/RainScreenURP");
#if UNITY_EDITOR
            if (rainScreenShader == null)
                rainScreenShader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/RainScreenURP.shader");
            if (dropletParticleMaterial == null)
                dropletParticleMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_WaterSplash.mat");
            if (rippleParticleMaterial == null)
                rippleParticleMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_WaterRipple.mat");
            if (mistParticleMaterial == null)
                mistParticleMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SmokeParticle.mat");
#endif
            if (rippleParticleMaterial == null) rippleParticleMaterial = dropletParticleMaterial;
        }

        private void SetupScreenOverlayQuad()
        {
            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null || rainScreenShader == null) return;

            var existing = _mainCam.transform.Find("Rain_Screen_Overlay");
            if (existing != null) Destroy(existing.gameObject);

            _screenQuadGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _screenQuadGo.name = "Rain_Screen_Overlay";
            _screenQuadGo.transform.SetParent(_mainCam.transform, false);
            _screenQuadGo.layer = 2; // Ignore Raycast

            var col = _screenQuadGo.GetComponent<Collider>();
            if (col != null) Destroy(col);

            _screenMat = new Material(rainScreenShader);
            var mr = _screenQuadGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _screenMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            FitQuadToCamera();
            _screenQuadGo.SetActive(false);
        }

        private void FitQuadToCamera()
        {
            if (_screenQuadGo == null || _mainCam == null) return;
            float dist = Mathf.Max(_mainCam.nearClipPlane + 0.5f, 1.2f);
            float h = 2f * Mathf.Tan(_mainCam.fieldOfView * 0.5f * Mathf.Deg2Rad) * dist * 1.06f;
            float w = h * _mainCam.aspect;
            _screenQuadGo.transform.localPosition = new Vector3(0f, 0f, dist);
            _screenQuadGo.transform.localRotation = Quaternion.identity;
            _screenQuadGo.transform.localScale = new Vector3(w, h, 1f);
        }

        private void UpgradeWorldRainParticles()
        {
            var rainObj = GameObject.Find("Rain_Particle_System");
            if (rainObj == null)
            {
                rainObj = new GameObject("Rain_Particle_System");
                _rainPS = rainObj.AddComponent<ParticleSystem>();
            }
            else
            {
                _rainPS = rainObj.GetComponent<ParticleSystem>() ?? rainObj.AddComponent<ParticleSystem>();
            }

            // Point straight down (-Y) with subtle tropical wind angle
            rainObj.transform.rotation = Quaternion.Euler(98f, 0f, -10f);

            var main = _rainPS.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = new ParticleSystem.MinMaxCurve(26f, 34f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.085f);
            main.startColor = new Color(0.76f, 0.90f, 1.0f, 0.62f);
            main.maxParticles = 1800;

            var emission = _rainPS.emission;
            emission.enabled = true;
            emission.rateOverTime = 950f;

            var shape = _rainPS.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(38f, 38f, 1f); // XY in local space when rotated ~90 deg on X covers XZ ground!

            var rend = rainObj.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.renderMode = ParticleSystemRenderMode.Stretch;
                rend.velocityScale = 0.085f;
                rend.lengthScale = 3.2f;
                if (dropletParticleMaterial != null) rend.sharedMaterial = dropletParticleMaterial;
            }

            _rainPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void SetupGroundSplashParticles()
        {
            // 1. Crown Splash Droplets bouncing upward from ground impact
            var splashGo = new GameObject("VFX_Rain_GroundSplashes");
            splashGo.transform.SetParent(transform, false);
            _splashPS = splashGo.AddComponent<ParticleSystem>();

            var main = _splashPS.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 950;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.30f);
            main.startColor = new Color(0.88f, 0.96f, 1.0f, 0.88f);
            main.gravityModifier = 1.65f;

            var emission = _splashPS.emission;
            emission.enabled = true;
            emission.rateOverTime = 680f;

            // Rotate -90 deg on X so local +Z points straight UP (+Y); XY scale covers 32x24m ground
            var shape = _splashPS.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(32f, 24f, 0.08f);
            shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.randomDirectionAmount = 0.42f;

            var splashColor = _splashPS.colorOverLifetime;
            splashColor.enabled = true;
            Gradient sg = new Gradient();
            sg.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.55f, 0.88f, 1f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.92f, 0f), new GradientAlphaKey(0.65f, 0.55f), new GradientAlphaKey(0f, 1f) }
            );
            splashColor.color = sg;

            var splashSize = _splashPS.sizeOverLifetime;
            splashSize.enabled = true;
            splashSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1.0f, 1f, 0.25f));

            var rend = splashGo.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.renderMode = ParticleSystemRenderMode.Billboard;
                if (dropletParticleMaterial != null) rend.sharedMaterial = dropletParticleMaterial;
            }
            _splashPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            // 2. Expanding Ground Puddle Ripple Rings across the wet soil & river
            var ripGo = new GameObject("VFX_Rain_PuddleRipples");
            ripGo.transform.SetParent(transform, false);
            _puddleRipplePS = ripGo.AddComponent<ParticleSystem>();

            var rm = _puddleRipplePS.main;
            rm.loop = true;
            rm.playOnAwake = false;
            rm.simulationSpace = ParticleSystemSimulationSpace.World;
            rm.maxParticles = 350;
            rm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.78f);
            rm.startSpeed = 0f;
            rm.startSize = new ParticleSystem.MinMaxCurve(0.48f, 0.92f);
            rm.startColor = new Color(0.80f, 0.95f, 1.0f, 0.65f);
            rm.gravityModifier = 0f;

            var re = _puddleRipplePS.emission;
            re.enabled = true;
            re.rateOverTime = 175f;

            var rs = _puddleRipplePS.shape;
            rs.enabled = true;
            rs.shapeType = ParticleSystemShapeType.Box;
            rs.scale = new Vector3(32f, 0.05f, 24f);

            var rSize = _puddleRipplePS.sizeOverLifetime;
            rSize.enabled = true;
            rSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.35f, 1f, 1.85f));

            var rCol = _puddleRipplePS.colorOverLifetime;
            rCol.enabled = true;
            Gradient rg = new Gradient();
            rg.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.85f, 0.97f, 1f), 0f), new GradientColorKey(new Color(0.55f, 0.85f, 1f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.68f, 0f), new GradientAlphaKey(0.35f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            rCol.color = rg;

            var rRend = ripGo.GetComponent<ParticleSystemRenderer>();
            if (rRend != null)
            {
                rRend.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                if (rippleParticleMaterial != null) rRend.sharedMaterial = rippleParticleMaterial;
            }
            _puddleRipplePS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            // 3. Low-lying Monsoon Spray Mist drifting across the ground
            var mistGo = new GameObject("VFX_Rain_GroundMist");
            mistGo.transform.SetParent(transform, false);
            _groundMistPS = mistGo.AddComponent<ParticleSystem>();

            var mm = _groundMistPS.main;
            mm.loop = true;
            mm.playOnAwake = false;
            mm.simulationSpace = ParticleSystemSimulationSpace.World;
            mm.maxParticles = 140;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            mm.startSize = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            mm.startColor = new Color(0.76f, 0.88f, 0.98f, 0.16f);

            var me = _groundMistPS.emission;
            me.enabled = true;
            me.rateOverTime = 42f;

            var ms = _groundMistPS.shape;
            ms.enabled = true;
            ms.shapeType = ParticleSystemShapeType.Box;
            ms.scale = new Vector3(30f, 0.4f, 22f);

            var mCol = _groundMistPS.colorOverLifetime;
            mCol.enabled = true;
            Gradient mg = new Gradient();
            mg.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.80f, 0.90f, 1f), 0f), new GradientColorKey(new Color(0.65f, 0.80f, 0.95f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.18f, 0.35f), new GradientAlphaKey(0f, 1f) }
            );
            mCol.color = mg;

            var mRend = mistGo.GetComponent<ParticleSystemRenderer>();
            if (mRend != null)
            {
                mRend.renderMode = ParticleSystemRenderMode.Billboard;
                if (mistParticleMaterial != null) mRend.sharedMaterial = mistParticleMaterial;
                else if (dropletParticleMaterial != null) mRend.sharedMaterial = dropletParticleMaterial;
            }
            _groundMistPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void HandleLevelStarted()
        {
            _rainIntensity = 0f;
            _flashBoost = 0f;
            if (_rainPS != null) _rainPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_splashPS != null) _splashPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_puddleRipplePS != null) _puddleRipplePS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_groundMistPS != null) _groundMistPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_screenQuadGo != null) _screenQuadGo.SetActive(false);
        }

        private void HandleRainWarning(float _)
        {
            TriggerLightningFlash(0.85f);
        }

        private void HandleRainStarted()
        {
            TriggerLightningFlash(0.65f);
            if (_rainPS != null && !_rainPS.isPlaying) _rainPS.Play();
            if (_splashPS != null && !_splashPS.isPlaying) _splashPS.Play();
            if (_puddleRipplePS != null && !_puddleRipplePS.isPlaying) _puddleRipplePS.Play();
            if (_groundMistPS != null && !_groundMistPS.isPlaying) _groundMistPS.Play();
        }

        public void TriggerLightningFlash(float boost = 0.85f)
        {
            _flashBoost = Mathf.Max(_flashBoost, boost);
        }

        private void Update()
        {
            if (_mainCam == null) _mainCam = Camera.main;
            if (_simulator == null) _simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (_rainEvent == null) _rainEvent = Object.FindAnyObjectByType<RainEvent>();

            bool isRaining = (_simulator != null && _simulator.IsRaining) || (_rainEvent != null && _rainEvent.IsRaining);
            bool isWarning = _rainEvent != null && _rainEvent.IsRainWarningTriggered;

            float target = isRaining ? 1.0f : (isWarning ? 0.16f : 0f);
            float udt = Time.unscaledDeltaTime;

            _rainIntensity = Mathf.MoveTowards(_rainIntensity, target, udt * (target > _rainIntensity ? rampUpSpeed : rampDownSpeed));
            _flashBoost = Mathf.MoveTowards(_flashBoost, 0f, udt * 2.6f);

            // Follow camera ground focus for dense world rain & ground splashes
            Vector3 focus = new Vector3(31f, 0f, 31f);
            if (_mainCam != null)
            {
                focus = _mainCam.transform.position - new Vector3(0f, 13.5f, -9.0f);
            }

            if (isRaining)
            {
                if (_rainPS != null)
                {
                    _rainPS.transform.position = new Vector3(focus.x, 18.5f, focus.z - 2.0f);
                    if (!_rainPS.isPlaying) _rainPS.Play();
                }
                if (_splashPS != null)
                {
                    _splashPS.transform.position = new Vector3(focus.x, 0.12f, focus.z);
                    if (!_splashPS.isPlaying) _splashPS.Play();
                }
                if (_puddleRipplePS != null)
                {
                    _puddleRipplePS.transform.position = new Vector3(focus.x, 0.08f, focus.z);
                    if (!_puddleRipplePS.isPlaying) _puddleRipplePS.Play();
                }
                if (_groundMistPS != null)
                {
                    _groundMistPS.transform.position = new Vector3(focus.x, 0.35f, focus.z);
                    if (!_groundMistPS.isPlaying) _groundMistPS.Play();
                }
            }
            else
            {
                if (_rainPS != null && _rainPS.isPlaying) _rainPS.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (_splashPS != null && _splashPS.isPlaying) _splashPS.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (_puddleRipplePS != null && _puddleRipplePS.isPlaying) _puddleRipplePS.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (_groundMistPS != null && _groundMistPS.isPlaying) _groundMistPS.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            // Update RainScreenURP quad shader
            if (_screenQuadGo == null && _mainCam != null && rainScreenShader != null)
            {
                SetupScreenOverlayQuad();
            }

            if (_screenQuadGo != null && _screenMat != null)
            {
                bool shouldShow = _rainIntensity > 0.002f || _flashBoost > 0.01f;
                if (_screenQuadGo.activeSelf != shouldShow)
                    _screenQuadGo.SetActive(shouldShow);

                if (shouldShow)
                {
                    FitQuadToCamera();
                    _unscaledRainTime += udt;
                    _screenMat.SetFloat(RainIntensityId, _rainIntensity);
                    _screenMat.SetFloat(RainTimeId, _unscaledRainTime);
                    _screenMat.SetFloat(AspectId, _mainCam != null ? _mainCam.aspect : 1.777f);
                    _screenMat.SetFloat(FlashBoostId, _flashBoost);
                }
            }
        }
    }
}
