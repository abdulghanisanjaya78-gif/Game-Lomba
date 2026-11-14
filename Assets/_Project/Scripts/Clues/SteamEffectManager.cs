using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.Clues
{
    public class SteamEffectManager : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private float cellSize = 2.0f;
        [SerializeField] private Material steamMaterial;

        private ParticleSystem _steamPS;

        private void Awake()
        {
            SetupSteamParticleSystem();
        }

        private void OnEnable()
        {
            GameEvents.OnCellDoused += HandleCellDoused;
        }

        private void OnDisable()
        {
            GameEvents.OnCellDoused -= HandleCellDoused;
        }

        private void SetupSteamParticleSystem()
        {
            var steamObj = new GameObject("VFX_Steam_Puff_Emitter");
            steamObj.transform.SetParent(transform);
            steamObj.transform.localPosition = Vector3.zero;

            _steamPS = steamObj.AddComponent<ParticleSystem>();
            var main = _steamPS.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startColor = new Color(0.95f, 0.98f, 1.0f, 0.70f);
            main.gravityModifier = -0.15f; // Uap melesat cepat ke atas

            var emission = _steamPS.emission;
            emission.enabled = false;

            var shape = _steamPS.shape;
            shape.enabled = false;

            var colorLifetime = _steamPS.colorOverLifetime;
            colorLifetime.enabled = true;
            Gradient steamGrad = new Gradient();
            steamGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.95f, 0.98f, 1f), 0f), new GradientColorKey(new Color(0.85f, 0.88f, 0.9f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.6f, 0.3f), new GradientAlphaKey(0f, 1f) }
            );
            colorLifetime.color = steamGrad;

            var sizeLifetime = _steamPS.sizeOverLifetime;
            sizeLifetime.enabled = true;
            AnimationCurve sizeCurve = AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f);
            sizeLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var rend = steamObj.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            if (steamMaterial != null) rend.sharedMaterial = steamMaterial;
        }

        private void HandleCellDoused(GridCoord coord, float preHeat)
        {
            // Puff uap hanya muncul jika sel yang disiram memiliki panas (GDD 7.4)
            if (preHeat < 0.20f) return;

            Vector3 centerPos = new Vector3(coord.x * cellSize, 0.2f, coord.z * cellSize);
            int puffCount = Mathf.RoundToInt(Mathf.Lerp(8, 22, preHeat));

            for (int i = 0; i < puffCount; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = centerPos + new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.4f, 0.4f)),
                    velocity = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(1.8f, 3.2f), Random.Range(-0.6f, 0.6f)),
                    startSize = Random.Range(0.7f, 1.5f),
                    startLifetime = Random.Range(0.8f, 1.4f)
                };

                _steamPS.Emit(p, 1);
            }
        }
    }
}
