using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public partial class CanvasUIManager
{
    static Sprite CreateBadgeSprite(BadgeType type, Color color)
    {
        int res = 32;
        string key = "Badge_" + type.ToString() + "_" + ColorUtility.ToHtmlStringRGB(color) + "_" + res;
        if (_badgeSpriteCache.TryGetValue(key, out var spr)) return spr;

        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[res * res];

        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.clear;

        float cx = res / 2f;
        float cy = res / 2f;

        switch (type)
        {
            case BadgeType.Star:
                DrawStarBadge(tex, pixels, cx, cy, res, color);
                break;
            case BadgeType.Plus:
                DrawPlusBadge(tex, pixels, cx, cy, res, color);
                break;
            case BadgeType.Circle:
                DrawCircleBadge(tex, pixels, cx, cy, res, color);
                break;
            case BadgeType.BossStar:
                DrawBossStarBadge(tex, pixels, cx, cy, res, color);
                break;
            case BadgeType.X:
                DrawXBadge(tex, pixels, cx, cy, res, color);
                break;
            case BadgeType.Shield:
                DrawShieldBadge(tex, pixels, cx, cy, res, color);
                break;
            case BadgeType.StairGate:
                DrawStairGateBadge(tex, pixels, cx, cy, res, color);
                break;
        }

        tex.SetPixels(pixels);
        tex.Apply();

        spr = Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f));
        _badgeSpriteCache[key] = spr;
        return spr;
    }

    static void DrawStarBadge(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        float outerR = res * 0.4f;
        float innerR = res * 0.15f;
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float angle = Mathf.Atan2(dy, dx);
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float starR = innerR + (outerR - innerR) * (1f + Mathf.Cos(angle * 5f)) / 2f;
                if (dist < starR)
                {
                    float alpha = Mathf.SmoothStep(0, 1, 1 - dist / outerR);
                    pixels[y * res + x] = new Color(color.r, color.g, color.b, alpha);
                }
            }
        }
    }

    static void DrawPlusBadge(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        float crossW = res * 0.15f;
        float crossH = res * 0.4f;
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = Mathf.Abs(x - cx);
                float dy = Mathf.Abs(y - cy);
                bool inHorizontal = dx < crossH && dy < crossW;
                bool inVertical = dx < crossW && dy < crossH;
                if (inHorizontal || inVertical)
                {
                    float dist = Mathf.Max(dx, dy);
                    float alpha = Mathf.SmoothStep(0, 1, 1 - dist / crossH);
                    pixels[y * res + x] = new Color(color.r, color.g, color.b, alpha);
                }
            }
        }
    }

    static void DrawCircleBadge(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        float outerR = res * 0.4f;
        float innerR = res * 0.18f;
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                if (dist > innerR && dist < outerR)
                {
                    float ringWidth = outerR - innerR;
                    float ringPos = (dist - innerR) / ringWidth;
                    float alpha = Mathf.SmoothStep(0, 1, ringPos) * Mathf.SmoothStep(0, 1, 1 - ringPos);
                    pixels[y * res + x] = new Color(color.r, color.g, color.b, alpha);
                }
            }
        }
    }

    static void DrawBossStarBadge(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        float outerR = res * 0.4f;
        float innerR = res * 0.12f;
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float angle = Mathf.Atan2(dy, dx);
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float starR = innerR + (outerR - innerR) * (1f + Mathf.Cos(angle * 5f)) / 2f;
                if (dist < starR)
                {
                    float alpha = Mathf.SmoothStep(0, 1, 1 - dist / outerR);
                    float brightness = Mathf.SmoothStep(0.7f, 1f, 1 - dist / outerR);
                    pixels[y * res + x] = new Color(
                        Mathf.Min(1, color.r * brightness + 0.2f),
                        Mathf.Min(1, color.g * brightness + 0.2f),
                        Mathf.Min(1, color.b * brightness + 0.2f),
                        alpha
                    );
                }
            }
        }
    }

    static void DrawXBadge(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        float lineW = res * 0.12f;
        float lineL = res * 0.35f;
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float dist1 = Mathf.Abs(dx - dy);
                float dist2 = Mathf.Abs(dx + dy);
                float maxDist = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                bool inDiagonal1 = dist1 < lineW && maxDist < lineL;
                bool inDiagonal2 = dist2 < lineW && maxDist < lineL;
                if (inDiagonal1 || inDiagonal2)
                {
                    float alpha = Mathf.SmoothStep(0, 1, 1 - maxDist / lineL);
                    pixels[y * res + x] = new Color(color.r, color.g, color.b, alpha);
                }
            }
        }
    }

    static void DrawShieldBadge(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        float shieldW = res * 0.3f;
        float shieldH = res * 0.35f;
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = Mathf.Abs(x - cx);
                float dy = y - cy;
                float shape = dx / shieldW + dy / shieldH;
                if (shape < 1f)
                {
                    float edge = 1f;
                    bool isBorder = dx > shieldW - edge || dy > shieldH - edge;
                    float alpha = isBorder ? 0.9f : 0.6f;
                    float brightness = isBorder ? 1f : 0.8f;
                    pixels[y * res + x] = new Color(
                        Mathf.Min(1, color.r * brightness),
                        Mathf.Min(1, color.g * brightness),
                        Mathf.Min(1, color.b * brightness),
                        alpha
                    );
                }
            }
        }
    }

    static void DrawStairGateBadge(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        float gateW = res * 0.28f;
        float gateH = res * 0.38f;
        float pillarW = res * 0.06f;
        float topBarH = res * 0.06f;
        float topBarW = gateW * 2f;
        float topY = cy + gateH * 0.5f;
        
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = Mathf.Abs(x - cx);
                float dy = y - cy;
                
                bool inLeftPillar = dx < pillarW && dy > -gateH * 0.5f && dy < gateH * 0.5f;
                bool inRightPillar = dx > gateW - pillarW && dx < gateW && dy > -gateH * 0.5f && dy < gateH * 0.5f;
                bool inTopBar = Mathf.Abs(x - cx) < topBarW * 0.5f && Mathf.Abs(y - topY) < topBarH * 0.5f;
                bool inGate = (inLeftPillar || inRightPillar || inTopBar);
                
                if (inGate)
                {
                    float edgeDist = Mathf.Min(dx, Mathf.Abs(gateW - dx));
                    float alpha = Mathf.SmoothStep(0, 1, 1f - edgeDist / (pillarW * 2f));
                    float brightness = 0.9f + 0.1f * Mathf.Sin(dx * 0.8f + dy * 0.8f);
                    pixels[y * res + x] = new Color(
                        Mathf.Min(1, color.r * brightness),
                        Mathf.Min(1, color.g * brightness),
                        Mathf.Min(1, color.b * brightness),
                        Mathf.Clamp01(alpha)
                    );
                }
            }
        }
    }

    enum MapElementType { Stairs, Event, Fragment, Shop }
    static Dictionary<string, MapElementType> _mapGlyphToType = new Dictionary<string, MapElementType>
    {
        { "⇧", MapElementType.Stairs },
        { "事", MapElementType.Event },
        { "◆", MapElementType.Fragment },
        { "商", MapElementType.Shop },
    };
    static Dictionary<MapElementType, Color> _mapElementTypeColors = new Dictionary<MapElementType, Color>
    {
        { MapElementType.Stairs, new Color(1f, 0.85f, 0.45f) },
        { MapElementType.Event, new Color(1f, 0.85f, 0.35f) },
        { MapElementType.Fragment, new Color(0.5f, 0.8f, 1f) },
        { MapElementType.Shop, new Color(0.95f, 0.85f, 1f) },
    };

    static Sprite CreateMapElementSprite(MapElementType type, Color color)
    {
        int res = 64;
        string key = "MapElement_" + type.ToString() + "_" + ColorUtility.ToHtmlStringRGB(color) + "_" + res;
        if (_mapElementSpriteCache.TryGetValue(key, out var spr)) return spr;

        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[res * res];

        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.clear;

        float cx = res / 2f;
        float cy = res / 2f;

        switch (type)
        {
            case MapElementType.Stairs:
                DrawStairsIcon(tex, pixels, cx, cy, res, color);
                break;
            case MapElementType.Event:
                DrawEventIcon(tex, pixels, cx, cy, res, color);
                break;
            case MapElementType.Fragment:
                DrawFragmentIcon(tex, pixels, cx, cy, res, color);
                break;
            case MapElementType.Shop:
                DrawShopIcon(tex, pixels, cx, cy, res, color);
                break;
        }

        tex.SetPixels(pixels);
        tex.Apply();

        spr = Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f));
        _mapElementSpriteCache[key] = spr;
        return spr;
    }

    static void DrawStairsIcon(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        float w = res * 0.35f;
        float h = res * 0.12f;
        float gap = res * 0.04f;

        for (int step = 0; step < 3; step++)
        {
            float stepY = cy - step * (h + gap);
            float stepW = w * (1 + step * 0.2f);

            for (int x = 0; x < res; x++)
            {
                for (int y = 0; y < res; y++)
                {
                    float dx = Mathf.Abs(x - cx);
                    float dy = Mathf.Abs(y - stepY);

                    if (dx < stepW && dy < h)
                    {
                        float edge = 2f;
                        bool isBorder = dx > stepW - edge || dy > h - edge || dy < edge;
                        float alpha = isBorder ? 1f : 0.7f;
                        float brightness = isBorder ? 1f : 0.8f;

                        pixels[y * res + x] = new Color(
                            Mathf.Min(1, color.r * brightness),
                            Mathf.Min(1, color.g * brightness),
                            Mathf.Min(1, color.b * brightness),
                            alpha
                        );
                    }
                }
            }
        }

        float arrowW = res * 0.1f;
        float arrowH = res * 0.15f;
        float arrowY = cy - 3 * (h + gap) - arrowH * 0.3f;

        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = arrowY - y;

                if (dy > 0 && Mathf.Abs(dx) < arrowW * (1 - dy / arrowH))
                {
                    pixels[y * res + x] = new Color(color.r, color.g, color.b, 1f);
                }
            }
        }
    }

    static void DrawEventIcon(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        float outerR = res * 0.35f;
        float innerR = res * 0.15f;

        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                if (dist > innerR && dist < outerR)
                {
                    float ringWidth = outerR - innerR;
                    float ringPos = (dist - innerR) / ringWidth;
                    float alpha = Mathf.SmoothStep(0, 1, ringPos) * Mathf.SmoothStep(0, 1, 1 - ringPos);
                    alpha *= 0.9f;

                    float brightness = Mathf.SmoothStep(0.7f, 1f, 1 - ringPos);
                    pixels[y * res + x] = new Color(
                        Mathf.Min(1, color.r * brightness),
                        Mathf.Min(1, color.g * brightness),
                        Mathf.Min(1, color.b * brightness),
                        alpha
                    );
                }
            }
        }

        float starOuterR = res * 0.22f;
        float starInnerR = res * 0.08f;
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;

                float angle = Mathf.Atan2(dy, dx);
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                float starR = starInnerR + (starOuterR - starInnerR) * (1f + Mathf.Cos(angle * 5f)) / 2f;

                if (dist < starR)
                {
                    float alpha = Mathf.SmoothStep(0, 1, 1 - dist / starOuterR);
                    pixels[y * res + x] = new Color(color.r, color.g, color.b, alpha);
                }
            }
        }
    }

    static void DrawFragmentIcon(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        float outerR = res * 0.35f;
        float innerR = res * 0.12f;

        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float angle = Mathf.Atan2(dy, dx);
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                float hexRadius = outerR * (0.9f + 0.1f * Mathf.Cos(angle * 6f));

                if (dist <= hexRadius)
                {
                    float alpha = 0f;
                    float r = color.r, g = color.g, b = color.b;

                    float ringPos = dist / hexRadius;
                    if (ringPos > 0.75f)
                    {
                        alpha = Mathf.SmoothStep(0, 1, (ringPos - 0.75f) / 0.25f);
                        float brightness = 1f + (1f - ringPos) * 2f;
                        r = Mathf.Min(1, color.r * brightness);
                        g = Mathf.Min(1, color.g * brightness);
                        b = Mathf.Min(1, color.b * brightness);
                    }
                    else if (ringPos > 0.35f)
                    {
                        float midAlpha = Mathf.SmoothStep(0.3f, 0.6f, 1f - ringPos);
                        alpha = midAlpha;
                        float brightness = 0.7f + (1f - ringPos) * 0.3f;
                        r = Mathf.Min(1, color.r * brightness);
                        g = Mathf.Min(1, color.g * brightness);
                        b = Mathf.Min(1, color.b * brightness);
                    }

                    if (alpha > 0)
                    {
                        pixels[y * res + x] = new Color(r, g, b, alpha);
                    }
                }
            }
        }

        float innerHexR = res * 0.2f;
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float angle = Mathf.Atan2(dy, dx);
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                float hexR = innerHexR * (0.95f + 0.05f * Mathf.Cos(angle * 6f));

                if (dist < hexR && dist > innerHexR * 0.4f)
                {
                    float radialPos = dist / hexR;
                    float edgeAlpha = Mathf.SmoothStep(0, 0.5f, 1f - radialPos);
                    float centerAlpha = Mathf.SmoothStep(0, 0.4f, radialPos - 0.4f);
                    float alpha = Mathf.Max(edgeAlpha, centerAlpha);

                    float brightness = 0.8f + Mathf.Sin(angle * 3f + Mathf.PI) * 0.2f;
                    pixels[y * res + x] = new Color(
                        Mathf.Min(1, color.r * brightness + 0.3f),
                        Mathf.Min(1, color.g * brightness + 0.3f),
                        Mathf.Min(1, color.b * brightness + 0.3f),
                        alpha * 0.7f
                    );
                }
            }
        }

        float coreSize = res * 0.06f;
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                if (dist < coreSize)
                {
                    float alpha = Mathf.SmoothStep(0, 1, 1f - dist / coreSize);
                    pixels[y * res + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
        }

        float lineWidth = res * 0.03f;
        for (int i = 0; i < 3; i++)
        {
            float lineAngle = (Mathf.PI / 3f) * i;
            for (int x = 0; x < res; x++)
            {
                for (int y = 0; y < res; y++)
                {
                    float dx = x - cx;
                    float dy = y - cy;

                    float rotatedX = dx * Mathf.Cos(lineAngle) + dy * Mathf.Sin(lineAngle);
                    float rotatedY = -dx * Mathf.Sin(lineAngle) + dy * Mathf.Cos(lineAngle);

                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist < innerHexR * 0.85f && Mathf.Abs(rotatedX) < lineWidth)
                    {
                        float alpha = Mathf.SmoothStep(0, 0.4f, 1f - dist / (innerHexR * 0.85f));
                        pixels[y * res + x] = new Color(color.r, color.g, color.b, alpha * 0.6f);
                    }
                }
            }
        }
    }

    static void DrawShopIcon(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        float boxW = res * 0.35f;
        float boxH = res * 0.25f;

        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = Mathf.Abs(x - cx);
                float dy = Mathf.Abs(y - cy);

                if (dx < boxW && dy < boxH)
                {
                    float edge = 2f;
                    bool isBorder = dx > boxW - edge || dy > boxH - edge || dy < edge;
                    float alpha = isBorder ? 1f : 0.7f;
                    float brightness = isBorder ? 1f : 0.85f;

                    pixels[y * res + x] = new Color(
                        Mathf.Min(1, color.r * brightness),
                        Mathf.Min(1, color.g * brightness),
                        Mathf.Min(1, color.b * brightness),
                        alpha
                    );
                }
            }
        }

        float roofW = res * 0.42f;
        float roofH = res * 0.12f;
        float roofY = cy - boxH - roofH * 0.3f;

        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = roofY - y;

                if (dy > 0 && Mathf.Abs(dx) < roofW * (1 - dy / roofH))
                {
                    float edge = 2f;
                    float distToEdge = Mathf.Min(dy, roofW * (1 - dy / roofH) - Mathf.Abs(dx));
                    bool isBorder = distToEdge < edge;
                    float alpha = isBorder ? 1f : 0.8f;
                    float brightness = isBorder ? 1f : 0.9f;

                    pixels[y * res + x] = new Color(
                        Mathf.Min(1, color.r * brightness),
                        Mathf.Min(1, color.g * brightness),
                        Mathf.Min(1, color.b * brightness),
                        alpha
                    );
                }
            }
        }
    }

}