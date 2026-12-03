using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class ProceduralPanelGraphic : MaskableGraphic
{
    public Color bgColor = new Color(0.11f, 0.07f, 0.05f, 0.94f);
    public Color borderColor = new Color(1f, 0.48f, 0.08f, 0.9f);
    public Color glowColor = new Color(1f, 0.25f, 0.02f, 0.18f);
    public float radius = 22f;
    public float borderWidth = 4f;
    public bool drawDivider = true;
    public float dividerTopOffset = 85f;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = GetPixelAdjustedRect();
        float maxR = Mathf.Min(rect.width, rect.height) * 0.5f;
        float r = Mathf.Clamp(radius, 0f, maxR);

        int cornerSteps = 8;
        int totalPts = cornerSteps * 4;
        Vector2[] pts = new Vector2[totalPts];
        Vector2[] normals = new Vector2[totalPts];

        Vector2[] centers = new Vector2[]
        {
            new Vector2(rect.xMax - r, rect.yMax - r), // Kanan atas
            new Vector2(rect.xMax - r, rect.yMin + r), // Kanan bawah
            new Vector2(rect.xMin + r, rect.yMin + r), // Kiri bawah
            new Vector2(rect.xMin + r, rect.yMax - r)  // Kiri atas
        };

        float[] startAngles = new float[] { 90f, 0f, -90f, 180f };

        int idx = 0;
        for (int c = 0; c < 4; c++)
        {
            for (int s = 0; s < cornerSteps; s++)
            {
                float t = (float)s / (cornerSteps - 1);
                float rad = (startAngles[c] - t * 90f) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                pts[idx] = centers[c] + dir * r;
                normals[idx] = dir;
                idx++;
            }
        }

        UIVertex vert = UIVertex.simpleVert;

        // 1. Isi latar belakang gelap
        int fillStart = vh.currentVertCount;
        vert.color = bgColor;
        vert.position = rect.center;
        vh.AddVert(vert);

        for (int i = 0; i < totalPts; i++)
        {
            vert.position = pts[i];
            vh.AddVert(vert);
        }

        for (int i = 0; i < totalPts; i++)
        {
            int cur = fillStart + 1 + i;
            int next = fillStart + 1 + ((i + 1) % totalPts);
            vh.AddTriangle(fillStart, cur, next);
        }

        // 2. Pendar api tipis di bagian tepi dalam
        AddLoopStrip(vh, pts, normals, 0f, -borderWidth * 4.5f, glowColor, new Color(glowColor.r, glowColor.g, glowColor.b, 0f));

        // 3. Garis bingkai oranye bara
        AddLoopStrip(vh, pts, normals, 0f, -borderWidth, borderColor, borderColor);

        // 4. Garis pemisah di bawah judul panel
        if (drawDivider && rect.height > dividerTopOffset + 20f)
        {
            float y = rect.yMax - dividerTopOffset;
            float padX = 32f;
            float xLeft = rect.xMin + padX;
            float xRight = rect.xMax - padX;
            float xMid = rect.center.x;
            float halfH = 1.5f;

            Color edgeCol = new Color(borderColor.r, borderColor.g, borderColor.b, 0f);
            int divBase = vh.currentVertCount;

            vert.color = edgeCol;
            vert.position = new Vector2(xLeft, y + halfH); vh.AddVert(vert);
            vert.position = new Vector2(xLeft, y - halfH); vh.AddVert(vert);

            vert.color = borderColor;
            vert.position = new Vector2(xMid, y + halfH); vh.AddVert(vert);
            vert.position = new Vector2(xMid, y - halfH); vh.AddVert(vert);

            vert.color = edgeCol;
            vert.position = new Vector2(xRight, y + halfH); vh.AddVert(vert);
            vert.position = new Vector2(xRight, y - halfH); vh.AddVert(vert);

            vh.AddTriangle(divBase, divBase + 2, divBase + 1);
            vh.AddTriangle(divBase + 2, divBase + 3, divBase + 1);
            vh.AddTriangle(divBase + 2, divBase + 4, divBase + 3);
            vh.AddTriangle(divBase + 4, divBase + 5, divBase + 3);
        }
    }

    private void AddLoopStrip(VertexHelper vh, Vector2[] pts, Vector2[] normals, float outerOffset, float innerOffset, Color outerCol, Color innerCol)
    {
        int totalPts = pts.Length;
        int baseIdx = vh.currentVertCount;
        UIVertex vert = UIVertex.simpleVert;

        for (int i = 0; i < totalPts; i++)
        {
            vert.color = outerCol;
            vert.position = pts[i] + normals[i] * outerOffset;
            vh.AddVert(vert);

            vert.color = innerCol;
            vert.position = pts[i] + normals[i] * innerOffset;
            vh.AddVert(vert);
        }

        for (int i = 0; i < totalPts; i++)
        {
            int next = (i + 1) % totalPts;
            int o0 = baseIdx + i * 2;
            int i0 = o0 + 1;
            int o1 = baseIdx + next * 2;
            int i1 = o1 + 1;

            vh.AddTriangle(o0, o1, i0);
            vh.AddTriangle(o1, i1, i0);
        }
    }
}
