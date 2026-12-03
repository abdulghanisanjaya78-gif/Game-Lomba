using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Fire;

namespace ApiDiBawahTanah.Audio
{
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Volume Controls")]
        [Range(0f, 1f)] [SerializeField] private float masterVolume = 1.0f;
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.85f;
        [Range(0f, 1f)] [SerializeField] private float ambienceVolume = 0.40f;
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.75f;

        [Header("Ambience & Music Clips")]
        [SerializeField] private AudioClip ambiencePeatSwamp;
        [SerializeField] private AudioClip bgmMenuCalm;
        [SerializeField] private AudioClip bgmGameplayLoop;
        [SerializeField] private AudioClip bgmGameplayUrgent;
        [SerializeField] private AudioClip victoryJingle;
        [SerializeField] private AudioClip defeatJingle;

        [Header("Weather & Fire Loop Clips (CC0)")]
        [SerializeField] private AudioClip rainLoopClip;
        [SerializeField] private AudioClip fireCrackleLoopClip;
        [SerializeField] private AudioClip thunderClip;
        [SerializeField] private AudioClip blowoutBangClip;

        [Header("Mechanic & Tool SFX")]
        [SerializeField] private AudioClip probeStrikeClip;
        [SerializeField] private AudioClip waterSprayClip;
        [SerializeField] private AudioClip steamSizzleClip;
        [SerializeField] private AudioClip trenchDigClip;
        [SerializeField] private AudioClip canalRefillLoopClip;
        [SerializeField] private AudioClip toolSwitchClip;
        [SerializeField] private AudioClip actionErrorClip;
        [SerializeField] private AudioClip wildlifeAlertClip;
        [SerializeField] private AudioClip dogBarkClip;
        [SerializeField] private AudioClip dogWhimperClip;
        [SerializeField] private AudioClip[] footstepGrassClips;

        [Header("Environmental Destruction & Weather SFX (CC0 Kenney)")]
        [SerializeField] private AudioClip[] woodCollapseClips;
        [SerializeField] private AudioClip[] heavyThudClips;

        // Dedicated AudioSources
        private AudioSource _ambienceSource;
        private AudioSource _canalSource;
        private AudioSource _rainLoopSource;
        private AudioSource _fireCrackleSource;
        private AudioSource _sfxSource;
        private AudioSource _envImpactSource;
        private AudioSource _footstepSource;
        private AudioSource _musicSource;
        private bool _endingAudioStarted;
        private AudioSource _bgmSource;
        private AudioSource _bgmUrgentSource;
        private float _bgmUrgentWeight;
        private float _bgmUrgentTarget;
        private float _bgmScanTimer;

        private AudioClip _proceduralRainClip;
        private AudioClip _proceduralFireClip;
        private FireSimulator _simulator;

        private const string PrefMasterVol = "Audio_MasterVol";
        private const string PrefBgmVol = "Audio_BgmVol";
        private const string PrefSfxVol = "Audio_SfxVol";

        public float MasterVolume => masterVolume;
        public float BgmVolume => musicVolume;
        public float SfxVolume => sfxVolume;

        private bool _isRefillingCanal;
        private float _canalTargetVolume;
        private bool _isRainAudioActive;
        private float _fireCrackleTargetVolume;
        private float _fireScanTimer;
        private float _waterSprayAudioTimer;
        private int _extinguishComboCount;
        private float _extinguishComboResetTimer;
        private float _lastExtinguishPitch = 1f;
        private Camera _mainCam;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _mainCam = Camera.main;

            masterVolume = PlayerPrefs.GetFloat(PrefMasterVol, masterVolume);
            musicVolume = PlayerPrefs.GetFloat(PrefBgmVol, musicVolume);
            sfxVolume = PlayerPrefs.GetFloat(PrefSfxVol, sfxVolume);

            SetupAudioSources();
        }

        private void Start()
        {
            StartAmbience();
            RefreshBgmState();
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void Update()
        {
            if (_waterSprayAudioTimer > 0f) _waterSprayAudioTimer -= Time.unscaledDeltaTime;
            if (_extinguishComboResetTimer > 0f)
            {
                _extinguishComboResetTimer -= Time.unscaledDeltaTime;
                if (_extinguishComboResetTimer <= 0f) _extinguishComboCount = 0;
            }

            bool pausedOrStopped = Time.timeScale <= 0.001f;
            UpdateCanalRefillFade(pausedOrStopped);
            UpdateRainAndFireLoops(pausedOrStopped);
            UpdateAdaptiveBgm(pausedOrStopped);
        }

        private void SetupAudioSources()
        {
            // 1. Ambience Source (Looping 2D background)
            _ambienceSource = gameObject.AddComponent<AudioSource>();
            _ambienceSource.loop = true;
            _ambienceSource.playOnAwake = false;
            _ambienceSource.spatialBlend = 0f; // 2D
            _ambienceSource.volume = ambienceVolume * masterVolume;

            // 2. Canal Refill Source (Looping bubbling)
            _canalSource = gameObject.AddComponent<AudioSource>();
            _canalSource.loop = true;
            _canalSource.playOnAwake = false;
            _canalSource.spatialBlend = 0f;
            _canalSource.volume = 0f;
            if (canalRefillLoopClip != null)
            {
                _canalSource.clip = canalRefillLoopClip;
            }

            // 3. One-Shot SFX Source
            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            _sfxSource.volume = sfxVolume * masterVolume;

            // 4. Footstep Source
            _footstepSource = gameObject.AddComponent<AudioSource>();
            _footstepSource.loop = false;
            _footstepSource.playOnAwake = false;
            _footstepSource.spatialBlend = 0f;
            _footstepSource.volume = sfxVolume * masterVolume * 0.45f;

            // 5. Music / Jingle Source
            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.loop = false;
            _musicSource.playOnAwake = false;
            _musicSource.spatialBlend = 0f;
            _musicSource.volume = musicVolume * masterVolume;

            // 6. Looping BGM Source
            _bgmSource = gameObject.AddComponent<AudioSource>();
            _bgmSource.loop = true;
            _bgmSource.playOnAwake = false;
            _bgmSource.spatialBlend = 0f;
            _bgmSource.volume = musicVolume * masterVolume * 0.45f;

            // 7. Environmental Impact / Thunder Source (separate pitch from UI SFX)
            _envImpactSource = gameObject.AddComponent<AudioSource>();
            _envImpactSource.loop = false;
            _envImpactSource.playOnAwake = false;
            _envImpactSource.spatialBlend = 0f;
            _envImpactSource.volume = sfxVolume * masterVolume;

            var reg = RuntimeAssetRegistry.Instance;
            if (reg != null)
            {
                if (ambiencePeatSwamp == null) ambiencePeatSwamp = reg.ambiencePeatSwamp;
                if (bgmMenuCalm == null) bgmMenuCalm = reg.bgmMenuCalm;
                if (bgmGameplayLoop == null) bgmGameplayLoop = reg.bgmGameplayLoop;
                if (bgmGameplayUrgent == null) bgmGameplayUrgent = reg.bgmGameplayUrgent;
                if (victoryJingle == null && reg.bgmEndingVictory != null) victoryJingle = reg.bgmEndingVictory;
                if (defeatJingle == null && reg.bgmEndingDefeat != null) defeatJingle = reg.bgmEndingDefeat;
                if (rainLoopClip == null) rainLoopClip = reg.rainLoopClip;
                if (fireCrackleLoopClip == null) fireCrackleLoopClip = reg.fireCrackleLoopClip;
                if (thunderClip == null) thunderClip = reg.thunderClip;
                if (blowoutBangClip == null) blowoutBangClip = reg.blowoutBangClip;
                if ((woodCollapseClips == null || woodCollapseClips.Length == 0) && reg.woodCollapseClips != null)
                    woodCollapseClips = reg.woodCollapseClips;
                if ((heavyThudClips == null || heavyThudClips.Length == 0) && reg.heavyThudClips != null)
                    heavyThudClips = reg.heavyThudClips;
            }
#if UNITY_EDITOR
            if (ambiencePeatSwamp == null)
                ambiencePeatSwamp = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/ambience_peat_swamp.ogg");
            if (bgmMenuCalm == null)
                bgmMenuCalm = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Music/bgm_menu_calm.ogg");
            if (bgmGameplayLoop == null)
                bgmGameplayLoop = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Music/bgm_gameplay_loop.ogg");
            if (bgmGameplayUrgent == null)
                bgmGameplayUrgent = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Music/bgm_gameplay_urgent.ogg");
            if (victoryJingle == null)
                victoryJingle = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Music/bgm_ending_victory.ogg");
            if (defeatJingle == null)
                defeatJingle = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Music/bgm_ending_defeat.ogg");
            if (rainLoopClip == null)
                rainLoopClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/sfx_rain_loop.ogg");
            if (fireCrackleLoopClip == null)
                fireCrackleLoopClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/sfx_fire_crackle_loop.ogg");
            if (thunderClip == null)
                thunderClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/sfx_thunder.ogg");
            if (blowoutBangClip == null)
                blowoutBangClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/sfx_blowout_bang.ogg");
            if (woodCollapseClips == null || woodCollapseClips.Length == 0)
            {
                woodCollapseClips = new AudioClip[5];
                for (int i = 0; i < 5; i++)
                    woodCollapseClips[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/ThirdParty/Kenney/Audio/Impact/impactWood_heavy_00{i}.ogg");
            }
            if (heavyThudClips == null || heavyThudClips.Length == 0)
            {
                heavyThudClips = new AudioClip[5];
                for (int i = 0; i < 5; i++)
                    heavyThudClips[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/ThirdParty/Kenney/Audio/Impact/impactSoft_heavy_00{i}.ogg");
            }
#endif

            // 8. Rain Ambience Loop (real CC0 OGG with procedural fallback if unassigned)
            AudioClip chosenRain = rainLoopClip != null ? rainLoopClip : (_proceduralRainClip = BuildProceduralRainLoopClip());
            _rainLoopSource = CreateLooping2DSource(chosenRain, 0f);

            // 9. Proximity Fire Crackle Loop (real CC0 OGG with procedural fallback if unassigned)
            AudioClip chosenFire = fireCrackleLoopClip != null ? fireCrackleLoopClip : (_proceduralFireClip = BuildProceduralFireCrackleClip());
            _fireCrackleSource = CreateLooping2DSource(chosenFire, 0f);

            // 10. Adaptive Urgent Gameplay BGM Layer (crossfades smoothly when fire escalates)
            _bgmUrgentSource = CreateLooping2DSource(bgmGameplayUrgent, 0f);
        }

        private void SubscribeEvents()
        {
            GameEvents.OnToolChanged += HandleToolChanged;
            GameEvents.OnActionStarted += HandleActionStarted;
            GameEvents.OnWaterSprayed += HandleWaterSprayed;
            GameEvents.OnCellDoused += HandleCellDoused;
            GameEvents.OnCellExtinguished += HandleCellExtinguished;
            GameEvents.OnScorchedWashedClean += HandleCellExtinguished;
            GameEvents.OnCanalRefillStatusChanged += HandleCanalRefillStatusChanged;
            GameEvents.OnActionFailed += HandleActionFailed;
            GameEvents.OnWildlifeAgitated += HandleWildlifeAgitated;
            GameEvents.OnLevelStarted += HandleLevelStarted;
            GameEvents.OnLevelEnded += HandleLevelEnded;
            GameEvents.OnExplosiveFireArmed += HandleExplosiveFireArmed;
            GameEvents.OnExplosiveFireDefused += HandleExplosiveFireDefused;
            GameEvents.OnCardDraftOpened += HandleCardDraftOpened;
            GameEvents.OnRainStarted += HandleRainStarted;
            GameEvents.OnWaterTankFilled += HandleWaterTankFilled;
            GameEvents.OnTrenchChargeRegenerated += HandleTrenchChargeRegenerated;
            GameEvents.OnWaterUltimateReady += HandleWaterUltimateReady;
        }

        private void UnsubscribeEvents()
        {
            GameEvents.OnToolChanged -= HandleToolChanged;
            GameEvents.OnActionStarted -= HandleActionStarted;
            GameEvents.OnWaterSprayed -= HandleWaterSprayed;
            GameEvents.OnCellDoused -= HandleCellDoused;
            GameEvents.OnCellExtinguished -= HandleCellExtinguished;
            GameEvents.OnScorchedWashedClean -= HandleCellExtinguished;
            GameEvents.OnCanalRefillStatusChanged -= HandleCanalRefillStatusChanged;
            GameEvents.OnActionFailed -= HandleActionFailed;
            GameEvents.OnWildlifeAgitated -= HandleWildlifeAgitated;
            GameEvents.OnLevelStarted -= HandleLevelStarted;
            GameEvents.OnLevelEnded -= HandleLevelEnded;
            GameEvents.OnExplosiveFireArmed -= HandleExplosiveFireArmed;
            GameEvents.OnExplosiveFireDefused -= HandleExplosiveFireDefused;
            GameEvents.OnCardDraftOpened -= HandleCardDraftOpened;
            GameEvents.OnRainStarted -= HandleRainStarted;
            GameEvents.OnWaterTankFilled -= HandleWaterTankFilled;
            GameEvents.OnTrenchChargeRegenerated -= HandleTrenchChargeRegenerated;
            GameEvents.OnWaterUltimateReady -= HandleWaterUltimateReady;
        }

        public void StartAmbience()
        {
            if (ambiencePeatSwamp != null && _ambienceSource != null)
            {
                _ambienceSource.clip = ambiencePeatSwamp;
                _ambienceSource.volume = ambienceVolume * masterVolume;
                _ambienceSource.Play();
            }
        }

        private void HandleToolChanged(int toolIndex)
        {
            PlaySFX(toolSwitchClip, 0.7f, Random.Range(0.98f, 1.04f));
        }

        private void HandleActionStarted(string actionName, float duration)
        {
            if (actionName.Contains("Tusuk"))
            {
                PlaySFX(probeStrikeClip, 0.9f, Random.Range(0.95f, 1.05f));
            }
            else if (actionName.Contains("Gali") || actionName.Contains("Parit"))
            {
                PlaySFX(trenchDigClip, 0.85f, Random.Range(0.92f, 1.06f));
            }
        }

        private void HandleWaterSprayed(Vector3 fromPos, Vector3 toPos)
        {
            if (_waterSprayAudioTimer > 0f) return;
            _waterSprayAudioTimer = 0.16f;
            PlaySFX(waterSprayClip, 0.65f, Random.Range(0.95f, 1.07f));
        }

        private void HandleCellExtinguished(GridCoord coord)
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsGameActive || _isRainAudioActive) return;

            _extinguishComboCount = Mathf.Min(8, _extinguishComboCount + 1);
            _extinguishComboResetTimer = 1.8f;
            float comboPitch = Mathf.Clamp(1.02f + (_extinguishComboCount - 1) * 0.06f, 1.02f, 1.44f);
            _lastExtinguishPitch = comboPitch;

            if (toolSwitchClip != null) PlaySFX(toolSwitchClip, 0.70f, comboPitch);
            if (steamSizzleClip != null) PlaySFX(steamSizzleClip, 0.45f, Mathf.Min(1.38f, comboPitch * 1.05f));
        }

        private void HandleCellDoused(GridCoord coord, float preHeat)
        {
            // Jika cell memiliki panas bara (>= 0.20), mainkan suara mendesis steam sizzle
            if (preHeat >= 0.20f)
            {
                float sizzleVol = Mathf.Lerp(0.5f, 1.0f, preHeat);
                PlaySFX(steamSizzleClip, sizzleVol, Random.Range(0.94f, 1.06f));
            }
        }

        private void HandleCanalRefillStatusChanged(bool isRefilling)
        {
            _isRefillingCanal = isRefilling;
            _canalTargetVolume = isRefilling ? (sfxVolume * masterVolume * 0.75f) : 0f;

            if (isRefilling && Time.timeScale > 0.001f && _canalSource != null && !_canalSource.isPlaying)
            {
                _canalSource.Play();
            }
        }

        private void UpdateCanalRefillFade(bool pausedOrStopped)
        {
            if (_canalSource == null) return;

            if (pausedOrStopped)
            {
                if (_canalSource.isPlaying) _canalSource.Pause();
                _canalSource.volume = 0f;
                return;
            }

            if (_isRefillingCanal && !_canalSource.isPlaying)
            {
                _canalSource.UnPause();
                if (!_canalSource.isPlaying) _canalSource.Play();
            }

            float targetVol = _isRefillingCanal ? (sfxVolume * masterVolume * 0.75f) : 0f;
            _canalSource.volume = Mathf.MoveTowards(_canalSource.volume, targetVol, Time.unscaledDeltaTime * 3.5f);

            if (_canalSource.volume <= 0.001f && !_isRefillingCanal && _canalSource.isPlaying)
            {
                _canalSource.Stop();
            }
        }

        private void HandleActionFailed(string reason)
        {
            PlaySFX(actionErrorClip, 0.75f, 1.0f);
        }

        private void HandleWildlifeAgitated(Wildlife.WildlifeAgent agent, string reason)
        {
            PlaySFX(wildlifeAlertClip, 0.85f, Random.Range(1.05f, 1.15f));
        }

        private void HandleLevelStarted()
        {
            _endingAudioStarted = false;
            _isRainAudioActive = false;
            _isRefillingCanal = false;
            _fireCrackleTargetVolume = 0f;
            _bgmUrgentWeight = 0f;
            _bgmUrgentTarget = 0f;
            if (_rainLoopSource != null && _rainLoopSource.isPlaying) _rainLoopSource.Stop();
            if (_fireCrackleSource != null && _fireCrackleSource.isPlaying) _fireCrackleSource.Stop();
            if (_canalSource != null && _canalSource.isPlaying) _canalSource.Stop();
            if (_musicSource != null && _musicSource.isPlaying) _musicSource.Stop();
            _simulator = Object.FindAnyObjectByType<FireSimulator>();
            RefreshBgmState();
        }

        private void HandleRainStarted()
        {
            _isRainAudioActive = true;
            if (_rainLoopSource != null && !_rainLoopSource.isPlaying)
            {
                _rainLoopSource.volume = 0f;
                _rainLoopSource.Play();
            }
        }

        private void HandleWaterTankFilled()
        {
            if (toolSwitchClip != null) PlaySFX(toolSwitchClip, 0.75f, 1.48f);
        }

        private void HandleTrenchChargeRegenerated(int current)
        {
            if (toolSwitchClip != null) PlaySFX(toolSwitchClip, 0.55f, 1.18f);
        }

        private void HandleWaterUltimateReady()
        {
            if (toolSwitchClip != null) PlaySFX(toolSwitchClip, 0.90f, 1.62f);
        }

        private void HandleExplosiveFireArmed(GridCoord coord, Vector3 pos, float fuse)
        {
            if (wildlifeAlertClip != null) PlaySFX(wildlifeAlertClip, 0.90f, 0.78f);
        }

        private void HandleExplosiveFireDefused(GridCoord coord)
        {
            PlayBuffChime();
        }

        private void HandleCardDraftOpened(Buffs.BuffCardData[] choices)
        {
            PlayBuffChime();
        }

        public void BeginEndingAudio(bool won)
        {
            if (_endingAudioStarted) return;
            _endingAudioStarted = true;

            _isRefillingCanal = false;
            _fireCrackleTargetVolume = 0f;
            _bgmUrgentWeight = 0f;
            _bgmUrgentTarget = 0f;
            if (_canalSource != null && _canalSource.isPlaying) _canalSource.Stop();
            if (_fireCrackleSource != null && _fireCrackleSource.isPlaying) _fireCrackleSource.Stop();
            if (!won) _isRainAudioActive = false;
            if (_bgmSource != null && _bgmSource.isPlaying) _bgmSource.Stop();
            if (_bgmUrgentSource != null && _bgmUrgentSource.isPlaying) _bgmUrgentSource.Stop();
            if (won)
            {
                PlayMusic(victoryJingle);
            }
            else
            {
                PlayMusic(defeatJingle);
            }
        }

        private void HandleLevelEnded(bool won, string reason)
        {
            BeginEndingAudio(won);
        }

        public void RefreshBgmState()
        {
            bool menuOpen = UI.MainMenuUI.Instance != null && UI.MainMenuUI.Instance.IsMenuOpen;
            PlayBGM(menuOpen ? bgmMenuCalm : bgmGameplayLoop);
        }

        public void PlayBGM(AudioClip clip)
        {
            if (_bgmSource == null || clip == null) return;
            if (_bgmSource.clip == clip && _bgmSource.isPlaying) return;
            _bgmSource.clip = clip;
            float baseVol = musicVolume * masterVolume * 0.45f;
            _bgmSource.volume = baseVol * (clip == bgmGameplayLoop ? (1f - _bgmUrgentWeight) : 1f);
            _bgmSource.Play();

            if (_bgmUrgentSource != null)
            {
                if (clip == bgmGameplayLoop && bgmGameplayUrgent != null)
                {
                    if (_bgmUrgentSource.clip != bgmGameplayUrgent) _bgmUrgentSource.clip = bgmGameplayUrgent;
                    _bgmUrgentSource.volume = baseVol * _bgmUrgentWeight;
                    if (!_bgmUrgentSource.isPlaying) _bgmUrgentSource.Play();
                }
                else if (_bgmUrgentSource.isPlaying)
                {
                    _bgmUrgentSource.Stop();
                }
            }
        }

        private void UpdateAdaptiveBgm(bool pausedOrStopped)
        {
            if (_bgmSource == null || _bgmUrgentSource == null || bgmGameplayUrgent == null) return;
            var gm = GameManager.Instance;
            bool playingGameplay = !pausedOrStopped && !_endingAudioStarted && gm != null && gm.IsGameActive && _bgmSource.clip == bgmGameplayLoop;

            if (!playingGameplay)
            {
                if (_bgmUrgentSource.isPlaying && (_endingAudioStarted || gm == null || !gm.IsGameActive))
                {
                    _bgmUrgentSource.Stop();
                }
                return;
            }

            _bgmScanTimer -= Time.unscaledDeltaTime;
            if (_bgmScanTimer <= 0f)
            {
                _bgmScanTimer = 0.35f;
                bool crisis = false;
                if (!_isRainAudioActive)
                {
                    if (Village.VillageIntegrity.Instance != null && Village.VillageIntegrity.Instance.CurrentIntegrity < 55f)
                    {
                        crisis = true;
                    }
                    else
                    {
                        if (_simulator == null) _simulator = Object.FindAnyObjectByType<FireSimulator>();
                        if (_simulator != null && _simulator.Grid != null && _simulator.Tuning != null)
                        {
                            int burning = 0;
                            var grid = _simulator.Grid;
                            float burnT = _simulator.Tuning.burningThreshold;
                            float scorchT = _simulator.Tuning.scorchedThreshold;
                            for (int x = 0; x < grid.Width && !crisis; x++)
                            {
                                for (int z = 0; z < grid.Height; z++)
                                {
                                    float h = grid.GetHeat(x, z);
                                    if (h >= burnT && h < scorchT)
                                    {
                                        burning++;
                                        if (burning >= 10) { crisis = true; break; }
                                    }
                                }
                            }
                        }
                    }
                }
                _bgmUrgentTarget = crisis ? 1f : 0f;
            }

            _bgmUrgentWeight = Mathf.MoveTowards(_bgmUrgentWeight, _bgmUrgentTarget, Time.unscaledDeltaTime * 0.45f);
            float baseVol = musicVolume * masterVolume * 0.45f;
            _bgmSource.volume = baseVol * (1f - _bgmUrgentWeight);
            if (!_bgmUrgentSource.isPlaying && _bgmUrgentWeight > 0.005f)
            {
                _bgmUrgentSource.clip = bgmGameplayUrgent;
                _bgmUrgentSource.Play();
            }
            _bgmUrgentSource.volume = baseVol * _bgmUrgentWeight;
        }

        public void PlayFootstep()
        {
            if (footstepGrassClips == null || footstepGrassClips.Length == 0) return;
            var clip = footstepGrassClips[Random.Range(0, footstepGrassClips.Length)];
            if (clip != null && _footstepSource != null)
            {
                _footstepSource.pitch = Random.Range(0.90f, 1.10f);
                _footstepSource.PlayOneShot(clip, sfxVolume * masterVolume * 0.40f);
            }
        }

        public void PlayDogBark()
        {
            if (dogBarkClip != null)
            {
                PlaySFX(dogBarkClip, 0.95f, Random.Range(0.95f, 1.05f));
            }
        }

        public void PlayDogWhimper()
        {
            if (dogWhimperClip != null)
            {
                PlaySFX(dogWhimperClip, 0.85f, Random.Range(0.96f, 1.04f));
            }
        }

        public void PlayWarningSound()
        {
            if (actionErrorClip != null)
            {
                PlaySFX(actionErrorClip, 0.9f, 0.85f);
            }
            else if (wildlifeAlertClip != null)
            {
                PlaySFX(wildlifeAlertClip, 0.85f, 0.9f);
            }
        }

        public void PlayBuffChime()
        {
            if (toolSwitchClip != null)
            {
                PlaySFX(toolSwitchClip, 0.95f, 1.25f);
            }
        }

        public void PlaySFX(AudioClip clip, float volume = 1.0f, float pitch = 1.0f)
        {
            if (clip == null || _sfxSource == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, volume * sfxVolume * masterVolume);
        }

        public void PlayMusic(AudioClip clip)
        {
            if (clip == null || _musicSource == null) return;
            _musicSource.clip = clip;
            _musicSource.volume = musicVolume * masterVolume;
            _musicSource.Play();
        }

        public void PlayTreeCollapseSFX(Vector3 worldPos, float maxDistance = 28f)
        {
            float falloff = ComputeDistanceGain(worldPos, maxDistance);
            if (falloff <= 0.02f) return;

            if (woodCollapseClips != null && woodCollapseClips.Length > 0 && _sfxSource != null)
            {
                var wood = woodCollapseClips[Random.Range(0, woodCollapseClips.Length)];
                if (wood != null) PlaySFX(wood, 0.95f * falloff, Random.Range(0.76f, 0.92f));
            }
            if (heavyThudClips != null && heavyThudClips.Length > 0 && _envImpactSource != null)
            {
                var thud = heavyThudClips[Random.Range(0, heavyThudClips.Length)];
                if (thud != null)
                {
                    _envImpactSource.pitch = Random.Range(0.58f, 0.72f);
                    _envImpactSource.PlayOneShot(thud, 0.95f * falloff * sfxVolume * masterVolume);
                }
            }
        }

        public void PlaySurfaceBlowoutSFX(Vector3 worldPos, float maxDistance = 24f)
        {
            float falloff = ComputeDistanceGain(worldPos, maxDistance);
            if (falloff <= 0.02f) return;

            if (blowoutBangClip != null && _envImpactSource != null)
            {
                _envImpactSource.pitch = Random.Range(0.92f, 1.08f);
                _envImpactSource.PlayOneShot(blowoutBangClip, 0.72f * falloff * sfxVolume * masterVolume);
            }
            else if (heavyThudClips != null && heavyThudClips.Length > 0 && _envImpactSource != null)
            {
                var thud = heavyThudClips[Random.Range(0, heavyThudClips.Length)];
                if (thud != null)
                {
                    _envImpactSource.pitch = Random.Range(0.82f, 1.02f);
                    _envImpactSource.PlayOneShot(thud, 0.75f * falloff * sfxVolume * masterVolume);
                }
            }
            if (steamSizzleClip != null)
            {
                PlaySFX(steamSizzleClip, 0.48f * falloff, Random.Range(0.88f, 1.04f));
            }
        }

        public void PlayEndingDisasterImpact(Vector3 worldPos)
        {
            if (blowoutBangClip != null && _envImpactSource != null)
            {
                _envImpactSource.pitch = 0.88f;
                _envImpactSource.PlayOneShot(blowoutBangClip, 0.78f * sfxVolume * masterVolume);
            }
            if (woodCollapseClips != null && woodCollapseClips.Length > 0 && _sfxSource != null)
            {
                var wood = woodCollapseClips[Random.Range(0, woodCollapseClips.Length)];
                if (wood != null) PlaySFX(wood, 0.85f, 0.82f);
            }
            if (heavyThudClips != null && heavyThudClips.Length > 0 && _envImpactSource != null)
            {
                var thud = heavyThudClips[Random.Range(0, heavyThudClips.Length)];
                if (thud != null)
                {
                    _envImpactSource.pitch = 0.65f;
                    _envImpactSource.PlayOneShot(thud, 0.85f * sfxVolume * masterVolume);
                }
            }
            if (steamSizzleClip != null)
            {
                PlaySFX(steamSizzleClip, 0.55f, 0.75f);
            }
        }

        public void PlayThunderRumblingSFX()
        {
            if (thunderClip != null && _envImpactSource != null)
            {
                _envImpactSource.pitch = Random.Range(0.92f, 1.06f);
                _envImpactSource.PlayOneShot(thunderClip, 0.90f * sfxVolume * masterVolume);
                return;
            }
            if (heavyThudClips == null || heavyThudClips.Length == 0 || _envImpactSource == null) return;
            var thud1 = heavyThudClips[0];
            var thud2 = heavyThudClips[heavyThudClips.Length - 1];
            _envImpactSource.pitch = 0.42f;
            if (thud1 != null) _envImpactSource.PlayOneShot(thud1, sfxVolume * masterVolume);
            if (thud2 != null) _envImpactSource.PlayOneShot(thud2, 0.85f * sfxVolume * masterVolume);
        }

        public void PlayHydroBombLaunchSFX()
        {
            if (waterSprayClip != null) PlaySFX(waterSprayClip, 0.85f, 0.72f);
            if (toolSwitchClip != null) PlaySFX(toolSwitchClip, 0.65f, 1.35f);
        }

        public void PlayHydroBombDetonationSFX(Vector3 worldPos)
        {
            float falloff = Mathf.Max(0.45f, ComputeDistanceGain(worldPos, 40f));
            if (blowoutBangClip != null && _envImpactSource != null)
            {
                _envImpactSource.pitch = Random.Range(0.90f, 1.02f);
                _envImpactSource.PlayOneShot(blowoutBangClip, 0.90f * falloff * sfxVolume * masterVolume);
            }
            else if (heavyThudClips != null && heavyThudClips.Length > 0 && _envImpactSource != null)
            {
                var thud = heavyThudClips[0];
                if (thud != null)
                {
                    _envImpactSource.pitch = 0.62f;
                    _envImpactSource.PlayOneShot(thud, 1.0f * falloff * sfxVolume * masterVolume);
                }
            }
            if (waterSprayClip != null) PlaySFX(waterSprayClip, 1.0f * falloff, 0.88f);
            if (steamSizzleClip != null) PlaySFX(steamSizzleClip, 0.72f * falloff, 0.92f);
        }

        private float ComputeDistanceGain(Vector3 worldPos, float maxDistance)
        {
            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null) return 0.7f;
            Vector3 refPos = Player.CameraFollow.Instance != null
                ? (_mainCam.transform.position - new Vector3(0f, 13.5f, -9.0f))
                : _mainCam.transform.position;
            float dist = Vector3.Distance(refPos, worldPos);
            if (dist >= maxDistance) return 0f;
            float t = 1f - Mathf.Clamp01(dist / Mathf.Max(0.1f, maxDistance));
            return t * t;
        }

        public void SetMasterVolume(float vol)
        {
            masterVolume = Mathf.Clamp01(vol);
            PlayerPrefs.SetFloat(PrefMasterVol, masterVolume);
            PlayerPrefs.Save();
            ApplyAudioSourceVolumes();
        }

        public void SetBgmVolume(float vol)
        {
            musicVolume = Mathf.Clamp01(vol);
            PlayerPrefs.SetFloat(PrefBgmVol, musicVolume);
            PlayerPrefs.Save();
            ApplyAudioSourceVolumes();
        }

        public void SetSfxVolume(float vol)
        {
            sfxVolume = Mathf.Clamp01(vol);
            PlayerPrefs.SetFloat(PrefSfxVol, sfxVolume);
            PlayerPrefs.Save();
            ApplyAudioSourceVolumes();
        }

        private void ApplyAudioSourceVolumes()
        {
            if (_ambienceSource != null) _ambienceSource.volume = ambienceVolume * masterVolume;
            if (_sfxSource != null) _sfxSource.volume = sfxVolume * masterVolume;
            if (_envImpactSource != null) _envImpactSource.volume = sfxVolume * masterVolume;
            if (_musicSource != null) _musicSource.volume = musicVolume * masterVolume;
            float baseBgm = musicVolume * masterVolume * 0.45f;
            if (_bgmSource != null) _bgmSource.volume = baseBgm * (_bgmSource.clip == bgmGameplayLoop ? (1f - _bgmUrgentWeight) : 1f);
            if (_bgmUrgentSource != null) _bgmUrgentSource.volume = baseBgm * _bgmUrgentWeight;
        }

        private AudioSource CreateLooping2DSource(AudioClip clip, float initialVolume)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.clip = clip;
            src.volume = initialVolume;
            return src;
        }

        private void UpdateRainAndFireLoops(bool pausedOrStopped)
        {
            float dt = Time.unscaledDeltaTime;

            // Rain loop audio
            if (_rainLoopSource != null)
            {
                if (pausedOrStopped && GameManager.Instance != null && GameManager.Instance.IsGameActive)
                {
                    if (_rainLoopSource.isPlaying) _rainLoopSource.Pause();
                }
                else
                {
                    float maxRainVol = (GameManager.Instance != null && GameManager.Instance.IsGameActive)
                        ? sfxVolume * masterVolume * 0.55f
                        : sfxVolume * masterVolume * 0.25f;
                    float targetRain = _isRainAudioActive ? maxRainVol : 0f;
                    if (_isRainAudioActive && !_rainLoopSource.isPlaying)
                    {
                        _rainLoopSource.UnPause();
                        if (!_rainLoopSource.isPlaying) _rainLoopSource.Play();
                    }
                    _rainLoopSource.volume = Mathf.MoveTowards(_rainLoopSource.volume, targetRain, dt * 0.85f);
                    if (!_isRainAudioActive && _rainLoopSource.volume <= 0.001f && _rainLoopSource.isPlaying)
                    {
                        _rainLoopSource.Stop();
                    }
                }
            }

            // Dynamic proximity fire crackle loop (throttled scan every 0.25s)
            if (_fireCrackleSource != null)
            {
                var ed = Cutscenes.EndingCutsceneDirector.Instance;
                if (ed != null && !ed.EndingWon && (ed.IsEndingPlaying || ed.IsShowingResultBackdrop))
                {
                    if (!_fireCrackleSource.isPlaying)
                    {
                        _fireCrackleSource.UnPause();
                        if (!_fireCrackleSource.isPlaying) _fireCrackleSource.Play();
                    }
                    float tVol = ed.IsEndingPlaying ? sfxVolume * masterVolume * 0.55f : sfxVolume * masterVolume * 0.25f;
                    _fireCrackleSource.volume = Mathf.MoveTowards(_fireCrackleSource.volume, tVol, dt * 1.5f);
                    return;
                }

                var gm = GameManager.Instance;
                bool canCrack = !pausedOrStopped && gm != null && gm.IsGameActive && !_isRainAudioActive &&
                                (TutorialDirector.Instance == null || !TutorialDirector.Instance.ShouldPauseEscalation);
                if (!canCrack)
                {
                    if (_fireCrackleSource.isPlaying) _fireCrackleSource.Pause();
                    _fireCrackleSource.volume = 0f;
                    return;
                }

                _fireScanTimer -= dt;
                if (_fireScanTimer <= 0f)
                {
                    _fireScanTimer = 0.25f;
                    _fireCrackleTargetVolume = ComputeFireCrackleTargetVolume();
                }

                if (_fireCrackleTargetVolume > 0.005f && !_fireCrackleSource.isPlaying)
                {
                    _fireCrackleSource.UnPause();
                    if (!_fireCrackleSource.isPlaying) _fireCrackleSource.Play();
                }

                _fireCrackleSource.volume = Mathf.MoveTowards(_fireCrackleSource.volume, _fireCrackleTargetVolume, dt * 1.4f);
                if (_fireCrackleTargetVolume <= 0.001f && _fireCrackleSource.volume <= 0.001f && _fireCrackleSource.isPlaying)
                {
                    _fireCrackleSource.Stop();
                }
            }
        }

        private float ComputeFireCrackleTargetVolume()
        {
            if (_simulator == null) _simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (_simulator == null || _simulator.Grid == null || _simulator.Tuning == null) return 0f;

            if (_mainCam == null) _mainCam = Camera.main;
            Vector3 refPos = _mainCam != null ? (_mainCam.transform.position - new Vector3(0f, 13.5f, -9.0f)) : Vector3.zero;
            float cs = _simulator.Tuning.cellSize;
            float smolderT = _simulator.Tuning.smolderingThreshold;
            float scorchT = _simulator.Tuning.scorchedThreshold;

            var grid = _simulator.Grid;
            float intensitySum = 0f;
            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    float h = grid.GetHeat(x, z);
                    if (h < smolderT || h >= scorchT) continue;
                    float dx = x * cs - refPos.x;
                    float dz = z * cs - refPos.z;
                    float dSq = dx * dx + dz * dz;
                    if (dSq > 324f) continue; // > 18m
                    float distWeight = 1f - (dSq / 324f);
                    intensitySum += distWeight * Mathf.InverseLerp(smolderT, 0.9f, h);
                }
            }

            float norm = Mathf.Clamp01(intensitySum / 6.0f);
            return norm * sfxVolume * masterVolume * 0.42f;
        }

        private static AudioClip BuildProceduralRainLoopClip()
        {
            const int sampleRate = 22050;
            const int samples = sampleRate * 2;
            float[] data = new float[samples];
            var rng = new System.Random(4801);
            float lp = 0f, lp2 = 0f;

            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Soft band-shaped rainfall texture + subtle droplet pops
                lp = Mathf.Lerp(lp, white, 0.22f);
                lp2 = Mathf.Lerp(lp2, lp, 0.35f);
                float drop = (rng.NextDouble() > 0.996) ? (float)(rng.NextDouble() * 0.35) : 0f;
                float val = (lp * 0.45f + (lp - lp2) * 0.35f + drop) * 0.42f;
                data[i] = Mathf.Clamp(val, -0.8f, 0.8f);
            }
            ApplySeamlessLoopCrossfade(data, 512);

            var clip = AudioClip.Create("Procedural_Rain_Loop", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildProceduralFireCrackleClip()
        {
            const int sampleRate = 22050;
            const int samples = sampleRate * 2;
            float[] data = new float[samples];
            var rng = new System.Random(9001);
            float rumble = 0f;
            float prev = 0f;

            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                rumble = Mathf.Lerp(rumble, white, 0.045f);
                float popEnv = (rng.NextDouble() > 0.991) ? (float)(0.45 + rng.NextDouble() * 0.45) : 0f;
                float crackle = (white - prev) * popEnv;
                prev = white;
                float val = (rumble * 0.55f + crackle * 0.55f) * 0.55f;
                data[i] = Mathf.Clamp(val, -0.85f, 0.85f);
            }
            ApplySeamlessLoopCrossfade(data, 512);

            var clip = AudioClip.Create("Procedural_Fire_Crackle_Loop", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void ApplySeamlessLoopCrossfade(float[] data, int fadeLen)
        {
            int n = data.Length;
            int len = Mathf.Min(fadeLen, n / 4);
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                int tailIdx = n - len + i;
                float blended = Mathf.Lerp(data[tailIdx], data[i], t);
                data[i] = blended;
            }
        }
    }
}
