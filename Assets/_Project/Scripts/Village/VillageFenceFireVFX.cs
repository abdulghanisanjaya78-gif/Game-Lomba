using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Audio;

namespace ApiDiBawahTanah.Village
{
    /// <summary>
    /// Non-singleton environmental destruction VFX for the Kalimantan village perimeter (100% CC0 / Non-AI):
    /// - Wooden fence segments char, spark, and snap/tilt when adjacent peat cells catch open fire (heat >= 0.70).
    /// - Village stilt houses emit urgent roof distress smoke & sparks when VillageIntegrity has burning cells.
    /// - Cleanly restores all fences on Retry (OnLevelStarted).
    /// </summary>
    public class VillageFenceFireVFX : MonoBehaviour
    {
        [SerializeField] private FireSimulator simulator;
        [SerializeField] private Material charredWoodMaterial;
        [SerializeField] private Material sparkMaterial;
        [SerializeField] private Material smokeMaterial;

        private class FenceEntry
        {
            public Transform transform;
            public Vector3 initialPosition;
            public Quaternion initialRotation;
            public Renderer[] renderers;
            public Material[][] originalMaterials;
            public int gridX;
            public int gridZ;
            public bool isCollapsed;
            public float collapseProgress;
            public Vector3 tiltEuler;
        }

        private readonly List<FenceEntry> _fences = new List<FenceEntry>();
        private readonly List<Vector3> _houseRoofPoints = new List<Vector3>();
        private ParticleSystem _fenceSparkPS;
        private ParticleSystem _villageSmokePS;
        private float _checkTimer = 0f;

        public void Initialize(FireSimulator sim)
        {
            simulator = sim;
        }

        private void Awake()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            LoadMaterialsIfNull();
            SetupParticles();
            DiscoverVillageProps();
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += RestoreAllFences;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= RestoreAllFences;
        }

        private void LoadMaterialsIfNull()
        {
            var reg = Core.RuntimeAssetRegistry.Instance;
            if (reg != null)
            {
                if (charredWoodMaterial == null) charredWoodMaterial = reg.matCharredPeat;
                if (sparkMaterial == null) sparkMaterial = reg.matEmberSpark;
                if (smokeMaterial == null) smokeMaterial = reg.matSmokeParticle;
            }
#if UNITY_EDITOR
            if (charredWoodMaterial == null)
                charredWoodMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_CharredPeat.mat");
            if (sparkMaterial == null)
                sparkMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_EmberSpark.mat");
            if (smokeMaterial == null)
                smokeMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SmokeParticle.mat");
#endif
        }

        private void SetupParticles()
        {
            var sparkObj = new GameObject("VFX_Village_FenceSparks");
            sparkObj.transform.SetParent(transform);
            _fenceSparkPS = sparkObj.AddComponent<ParticleSystem>();
            var sm = _fenceSparkPS.main;
            sm.loop = false;
            sm.playOnAwake = false;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.0f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.2f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            sm.startColor = new Color(1f, 0.72f, 0.18f, 1f);
            sm.gravityModifier = 1.1f;
            var se = _fenceSparkPS.emission; se.enabled = false;
            var ss = _fenceSparkPS.shape; ss.enabled = false;
            var sr = sparkObj.GetComponent<ParticleSystemRenderer>();
            if (sparkMaterial != null) sr.sharedMaterial = sparkMaterial;

            var smokeObj = new GameObject("VFX_Village_DistressSmoke");
            smokeObj.transform.SetParent(transform);
            _villageSmokePS = smokeObj.AddComponent<ParticleSystem>();
            var km = _villageSmokePS.main;
            km.loop = false;
            km.playOnAwake = false;
            km.simulationSpace = ParticleSystemSimulationSpace.World;
            km.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.0f);
            km.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.9f);
            km.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            km.startColor = new Color(0.32f, 0.28f, 0.26f, 0.85f);
            km.gravityModifier = -0.12f;
            var ke = _villageSmokePS.emission; ke.enabled = false;
            var ks = _villageSmokePS.shape; ks.enabled = false;
            var kr = smokeObj.GetComponent<ParticleSystemRenderer>();
            if (smokeMaterial != null) kr.sharedMaterial = smokeMaterial;
        }

        private void DiscoverVillageProps()
        {
            _fences.Clear();
            _houseRoofPoints.Clear();

            var fenceRoot = GameObject.Find("--- ENVIRONMENT ---/Village_Area/Village_Perimeter_Fence");
            if (fenceRoot == null) fenceRoot = GameObject.Find("Village_Perimeter_Fence");

            if (fenceRoot != null)
            {
                for (int i = 0; i < fenceRoot.transform.childCount; i++)
                {
                    Transform f = fenceRoot.transform.GetChild(i);
                    if (f == null) continue;
                    var rends = f.GetComponentsInChildren<Renderer>(true);
                    var origMats = new Material[rends.Length][];
                    for (int r = 0; r < rends.Length; r++)
                    {
                        var shared = rends[r].sharedMaterials;
                        origMats[r] = new Material[shared.Length];
                        System.Array.Copy(shared, origMats[r], shared.Length);
                    }

                    Vector3 p = f.position;
                    float sign = (i % 2 == 0) ? 1f : -1f;
                    _fences.Add(new FenceEntry
                    {
                        transform = f,
                        initialPosition = p,
                        initialRotation = f.rotation,
                        renderers = rends,
                        originalMaterials = origMats,
                        gridX = Mathf.Clamp(Mathf.RoundToInt(p.x / 2.0f), 0, 31),
                        gridZ = Mathf.Clamp(Mathf.RoundToInt(p.z / 2.0f), 0, 31),
                        isCollapsed = false,
                        collapseProgress = 0f,
                        tiltEuler = new Vector3(Random.Range(45f, 68f) * sign, Random.Range(-15f, 15f), Random.Range(-18f, 18f))
                    });
                }
            }

            var villageRoot = GameObject.Find("--- ENVIRONMENT ---/Village_Area");
            if (villageRoot != null)
            {
                for (int i = 0; i < villageRoot.transform.childCount; i++)
                {
                    Transform c = villageRoot.transform.GetChild(i);
                    if (c != null && c.name.ToLower().Contains("rumah"))
                    {
                        _houseRoofPoints.Add(c.position + Vector3.up * 3.2f);
                    }
                }
            }
        }

        private void RestoreAllFences()
        {
            for (int i = 0; i < _fences.Count; i++)
            {
                var f = _fences[i];
                if (f.transform == null) continue;
                f.transform.position = f.initialPosition;
                f.transform.rotation = f.initialRotation;
                f.isCollapsed = false;
                f.collapseProgress = 0f;

                for (int r = 0; r < f.renderers.Length; r++)
                {
                    if (f.renderers[r] != null && f.originalMaterials[r] != null)
                        f.renderers[r].sharedMaterials = f.originalMaterials[r];
                }
            }
        }

        private void Update()
        {
            if (simulator == null || simulator.Grid == null || !simulator.IsRunning) return;

            float dt = Time.deltaTime;
            for (int i = 0; i < _fences.Count; i++)
            {
                var f = _fences[i];
                if (!f.isCollapsed || f.collapseProgress >= 1f || f.transform == null) continue;

                f.collapseProgress = Mathf.MoveTowards(f.collapseProgress, 1f, dt * 2.6f);
                float ease = f.collapseProgress * f.collapseProgress;
                f.transform.rotation = f.initialRotation * Quaternion.Euler(f.tiltEuler * ease);
                f.transform.position = f.initialPosition + new Vector3(0f, -0.14f * ease, 0f);
            }

            _checkTimer += dt;
            if (_checkTimer >= 0.30f)
            {
                CheckFenceAndHouseFire();
                _checkTimer = 0f;
            }
        }

        private void CheckFenceAndHouseFire()
        {
            var grid = simulator.Grid;
            var tuning = simulator.Tuning;
            float burningThreshold = tuning != null ? tuning.burningThreshold : 0.70f;

            for (int i = 0; i < _fences.Count; i++)
            {
                var f = _fences[i];
                if (f.isCollapsed || f.transform == null) continue;

                if (IsAdjacentCellBurning(grid, f.gridX, f.gridZ, burningThreshold))
                {
                    TriggerFenceCollapse(f);
                }
            }

            // Urgent roof smoke if village cells are actively burning
            if (VillageIntegrity.Instance != null && VillageIntegrity.Instance.BurningVillageCells > 0 && _houseRoofPoints.Count > 0)
            {
                Vector3 roof = _houseRoofPoints[Random.Range(0, _houseRoofPoints.Count)];
                var sp = new ParticleSystem.EmitParams
                {
                    position = roof + new Vector3(Random.Range(-0.8f, 0.8f), 0f, Random.Range(-0.8f, 0.8f)),
                    velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1.4f, 2.4f), Random.Range(-0.3f, 0.3f)),
                    startSize = Random.Range(1.1f, 2.0f),
                    startLifetime = Random.Range(1.8f, 2.8f)
                };
                _villageSmokePS.Emit(sp, 2);

                var ep = new ParticleSystem.EmitParams
                {
                    position = roof,
                    velocity = new Vector3(Random.Range(-1.8f, 1.8f), Random.Range(1.5f, 3.2f), Random.Range(-1.8f, 1.8f)),
                    startSize = Random.Range(0.16f, 0.28f),
                    startLifetime = Random.Range(0.6f, 1.1f)
                };
                _fenceSparkPS.Emit(ep, 4);
            }
        }

        private bool IsAdjacentCellBurning(FireGrid grid, int gx, int gz, float threshold)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    int nx = gx + dx;
                    int nz = gz + dz;
                    if (grid.IsValidCoord(nx, nz) && grid.GetHeat(nx, nz) >= threshold && grid.GetHeat(nx, nz) < 1.0f)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void TriggerFenceCollapse(FenceEntry f)
        {
            f.isCollapsed = true;
            f.collapseProgress = 0f;

            if (charredWoodMaterial != null)
            {
                foreach (var r in f.renderers)
                {
                    if (r != null) r.sharedMaterial = charredWoodMaterial;
                }
            }

            Vector3 burstPos = f.initialPosition + Vector3.up * 0.45f;
            for (int s = 0; s < 14; s++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = burstPos,
                    velocity = new Vector3(Random.Range(-2.2f, 2.2f), Random.Range(1.6f, 3.8f), Random.Range(-2.2f, 2.2f)),
                    startSize = Random.Range(0.14f, 0.26f),
                    startLifetime = Random.Range(0.5f, 0.95f)
                };
                _fenceSparkPS.Emit(p, 1);
            }

            var smk = new ParticleSystem.EmitParams
            {
                position = burstPos,
                velocity = new Vector3(0f, 1.2f, 0f),
                startSize = 1.2f,
                startLifetime = 1.8f
            };
            _villageSmokePS.Emit(smk, 2);

            AudioManager.Instance?.PlayTreeCollapseSFX(burstPos, 20f);
        }
    }
}
