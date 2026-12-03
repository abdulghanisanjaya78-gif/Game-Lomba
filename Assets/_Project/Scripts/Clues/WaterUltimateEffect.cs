using System.Collections;
using UnityEngine;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.Clues
{
    /// <summary>
    /// 100% Non-AI procedural & Kenney/URP particle VFX for the "Bom Air Raksasa" [Q] ultimate:
    /// - Parabolic swirling hydro sphere + ground target marker ring during flight
    /// - Explosive geyser splash, bouncing water droplets, cool mist, and wide 5x5 expanding ripple rings on detonation
    /// </summary>
    public class WaterUltimateEffect : MonoBehaviour
    {
        public static WaterUltimateEffect Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null || Object.FindAnyObjectByType<WaterUltimateEffect>() != null) return;
            var go = new GameObject("VFX_HydroBomb_System");
            DontDestroyOnLoad(go);
            go.AddComponent<WaterUltimateEffect>();
        }

        [SerializeField] private Material waterMaterial;
        [SerializeField] private Material rippleMaterial;

        private ParticleSystem _trailPS;
        private ParticleSystem _geyserPS;
        private ParticleSystem _splashPS;
        private ParticleSystem _mistPS;
        private ParticleSystem _shockwavePS;

        private Material _sphereMat;
        private Material _ringMat;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            LoadAssetsIfNull();
            SetupMaterials();
            SetupParticleSystems();
        }

        private void OnDestroy()
        {
            if (_sphereMat != null) Destroy(_sphereMat);
            if (_ringMat != null) Destroy(_ringMat);
        }

        private void LoadAssetsIfNull()
        {
            var reg = RuntimeAssetRegistry.Instance;
            if (reg != null)
            {
                if (waterMaterial == null) waterMaterial = reg.matWaterSplash;
                if (rippleMaterial == null) rippleMaterial = reg.matWaterRipple;
            }
#if UNITY_EDITOR
            if (waterMaterial == null)
                waterMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_WaterSplash.mat");
            if (rippleMaterial == null)
                rippleMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_WaterRipple.mat");
#endif
            if (rippleMaterial == null) rippleMaterial = waterMaterial;
        }

        private void SetupMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _sphereMat = new Material(urpLit) { name = "Runtime_HydroBomb_Orb" };
            Color orbCol = new Color(0.20f, 0.84f, 1.0f, 0.90f);
            _sphereMat.color = orbCol;
            if (_sphereMat.HasProperty("_BaseColor")) _sphereMat.SetColor("_BaseColor", orbCol);
            if (_sphereMat.HasProperty("_Smoothness")) _sphereMat.SetFloat("_Smoothness", 0.92f);
            _sphereMat.EnableKeyword("_EMISSION");
            if (_sphereMat.HasProperty("_EmissionColor")) _sphereMat.SetColor("_EmissionColor", new Color(0.18f, 0.72f, 1.0f) * 1.4f);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _ringMat = new Material(unlit) { name = "Runtime_HydroBomb_TargetRing" };
            var ringTex = GenerateCircleRingTexture(128);
            _ringMat.mainTexture = ringTex;
            if (_ringMat.HasProperty("_BaseMap")) _ringMat.SetTexture("_BaseMap", ringTex);
            Color rCol = new Color(0.28f, 0.92f, 1.0f, 0.80f);
            _ringMat.color = rCol;
            if (_ringMat.HasProperty("_BaseColor")) _ringMat.SetColor("_BaseColor", rCol);
            _ringMat.SetFloat("_Surface", 1f);
            _ringMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _ringMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _ringMat.SetInt("_ZWrite", 0);
            _ringMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _ringMat.renderQueue = 3010;
        }

        private static Texture2D GenerateCircleRingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half + 0.5f) / half;
                    float dy = (y - half + 0.5f) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.88f) / 0.06f, 2f));
                    float innerFill = r < 0.88f ? 0.14f : 0f;
                    float alpha = Mathf.Clamp01(ring + innerFill);
                    px[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private void SetupParticleSystems()
        {
            // 1. Flight Trail Droplets
            _trailPS = CreatePS("VFX_HydroBomb_Trail", new Vector2(0.16f, 0.30f), new Vector2(0.5f, 1.8f), new Vector2(0.25f, 0.55f),
                0.45f, new Color(0.65f, 0.94f, 1.0f, 0.9f), ParticleSystemRenderMode.Billboard, waterMaterial);

            // 2. Central Geyser Fountain
            _geyserPS = CreatePS("VFX_HydroBomb_Geyser", new Vector2(0.45f, 0.85f), new Vector2(5.5f, 10.5f), new Vector2(0.50f, 0.95f),
                1.35f, new Color(0.82f, 0.97f, 1.0f, 0.95f), ParticleSystemRenderMode.Billboard, waterMaterial);

            // 3. Wide Radial Hydro Splash
            _splashPS = CreatePS("VFX_HydroBomb_Splash", new Vector2(0.45f, 0.82f), new Vector2(3.5f, 8.0f), new Vector2(0.38f, 0.88f),
                1.10f, new Color(0.75f, 0.95f, 1.0f, 0.95f), ParticleSystemRenderMode.Billboard, waterMaterial);

            // 4. Cool Hydro Mist
            _mistPS = CreatePS("VFX_HydroBomb_Mist", new Vector2(0.65f, 1.15f), new Vector2(2.2f, 5.2f), new Vector2(1.2f, 2.4f),
                0.05f, new Color(0.80f, 0.95f, 1.0f, 0.45f), ParticleSystemRenderMode.Billboard, waterMaterial);

            // 5. Giant 5x5 Expanding Ripple Shockwave
            _shockwavePS = CreatePS("VFX_HydroBomb_Shockwave", new Vector2(0.55f, 0.90f), new Vector2(0f, 0f), new Vector2(1.8f, 2.6f),
                0f, new Color(0.55f, 0.92f, 1.0f, 0.85f), ParticleSystemRenderMode.HorizontalBillboard, rippleMaterial);
            var ripSize = _shockwavePS.sizeOverLifetime;
            ripSize.enabled = true;
            ripSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.45f, 1f, 5.2f));
        }

        private ParticleSystem CreatePS(string objName, Vector2 life, Vector2 speed, Vector2 size, float gravity,
            Color startCol, ParticleSystemRenderMode rendMode, Material mat)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(transform);
            go.transform.localPosition = Vector3.zero;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = startCol;
            main.gravityModifier = gravity;

            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.42f, 0.86f, 1f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(startCol.a, 0f), new GradientAlphaKey(startCol.a * 0.7f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = g;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = rendMode;
            if (mat != null) rend.sharedMaterial = mat;
            return ps;
        }

        private void OnEnable()
        {
            GameEvents.OnWaterUltimateLaunched += HandleLaunched;
            GameEvents.OnWaterUltimateDetonated += HandleDetonated;
        }

        private void OnDisable()
        {
            GameEvents.OnWaterUltimateLaunched -= HandleLaunched;
            GameEvents.OnWaterUltimateDetonated -= HandleDetonated;
        }

        private void HandleLaunched(Vector3 origin, Vector3 target, float duration)
        {
            StartCoroutine(AnimateProjectileRoutine(origin, target, duration));
        }

        private IEnumerator AnimateProjectileRoutine(Vector3 origin, Vector3 target, float duration)
        {
            // Parabolic water orb
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "HydroBomb_ProjectileOrb";
            var col = orb.GetComponent<Collider>();
            if (col != null) Destroy(col);
            orb.GetComponent<Renderer>().sharedMaterial = _sphereMat;
            orb.transform.position = origin;
            orb.transform.localScale = Vector3.one * 0.62f;

            // Ground AOE preview ring (5x5 cells = 10m diameter)
            var ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ring.name = "HydroBomb_TargetRing";
            var rcol = ring.GetComponent<Collider>();
            if (rcol != null) Destroy(rcol);
            ring.GetComponent<Renderer>().sharedMaterial = _ringMat;
            ring.transform.position = new Vector3(target.x, 0.08f, target.z);
            ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = new Vector3(9.8f, 9.8f, 1f);

            float elapsed = 0f;
            float trailTimer = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, duration));
                Vector3 pos = Vector3.Lerp(origin, target + Vector3.up * 0.35f, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * 3.8f;

                orb.transform.position = pos;
                float s = 0.62f + 0.18f * Mathf.Sin(u * Mathf.PI);
                orb.transform.localScale = Vector3.one * s;
                orb.transform.Rotate(360f * Time.deltaTime, 540f * Time.deltaTime, 0f);

                float ringScale = Mathf.Lerp(4.2f, 10.2f, Mathf.SmoothStep(0f, 1f, u));
                ring.transform.localScale = new Vector3(ringScale, ringScale, 1f);

                trailTimer += Time.deltaTime;
                if (trailTimer >= 0.022f && _trailPS != null)
                {
                    trailTimer = 0f;
                    for (int i = 0; i < 3; i++)
                    {
                        var p = new ParticleSystem.EmitParams
                        {
                            position = pos + Random.insideUnitSphere * 0.18f,
                            velocity = Random.insideUnitSphere * 1.4f,
                            startSize = Random.Range(0.24f, 0.48f),
                            startLifetime = Random.Range(0.18f, 0.32f)
                        };
                        _trailPS.Emit(p, 1);
                    }
                }
                yield return null;
            }

            if (orb != null) Destroy(orb);
            if (ring != null) Destroy(ring);
        }

        private void HandleDetonated(Vector3 impactPos, int radiusCells)
        {
            Vector3 groundPos = new Vector3(impactPos.x, 0.10f, impactPos.z);

            // 1. Tall Central Water Geyser
            if (_geyserPS != null)
            {
                for (int i = 0; i < 28; i++)
                {
                    Vector2 dir2 = Random.insideUnitCircle * 1.35f;
                    var p = new ParticleSystem.EmitParams
                    {
                        position = groundPos + new Vector3(dir2.x * 0.45f, 0.15f, dir2.y * 0.45f),
                        velocity = new Vector3(dir2.x * 1.8f, Random.Range(5.5f, 10.2f), dir2.y * 1.8f),
                        startSize = Random.Range(0.48f, 0.96f),
                        startLifetime = Random.Range(0.45f, 0.85f)
                    };
                    _geyserPS.Emit(p, 1);
                }
            }

            // 2. Radial Heavy Hydro Splash covering 5x5 area
            if (_splashPS != null)
            {
                for (int i = 0; i < 72; i++)
                {
                    float ang = Random.Range(0f, Mathf.PI * 2f);
                    float spd = Random.Range(3.2f, 8.4f);
                    var p = new ParticleSystem.EmitParams
                    {
                        position = groundPos + new Vector3(Random.Range(-0.8f, 0.8f), 0.12f, Random.Range(-0.8f, 0.8f)),
                        velocity = new Vector3(Mathf.Cos(ang) * spd, Random.Range(2.4f, 5.8f), Mathf.Sin(ang) * spd),
                        startSize = Random.Range(0.36f, 0.85f),
                        startLifetime = Random.Range(0.42f, 0.82f)
                    };
                    _splashPS.Emit(p, 1);
                }
            }

            // 3. Expanding Mist Cloud
            if (_mistPS != null)
            {
                for (int i = 0; i < 28; i++)
                {
                    float ang = Random.Range(0f, Mathf.PI * 2f);
                    float spd = Random.Range(2.0f, 5.4f);
                    var p = new ParticleSystem.EmitParams
                    {
                        position = groundPos + new Vector3(Random.Range(-1.2f, 1.2f), 0.25f, Random.Range(-1.2f, 1.2f)),
                        velocity = new Vector3(Mathf.Cos(ang) * spd, Random.Range(0.6f, 1.9f), Mathf.Sin(ang) * spd),
                        startSize = Random.Range(1.2f, 2.3f),
                        startLifetime = Random.Range(0.60f, 1.10f)
                    };
                    _mistPS.Emit(p, 1);
                }
            }

            // 4. Giant 5x5 Ground Ripple Shockwave Rings
            if (_shockwavePS != null)
            {
                for (int i = 0; i < 5; i++)
                {
                    Vector3 offset = (i == 0) ? Vector3.zero : new Vector3(Random.Range(-1.4f, 1.4f), 0.03f * i, Random.Range(-1.4f, 1.4f));
                    var p = new ParticleSystem.EmitParams
                    {
                        position = groundPos + offset,
                        velocity = Vector3.zero,
                        startSize = i == 0 ? 2.4f : Random.Range(1.5f, 2.1f),
                        startLifetime = i == 0 ? 0.85f : Random.Range(0.55f, 0.80f)
                    };
                    _shockwavePS.Emit(p, 1);
                }
            }
        }
    }
}
