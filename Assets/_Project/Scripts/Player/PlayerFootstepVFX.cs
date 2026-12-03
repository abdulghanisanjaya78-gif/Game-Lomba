using UnityEngine;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.Player
{
    /// <summary>
    /// Clean, micro-scale contextual terrain footstep & stamina exhaustion VFX on Firefighter_Player:
    /// - Dry Soil / Dirt Road (while Sprinting): tiny tan dust puffs at heels.
    /// - Wet Doused Soil (moisture >= 0.62): tiny clean water droplets confirming soaked ground.
    /// - Scorched Ash (heat >= 1.00): tiny dark charcoal soot puffs.
    /// - Stamina Exhausted ([!] LELAH): occasional sweat droplets arcing from helmet.
    /// </summary>
    public class PlayerFootstepVFX : MonoBehaviour
    {
        [SerializeField] private PlayerController playerController;
        [SerializeField] private FireSimulator simulator;
        [SerializeField] private Material dustMaterial;
        [SerializeField] private Material waterMaterial;
        [SerializeField] private float cellSize = 2.0f;

        private ParticleSystem _dustStepPS;
        private ParticleSystem _waterStepPS;
        private Vector3 _lastPos;
        private float _stepDistAccum = 0f;
        private float _sweatTimer = 0f;

        private void Awake()
        {
            if (playerController == null) playerController = GetComponent<PlayerController>();
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            LoadMaterialsIfNull();
            SetupParticleSystems();
            _lastPos = transform.position;
        }

        private void LoadMaterialsIfNull()
        {
            var reg = Core.RuntimeAssetRegistry.Instance;
            if (reg != null)
            {
                if (dustMaterial == null) dustMaterial = reg.matSteamParticle;
                if (waterMaterial == null) waterMaterial = reg.matWaterSplash;
            }
#if UNITY_EDITOR
            if (dustMaterial == null)
                dustMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SteamParticle.mat");
            if (waterMaterial == null)
                waterMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_WaterSplash.mat");
#endif
            if (waterMaterial == null) waterMaterial = dustMaterial;
        }

        private void SetupParticleSystems()
        {
            // 1. Contextual Soil / Ash Dust Puff Emitter (uses white neutral Mat_SteamParticle so startColor tints accurately)
            var dustObj = new GameObject("VFX_Player_FootstepDust");
            dustObj.transform.SetParent(transform);
            dustObj.transform.localPosition = Vector3.zero;

            _dustStepPS = dustObj.AddComponent<ParticleSystem>();
            var dm = _dustStepPS.main;
            dm.loop = false;
            dm.playOnAwake = false;
            dm.simulationSpace = ParticleSystemSimulationSpace.World;
            dm.maxParticles = 60;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.62f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.95f);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            dm.gravityModifier = -0.04f;
            var de = _dustStepPS.emission; de.enabled = false;
            var ds = _dustStepPS.shape; ds.enabled = false;

            var dSize = _dustStepPS.sizeOverLifetime;
            dSize.enabled = true;
            dSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.7f));

            var dCol = _dustStepPS.colorOverLifetime;
            dCol.enabled = true;
            Gradient dg = new Gradient();
            dg.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.85f, 0.85f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.65f, 0f), new GradientAlphaKey(0.35f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            dCol.color = dg;

            var dRend = dustObj.GetComponent<ParticleSystemRenderer>();
            dRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (dustMaterial != null) dRend.sharedMaterial = dustMaterial;

            // 2. Wet Step Splash & Exhausted Sweat Droplets
            var waterObj = new GameObject("VFX_Player_WetStepAndSweat");
            waterObj.transform.SetParent(transform);
            waterObj.transform.localPosition = Vector3.zero;

            _waterStepPS = waterObj.AddComponent<ParticleSystem>();
            var wm = _waterStepPS.main;
            wm.loop = false;
            wm.playOnAwake = false;
            wm.simulationSpace = ParticleSystemSimulationSpace.World;
            wm.maxParticles = 50;
            wm.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.44f);
            wm.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.2f);
            wm.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.16f);
            wm.gravityModifier = 0.85f;
            var we = _waterStepPS.emission; we.enabled = false;
            var ws = _waterStepPS.shape; ws.enabled = false;

            var wCol = _waterStepPS.colorOverLifetime;
            wCol.enabled = true;
            Gradient wg = new Gradient();
            wg.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.82f, 0.97f, 1f), 0f), new GradientColorKey(new Color(0.55f, 0.90f, 1f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.90f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            wCol.color = wg;

            var wRend = waterObj.GetComponent<ParticleSystemRenderer>();
            wRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (waterMaterial != null) wRend.sharedMaterial = waterMaterial;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();

            Vector3 currentPos = transform.position;
            Vector3 flatDelta = new Vector3(currentPos.x - _lastPos.x, 0f, currentPos.z - _lastPos.z);
            float moved = flatDelta.magnitude;
            _lastPos = currentPos;

            bool isSprinting = playerController != null && playerController.IsSprinting;
            bool isExhausted = playerController != null && playerController.IsExhausted;

            // 1. Contextual Footstep Puffs / Splashes per stride (~1.05m sprinting, ~1.45m walking)
            if (moved > 0.001f && moved < 2.0f)
            {
                _stepDistAccum += moved;
                float stride = isSprinting ? 1.05f : 1.45f;
                if (_stepDistAccum >= stride)
                {
                    _stepDistAccum = 0f;
                    EmitContextualFootstep(currentPos, flatDelta.normalized, isSprinting);
                }
            }

            // 2. Subtle Helmet Sweat Droplets when Stamina is Exhausted ([!] LELAH)
            if (isExhausted && _waterStepPS != null)
            {
                _sweatTimer += dt;
                if (_sweatTimer >= 0.42f)
                {
                    _sweatTimer = 0f;
                    Vector3 headPos = currentPos + new Vector3(0f, 1.55f, 0f);
                    for (int i = 0; i < 2; i++)
                    {
                        float side = (i == 0) ? -1f : 1f;
                        var p = new ParticleSystem.EmitParams
                        {
                            position = headPos + transform.right * (side * 0.22f),
                            velocity = transform.right * (side * Random.Range(0.7f, 1.2f)) + Vector3.up * Random.Range(1.0f, 1.6f),
                            startSize = Random.Range(0.08f, 0.13f),
                            startLifetime = 0.36f
                        };
                        _waterStepPS.Emit(p, 1);
                    }
                }
            }
        }

        public void EmitContextualFootstep(Vector3 worldPos, Vector3 moveDir, bool isSprinting)
        {
            if (simulator == null || simulator.Grid == null) return;

            int gx = Mathf.RoundToInt(worldPos.x / cellSize);
            int gz = Mathf.RoundToInt(worldPos.z / cellSize);
            if (!simulator.Grid.IsValidCoord(gx, gz)) return;

            CellType type = simulator.Grid.GetCellType(gx, gz);
            float moisture = simulator.Grid.GetMoisture(gx, gz);
            float heat = simulator.Grid.GetHeat(gx, gz);
            Vector3 heelPos = new Vector3(worldPos.x, 0.08f, worldPos.z) - moveDir * 0.18f;

            // A. Scorched Ash -> Dark charcoal soot puff
            if (heat >= 1.00f && _dustStepPS != null)
            {
                for (int i = 0; i < 2; i++)
                {
                    var p = new ParticleSystem.EmitParams
                    {
                        position = heelPos + new Vector3(Random.Range(-0.15f, 0.15f), 0.02f, Random.Range(-0.15f, 0.15f)),
                        velocity = -moveDir * Random.Range(0.3f, 0.7f) + Vector3.up * Random.Range(0.35f, 0.65f),
                        startSize = Random.Range(0.20f, 0.34f),
                        startColor = new Color(0.22f, 0.20f, 0.19f, 0.75f)
                    };
                    _dustStepPS.Emit(p, 1);
                }
                return;
            }

            // B. Wet Doused Soil / Trench -> Tiny water splash droplets
            if ((moisture >= 0.62f || type == CellType.Trench) && _waterStepPS != null)
            {
                int count = isSprinting ? 3 : 2;
                for (int i = 0; i < count; i++)
                {
                    var p = new ParticleSystem.EmitParams
                    {
                        position = heelPos + new Vector3(Random.Range(-0.14f, 0.14f), 0.02f, Random.Range(-0.14f, 0.14f)),
                        velocity = new Vector3(Random.Range(-0.9f, 0.9f), Random.Range(1.1f, 2.0f), Random.Range(-0.9f, 0.9f)),
                        startSize = Random.Range(0.09f, 0.15f)
                    };
                    _waterStepPS.Emit(p, 1);
                }
                return;
            }

            // C. Dry Peat / Dirt Road while Sprinting -> Light tan dust puff
            if (isSprinting && moisture < 0.45f && _dustStepPS != null)
            {
                for (int i = 0; i < 2; i++)
                {
                    var p = new ParticleSystem.EmitParams
                    {
                        position = heelPos + new Vector3(Random.Range(-0.15f, 0.15f), 0.02f, Random.Range(-0.15f, 0.15f)),
                        velocity = -moveDir * Random.Range(0.4f, 0.85f) + Vector3.up * Random.Range(0.25f, 0.55f),
                        startSize = Random.Range(0.18f, 0.30f),
                        startColor = new Color(0.68f, 0.56f, 0.42f, 0.55f)
                    };
                    _dustStepPS.Emit(p, 1);
                }
            }
        }
    }
}
