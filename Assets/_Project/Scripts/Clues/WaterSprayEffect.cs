using UnityEngine;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.Clues
{
    public class WaterSprayEffect : MonoBehaviour
    {
        [Header("Material")]
        [SerializeField] private Material waterMaterial;

        private ParticleSystem _splashPS;
        private ParticleSystem _streamPS;

        private void Awake()
        {
            SetupParticleSystems();
        }

        private void OnEnable()
        {
            GameEvents.OnWaterSprayed += HandleWaterSprayed;
        }

        private void OnDisable()
        {
            GameEvents.OnWaterSprayed -= HandleWaterSprayed;
        }

        private void SetupParticleSystems()
        {
            // 1. Splash Particle System
            var splashObj = new GameObject("VFX_Water_Splash");
            splashObj.transform.SetParent(transform);
            splashObj.transform.localPosition = Vector3.zero;

            _splashPS = splashObj.AddComponent<ParticleSystem>();
            var splashMain = _splashPS.main;
            splashMain.loop = false;
            splashMain.playOnAwake = false;
            splashMain.simulationSpace = ParticleSystemSimulationSpace.World;
            splashMain.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
            splashMain.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            splashMain.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            splashMain.startColor = new Color(0.25f, 0.75f, 1.0f, 0.85f);
            splashMain.gravityModifier = 0.8f; // Air jatuh ke bawah

            var splashEmission = _splashPS.emission;
            splashEmission.enabled = false;

            var splashShape = _splashPS.shape;
            splashShape.enabled = false;

            var splashColor = _splashPS.colorOverLifetime;
            splashColor.enabled = true;
            Gradient splashGrad = new Gradient();
            splashGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.4f, 0.85f, 1f), 0f), new GradientColorKey(new Color(0.2f, 0.6f, 0.9f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            splashColor.color = splashGrad;

            var splashRend = splashObj.GetComponent<ParticleSystemRenderer>();
            splashRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (waterMaterial != null) splashRend.sharedMaterial = waterMaterial;

            // 2. Stream / Arc Particle System
            var streamObj = new GameObject("VFX_Water_Stream");
            streamObj.transform.SetParent(transform);
            streamObj.transform.localPosition = Vector3.zero;

            _streamPS = streamObj.AddComponent<ParticleSystem>();
            var streamMain = _streamPS.main;
            streamMain.loop = false;
            streamMain.playOnAwake = false;
            streamMain.simulationSpace = ParticleSystemSimulationSpace.World;
            streamMain.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            streamMain.startSpeed = new ParticleSystem.MinMaxCurve(8f, 14f);
            streamMain.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            streamMain.startColor = new Color(0.35f, 0.85f, 1.0f, 0.9f);
            streamMain.gravityModifier = 0.5f;

            var streamEmission = _streamPS.emission;
            streamEmission.enabled = false;

            var streamShape = _streamPS.shape;
            streamShape.enabled = false;

            var streamRend = streamObj.GetComponent<ParticleSystemRenderer>();
            streamRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (waterMaterial != null) streamRend.sharedMaterial = waterMaterial;
        }

        private void HandleWaterSprayed(Vector3 origin, Vector3 target)
        {
            Vector3 startPos = origin + new Vector3(0f, 1.0f, 0f); // Dari ketinggian dada pemain
            Vector3 dir = (target - startPos);
            float dist = dir.magnitude;
            Vector3 velocity = dir.normalized * (dist / 0.35f) + new Vector3(0f, 2.0f, 0f);

            // Emit stream particles
            for (int i = 0; i < 12; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = startPos + Random.insideUnitSphere * 0.1f,
                    velocity = velocity + Random.insideUnitSphere * 0.8f,
                    startSize = Random.Range(0.25f, 0.5f),
                    startLifetime = 0.35f
                };
                _streamPS.Emit(p, 1);
            }

            // Emit splash at target tile
            for (int i = 0; i < 16; i++)
            {
                Vector3 splashVel = new Vector3(Random.Range(-2f, 2f), Random.Range(1.5f, 3.5f), Random.Range(-2f, 2f));
                var p = new ParticleSystem.EmitParams
                {
                    position = target + new Vector3(Random.Range(-0.4f, 0.4f), 0.1f, Random.Range(-0.4f, 0.4f)),
                    velocity = splashVel,
                    startSize = Random.Range(0.3f, 0.65f),
                    startLifetime = Random.Range(0.35f, 0.6f)
                };
                _splashPS.Emit(p, 1);
            }
        }
    }
}
