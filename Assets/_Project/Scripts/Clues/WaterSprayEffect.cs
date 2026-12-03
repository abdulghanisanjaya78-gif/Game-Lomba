using UnityEngine;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.Clues
{
    /// <summary>
    /// High-pressure firefighter water hose spray & impact VFX.
    /// Features:
    /// - Stretched billboard core jet stream
    /// - High-velocity spray mist cone
    /// - Bouncing foam impact splash
    /// - Expanding ground water ripple rings
    /// </summary>
    public class WaterSprayEffect : MonoBehaviour
    {
        [Header("Materials")]
        [SerializeField] private Material waterMaterial;
        [SerializeField] private Material rippleMaterial;

        private ParticleSystem _streamPS;
        private ParticleSystem _mistPS;
        private ParticleSystem _splashPS;
        private ParticleSystem _ripplePS;

        private void Awake()
        {
            LoadDefaultMaterialsIfNull();
            SetupParticleSystems();
        }

        private void LoadDefaultMaterialsIfNull()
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
            // 1. High-Pressure Core Jet Stream (Stretched Billboards)
            var streamObj = new GameObject("VFX_Water_CoreJet");
            streamObj.transform.SetParent(transform);
            streamObj.transform.localPosition = Vector3.zero;

            _streamPS = streamObj.AddComponent<ParticleSystem>();
            var streamMain = _streamPS.main;
            streamMain.loop = false;
            streamMain.playOnAwake = false;
            streamMain.simulationSpace = ParticleSystemSimulationSpace.World;
            streamMain.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.40f);
            streamMain.startSpeed = new ParticleSystem.MinMaxCurve(10f, 18f);
            streamMain.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            streamMain.startColor = new Color(0.60f, 0.92f, 1.0f, 0.95f);
            streamMain.gravityModifier = 0.35f;

            var streamEmission = _streamPS.emission;
            streamEmission.enabled = false;
            var streamShape = _streamPS.shape;
            streamShape.enabled = false;

            var streamColor = _streamPS.colorOverLifetime;
            streamColor.enabled = true;
            Gradient streamGrad = new Gradient();
            streamGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.80f, 0.96f, 1.0f), 0f), new GradientColorKey(new Color(0.35f, 0.80f, 1.0f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.85f, 0.7f), new GradientAlphaKey(0f, 1f) }
            );
            streamColor.color = streamGrad;

            var streamRend = streamObj.GetComponent<ParticleSystemRenderer>();
            streamRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (waterMaterial != null) streamRend.sharedMaterial = waterMaterial;

            // 2. Fine Spray Mist (Dispersing mist cone)
            var mistObj = new GameObject("VFX_Water_Mist");
            mistObj.transform.SetParent(transform);
            mistObj.transform.localPosition = Vector3.zero;

            _mistPS = mistObj.AddComponent<ParticleSystem>();
            var mistMain = _mistPS.main;
            mistMain.loop = false;
            mistMain.playOnAwake = false;
            mistMain.simulationSpace = ParticleSystemSimulationSpace.World;
            mistMain.startLifetime = new ParticleSystem.MinMaxCurve(0.30f, 0.55f);
            mistMain.startSpeed = new ParticleSystem.MinMaxCurve(6f, 12f);
            mistMain.startSize = new ParticleSystem.MinMaxCurve(0.40f, 0.85f);
            mistMain.startColor = new Color(0.75f, 0.94f, 1.0f, 0.45f);
            mistMain.gravityModifier = 0.15f;

            var mistEmission = _mistPS.emission;
            mistEmission.enabled = false;
            var mistShape = _mistPS.shape;
            mistShape.enabled = false;

            var mistColor = _mistPS.colorOverLifetime;
            mistColor.enabled = true;
            Gradient mistGrad = new Gradient();
            mistGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.70f, 0.92f, 1f), 0f), new GradientColorKey(new Color(0.50f, 0.80f, 1f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.50f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            mistColor.color = mistGrad;

            var mistSize = _mistPS.sizeOverLifetime;
            mistSize.enabled = true;
            mistSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.0f));

            var mistRend = mistObj.GetComponent<ParticleSystemRenderer>();
            mistRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (waterMaterial != null) mistRend.sharedMaterial = waterMaterial;

            // 3. Impact Foam Splash (Bouncing droplets)
            var splashObj = new GameObject("VFX_Water_Splash");
            splashObj.transform.SetParent(transform);
            splashObj.transform.localPosition = Vector3.zero;

            _splashPS = splashObj.AddComponent<ParticleSystem>();
            var splashMain = _splashPS.main;
            splashMain.loop = false;
            splashMain.playOnAwake = false;
            splashMain.simulationSpace = ParticleSystemSimulationSpace.World;
            splashMain.startLifetime = new ParticleSystem.MinMaxCurve(0.30f, 0.60f);
            splashMain.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 5.0f);
            splashMain.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            splashMain.startColor = new Color(0.85f, 0.98f, 1.0f, 0.95f);
            splashMain.gravityModifier = 1.1f;

            var splashEmission = _splashPS.emission;
            splashEmission.enabled = false;
            var splashShape = _splashPS.shape;
            splashShape.enabled = false;

            var splashColor = _splashPS.colorOverLifetime;
            splashColor.enabled = true;
            Gradient splashGrad = new Gradient();
            splashGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.40f, 0.85f, 1.0f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.80f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            splashColor.color = splashGrad;

            var splashSize = _splashPS.sizeOverLifetime;
            splashSize.enabled = true;
            splashSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1.0f, 1f, 0.2f));

            var splashRend = splashObj.GetComponent<ParticleSystemRenderer>();
            splashRend.renderMode = ParticleSystemRenderMode.Billboard;
            if (waterMaterial != null) splashRend.sharedMaterial = waterMaterial;

            // 4. Ground Water Ripple Rings
            var rippleObj = new GameObject("VFX_Water_Ripples");
            rippleObj.transform.SetParent(transform);
            rippleObj.transform.localPosition = Vector3.zero;

            _ripplePS = rippleObj.AddComponent<ParticleSystem>();
            var ripMain = _ripplePS.main;
            ripMain.loop = false;
            ripMain.playOnAwake = false;
            ripMain.simulationSpace = ParticleSystemSimulationSpace.World;
            ripMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            ripMain.startSpeed = 0f;
            ripMain.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            ripMain.startColor = new Color(0.60f, 0.90f, 1.0f, 0.70f);
            ripMain.gravityModifier = 0f;

            var ripEmission = _ripplePS.emission;
            ripEmission.enabled = false;
            var ripShape = _ripplePS.shape;
            ripShape.enabled = false;

            var ripColor = _ripplePS.colorOverLifetime;
            ripColor.enabled = true;
            Gradient ripGrad = new Gradient();
            ripGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.70f, 0.95f, 1f), 0f), new GradientColorKey(new Color(0.40f, 0.80f, 1f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.50f, 0.4f), new GradientAlphaKey(0f, 1f) }
            );
            ripColor.color = ripGrad;

            var ripSize = _ripplePS.sizeOverLifetime;
            ripSize.enabled = true;
            ripSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 1.8f));

            var ripRend = rippleObj.GetComponent<ParticleSystemRenderer>();
            ripRend.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            if (rippleMaterial != null) ripRend.sharedMaterial = rippleMaterial;
            else if (waterMaterial != null) ripRend.sharedMaterial = waterMaterial;
        }

        private void HandleWaterSprayed(Vector3 origin, Vector3 target)
        {
            Vector3 toTarget = (target - origin);
            float dist = toTarget.magnitude;
            if (dist < 0.1f) return;

            Vector3 aimDir = toTarget.normalized;
            // Pastikan titik tembak berada persis di ujung depan moncong senjata
            Vector3 startPos = origin;
            if (startPos.y < 0.3f) startPos.y = 0.52f;

            float speed = 22.0f;
            float flightTime = Mathf.Clamp(dist / speed, 0.15f, 0.40f);
            Vector3 streamVel = aimDir * speed + new Vector3(0f, 0.60f, 0f);

            // 1. Emit Jet Droplets dari moncong senjata lurus ke depan menuju target
            for (int i = 0; i < 10; i++)
            {
                // Titik spawn sedikit berjarak di depan moncong agar membentuk aliran air rapat
                Vector3 emitPos = startPos + aimDir * (i * 0.08f) + Random.insideUnitSphere * 0.02f;
                var p = new ParticleSystem.EmitParams
                {
                    position = emitPos,
                    velocity = streamVel + Random.insideUnitSphere * 0.35f,
                    startSize = Random.Range(0.24f, 0.38f),
                    startLifetime = flightTime
                };
                _streamPS.Emit(p, 1);
            }

            // 2. Emit Spray Mist di depan moncong (hanya menyebar ke depan)
            for (int i = 0; i < 4; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = startPos + aimDir * 0.18f + Random.insideUnitSphere * 0.04f,
                    velocity = streamVel * Random.Range(0.75f, 1.05f) + Random.insideUnitSphere * 0.6f,
                    startSize = Random.Range(0.35f, 0.65f),
                    startLifetime = flightTime * 1.1f
                };
                _mistPS.Emit(p, 1);
            }

            // 3. Emit Impact Splash at Target
            Vector3 hitCenter = target;
            hitCenter.y = 0.08f;

            for (int i = 0; i < 18; i++)
            {
                Vector3 splashVel = new Vector3(Random.Range(-2.9f, 2.9f), Random.Range(2.0f, 4.6f), Random.Range(-2.9f, 2.9f));
                var p = new ParticleSystem.EmitParams
                {
                    position = hitCenter + new Vector3(Random.Range(-0.35f, 0.35f), 0.05f, Random.Range(-0.35f, 0.35f)),
                    velocity = splashVel,
                    startSize = Random.Range(0.28f, 0.65f),
                    startLifetime = Random.Range(0.32f, 0.58f)
                };
                _splashPS.Emit(p, 1);
            }

            // 4. Emit Ground Water Ripples
            if (Random.value < 0.65f && _ripplePS != null)
            {
                var ripParam = new ParticleSystem.EmitParams
                {
                    position = hitCenter + new Vector3(Random.Range(-0.18f, 0.18f), 0.04f, Random.Range(-0.18f, 0.18f)),
                    startSize = Random.Range(0.75f, 1.25f),
                    startLifetime = Random.Range(0.45f, 0.72f)
                };
                _ripplePS.Emit(ripParam, 1);
            }
        }
    }
}
