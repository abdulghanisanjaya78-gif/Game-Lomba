using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Session;
using ApiDiBawahTanah.Village;

namespace ApiDiBawahTanah.Clues
{
    public enum PostProcessStylePreset
    {
        Opsi1_CrispStylizedDiorama = 0,
        Opsi2_WarmCinematicFirewatch = 1,
        Opsi3_CleanCozyBright = 2
    }

    /// <summary>
    /// Manages URP Post-Processing on an instanced runtime VolumeProfile (never dirtying disk assets):
    /// - Default Opsi 3 (Clean Cozy & Bright): 100% razor-sharp (zero DoF blur), bright lifted shadows (+0.045),
    ///   pure clean daylight colors (no yellow/dark cast), natural orange-yellow fire, and silky 4x MSAA + SMAA edges.
    /// - Gentle, non-intrusive mood response during fire crisis and rain arrival (t=480).
    /// </summary>
    public class PostProcessingDirector : MonoBehaviour
    {
        [Header("Style Preset")]
        [SerializeField] private PostProcessStylePreset stylePreset = PostProcessStylePreset.Opsi2_WarmCinematicFirewatch;
        [SerializeField] private bool enableFarHorizonTiltShift = false;

        [Header("Core References")]
        [SerializeField] private Volume globalVolume;
        [SerializeField] private FireSimulator simulator;
        [SerializeField] private RainEvent rainEvent;
        [SerializeField] private VillageIntegrity villageIntegrity;

        private VolumeProfile _originalSharedProfile;
        private VolumeProfile _runtimeProfile;

        private Tonemapping _tonemapping;
        private WhiteBalance _whiteBalance;
        private ColorAdjustments _colorAdjustments;
        private SplitToning _splitToning;
        private ShadowsMidtonesHighlights _smh;
        private Bloom _bloom;
        private Vignette _vignette;
        private DepthOfField _dof;

        private float _scanTimer = 0f;
        private float _targetCrisisRatio = 0f;
        private float _smoothedCrisisRatio = 0f;
        private float _smoothedRainRatio = 0f;

        public float CurrentCrisisRatio => _smoothedCrisisRatio;
        public float CurrentRainRatio => _smoothedRainRatio;
        public PostProcessStylePreset ActivePreset => stylePreset;

        public void Initialize(FireSimulator sim, RainEvent rain, VillageIntegrity village)
        {
            simulator = sim;
            rainEvent = rain;
            villageIntegrity = village;
        }

        private void Awake()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (rainEvent == null) rainEvent = Object.FindAnyObjectByType<RainEvent>();
            if (villageIntegrity == null) villageIntegrity = Object.FindAnyObjectByType<VillageIntegrity>();

            EnsureCameraSMAA();
            SetupRuntimeVolumeProfile();
            ApplyDynamicGrade(0f, 0f);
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
            if (_runtimeProfile != null)
            {
                if (_colorAdjustments != null)
                {
                    _colorAdjustments.colorFilter.value = Color.white;
                    _colorAdjustments.postExposure.value = 0f;
                    _colorAdjustments.contrast.value = 0f;
                    _colorAdjustments.saturation.value = 0f;
                }
                if (_whiteBalance != null)
                {
                    _whiteBalance.temperature.value = 0f;
                    _whiteBalance.tint.value = 0f;
                }
                if (_vignette != null)
                {
                    _vignette.intensity.value = 0f;
                    _vignette.color.value = Color.black;
                }
                if (_bloom != null)
                {
                    _bloom.intensity.value = 0f;
                    _bloom.tint.value = Color.white;
                }
            }

            if (globalVolume != null && _originalSharedProfile != null)
            {
                globalVolume.sharedProfile = _originalSharedProfile;
            }
            if (Camera.main != null)
            {
                VolumeManager.instance.Update(Camera.main.transform, ~0);
            }
            if (_runtimeProfile != null)
            {
                Destroy(_runtimeProfile);
                _runtimeProfile = null;
            }
        }

        private void HandleLevelStarted()
        {
            _targetCrisisRatio = 0f;
            _smoothedCrisisRatio = 0f;
            _smoothedRainRatio = 0f;
            ApplyDynamicGrade(0f, 0f);
        }

        private static void EnsureCameraSMAA()
        {
            if (Camera.main == null) return;
            var uacd = Camera.main.GetUniversalAdditionalCameraData();
            if (uacd != null)
            {
                uacd.renderPostProcessing = true;
                uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                uacd.antialiasingQuality = AntialiasingQuality.Medium;
            }
        }

        private void SetupRuntimeVolumeProfile()
        {
            if (globalVolume == null)
            {
                var vols = Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < vols.Length; i++)
                {
                    if (vols[i] != null && vols[i].isGlobal)
                    {
                        globalVolume = vols[i];
                        break;
                    }
                }
            }

            if (globalVolume == null) return;

            _originalSharedProfile = globalVolume.sharedProfile;
            _runtimeProfile = _originalSharedProfile != null
                ? Instantiate(_originalSharedProfile)
                : ScriptableObject.CreateInstance<VolumeProfile>();
            _runtimeProfile.name = "Runtime_SampleScenePostProcess";
            globalVolume.sharedProfile = _runtimeProfile;

            if (!_runtimeProfile.TryGet(out _tonemapping)) _tonemapping = _runtimeProfile.Add<Tonemapping>(true);
            if (!_runtimeProfile.TryGet(out _whiteBalance)) _whiteBalance = _runtimeProfile.Add<WhiteBalance>(true);
            if (!_runtimeProfile.TryGet(out _colorAdjustments)) _colorAdjustments = _runtimeProfile.Add<ColorAdjustments>(true);
            if (!_runtimeProfile.TryGet(out _splitToning)) _splitToning = _runtimeProfile.Add<SplitToning>(true);
            if (!_runtimeProfile.TryGet(out _smh)) _smh = _runtimeProfile.Add<ShadowsMidtonesHighlights>(true);
            if (!_runtimeProfile.TryGet(out _bloom)) _bloom = _runtimeProfile.Add<Bloom>(true);
            if (!_runtimeProfile.TryGet(out _vignette)) _vignette = _runtimeProfile.Add<Vignette>(true);
            if (!_runtimeProfile.TryGet(out _dof)) _dof = _runtimeProfile.Add<DepthOfField>(true);

            ConfigureStaticBaselineOverrides();
        }

        private void ConfigureStaticBaselineOverrides()
        {
            if (_runtimeProfile == null) return;

            _tonemapping.active = true;
            _tonemapping.mode.overrideState = true;
            _tonemapping.mode.value = TonemappingMode.Neutral;

            _whiteBalance.active = true;
            _whiteBalance.temperature.overrideState = true;
            _whiteBalance.tint.overrideState = true;

            _colorAdjustments.active = true;
            _colorAdjustments.postExposure.overrideState = true;
            _colorAdjustments.contrast.overrideState = true;
            _colorAdjustments.saturation.overrideState = true;
            _colorAdjustments.colorFilter.overrideState = true;

            _splitToning.active = true;
            _splitToning.shadows.overrideState = true;
            _splitToning.highlights.overrideState = true;
            _splitToning.balance.overrideState = true;

            _smh.active = true;
            _smh.shadows.overrideState = true;
            _smh.midtones.overrideState = true;
            _smh.highlights.overrideState = true;

            _bloom.active = true;
            _bloom.threshold.overrideState = true;
            _bloom.intensity.overrideState = true;
            _bloom.scatter.overrideState = true;
            _bloom.scatter.value = 0.62f;
            _bloom.tint.overrideState = true;
            _bloom.highQualityFiltering.overrideState = true;
            _bloom.highQualityFiltering.value = true;

            _vignette.active = true;
            _vignette.color.overrideState = true;
            _vignette.intensity.overrideState = true;
            _vignette.smoothness.overrideState = true;
            _vignette.smoothness.value = 0.45f;

            _dof.active = enableFarHorizonTiltShift;
            _dof.mode.overrideState = true;
            _dof.mode.value = DepthOfFieldMode.Gaussian;
            _dof.gaussianStart.overrideState = true;
            _dof.gaussianStart.value = 30.0f;
            _dof.gaussianEnd.overrideState = true;
            _dof.gaussianEnd.value = 48.0f;
            _dof.gaussianMaxRadius.overrideState = true;
            _dof.gaussianMaxRadius.value = 0.45f;
        }

        private void Update()
        {
            if (_runtimeProfile == null) return;
            float dt = Time.deltaTime;
            float introWeight = Cutscenes.IntroCutsceneDirector.Instance != null
                ? Cutscenes.IntroCutsceneDirector.Instance.CutsceneMoodWeight
                : 0f;
            float endingWeight = Cutscenes.EndingCutsceneDirector.Instance != null
                ? Cutscenes.EndingCutsceneDirector.Instance.EndingMoodWeight
                : 0f;
            float cutsceneWeight = Mathf.Max(introWeight, endingWeight);
            if (cutsceneWeight <= 0f && Cutscenes.CutsceneState.IsActive) cutsceneWeight = 1f;
            if (dt <= 0f && cutsceneWeight <= 0f) return;

            if (dt > 0f)
            {
                _scanTimer += dt;
                if (_scanTimer >= 0.3f)
                {
                    _scanTimer = 0f;
                    RecalculateTargetCrisis();
                }

                bool isRaining = (simulator != null && simulator.IsRaining) || (rainEvent != null && rainEvent.IsRaining);
                bool isWarning = rainEvent != null && rainEvent.IsRainWarningTriggered;
                float targetRain = isRaining ? 1.0f : (isWarning ? 0.45f : 0.0f);

                _smoothedRainRatio = Mathf.MoveTowards(_smoothedRainRatio, targetRain, dt * 0.45f);
                float effectiveCrisisTarget = isRaining ? 0f : _targetCrisisRatio;
                _smoothedCrisisRatio = Mathf.MoveTowards(_smoothedCrisisRatio, effectiveCrisisTarget, dt * 0.55f);
            }

            if (_dof != null && cutsceneWeight <= 0.02f && _dof.active != enableFarHorizonTiltShift)
            {
                _dof.active = enableFarHorizonTiltShift;
            }

            ApplyDynamicGrade(_smoothedCrisisRatio, _smoothedRainRatio);
        }

        private void RecalculateTargetCrisis()
        {
            float fireStress = 0f;
            if (simulator != null && simulator.Grid != null)
            {
                var grid = simulator.Grid;
                float burnThresh = simulator.Tuning != null ? simulator.Tuning.burningThreshold : 0.70f;
                int burningCount = 0;
                int w = grid.Width;
                int h = grid.Height;
                for (int x = 0; x < w; x++)
                {
                    for (int z = 0; z < h; z++)
                    {
                        float heat = grid.GetHeat(x, z);
                        if (heat >= burnThresh && heat < 1.0f) burningCount++;
                    }
                }
                fireStress = Mathf.Clamp01(burningCount / 10.0f);
            }

            float villageStress = 0f;
            if (villageIntegrity != null && villageIntegrity.MaxIntegrity > 0f)
            {
                float pct = villageIntegrity.CurrentIntegrity / villageIntegrity.MaxIntegrity;
                if (pct < 0.55f)
                {
                    villageStress = Mathf.Clamp01((0.55f - pct) / 0.45f);
                }
            }

            _targetCrisisRatio = Mathf.Max(fireStress, villageStress);
        }

        private void ApplyDynamicGrade(float crisis, float rain)
        {
            if (_runtimeProfile == null) return;

            var endingDir = Cutscenes.EndingCutsceneDirector.Instance;
            float introWeight = Cutscenes.IntroCutsceneDirector.Instance != null
                ? Cutscenes.IntroCutsceneDirector.Instance.CutsceneMoodWeight
                : 0f;
            float endingWeight = endingDir != null ? endingDir.EndingMoodWeight : 0f;
            float cutsceneWeight = introWeight > 0.001f ? introWeight : (endingWeight > 0.001f ? endingWeight : (Cutscenes.CutsceneState.IsActive ? 1f : 0f));

            if (_dof != null)
            {
                bool activeBokehCutscene = introWeight > 0.02f || (endingDir != null && endingDir.IsEndingPlaying);
                if (activeBokehCutscene)
                {
                    _dof.active = true;
                    _dof.mode.overrideState = true;
                    _dof.mode.value = DepthOfFieldMode.Bokeh;
                    _dof.focusDistance.overrideState = true;
                    float shotDist = (endingDir != null && endingDir.IsEndingPlaying)
                        ? endingDir.GetCurrentShotFocusDistance()
                        : (Cutscenes.IntroCutsceneDirector.Instance != null
                            ? Cutscenes.IntroCutsceneDirector.Instance.GetCurrentShotFocusDistance()
                            : 4.5f);
                    float w = (endingDir != null && endingDir.IsEndingPlaying) ? endingWeight : introWeight;
                    _dof.focusDistance.value = Mathf.Lerp(26.0f, shotDist, Mathf.Max(w, 0.25f));
                    _dof.focalLength.overrideState = true;
                    _dof.focalLength.value = 42f;
                    _dof.aperture.overrideState = true;
                    _dof.aperture.value = Mathf.Lerp(16.0f, 4.6f, w);
                }
                else
                {
                    _dof.mode.value = DepthOfFieldMode.Gaussian;
                    _dof.active = enableFarHorizonTiltShift;
                }
            }

            // Compute target gameplay color grade first
            float gTemp, gTint, gExposure, gContrast, gSat, gSplitBalance, gBloomThresh, gBloomInt, gVigInt;
            Color gColorFilter, gShadowTone, gHighlightTone, gBloomTint, gVigColor;
            Vector4 gSmhShadows, gSmhMidtones, gSmhHighlights;

            if (stylePreset == PostProcessStylePreset.Opsi3_CleanCozyBright)
            {
                gTemp = Mathf.Lerp(2.0f + crisis * 3.5f, -8.0f, rain);
                gTint = 0f;
                gExposure = Mathf.Lerp(0.26f, 0.18f, rain * 0.6f);
                gContrast = Mathf.Lerp(8.0f + crisis * 2.5f, 6.0f, rain);
                gSat = Mathf.Lerp(13.0f, 10.0f, rain);
                gColorFilter = Color.Lerp(Color.white, new Color(0.96f, 0.98f, 1.0f, 1f), rain * 0.5f);
                gShadowTone = new Color(0.48f, 0.50f, 0.52f, 1f);
                gHighlightTone = new Color(0.51f, 0.50f, 0.49f, 1f);
                gSplitBalance = 0f;
                gSmhShadows = new Vector4(1.01f, 1.025f, 1.04f, 0.045f);
                gSmhMidtones = new Vector4(1.00f, 1.00f, 1.00f, 0.01f);
                gSmhHighlights = new Vector4(1.00f, 1.00f, 1.00f, 0.0f);
                gBloomThresh = 0.96f;
                gBloomInt = Mathf.Lerp(0.28f + crisis * 0.12f, 0.22f, rain);
                gBloomTint = Color.white;
                gVigInt = Mathf.Lerp(0.08f + crisis * 0.06f, 0.08f, rain);
                gVigColor = new Color(0.12f, 0.10f, 0.09f, 1f);
            }
            else
            {
                bool isOpsi2 = (stylePreset == PostProcessStylePreset.Opsi2_WarmCinematicFirewatch);
                float baseTemp = isOpsi2 ? 11.0f : 5.0f;
                float baseTint = isOpsi2 ? 3.0f : 1.5f;
                float baseExposure = isOpsi2 ? 0.10f : 0.16f;
                float baseContrast = isOpsi2 ? 19.0f : 13.0f;
                float baseSaturation = isOpsi2 ? 15.0f : 14.0f;
                Color baseFilter = isOpsi2 ? new Color(1.0f, 0.975f, 0.935f, 1f) : new Color(1.0f, 0.99f, 0.97f, 1f);

                gTemp = Mathf.Lerp(baseTemp + crisis * 6.0f, -10.0f, rain);
                gTint = Mathf.Lerp(baseTint, -2.0f, rain);
                gExposure = baseExposure;
                gContrast = Mathf.Lerp(baseContrast + crisis * 3.0f, 11.0f, rain);
                gSat = Mathf.Lerp(baseSaturation, 11.0f, rain);
                gColorFilter = Color.Lerp(baseFilter, new Color(0.95f, 0.98f, 1.0f, 1f), rain * 0.6f);
                gShadowTone = isOpsi2 ? new Color(0.36f, 0.45f, 0.56f, 1f) : new Color(0.45f, 0.50f, 0.54f, 1f);
                gHighlightTone = isOpsi2 ? new Color(0.58f, 0.50f, 0.40f, 1f) : new Color(0.53f, 0.51f, 0.48f, 1f);
                gSplitBalance = isOpsi2 ? -12.0f : -6.0f;
                gSmhShadows = new Vector4(0.98f, 1.00f, 1.02f, 0.01f);
                gSmhMidtones = new Vector4(1.00f, 1.00f, 1.00f, 0.0f);
                gSmhHighlights = new Vector4(1.01f, 1.00f, 0.98f, 0.01f);
                gBloomThresh = 1.05f;
                gBloomInt = Mathf.Lerp((isOpsi2 ? 0.55f : 0.36f) + crisis * 0.15f, 0.30f, rain);
                gBloomTint = new Color(1.0f, 0.90f, 0.72f, 1f);
                gVigInt = Mathf.Lerp((isOpsi2 ? 0.18f : 0.12f) + crisis * 0.06f, 0.12f, rain);
                gVigColor = new Color(0.11f, 0.08f, 0.06f, 1f);
            }

            if (endingWeight > 0.001f && endingDir != null)
            {
                if (endingDir.EndingWon)
                {
                    gTemp = Mathf.Lerp(gTemp, 6.0f, endingWeight);
                    gTint = Mathf.Lerp(gTint, -1.0f, endingWeight);
                    gExposure = Mathf.Lerp(gExposure, 0.28f, endingWeight);
                    gContrast = Mathf.Lerp(gContrast, 12.0f, endingWeight);
                    gSat = Mathf.Lerp(gSat, 16.0f, endingWeight);
                    gColorFilter = Color.Lerp(gColorFilter, new Color(1.0f, 0.98f, 0.92f, 1f), endingWeight * 0.7f);
                    gBloomThresh = Mathf.Lerp(gBloomThresh, 0.92f, endingWeight);
                    gBloomInt = Mathf.Lerp(gBloomInt, 0.45f, endingWeight);
                    gVigInt = Mathf.Lerp(gVigInt, 0.14f, endingWeight);
                }
                else
                {
                    gTemp = Mathf.Lerp(gTemp, 16.0f, endingWeight);
                    gTint = Mathf.Lerp(gTint, 3.0f, endingWeight);
                    gExposure = Mathf.Lerp(gExposure, -0.18f, endingWeight);
                    gContrast = Mathf.Lerp(gContrast, 20.0f, endingWeight);
                    gSat = Mathf.Lerp(gSat, -10.0f, endingWeight);
                    gColorFilter = Color.Lerp(gColorFilter, new Color(0.98f, 0.88f, 0.78f, 1f), endingWeight);
                    gBloomThresh = Mathf.Lerp(gBloomThresh, 0.82f, endingWeight);
                    gBloomInt = Mathf.Lerp(gBloomInt, 0.85f, endingWeight);
                    gBloomTint = Color.Lerp(gBloomTint, new Color(1.0f, 0.65f, 0.30f, 1f), endingWeight);
                    gVigInt = Mathf.Lerp(gVigInt, 0.30f, endingWeight);
                    gVigColor = Color.Lerp(gVigColor, new Color(0.09f, 0.05f, 0.03f, 1f), endingWeight);
                }
            }
            else if (introWeight > 0.001f || (cutsceneWeight > 0.001f && (endingDir == null || endingWeight <= 0.001f)))
            {
                float cw = introWeight > 0.001f ? introWeight : cutsceneWeight;
                gTemp = Mathf.Lerp(gTemp, 6.0f, cw);
                gTint = Mathf.Lerp(gTint, 2.0f, cw);
                gExposure = Mathf.Lerp(gExposure, -0.22f, cw);
                gContrast = Mathf.Lerp(gContrast, 22.0f, cw);
                gSat = Mathf.Lerp(gSat, 12.0f, cw);
                gColorFilter = Color.Lerp(gColorFilter, new Color(0.92f, 0.90f, 0.96f, 1f), cw);
                gShadowTone = Color.Lerp(gShadowTone, new Color(0.28f, 0.34f, 0.48f, 1f), cw);
                gHighlightTone = Color.Lerp(gHighlightTone, new Color(0.68f, 0.50f, 0.34f, 1f), cw);
                gSplitBalance = Mathf.Lerp(gSplitBalance, -16.0f, cw);
                gBloomThresh = Mathf.Lerp(gBloomThresh, 0.85f, cw);
                gBloomInt = Mathf.Lerp(gBloomInt, 0.95f, cw);
                gBloomTint = Color.Lerp(gBloomTint, new Color(1.0f, 0.72f, 0.42f, 1f), cw);
                gVigInt = Mathf.Lerp(gVigInt, 0.28f, cw);
                gVigColor = Color.Lerp(gVigColor, new Color(0.05f, 0.04f, 0.06f, 1f), cw);
            }

            _whiteBalance.temperature.value = gTemp;
            _whiteBalance.tint.value = gTint;
            _colorAdjustments.postExposure.value = gExposure;
            _colorAdjustments.contrast.value = gContrast;
            _colorAdjustments.saturation.value = gSat;
            _colorAdjustments.colorFilter.value = gColorFilter;
            _splitToning.shadows.value = gShadowTone;
            _splitToning.highlights.value = gHighlightTone;
            _splitToning.balance.value = gSplitBalance;
            _smh.shadows.value = gSmhShadows;
            _smh.midtones.value = gSmhMidtones;
            _smh.highlights.value = gSmhHighlights;
            _bloom.threshold.value = gBloomThresh;
            _bloom.intensity.value = gBloomInt;
            _bloom.tint.value = gBloomTint;
            _vignette.intensity.value = gVigInt;
            _vignette.color.value = gVigColor;
        }
    }
}
