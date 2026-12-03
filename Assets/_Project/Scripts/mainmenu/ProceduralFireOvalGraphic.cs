using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ProceduralFireOvalGraphic : MaskableGraphic
{
    public Color outerColor = new Color(1f, 0.24f, 0.03f, 0.42f);
    public Color midColor = new Color(1f, 0.58f, 0.06f, 0.92f);
    public Color coreColor = new Color(1f, 0.96f, 0.72f, 1f);
    public float thickness = 4.2f;
    public float flickerAmplitude = 2.4f;
    public float emberRate = 20f;

    private float sweepFill = 0f;
    private float masterAlpha = 0f;
    private float emberTimer = 0f;
    private bool wasRendering = false;

    private struct Ember
    {
        public Vector2 pos;
        public Vector2 vel;
        public float life;
        public float maxLife;
        public float size;
    }

    private readonly List<Ember> embers = new List<Ember>();

    public void SetState(float sweep, float alpha)
    {
        sweepFill = Mathf.Clamp01(sweep);
        masterAlpha = Mathf.Clamp01(alpha);
    }

    public void ClearAll()
    {
        embers.Clear();
        sweepFill = 0f;
        masterAlpha = 0f;
        SetVerticesDirty();
        wasRendering = false;
    }

    public void UpdateFire(float dt, bool isHovered)
    {
        Rect rect = GetPixelAdjustedRect();
        float rx = rect.width * 0.5f;
        float ry = rect.height * 0.5f;
        Vector2 center = rect.center;
        float startAngle = Mathf.PI * 0.5f; // Mulai rapi dari puncak tengah atas

        if (isHovered && masterAlpha > 0.25f && sweepFill > 0.1f && emberRate > 0f)
        {
            emberTimer += dt * emberRate * sweepFill;
            while (emberTimer >= 1f)
            {
                emberTimer -= 1f;
                float sampleT = Random.value * sweepFill;
                float angle = startAngle - sampleT * Mathf.PI * 2f;
                Vector2 spawnPos = center + new Vector2(Mathf.Cos(angle) * rx, Mathf.Sin(angle) * ry);
                spawnPos += Random.insideUnitCircle * (thickness * 0.45f);

                embers.Add(new Ember
                {
                    pos = spawnPos,
                    vel = new Vector2(Random.Range(-10f, 10f), Random.Range(18f, 38f)),
                    life = 0f,
                    maxLife = Random.Range(0.25f, 0.48f),
                    size = Random.Range(1.8f, 3.4f)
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
            e.vel.x += Mathf.Sin(Time.unscaledTime * 10f + i) * 14f * dt;
            embers[i] = e;
        }

        bool shouldRender = masterAlpha > 0.005f || embers.Count > 0;
        if (shouldRender || wasRendering)
        {
            wasRendering = shouldRender;
            SetVerticesDirty();
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (masterAlpha <= 0.005f && embers.Count == 0) return;

        Rect rect = GetPixelAdjustedRect();

        if (masterAlpha > 0.005f && sweepFill > 0.02f)
        {
            int totalSegments = 88;
            int activeSegments = Mathf.Max(4, Mathf.RoundToInt(totalSegments * sweepFill));
            float tNow = Time.unscaledTime;

            AddFlameLayer(vh, rect, activeSegments, totalSegments, thickness * 2.15f, outerColor, outerColor, tNow, flickerAmplitude * 1.15f);
            AddFlameLayer(vh, rect, activeSegments, totalSegments, thickness * 1.05f, midColor, coreColor, tNow * 1.12f, flickerAmplitude * 0.75f);
            AddFlameLayer(vh, rect, activeSegments, totalSegments, thickness * 0.42f, coreColor, Color.white, tNow * 1.25f, flickerAmplitude * 0.35f);
        }

        DrawEmbers(vh);
    }

    private void AddFlameLayer(
        VertexHelper vh,
        Rect rect,
        int activeSegments,
        int totalSegments,
        float layerThickness,
        Color tailColor,
        Color tipColor,
        float time,
        float flickerAmp)
    {
        float rx = rect.width * 0.5f;
        float ry = rect.height * 0.5f;
        Vector2 center = rect.center;
        float startAngle = Mathf.PI * 0.5f;
        int baseVert = vh.currentVertCount;
        bool isClosedLoop = sweepFill >= 0.985f;

        UIVertex vert = UIVertex.simpleVert;

        for (int i = 0; i <= activeSegments; i++)
        {
            float t = (float)i / totalSegments;
            float along = activeSegments > 0 ? (float)i / activeSegments : 1f;
            float angle = startAngle - t * Mathf.PI * 2f;

            // Gelombang periodik kelipatan bulat agar titik sambung loop mulus tanpa patahan
            float wave = Mathf.Sin(t * Mathf.PI * 12f - time * 11f) * 0.6f
                       + Mathf.Cos(t * Mathf.PI * 8f + time * 8.5f) * 0.4f;

            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 pos = center + new Vector2(dir.x * rx, dir.y * ry);
            Vector2 normal = new Vector2(ry * dir.x, rx * dir.y).normalized;

            pos += normal * (wave * flickerAmp);

            // Runcing halus di kedua ujung saat masih menyapu, dan merata mulus saat lingkaran penuh
            float endTaper = isClosedLoop
                ? 1f
                : Mathf.SmoothStep(0f, 0.14f, along) * Mathf.SmoothStep(1f, 0.86f, along);

            float halfThick = (layerThickness * Mathf.Lerp(0.35f, 1.0f, endTaper)) * 0.5f;

            Color c = Color.Lerp(tailColor, tipColor, isClosedLoop ? 0.65f : along);
            c.a *= masterAlpha * (isClosedLoop ? 1f : endTaper);
            vert.color = c;

            vert.position = pos + normal * halfThick;
            vh.AddVert(vert);

            vert.position = pos - normal * halfThick;
            vh.AddVert(vert);

            if (i < activeSegments)
            {
                int idx = baseVert + i * 2;
                vh.AddTriangle(idx, idx + 2, idx + 1);
                vh.AddTriangle(idx + 2, idx + 3, idx + 1);
            }
        }
    }

    private void DrawEmbers(VertexHelper vh)
    {
        if (embers.Count == 0) return;
        UIVertex vert = UIVertex.simpleVert;

        for (int i = 0; i < embers.Count; i++)
        {
            Ember e = embers[i];
            float normalizedLife = e.life / e.maxLife;
            float currentSize = e.size * (1f - normalizedLife * 0.65f);

            Color c = Color.Lerp(coreColor, outerColor, normalizedLife);
            c.a = (1f - normalizedLife) * Mathf.Clamp01(masterAlpha + 0.25f);
            vert.color = c;

            int baseVert = vh.currentVertCount;
            vert.position = e.pos + new Vector2(0f, currentSize);
            vh.AddVert(vert);
            vert.position = e.pos + new Vector2(currentSize, 0f);
            vh.AddVert(vert);
            vert.position = e.pos + new Vector2(0f, -currentSize);
            vh.AddVert(vert);
            vert.position = e.pos + new Vector2(-currentSize, 0f);
            vh.AddVert(vert);

            vh.AddTriangle(baseVert, baseVert + 1, baseVert + 2);
            vh.AddTriangle(baseVert, baseVert + 2, baseVert + 3);
        }
    }
}
