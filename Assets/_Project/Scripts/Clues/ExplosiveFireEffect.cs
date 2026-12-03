using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.Clues
{
    /// <summary>
    /// 100% Non-AI procedural VFX for the Special Explosive Fire ("Api Letup"):
    /// - Pulsing violet-gold warning orb + expanding ground ring while armed
    /// - Dramatic eruption column + high parabolic flying fireballs leaping across rivers & trenches
    /// - Target landing rings & splash ignition bursts on impact
    /// </summary>
    public class ExplosiveFireEffect : MonoBehaviour
    {
        public static ExplosiveFireEffect Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null || Object.FindAnyObjectByType<ExplosiveFireEffect>() != null) return;
            var go = new GameObject("VFX_ExplosiveFire_System");
            DontDestroyOnLoad(go);
            go.AddComponent<ExplosiveFireEffect>();
        }

        private ParticleSystem _telegraphPS;
        private ParticleSystem _burstPS;
        private ParticleSystem _trailPS;

        private Material _softOrbMat;
        private Material _fireballMat;
        private Material _ringMat;

        private GameObject _armedOrb;
        private GameObject _armedRing;
        private float _armedDuration = 5.5f;
        private float _armedElapsed = 0f;
        private bool _isArmedVisualActive = false;

        private readonly List<GameObject> _activeTempObjects = new List<GameObject>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            SetupMaterials();
            SetupParticleSystems();
        }

        private void OnDestroy()
        {
            if (_softOrbMat != null) Destroy(_softOrbMat);
            if (_fireballMat != null) Destroy(_fireballMat);
            if (_ringMat != null) Destroy(_ringMat);
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += CleanupAllVisuals;
            GameEvents.OnExplosiveFireArmed += HandleArmed;
            GameEvents.OnExplosiveFireDefused += HandleDefused;
            GameEvents.OnExplosiveFireErupted += HandleErupted;
            GameEvents.OnExplosiveFireLanded += HandleLanded;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= CleanupAllVisuals;
            GameEvents.OnExplosiveFireArmed -= HandleArmed;
            GameEvents.OnExplosiveFireDefused -= HandleDefused;
            GameEvents.OnExplosiveFireErupted -= HandleErupted;
            GameEvents.OnExplosiveFireLanded -= HandleLanded;
        }

        private void SetupMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _fireballMat = new Material(urpLit) { name = "Runtime_ExplosiveFireball_Orb" };
            Color fbCol = new Color(1.0f, 0.35f, 0.08f, 1f);
            _fireballMat.color = fbCol;
            if (_fireballMat.HasProperty("_BaseColor")) _fireballMat.SetColor("_BaseColor", fbCol);
            _fireballMat.EnableKeyword("_EMISSION");
            if (_fireballMat.HasProperty("_EmissionColor"))
                _fireballMat.SetColor("_EmissionColor", new Color(1.0f, 0.45f, 0.08f) * 2.6f);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var orbTex = GenerateSoftOrbTexture(32);
            _softOrbMat = new Material(unlit) { name = "Runtime_ExplosiveSoftSpark" };
            _softOrbMat.mainTexture = orbTex;
            if (_softOrbMat.HasProperty("_BaseMap")) _softOrbMat.SetTexture("_BaseMap", orbTex);
            _softOrbMat.color = Color.white;
            if (_softOrbMat.HasProperty("_BaseColor")) _softOrbMat.SetColor("_BaseColor", Color.white);
            _softOrbMat.SetFloat("_Surface", 1f);
            _softOrbMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _softOrbMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            _softOrbMat.SetInt("_ZWrite", 0);
            _softOrbMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _softOrbMat.renderQueue = 3012;

            var ringTex = GenerateWarningRingTexture(128);
            _ringMat = new Material(unlit) { name = "Runtime_ExplosiveWarningRing" };
            _ringMat.mainTexture = ringTex;
            if (_ringMat.HasProperty("_BaseMap")) _ringMat.SetTexture("_BaseMap", ringTex);
            Color rCol = new Color(1.0f, 0.42f, 0.12f, 0.90f);
            _ringMat.color = rCol;
            if (_ringMat.HasProperty("_BaseColor")) _ringMat.SetColor("_BaseColor", rCol);
            _ringMat.SetFloat("_Surface", 1f);
            _ringMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _ringMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _ringMat.SetInt("_ZWrite", 0);
            _ringMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _ringMat.renderQueue = 3008;
        }

        private static Texture2D GenerateSoftOrbTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 1.8f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateWarningRingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half + 0.5f) / half;
                    float dy = (y - half + 0.5f) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float outer = Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.06f, 2f));
                    float inner = Mathf.Exp(-Mathf.Pow((r - 0.55f) / 0.04f, 2f)) * 0.45f;
                    float fill = r < 0.86f ? 0.16f : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(outer + inner + fill)));
                }
            }
            tex.Apply();
            return tex;
        }

        private void SetupParticleSystems()
        {
            _telegraphPS = CreatePS("VFX_Explosive_Telegraph", 0.75f, new Vector2(1.4f, 3.2f), new Vector2(0.18f, 0.36f), -0.1f,
                new Color(1.0f, 0.65f, 0.18f, 0.95f), new Color(1.0f, 0.25f, 0.55f, 0f));

            _burstPS = CreatePS("VFX_Explosive_Burst", 0.95f, new Vector2(4.5f, 11.0f), new Vector2(0.32f, 0.72f), 0.75f,
                new Color(1.0f, 0.85f, 0.30f, 1f), new Color(1.0f, 0.22f, 0.05f, 0f));

            _trailPS = CreatePS("VFX_Explosive_FireballTrail", 0.48f, new Vector2(0.4f, 1.8f), new Vector2(0.24f, 0.52f), 0.35f,
                new Color(1.0f, 0.75f, 0.20f, 0.95f), new Color(0.95f, 0.20f, 0.05f, 0f));
        }

        private ParticleSystem CreatePS(string objName, float life, Vector2 speed, Vector2 size, float gravity, Color cStart, Color cEnd)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(transform);
            go.transform.localPosition = Vector3.zero;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = life;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.gravityModifier = gravity;

            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[] { new GradientColorKey(cStart, 0f), new GradientColorKey(cEnd, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.75f, 0.55f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = g;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            if (_softOrbMat != null) rend.sharedMaterial = _softOrbMat;
            return ps;
        }

        private void CleanupAllVisuals()
        {
            StopAllCoroutines();
            ClearArmedVisuals();
            for (int i = 0; i < _activeTempObjects.Count; i++)
            {
                if (_activeTempObjects[i] != null) Destroy(_activeTempObjects[i]);
            }
            _activeTempObjects.Clear();
        }

        private void ClearArmedVisuals()
        {
            _isArmedVisualActive = false;
            if (_armedOrb != null) { Destroy(_armedOrb); _armedOrb = null; }
            if (_armedRing != null) { Destroy(_armedRing); _armedRing = null; }
        }

        private void HandleArmed(GridCoord coord, Vector3 worldPos, float fuseDuration)
        {
            ClearArmedVisuals();
            _armedDuration = Mathf.Max(0.5f, fuseDuration);
            _armedElapsed = 0f;
            _isArmedVisualActive = true;

            _armedOrb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _armedOrb.name = "ExplosiveFire_TelegraphOrb";
            var col = _armedOrb.GetComponent<Collider>();
            if (col != null) Destroy(col);
            _armedOrb.GetComponent<Renderer>().sharedMaterial = _fireballMat;
            _armedOrb.transform.position = worldPos + Vector3.up * 0.65f;
            _armedOrb.transform.localScale = Vector3.one * 0.45f;

            _armedRing = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _armedRing.name = "ExplosiveFire_WarningRing";
            var rcol = _armedRing.GetComponent<Collider>();
            if (rcol != null) Destroy(rcol);
            _armedRing.GetComponent<Renderer>().sharedMaterial = _ringMat;
            _armedRing.transform.position = new Vector3(worldPos.x, 0.085f, worldPos.z);
            _armedRing.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _armedRing.transform.localScale = new Vector3(2.8f, 2.8f, 1f);
        }

        private void HandleDefused(GridCoord coord)
        {
            ClearArmedVisuals();
        }

        private void Update()
        {
            if (!_isArmedVisualActive || _armedOrb == null) return;

            _armedElapsed += Time.deltaTime;
            float u = Mathf.Clamp01(_armedElapsed / _armedDuration);
            float pulseFreq = Mathf.Lerp(5f, 18f, u);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseFreq);

            float scale = Mathf.Lerp(0.45f, 1.05f, u) * (0.88f + 0.24f * pulse);
            _armedOrb.transform.localScale = Vector3.one * scale;
            _armedOrb.transform.Rotate(0f, 240f * Time.deltaTime, 0f);

            if (_armedRing != null)
            {
                float rScale = 2.6f + 0.7f * pulse;
                _armedRing.transform.localScale = new Vector3(rScale, rScale, 1f);
            }

            if (_telegraphPS != null && Random.value < Time.deltaTime * Mathf.Lerp(12f, 28f, u))
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = _armedOrb.transform.position + Random.insideUnitSphere * 0.35f,
                    velocity = new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(2.0f, 4.2f), Random.Range(-0.8f, 0.8f)),
                    startSize = Random.Range(0.18f, 0.36f),
                    startLifetime = Random.Range(0.45f, 0.80f)
                };
                _telegraphPS.Emit(p, 1);
            }
        }

        private void HandleErupted(Vector3 originWorld, Vector3[] landingWorlds, float flightDuration)
        {
            ClearArmedVisuals();

            // 1. Eruption burst at origin
            if (_burstPS != null)
            {
                for (int i = 0; i < 42; i++)
                {
                    float ang = Random.Range(0f, Mathf.PI * 2f);
                    float spd = Random.Range(2.5f, 6.5f);
                    var p = new ParticleSystem.EmitParams
                    {
                        position = originWorld + Vector3.up * 0.35f,
                        velocity = new Vector3(Mathf.Cos(ang) * spd, Random.Range(4.0f, 10.5f), Mathf.Sin(ang) * spd),
                        startSize = Random.Range(0.32f, 0.75f),
                        startLifetime = Random.Range(0.55f, 1.0f)
                    };
                    _burstPS.Emit(p, 1);
                }
            }

            // 2. Launch parabolic fireballs over rivers/trenches
            if (landingWorlds != null)
            {
                for (int i = 0; i < landingWorlds.Length; i++)
                {
                    StartCoroutine(FireballArcRoutine(originWorld + Vector3.up * 0.8f, landingWorlds[i], flightDuration));
                }
            }
        }

        private IEnumerator FireballArcRoutine(Vector3 origin, Vector3 target, float duration)
        {
            var fireball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fireball.name = "ExplosiveFire_Projectile";
            var col = fireball.GetComponent<Collider>();
            if (col != null) Destroy(col);
            fireball.GetComponent<Renderer>().sharedMaterial = _fireballMat;
            fireball.transform.localScale = Vector3.one * 0.68f;
            _activeTempObjects.Add(fireball);

            var landRing = GameObject.CreatePrimitive(PrimitiveType.Quad);
            landRing.name = "ExplosiveFire_LandingTarget";
            var lcol = landRing.GetComponent<Collider>();
            if (lcol != null) Destroy(lcol);
            landRing.GetComponent<Renderer>().sharedMaterial = _ringMat;
            landRing.transform.position = new Vector3(target.x, 0.085f, target.z);
            landRing.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            landRing.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
            _activeTempObjects.Add(landRing);

            float elapsed = 0f;
            float trailTimer = 0f;
            float apexHeight = Mathf.Clamp(Vector3.Distance(origin, target) * 0.45f, 4.5f, 7.5f);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, duration));

                Vector3 pos = Vector3.Lerp(origin, target + Vector3.up * 0.25f, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * apexHeight;

                if (fireball != null)
                {
                    fireball.transform.position = pos;
                    fireball.transform.Rotate(380f * Time.deltaTime, 460f * Time.deltaTime, 0f);
                    float pulse = 0.65f + 0.18f * Mathf.Sin(u * Mathf.PI);
                    fireball.transform.localScale = Vector3.one * pulse;
                }

                if (landRing != null)
                {
                    float rScale = Mathf.Lerp(1.4f, 2.8f, 0.5f + 0.5f * Mathf.Sin(Time.time * 12f));
                    landRing.transform.localScale = new Vector3(rScale, rScale, 1f);
                }

                trailTimer += Time.deltaTime;
                if (trailTimer >= 0.025f && _trailPS != null)
                {
                    trailTimer = 0f;
                    for (int i = 0; i < 3; i++)
                    {
                        var p = new ParticleSystem.EmitParams
                        {
                            position = pos + Random.insideUnitSphere * 0.22f,
                            velocity = Random.insideUnitSphere * 1.3f,
                            startSize = Random.Range(0.24f, 0.48f),
                            startLifetime = Random.Range(0.25f, 0.48f)
                        };
                        _trailPS.Emit(p, 1);
                    }
                }
                yield return null;
            }

            if (fireball != null) { _activeTempObjects.Remove(fireball); Destroy(fireball); }
            if (landRing != null) { _activeTempObjects.Remove(landRing); Destroy(landRing); }
        }

        private void HandleLanded(GridCoord coord, Vector3 worldPos)
        {
            if (_burstPS == null) return;
            for (int i = 0; i < 24; i++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float spd = Random.Range(1.8f, 4.8f);
                var p = new ParticleSystem.EmitParams
                {
                    position = worldPos + Vector3.up * 0.2f,
                    velocity = new Vector3(Mathf.Cos(ang) * spd, Random.Range(2.2f, 5.4f), Mathf.Sin(ang) * spd),
                    startSize = Random.Range(0.24f, 0.54f),
                    startLifetime = Random.Range(0.35f, 0.68f)
                };
                _burstPS.Emit(p, 1);
            }
        }
    }
}
