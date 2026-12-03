using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.Clues
{
    /// <summary>
    /// Lightweight non-singleton object pool of flickering warm Point Lights for openly Burning cells (GDD 9 & 10.8).
    /// Illuminates nearby trees, smoke, peat soil, and characters without shadow-map overhead.
    /// </summary>
    public class FireLightPoolManager : MonoBehaviour
    {
        [SerializeField] private FireSimulator simulator;
        [SerializeField] private float scanInterval = 0.22f;
        [SerializeField] private Color fireLightColor = new Color(1.0f, 0.46f, 0.10f);
        [SerializeField] private float lightRange = 7.2f;
        [SerializeField] private float baseIntensity = 2.4f;
        [SerializeField] private float flickerAmplitude = 1.15f;

        private class PooledFireLight
        {
            public Light light;
            public Vector3 targetPos;
            public float targetIntensity;
            public float noiseSeed;
            public bool activeCluster;
        }

        private readonly List<PooledFireLight> _pool = new List<PooledFireLight>();
        private readonly List<Vector3> _burningCandidates = new List<Vector3>(64);
        private Camera _mainCam;
        private float _scanTimer = 0f;

        public void Initialize(FireSimulator sim, FireTuning tuning)
        {
            simulator = sim;
            if (_mainCam == null) _mainCam = Camera.main;
            int desiredCount = tuning != null ? Mathf.Clamp(tuning.activeFireLightCount, 1, 8) : 5;
            EnsurePoolSize(desiredCount);
        }

        private void Awake()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            _mainCam = Camera.main;
            int desiredCount = (simulator != null && simulator.Tuning != null)
                ? Mathf.Clamp(simulator.Tuning.activeFireLightCount, 1, 8)
                : 5;
            EnsurePoolSize(desiredCount);
        }

        private void EnsurePoolSize(int count)
        {
            while (_pool.Count < count)
            {
                int idx = _pool.Count;
                var go = new GameObject($"Pooled_FireLight_{idx}");
                go.transform.SetParent(transform);
                go.transform.localPosition = Vector3.zero;

                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.color = fireLightColor;
                l.range = lightRange;
                l.intensity = 0f;
                l.enabled = false;

                _pool.Add(new PooledFireLight
                {
                    light = l,
                    targetPos = Vector3.zero,
                    targetIntensity = 0f,
                    noiseSeed = idx * 17.3f + 3.1f,
                    activeCluster = false
                });
            }
        }

        private void Update()
        {
            if (simulator == null || simulator.Grid == null || !simulator.IsRunning) return;

            float dt = Time.deltaTime;
            _scanTimer += dt;
            if (_scanTimer >= scanInterval)
            {
                AssignLightsToBurningClusters();
                _scanTimer = 0f;
            }

            AnimateFlicker(dt);
        }

        private void AssignLightsToBurningClusters()
        {
            _burningCandidates.Clear();
            var grid = simulator.Grid;
            var tuning = simulator.Tuning;
            float burningThreshold = tuning != null ? tuning.burningThreshold : 0.70f;
            float scorchedThreshold = tuning != null ? tuning.scorchedThreshold : 1.00f;
            float cellSize = tuning != null ? tuning.cellSize : 2.0f;

            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    float h = grid.GetHeat(x, z);
                    if (h >= burningThreshold && h < scorchedThreshold)
                    {
                        _burningCandidates.Add(new Vector3(x * cellSize, 1.15f, z * cellSize));
                    }
                }
            }

            if (_mainCam == null) _mainCam = Camera.main;
            Vector3 camRef = _mainCam != null
                ? (_mainCam.transform.position - new Vector3(0f, 13.5f, -9.0f))
                : new Vector3(32f, 0f, 32f);

            // Sort candidates by proximity to camera focus so nearby fires always get dynamic lighting
            _burningCandidates.Sort((a, b) =>
                (a - camRef).sqrMagnitude.CompareTo((b - camRef).sqrMagnitude));

            int assigned = 0;
            const float minClusterSpacingSq = 5.5f * 5.5f;

            for (int c = 0; c < _burningCandidates.Count && assigned < _pool.Count; c++)
            {
                Vector3 candidate = _burningCandidates[c];
                bool tooClose = false;
                for (int prev = 0; prev < assigned; prev++)
                {
                    if ((_pool[prev].targetPos - candidate).sqrMagnitude < minClusterSpacingSq)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                var slot = _pool[assigned];
                if (!slot.activeCluster)
                {
                    slot.light.transform.position = candidate;
                }
                slot.targetPos = candidate;
                slot.targetIntensity = baseIntensity;
                slot.activeCluster = true;
                slot.light.enabled = true;
                assigned++;
            }

            for (int i = assigned; i < _pool.Count; i++)
            {
                _pool[i].activeCluster = false;
                _pool[i].targetIntensity = 0f;
            }
        }

        private void AnimateFlicker(float dt)
        {
            float t = Time.time;
            for (int i = 0; i < _pool.Count; i++)
            {
                var p = _pool[i];
                if (p.light == null) continue;

                if (p.activeCluster)
                {
                    float n = Mathf.PerlinNoise(t * 8.5f, p.noiseSeed);
                    float desired = p.targetIntensity + (n - 0.5f) * 2f * flickerAmplitude;
                    p.light.intensity = Mathf.MoveTowards(p.light.intensity, Mathf.Max(0.4f, desired), dt * 14f);

                    Vector3 jitter = new Vector3((n - 0.5f) * 0.25f, 0f, (Mathf.PerlinNoise(p.noiseSeed, t * 7.2f) - 0.5f) * 0.25f);
                    p.light.transform.position = Vector3.Lerp(p.light.transform.position, p.targetPos + jitter, dt * 8f);
                }
                else if (p.light.enabled)
                {
                    p.light.intensity = Mathf.MoveTowards(p.light.intensity, 0f, dt * 8f);
                    if (p.light.intensity <= 0.02f)
                    {
                        p.light.intensity = 0f;
                        p.light.enabled = false;
                    }
                }
            }
        }
    }
}
