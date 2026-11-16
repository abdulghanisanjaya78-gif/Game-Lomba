using UnityEngine;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Audio;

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

        public void Initialize(FireTuning fireTuning, FireSimulator sim, IgnitionDirector director)
        {
            tuning = fireTuning;
            _simulator = sim;
            _director = director;
            IsRainWarningTriggered = false;
            IsRaining = false;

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
                _originalLightColor = directionalLight.color;
                _originalLightIntensity = directionalLight.intensity;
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

            // 1. Detik 450 (7:30): Awan Mendung & Peringatan Hujan (GDD 10.11)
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
            Debug.Log("<color=cyan>[RainEvent] Detik 450: Awan mendung bergumpal! Hujan 30 detik lagi.</color>");
            GameEvents.TriggerRainWarning(tuning.sessionDuration - tuning.rainWarningTime);
            GameEvents.TriggerWarningToast("Awan mendung tebal! Hujan turun 30 detik lagi.");

            if (directionalLight != null)
            {
                // Darken sky to overcast stormy blue-grey
                directionalLight.color = new Color(0.55f, 0.60f, 0.70f);
                directionalLight.intensity = _originalLightIntensity * 0.65f;
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayWarningSound();
            }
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
    }
}
