using UnityEngine;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Fire;

namespace ApiDiBawahTanah.Clues
{
    public class SmokeManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private FireSimulator simulator;
        [SerializeField] private float cellSize = 2.0f;

        [Header("Materials")]
        [SerializeField] private Material smokeMaterial;
        [SerializeField] private Material flameMaterial;

        [Header("Emission Settings (GDD 7.4)")]
        [Tooltip("Pengali probabilitas kemunculan asap per detik: prob = heat * smokeProbabilityMultiplier")]
        [SerializeField] private float smokeProbabilityMultiplier = 2.4f;
        [SerializeField] private float checkInterval = 0.2f;

        private ParticleSystem _smokePS;
        private ParticleSystem _flamePS;
        private float _timer = 0f;

        private void Awake()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            SetupParticleSystems();
        }

        private void Update()
        {
            if (simulator == null || simulator.Grid == null || !simulator.IsRunning) return;

            _timer += Time.deltaTime;
            if (_timer >= checkInterval)
            {
                EmitCluesForGrid(_timer);
                _timer = 0f;
            }
        }

        private void SetupParticleSystems()
        {
            // 1. Smoke Particle System
            var smokeObj = new GameObject("VFX_Smoke_Emitter");
            smokeObj.transform.SetParent(transform);
            smokeObj.transform.localPosition = Vector3.zero;

            _smokePS = smokeObj.AddComponent<ParticleSystem>();
            var smokeMain = _smokePS.main;
            smokeMain.loop = false;
            smokeMain.playOnAwake = false;
            smokeMain.simulationSpace = ParticleSystemSimulationSpace.World;
            smokeMain.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
            smokeMain.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            smokeMain.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            smokeMain.startColor = new Color(0.62f, 0.58f, 0.54f, 0.55f);
            smokeMain.gravityModifier = -0.05f; // Asap naik ke atas

            var smokeEmission = _smokePS.emission;
            smokeEmission.enabled = false; // Manual emit

            var smokeShape = _smokePS.shape;
            smokeShape.enabled = false;

            var smokeColorLifetime = _smokePS.colorOverLifetime;
            smokeColorLifetime.enabled = true;
            Gradient smokeGrad = new Gradient();
            smokeGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.65f, 0.60f, 0.55f), 0f), new GradientColorKey(new Color(0.40f, 0.38f, 0.35f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.6f, 0.2f), new GradientAlphaKey(0f, 1f) }
            );
            smokeColorLifetime.color = smokeGrad;

            var smokeSizeLifetime = _smokePS.sizeOverLifetime;
            smokeSizeLifetime.enabled = true;
            AnimationCurve sizeCurve = AnimationCurve.Linear(0f, 0.5f, 1f, 1.6f);
            smokeSizeLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var smokeRend = smokeObj.GetComponent<ParticleSystemRenderer>();
            smokeRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (smokeMaterial != null) smokeRend.sharedMaterial = smokeMaterial;

            // 2. Flame / Surface Breach Particle System
            var flameObj = new GameObject("VFX_Flame_Breach_Emitter");
            flameObj.transform.SetParent(transform);
            flameObj.transform.localPosition = Vector3.zero;

            _flamePS = flameObj.AddComponent<ParticleSystem>();
            var flameMain = _flamePS.main;
            flameMain.loop = false;
            flameMain.playOnAwake = false;
            flameMain.simulationSpace = ParticleSystemSimulationSpace.World;
            flameMain.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            flameMain.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            flameMain.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            flameMain.startColor = new Color(1.0f, 0.5f, 0.1f, 0.9f);
            flameMain.gravityModifier = -0.1f;

            var flameEmission = _flamePS.emission;
            flameEmission.enabled = false;

            var flameShape = _flamePS.shape;
            flameShape.enabled = false;

            var flameColorLifetime = _flamePS.colorOverLifetime;
            flameColorLifetime.enabled = true;
            Gradient flameGrad = new Gradient();
            flameGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(1f, 0.8f, 0.2f), 0f), new GradientColorKey(new Color(0.9f, 0.2f, 0.05f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            flameColorLifetime.color = flameGrad;

            var flameRend = flameObj.GetComponent<ParticleSystemRenderer>();
            flameRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (flameMaterial != null) flameRend.sharedMaterial = flameMaterial;
        }

        private void EmitCluesForGrid(float dt)
        {
            var grid = simulator.Grid;
            int width = grid.Width;
            int height = grid.Height;
            float smolderingThreshold = simulator.Tuning != null ? simulator.Tuning.smolderingThreshold : 0.2f;

            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    CellType type = grid.GetCellType(x, z);
                    if (type == CellType.Canal || type == CellType.Trench) continue;

                    float heat = grid.GetHeat(x, z);
                    float moisture = grid.GetMoisture(x, z);

                    // 1. Smoldering Smoke Clue (GDD 7.4)
                    if (heat >= smolderingThreshold && heat < 1.0f)
                    {
                        // Probabilitas per detik = heat * multiplier
                        float probabilityThisFrame = (heat * smokeProbabilityMultiplier) * dt;
                        if (Random.value < probabilityThisFrame)
                        {
                            Vector3 emitPos = new Vector3(
                                x * cellSize + Random.Range(-0.4f, 0.4f),
                                0.15f,
                                z * cellSize + Random.Range(-0.4f, 0.4f)
                            );

                            int count = heat > 0.5f ? 2 : 1;
                            var emitParams = new ParticleSystem.EmitParams
                            {
                                position = emitPos,
                                velocity = new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.7f, 1.4f), Random.Range(-0.15f, 0.15f)),
                                startSize = Mathf.Lerp(0.6f, 1.4f, heat),
                                startLifetime = Mathf.Lerp(1.8f, 2.8f, heat)
                            };

                            _smokePS.Emit(emitParams, count);
                        }
                    }

                    // 2. Surface Breach Flame (GDD 7.4: heat >= 0.8 & moisture < 0.1)
                    if (heat >= 0.75f && moisture < 0.12f && heat < 1.0f)
                    {
                        if (Random.value < 0.45f)
                        {
                            Vector3 emitPos = new Vector3(
                                x * cellSize + Random.Range(-0.35f, 0.35f),
                                0.12f,
                                z * cellSize + Random.Range(-0.35f, 0.35f)
                            );

                            var flameParams = new ParticleSystem.EmitParams
                            {
                                position = emitPos,
                                velocity = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(1.0f, 1.8f), Random.Range(-0.2f, 0.2f)),
                                startSize = Random.Range(0.4f, 0.75f)
                            };

                            _flamePS.Emit(flameParams, 2);
                        }
                    }
                }
            }
        }
    }
}
