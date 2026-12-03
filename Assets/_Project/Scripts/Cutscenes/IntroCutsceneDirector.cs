using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UI;
using TMPro;
using Unity.Cinemachine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Cutscenes
{
    /// <summary>
    /// Orchestrates the 11-second Freeze-Frame Intro Diorama cutscene in SampleScene:
    /// - Posisi A (Hutan): 2 silhouette antagonists frozen over a flickering emissive orange peat fissure + fallen logs.
    /// - Posisi B (Pinggir Desa): Hero firefighter facing NW toward the burning forest smoke.
    /// - Drives flickering underlight, dusk rim lighting, HUD hiding + 16:9 letterbox + [Space] Skip,
    ///   and seamless handoff to CameraFollow + TutorialDirector upon completion.
    /// </summary>
    [RequireComponent(typeof(CutsceneController))]
    public class IntroCutsceneDirector : MonoBehaviour
    {
        public static IntroCutsceneDirector Instance { get; private set; }
        public const string PrefKeyIntroPlayed = "ApiGambut_IntroCutscenePlayed";

        [Header("Core Cutscene")]
        [SerializeField] private CutsceneController controller;
        [SerializeField] private GameObject dioramaActorsRoot;

        [Header("Diorama VFX & Lights")]
        [SerializeField] private Light crackPointLight;
        [SerializeField] private Renderer crackMeshRenderer;
        [SerializeField] private ParticleSystem crackEmberPS;
        [SerializeField] private ParticleSystem crackSmokePS;
        [SerializeField] private ParticleSystem distantForestSmokePS;

        [Header("Dusk Rim Lighting Override")]
        [SerializeField] private Light directionalLight;
        [SerializeField] private float duskLightIntensity = 0.34f;
        [SerializeField] private Color duskLightColor = new Color(0.56f, 0.62f, 0.82f, 1f);
        [SerializeField] private Vector3 duskLightEuler = new Vector3(19f, 142f, 0f);

        [Header("Cutscene Audio")]
        [SerializeField] private AudioSource ambienceSource;
        [SerializeField] private AudioClip ambienceClip;

        private Color _origLightColor;
        private float _origLightIntensity;
        private Quaternion _origLightRot;
        private bool _savedOrigLight;
        private float _origCamFov = 58f;
        private bool _savedOrigFov;

        private GameObject _hudCanvasGo;
        private CanvasGroup _hudCanvasGroup;
        private GameObject _overlayCanvasGo;
        private RectTransform _letterboxTopRt;
        private RectTransform _letterboxBottomRt;
        private Image _letterboxTopImg;
        private Image _letterboxBottomImg;
        private CanvasGroup _skipBtnCanvasGroup;
        private Image _fadeVeilImage;
        private Material _runtimeCrackMat;
        private CinemachineBrain _brain;
        private Transform _vcam1Tr;
        private Transform _vcam2Tr;
        private Transform _vcam3Tr;
        private Transform _vcam4Tr;
        private Transform _vcam5Tr;
        private CinemachineBasicMultiChannelPerlin _shot2Noise;
        private float _inputGraceTimer;
        private bool _heroInitializedForCutscene;
        private GameObject _cachedHeroGo;
        private CharacterController _cachedHeroCC;
        private Animator _cachedHeroAnim;
        private ApiDiBawahTanah.Companion.DogCompanion _cachedDog;
        private Animator _cachedDogAnim;
        private bool _barkWave1Sent;
        private bool _barkWave2Sent;
        private readonly System.Collections.Generic.List<Renderer> _hiddenNearbyWildlifeRenderers = new System.Collections.Generic.List<Renderer>();

        private bool _postBlendActive;
        private float _postBlendElapsed;
        private float _postBlendDuration = 0.80f;
        private float _postBlendStartMood;
        private Color _postBlendStartColor;
        private float _postBlendStartIntensity;
        private Quaternion _postBlendStartRot;
        private bool _hudFadeActive;
        private float _hudFadeElapsed;
        private bool _isSkippingWithFade;
        private Coroutine _skipFadeCoroutine;

        /// <summary>1 = full dusk cutscene mood, smoothly decays to 0 toward gameplay daylight.</summary>
        public float CutsceneMoodWeight { get; private set; }

        private static readonly Vector3 ForestCrackWorldPos = new Vector3(11.5f, 0.06f, 45.0f);
        private static readonly Vector3 PatrolHeroStartPos = new Vector3(32.0f, 0.05f, 22.5f);
        private static readonly Vector3 PatrolDogStartPos = new Vector3(30.6f, 0.0f, 23.6f);
        private static readonly Vector3 AlertDogPos = new Vector3(28.7f, 0.0f, 29.2f);

        public static Vector3 ComputeOtsStartPos(Vector3 heroPos, Vector3 targetPos)
        {
            Vector3 fwd = targetPos - heroPos;
            fwd.y = 0f;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            return heroPos - fwd * 1.95f + right * 0.68f + Vector3.up * 1.02f;
        }

        public bool ShouldPlayBeforeGameplay =>
            PlayerPrefs.GetInt(PrefKeyIntroPlayed, 0) == 0 && !IsPlaytestBotPresent();

        /// <summary>Returns cinematic Depth of Field focus distance matching each Timeline shot.</summary>
        public float GetCurrentShotFocusDistance()
        {
            double t = (controller != null && controller.Director != null) ? controller.Director.time : 0.0;
            if (t < 4.5)
            {
                // Shot 1 (0..4.5s Peaceful Village & Flagpole -> Forest smoke horizon)
                return Mathf.Lerp(14.0f, 20.0f, Mathf.Clamp01((float)(t / 4.5)));
            }
            if (t < 9.0)
            {
                // Shot 2 (4.5..9.0s Low-angle glowing crack & witness Stag in forest)
                return 4.2f;
            }
            if (t < 14.0)
            {
                // Shot 3 (9.0..14.0s Hero & Dog evening patrol at Pinggir Desa)
                return 4.2f;
            }
            if (t < 18.5)
            {
                // Shot 4 (14.0..18.5s Dog alert bark & Hero realization)
                return 2.6f;
            }
            // Shot 5 (18.5..23.5s OTS Hero & Dog -> crane up over forest & village)
            float u5 = Mathf.Clamp01((float)((t - 18.5) / 3.6));
            return Mathf.Lerp(2.8f, 22.0f, u5 * u5);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (controller == null) controller = GetComponent<CutsceneController>();
            if (controller != null)
            {
                controller.onStarted.AddListener(HandleCutsceneStarted);
                controller.onFinished.AddListener(HandleCutsceneFinished);
            }
            GameEvents.OnLevelStarted += HandleLevelStartedAlign;

            if (dioramaActorsRoot != null) dioramaActorsRoot.SetActive(false);

            for (int i = 0; i < _hiddenNearbyWildlifeRenderers.Count; i++)
            {
                if (_hiddenNearbyWildlifeRenderers[i] != null) _hiddenNearbyWildlifeRenderers[i].enabled = true;
            }
            _hiddenNearbyWildlifeRenderers.Clear();
        }

        private void HandleLevelStartedAlign()
        {
            if (CutsceneState.IsActive)
            {
                ResolveSceneRefs();
                _heroInitializedForCutscene = true;
                double t = (controller != null && controller.Director != null) ? controller.Director.time : 0.0;
                UpdateActorsAndCameraForTime(t);
            }
        }

        private void Start()
        {
            ResolveSceneRefs();
            TryAutoPlayIfFirstLaunch();
        }

        private void OnDestroy()
        {
            GameEvents.OnLevelStarted -= HandleLevelStartedAlign;
            if (_skipFadeCoroutine != null)
            {
                StopCoroutine(_skipFadeCoroutine);
                _skipFadeCoroutine = null;
            }
            RestoreSceneAfterCutscene(immediateLightReset: true);
            if (_runtimeCrackMat != null) Destroy(_runtimeCrackMat);
            if (_overlayCanvasGo != null) Destroy(_overlayCanvasGo);
            if (controller != null)
            {
                controller.onStarted.RemoveListener(HandleCutsceneStarted);
                controller.onFinished.RemoveListener(HandleCutsceneFinished);
            }
            if (Instance == this) Instance = null;
        }

        private void ResolveSceneRefs()
        {
            if (dioramaActorsRoot == null)
            {
                var found = transform.Find("Intro_Diorama_Actors");
                if (found != null) dioramaActorsRoot = found.gameObject;
            }
            if (crackPointLight == null && dioramaActorsRoot != null)
            {
                var lTr = dioramaActorsRoot.transform.Find("PosisiA_Hutan/Intro_Crack_PointLight");
                if (lTr != null) crackPointLight = lTr.GetComponent<Light>();
            }
            if (crackMeshRenderer == null && dioramaActorsRoot != null)
            {
                var cTr = dioramaActorsRoot.transform.Find("PosisiA_Hutan/Intro_Glowing_Crack");
                if (cTr != null) crackMeshRenderer = cTr.GetComponent<Renderer>();
            }
            if (directionalLight == null)
            {
                var dl = GameObject.Find("Directional Light");
                if (dl != null) directionalLight = dl.GetComponent<Light>();
            }
            if (_hudCanvasGo == null)
            {
                _hudCanvasGo = GameObject.Find("HUD_Canvas");
                if (_hudCanvasGo != null)
                {
                    _hudCanvasGroup = _hudCanvasGo.GetComponent<CanvasGroup>();
                    if (_hudCanvasGroup == null) _hudCanvasGroup = _hudCanvasGo.AddComponent<CanvasGroup>();
                }
            }
            if (_brain == null && Camera.main != null)
            {
                _brain = Camera.main.GetComponent<CinemachineBrain>();
            }
            if (_shot2Noise == null || _vcam1Tr == null || _vcam5Tr == null)
            {
                var v1 = transform.Find("CutsceneCameras_Intro_Diorama/VCam_Shot1_VillageToSmoke");
                if (v1 != null) _vcam1Tr = v1;
                var v2 = transform.Find("CutsceneCameras_Intro_Diorama/VCam_Shot2_ForestStagAndCrack");
                if (v2 != null)
                {
                    _vcam2Tr = v2;
                    _shot2Noise = v2.GetComponent<CinemachineBasicMultiChannelPerlin>();
                }
                var v3 = transform.Find("CutsceneCameras_Intro_Diorama/VCam_Shot3_PatrolPinggirDesa");
                if (v3 != null) _vcam3Tr = v3;
                var v4 = transform.Find("CutsceneCameras_Intro_Diorama/VCam_Shot4_DogBarkAlert");
                if (v4 != null) _vcam4Tr = v4;
                var v5 = transform.Find("CutsceneCameras_Intro_Diorama/VCam_Shot5_HeroOTSCrane");
                if (v5 != null) _vcam5Tr = v5;
            }
            if (_cachedHeroGo == null)
            {
                _cachedHeroGo = GameObject.Find("Firefighter_Player");
                if (_cachedHeroGo != null)
                {
                    _cachedHeroCC = _cachedHeroGo.GetComponent<CharacterController>();
                    _cachedHeroAnim = _cachedHeroGo.GetComponentInChildren<Animator>();
                }
            }
            if (_cachedDog == null)
            {
                _cachedDog = ApiDiBawahTanah.Companion.DogCompanion.Instance != null
                    ? ApiDiBawahTanah.Companion.DogCompanion.Instance
                    : Object.FindFirstObjectByType<ApiDiBawahTanah.Companion.DogCompanion>();
                if (_cachedDog != null)
                    _cachedDogAnim = _cachedDog.GetComponentInChildren<Animator>();
            }
        }

        public void TryAutoPlayIfFirstLaunch()
        {
            if (controller == null || controller.IsPlaying) return;
            if (!ShouldPlayBeforeGameplay)
            {
                if (_brain != null) _brain.enabled = false;
                if (dioramaActorsRoot != null) dioramaActorsRoot.SetActive(false);

            for (int i = 0; i < _hiddenNearbyWildlifeRenderers.Count; i++)
            {
                if (_hiddenNearbyWildlifeRenderers[i] != null) _hiddenNearbyWildlifeRenderers[i].enabled = true;
            }
            _hiddenNearbyWildlifeRenderers.Clear();
                return;
            }

            if (ApiDiBawahTanah.UI.MainMenuUI.Instance != null && ApiDiBawahTanah.UI.MainMenuUI.Instance.IsMenuOpen)
            {
                return;
            }

            PlayIntroCutscene(force: false);
        }

        public void PlayIntroCutscene(bool force = true)
        {
            ResolveSceneRefs();
            if (controller == null) return;
            if (!force && PlayerPrefs.GetInt(PrefKeyIntroPlayed, 0) == 1) return;

            _inputGraceTimer = 0.45f;
            controller.Play();
        }

        private void HandleCutsceneStarted()
        {
            ResolveSceneRefs();

            if (dioramaActorsRoot != null)
            {
                dioramaActorsRoot.SetActive(true);
                foreach (var rogueCam in dioramaActorsRoot.GetComponentsInChildren<Camera>(true))
                    rogueCam.enabled = false;
            }
            if (_brain != null) _brain.enabled = true;
            if (Camera.main != null && !_savedOrigFov)
            {
                _origCamFov = Camera.main.fieldOfView;
                _savedOrigFov = true;
            }

            _barkWave1Sent = false;
            _barkWave2Sent = false;
            _heroInitializedForCutscene = false;
            _postBlendActive = false;
            _hudFadeActive = false;
            _isSkippingWithFade = false;
            CutsceneMoodWeight = 1f;
            UpdateActorsAndCameraForTime(0.0);

            if (ambienceSource != null && ambienceClip != null)
            {
                ambienceSource.clip = ambienceClip;
                ambienceSource.loop = true;
                ambienceSource.volume = 0.28f;
                ambienceSource.Play();
            }

            _hiddenNearbyWildlifeRenderers.Clear();
            var wildlife = Object.FindObjectsByType<ApiDiBawahTanah.Wildlife.WildlifeAgent>(FindObjectsSortMode.None);
            for (int i = 0; i < wildlife.Length; i++)
            {
                var wa = wildlife[i];
                if (wa != null && Vector3.Distance(wa.transform.position, ForestCrackWorldPos) < 9.0f)
                {
                    foreach (var r in wa.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r != null && r.enabled)
                        {
                            r.enabled = false;
                            _hiddenNearbyWildlifeRenderers.Add(r);
                        }
                    }
                }
            }

            // Capture original Directional Light so Shot 1 can open warm golden dusk & darken smoothly into Shot 2
            if (directionalLight != null)
            {
                if (!_savedOrigLight)
                {
                    _origLightColor = directionalLight.color;
                    _origLightIntensity = directionalLight.intensity;
                    _origLightRot = directionalLight.transform.rotation;
                    _savedOrigLight = true;
                }
            }

            // Prepare unique emissive crack material instance so disk asset stays untouched
            if (crackMeshRenderer != null && _runtimeCrackMat == null)
            {
                _runtimeCrackMat = new Material(crackMeshRenderer.sharedMaterial);
                crackMeshRenderer.sharedMaterial = _runtimeCrackMat;
            }

            if (crackEmberPS != null) crackEmberPS.Play();
            if (crackSmokePS != null) crackSmokePS.Play();
            if (distantForestSmokePS != null) distantForestSmokePS.Play();

            if (_hudCanvasGo != null) _hudCanvasGo.SetActive(false);
            EnsureSkipOverlayUI(visible: true);
        }

        private static void AlignHeroToFinalGameplayPose(GameObject heroGo, CharacterController cc, Animator anim)
        {
            if (heroGo == null) return;
            if (cc != null) cc.enabled = false;
            heroGo.transform.position = MapLayoutData.PlayerSpawnWorldPos;
            Vector3 dirToForest = (ForestCrackWorldPos - MapLayoutData.PlayerSpawnWorldPos);
            dirToForest.y = 0f;
            if (dirToForest.sqrMagnitude > 0.01f)
                heroGo.transform.rotation = Quaternion.LookRotation(dirToForest.normalized, Vector3.up);
            if (cc != null) cc.enabled = true;

            if (anim != null)
            {
                anim.SetBool("IsMoving", false);
                anim.SetFloat("Speed", 0f);
                anim.SetBool("IsWaterTool", true);
            }
        }

        private void Update()
        {
            UpdatePostCutsceneTransitions();

            if (controller == null || !controller.IsPlaying) return;

            double t = controller.Director != null ? controller.Director.time : 0.0;
            if (!_heroInitializedForCutscene && GameManager.Instance != null && GameManager.Instance.IsGameActive)
            {
                _heroInitializedForCutscene = true;
            }

            if (_inputGraceTimer > 0f) _inputGraceTimer -= Time.unscaledDeltaTime;

            // 1. Animate 5-Shot Pilihan-1 camera rig + Hero & Dog patrol/bark choreography
            UpdateActorsAndCameraForTime(t);

            // Smooth lighting shift:
            // - Shot 1 -> 2 (3.2s..5.0s): Warm village golden dusk -> dramatic twilight
            // - Shot 5 Crane-Up & Handoff (18.5s..23.1s): Smoothly sweep from twilight through warm dawn back to gameplay daylight
            float uDawn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((t - 18.5) / 4.6)));
            CutsceneMoodWeight = 1f - uDawn;

            if (directionalLight != null)
            {
                float uDusk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((t - 3.2) / 1.8)));
                Color warmVillage = new Color(0.96f, 0.78f, 0.56f, 1f);
                Color duskCol = Color.Lerp(warmVillage, duskLightColor, uDusk);
                float duskInt = Mathf.Lerp(0.88f, duskLightIntensity, uDusk);
                Quaternion duskRot = Quaternion.Slerp(Quaternion.Euler(28f, 320f, 0f), Quaternion.Euler(duskLightEuler), uDusk);

                if (uDawn > 0f && _savedOrigLight)
                {
                    Color warmDawn = new Color(1.0f, 0.87f, 0.68f, 1f);
                    Color targetCol = uDawn < 0.45f
                        ? Color.Lerp(duskCol, warmDawn, uDawn / 0.45f)
                        : Color.Lerp(warmDawn, _origLightColor, (uDawn - 0.45f) / 0.55f);
                    directionalLight.color = targetCol;
                    directionalLight.intensity = Mathf.Lerp(duskInt, _origLightIntensity, uDawn);
                    directionalLight.transform.rotation = Quaternion.Slerp(duskRot, _origLightRot, uDawn);
                }
                else
                {
                    directionalLight.color = duskCol;
                    directionalLight.intensity = duskInt;
                    directionalLight.transform.rotation = duskRot;
                }
            }

            // 2. Flickering orange underlight + surge during Shot 2 (4.5s..9.0s), then fade softly during Shot 5 handoff
            bool inShot2 = (t >= 4.45 && t <= 9.05);
            float shot2Surge = inShot2
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((t - 4.5) / 2.4)))
                : 0.20f;
            float crackOutFade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((t - 19.5) / 3.3)));

            float flicker = 0.84f
                + 0.12f * Mathf.Sin(Time.time * 13.7f)
                + 0.08f * Mathf.Cos(Time.time * 23.3f)
                + (Mathf.PerlinNoise(Time.time * 7.5f, 1.3f) - 0.5f) * 0.24f;

            if (crackPointLight != null)
            {
                crackPointLight.intensity = Mathf.Lerp(3.6f, 13.5f, shot2Surge) * flicker * crackOutFade;
                crackPointLight.range = Mathf.Lerp(7.5f, 12.5f, shot2Surge);
            }

            if (_runtimeCrackMat != null)
            {
                float glowMult = Mathf.Lerp(2.2f, 5.8f, shot2Surge) * flicker * crackOutFade;
                Color hdrOrange = new Color(1.0f, 0.36f, 0.05f, 1f) * glowMult;
                if (_runtimeCrackMat.HasProperty("_EmissionColor"))
                    _runtimeCrackMat.SetColor("_EmissionColor", hdrOrange);
                if (_runtimeCrackMat.HasProperty("_BaseColor"))
                    _runtimeCrackMat.SetColor("_BaseColor", Color.Lerp(new Color(0.28f, 0.11f, 0.03f, 0.92f), new Color(0.65f, 0.32f, 0.08f, 0.95f), shot2Surge * 0.7f));
            }

            // Smoothly slide/fade letterbox bars & skip pill out near end of Gameplay Handoff (21.8s..23.2s)
            float uBarsOut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((t - 21.8) / 1.4)));
            UpdateOverlayBarsAndSkipAlpha(1f - uBarsOut);

            // 3. Ramp Shot 2 subtle Perlin camera shake as crack brightens
            if (_shot2Noise != null)
            {
                _shot2Noise.AmplitudeGain = inShot2 ? Mathf.Lerp(0.06f, 0.36f, shot2Surge) : 0f;
                _shot2Noise.FrequencyGain = inShot2 ? Mathf.Lerp(0.8f, 1.85f, shot2Surge) : 1f;
            }

            // 4. Allow [Space] or [Escape] to skip cleanly with quick veil crossfade
            if (_inputGraceTimer <= 0f && !_isSkippingWithFade)
            {
                bool skipPressed = false;
#if ENABLE_INPUT_SYSTEM
                var kb = Keyboard.current;
                if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                    skipPressed = true;
#else
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
                    skipPressed = true;
#endif
                if (skipPressed)
                {
                    RequestSkipWithFade();
                }
            }
        }

        private void UpdateOverlayBarsAndSkipAlpha(float visibleFactor)
        {
            float barHeight = 74f * visibleFactor;
            float barAlpha = 0.92f * visibleFactor;
            if (_letterboxTopRt != null) _letterboxTopRt.sizeDelta = new Vector2(0f, barHeight);
            if (_letterboxBottomRt != null) _letterboxBottomRt.sizeDelta = new Vector2(0f, barHeight);
            if (_letterboxTopImg != null) _letterboxTopImg.color = new Color(0.02f, 0.02f, 0.03f, barAlpha);
            if (_letterboxBottomImg != null) _letterboxBottomImg.color = new Color(0.02f, 0.02f, 0.03f, barAlpha);
            if (_skipBtnCanvasGroup != null) _skipBtnCanvasGroup.alpha = visibleFactor;
        }

        private void UpdatePostCutsceneTransitions()
        {
            float udt = Time.unscaledDeltaTime;

            if (_postBlendActive)
            {
                _postBlendElapsed += udt;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_postBlendElapsed / Mathf.Max(0.05f, _postBlendDuration)));
                CutsceneMoodWeight = Mathf.Lerp(_postBlendStartMood, 0f, u);

                if (_savedOrigLight && directionalLight != null)
                {
                    Color warmDawn = new Color(1.0f, 0.87f, 0.68f, 1f);
                    Color col = u < 0.45f
                        ? Color.Lerp(_postBlendStartColor, warmDawn, u / 0.45f)
                        : Color.Lerp(warmDawn, _origLightColor, (u - 0.45f) / 0.55f);
                    directionalLight.color = Color.Lerp(_postBlendStartColor, col, Mathf.Clamp01(u * 1.15f));
                    directionalLight.intensity = Mathf.Lerp(_postBlendStartIntensity, _origLightIntensity, u);
                    directionalLight.transform.rotation = Quaternion.Slerp(_postBlendStartRot, _origLightRot, u);
                }

                if (u >= 1f)
                {
                    _postBlendActive = false;
                    CutsceneMoodWeight = 0f;
                    if (_savedOrigLight && directionalLight != null)
                    {
                        directionalLight.color = _origLightColor;
                        directionalLight.intensity = _origLightIntensity;
                        directionalLight.transform.rotation = _origLightRot;
                        _savedOrigLight = false;
                    }
                }
            }

            if (_hudFadeActive && _hudCanvasGroup != null)
            {
                _hudFadeElapsed += udt;
                float hu = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_hudFadeElapsed / 0.45f));
                _hudCanvasGroup.alpha = hu;
                if (hu >= 1f)
                {
                    _hudFadeActive = false;
                }
            }
        }

        public void RequestSkipWithFade()
        {
            if (controller == null || !controller.IsPlaying || _isSkippingWithFade) return;
            _isSkippingWithFade = true;
            if (_skipFadeCoroutine != null) StopCoroutine(_skipFadeCoroutine);
            _skipFadeCoroutine = StartCoroutine(SkipWithFadeCoroutine());
        }

        private System.Collections.IEnumerator SkipWithFadeCoroutine()
        {
            EnsureSkipOverlayUI(visible: true);
            if (_skipBtnCanvasGroup != null) _skipBtnCanvasGroup.interactable = false;

            // 1. Quick 0.22s cinematic dark veil before cutting camera from forest/patrol to gameplay
            float elapsed = 0f;
            const float fadeOutDur = 0.22f;
            while (elapsed < fadeOutDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(elapsed / fadeOutDur);
                if (_fadeVeilImage != null) _fadeVeilImage.color = new Color(0.02f, 0.02f, 0.03f, a);
                yield return null;
            }
            if (_fadeVeilImage != null) _fadeVeilImage.color = new Color(0.02f, 0.02f, 0.03f, 1f);

            // 2. Skip Timeline cleanly (fires HandleCutsceneFinished)
            controller?.Skip();

            // 3. Smoothly open veil over 0.55s while dawn lighting & post-processing ease into daylight
            elapsed = 0f;
            const float fadeInDur = 0.55f;
            while (elapsed < fadeInDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeInDur));
                if (_fadeVeilImage != null) _fadeVeilImage.color = new Color(0.02f, 0.02f, 0.03f, 1f - u);
                yield return null;
            }

            if (_fadeVeilImage != null) _fadeVeilImage.color = new Color(0.02f, 0.02f, 0.03f, 0f);
            if (_overlayCanvasGo != null) _overlayCanvasGo.SetActive(false);
            _isSkippingWithFade = false;
            _skipFadeCoroutine = null;
        }

        private void UpdateActorsAndCameraForTime(double t)
        {
            // Shot 1 (0.0s .. 4.5s): Golden dusk over Alun-Alun, Flagpole & Balai Desa -> rising smoothly above Gapura toward NW forest smoke
            if (_vcam1Tr != null)
            {
                float u1 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)(t / 4.5)));
                Vector3 p0 = new Vector3(40.5f, 5.6f, 11.2f);
                Vector3 p1 = new Vector3(33.5f, 10.8f, 20.5f);
                Vector3 pos1 = Vector3.Lerp(p0, p1, u1);
                Vector3 look0 = new Vector3(53.0f, 2.8f, 15.2f);
                Vector3 look1 = new Vector3(15.0f, 1.8f, 41.5f);
                Vector3 look = Vector3.Lerp(look0, look1, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((u1 - 0.18f) / 0.82f))));
                _vcam1Tr.SetPositionAndRotation(pos1, Quaternion.LookRotation((look - pos1).normalized, Vector3.up));
            }

            // Shot 2 (4.5s .. 9.0s): Low-angle forest clearing — Full Stag witness silhouette illuminated by glowing peat fissure
            if (_vcam2Tr != null)
            {
                float u2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((t - 4.5) / 4.5)));
                Vector3 p0 = new Vector3(13.0f, 0.92f, 40.2f);
                Vector3 p1 = new Vector3(12.4f, 1.05f, 41.1f);
                Vector3 pos2 = Vector3.Lerp(p0, p1, u2);
                Vector3 look2 = ForestCrackWorldPos + new Vector3(-0.35f, 0.85f, 0.75f);
                _vcam2Tr.SetPositionAndRotation(pos2, Quaternion.LookRotation((look2 - pos2).normalized, Vector3.up));
            }

            // Hero & Dog Choreography (Shots 3-5 preserved cleanly):
            // 0..9s: Idle at patrol start | 9..14s: Patrol walk along Pinggir Desa dirt road | 14..18.5s: Dog alert & bark, Hero stops | 18.5..23.5s: OTS stare
            Vector3 heroGoal = MapLayoutData.PlayerSpawnWorldPos;
            Vector3 patrolFwd = (heroGoal - PatrolHeroStartPos);
            patrolFwd.y = 0f;
            Quaternion patrolRot = patrolFwd.sqrMagnitude > 0.01f ? Quaternion.LookRotation(patrolFwd.normalized, Vector3.up) : Quaternion.identity;

            Vector3 forestLookDir = (ForestCrackWorldPos - heroGoal);
            forestLookDir.y = 0f;
            Quaternion forestRot = forestLookDir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forestLookDir.normalized, Vector3.up) : Quaternion.identity;

            Vector3 curHeroPos = heroGoal;
            Quaternion curHeroRot = forestRot;
            bool heroWalking = false;

            Vector3 curDogPos = AlertDogPos;
            Quaternion curDogRot = forestRot;
            float dogSpeed = 0f;
            bool dogAlert = false;
            bool dogBarking = false;

            if (t < 9.0)
            {
                curHeroPos = PatrolHeroStartPos;
                curHeroRot = patrolRot;
                curDogPos = PatrolDogStartPos;
                curDogRot = patrolRot;
            }
            else if (t < 14.0)
            {
                float uPatrol = Mathf.Clamp01((float)((t - 9.0) / 5.0));
                float uTurn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((t - 13.1) / 0.9)));
                curHeroPos = Vector3.Lerp(PatrolHeroStartPos, heroGoal, uPatrol);
                curHeroRot = Quaternion.Slerp(patrolRot, forestRot, uTurn);
                heroWalking = (t < 13.85);

                curDogPos = Vector3.Lerp(PatrolDogStartPos, AlertDogPos, uPatrol);
                curDogRot = Quaternion.Slerp(patrolRot, forestRot, uTurn);
                dogSpeed = (t < 13.85) ? 2.5f : 0f;
            }
            else if (t < 18.5)
            {
                curHeroPos = heroGoal;
                curHeroRot = forestRot;
                curDogPos = AlertDogPos;
                curDogRot = forestRot;
                dogAlert = true;
                dogBarking = (t >= 14.2 && t <= 17.3);

                if (t >= 14.35 && !_barkWave1Sent)
                {
                    _barkWave1Sent = true;
                    _cachedDog?.PlayCutsceneBarkWave();
                }
                if (t >= 16.05 && !_barkWave2Sent)
                {
                    _barkWave2Sent = true;
                    _cachedDog?.PlayCutsceneBarkWave();
                }
            }
            else
            {
                curHeroPos = heroGoal;
                curHeroRot = forestRot;
                curDogPos = AlertDogPos;
                curDogRot = forestRot;
                dogAlert = true;
            }

            if (_cachedHeroGo != null)
            {
                if (_cachedHeroCC != null) _cachedHeroCC.enabled = false;
                _cachedHeroGo.transform.SetPositionAndRotation(curHeroPos, curHeroRot);
                if (_cachedHeroCC != null) _cachedHeroCC.enabled = true;
            }
            if (_cachedHeroAnim != null)
            {
                _cachedHeroAnim.SetBool("IsWaterTool", true);
                _cachedHeroAnim.SetBool("IsMoving", heroWalking);
                _cachedHeroAnim.SetFloat("Speed", heroWalking ? 2.6f : 0f);
            }

            if (_cachedDog != null)
            {
                _cachedDog.transform.SetPositionAndRotation(curDogPos, curDogRot);
            }
            if (_cachedDogAnim != null)
            {
                _cachedDogAnim.SetFloat("Speed", dogSpeed);
                _cachedDogAnim.SetBool("IsAlert", dogAlert);
                _cachedDogAnim.SetBool("IsBarking", dogBarking);
            }

            // Shot 3 (9.0s .. 14.0s): Smooth tracking along Hero & Dog evening patrol at Pinggir Desa
            if (_vcam3Tr != null)
            {
                float u3 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((t - 9.0) / 5.0)));
                Vector3 c3Start = new Vector3(27.0f, 1.38f, 24.4f);
                Vector3 c3End = new Vector3(26.6f, 1.48f, 29.5f);
                Vector3 pos3 = Vector3.Lerp(c3Start, c3End, u3);
                Vector3 subjectMid = Vector3.Lerp(curHeroPos, curDogPos, 0.5f) + new Vector3(0f, 0.62f, 0f);
                _vcam3Tr.SetPositionAndRotation(pos3, Quaternion.LookRotation((subjectMid - pos3).normalized, Vector3.up));
            }

            // Shot 4 (14.0s .. 18.5s): Low side-front close-up of Dog barking toward smoke & Hero watching
            if (_vcam4Tr != null)
            {
                float u4 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((t - 14.0) / 4.5)));
                Vector3 c4Start = new Vector3(26.55f, 0.94f, 31.35f);
                Vector3 c4End = new Vector3(27.25f, 1.08f, 30.85f);
                Vector3 pos4 = Vector3.Lerp(c4Start, c4End, u4);
                Vector3 look4 = Vector3.Lerp(AlertDogPos + Vector3.up * 0.45f, heroGoal + Vector3.up * 0.55f, 0.42f);
                _vcam4Tr.SetPositionAndRotation(pos4, Quaternion.LookRotation((look4 - pos4).normalized, Vector3.up));
            }

            // Shot 5 (18.5s .. 22.5s): Over-the-shoulder behind Hero & Dog -> crane up revealing forest + village
            if (_vcam5Tr != null)
            {
                float u5 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((t - 18.5) / 3.6)));
                Vector3 p0 = ComputeOtsStartPos(heroGoal, ForestCrackWorldPos);
                Vector3 look0 = new Vector3(12.5f, 1.45f, 44.5f);

                Vector3 pMid = new Vector3(31.2f, 6.4f, 23.2f);
                Vector3 lookMid = new Vector3(22.0f, 0.6f, 36.0f);

                Vector3 p1 = heroGoal + new Vector3(0.2f, 12.6f, -8.4f);
                Quaternion q0 = Quaternion.LookRotation((look0 - p0).normalized, Vector3.up);
                Quaternion qMid = Quaternion.LookRotation((lookMid - pMid).normalized, Vector3.up);
                Quaternion q1 = Quaternion.Euler(48f, 348f, 0f);

                if (u5 < 0.5f)
                {
                    float a = u5 * 2f;
                    _vcam5Tr.SetPositionAndRotation(Vector3.Lerp(p0, pMid, a), Quaternion.Slerp(q0, qMid, a));
                }
                else
                {
                    float b = (u5 - 0.5f) * 2f;
                    _vcam5Tr.SetPositionAndRotation(Vector3.Lerp(pMid, p1, b), Quaternion.Slerp(qMid, q1, b));
                }
            }
        }

        private void HandleCutsceneFinished()
        {
            PlayerPrefs.SetInt(PrefKeyIntroPlayed, 1);
            PlayerPrefs.Save();

            RestoreSceneAfterCutscene(immediateLightReset: false);

            // Hand off seamlessly to gameplay camera & start interactive Tutorial
            var camFollow = ApiDiBawahTanah.Player.CameraFollow.Instance;
            if (camFollow != null) camFollow.SnapToTargetImmediate();

            TutorialDirector.Instance?.NotifyIntroCutsceneFinished();
        }

        private void RestoreSceneAfterCutscene(bool immediateLightReset = true)
        {
            if (ambienceSource != null && ambienceSource.isPlaying) ambienceSource.Stop();
            if (_shot2Noise != null) _shot2Noise.AmplitudeGain = 0f;
            if (crackEmberPS != null) crackEmberPS.Stop();
            if (crackSmokePS != null) crackSmokePS.Stop();
            if (distantForestSmokePS != null) distantForestSmokePS.Stop();
            if (dioramaActorsRoot != null) dioramaActorsRoot.SetActive(false);

            for (int i = 0; i < _hiddenNearbyWildlifeRenderers.Count; i++)
            {
                if (_hiddenNearbyWildlifeRenderers[i] != null) _hiddenNearbyWildlifeRenderers[i].enabled = true;
            }
            _hiddenNearbyWildlifeRenderers.Clear();

            AlignHeroToFinalGameplayPose(_cachedHeroGo, _cachedHeroCC, _cachedHeroAnim);
            Vector3 forestLookDir = (ForestCrackWorldPos - MapLayoutData.PlayerSpawnWorldPos);
            forestLookDir.y = 0f;
            Quaternion forestRot = forestLookDir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forestLookDir.normalized, Vector3.up) : Quaternion.identity;
            if (_cachedDog != null) _cachedDog.ResetFromCutscene(AlertDogPos, forestRot);

            if (immediateLightReset)
            {
                _postBlendActive = false;
                CutsceneMoodWeight = 0f;
                if (_savedOrigLight && directionalLight != null)
                {
                    directionalLight.color = _origLightColor;
                    directionalLight.intensity = _origLightIntensity;
                    directionalLight.transform.rotation = _origLightRot;
                    _savedOrigLight = false;
                }
            }
            else if (_savedOrigLight && directionalLight != null)
            {
                if (CutsceneMoodWeight > 0.02f || _isSkippingWithFade)
                {
                    _postBlendActive = true;
                    _postBlendElapsed = 0f;
                    _postBlendDuration = _isSkippingWithFade ? 0.65f : 0.35f;
                    _postBlendStartMood = _isSkippingWithFade ? Mathf.Min(CutsceneMoodWeight, 0.55f) : CutsceneMoodWeight;
                    _postBlendStartColor = directionalLight.color;
                    _postBlendStartIntensity = directionalLight.intensity;
                    _postBlendStartRot = directionalLight.transform.rotation;
                    CutsceneMoodWeight = _postBlendStartMood;
                }
                else
                {
                    CutsceneMoodWeight = 0f;
                    directionalLight.color = _origLightColor;
                    directionalLight.intensity = _origLightIntensity;
                    directionalLight.transform.rotation = _origLightRot;
                    _savedOrigLight = false;
                }
            }
            else
            {
                CutsceneMoodWeight = 0f;
            }

            if (_brain != null) _brain.enabled = false;
            if (_savedOrigFov && Camera.main != null)
            {
                Camera.main.fieldOfView = _origCamFov;
                _savedOrigFov = false;
            }

            if (_hudCanvasGo != null)
            {
                _hudCanvasGo.SetActive(true);
                if (_hudCanvasGroup != null)
                {
                    if (immediateLightReset)
                    {
                        _hudFadeActive = false;
                        _hudCanvasGroup.alpha = 1f;
                    }
                    else
                    {
                        _hudCanvasGroup.alpha = 0f;
                        _hudFadeActive = true;
                        _hudFadeElapsed = 0f;
                    }
                }
            }

            if (_isSkippingWithFade && !immediateLightReset)
            {
                // Keep overlay canvas alive while SkipWithFadeCoroutine fades the veil out; hide bars & button immediately
                UpdateOverlayBarsAndSkipAlpha(0f);
            }
            else
            {
                EnsureSkipOverlayUI(visible: false);
            }
        }

        private void EnsureSkipOverlayUI(bool visible)
        {
            if (!visible)
            {
                if (_overlayCanvasGo != null) _overlayCanvasGo.SetActive(false);
                return;
            }

            if (_overlayCanvasGo == null)
            {
                _overlayCanvasGo = new GameObject("Intro_Cutscene_Overlay_Canvas");
                var canvas = _overlayCanvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 250;

                var scaler = _overlayCanvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                _overlayCanvasGo.AddComponent<GraphicRaycaster>();

                // Top & Bottom subtle 16:9 widescreen letterbox bars
                CreateLetterboxBar(_overlayCanvasGo.transform, "Letterbox_Top", true, out _letterboxTopRt, out _letterboxTopImg);
                CreateLetterboxBar(_overlayCanvasGo.transform, "Letterbox_Bottom", false, out _letterboxBottomRt, out _letterboxBottomImg);

                // Skip Pill at Bottom-Right
                var reg = RuntimeAssetRegistry.Instance;
                TMP_FontAsset font = reg != null ? (reg.kalamBoldFont != null ? reg.kalamBoldFont : reg.kalamRegularFont) : null;
                if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

                var btnGo = new GameObject("Skip_Cutscene_Button", typeof(RectTransform));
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

                // Fullscreen fade veil used on early Skip so camera cut & lighting shift feel smooth
                var veilGo = new GameObject("Cutscene_Skip_FadeVeil", typeof(RectTransform));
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

            if (!_isSkippingWithFade)
            {
                UpdateOverlayBarsAndSkipAlpha(1f);
                if (_skipBtnCanvasGroup != null) _skipBtnCanvasGroup.interactable = true;
                if (_fadeVeilImage != null) _fadeVeilImage.color = new Color(0.02f, 0.02f, 0.03f, 0f);
            }
            _overlayCanvasGo.SetActive(true);
        }

        private static void CreateLetterboxBar(Transform parent, string name, bool isTop, out RectTransform rtOut, out Image imgOut)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, isTop ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, isTop ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, isTop ? 1f : 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 74f);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.02f, 0.02f, 0.03f, 0.92f);
            img.raycastTarget = false;
            rtOut = rt;
            imgOut = img;
        }

        private static bool IsPlaytestBotPresent()
        {
            if (ApiDiBawahTanah.Testing.PlaytestBotController.Instance != null &&
                ApiDiBawahTanah.Testing.PlaytestBotController.Instance.IsBotActive)
            {
                return true;
            }
            var behaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] == null) continue;
                if (behaviours[i].GetType().Name == "AutoPlaytestBot") return true;
            }
            return false;
        }
    }
}
