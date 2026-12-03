using System.Collections;
using UnityEngine;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Audio;
using ApiDiBawahTanah.Player;

namespace ApiDiBawahTanah.Session
{
    public class RainEvent : MonoBehaviour
    {
        [SerializeField] private FireTuning tuning;
        [SerializeField] private ParticleSystem rainParticles;
        [SerializeField] private Light directionalLight;

        public bool IsRainWarningTriggered { get; private set; }
        public bool IsRaining { get; private set; }

        private FireSimulator _simulator;
        private IgnitionDirector _director;
        private Color _originalLightColor;
        private float _originalLightIntensity;
        private Coroutine _lightningRoutine;

        public void Initialize(FireTuning fireTuning, FireSimulator sim, IgnitionDirector director)
        {
            tuning = fireTuning;
            _simulator = sim;
            _director = director;
            IsRainWarningTriggered = false;
            IsRaining = false;

            if (_lightningRoutine != null)
            {
                StopCoroutine(_lightningRoutine);
                _lightningRoutine = null;
            }

            if (directionalLight == null)
            {
                var lights = Object.FindObjectsByType<Light>();
                foreach (var l in lights)
                {
                    if (l.type == LightType.Directional)
                    {
                        directionalLight = l;
                        break;
                    }
                }
            }

            if (directionalLight != null)
            {
                if (_originalLightIntensity <= 0.01f)
                {
                    _originalLightColor = directionalLight.color;
                    _originalLightIntensity = directionalLight.intensity;
                }
                else
                {
                    directionalLight.color = _originalLightColor;
                    directionalLight.intensity = _originalLightIntensity;
                }
            }

            if (rainParticles == null)
            {
                var rainObj = GameObject.Find("Rain_Particle_System");
                if (rainObj != null) rainParticles = rainObj.GetComponent<ParticleSystem>();
            }

            if (rainParticles != null)
            {
                rainParticles.Stop();
            }
        }

        public void UpdateRainProgression(float sessionTime)
        {
            if (tuning == null) return;

            // 1. Detik 450 (7:30): Awan Mendung, Kilat & Guntur (GDD 10.11 & 14)
            if (!IsRainWarningTriggered && sessionTime >= tuning.rainWarningTime)
            {
                IsRainWarningTriggered = true;
                TriggerOvercastWarning();
            }

            // 2. Detik 480 (8:00): Hujan Turun (GDD 10.11)
            if (!IsRaining && sessionTime >= tuning.sessionDuration)
            {
                IsRaining = true;
                TriggerRainStart();
            }
        }

        private void TriggerOvercastWarning()
        {
            Debug.Log("<color=cyan>[RainEvent] Detik 450: Kilat & guntur menyambar! Awan mendung bergumpal, hujan 30 detik lagi.</color>");
            GameEvents.TriggerRainWarning(tuning.sessionDuration - tuning.rainWarningTime);
            GameEvents.TriggerWarningToast("Awan mendung & guntur! Hujan turun 30 detik lagi.");

            if (_lightningRoutine != null) StopCoroutine(_lightningRoutine);
            _lightningRoutine = StartCoroutine(PlayLightningAndThunderSequence());
        }

        private IEnumerator PlayLightningAndThunderSequence()
        {
            Color overcastColor = new Color(0.55f, 0.60f, 0.70f);
            float overcastIntensity = _originalLightIntensity * 0.65f;

            // Brief double lightning flash (<= 2 pulses total, safe under WCAG 2.3.1) + thunder rumble (GDD 14 line 463)
            if (directionalLight != null)
            {
                directionalLight.color = new Color(0.92f, 0.96f, 1.0f);
                directionalLight.intensity = _originalLightIntensity * 1.95f;
            }

            yield return new WaitForSeconds(0.08f);

            if (directionalLight != null)
            {
                directionalLight.color = overcastColor;
                directionalLight.intensity = overcastIntensity;
            }

            yield return new WaitForSeconds(0.09f);

            if (directionalLight != null)
            {
                directionalLight.color = new Color(0.88f, 0.93f, 1.0f);
                directionalLight.intensity = _originalLightIntensity * 1.55f;
            }

            AudioManager.Instance?.PlayThunderRumblingSFX();
            CameraFollow.Instance?.AddTrauma(0.22f);

            yield return new WaitForSeconds(0.07f);

            if (directionalLight != null && !IsRaining)
            {
                directionalLight.color = overcastColor;
                directionalLight.intensity = overcastIntensity;
            }
            _lightningRoutine = null;
        }

        private void TriggerRainStart()
        {
            Debug.Log("<color=cyan>[RainEvent] Detik 480: HUJAN TURUN! Membasahi seluruh lahan gambut.</color>");
            GameEvents.TriggerRainStarted();
            GameEvents.TriggerWarningToast("Hujan deras turun! Bara api bawah tanah mendingin.");

            if (_simulator != null)
            {
                _simulator.IsRaining = true;
            }

            if (_director != null)
            {
                _director.IsActive = false;
            }

            if (rainParticles != null)
            {
                rainParticles.Play();
            }

            if (directionalLight != null)
            {
                directionalLight.color = new Color(0.45f, 0.55f, 0.68f);
                directionalLight.intensity = _originalLightIntensity * 0.45f;
            }
        }

        public void ForceStartRain()
        {
            IsRainWarningTriggered = true;
            if (!IsRaining)
            {
                IsRaining = true;
                TriggerRainStart();
            }
        }
    }
}
