using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public class ProceduralUIPanel : MonoBehaviour
{
    [Header("Warna Panel")]
    [SerializeField] private Color backgroundColor = new Color(0.11f, 0.07f, 0.05f, 0.94f);
    [SerializeField] private Color borderColor = new Color(1f, 0.48f, 0.08f, 0.9f);
    [SerializeField] private Color innerGlowColor = new Color(1f, 0.25f, 0.02f, 0.18f);

    [Header("Bentuk & Garis Pemisah Judul")]
    [SerializeField] private float cornerRadius = 22f;
    [SerializeField] private float borderThickness = 4f;
    [SerializeField] private bool showHeaderDivider = true;
    [SerializeField] private float dividerFromTop = 85f;

    private ProceduralPanelGraphic panelGraphic;
    private bool needsUpdate = false;

    private void OnEnable()
    {
        EnsureGraphic();
        ApplyStyle();
    }

    private void OnValidate()
    {
        needsUpdate = true;
    }

    private void Update()
    {
        if (needsUpdate)
        {
            needsUpdate = false;
            EnsureGraphic();
            ApplyStyle();
        }
    }

    private void EnsureGraphic()
    {
        Transform existing = transform.Find("PanelStyledBackground");
        GameObject bgObj;

        if (existing != null)
        {
            bgObj = existing.gameObject;
        }
        else
        {
            bgObj = new GameObject(
                "PanelStyledBackground",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(ProceduralPanelGraphic),
                typeof(LayoutElement)
            );
            bgObj.transform.SetParent(transform, false);
            bgObj.transform.SetAsFirstSibling();
        }

        var le = bgObj.GetComponent<LayoutElement>();
        if (le == null) le = bgObj.AddComponent<LayoutElement>();
        le.ignoreLayout = true;

        RectTransform rt = bgObj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        panelGraphic = bgObj.GetComponent<ProceduralPanelGraphic>();
        if (panelGraphic == null)
        {
            panelGraphic = bgObj.AddComponent<ProceduralPanelGraphic>();
        }
        panelGraphic.raycastTarget = true;
    }

    private void ApplyStyle()
    {
        if (panelGraphic == null) return;
        panelGraphic.bgColor = backgroundColor;
        panelGraphic.borderColor = borderColor;
        panelGraphic.glowColor = innerGlowColor;
        panelGraphic.radius = cornerRadius;
        panelGraphic.borderWidth = borderThickness;
        panelGraphic.drawDivider = showHeaderDivider;
        panelGraphic.dividerTopOffset = dividerFromTop;
        panelGraphic.SetVerticesDirty();
    }
}
