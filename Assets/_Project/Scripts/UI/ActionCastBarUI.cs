using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.UI
{
    public class ActionCastBarUI : MonoBehaviour
    {
        [Header("Cast Bar Elements")]
        [SerializeField] private GameObject castBarRoot;
        [SerializeField] private Image fillBarImage;
        [SerializeField] private TextMeshProUGUI actionNameText;
        [SerializeField] private Vector3 worldOffset = new Vector3(0f, 2.4f, 0f);

        [Header("Floating Probe Result Element")]
        [SerializeField] private GameObject probeResultRoot;
        [SerializeField] private TextMeshProUGUI probeResultText;

        private Transform _playerTransform;
        private Camera _mainCamera;
        private Coroutine _probeResultCoroutine;

        private void OnEnable()
        {
            GameEvents.OnActionStarted += HandleActionStarted;
            GameEvents.OnActionProgress += HandleActionProgress;
            GameEvents.OnActionCompleted += HandleActionCompleted;
            GameEvents.OnActionCancelled += HandleActionCancelled;
            GameEvents.OnCellHeatRevealed += HandleCellHeatRevealed;
        }

        private void OnDisable()
        {
            GameEvents.OnActionStarted -= HandleActionStarted;
            GameEvents.OnActionProgress -= HandleActionProgress;
            GameEvents.OnActionCompleted -= HandleActionCompleted;
            GameEvents.OnActionCancelled -= HandleActionCancelled;
            GameEvents.OnCellHeatRevealed -= HandleCellHeatRevealed;
        }

        private void Awake()
        {
            if (castBarRoot == null)
            {
                var bg = transform.Find("Bar_Background");
                if (bg != null) castBarRoot = bg.gameObject;
            }
            if (actionNameText == null)
            {
                var label = transform.Find("Action_Label");
                if (label != null) actionNameText = label.GetComponent<TextMeshProUGUI>();
            }
            if (fillBarImage == null && castBarRoot != null)
            {
                var fill = castBarRoot.transform.Find("Bar_Fill");
                if (fill != null) fillBarImage = fill.GetComponent<Image>();
            }
            if (probeResultRoot == null)
            {
                var popup = transform.Find("Popup_Feedback_Text");
                if (popup != null)
                {
                    probeResultRoot = popup.gameObject;
                    if (probeResultText == null) probeResultText = popup.GetComponent<TextMeshProUGUI>();
                }
            }

            if (castBarRoot != null) castBarRoot.SetActive(false);
            if (actionNameText != null) actionNameText.gameObject.SetActive(false);
            if (probeResultRoot != null) probeResultRoot.SetActive(false);
        }

        private void Start()
        {
            _mainCamera = Camera.main;
            FindPlayer();

            if (castBarRoot != null) castBarRoot.SetActive(false);
            if (actionNameText != null) actionNameText.gameObject.SetActive(false);
            if (probeResultRoot != null) probeResultRoot.SetActive(false);
        }

        private void FindPlayer()
        {
            if (_playerTransform == null)
            {
                var player = GameObject.Find("Firefighter_Player");
                if (player != null) _playerTransform = player.transform;
            }
        }

        private void LateUpdate()
        {
            if (_playerTransform == null)
            {
                FindPlayer();
                if (_playerTransform == null) return;
            }

            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera == null) return;

            // Position world-space UI above player's head
            Vector3 worldPos = _playerTransform.position + worldOffset;
            transform.position = worldPos;

            // Billboard towards camera
            transform.rotation = _mainCamera.transform.rotation;

            // Synchronize visibility of the label with the cast bar root
            if (actionNameText != null && castBarRoot != null)
            {
                if (actionNameText.gameObject.activeSelf != castBarRoot.activeSelf)
                {
                    actionNameText.gameObject.SetActive(castBarRoot.activeSelf);
                }
            }
        }

        private void HandleActionStarted(string actionName, float duration)
        {
            if (castBarRoot != null)
            {
                castBarRoot.SetActive(true);
            }

            if (actionNameText != null)
            {
                actionNameText.gameObject.SetActive(true);
                actionNameText.text = actionName;
            }

            if (fillBarImage != null)
            {
                fillBarImage.fillAmount = 0f;
            }
        }

        private void HandleActionProgress(float progress)
        {
            if (fillBarImage != null)
            {
                fillBarImage.fillAmount = Mathf.Clamp01(progress);
            }
        }

        private void HandleActionCompleted()
        {
            if (castBarRoot != null)
            {
                castBarRoot.SetActive(false);
            }
            if (actionNameText != null)
            {
                actionNameText.gameObject.SetActive(false);
            }
        }

        private void HandleActionCancelled()
        {
            if (castBarRoot != null)
            {
                castBarRoot.SetActive(false);
            }
            if (actionNameText != null)
            {
                actionNameText.gameObject.SetActive(false);
            }
        }

        private void HandleCellHeatRevealed(GridCoord coord, ProbeHeatTier tier, float duration)
        {
            if (_probeResultCoroutine != null)
            {
                StopCoroutine(_probeResultCoroutine);
            }
            _probeResultCoroutine = StartCoroutine(ShowProbeResultRoutine(tier));
        }

        private IEnumerator ShowProbeResultRoutine(ProbeHeatTier tier)
        {
            if (probeResultRoot == null || probeResultText == null) yield break;

            string tierName;
            Color tierColor;

            switch (tier)
            {
                case ProbeHeatTier.VeryHot:
                    tierName = "SANGAT PANAS! (Kritis)";
                    tierColor = new Color(1.0f, 0.22f, 0.18f, 1f); // Merah
                    break;
                case ProbeHeatTier.Hot:
                    tierName = "PANAS! (Bara Api)";
                    tierColor = new Color(1.0f, 0.52f, 0.15f, 1f); // Oranye
                    break;
                case ProbeHeatTier.Warm:
                    tierName = "HANGAT (Bawah Tanah)";
                    tierColor = new Color(1.0f, 0.85f, 0.20f, 1f); // Kuning
                    break;
                default: // Cold
                    tierName = "DINGIN (Aman)";
                    tierColor = new Color(0.25f, 0.55f, 1.0f, 1f); // Biru
                    break;
            }

            probeResultText.text = tierName;
            probeResultText.color = tierColor;
            probeResultRoot.SetActive(true);

            Vector3 startLocalPos = new Vector3(0f, 0.4f, 0f);
            Vector3 endLocalPos = new Vector3(0f, 1.2f, 0f);

            float t = 0f;
            float dur = 1.4f;

            while (t < dur)
            {
                t += Time.deltaTime;
                float norm = t / dur;

                probeResultRoot.transform.localPosition = Vector3.Lerp(startLocalPos, endLocalPos, Mathf.SmoothStep(0f, 1f, norm));

                // Fade out towards the end
                float alpha = norm > 0.65f ? Mathf.Lerp(1f, 0f, (norm - 0.65f) / 0.35f) : 1f;
                Color c = tierColor;
                c.a = alpha;
                probeResultText.color = c;

                yield return null;
            }

            probeResultRoot.SetActive(false);
        }
    }
}
