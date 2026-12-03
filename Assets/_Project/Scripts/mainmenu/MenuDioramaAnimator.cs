using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ApiDiBawahTanah.MainMenu
{
    /// <summary>
    /// Lightweight WebGL-safe animator for MainMenu 3D peatland diorama:
    /// gentle canopy wind sway, warm hearth/window flicker, floating water props,
    /// and soft camera mouse parallax once TitleToMainMenuTransition completes.
    /// </summary>
    public class MenuDioramaAnimator : MonoBehaviour
    {
        [Header("Referensi Transisi & Kamera")]
        [SerializeField] private TitleToMainMenuTransition titleTransition;
        [SerializeField] private Transform targetCamera;
        [SerializeField] private Vector3 landedCameraPosition = new Vector3(0f, 1.5f, -11.5f);
        [SerializeField] private Vector3 landedCameraEuler = new Vector3(7.5f, 0f, 0f);

        [Header("Parallax Mouse")]
        [SerializeField] private Vector2 parallaxPositionRange = new Vector2(0.42f, 0.16f);
        [SerializeField] private Vector2 parallaxRotationRange = new Vector2(0.65f, 0.90f);
        [SerializeField] private float parallaxSmoothSpeed = 3.2f;

        [Header("Objek Diorama Beranimasi")]
        [SerializeField] private List<Transform> swayingTrees = new List<Transform>();
        [SerializeField] private List<Transform> floatingProps = new List<Transform>();
        [SerializeField] private List<Light> flickerLights = new List<Light>();
        [SerializeField] private List<Transform> driftingClouds = new List<Transform>();
        [SerializeField] private List<Transform> wavingFlags = new List<Transform>();
        [SerializeField] private Animator firefighterAnimator;
        [SerializeField] private Renderer nozzleTipRenderer;
        [SerializeField] private Transform waterSprayTransform;

        [Header("Parameter Gerak Halus")]
        [SerializeField] private float treeSwayAngle = 2.2f;
        [SerializeField] private float treeSwaySpeed = 1.20f;
        [SerializeField] private float floatBobAmplitude = 0.035f;
        [SerializeField] private float floatBobSpeed = 1.45f;
        [SerializeField] private float cloudDriftSpeed = 0.45f;
        [SerializeField] private float cloudWrapHalfWidth = 62f;
        [SerializeField] private float flagWaveAngle = 9.5f;
        [SerializeField] private float flagWaveSpeed = 3.6f;

        private Quaternion[] _treeBaseRotations;
        private Vector3[] _floatBasePositions;
        private float[] _lightBaseIntensities;
        private Vector3[] _cloudBasePositions;
        private Quaternion[] _flagBaseRotations;
        private Vector2 _currentParallaxNorm;
        private bool _parallaxInitialized;

        private const string PrefWebGLFastQuality = "Graphics_WebGLFastMode";

        public void SetReferences(
            TitleToMainMenuTransition transition,
            Transform cam,
            Vector3 landedPos,
            Vector3 landedEuler,
            List<Transform> trees,
            List<Transform> floats,
            List<Light> lights,
            List<Transform> clouds = null,
            List<Transform> flags = null,
            Animator heroAnim = null,
            Renderer nozzleTip = null,
            Transform sprayRoot = null)
        {
            titleTransition = transition;
            targetCamera = cam;
            landedCameraPosition = landedPos;
            landedCameraEuler = landedEuler;
            swayingTrees = trees ?? new List<Transform>();
            floatingProps = floats ?? new List<Transform>();
            flickerLights = lights ?? new List<Light>();
            driftingClouds = clouds ?? new List<Transform>();
            wavingFlags = flags ?? new List<Transform>();
            firefighterAnimator = heroAnim;
            nozzleTipRenderer = nozzleTip;
            waterSprayTransform = sprayRoot;
        }

        private void Awake()
        {
            CacheBaseStates();
            ApplyQualityMode(PlayerPrefs.GetInt(PrefWebGLFastQuality, 0) == 1);
        }

        private void Start()
        {
            if (firefighterAnimator != null && firefighterAnimator.runtimeAnimatorController != null)
            {
                foreach (var p in firefighterAnimator.parameters)
                {
                    if (p.type == AnimatorControllerParameterType.Bool && p.name == "IsWaterTool")
                        firefighterAnimator.SetBool("IsWaterTool", true);
                    else if (p.type == AnimatorControllerParameterType.Bool && p.name == "IsMoving")
                        firefighterAnimator.SetBool("IsMoving", false);
                }
            }
        }

        private void CacheBaseStates()
        {
            if (targetCamera == null && Camera.main != null)
                targetCamera = Camera.main.transform;

            if (titleTransition == null)
                titleTransition = FindAnyObjectByType<TitleToMainMenuTransition>(FindObjectsInactive.Include);

            _treeBaseRotations = new Quaternion[swayingTrees.Count];
            for (int i = 0; i < swayingTrees.Count; i++)
            {
                if (swayingTrees[i] != null)
                    _treeBaseRotations[i] = swayingTrees[i].localRotation;
            }

            _floatBasePositions = new Vector3[floatingProps.Count];
            for (int i = 0; i < floatingProps.Count; i++)
            {
                if (floatingProps[i] != null)
                    _floatBasePositions[i] = floatingProps[i].localPosition;
            }

            _lightBaseIntensities = new float[flickerLights.Count];
            for (int i = 0; i < flickerLights.Count; i++)
            {
                if (flickerLights[i] != null)
                    _lightBaseIntensities[i] = flickerLights[i].intensity;
            }

            _cloudBasePositions = new Vector3[driftingClouds.Count];
            for (int i = 0; i < driftingClouds.Count; i++)
            {
                if (driftingClouds[i] != null)
                    _cloudBasePositions[i] = driftingClouds[i].localPosition;
            }

            _flagBaseRotations = new Quaternion[wavingFlags.Count];
            for (int i = 0; i < wavingFlags.Count; i++)
            {
                if (wavingFlags[i] != null)
                    _flagBaseRotations[i] = wavingFlags[i].localRotation;
            }
        }

        public void ApplyQualityMode(bool fastMode)
        {
            var volumes = FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                if (volumes[i] != null) volumes[i].enabled = !fastMode;
            }

            QualitySettings.shadows = fastMode ? ShadowQuality.Disable : ShadowQuality.All;
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            UpdateTreeSway(t);
            UpdateFloatingProps(t);
            UpdateLightFlicker(t);
            UpdateCloudDrift(t);
            UpdateFlagWave(t);
            UpdateWaterSprayAnchor();
            UpdateCameraParallax(dt);
        }

        private void UpdateWaterSprayAnchor()
        {
            if (waterSprayTransform == null || nozzleTipRenderer == null) return;
            Vector3 fwd = waterSprayTransform.forward;
            waterSprayTransform.position = nozzleTipRenderer.bounds.center + fwd * 0.06f;
        }

        private void UpdateCloudDrift(float t)
        {
            if (_cloudBasePositions == null) return;
            float span = cloudWrapHalfWidth * 2f;
            for (int i = 0; i < driftingClouds.Count; i++)
            {
                var tr = driftingClouds[i];
                if (tr == null) continue;
                Vector3 basePos = _cloudBasePositions[i];
                float speedMul = 0.72f + (i % 4) * 0.22f;
                float rawX = basePos.x + t * cloudDriftSpeed * speedMul;
                float wrappedX = Mathf.Repeat(rawX + cloudWrapHalfWidth, span) - cloudWrapHalfWidth;
                float bobY = Mathf.Sin(t * 0.45f + i * 1.3f) * 0.14f;
                tr.localPosition = new Vector3(wrappedX, basePos.y + bobY, basePos.z);
            }
        }

        private void UpdateFlagWave(float t)
        {
            if (_flagBaseRotations == null) return;
            for (int i = 0; i < wavingFlags.Count; i++)
            {
                var tr = wavingFlags[i];
                if (tr == null) continue;
                float phase = i * 0.55f;
                float yaw = Mathf.Sin(t * flagWaveSpeed + phase) * flagWaveAngle;
                float roll = Mathf.Cos(t * (flagWaveSpeed * 0.73f) + phase) * (flagWaveAngle * 0.28f);
                tr.localRotation = _flagBaseRotations[i] * Quaternion.Euler(0f, yaw, roll);
            }
        }

        private void UpdateTreeSway(float t)
        {
            if (_treeBaseRotations == null) return;
            for (int i = 0; i < swayingTrees.Count; i++)
            {
                var tr = swayingTrees[i];
                if (tr == null) continue;
                float phase = i * 1.17f;
                float swayZ = Mathf.Sin(t * treeSwaySpeed + phase) * treeSwayAngle;
                float swayX = Mathf.Cos(t * (treeSwaySpeed * 0.78f) + phase * 0.6f) * (treeSwayAngle * 0.55f);
                tr.localRotation = _treeBaseRotations[i] * Quaternion.Euler(swayX, 0f, swayZ);
            }
        }

        private void UpdateFloatingProps(float t)
        {
            if (_floatBasePositions == null) return;
            for (int i = 0; i < floatingProps.Count; i++)
            {
                var tr = floatingProps[i];
                if (tr == null) continue;
                float phase = i * 1.43f;
                float dy = Mathf.Sin(t * floatBobSpeed + phase) * floatBobAmplitude;
                tr.localPosition = _floatBasePositions[i] + new Vector3(0f, dy, 0f);
            }
        }

        private void UpdateLightFlicker(float t)
        {
            if (_lightBaseIntensities == null) return;
            for (int i = 0; i < flickerLights.Count; i++)
            {
                var lt = flickerLights[i];
                if (lt == null) continue;
                float noise = Mathf.PerlinNoise(i * 7.13f, t * 3.8f);
                lt.intensity = _lightBaseIntensities[i] * Mathf.Lerp(0.84f, 1.16f, noise);
            }
        }

        private void UpdateCameraParallax(float dt)
        {
            if (targetCamera == null) return;
            if (titleTransition != null && !titleTransition.HasCompletedTransition) return;

            if (!_parallaxInitialized)
            {
                _parallaxInitialized = true;
                landedCameraPosition = new Vector3(landedCameraPosition.x, targetCamera.position.y, targetCamera.position.z);
            }

            Vector2 normMouse = GetNormalizedMouseOffset();
            _currentParallaxNorm = Vector2.Lerp(_currentParallaxNorm, normMouse, Mathf.Clamp01(dt * parallaxSmoothSpeed));

            Vector3 targetPos = landedCameraPosition + new Vector3(
                _currentParallaxNorm.x * parallaxPositionRange.x,
                _currentParallaxNorm.y * parallaxPositionRange.y,
                0f);

            Quaternion targetRot = Quaternion.Euler(
                landedCameraEuler.x - _currentParallaxNorm.y * parallaxRotationRange.x,
                landedCameraEuler.y + _currentParallaxNorm.x * parallaxRotationRange.y,
                landedCameraEuler.z);

            targetCamera.position = targetPos;
            targetCamera.rotation = targetRot;
        }

        private static Vector2 GetNormalizedMouseOffset()
        {
            Vector2 screenPos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
                screenPos = Mouse.current.position.ReadValue();
            else
                return Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
            screenPos = Input.mousePosition;
#endif
            float w = Mathf.Max(1f, Screen.width);
            float h = Mathf.Max(1f, Screen.height);
            float nx = Mathf.Clamp((screenPos.x / w) * 2f - 1f, -1f, 1f);
            float ny = Mathf.Clamp((screenPos.y / h) * 2f - 1f, -1f, 1f);
            return new Vector2(nx, ny);
        }
    }
}
