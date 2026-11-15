using System.Collections;
using UnityEngine;
using TMPro;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.UI
{
    public class FloatingToastUI : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private GameObject toastRoot;
        [SerializeField] private TextMeshProUGUI messageText;
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("Timing")]
        [SerializeField] private float displayDuration = 1.8f;

        private Coroutine _toastCoroutine;

        private void OnEnable()
        {
            GameEvents.OnActionFailed += ShowToast;
        }

        private void OnDisable()
        {
            GameEvents.OnActionFailed -= ShowToast;
        }

        private void Awake()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (messageText == null) messageText = GetComponentInChildren<TextMeshProUGUI>(true);
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
            }
        }

        private void Start()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
            }
        }

        public void ShowToast(string message)
        {
            if (!gameObject.activeInHierarchy) return;
            if (_toastCoroutine != null)
            {
                StopCoroutine(_toastCoroutine);
            }
            _toastCoroutine = StartCoroutine(ToastRoutine(message));
        }

        private IEnumerator ToastRoutine(string message)
        {
            if (messageText == null) yield break;

            messageText.text = $"[ ! ] {message}";
            if (toastRoot != null && !toastRoot.activeSelf) toastRoot.SetActive(true);

            // Animate In
            float inDur = 0.2f;
            float t = 0f;
            while (t < inDur)
            {
                t += Time.deltaTime;
                if (canvasGroup != null) canvasGroup.alpha = Mathf.Lerp(0f, 1f, t / inDur);
                yield return null;
            }
            if (canvasGroup != null) canvasGroup.alpha = 1f;

            // Wait
            yield return new WaitForSeconds(displayDuration);

            // Animate Out
            float outDur = 0.35f;
            t = 0f;
            while (t < outDur)
            {
                t += Time.deltaTime;
                if (canvasGroup != null) canvasGroup.alpha = Mathf.Lerp(1f, 0f, t / outDur);
                yield return null;
            }

            if (canvasGroup != null) canvasGroup.alpha = 0f;
            if (toastRoot != null && toastRoot != gameObject) toastRoot.SetActive(false);
        }
    }
}
