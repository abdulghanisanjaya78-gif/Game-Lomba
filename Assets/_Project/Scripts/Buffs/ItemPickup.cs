using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Audio;
using ApiDiBawahTanah.Player;

namespace ApiDiBawahTanah.Buffs
{
    public class ItemPickup : MonoBehaviour
    {
        private BuffItemData _itemData;
        private float _lifetime = 40f;
        private float _age = 0f;
        private Transform _visualRoot;
        private Transform _ringTransform;
        private Transform _iconBillboard;
        private Renderer[] _meshRenderers;
        private PlayerController _player;
        private Camera _cam;
        private bool _collected = false;

        private const float PickupRadius = 1.25f;

        public BuffItemData ItemData => _itemData;

        public void Initialize(BuffItemData data, float lifetime, Sprite ringSprite)
        {
            _itemData = data;
            _lifetime = lifetime;
            _age = 0f;
            _collected = false;

            _player = Object.FindAnyObjectByType<PlayerController>();
            _cam = Camera.main;

            BuildVisuals(ringSprite);
        }

        private void BuildVisuals(Sprite ringSprite)
        {
            Color accent = _itemData != null ? _itemData.accentColor : new Color(0.25f, 0.85f, 1f);

            // 1. Ground pulsing halo ring
            var ringGo = new GameObject("Pickup_GroundRing");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ringGo.transform.localScale = Vector3.one * 1.45f;
            var ringSr = ringGo.AddComponent<SpriteRenderer>();
            if (ringSprite != null) ringSr.sprite = ringSprite;
            ringSr.color = new Color(accent.r, accent.g, accent.b, 0.80f);
            _ringTransform = ringGo.transform;

            // 2. 3D Kenney Prop (or fallback crate)
            var visGo = new GameObject("Pickup_3DModel");
            visGo.transform.SetParent(transform, false);
            visGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            _visualRoot = visGo.transform;

            GameObject modelGo = null;
            if (_itemData != null && _itemData.modelPrefab != null)
            {
                modelGo = Instantiate(_itemData.modelPrefab, _visualRoot);
                modelGo.transform.localPosition = Vector3.zero;
                modelGo.transform.localRotation = Quaternion.identity;

                // Normalize scale neatly (~0.65m height/width) based on renderer bounds
                var rends = modelGo.GetComponentsInChildren<Renderer>(true);
                Bounds b = new Bounds(modelGo.transform.position, Vector3.zero);
                bool hasB = false;
                foreach (var r in rends)
                {
                    if (!hasB) { b = r.bounds; hasB = true; }
                    else b.Encapsulate(r.bounds);
                }
                if (hasB && b.size.magnitude > 0.001f)
                {
                    float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                    float normScale = 0.62f / maxDim;
                    modelGo.transform.localScale = Vector3.one * normScale;
                    modelGo.transform.localPosition = new Vector3(0f, -b.extents.y * normScale * 0.25f, 0f);
                }
                else
                {
                    modelGo.transform.localScale = Vector3.one * 0.8f;
                }
            }
            else
            {
                modelGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                modelGo.transform.SetParent(_visualRoot, false);
                modelGo.transform.localScale = Vector3.one * 0.45f;
                var col = modelGo.GetComponent<Collider>();
                if (col != null) Destroy(col);
            }

            // Ensure URP Lit materials so Kenney FBX never renders pink or flat grey
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _meshRenderers = modelGo.GetComponentsInChildren<Renderer>(true);
            foreach (var r in _meshRenderers)
            {
                var mats = r.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].shader.name.Contains("Universal Render Pipeline"))
                    {
                        var m = new Material(urpLit);
                        Color baseCol = Color.Lerp(Color.white, accent, 0.72f);
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
                        m.color = baseCol;
                        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
                        if (m.HasProperty("_EmissionColor"))
                        {
                            m.EnableKeyword("_EMISSION");
                            m.SetColor("_EmissionColor", accent * 0.25f);
                        }
                        mats[i] = m;
                    }
                    else
                    {
                        Color tinted = Color.Lerp(mats[i].color, accent, 0.35f);
                        if (mats[i].HasProperty("_BaseColor")) mats[i].SetColor("_BaseColor", tinted);
                        mats[i].color = tinted;
                    }
                }
                r.materials = mats;
            }

            // 3. Floating Sprite Icon above the 3D prop
            if (_itemData != null && _itemData.icon != null)
            {
                var iconGo = new GameObject("Pickup_IconBillboard");
                iconGo.transform.SetParent(transform, false);
                iconGo.transform.localPosition = new Vector3(0f, 1.25f, 0f);
                iconGo.transform.localScale = Vector3.one * 0.11f;
                var sr = iconGo.AddComponent<SpriteRenderer>();
                sr.sprite = _itemData.icon;
                sr.color = Color.Lerp(Color.white, accent, 0.25f);
                sr.sortingOrder = 20;
                _iconBillboard = iconGo.transform;
            }
        }

        private void Update()
        {
            if (_collected) return;
            if (Time.timeScale <= 0f) return;

            _age += Time.deltaTime;
            if (_age >= _lifetime)
            {
                Destroy(gameObject);
                return;
            }

            // Bob & Spin 3D prop
            float bob = Mathf.Sin(_age * 3.0f) * 0.10f;
            if (_visualRoot != null)
            {
                _visualRoot.localPosition = new Vector3(0f, 0.45f + bob, 0f);
                _visualRoot.Rotate(Vector3.up, 75f * Time.deltaTime, Space.World);
            }

            // Pulse ring
            if (_ringTransform != null)
            {
                float s = 1.35f + Mathf.Sin(_age * 4.5f) * 0.18f;
                _ringTransform.localScale = Vector3.one * s;
            }

            // Billboard icon
            if (_iconBillboard != null)
            {
                if (_cam == null) _cam = Camera.main;
                if (_cam != null)
                {
                    _iconBillboard.rotation = _cam.transform.rotation;
                }
                _iconBillboard.localPosition = new Vector3(0f, 1.25f + bob * 0.7f, 0f);
            }

            // Blink warning in final 8 seconds
            if (_lifetime - _age <= 8f && _visualRoot != null)
            {
                bool show = Mathf.Sin(_age * 16f) > -0.25f;
                if (_visualRoot.gameObject.activeSelf != show)
                    _visualRoot.gameObject.SetActive(show);
            }

            // Distance pickup check against PlayerController
            if (_player == null) _player = Object.FindAnyObjectByType<PlayerController>();
            if (_player != null)
            {
                Vector3 diff = _player.transform.position - transform.position;
                diff.y = 0f;
                if (diff.sqrMagnitude <= PickupRadius * PickupRadius)
                {
                    Collect();
                }
            }
        }

        private void Collect()
        {
            _collected = true;
            if (BuffManager.Instance != null && _itemData != null)
            {
                BuffManager.Instance.AddTimedItem(_itemData);
            }

            AudioManager.Instance?.PlayBuffChime();
            if (_itemData != null)
            {
                GameEvents.TriggerWarningToast($"Item: {_itemData.title} ({Mathf.RoundToInt(_itemData.duration)} dtk)");
            }

            Destroy(gameObject);
        }
    }
}
