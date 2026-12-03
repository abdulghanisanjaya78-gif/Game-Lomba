using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class TitleToMainMenuTransition : MonoBehaviour, IPointerClickHandler
{
    [Header("Referensi UI")]
    [SerializeField] private CanvasGroup titleScreenGroup;
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private CanvasGroup mainMenuGroup;

    [Header("Pengaturan Gerakan Kamera ke Bawah")]
    [SerializeField] private Transform targetCamera;
    [SerializeField] private float startCameraY = 11.5f;
    [SerializeField] private float menuCameraY = 2.65f;
    [SerializeField] private float startCameraPitch = 3.0f;
    [SerializeField] private float menuCameraPitch = 13.0f;
    [SerializeField] private float transitionDuration = 1.5f;

    [Header("Animasi Teks & Menu")]
    [SerializeField] private float promptBlinkSpeed = 2.5f;
    [SerializeField] private float titleSlideUpDistance = 120f;
    [SerializeField] private float menuSlideUpDistance = 35f;

    private bool hasStarted = false;
    public bool HasCompletedTransition { get; private set; } = false;
    private RectTransform titleRect;
    private RectTransform menuRect;
    private Vector2 titleInitialPos;
    private Vector2 menuInitialPos;

    private void Awake()
    {
        if (targetCamera == null && Camera.main != null)
            targetCamera = Camera.main.transform;

        if (titleScreenGroup != null)
        {
            titleRect = titleScreenGroup.GetComponent<RectTransform>();
            titleInitialPos = titleRect.anchoredPosition;
            titleScreenGroup.alpha = 1f;
            titleScreenGroup.interactable = true;
            titleScreenGroup.blocksRaycasts = true;
        }

        if (mainMenuGroup != null)
        {
            menuRect = mainMenuGroup.GetComponent<RectTransform>();
            menuInitialPos = menuRect.anchoredPosition;
            mainMenuGroup.alpha = 0f;
            mainMenuGroup.interactable = false;
            mainMenuGroup.blocksRaycasts = false;
        }

        if (targetCamera != null)
        {
            Vector3 camPos = targetCamera.position;
            camPos.y = startCameraY;
            targetCamera.position = camPos;

            Vector3 camEul = targetCamera.eulerAngles;
            targetCamera.rotation = Quaternion.Euler(startCameraPitch, camEul.y, camEul.z);
        }
    }

    private void Update()
    {
        if (hasStarted) return;

        // Efek teks "Klik di Mana Saja" berkedip halus
        if (promptText != null)
        {
            Color c = promptText.color;
            c.a = Mathf.Lerp(0.3f, 1f, (Mathf.Sin(Time.unscaledTime * promptBlinkSpeed) + 1f) * 0.5f);
            promptText.color = c;
        }

        // Mendukung klik mouse maupun tekan tombol keyboard apa saja
        if (IsAnyInputPressed())
        {
            TriggerTransition();
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        TriggerTransition();
    }

    public void TriggerTransition()
    {
        if (hasStarted) return;
        hasStarted = true;

        if (titleScreenGroup != null)
        {
            titleScreenGroup.interactable = false;
            titleScreenGroup.blocksRaycasts = false;
        }

        StartCoroutine(AnimateDownToMenu());
    }

    private IEnumerator AnimateDownToMenu()
    {
        float elapsed = 0f;
        Vector3 camStartPos = targetCamera != null ? targetCamera.position : Vector3.zero;
        Vector3 camEndPos = new Vector3(camStartPos.x, menuCameraY, camStartPos.z);
        Vector3 camBaseEuler = targetCamera != null ? targetCamera.eulerAngles : Vector3.zero;

        while (elapsed < transitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / transitionDuration);

            // Cubic Ease-Out: meluncur cepat di awal lalu melambat halus saat tiba di bawah
            float ease = 1f - Mathf.Pow(1f - t, 3f);

            // 1. Gerakkan kamera turun & miringkan pitch dari cakrawala (startCameraPitch) ke lembah (menuCameraPitch)
            if (targetCamera != null)
            {
                targetCamera.position = Vector3.Lerp(camStartPos, camEndPos, ease);
                float pitch = Mathf.Lerp(startCameraPitch, menuCameraPitch, ease);
                targetCamera.rotation = Quaternion.Euler(pitch, camBaseEuler.y, camBaseEuler.z);
            }

            // 2. Layar judul pembuka bergeser naik & memudar di paruh pertama
            if (titleScreenGroup != null && titleRect != null)
            {
                float titleFadeT = Mathf.Clamp01(t * 1.8f);
                titleScreenGroup.alpha = 1f - titleFadeT;
                titleRect.anchoredPosition = titleInitialPos + Vector2.up * (titleSlideUpDistance * ease);
            }

            // 3. Mainmenu (logojudul + btngroup) muncul perlahan di paruh kedua
            if (mainMenuGroup != null && menuRect != null)
            {
                float menuFadeT = Mathf.Clamp01((t - 0.45f) / 0.55f);
                float menuEase = 1f - Mathf.Pow(1f - menuFadeT, 2f);
                mainMenuGroup.alpha = menuEase;
                menuRect.anchoredPosition = menuInitialPos - Vector2.up * (menuSlideUpDistance * (1f - menuEase));
            }

            yield return null;
        }

        if (targetCamera != null)
        {
            targetCamera.position = camEndPos;
            targetCamera.rotation = Quaternion.Euler(menuCameraPitch, camBaseEuler.y, camBaseEuler.z);
        }

        if (titleScreenGroup != null)
            titleScreenGroup.gameObject.SetActive(false);

        if (mainMenuGroup != null)
        {
            mainMenuGroup.alpha = 1f;
            menuRect.anchoredPosition = menuInitialPos;
            mainMenuGroup.interactable = true;
            mainMenuGroup.blocksRaycasts = true;
        }

        HasCompletedTransition = true;
    }

    private bool IsAnyInputPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
            return true;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.anyKeyDown || Input.GetMouseButtonDown(0))
            return true;
#endif
        return false;
    }
}