using UnityEngine;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.Player
{
    /// <summary>
    /// Visual effects for refilling water at the canal/river.
    /// Emits glowing water intake droplets & water ripples flowing towards the player's tank.
    /// </summary>
    public class CanalRefillVFX : MonoBehaviour
    {
        [Header("Materials")]
        [SerializeField] private Material waterMaterial;
        [SerializeField] private Material rippleMaterial;

        private ParticleSystem _refillDropletsPS;
        private ParticleSystem _canalRipplePS;
        private bool _isRefilling = false;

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
            GameEvents.OnCanalRefillStatusChanged += HandleRefillStatusChanged;
            GameEvents.OnWaterChanged += HandleWaterChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnCanalRefillStatusChanged -= HandleRefillStatusChanged;
            GameEvents.OnWaterChanged -= HandleWaterChanged;
        }

        private void SetupParticleSystems()
        {
            // 1. Refill Droplets Suction Stream
            var dropObj = new GameObject("VFX_Canal_Refill_Droplets");
            dropObj.transform.SetParent(transform);
            dropObj.transform.localPosition = new Vector3(0f, 0.1f, 0f);

            _refillDropletsPS = dropObj.AddComponent<ParticleSystem>();
            var main = _refillDropletsPS.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 3.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
            main.startColor = new Color(0.40f, 0.88f, 1.0f, 0.90f);
            main.gravityModifier = -0.5f; // Floating upward towards tank

            var emission = _refillDropletsPS.emission;
            emission.rateOverTime = 25f;
            emission.enabled = false;

            var shape = _refillDropletsPS.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.8f;
            shape.radiusThickness = 1.0f;
            shape.rotation = new Vector3(90f, 0f, 0f); // Horizontal ring around player

            var colorLifetime = _refillDropletsPS.colorOverLifetime;
            colorLifetime.enabled = true;
            Gradient dropGrad = new Gradient();
            dropGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.6f, 0.95f, 1f), 0f), new GradientColorKey(new Color(0.2f, 0.7f, 1f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(1.0f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            colorLifetime.color = dropGrad;

            var rend = dropObj.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            if (waterMaterial != null) rend.sharedMaterial = waterMaterial;

            // 2. Swirling Water Ripple at Ground/Canal Surface
            var ripObj = new GameObject("VFX_Canal_Refill_Ripples");
            ripObj.transform.SetParent(transform);
            ripObj.transform.localPosition = new Vector3(0f, 0.05f, 0f);

            _canalRipplePS = ripObj.AddComponent<ParticleSystem>();
            var ripMain = _canalRipplePS.main;
            ripMain.loop = true;
            ripMain.playOnAwake = false;
            ripMain.simulationSpace = ParticleSystemSimulationSpace.World;
            ripMain.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
            ripMain.startSpeed = 0f;
            ripMain.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            ripMain.startColor = new Color(0.50f, 0.85f, 1.0f, 0.65f);
            ripMain.gravityModifier = 0f;

            var ripEmission = _canalRipplePS.emission;
            ripEmission.rateOverTime = 4f;
            ripEmission.enabled = false;

            var ripShape = _canalRipplePS.shape;
            ripShape.shapeType = ParticleSystemShapeType.Circle;
            ripShape.radius = 0.5f;

            var ripSize = _canalRipplePS.sizeOverLifetime;
            ripSize.enabled = true;
            ripSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));

            var ripColor = _canalRipplePS.colorOverLifetime;
            ripColor.enabled = true;
            Gradient ripGrad = new Gradient();
            ripGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.6f, 0.9f, 1f), 0f), new GradientColorKey(new Color(0.3f, 0.7f, 0.95f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.70f, 0f), new GradientAlphaKey(0.40f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            ripColor.color = ripGrad;

            var ripRend = ripObj.GetComponent<ParticleSystemRenderer>();
            ripRend.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            if (rippleMaterial != null) ripRend.sharedMaterial = rippleMaterial;
            else if (waterMaterial != null) ripRend.sharedMaterial = waterMaterial;
        }

        private void HandleRefillStatusChanged(bool isRefilling)
        {
            _isRefilling = isRefilling;
            UpdateParticleEmission();
        }

        private void HandleWaterChanged(float current, float max)
        {
            if (current >= max && _isRefilling)
            {
                // Full tank
                _isRefilling = false;
                UpdateParticleEmission();
            }
        }

        private void UpdateParticleEmission()
        {
            if (_refillDropletsPS != null)
            {
                var em = _refillDropletsPS.emission;
                em.enabled = _isRefilling;
                if (_isRefilling && !_refillDropletsPS.isPlaying) _refillDropletsPS.Play();
                else if (!_isRefilling && _refillDropletsPS.isPlaying) _refillDropletsPS.Stop();
            }

            if (_canalRipplePS != null)
            {
                var em = _canalRipplePS.emission;
                em.enabled = _isRefilling;
                if (_isRefilling && !_canalRipplePS.isPlaying) _canalRipplePS.Play();
                else if (!_isRefilling && _canalRipplePS.isPlaying) _canalRipplePS.Stop();
            }
        }
    }
}
