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
    static Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>();
    static Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>();
    static Dictionary<string, Sprite> _decorSpriteCache = new Dictionary<string, Sprite>();
    static Dictionary<string, Sprite> _badgeSpriteCache = new Dictionary<string, Sprite>();
    static Dictionary<string, Sprite> _mapElementSpriteCache = new Dictionary<string, Sprite>();
    
    [ContextMenu("Clear All Sprite Caches")]
    public static void ClearAllSpriteCaches()
    {
        foreach (var sprite in _spriteCache.Values) if (sprite != null) Destroy(sprite.texture);
        _spriteCache.Clear();
        
        foreach (var tex in _texCache.Values) if (tex != null) Destroy(tex);
        _texCache.Clear();
        
        foreach (var sprite in _decorSpriteCache.Values) if (sprite != null) Destroy(sprite.texture);
        _decorSpriteCache.Clear();
        
        foreach (var sprite in _badgeSpriteCache.Values) if (sprite != null) Destroy(sprite.texture);
        _badgeSpriteCache.Clear();
        
        foreach (var sprite in _mapElementSpriteCache.Values) if (sprite != null) Destroy(sprite.texture);
        _mapElementSpriteCache.Clear();
    }
    
    static Sprite CreateDecorSprite(DecorationType type, Color color)
    {
        int res = 64;
        string key = type.ToString() + "_" + ColorUtility.ToHtmlStringRGB(color) + "_" + res;
        if (_decorSpriteCache.TryGetValue(key, out var spr)) return spr;
        
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[res * res];
        
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.clear;
        
        float cx = res / 2f;
        float cy = res / 2f;
        
        switch (type)
        {
            case DecorationType.BrokenMachine:
                DrawMachine(tex, pixels, cx, cy, res, color);
                break;
            case DecorationType.Growth:
                DrawPlant(tex, pixels, cx, cy, res, color);
                break;
            case DecorationType.Hologram:
                DrawHologram(tex, pixels, cx, cy, res, color);
                break;
            case DecorationType.Fungus:
                DrawGlow(tex, pixels, cx, cy, res, color);
                break;
            case DecorationType.Bioluminescence:
                DrawGlow(tex, pixels, cx, cy, res, color);
                break;
            case DecorationType.ToxicPuddle:
                DrawPuddle(tex, pixels, cx, cy, res, color);
                break;
            case DecorationType.Crystal:
                DrawCrystal(tex, pixels, cx, cy, res, color);
                break;
            case DecorationType.River:
                DrawRiver(tex, pixels, cx, cy, res, color);
                break;
            case DecorationType.Mountain:
                DrawMountain(tex, pixels, cx, cy, res, color);
                break;
        }
        
        tex.SetPixels(pixels);
        tex.Apply();
        
        spr = Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f));
        _decorSpriteCache[key] = spr;
        return spr;
    }
    
    static void DrawMountain(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        float snowLine = cy - res * 0.15f;
        
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                
                float slope1 = 1.5f;
                float slope2 = 2.5f;
                float peakWidth = res * 0.08f;
                
                bool inMountain = false;
                float height = 0;
                
                if (Mathf.Abs(dx) < peakWidth)
                {
                    height = res * 0.45f * (1 - Mathf.Abs(dx) / peakWidth);
                    inMountain = dy < -height;
                }
                else if (Mathf.Abs(dx) < res * 0.3f)
                {
                    height = res * 0.35f * (1 - (Mathf.Abs(dx) - peakWidth) / (res * 0.3f - peakWidth));
                    inMountain = dy < -height;
                }
                else if (Mathf.Abs(dx) < res * 0.45f)
                {
                    height = res * 0.2f * (1 - (Mathf.Abs(dx) - res * 0.3f) / (res * 0.45f - res * 0.3f));
                    inMountain = dy < -height;
                }
                
                if (inMountain)
                {
                    float distFromBase = -dy / (res * 0.45f);
                    float alpha = Mathf.SmoothStep(0.2f, 1f, distFromBase);
                    
                    if (y < snowLine)
                    {
                        float snowMix = Mathf.SmoothStep(0, 1, (snowLine - y) / (res * 0.15f));
                        pixels[y * res + x] = new Color(
                            color.r * (1 - snowMix) + 0.95f * snowMix,
                            color.g * (1 - snowMix) + 0.95f * snowMix,
                            color.b * (1 - snowMix) + 1f * snowMix,
                            alpha
                        );
                    }
                    else
                    {
                        pixels[y * res + x] = new Color(color.r, color.g, color.b, alpha);
                    }
                }
            }
        }
    }
    
    static void DrawRiver(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        float riverWidth = res * 0.12f;
        
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                
                float curve = Mathf.Sin(dx * 0.15f) * res * 0.08f;
                float distance = Mathf.Abs(dy - curve);
                
                if (distance < riverWidth)
                {
                    float alpha = Mathf.SmoothStep(0, 1, 1 - distance / riverWidth);
                    
                    float wavePattern = Mathf.Sin(dx * 0.2f + dy * 0.3f) * 0.1f + 0.9f;
                    pixels[y * res + x] = new Color(
                        color.r * wavePattern,
                        color.g * wavePattern,
                        color.b * wavePattern,
                        alpha
                    );
                }
                else if (distance < riverWidth + res * 0.05f)
                {
                    float bankAlpha = Mathf.SmoothStep(0, 0.3f, 1 - (distance - riverWidth) / (res * 0.05f));
                    pixels[y * res + x] = new Color(0.3f, 0.25f, 0.2f, bankAlpha);
                }
            }
        }
    }
    
    static void DrawCrystal(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                
                bool inCrystal = false;
                float shapeValue = 0;
                
                float dist1 = Mathf.Abs(dx) + Mathf.Abs(dy);
                float dist2 = Mathf.Abs(dx) - Mathf.Abs(dy);
                
                if (dist1 < res * 0.35f && dy < 0)
                {
                    shapeValue = 1 - dist1 / (res * 0.35f);
                    inCrystal = true;
                }
                else if (dist1 < res * 0.25f && dy > 0)
                {
                    shapeValue = 0.7f * (1 - dist1 / (res * 0.25f));
                    inCrystal = true;
                }
                
                if (inCrystal)
                {
                    float highlight = Mathf.Max(0, 1 - Mathf.Abs(dx) / (res * 0.1f));
                    float alpha = Mathf.SmoothStep(0.3f, 1f, shapeValue);
                    
                    pixels[y * res + x] = new Color(
                        Mathf.Min(1, color.r + highlight * 0.5f),
                        Mathf.Min(1, color.g + highlight * 0.5f),
                        Mathf.Min(1, color.b + highlight * 0.5f),
                        alpha
                    );
                }
            }
        }
    }
    
    static void DrawMachine(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        float size = res * 0.35f;
        float border = res * 0.03f;
        
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = Mathf.Abs(x - cx);
                float dy = Mathf.Abs(y - cy);
                
                bool inOuter = dx < size && dy < size;
                bool inInner = dx < size - border * 2 && dy < size - border * 2;
                
                if (inOuter && !inInner)
                {
                    float alpha = 0.9f;
                    pixels[y * res + x] = new Color(color.r, color.g, color.b, alpha);
                }
                
                float centerSize = size * 0.25f;
                if (dx < centerSize && dy < centerSize)
                {
                    float alpha = 0.4f;
                    pixels[y * res + x] = new Color(color.r * 0.5f, color.g * 0.5f, color.b * 0.5f, alpha);
                }
                
                float lightPos = (x - cx) / size;
                float highlight = Mathf.SmoothStep(0, 0.3f, lightPos);
                if (inOuter && !inInner && x > cx)
                {
                    pixels[y * res + x] = new Color(
                        Mathf.Min(1, color.r + highlight),
                        Mathf.Min(1, color.g + highlight),
                        Mathf.Min(1, color.b + highlight),
                        0.9f
                    );
                }
            }
        }
    }
    
    static void DrawPlant(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                
                for (int branch = 0; branch < 3; branch++)
                {
                    float angle = (branch - 1) * 0.8f;
                    float length = res * 0.25f;
                    float width = res * 0.06f;
                    
                    float perpX = Mathf.Cos(angle);
                    float perpY = Mathf.Sin(angle);
                    
                    float proj = dx * perpX + dy * perpY;
                    float along = dx * Mathf.Sin(angle) - dy * Mathf.Cos(angle);
                    
                    if (Mathf.Abs(proj) < width && along > -res * 0.05f && along < length)
                    {
                        float alpha = Mathf.SmoothStep(0, 1, along / length);
                        pixels[y * res + x] = new Color(color.r, color.g, color.b, alpha);
                    }
                }
                
                float stemWidth = res * 0.04f;
                if (Mathf.Abs(dx) < stemWidth && dy < res * 0.1f)
                {
                    float alpha = Mathf.SmoothStep(0, 0.6f, 1 - Mathf.Abs(dy) / (res * 0.1f));
                    pixels[y * res + x] = new Color(color.r * 0.7f, color.g * 0.6f, color.b * 0.4f, alpha);
                }
            }
        }
    }
    
    static void DrawHologram(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                
                float radius1 = res * 0.15f;
                float radius2 = res * 0.25f;
                float radius3 = res * 0.35f;
                
                if (dist < radius1)
                {
                    float alpha = Mathf.SmoothStep(0, 1, 1 - dist / radius1);
                    pixels[y * res + x] = new Color(color.r, color.g, color.b, alpha);
                }
                else if (dist > radius2 - res * 0.03f && dist < radius2 + res * 0.03f)
                {
                    float ringAlpha = Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(dist - radius2) / (res * 0.03f));
                    pixels[y * res + x] = new Color(color.r * 0.8f, color.g * 0.8f, color.b, ringAlpha);
                }
                else if (dist > radius3 - res * 0.03f && dist < radius3 + res * 0.03f)
                {
                    float ringAlpha = Mathf.SmoothStep(0, 0.5f, 1 - Mathf.Abs(dist - radius3) / (res * 0.03f));
                    pixels[y * res + x] = new Color(color.r * 0.6f, color.g * 0.6f, color.b, ringAlpha);
                }
            }
        }
    }
    
    static void DrawGlow(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                
                float radius = res * 0.3f;
                
                if (dist < radius)
                {
                    float alpha = Mathf.SmoothStep(0, 1, 1 - dist / radius);
                    float brightness = Mathf.SmoothStep(0.5f, 1f, 1 - dist / radius);
                    
                    pixels[y * res + x] = new Color(
                        Mathf.Min(1, color.r + brightness * 0.4f),
                        Mathf.Min(1, color.g + brightness * 0.4f),
                        Mathf.Min(1, color.b + brightness * 0.4f),
                        alpha
                    );
                }
                
                if (dist < radius * 1.5f)
                {
                    float outerAlpha = Mathf.SmoothStep(0, 0.2f, 1 - dist / (radius * 1.5f));
                    pixels[y * res + x] = new Color(color.r * 0.5f, color.g * 0.5f, color.b * 0.5f, outerAlpha);
                }
            }
        }
    }
    
    static void DrawPuddle(Texture2D tex, Color[] pixels, float cx, float cy, int res, Color color)
    {
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                
                float shape = (dx * dx) / (res * 0.35f * res * 0.35f) + (dy * dy) / (res * 0.25f * res * 0.25f);
                
                if (shape < 1.2f && dy > -res * 0.1f)
                {
                    float alpha = Mathf.SmoothStep(0, 1, 1 - shape / 1.2f);
                    float highlight = Mathf.Max(0, 1 - Mathf.Abs(dy) / (res * 0.2f));
                    
                    pixels[y * res + x] = new Color(
                        Mathf.Min(1, color.r + highlight * 0.3f),
                        Mathf.Min(1, color.g + highlight * 0.3f),
                        Mathf.Min(1, color.b + highlight * 0.3f),
                        alpha
                    );
                }
            }
        }
    }

    static Texture2D LoadTex(string path)
    {
        if (_texCache.TryGetValue(path, out var cached))
        {
            if (cached != null && cached)
                return cached;
            _texCache.Remove(path);
        }
        var tex = Resources.Load<Texture2D>(path);
        // ★ 宿主图标资源缺失 → 程序化矢量绘制兜底 (真机/编辑器一致, 不再只显示首字)
        if (tex == null && path.StartsWith("Icons/Classes/c_"))
        {
            tex = MakeClassIconTexture(path.Substring("Icons/Classes/c_".Length));
        }
        if (tex != null)
            _texCache[path] = tex;
        return tex;
    }

    // ═══════════ 程序化宿主图标 (256×256, teal 血肉主题) ═══════════

    static void IconDisc(Color32[] px, int S, float cx, float cy, float r, Color32 c)
    {
        int x0 = Mathf.Max(0, (int)(cx - r) - 1), x1 = Mathf.Min(S - 1, (int)(cx + r) + 1);
        int y0 = Mathf.Max(0, (int)(cy - r) - 1), y1 = Mathf.Min(S - 1, (int)(cy + r) + 1);
        float r2 = r * r;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x - cx, dy = y - cy;
                float d2 = dx * dx + dy * dy;
                if (d2 > r2) continue;
                float aa = Mathf.Clamp01((r - Mathf.Sqrt(d2)) / 1.5f);   // 抗锯齿边缘
                int i = y * S + x;
                byte a = (byte)(c.a * aa);
                px[i] = new Color32(
                    (byte)((c.r * a + px[i].r * (255 - a)) / 255),
                    (byte)((c.g * a + px[i].g * (255 - a)) / 255),
                    (byte)((c.b * a + px[i].b * (255 - a)) / 255),
                    (byte)Mathf.Max(px[i].a, a));
            }
    }

    static void IconRoundRect(Color32[] px, int S, float cx, float cy, float w, float h, float r, Color32 c)
    {
        int x0 = Mathf.Max(0, (int)(cx - w / 2) - 2), x1 = Mathf.Min(S - 1, (int)(cx + w / 2) + 2);
        int y0 = Mathf.Max(0, (int)(cy - h / 2) - 2), y1 = Mathf.Min(S - 1, (int)(cy + h / 2) + 2);
        float hw = w / 2 - r, hh = h / 2 - r;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = Mathf.Abs(x - cx) - hw, dy = Mathf.Abs(y - cy) - hh;
                float dist = Mathf.Sqrt(Mathf.Max(dx, 0) * Mathf.Max(dx, 0) + Mathf.Max(dy, 0) * Mathf.Max(dy, 0)) + Mathf.Min(Mathf.Max(dx, dy), 0) - r;
                if (dist > 0) continue;
                float aa = Mathf.Clamp01(-dist / 1.5f);
                int i = y * S + x;
                byte a = (byte)(c.a * aa);
                px[i] = new Color32(
                    (byte)((c.r * a + px[i].r * (255 - a)) / 255),
                    (byte)((c.g * a + px[i].g * (255 - a)) / 255),
                    (byte)((c.b * a + px[i].b * (255 - a)) / 255),
                    (byte)Mathf.Max(px[i].a, a));
            }
    }

    static Texture2D MakeClassIconTexture(string id)
    {
        const int S = 256;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        var px = new Color32[S * S];
        for (int i = 0; i < px.Length; i++)
            px[i] = new Color32(9, 13, 17, 255);   // 深底

        Color32 glow;
        switch (id)
        {
            case "titan": // 泰坦 — 堆叠岩板躯干 + 蓝色裂纹
                glow = new Color32(90, 170, 255, 255);
                IconDisc(px, S, 128, 232, 92, new Color32(15, 30, 45, 90));
                IconRoundRect(px, S, 128, 182, 170, 44, 16, new Color32(52, 66, 84, 255));
                IconRoundRect(px, S, 128, 132, 148, 44, 16, new Color32(64, 82, 102, 255));
                IconRoundRect(px, S, 128, 82, 124, 44, 16, new Color32(48, 60, 76, 255));
                IconRoundRect(px, S, 128, 132, 148, 6, 3, glow);                    // 层间发光裂纹
                IconRoundRect(px, S, 128, 82, 124, 6, 3, new Color32(90, 170, 255, 200));
                IconDisc(px, S, 128, 214, 22, new Color32(64, 82, 102, 255));       // 头部
                IconDisc(px, S, 128, 214, 9, glow);
                break;
            case "swarm": // 虫群 — 绿色孢子旋涡
                glow = new Color32(70, 230, 140, 255);
                IconDisc(px, S, 128, 128, 96, new Color32(12, 40, 26, 90));
                IconDisc(px, S, 128, 128, 34, glow);
                IconDisc(px, S, 128, 128, 16, new Color32(220, 255, 235, 255));
                for (int k = 0; k < 12; k++)
                {
                    float ang = k * Mathf.PI * 2f / 12f + 0.3f;
                    float rad = 58 + (k % 3) * 16;
                    byte a = (byte)(255 - (k % 3) * 50);
                    IconDisc(px, S, 128 + Mathf.Cos(ang) * rad, 128 + Mathf.Sin(ang) * rad,
                        13 - (k % 3) * 2.5f, new Color32(70, 230, 140, a));
                }
                break;
            case "ghost": // 幽影 — 兜帽虚影 + 发光双眼
                glow = new Color32(130, 175, 245, 255);
                IconDisc(px, S, 128, 130, 92, new Color32(16, 24, 40, 90));
                IconDisc(px, S, 128, 150, 62, new Color32(58, 70, 96, 220));        // 兜帽外
                IconDisc(px, S, 128, 138, 46, new Color32(22, 28, 44, 255));        // 兜帽内阴影
                IconDisc(px, S, 128, 96, 40, new Color32(96, 108, 136, 210));       // 底部雾身
                IconDisc(px, S, 112, 146, 11, glow);
                IconDisc(px, S, 144, 146, 11, glow);
                IconDisc(px, S, 112, 146, 5, new Color32(240, 248, 255, 255));
                IconDisc(px, S, 144, 146, 5, new Color32(240, 248, 255, 255));
                break;
            case "blood": // 血裔 — 血滴 + 獠牙 + 高光
                glow = new Color32(235, 80, 105, 255);
                IconDisc(px, S, 128, 128, 94, new Color32(46, 10, 18, 90));
                IconDisc(px, S, 128, 96, 58, new Color32(160, 34, 52, 255));
                IconDisc(px, S, 128, 140, 40, new Color32(160, 34, 52, 255));
                IconDisc(px, S, 128, 172, 24, new Color32(160, 34, 52, 255));
                IconDisc(px, S, 128, 96, 40, new Color32(200, 50, 70, 235));
                IconDisc(px, S, 148, 120, 12, new Color32(255, 190, 200, 230));     // 高光
                IconDisc(px, S, 108, 88, 6, new Color32(250, 240, 240, 255));       // 獠牙左
                IconDisc(px, S, 148, 88, 6, new Color32(250, 240, 240, 255));       // 獠牙右
                break;
            case "mech": // 机械 — 装甲板 + 电路核心
                glow = new Color32(170, 195, 230, 255);
                IconDisc(px, S, 128, 128, 94, new Color32(14, 22, 34, 90));
                IconRoundRect(px, S, 128, 128, 116, 126, 20, new Color32(56, 70, 92, 255));
                IconRoundRect(px, S, 128, 128, 92, 100, 14, new Color32(38, 48, 64, 255));
                IconDisc(px, S, 128, 128, 26, new Color32(110, 135, 170, 255));
                IconDisc(px, S, 128, 128, 13, new Color32(230, 242, 255, 255));
                IconRoundRect(px, S, 128, 190, 70, 8, 4, new Color32(110, 135, 170, 255));
                IconRoundRect(px, S, 128, 66, 70, 8, 4, new Color32(110, 135, 170, 255));
                break;
            default: // 未知 id — 通用寄生核心
                glow = new Color32(80, 210, 190, 255);
                IconDisc(px, S, 128, 128, 60, new Color32(30, 80, 75, 255));
                IconDisc(px, S, 128, 128, 30, glow);
                break;
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }

    void SetCellIcon(Image img, string id)
    {
        if (!img) return;
        
        var spriteKey = id;
        if (_spriteCache.TryGetValue(spriteKey, out var spr) && spr != null)
        {
            img.sprite = spr;
            img.color = Color.white;
            return;
        }
        
        // Try loading as Texture2D directly
        var tex = Resources.Load<Texture2D>("Icons/Monsters/"+id);
        if (!tex) tex = Resources.Load<Texture2D>("Icons/Classes/"+id);
        if (!tex) tex = Resources.Load<Texture2D>("UI/icon_"+id);
        
        // Log if failed (not cached)
        if (tex == null && !_iconFailed.Contains(id))
        {
            _iconFailed.Add(id);
            LogHelper.Warn($"[SetCellIcon] FAILED to load icon: '{id}' (tried Monsters and Classes)");
        }
        else if (tex != null && !_iconLogged)
        {
            _iconLogged = true;
            LogHelper.Debug($"[SetCellIcon] Loaded '{id}': {tex.width}x{tex.height}");
        }
        
        if (tex != null)
        {
            spr = Sprite.Create(tex, new UnityEngine.Rect(0,0,tex.width,tex.height), new Vector2(0.5f,0.5f));
            _spriteCache[id] = spr;
            img.sprite = spr;
            img.color = Color.white;
        }
        else
        {
            // Fallback
            var fallbackKey = "fallback_" + id;
            if (_spriteCache.TryGetValue(fallbackKey, out spr) && spr != null)
            {
                _spriteCache[id] = spr;
                img.sprite = spr;
                img.color = Color.white;
                return;
            }
            spr = CreateFallbackIcon(id);
            _spriteCache[fallbackKey] = spr;
            _spriteCache[id] = spr;
            img.sprite = spr;
            img.color = Color.white;
        }
    }

    static Sprite _whiteSprite;
    static Sprite WhiteSprite
    {
        get
        {
            if (_whiteSprite == null)
                _whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            return _whiteSprite;
        }
    }

    static Sprite _roundedSprite;
    /// <summary>圆角矩形 sprite (9-sliced) — 弹窗卡片/条目卡质感基元.
    /// ★ 精品化 pass: 64px→128px 高分辨率纹理, 圆角 14→18px, 抗锯齿带 1.5→2px —
    /// 大卡片拉伸时边缘不再发糊, 小胶囊自动全圆头.</summary>
    static Sprite RoundedSprite
    {
        get
        {
            if (_roundedSprite != null) return _roundedSprite;
            int size = 128, r = 18;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Min(x, size - 1 - x);
                    float dy = Mathf.Min(y, size - 1 - y);
                    byte a = 255;
                    if (dx < r && dy < r)
                    {
                        // 到圆角的距离场: 2px 平滑过渡, 边缘无锯齿
                        float dist = Mathf.Sqrt((r - dx) * (r - dx) + (r - dy) * (r - dy));
                        a = (byte)(Mathf.Clamp01((r - dist + 1f) / 2f) * 255f);
                    }
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _roundedSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, new Vector4(24, 24, 24, 24));
            return _roundedSprite;
        }
    }

    static Sprite _panelSprite;
    /// <summary>渐变卡片 sprite (9-sliced) — 精品手游卡片质感基元.
    /// 垂直灰度渐变 (顶 1.0 → 底 0.84): Image.color 染色后顶部自然提亮,
    /// 让面板/卡片不再平涂, 产生"顶部受光"的立体感.</summary>
    static Sprite PanelSprite
    {
        get
        {
            if (_panelSprite != null) return _panelSprite;
            int size = 128, r = 18;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Min(x, size - 1 - x);
                    float dy = Mathf.Min(y, size - 1 - y);
                    // 垂直亮度渐变: 顶 1.0 → 底 0.84 (sRGB 近似线性插值)
                    float grad = Mathf.Lerp(1f, 0.84f, 1f - (float)y / (size - 1));
                    byte lum = (byte)(grad * 255f);
                    byte a = 255;
                    if (dx < r && dy < r)
                    {
                        float dist = Mathf.Sqrt((r - dx) * (r - dx) + (r - dy) * (r - dy));
                        a = (byte)(Mathf.Clamp01((r - dist + 1f) / 2f) * 255f);
                    }
                    px[y * size + x] = new Color32(lum, lum, lum, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _panelSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, new Vector4(24, 24, 24, 24));
            return _panelSprite;
        }
    }

    static Sprite _softShadowSprite;
    /// <summary>羽化投影 sprite (9-sliced) — 精品手游卡片浮起感基元.
    /// 圆角矩形距离场 + 12px 线性羽化: 作为卡片底层 Image (外扩 12-16px, 下移 4-6px),
    /// color 染黑色即得柔和 drop shadow, 替代过去 2px 硬偏移 Shadow.</summary>
    static Sprite SoftShadowSprite
    {
        get
        {
            if (_softShadowSprite != null) return _softShadowSprite;
            int size = 128, r = 18, feather = 12;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Min(x, size - 1 - x);
                    float dy = Mathf.Min(y, size - 1 - y);
                    // 圆角矩形 SDF: 距边界的内深度 — 角区用圆角距离场, 直边区用最近边距
                    float edgeDist;
                    if (dx < r && dy < r)
                    {
                        float dist = Mathf.Sqrt((r - dx) * (r - dx) + (r - dy) * (r - dy));
                        edgeDist = r - dist;
                    }
                    else
                    {
                        edgeDist = Mathf.Min(dx, dy);
                    }
                    float a = Mathf.Clamp01(edgeDist / feather);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _softShadowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, new Vector4(30, 30, 30, 30));
            return _softShadowSprite;
        }
    }

    static Sprite _ringSprite;
    /// <summary>圆环 sprite — 程序绘制锁图标/进度环基元.
    /// ★ 不用 emoji 字符: 部分设备 Unity OS 动态字体对补充平面 emoji (U+1F512 等) 渲染为空白,
    /// 关键 UI 符号必须程序化绘制 (距场环带 1.5px 抗锯齿, Simple 模式).</summary>
    static Sprite RingSprite
    {
        get
        {
            if (_ringSprite != null) return _ringSprite;
            int size = 64;
            float outer = 25f, inner = 15f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                    // 环带: inner→outer 线性过渡 + 1.5px 边缘抗锯齿
                    float a = Mathf.Clamp01(Mathf.Min(outer - dist, dist - inner) / 1.5f + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            return _ringSprite;
        }
    }

    static Sprite _vignetteSprite;
    /// <summary>径向暗角 sprite — 电影感氛围层: 中心全透明, 四周渐暗, 让画面有"深入塔内"的沉浸感.
    /// 程序生成 256px 径向渐变 (中心 55% 区域干净, 向边缘压暗到 0.45).</summary>
    static Sprite VignetteSprite
    {
        get
        {
            if (_vignetteSprite != null) return _vignetteSprite;
            int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            float half = size * 0.5f;
            float corner = Mathf.Sqrt(2f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float d = Mathf.Sqrt(nx * nx + ny * ny) / corner;   // 0=中心 1=边角
                    float a = Mathf.Clamp01((d - 0.55f) / 0.45f) * 0.45f;
                    px[y * size + x] = new Color32(0, 0, 0, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _vignetteSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _vignetteSprite;
        }
    }

    static Sprite CreateFallbackIcon(string id)
    {
        int res = 64;
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[res * res];

        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.clear;

        float cx = res / 2f;
        float cy = res / 2f;

        Color ringColor;
        Color centerColor;

        if (id.StartsWith("c_"))
        {
            ringColor = new Color(0f, 1f, 0.816f);
            centerColor = new Color(0.2f, 0.9f, 0.75f);
        }
        else
        {
            float hash = 0;
            foreach (char c in id) hash = (hash * 31 + c) % 1000f;
            float hue = (hash / 1000f);
            ringColor = Color.HSVToRGB(hue, 0.6f, 0.9f);
            centerColor = Color.HSVToRGB(hue, 0.8f, 0.7f);
        }

        float outerR = res * 0.38f;
        float innerR = res * 0.22f;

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
                    pixels[y * res + x] = new Color(ringColor.r, ringColor.g, ringColor.b, alpha);
                }
                else if (dist <= innerR)
                {
                    float normalizedDist = dist / innerR;
                    float gradient = 1f - normalizedDist * 0.4f;
                    pixels[y * res + x] = new Color(centerColor.r * gradient, centerColor.g * gradient, centerColor.b * gradient, 0.85f);
                }
            }
        }

        float glowR = res * 0.45f;
        for (int x = 0; x < res; x++)
        {
            for (int y = 0; y < res; y++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                if (dist > outerR && dist < glowR)
                {
                    float glow = 1f - (dist - outerR) / (glowR - outerR);
                    float alpha = glow * glow * 0.3f;
                    pixels[y * res + x] = new Color(ringColor.r, ringColor.g, ringColor.b, alpha);
                }
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f));
    }

    static Transform GetTransform(object o)
    {
        if (o is VerticalLayoutGroup vl) return vl.transform;
        if (o is Transform t) return t;
        if (o is GameObject go) return go.transform;
        if (o is MonoBehaviour mb) return mb.transform;
        return null;
    }

    static Color TileC(string g, float pr)
    {
        switch(g)
        {
            case "█": return new Color(0, 0, 0, 0);
            case "□": return new Color(0, 0, 0, 0);
            case " ": return new Color(0, 0, 0, 0);
            case "·": return new Color(0, 0, 0, 0);
            case "你": return new Color(0, 0, 0, 0);
            case "⇧": return new Color(0, 0, 0, 0);
            case "王": return new Color(0, 0, 0, 0);
            case "敌": return new Color(0, 0, 0, 0);
            case "事": return new Color(0, 0, 0, 0);
            case "商": return new Color(0, 0, 0, 0);
            case "◆": return new Color(0, 0, 0, 0);
            case "防": return new Color(0, 0, 0, 0);
            default: return new Color(0, 0, 0, 0);
        }
    }

    static Color GlyphC(string g)
    {
        switch(g){
            case "你": return new Color(0, 1f, 0.9f);
            case "⇧": return new Color(1f, 0.8f, 0.5f);
            case "王": return new Color(1f, 0.4f, 0.7f);
            case "敌": return new Color(1f, 0.5f, 0.55f);
            case "事": return new Color(1f, 0.7f, 0.5f);
            case "商": return new Color(1f, 0.85f, 0.95f);
            case "防": return new Color(0.6f, 0.85f, 1f);
            default: return new Color(0.95f, 0.92f, 0.98f);
        }
    }

    static string CName(string id)
    {
        if (string.IsNullOrEmpty(id)) return "泰坦";
        
        var x = Array.Find(GameDataImporter.ClassColorDefinitions, c => c.id == id);
        if (!string.IsNullOrEmpty(x.id)) return x.name;
        
        return "泰坦";
    }

    static string MName(string id)
    {
        // First check MonsterDefinitions
        var x = Array.Find(GameDataImporter.MonsterDefinitions, m=>m.id==id);
        if (!string.IsNullOrEmpty(x.id)) return x.name;
        // Fallback: check current enemy or use GetDisplayName
        var gs = CompleteGameSystem.Instance;
        if (gs != null) return gs.GetDisplayName(id);
        return id;
    }

    // ========== TOAST & HINT SYSTEM ==========
    void OnShowHint(string message)
    {
        LogHelper.Debug($"[Toast] OnShowHint received: {message}");
        if (string.IsNullOrEmpty(message)) return;
        ShowToast(message, 2f);
    }
    
    void OnShowButtonGuide(string buttonId, string message)
    {
        LogHelper.Debug($"[Guide] OnShowButtonGuide: button={buttonId}, msg={message}");
        if (string.IsNullOrEmpty(buttonId)) return;
        ShowGuideBubble(buttonId, message, 3f);
    }

}