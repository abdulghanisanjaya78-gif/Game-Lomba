using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class HoverOvalButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Warna Teks Saat Hover")]
    [SerializeField] private bool changeTextColor = true;
    [SerializeField] private Color hoverTextColor = new Color(1f, 0.88f, 0.38f, 1f);
    [SerializeField] private float textColorSpeed = 10f;

    [Header("Warna Api")]
    [SerializeField] private Color outerFlameColor = new Color(1f, 0.24f, 0.03f, 0.42f);
    [SerializeField] private Color midFlameColor = new Color(1f, 0.58f, 0.06f, 0.92f);
    [SerializeField] private Color coreFlameColor = new Color(1f, 0.96f, 0.72f, 1f);

    [Header("Bentuk & Ukuran")]
    [SerializeField] private float thickness = 4.2f;
    [SerializeField] private Vector2 padding = new Vector2(28f, 6f);
    [SerializeField] private float flameFlicker = 2.4f;

    [Header("Animasi & Percikan Bara")]
    [SerializeField] private float drawSpeed = 4.6f;
    [SerializeField] private float fadeOutSpeed = 7.5f;
    [SerializeField] private float emberSpawnRate = 20f;

    private ProceduralFireOvalGraphic fireGraphic;
    private RectTransform ringRect;
    private TMP_Text targetText;
    private Color normalTextColor = Color.white;
    private bool isHovered = false;
    private float sweepFill = 0f;
    private float ringAlpha = 0f;

    private void Awake()
    {
        targetText = GetComponentInChildren<TMP_Text>();
        if (targetText != null)
        {
            normalTextColor = targetText.color;
        }

        Transform oldRing = transform.Find("HoverFireRing");
        if (oldRing != null)
        {
            Destroy(oldRing.gameObject);
        }

        GameObject ringObj = new GameObject(
            "HoverFireRing",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(ProceduralFireOvalGraphic),
            typeof(LayoutElement)
        );
        ringObj.transform.SetParent(transform, false);
        ringObj.GetComponent<LayoutElement>().ignoreLayout = true;

        ringRect = ringObj.GetComponent<RectTransform>();
        ringRect.anchorMin = new Vector2(0.5f, 0.5f);
        ringRect.anchorMax = new Vector2(0.5f, 0.5f);
        ringRect.pivot = new Vector2(0.5f, 0.5f);

        fireGraphic = ringObj.GetComponent<ProceduralFireOvalGraphic>();
        fireGraphic.raycastTarget = false;
        ApplySettings();
        SyncRingToTextBounds();
        fireGraphic.ClearAll();
    }

    private void SyncRingToTextBounds()
    {
        if (ringRect == null) return;
        RectTransform selfRect = transform as RectTransform;
        float fallbackW = selfRect != null && selfRect.rect.width > 10f ? selfRect.rect.width : 280f;
        float fallbackH = selfRect != null && selfRect.rect.height > 10f ? selfRect.rect.height : 76f;

        if (targetText != null && !string.IsNullOrWhiteSpace(targetText.text))
        {
            Vector2 pref = targetText.GetPreferredValues(targetText.text.Trim());
            float w = Mathf.Clamp(pref.x + padding.x * 2.2f, 150f, fallbackW + padding.x * 2f);
            float h = Mathf.Clamp(pref.y + padding.y * 2.0f, 58f, Mathf.Max(84f, fallbackH + padding.y * 2f));
            ringRect.anchoredPosition = targetText.rectTransform.anchoredPosition;
            ringRect.sizeDelta = new Vector2(w, h);
        }
        else
        {
            ringRect.anchoredPosition = Vector2.zero;
            ringRect.sizeDelta = new Vector2(fallbackW, fallbackH);
        }
    }

    private void ApplySettings()
    {
        if (fireGraphic == null) return;
        fireGraphic.outerColor = outerFlameColor;
        fireGraphic.midColor = midFlameColor;
        fireGraphic.coreColor = coreFlameColor;
        fireGraphic.thickness = Mathf.Min(thickness, 4.5f);
        fireGraphic.flickerAmplitude = Mathf.Min(flameFlicker, 2.8f);
        fireGraphic.emberRate = emberSpawnRate;
    }

    private void OnEnable()
    {
        isHovered = false;
        sweepFill = 0f;
        ringAlpha = 0f;
        if (targetText != null) targetText.color = normalTextColor;
        if (fireGraphic != null) fireGraphic.ClearAll();
    }

    private void OnDisable()
    {
        isHovered = false;
        sweepFill = 0f;
        ringAlpha = 0f;

        if (targetText != null)
        {
            targetText.color = normalTextColor;
        }

        if (fireGraphic != null)
        {
            fireGraphic.ClearAll();
        }
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        if (changeTextColor && targetText != null)
        {
            Color desiredTextColor = isHovered ? hoverTextColor : normalTextColor;
            targetText.color = Color.Lerp(targetText.color, desiredTextColor, textColorSpeed * dt);
        }

        if (fireGraphic == null) return;

        if (isHovered)
        {
            SyncRingToTextBounds();
            ringAlpha = Mathf.MoveTowards(ringAlpha, 1f, fadeOutSpeed * 1.35f * dt);
            sweepFill = Mathf.MoveTowards(sweepFill, 1f, drawSpeed * dt);
        }
        else
        {
            // Memudar mulus seluruh cincin tanpa menyusut balik menjadi potongan garis kecil
            ringAlpha = Mathf.MoveTowards(ringAlpha, 0f, fadeOutSpeed * dt);
            if (ringAlpha <= 0.005f)
            {
                sweepFill = 0f;
            }
        }

        fireGraphic.SetState(sweepFill, ringAlpha);
        fireGraphic.UpdateFire(dt, isHovered);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!isHovered && ringAlpha <= 0.05f)
        {
            sweepFill = 0.08f;
        }
        isHovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
    }
}
