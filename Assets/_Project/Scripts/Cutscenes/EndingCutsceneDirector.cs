using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine.UI;
using TMPro;
using Unity.Cinemachine;
using ApiDiBawahTanah.Audio;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Player;
using ApiDiBawahTanah.Session;
using ApiDiBawahTanah.Village;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Cutscenes
{
    /// <summary>
    /// Orchestrates both 3D cinematic endings (Victory & Defeat) using Timeline + Cinemachine 3.x:
    /// - Victory (~9.5s): Rain relief over Hero & K9 (happy bark) -> Wildlife forest recovery -> Village crane + title card.
    /// - Defeat (~8.5s): Context-aware disaster framing (Village vs Forest) with shake & smog -> Hero & K9 whimper -> Smog pull-back + title card.
    /// Hands off seamlessly into ResultScreenUI while holding the final scenic camera backdrop until Retry / Main Menu.
    /// </summary>
    [RequireComponent(typeof(CutsceneController))]
    public class EndingCutsceneDirector : MonoBehaviour
    {
        public static EndingCutsceneDirector Instance { get; private set; }

        [Header("Core Cutscene & Timelines")]
        [SerializeField] private CutsceneController controller;
        [SerializeField] private TimelineAsset victoryTimeline;
        [SerializeField] private TimelineAsset defeatTimeline;
        [SerializeField] private GameObject defeatVfxRoot;
        [SerializeField] private ParticleSystem defeatSmogPS;
        [SerializeField] private ParticleSystem defeatEmberPS;
        [SerializeField] private Light directionalLight;

        [Header("Ending Audio")]
        [SerializeField] private AudioSource ambienceSource;
        [SerializeField] private AudioClip ambienceClip;

        public bool IsEndingPlaying { get; private set; }
        public bool EndingWon { get; private set; }
        public bool IsShowingResultBackdrop { get; private set; }
        public float EndingMoodWeight { get; private set; }

        private CinemachineBrain _brain;
        private Transform _winVcam1, _winVcam2, _winVcam3;
        private Transform _loseVcam1, _loseVcam2, _loseVcam3;
        private CinemachineBasicMultiChannelPerlin _loseNoise;

        private GameObject _cachedHeroGo;
        private CharacterController _cachedHeroCC;
        private Animator _cachedHeroAnim;
        private ApiDiBawahTanah.Player.PlayerToolVisuals _cachedHeroToolVisuals;
        private ApiDiBawahTanah.Companion.DogCompanion _cachedDog;
        private Animator _cachedDogAnim;
        private GameObject _hudCanvasGo;
        private CanvasGroup _hudCanvasGroup;
        private GameObject _diegeticCanvasGo;
        private GameObject _castBarCanvasGo;

        private ParticleSystem[] _defeatAllPS;
        private Light[] _defeatFireLights;
        private float[] _defeatFireBaseIntensity;

        private GameObject _overlayCanvasGo;
        private CanvasGroup _skipBtnCanvasGroup;
        private CanvasGroup _titleCardCanvasGroup;
        private TextMeshProUGUI _titleCardHeader;
        private TextMeshProUGUI _titleCardSub;
        private Image _fadeVeilImage;

        private bool _savedOrigLight;
        private Color _origLightColor;
        private float _origLightIntensity;
        private Quaternion _origLightRot;
        private bool _savedOrigFov;
        private float _origCamFov = 58f;
        private bool _savedOrigFog;
        private bool _origFogEnabled;
        private FogMode _origFogMode;
        private Color _origFogColor;
        private float _origFogDensity;
        private Color _origAmbientLight;

        private bool _villageLostFocus;
        private string _endingReason = "";
        private Action _onCompleteCallback;
        private float _inputGraceTimer;
        private bool _dogCueTriggered;
        private bool _isSkippingWithFade;
        private Coroutine _skipFadeCoroutine;
        private float _moodElapsed;

        private static readonly Vector3 VillageFocusPos = new Vector3(48.0f, 1.4f, 14.0f);
        private static readonly Vector3 ForestFocusPos = new Vector3(12.0f, 0.8f, 47.0f);
        private static readonly Vector3 LookoutHeroPos = new Vector3(30.4f, 0.05f, 27.6f);
        private static readonly Vector3 LookoutDogPos = new Vector3(29.0f, 0.0f, 27.9f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (controller == null) controller = GetComponent<CutsceneController>();
            if (defeatVfxRoot != null) defeatVfxRoot.SetActive(false);
        }

        private void OnEnable()
        {
            if (controller != null)
            {
                controller.onStarted.AddListener(HandleCutsceneStarted);
                controller.onFinished.AddListener(HandleCutsceneFinished);
            }
        }

        private void OnDisable()
        {
            if (controller != null)
            {
                controller.onStarted.RemoveListener(HandleCutsceneStarted);
                controller.onFinished.RemoveListener(HandleCutsceneFinished);
            }
        }

        private void OnDestroy()
        {
            if (IsEndingPlaying || IsShowingResultBackdrop)
            {
                ResetForNewRun();
            }
            if (Instance == this) Instance = null;
        }

        public float GetCurrentShotFocusDistance()
        {
            double t = (controller != null && controller.Director != null) ? controller.Director.time : 0.0;
            if (EndingWon)
            {
                if (t < 3.2) return 4.2f;
                if (t < 6.3) return 10.5f;
                return Mathf.Lerp(9.0f, 22.0f, Mathf.Clamp01((float)((t - 6.3) / 3.2)));
            }

            if (t < 2.8) return 9.5f;
            if (t < 5.6) return 3.6f;
            return Mathf.Lerp(10.0f, 24.0f, Mathf.Clamp01((float)((t - 5.6) / 2.9)));
        }

        public void PlayEnding(bool won, string reason, Action onComplete)
        {
            ResolveRefs();
            if (controller == null || controller.Director == null)
            {
                onComplete?.Invoke();
                return;
            }

            TimelineAsset chosen = won ? victoryTimeline : defeatTimeline;
            if (chosen == null)
            {
                onComplete?.Invoke();
                return;
            }

            if (IntroCutsceneDirector.Instance != null)
            {
                var introCtrl = IntroCutsceneDirector.Instance.GetComponent<CutsceneController>();
                if (introCtrl != null && introCtrl.IsPlaying) introCtrl.Skip();
            }

            EndingWon = won;
            _endingReason = reason ?? "";
            _onCompleteCallback = onComplete;
            _villageLostFocus = !won && ((VillageIntegrity.Instance != null && VillageIntegrity.Instance.IsDestroyed) ||
                                        (_endingReason.IndexOf("Desa", StringComparison.OrdinalIgnoreCase) >= 0));
            _dogCueTriggered = false;
            _isSkippingWithFade = false;
            _moodElapsed = 0f;
            _inputGraceTimer = 0.55f;
            IsShowingResultBackdrop = false;

            var pd = controller.Director;
            pd.playableAsset = chosen;
            RebindTimelineTracks(pd, chosen);

            controller.Play();
        }

        public void RequestSkipWithFade()
        {
            if (!IsEndingPlaying || _isSkippingWithFade) return;
            _isSkippingWithFade = true;
            if (_skipBtnCanvasGroup != null) _skipBtnCanvasGroup.interactable = false;
            if (_skipFadeCoroutine != null) StopCoroutine(_skipFadeCoroutine);
            _skipFadeCoroutine = StartCoroutine(SkipWithFadeCoroutine());
        }

        public void ResetForNewRun()
        {
            if (_skipFadeCoroutine != null)
            {
                StopCoroutine(_skipFadeCoroutine);
                _skipFadeCoroutine = null;
            }

            IsEndingPlaying = false;
            IsShowingResultBackdrop = false;
            EndingMoodWeight = 0f;
            _isSkippingWithFade = false;
            _onCompleteCallback = null;

            if (controller != null && controller.Director != null && controller.Director.state == PlayState.Playing)
            {
                controller.Director.Stop();
            }
            CutsceneState.Set(false);

            if (ambienceSource != null && ambienceSource.isPlaying) ambienceSource.Stop();
            if (_defeatAllPS != null)
            {
                for (int i = 0; i < _defeatAllPS.Length; i++)
                {
                    if (_defeatAllPS[i] != null) _defeatAllPS[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
            if (defeatSmogPS != null) defeatSmogPS.Stop();
            if (defeatEmberPS != null) defeatEmberPS.Stop();
            if (defeatVfxRoot != null) defeatVfxRoot.SetActive(false);

            if (_loseNoise != null) _loseNoise.AmplitudeGain = 0f;
            if (_brain != null) _brain.enabled = false;

            if (_savedOrigFov && Camera.main != null)
            {
                Camera.main.fieldOfView = _origCamFov;
                _savedOrigFov = false;
            }
            if (_savedOrigLight && directionalLight != null)
            {
                directionalLight.color = _origLightColor;
                directionalLight.intensity = _origLightIntensity;
                directionalLight.transform.rotation = _origLightRot;
                _savedOrigLight = false;
            }
            if (_savedOrigFog)
            {
                RenderSettings.fog = _origFogEnabled;
                RenderSettings.fogMode = _origFogMode;
                RenderSettings.fogColor = _origFogColor;
                RenderSettings.fogDensity = _origFogDensity;
                RenderSettings.ambientLight = _origAmbientLight;
                _savedOrigFog = false;
            }

            SetOverlayVisible(false);

            if (_cachedHeroAnim != null)
            {
                _cachedHeroAnim.SetBool("IsVictory", false);
                _cachedHeroAnim.SetBool("IsMoving", false);
                _cachedHeroAnim.SetFloat("Speed", 0f);
                _cachedHeroAnim.SetBool("IsDigging", false);
                if (_cachedHeroGo != null && _cachedHeroGo.activeInHierarchy)
                {
                    _cachedHeroAnim.CrossFadeInFixedTime("Idle", 0.05f, 0, 0f);
                }
            }
            if (_cachedHeroToolVisuals != null)
            {
                _cachedHeroToolVisuals.SetCutsceneHideHandTools(false);
            }

            if (_hudCanvasGo != null)
            {
                _hudCanvasGo.SetActive(true);
                if (_hudCanvasGroup != null) _hudCanvasGroup.alpha = 1f;
            }
            if (_diegeticCanvasGo != null) _diegeticCanvasGo.SetActive(true);
            if (_castBarCanvasGo != null) _castBarCanvasGo.SetActive(true);

            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.SnapToTargetImmediate();
            }
        }

        private void HandleCutsceneStarted()
        {
            ResolveRefs();
            IsEndingPlaying = true;
            IsShowingResultBackdrop = true;
            EndingMoodWeight = 0.05f;

            if (_brain != null) _brain.enabled = true;
            if (Camera.main != null && !_savedOrigFov)
            {
                _origCamFov = Camera.main.fieldOfView;
                _savedOrigFov = true;
            }

            if (directionalLight != null && !_savedOrigLight)
            {
                _origLightColor = directionalLight.color;
                _origLightIntensity = directionalLight.intensity;
                _origLightRot = directionalLight.transform.rotation;
                _savedOrigLight = true;
            }

            if (!_savedOrigFog)
            {
                _origFogEnabled = RenderSettings.fog;
                _origFogMode = RenderSettings.fogMode;
                _origFogColor = RenderSettings.fogColor;
                _origFogDensity = RenderSettings.fogDensity;
                _origAmbientLight = RenderSettings.ambientLight;
                _savedOrigFog = true;
            }

            if (!EndingWon && defeatVfxRoot != null)
            {
                Vector3 disasterPos = _villageLostFocus ? VillageFocusPos : ForestFocusPos;
                defeatVfxRoot.SetActive(true);
                defeatVfxRoot.transform.position = disasterPos;
                AnchorDefeatClustersToTargets(disasterPos);

                // Pre-simulate 2.2s so additive flames & soft wispy smoke plumes fill the houses/trees immediately
                if (_defeatAllPS != null)
                {
                    for (int i = 0; i < _defeatAllPS.Length; i++)
                    {
                        var ps = _defeatAllPS[i];
                        if (ps == null) continue;
                        ps.Clear(true);
                        ps.Simulate(2.2f, false, true, true);
                        ps.Play(false);
                    }
                }
                AudioManager.Instance?.PlayEndingDisasterImpact(disasterPos);
            }
            if (!EndingWon)
            {
                ApiDiBawahTanah.Wildlife.WildlifeManager.Instance?.KillAllForDefeatEnding();
            }
            else if (EndingWon)
            {
                var rainObj = GameObject.Find("Rain_Particle_System");
                if (rainObj != null)
                {
                    var ps = rainObj.GetComponent<ParticleSystem>();
                    if (ps != null && !ps.isPlaying) ps.Play();
                }
            }

            // Clear gameplay water particles on Hero and kick off Victory relief animation when EndingWon
            if (_cachedHeroGo != null)
            {
                foreach (var ps in _cachedHeroGo.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
            if (_cachedHeroToolVisuals != null)
            {
                _cachedHeroToolVisuals.SetCutsceneHideHandTools(EndingWon);
            }
            if (_cachedHeroAnim != null)
            {
                _cachedHeroAnim.SetBool("IsMoving", false);
                _cachedHeroAnim.SetFloat("Speed", 0f);
                _cachedHeroAnim.SetBool("IsDigging", false);
                _cachedHeroAnim.SetBool("IsWaterTool", false);
                _cachedHeroAnim.SetBool("IsVictory", EndingWon);
                if (EndingWon)
                {
                    _cachedHeroAnim.CrossFadeInFixedTime("Victory_End", 0.16f, 0, 0f);
                }
            }

            if (ambienceSource != null && ambienceClip != null && !EndingWon)
            {
                ambienceSource.clip = ambienceClip;
                ambienceSource.loop = true;
                ambienceSource.volume = 0.42f;
                ambienceSource.Play();
            }

            if (_hudCanvasGo != null) _hudCanvasGo.SetActive(false);
            if (_diegeticCanvasGo != null) _diegeticCanvasGo.SetActive(false);
            if (_castBarCanvasGo != null) _castBarCanvasGo.SetActive(false);
            SetOverlayVisible(true);
            UpdateTitleCardText();
            UpdateChoreography(0.0);
        }

        private void HandleCutsceneFinished()
        {
            IsEndingPlaying = false;
            // Hold scenic backdrop while ResultScreenUI opens on top of HUD_Canvas
            EndingMoodWeight = 1f;
            SetOverlayVisible(false);

            if (_cachedHeroAnim != null)
            {
                _cachedHeroAnim.SetBool("IsVictory", false);
                _cachedHeroAnim.SetBool("IsMoving", false);
                _cachedHeroAnim.SetFloat("Speed", 0f);
                _cachedHeroAnim.SetBool("IsDigging", false);
                if (_cachedHeroGo != null && _cachedHeroGo.activeInHierarchy)
                {
                    _cachedHeroAnim.CrossFadeInFixedTime("Idle", 0.05f, 0, 0f);
                }
            }
            if (_cachedHeroToolVisuals != null)
            {
                _cachedHeroToolVisuals.SetCutsceneHideHandTools(false);
            }

            if (_hudCanvasGo != null)
            {
                _hudCanvasGo.SetActive(true);
                if (_hudCanvasGroup != null) _hudCanvasGroup.alpha = 1f;
            }

            var cb = _onCompleteCallback;
            _onCompleteCallback = null;
            cb?.Invoke();
        }

        private IEnumerator SkipWithFadeCoroutine()
        {
            if (_fadeVeilImage != null)
            {
                float t = 0f;
                while (t < 0.16f)
                {
                    t += Time.unscaledDeltaTime;
                    float a = Mathf.Clamp01(t / 0.16f);
                    _fadeVeilImage.color = new Color(0.02f, 0.02f, 0.03f, a);
                    yield return null;
                }
            }

            controller.Skip();

            if (_fadeVeilImage != null)
            {
                _fadeVeilImage.color = new Color(0.02f, 0.02f, 0.03f, 0f);
            }
            _skipFadeCoroutine = null;
        }

        private void Update()
        {
            if (!IsEndingPlaying) return;

            _moodElapsed += Time.unscaledDeltaTime;
            EndingMoodWeight = Mathf.Clamp01(_moodElapsed / 0.75f);

            double t = (controller != null && controller.Director != null) ? controller.Director.time : 0.0;
            UpdateChoreography(t);
            UpdateTitleCardFade(t);

            if (_inputGraceTimer > 0f)
            {
                _inputGraceTimer -= Time.unscaledDeltaTime;
                return;
            }

            if (IsSkipPressed())
            {
                RequestSkipWithFade();
            }
        }

        private void UpdateChoreography(double t)
        {
            Vector3 lookTarget = _villageLostFocus ? VillageFocusPos : ForestFocusPos;
            Vector3 lookDir = EndingWon ? (VillageFocusPos - LookoutHeroPos) : (lookTarget - LookoutHeroPos);
            lookDir.y = 0f;
            Quaternion lookRot = lookDir.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                : Quaternion.identity;

            if (_cachedHeroGo != null)
            {
                if (_cachedHeroCC != null) _cachedHeroCC.enabled = false;
                _cachedHeroGo.transform.SetPositionAndRotation(LookoutHeroPos, lookRot);
                if (_cachedHeroCC != null) _cachedHeroCC.enabled = true;
            }
            if (_cachedHeroAnim != null)
            {
                _cachedHeroAnim.SetBool("IsMoving", false);
                _cachedHeroAnim.SetFloat("Speed", 0f);
                _cachedHeroAnim.SetBool("IsDigging", false);
                _cachedHeroAnim.SetBool("IsWaterTool", false);
                _cachedHeroAnim.SetBool("IsVictory", EndingWon);
            }

            if (_cachedDog != null)
            {
                _cachedDog.transform.SetPositionAndRotation(LookoutDogPos, lookRot);
            }

            if (EndingWon)
            {
                bool happyBark = (t >= 1.15 && t <= 2.25);
                if (t >= 1.20 && !_dogCueTriggered)
                {
                    _dogCueTriggered = true;
                    _cachedDog?.PlayCutsceneBarkWave();
                    AudioManager.Instance?.PlayDogBark();
                }
                if (_cachedDogAnim != null)
                {
                    _cachedDogAnim.SetFloat("Speed", 0f);
                    _cachedDogAnim.SetBool("IsAlert", true);
                    _cachedDogAnim.SetBool("IsBarking", happyBark);
                }

                // Victory lighting progression: rainy mist -> golden post-rain warmth
                if (directionalLight != null && _savedOrigLight)
                {
                    float uSun = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((t - 2.0) / 5.5)));
                    Color rainyCool = new Color(0.72f, 0.80f, 0.92f, 1f);
                    Color goldenRelief = new Color(1.00f, 0.92f, 0.78f, 1f);
                    directionalLight.color = Color.Lerp(rainyCool, goldenRelief, uSun);
                    directionalLight.intensity = Mathf.Lerp(0.88f, Mathf.Max(_origLightIntensity, 1.12f), uSun);
                    directionalLight.transform.rotation = Quaternion.Slerp(
                        _origLightRot, Quaternion.Euler(28f, 138f, 0f), uSun * 0.7f);
                }

                UpdateVictoryCameras(t);
            }
            else
            {
                if (t >= 3.30 && !_dogCueTriggered)
                {
                    _dogCueTriggered = true;
                    AudioManager.Instance?.PlayDogWhimper();
                }
                if (_cachedDogAnim != null)
                {
                    _cachedDogAnim.SetFloat("Speed", 0f);
                    _cachedDogAnim.SetBool("IsAlert", t >= 2.8);
                    _cachedDogAnim.SetBool("IsBarking", false);
                }

                if (_loseNoise != null)
                {
                    _loseNoise.AmplitudeGain = (t < 0.75) ? 0.34f : ((t < 2.8) ? 0.16f : 0.04f);
                }

                // Opening fiery disaster impact flash pulse (0.0 .. 0.45s)
                if (!_isSkippingWithFade && _fadeVeilImage != null)
                {
                    float flash = (t < 0.45) ? Mathf.Clamp01(1f - (float)(t / 0.45)) * 0.48f : 0f;
                    _fadeVeilImage.color = new Color(0.90f, 0.28f, 0.06f, flash);
                }

                // Dynamic flickering orange firelights
                if (_defeatFireLights != null)
                {
                    float timeNow = Time.unscaledTime * 8.5f;
                    for (int i = 0; i < _defeatFireLights.Length; i++)
                    {
                        if (_defeatFireLights[i] == null) continue;
                        float baseInt = (_defeatFireBaseIntensity != null && i < _defeatFireBaseIntensity.Length) ? _defeatFireBaseIntensity[i] : 7.5f;
                        float n = Mathf.PerlinNoise(timeNow, i * 3.17f);
                        _defeatFireLights[i].intensity = baseInt * Mathf.Lerp(0.70f, 1.35f, n);
                    }
                }

                // Defeat lighting + dense karhutla smog fog
                float uSmog = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)(t / 3.8)));
                if (directionalLight != null && _savedOrigLight)
                {
                    Color smogAmber = new Color(0.72f, 0.44f, 0.28f, 1f);
                    directionalLight.color = Color.Lerp(_origLightColor, smogAmber, uSmog);
                    directionalLight.intensity = Mathf.Lerp(_origLightIntensity, 0.44f, uSmog);
                }
                if (_savedOrigFog)
                {
                    RenderSettings.fog = true;
                    RenderSettings.fogMode = FogMode.ExponentialSquared;
                    RenderSettings.fogColor = Color.Lerp(new Color(0.32f, 0.22f, 0.14f), new Color(0.24f, 0.17f, 0.12f), uSmog);
                    RenderSettings.fogDensity = Mathf.Lerp(0.010f, 0.026f, uSmog);
                    RenderSettings.ambientLight = Color.Lerp(_origAmbientLight, new Color(0.28f, 0.20f, 0.16f), uSmog);
                }

                UpdateDefeatCameras(t, lookTarget);
            }
        }

        private void UpdateVictoryCameras(double t)
        {
            if (_winVcam1 != null)
            {
                // Diagonal front-3/4 shot so Hero's kneeling-in-relief & skyward-look animation + happy K9 are clearly framed
                float u1 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)(t / 3.2)));
                Vector3 fwd = (VillageFocusPos - LookoutHeroPos);
                fwd.y = 0f;
                fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                Vector3 p0 = LookoutHeroPos + fwd * 3.15f + right * 1.45f + new Vector3(0f, 1.38f, 0f);
                Vector3 p1 = LookoutHeroPos + fwd * 2.55f + right * 1.10f + new Vector3(0f, 1.08f, 0f);
                Vector3 center = Vector3.Lerp(LookoutDogPos, LookoutHeroPos, 0.58f);
                Vector3 target = center + new Vector3(0f, Mathf.Lerp(0.62f, 0.44f, u1), 0f);
                Vector3 pos = Vector3.Lerp(p0, p1, u1);
                _winVcam1.SetPositionAndRotation(pos, Quaternion.LookRotation((target - pos).normalized, Vector3.up));
            }
            if (_winVcam2 != null)
            {
                float u2 = Mathf.Clamp01((float)((t - 3.2) / 3.1));
                Vector3 p0 = new Vector3(16.0f, 3.2f, 41.0f);
                Vector3 p1 = new Vector3(11.5f, 3.8f, 44.0f);
                Vector3 target = ForestFocusPos + new Vector3(-2.0f, 0.9f, 2.0f);
                Vector3 pos = Vector3.Lerp(p0, p1, u2);
                _winVcam2.SetPositionAndRotation(pos, Quaternion.LookRotation((target - pos).normalized, Vector3.up));
            }
            if (_winVcam3 != null)
            {
                float u3 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((t - 6.3) / 3.2)));
                Vector3 p0 = new Vector3(41.5f, 3.8f, 7.5f);
                Vector3 p1 = new Vector3(53.5f, 7.6f, 5.2f);
                Vector3 target = VillageFocusPos + new Vector3(0f, 1.1f, 0f);
                Vector3 pos = Vector3.Lerp(p0, p1, u3);
                _winVcam3.SetPositionAndRotation(pos, Quaternion.LookRotation((target - pos).normalized, Vector3.up));
            }
        }

        private void UpdateDefeatCameras(double t, Vector3 disasterTarget)
        {
            if (_loseVcam1 != null)
            {
                float u1 = Mathf.Clamp01((float)(t / 2.8));
                Vector3 offset0 = _villageLostFocus ? new Vector3(-12.8f, 3.0f, 9.8f) : new Vector3(8.5f, 2.4f, -9.5f);
                Vector3 offset1 = _villageLostFocus ? new Vector3(-10.2f, 3.5f, 7.6f) : new Vector3(6.5f, 3.0f, -7.2f);
                Vector3 pos = Vector3.Lerp(disasterTarget + offset0, disasterTarget + offset1, u1);
                _loseVcam1.SetPositionAndRotation(pos, Quaternion.LookRotation((disasterTarget - pos).normalized, Vector3.up));
            }
            if (_loseVcam2 != null)
            {
                // Low dramatic OTS behind-right of Hero & K9 staring into the roaring blaze
                float u2 = Mathf.Clamp01((float)((t - 2.8) / 2.8));
                Vector3 center = Vector3.Lerp(LookoutDogPos, LookoutHeroPos, 0.5f);
                Vector3 heroFwd = (disasterTarget - center);
                heroFwd.y = 0f;
                if (heroFwd.sqrMagnitude < 0.01f) heroFwd = Vector3.forward;
                heroFwd.Normalize();
                Vector3 heroRight = Vector3.Cross(Vector3.up, heroFwd).normalized;
                Vector3 pos0 = center - heroFwd * 2.85f + heroRight * 0.55f + new Vector3(0f, 1.04f, 0f);
                Vector3 pos1 = center - heroFwd * 2.35f + heroRight * 0.42f + new Vector3(0f, 1.18f, 0f);
                Vector3 target = Vector3.Lerp(center + new Vector3(0f, 0.72f, 0f), disasterTarget + new Vector3(1.5f, 1.7f, -0.8f), 0.55f);
                Vector3 pos = Vector3.Lerp(pos0, pos1, u2);
                _loseVcam2.SetPositionAndRotation(pos, Quaternion.LookRotation((target - pos).normalized, Vector3.up));
            }
            if (_loseVcam3 != null)
            {
                float u3 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((t - 5.6) / 2.9)));
                Vector3 p0 = disasterTarget + new Vector3(-6.0f, 4.5f, -6.0f);
                Vector3 p1 = disasterTarget + new Vector3(-11.5f, 11.5f, -11.5f);
                Vector3 pos = Vector3.Lerp(p0, p1, u3);
                _loseVcam3.SetPositionAndRotation(pos, Quaternion.LookRotation((disasterTarget - pos).normalized, Vector3.up));
            }
        }

        private void AnchorDefeatClustersToTargets(Vector3 disasterPos)
        {
            if (defeatVfxRoot == null) return;
            Vector3[] villageTargets =
            {
                new Vector3(46.2f, 3.25f, 21.4f), // Roof slope & ridge Rumah_Adat_1_UtaraKiri
                new Vector3(54.8f, 0.35f, 19.2f), // Front stairs & barrels Rumah_Adat_2_UtaraKanan
                new Vector3(54.8f, 3.15f, 14.0f), // Roof eaves & gable Rumah_Balai_Desa_Saoraja
                new Vector3(52.2f, 0.30f, 16.2f), // Blazing peat in open mid-plaza (visible in Shot 1, 2 OTS, 3!)
                new Vector3(43.8f, 0.45f, 7.6f),  // Front steps & railing Rumah_Adat_3 (1) (Shot 1 left foreground!)
                new Vector3(55.4f, 0.35f, 9.6f)   // Front yard & stairs Rumah_Adat_4_SelatanTimur
            };
            Vector3[] forestTargets =
            {
                new Vector3(15.0f, 0.35f, 47.2f), // Fallen_DeadTree_Right
                new Vector3(7.9f, 0.35f, 47.5f),  // Fallen_DeadTree_Left
                new Vector3(11.8f, 0.25f, 44.8f),
                new Vector3(16.5f, 0.25f, 51.5f),
                new Vector3(6.8f, 0.25f, 42.5f),
                new Vector3(10.2f, 0.25f, 52.0f)
            };
            Vector3[] targets = _villageLostFocus ? villageTargets : forestTargets;
            for (int i = 0; i < targets.Length; i++)
            {
                var tr = defeatVfxRoot.transform.Find($"Ending_Defeat_FireCluster_{i}");
                if (tr == null) continue;
                tr.position = targets[i];
                var scorch = tr.Find("ScorchDecal");
                if (scorch != null) scorch.localPosition = new Vector3(0f, -targets[i].y + 0.06f, 0f);
            }
        }

        private void UpdateTitleCardText()
        {
            if (_titleCardHeader != null)
            {
                _titleCardHeader.text = EndingWon
                    ? "MISI BERHASIL — GAMBUT LESTARI"
                    : (_villageLostFocus ? "DESA DILALAP API" : "CAGAR ALAM HANGUS");
                _titleCardHeader.color = EndingWon
                    ? new Color(0.56f, 0.96f, 0.66f, 1f)
                    : new Color(1.0f, 0.48f, 0.34f, 1f);
            }
            if (_titleCardSub != null)
            {
                _titleCardSub.text = EndingWon
                    ? "Hujan turun meredam bara bawah tanah. Desa dan satwa berhasil diselamatkan."
                    : (_villageLostFocus
                        ? "Api bawah tanah menembus pemukiman warga sebelum hujan tiba."
                        : "Lebih dari 60% hutan cagar alam hangus diselimuti kabut asap.");
            }
        }

        private void UpdateTitleCardFade(double t)
        {
            if (_titleCardCanvasGroup == null) return;
            double start = EndingWon ? 6.5 : 5.8;
            float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((t - start) / 0.8)));
            _titleCardCanvasGroup.alpha = alpha;
        }

        private void RebindTimelineTracks(PlayableDirector pd, TimelineAsset asset)
        {
            foreach (var track in asset.GetOutputTracks())
            {
                if (track is CinemachineTrack && _brain != null)
                {
                    pd.SetGenericBinding(track, _brain);
                }
            }
        }

        private void ResolveRefs()
        {
            if (controller == null) controller = GetComponent<CutsceneController>();
            if (_hudCanvasGo == null)
            {
                _hudCanvasGo = GameObject.Find("HUD_Canvas");
                if (_hudCanvasGo == null)
                {
                    var rs = UnityEngine.Object.FindFirstObjectByType<ApiDiBawahTanah.UI.ResultScreenUI>(FindObjectsInactive.Include);
                    if (rs != null) _hudCanvasGo = rs.gameObject;
                }
                if (_hudCanvasGo != null)
                {
                    _hudCanvasGroup = _hudCanvasGo.GetComponent<CanvasGroup>();
                    if (_hudCanvasGroup == null) _hudCanvasGroup = _hudCanvasGo.AddComponent<CanvasGroup>();
                }
            }
            if (_diegeticCanvasGo == null) _diegeticCanvasGo = GameObject.Find("Player_Diegetic_Meters_Canvas");
            if (_castBarCanvasGo == null) _castBarCanvasGo = GameObject.Find("Action_Cast_Bar_Canvas");

            if (defeatVfxRoot != null && _defeatAllPS == null)
            {
                _defeatAllPS = defeatVfxRoot.GetComponentsInChildren<ParticleSystem>(true);
                _defeatFireLights = defeatVfxRoot.GetComponentsInChildren<Light>(true);
                if (_defeatFireLights != null)
                {
                    _defeatFireBaseIntensity = new float[_defeatFireLights.Length];
                    for (int i = 0; i < _defeatFireLights.Length; i++)
                    {
                        _defeatFireBaseIntensity[i] = _defeatFireLights[i] != null ? _defeatFireLights[i].intensity : 7.5f;
                    }
                }
            }

            if (_brain == null && Camera.main != null)
            {
                _brain = Camera.main.GetComponent<CinemachineBrain>();
                if (_brain == null) _brain = Camera.main.gameObject.AddComponent<CinemachineBrain>();
            }
            if (directionalLight == null)
            {
                var dl = GameObject.Find("Directional Light");
                if (dl != null) directionalLight = dl.GetComponent<Light>();
            }

            if (_winVcam1 == null) _winVcam1 = transform.Find("CutsceneCameras_Ending/VCam_Win1_RainRelief");
            if (_winVcam2 == null) _winVcam2 = transform.Find("CutsceneCameras_Ending/VCam_Win2_ForestWildlife");
            if (_winVcam3 == null) _winVcam3 = transform.Find("CutsceneCameras_Ending/VCam_Win3_VillageSunbreak");
            if (_loseVcam1 == null) _loseVcam1 = transform.Find("CutsceneCameras_Ending/VCam_Lose1_DisasterShake");
            if (_loseVcam2 == null)
            {
                _loseVcam2 = transform.Find("CutsceneCameras_Ending/VCam_Lose2_HeroDogHaze");
                if (_loseVcam1 != null) _loseNoise = _loseVcam1.GetComponent<CinemachineBasicMultiChannelPerlin>();
            }
            if (_loseVcam3 == null) _loseVcam3 = transform.Find("CutsceneCameras_Ending/VCam_Lose3_SmogPullback");

            if (_cachedHeroGo == null)
            {
                _cachedHeroGo = GameObject.Find("Firefighter_Player");
                if (_cachedHeroGo != null)
                {
                    _cachedHeroCC = _cachedHeroGo.GetComponent<CharacterController>();
                    _cachedHeroAnim = _cachedHeroGo.GetComponentInChildren<Animator>();
                    _cachedHeroToolVisuals = _cachedHeroGo.GetComponentInChildren<ApiDiBawahTanah.Player.PlayerToolVisuals>(true);
                }
            }
            if (_cachedDog == null)
            {
                _cachedDog = ApiDiBawahTanah.Companion.DogCompanion.Instance != null
                    ? ApiDiBawahTanah.Companion.DogCompanion.Instance
                    : UnityEngine.Object.FindFirstObjectByType<ApiDiBawahTanah.Companion.DogCompanion>();
                if (_cachedDog != null) _cachedDogAnim = _cachedDog.GetComponentInChildren<Animator>();
            }
        }

        private void SetOverlayVisible(bool visible)
        {
            if (!visible)
            {
                if (_overlayCanvasGo != null) _overlayCanvasGo.SetActive(false);
                return;
            }

            if (_overlayCanvasGo == null)
            {
                _overlayCanvasGo = new GameObject("Ending_Cutscene_Overlay_Canvas");
                var canvas = _overlayCanvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 255;

                var scaler = _overlayCanvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                _overlayCanvasGo.AddComponent<GraphicRaycaster>();

                CreateBar(_overlayCanvasGo.transform, "Ending_Letterbox_Top", true);
                CreateBar(_overlayCanvasGo.transform, "Ending_Letterbox_Bottom", false);

                var reg = RuntimeAssetRegistry.Instance;
                TMP_FontAsset font = reg != null ? (reg.kalamBoldFont != null ? reg.kalamBoldFont : reg.kalamRegularFont) : null;
                if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

                // Epilogue Title Card above bottom bar
                var cardGo = new GameObject("Ending_Title_Card", typeof(RectTransform));
                cardGo.transform.SetParent(_overlayCanvasGo.transform, false);
                var crt = cardGo.GetComponent<RectTransform>();
                crt.anchorMin = new Vector2(0.15f, 0f);
                crt.anchorMax = new Vector2(0.85f, 0f);
                crt.pivot = new Vector2(0.5f, 0f);
                crt.anchoredPosition = new Vector2(0f, 84f);
                crt.sizeDelta = new Vector2(0f, 105f);
                _titleCardCanvasGroup = cardGo.AddComponent<CanvasGroup>();
                _titleCardCanvasGroup.alpha = 0f;

                var hGo = new GameObject("Header", typeof(RectTransform));
                hGo.transform.SetParent(cardGo.transform, false);
                var hrt = hGo.GetComponent<RectTransform>();
                hrt.anchorMin = new Vector2(0f, 0.45f);
                hrt.anchorMax = Vector2.one;
                hrt.offsetMin = Vector2.zero;
                hrt.offsetMax = Vector2.zero;
                _titleCardHeader = hGo.AddComponent<TextMeshProUGUI>();
                _titleCardHeader.fontSize = 36f;
                _titleCardHeader.fontStyle = FontStyles.Bold;
                _titleCardHeader.alignment = TextAlignmentOptions.Center;
                _titleCardHeader.raycastTarget = false;
                if (font != null) _titleCardHeader.font = font;

                var sGo = new GameObject("Subtitle", typeof(RectTransform));
                sGo.transform.SetParent(cardGo.transform, false);
                var srt = sGo.GetComponent<RectTransform>();
                srt.anchorMin = Vector2.zero;
                srt.anchorMax = new Vector2(1f, 0.45f);
                srt.offsetMin = Vector2.zero;
                srt.offsetMax = Vector2.zero;
                _titleCardSub = sGo.AddComponent<TextMeshProUGUI>();
                _titleCardSub.fontSize = 20f;
                _titleCardSub.color = new Color(0.95f, 0.95f, 0.96f, 0.95f);
                _titleCardSub.alignment = TextAlignmentOptions.Center;
                _titleCardSub.raycastTarget = false;
                if (font != null) _titleCardSub.font = font;

                // Skip Pill at Bottom-Right
                var btnGo = new GameObject("Skip_Ending_Button", typeof(RectTransform));
                btnGo.transform.SetParent(_overlayCanvasGo.transform, false);
                var rt = btnGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-34f, 18f);
                rt.sizeDelta = new Vector2(190f, 40f);
                _skipBtnCanvasGroup = btnGo.AddComponent<CanvasGroup>();

                var img = btnGo.AddComponent<Image>();
                if (reg != null && reg.btnGreyFlat != null)
                {
                    img.sprite = reg.btnGreyFlat;
                    img.type = Image.Type.Sliced;
                }
                img.color = new Color(0.14f, 0.17f, 0.24f, 0.90f);

                var btn = btnGo.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.onClick.AddListener(RequestSkipWithFade);

                var lblGo = new GameObject("Label", typeof(RectTransform));
                lblGo.transform.SetParent(btnGo.transform, false);
                var lrt = lblGo.GetComponent<RectTransform>();
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = Vector2.zero;
                lrt.offsetMax = Vector2.zero;
                var tmp = lblGo.AddComponent<TextMeshProUGUI>();
                tmp.text = "Lewati [Spasi]";
                tmp.fontSize = 15.5f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = new Color(0.95f, 0.96f, 0.99f, 1f);
                tmp.raycastTarget = false;
                if (font != null) tmp.font = font;

                var veilGo = new GameObject("Ending_Skip_FadeVeil", typeof(RectTransform));
                veilGo.transform.SetParent(_overlayCanvasGo.transform, false);
                var vrt = veilGo.GetComponent<RectTransform>();
                vrt.anchorMin = Vector2.zero;
                vrt.anchorMax = Vector2.one;
                vrt.offsetMin = Vector2.zero;
                vrt.offsetMax = Vector2.zero;
                _fadeVeilImage = veilGo.AddComponent<Image>();
                _fadeVeilImage.color = new Color(0.02f, 0.02f, 0.03f, 0f);
                _fadeVeilImage.raycastTarget = false;
            }

            if (_titleCardCanvasGroup != null) _titleCardCanvasGroup.alpha = 0f;
            if (_skipBtnCanvasGroup != null)
            {
                _skipBtnCanvasGroup.alpha = 1f;
                _skipBtnCanvasGroup.interactable = true;
            }
            if (_fadeVeilImage != null) _fadeVeilImage.color = new Color(0.02f, 0.02f, 0.03f, 0f);
            _overlayCanvasGo.SetActive(true);
        }

        private static void CreateBar(Transform parent, string name, bool isTop)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, isTop ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, isTop ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, isTop ? 1f : 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 70f);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.02f, 0.02f, 0.03f, 0.90f);
            img.raycastTarget = false;
        }

        private static bool IsSkipPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                return true;
#endif
            return false;
        }
    }
}
