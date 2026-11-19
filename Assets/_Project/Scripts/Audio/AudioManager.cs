using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;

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
        [SerializeField] private AudioClip victoryJingle;
        [SerializeField] private AudioClip defeatJingle;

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

        // Dedicated AudioSources
        private AudioSource _ambienceSource;
        private AudioSource _canalSource;
        private AudioSource _sfxSource;
        private AudioSource _footstepSource;
        private AudioSource _musicSource;

        private bool _isRefillingCanal;
        private float _canalTargetVolume;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            SetupAudioSources();
        }

        private void Start()
        {
            StartAmbience();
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
            UpdateCanalRefillFade();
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
        }

        private void SubscribeEvents()
        {
            GameEvents.OnToolChanged += HandleToolChanged;
            GameEvents.OnActionStarted += HandleActionStarted;
            GameEvents.OnWaterSprayed += HandleWaterSprayed;
            GameEvents.OnCellDoused += HandleCellDoused;
            GameEvents.OnCanalRefillStatusChanged += HandleCanalRefillStatusChanged;
            GameEvents.OnActionFailed += HandleActionFailed;
            GameEvents.OnWildlifeAgitated += HandleWildlifeAgitated;
            GameEvents.OnLevelEnded += HandleLevelEnded;
        }

        private void UnsubscribeEvents()
        {
            GameEvents.OnToolChanged -= HandleToolChanged;
            GameEvents.OnActionStarted -= HandleActionStarted;
            GameEvents.OnWaterSprayed -= HandleWaterSprayed;
            GameEvents.OnCellDoused -= HandleCellDoused;
            GameEvents.OnCanalRefillStatusChanged -= HandleCanalRefillStatusChanged;
            GameEvents.OnActionFailed -= HandleActionFailed;
            GameEvents.OnWildlifeAgitated -= HandleWildlifeAgitated;
            GameEvents.OnLevelEnded -= HandleLevelEnded;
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
            PlaySFX(waterSprayClip, 0.8f, Random.Range(0.95f, 1.08f));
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

            if (isRefilling && !_canalSource.isPlaying)
            {
                _canalSource.Play();
            }
        }

        private void UpdateCanalRefillFade()
        {
            if (_canalSource == null) return;

            _canalSource.volume = Mathf.MoveTowards(_canalSource.volume, _canalTargetVolume, Time.deltaTime * 3.5f);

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

        private void HandleLevelEnded(bool won, string reason)
        {
            if (won)
            {
                PlayMusic(victoryJingle);
            }
            else
            {
                PlayMusic(defeatJingle);
            }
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

        public void SetMasterVolume(float vol)
        {
            masterVolume = Mathf.Clamp01(vol);
            if (_ambienceSource != null) _ambienceSource.volume = ambienceVolume * masterVolume;
            if (_sfxSource != null) _sfxSource.volume = sfxVolume * masterVolume;
            if (_musicSource != null) _musicSource.volume = musicVolume * masterVolume;
        }
    }
}
