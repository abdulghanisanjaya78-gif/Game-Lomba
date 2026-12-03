using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[ExecuteAlways]
public class ProceduralGameLogo : MonoBehaviour
{
    [Header("Teks & Font Logo")]
    [SerializeField] private TMP_FontAsset customFont;
    [SerializeField] private string topText = "API DI BAWAH";
    [SerializeField] private string bottomText = "TANAH";
    [SerializeField] private float topFontSize = 76f;
    [SerializeField] private float bottomFontSize = 148f;
    [SerializeField] private float lineSpacing = -18f;
    [SerializeField] private float characterSpacing = 3f;

    [Header("Warna Gradasi Api")]
    [SerializeField] private Color topRowTopColor = new Color(1f, 0.98f, 0.55f, 1f);
    [SerializeField] private Color topRowBottomColor = new Color(1f, 0.65f, 0.08f, 1f);
    [SerializeField] private Color bottomRowTopColor = new Color(1f, 0.52f, 0.06f, 1f);
    [SerializeField] private Color bottomRowBottomColor = new Color(0.88f, 0.16f, 0.04f, 1f);

    [Header("Outline & Ketebalan 3D")]
    [SerializeField] private Color outlineAndShadowColor = new Color(0.12f, 0.06f, 0.04f, 1f);
    [Range(0f, 0.45f)]
    [SerializeField] private float outlineThickness = 0.28f;
    [SerializeField] private float extrusionDepth = 12f;

    [Header("Ornamen Api & Bebatuan Bawah Tanah")]
    [SerializeField] private bool showFlamesAndRocks = true;
    [SerializeField] private float flameHeight = 115f;
    [SerializeField] private Color rockDarkColor = new Color(0.14f, 0.08f, 0.06f, 1f);
    [SerializeField] private Color rockBodyColor = new Color(0.28f, 0.17f, 0.12f, 1f);
    [SerializeField] private Color rockRimGlowColor = new Color(1f, 0.45f, 0.08f, 0.75f);
    [SerializeField] private float emberSpawnRate = 24f;

    [Header("Animasi Mengambang")]
    [SerializeField] private float floatAmplitude = 6f;
    [SerializeField] private float floatSpeed = 2.2f;
    [SerializeField] private float tiltAngle = 2.5f;

    private RectTransform rectTransform;
    private Vector2 initialAnchoredPos;
    private ProceduralLogoArt logoArt;
    private bool needsRebuild = false;

    private void OnEnable()
    {
        rectTransform = GetComponent<RectTransform>();
        if (rectTransform != null)
        {
            initialAnchoredPos = rectTransform.anchoredPosition;
            rectTransform.localRotation = Quaternion.Euler(0f, 0f, tiltAngle);
        }
        BuildLogo();
    }

    private void OnValidate()
    {
        needsRebuild = true;
    }

    private void Update()
    {
        if (needsRebuild)
        {
            needsRebuild = false;
            if (rectTransform != null)
                rectTransform.localRotation = Quaternion.Euler(0f, 0f, tiltAngle);
            BuildLogo();
        }

        if (!Application.isPlaying) return;

        float t = Time.unscaledTime;

        if (rectTransform != null)
        {
            float offsetY = Mathf.Sin(t * floatSpeed) * floatAmplitude;
            rectTransform.anchoredPosition = initialAnchoredPos + new Vector2(0f, offsetY);
        }

        if (logoArt != null)
        {
            logoArt.UpdateVisuals(Time.unscaledDeltaTime);
        }
    }

    public void BuildLogo()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (Application.isPlaying)
                Destroy(child);
            else
                DestroyImmediate(child);
        }

        logoArt = null;

        if (showFlamesAndRocks)
        {
            GameObject artObj = new GameObject(
                "LogoFlamesAndRocks",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(ProceduralLogoArt)
            );
            artObj.transform.SetParent(transform, false);

            RectTransform artRt = artObj.GetComponent<RectTransform>();
            artRt.anchorMin = Vector2.zero;
            artRt.anchorMax = Vector2.one;
            artRt.offsetMin = Vector2.zero;
            artRt.offsetMax = Vector2.zero;

            logoArt = artObj.GetComponent<ProceduralLogoArt>();
            logoArt.raycastTarget = false;
            logoArt.flameHeight = flameHeight;
            logoArt.rockDark = rockDarkColor;
            logoArt.rockBody = rockBodyColor;
            logoArt.rockRim = rockRimGlowColor;
            logoArt.emberRate = emberSpawnRate;
            logoArt.SetVerticesDirty();
        }

        float topY = (bottomFontSize * 0.44f) + (lineSpacing * 0.5f);
        float bottomY = -(topFontSize * 0.44f) - (lineSpacing * 0.5f);

        // 3 lapis bayangan agar terlihat tebal 3D seperti balok
        int steps = 3;
        for (int s = steps; s >= 1; s--)
        {
            float factor = (float)s / steps;
            Vector2 offset = new Vector2(0f, -extrusionDepth * factor);
            CreateTextLayer("TopExtrude_" + s, topText, topFontSize, new Vector2(0f, topY) + offset,
                outlineAndShadowColor, outlineAndShadowColor, true);
            CreateTextLayer("BottomExtrude_" + s, bottomText, bottomFontSize, new Vector2(0f, bottomY) + offset,
                outlineAndShadowColor, outlineAndShadowColor, true);
        }

        // Teks utama berwarna gradasi api
        CreateTextLayer("TopText", topText, topFontSize, new Vector2(0f, topY),
            topRowTopColor, topRowBottomColor, false);
        CreateTextLayer("BottomText", bottomText, bottomFontSize, new Vector2(0f, bottomY),
            bottomRowTopColor, bottomRowBottomColor, false);
    }

    private void CreateTextLayer(string objName, string content, float size, Vector2 pos, Color topCol, Color botCol, bool isShadow)
    {
        GameObject textObj = new GameObject(objName, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(transform, false);

        RectTransform rt = textObj.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(1400f, size * 1.8f);
        rt.anchoredPosition = pos;

        TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
        tmp.text = content;
        if (customFont != null) tmp.font = customFont;
        tmp.fontSize = size;
        tmp.fontStyle = FontStyles.Bold;
        tmp.characterSpacing = characterSpacing;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        if (tmp.fontSharedMaterial != null)
        {
            Material matInstance = new Material(tmp.fontSharedMaterial);
            matInstance.hideFlags = HideFlags.DontSave;
            matInstance.EnableKeyword("OUTLINE_ON");
            tmp.fontMaterial = matInstance;
            tmp.outlineColor = outlineAndShadowColor;
            tmp.outlineWidth = outlineThickness;
        }

        if (isShadow)
        {
            tmp.color = outlineAndShadowColor;
        }
        else
        {
            tmp.color = Color.white;
            tmp.enableVertexGradient = true;
            tmp.colorGradient = new VertexGradient(topCol, topCol, botCol, botCol);
        }
    }
}

public class ProceduralLogoArt : MaskableGraphic
{
    public float flameHeight = 115f;
    public Color rockDark = new Color(0.14f, 0.08f, 0.06f, 1f);
    public Color rockBody = new Color(0.28f, 0.17f, 0.12f, 1f);
    public Color rockRim = new Color(1f, 0.45f, 0.08f, 0.75f);
    public float emberRate = 24f;

    private float emberTimer = 0f;

    private struct Ember
    {
        public Vector2 pos;
        public Vector2 vel;
        public float life;
        public float maxLife;
        public float size;
    }

    private readonly List<Ember> embers = new List<Ember>();

    public void UpdateVisuals(float dt)
    {
        Rect rect = GetPixelAdjustedRect();
        if (emberRate > 0f)
        {
            emberTimer += dt * emberRate;
            while (emberTimer >= 1f)
            {
                emberTimer -= 1f;
                float x = Random.Range(rect.xMin + 60f, rect.xMax - 60f);
                float y = Random.Range(rect.yMin + 30f, rect.center.y + 40f);
                embers.Add(new Ember
                {
                    pos = new Vector2(x, y),
                    vel = new Vector2(Random.Range(-18f, 18f), Random.Range(35f, 75f)),
                    life = 0f,
                    maxLife = Random.Range(0.55f, 1.15f),
                    size = Random.Range(3f, 6.5f)
                });
            }
        }

        for (int i = embers.Count - 1; i >= 0; i--)
        {
            Ember e = embers[i];
            e.life += dt;
            if (e.life >= e.maxLife)
            {
                embers.RemoveAt(i);
                continue;
            }
            e.pos += e.vel * dt;
            e.vel.x += Mathf.Sin(Time.unscaledTime * 9f + i) * 20f * dt;
            embers[i] = e;
        }

        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = GetPixelAdjustedRect();
        Vector2 center = rect.center;
        float halfW = rect.width * 0.5f;
        float halfH = rect.height * 0.5f;
        float tNow = Application.isPlaying ? Time.unscaledTime : 1.2f;

        // 1. Kobaran api menyala di bagian atas/belakang logo
        int flameCount = 15;
        Color flameBase = new Color(0.95f, 0.2f, 0.02f, 0.92f);
        Color flameMid = new Color(1f, 0.58f, 0.05f, 0.95f);
        Color flameTip = new Color(1f, 0.95f, 0.45f, 0.85f);

        for (int i = 0; i < flameCount; i++)
        {
            float norm = (float)i / (flameCount - 1); // 0..1 dari kiri ke kanan
            float arch = 1f - Mathf.Pow((norm - 0.5f) * 2f, 2f); // Lebih tinggi di tengah
            float x = center.x + Mathf.Lerp(-halfW * 0.72f, halfW * 0.72f, norm);
            float y = center.y + halfH * 0.12f + arch * 22f;

            float wave = Mathf.Sin(tNow * 7f + i * 1.7f) * 0.18f + Mathf.Cos(tNow * 11f - i * 2.3f) * 0.1f;
            float h = flameHeight * (0.55f + arch * 0.55f) * (1f + wave);
            float w = (rect.width / flameCount) * (1.55f + arch * 0.45f);
            float sway = Mathf.Sin(tNow * 6f + i * 1.3f) * 18f;

            AddFlameTongue(vh, new Vector2(x, y), w, h, sway, flameBase, flameMid, flameTip);
        }

        // 2. Bingkai bebatuan bawah tanah bergerigi (craggy rock crest)
        Vector2 rockCenter = new Vector2(center.x, center.y - halfH * 0.35f);
        Vector2[] outerRockPts = new Vector2[]
        {
            new Vector2(center.x - halfW * 0.88f, center.y - halfH * 0.18f),
            new Vector2(center.x - halfW * 0.65f, center.y + halfH * 0.06f),
            new Vector2(center.x - halfW * 0.35f, center.y - halfH * 0.05f),
            new Vector2(center.x,                  center.y + halfH * 0.08f),
            new Vector2(center.x + halfW * 0.35f, center.y - halfH * 0.05f),
            new Vector2(center.x + halfW * 0.65f, center.y + halfH * 0.06f),
            new Vector2(center.x + halfW * 0.88f, center.y - halfH * 0.18f),
            new Vector2(center.x + halfW * 0.74f, center.y - halfH * 0.78f),
            new Vector2(center.x + halfW * 0.36f, center.y - halfH * 0.94f),
            new Vector2(center.x,                  center.y - halfH * 0.86f),
            new Vector2(center.x - halfW * 0.36f, center.y - halfH * 0.94f),
            new Vector2(center.x - halfW * 0.74f, center.y - halfH * 0.78f)
        };

        // Lapisan batu terluar (outline gelap)
        AddRockPolygon(vh, outerRockPts, rockCenter, 1.0f, rockDark, rockDark);
        // Lapisan badan batu di dalam
        AddRockPolygon(vh, outerRockPts, rockCenter, 0.88f, rockBody, rockDark);
        // Pantulan cahaya api oranye di tepi atas batu
        AddRockRimHighlight(vh, outerRockPts, 7, 14f, rockRim);

        // 3. Percikan bara api (embers)
        UIVertex vert = UIVertex.simpleVert;
        for (int i = 0; i < embers.Count; i++)
        {
            Ember e = embers[i];
            float norm = e.life / e.maxLife;
            float s = e.size * (1f - norm * 0.5f);

            Color c = Color.Lerp(flameTip, flameMid, norm);
            c.a = 1f - norm;
            vert.color = c;

            int baseIdx = vh.currentVertCount;
            vert.position = e.pos + new Vector2(0f, s);
            vh.AddVert(vert);
            vert.position = e.pos + new Vector2(s, 0f);
            vh.AddVert(vert);
            vert.position = e.pos + new Vector2(0f, -s);
            vh.AddVert(vert);
            vert.position = e.pos + new Vector2(-s, 0f);
            vh.AddVert(vert);

            vh.AddTriangle(baseIdx, baseIdx + 1, baseIdx + 2);
            vh.AddTriangle(baseIdx, baseIdx + 2, baseIdx + 3);
        }
    }

    private void AddFlameTongue(VertexHelper vh, Vector2 basePos, float width, float height, float sway, Color baseCol, Color midCol, Color tipCol)
    {
        int steps = 7;
        int baseIdx = vh.currentVertCount;
        UIVertex vert = UIVertex.simpleVert;

        for (int i = 0; i < steps; i++)
        {
            float t = (float)i / steps;
            float profile = Mathf.Sin(Mathf.Clamp01(t * 0.82f + 0.18f) * Mathf.PI) * (1f - t * 0.5f);
            float w = width * profile;
            float cx = basePos.x + sway * (t * t);
            float cy = basePos.y + height * t;

            Color c = t < 0.5f ? Color.Lerp(baseCol, midCol, t * 2f) : Color.Lerp(midCol, tipCol, (t - 0.5f) * 2f);
            vert.color = c;

            vert.position = new Vector2(cx - w * 0.5f, cy);
            vh.AddVert(vert);

            vert.position = new Vector2(cx + w * 0.5f, cy);
            vh.AddVert(vert);

            if (i < steps - 1)
            {
                int r0 = baseIdx + i * 2;
                int r1 = baseIdx + (i + 1) * 2;
                vh.AddTriangle(r0, r1, r0 + 1);
                vh.AddTriangle(r1, r1 + 1, r0 + 1);
            }
        }

        vert.color = tipCol;
        vert.position = new Vector2(basePos.x + sway, basePos.y + height);
        vh.AddVert(vert);

        int lastRow = baseIdx + (steps - 1) * 2;
        int apex = baseIdx + steps * 2;
        vh.AddTriangle(lastRow, apex, lastRow + 1);
    }

    private void AddRockPolygon(VertexHelper vh, Vector2[] pts, Vector2 center, float scale, Color centerCol, Color edgeCol)
    {
        int baseIdx = vh.currentVertCount;
        UIVertex vert = UIVertex.simpleVert;

        vert.color = centerCol;
        vert.position = center;
        vh.AddVert(vert);

        vert.color = edgeCol;
        for (int i = 0; i < pts.Length; i++)
        {
            vert.position = Vector2.Lerp(center, pts[i], scale);
            vh.AddVert(vert);
        }

        for (int i = 0; i < pts.Length; i++)
        {
            int cur = baseIdx + 1 + i;
            int next = baseIdx + 1 + ((i + 1) % pts.Length);
            vh.AddTriangle(baseIdx, next, cur);
        }
    }

    private void AddRockRimHighlight(VertexHelper vh, Vector2[] pts, int topEdgeCount, float rimThickness, Color rimCol)
    {
        int baseIdx = vh.currentVertCount;
        UIVertex vert = UIVertex.simpleVert;

        for (int i = 0; i < topEdgeCount; i++)
        {
            vert.color = rimCol;
            vert.position = pts[i] + Vector2.down * 4f;
            vh.AddVert(vert);

            Color fade = rimCol;
            fade.a = 0f;
            vert.color = fade;
            vert.position = pts[i] + Vector2.down * (4f + rimThickness);
            vh.AddVert(vert);

            if (i < topEdgeCount - 1)
            {
                int r0 = baseIdx + i * 2;
                int r1 = baseIdx + (i + 1) * 2;
                vh.AddTriangle(r0, r0 + 1, r1);
                vh.AddTriangle(r1, r0 + 1, r1 + 1);
            }
        }
    }
}