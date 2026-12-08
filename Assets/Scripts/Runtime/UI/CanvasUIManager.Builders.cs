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
    static void SA(GameObject g, bool v) { if(g) g.SetActive(v); }
    static void ST(Text t, string v) { if(t) t.text = LocalizationManager.T(v ?? ""); }
    static string ColorHex(Color c) => $"#{(int)(c.r*255):X2}{(int)(c.g*255):X2}{(int)(c.b*255):X2}";

    GameObject Panel(string n, Color bg)
    {
        var go = new GameObject(n, typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        go.transform.SetParent(_root, false);
        Stretch(go);
        var image = go.GetComponent<Image>();
        // Panel 背景半透明 (alpha 0.35) — 让下层的 shader 动态背景能透出
        // 之前 SlateMid alpha=1 完全不透明, shader 出任何问题就看到纯黑
        image.color = new Color(bg.r, bg.g, bg.b, Mathf.Min(bg.a, 0.35f));
        image.raycastTarget = true;

        var outline = go.AddComponent<Outline>();
        outline.effectColor = ParasiteTowerArtOptimization.UIPolish.PanelStyle.BorderColor;
        outline.effectDistance = new Vector2(1, 1);

        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.25f);
        shadow.effectDistance = new Vector2(2, -2);
        return go;
    }

    // ★ 模态弹窗遮罩 — Panel() 把 alpha 压到 0.35 是为基础页面透出 Shader 背景设计的,
    //   模态弹窗沿用会导致底层战斗/探索界面整个透出 (用户截图问题)。
    //   ModalPanel 保留传入色相, alpha 保底 0.85, 保证弹窗内容聚焦。
    GameObject ModalPanel(string n, Color scrim)
    {
        var go = Panel(n, ParasiteTowerColorScheme.NearBlack);
        scrim.a = Mathf.Max(scrim.a, 0.85f);
        go.GetComponent<Image>().color = scrim;
        return go;
    }

    static void Stretch(GameObject go)
    {
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    // ========== ★ 快速构建 helper (用于 hero-detail 弹窗等需要精确控制 anchor 的场景) ==========

    /// <summary>
    /// 在 parent 下创建一个纯色 Image, 返回 Image 组件.
    /// anchor/pivot/sizeDelta/anchoredPosition 显式传入, 不依赖任何 LayoutGroup.
    /// </summary>
    static Image BuildImg(Transform parent, string name, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.sizeDelta = sizeDelta;
        rt.anchoredPosition = anchoredPosition;
        var img = go.GetComponent<Image>();
        img.sprite = WhiteSprite;
        img.color = color;
        return img;
    }

    /// <summary>
    /// 给 GameObject 加 Outline, 返回 Outline 组件.
    /// </summary>
    static Outline AddOutline(GameObject go, Color effectColor, Vector2 distance)
    {
        var ol = go.GetComponent<Outline>();
        if (ol == null) ol = go.AddComponent<Outline>();
        ol.effectColor = effectColor;
        ol.effectDistance = distance;
        return ol;
    }

    /// <summary>
    /// 在 parent 下创建一个纯 Text, 返回 Text 组件 (不用 LayoutElement, 纯 anchor 控制).
    /// </summary>
    static Text BuildTxt(Transform parent, string name, string content, int fontSize, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition,
        TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.sizeDelta = sizeDelta;
        rt.anchoredPosition = anchoredPosition;
        var t = go.GetComponent<Text>();
        t.font = F(); t.fontSize = fontSize; t.color = color;
        t.text = content; t.alignment = alignment;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        return t;
    }

    /// <summary>
    /// 一行创建可点击按钮 (背景+Outline+Shadow+居中文字+PressFeedback).
    /// anchor/pivot/sizeDelta/anchoredPosition 显式传入.
    /// 返回 Button 组件 (也可以通过 out Text 拿到按钮文字).
    /// </summary>
    static Button BuildBtn(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition,
        Color bgColor, Color outlineColor, Vector2 outlineDist,
        string txt, int fontSize, Color txtColor,
        out Text btnTxt)
    {
        // 分步添加 Image / Button: 多类型构造器偶发不挂 Button, 导致 btn 为 null
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.AddComponent<Button>();
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
        rt.pivot = pivot; rt.sizeDelta = sizeDelta; rt.anchoredPosition = anchoredPosition;
        var img = go.GetComponent<Image>();
        img.sprite = WhiteSprite; img.color = bgColor;
        if (outlineColor.a > 0.01f) AddOutline(go, outlineColor, outlineDist);
        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.24f);
        shadow.effectDistance = new Vector2(0, -2);
        var btn = go.GetComponent<Button>() ?? go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.colors = new ColorBlock {
            normalColor = bgColor,
            highlightedColor = Color.Lerp(bgColor, Color.white, 0.1f),
            pressedColor = Color.Lerp(bgColor, Color.black, 0.15f),
            fadeDuration = 0.1f, colorMultiplier = 1f,
            disabledColor = new Color(bgColor.r*0.4f, bgColor.g*0.4f, bgColor.b*0.4f, bgColor.a*0.6f)
        };
        go.AddComponent<ButtonPressFeedback>();
        btnTxt = BuildTxt(go.transform, "T", txt, fontSize, txtColor,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        btnTxt.raycastTarget = false;
        return btn;
    }

    /// <summary>
    /// 一行创建卡片底板 (Image + Outline). 返回 Image.
    /// </summary>
    static Image BuildCard(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta, Vector2 anchoredPosition,
        Color bgColor, Color outlineColor, Vector2 outlineDist)
    {
        var img = BuildImg(parent, name, bgColor, anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition);
        if (outlineColor.a > 0.01f) AddOutline(img.gameObject, outlineColor, outlineDist);
        return img;
    }

    // 创建保持原始宽高比的图标
    // mode: 0=fit(完整显示,留白透明), 1=cover(填满容器,裁剪超出)
    // 返回的RawImage会在布局完成后自动校正尺寸
    static RawImage BuildAspectIcon(Transform parent, Texture2D tex, int padding = 0, int mode = 1)
    {
        var icoGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
        icoGo.transform.SetParent(parent, false);
        var ri = icoGo.GetComponent<RawImage>();
        ri.texture = tex;
        ri.raycastTarget = false;

        // 使用中心锚点，基于父容器尺寸计算
        var rt = icoGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;

        // 获取父容器尺寸：rect最准确（布局完成后），其次LayoutElement.preferred，最后sizeDelta
        float pw = 0f, ph = 0f;
        var parentRT = parent as RectTransform;
        if (parentRT != null)
        {
            // 1) 优先用rect（布局系统运行后的最终尺寸）
            if (parentRT.rect.width > 0 && parentRT.rect.width < 50000f) pw = parentRT.rect.width;
            if (parentRT.rect.height > 0 && parentRT.rect.height < 50000f) ph = parentRT.rect.height;

            // 2) 若rect为0，用LayoutElement.preferredSize（布局前就已设置）
            if (pw <= 0 || ph <= 0)
            {
                var ple = parentRT.GetComponent<LayoutElement>();
                if (ple != null)
                {
                    if (ple.preferredWidth > 0 && pw <= 0) pw = ple.preferredWidth;
                    if (ple.preferredHeight > 0 && ph <= 0) ph = ple.preferredHeight;
                }
            }

            // 3) 若仍为0，用sizeDelta（可能是手动设置的固定尺寸）
            if (pw <= 0 && parentRT.sizeDelta.x > 0 && parentRT.sizeDelta.x < 50000f) pw = parentRT.sizeDelta.x;
            if (ph <= 0 && parentRT.sizeDelta.y > 0 && parentRT.sizeDelta.y < 50000f) ph = parentRT.sizeDelta.y;
        }

        // 如果初始无法获取尺寸，使用默认值并标记为需要延迟校正
        bool needsPostLayoutFix = false;
        if (pw <= 0 || ph <= 0)
        {
            pw = 100f;
            ph = 100f;
            needsPostLayoutFix = true;
        }

        float usableW = Mathf.Max(1, pw - padding * 2);
        float usableH = Mathf.Max(1, ph - padding * 2);

        float texAspect = (float)tex.width / tex.height;
        float containerAspect = usableW / usableH;

        float showW, showH;
        float uvW, uvH, uvX, uvY;

        if (mode == 0) // fit: 完整显示
        {
            if (texAspect >= containerAspect)
            {
                showW = usableW;
                showH = usableW / texAspect;
            }
            else
            {
                showH = usableH;
                showW = usableH * texAspect;
            }
            uvX = 0f; uvY = 0f; uvW = 1f; uvH = 1f;
        }
        else // cover: 填满容器（默认）
        {
            if (texAspect >= containerAspect)
            {
                showW = usableW;
                showH = usableW / texAspect;
                // 裁剪上下
                uvH = containerAspect / texAspect;
                uvX = 0f; uvW = 1f;
                uvY = (1f - uvH) * 0.5f;
            }
            else
            {
                showH = usableH;
                showW = usableH * texAspect;
                // 裁剪左右
                uvW = texAspect / containerAspect;
                uvX = (1f - uvW) * 0.5f;
                uvY = 0f; uvH = 1f;
            }
        }

        rt.sizeDelta = new Vector2(showW, showH);
        ri.uvRect = new Rect(uvX, uvY, uvW, uvH);

        // 如果初始使用了默认值或父容器rect为0，标记为需要延迟校正
        if (needsPostLayoutFix || (parentRT != null && (parentRT.rect.width <= 0 || parentRT.rect.height <= 0)))
        {
            _pendingAspectIcons.Add(new AspectIconTask { iconRT = rt, tex = tex, padding = padding, mode = mode, parentRT = parentRT });
        }

        return ri;
    }

    // LoadTex + BuildAspectIcon 放置职业图标（项目里所有 Resources PNG 都是 textureType=0 Default Texture）
    static internal void PlaceClassIcon(Transform container, string iconPath, string fallbackChar, bool unlocked, int padding = 4)
    {
        // 清空 container 旧子物体
        for (int i = container.childCount - 1; i >= 0; i--)
            Destroy(container.GetChild(i).gameObject);

        // LoadTex = Resources.Load<Texture2D> — 项目 PNG 是 Default Texture 类型
        var tex = Resources.Load<Texture2D>(iconPath);
        if (tex != null)
        {
            BuildAspectIcon(container, tex, padding, unlocked ? 0 : 1);
            // 未解锁时变暗 — ★ BuildAspectIcon 创建的是 RawImage, 不是 Image!
            var rt = container as RectTransform;
            for (int i = 0; i < rt.childCount; i++)
            {
                var ri = rt.GetChild(i).GetComponent<RawImage>();
                if (ri != null)
                {
                    ri.color = unlocked ? Color.white : new Color(0.55f, 0.5f, 0.6f, 0.7f);
                }
            }
        }
        else
        {
            // Fallback: 首字母
            var fb = new GameObject("Fallback", typeof(RectTransform), typeof(Text));
            fb.transform.SetParent(container, false);
            var fbImg = fb.GetComponent<Text>();
            fbImg.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            fbImg.text = fallbackChar;
            fbImg.fontSize = 22;
            fbImg.color = unlocked ? Color.white : new Color(0.4f, 0.35f, 0.45f);
            fbImg.alignment = TextAnchor.MiddleCenter;
            fbImg.horizontalOverflow = HorizontalWrapMode.Overflow;
            var fbRT = fb.GetComponent<RectTransform>();
            fbRT.anchorMin = new Vector2(0.5f, 0.5f);
            fbRT.anchorMax = new Vector2(0.5f, 0.5f);
            fbRT.pivot = new Vector2(0.5f, 0.5f);
            fbRT.sizeDelta = new Vector2(36, 36);
            fbRT.anchoredPosition = Vector2.zero;
        }
    }

    // 延迟校正的图标任务列表（静态，所有CanvasUIManager实例共享）
    static readonly List<AspectIconTask> _pendingAspectIcons = new List<AspectIconTask>();
    struct AspectIconTask
    {
        public RectTransform iconRT;
        public Texture2D tex;
        public int padding;
        public int mode;
        public RectTransform parentRT;
    }

    // 统一校正所有待处理的图标尺寸
    public static void FlushAspectIcons()
    {
        for (int i = _pendingAspectIcons.Count - 1; i >= 0; i--)
        {
            var task = _pendingAspectIcons[i];
            if (task.iconRT == null || task.parentRT == null)
            {
                _pendingAspectIcons.RemoveAt(i);
                continue;
            }

            float pw = task.parentRT.rect.width;
            float ph = task.parentRT.rect.height;
            if (pw <= 1f || ph <= 1f) continue; // 布局还未完成

            float usableW = Mathf.Max(1, pw - task.padding * 2);
            float usableH = Mathf.Max(1, ph - task.padding * 2);

            float texAspect = (float)task.tex.width / task.tex.height;
            float containerAspect = usableW / usableH;

            float showW, showH;
            float uvW, uvH, uvX, uvY;

            if (task.mode == 0) // fit
            {
                if (texAspect >= containerAspect)
                {
                    showW = usableW;
                    showH = usableW / texAspect;
                }
                else
                {
                    showH = usableH;
                    showW = usableH * texAspect;
                }
                uvX = 0f; uvY = 0f; uvW = 1f; uvH = 1f;
            }
            else // cover
            {
                if (texAspect >= containerAspect)
                {
                    showW = usableW;
                    showH = usableW / texAspect;
                    uvH = containerAspect / texAspect;
                    uvX = 0f; uvW = 1f;
                    uvY = (1f - uvH) * 0.5f;
                }
                else
                {
                    showH = usableH;
                    showW = usableH * texAspect;
                    uvW = texAspect / containerAspect;
                    uvX = (1f - uvW) * 0.5f;
                    uvY = 0f; uvH = 1f;
                }
            }

            task.iconRT.sizeDelta = new Vector2(showW, showH);
            var ri = task.iconRT.GetComponent<RawImage>();
            if (ri != null) ri.uvRect = new Rect(uvX, uvY, uvW, uvH);

            _pendingAspectIcons.RemoveAt(i);
        }
    }

    VerticalLayoutGroup AddVL(GameObject go, int pad, int space)
    {
        var vl = go.AddComponent<VerticalLayoutGroup>();
        vl.padding = new RectOffset(pad,pad,pad,pad);
        vl.spacing = space;
        vl.childAlignment = TextAnchor.UpperCenter;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        return vl;
    }

    GameObject Txt(object parent, string text, int size, Color col, float h)
    {
        var go = new GameObject("T", typeof(RectTransform), typeof(Text), typeof(Outline));
        go.transform.SetParent(GetTransform(parent), false);
        var t = go.GetComponent<Text>();
        t.font = F(); t.text = LocalizationManager.T(text); t.fontSize = size; t.color = col;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        // 小字号关掉 BestFit: 它按最大字号栅格化再缩放, 是发糊主因; 大标题保留以适配长度
        t.resizeTextForBestFit = size > 14;
        t.resizeTextMinSize = Mathf.Max(8, size - 8);
        t.resizeTextMaxSize = size;
        t.fontStyle = FontStyle.Normal;
        t.raycastTarget = false;

        var outline = go.GetComponent<Outline>();
        outline.effectColor = new Color(0.05f, 0.02f, 0.10f, 0.30f);
        outline.effectDistance = new Vector2(1, 1);

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = h;
        return go;
    }

    void Spacer(object parent, float h)
    {
        var go = new GameObject("S", typeof(RectTransform));
        go.transform.SetParent(GetTransform(parent), false);
        go.AddComponent<LayoutElement>().preferredHeight = h;
    }

    void SepLine(object parent)
    {
        var go = new GameObject("Sep", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(GetTransform(parent), false);
        go.GetComponent<Image>().color = new Color(0f, 1f, 0.816f, 0.15f);
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = 1;
        le.flexibleWidth = 1;
    }

    /// <summary>弹窗面板快速渐入 (unscaled 时间 — 暂停状态下也能正常播放, 0.12s 干脆不拖)</summary>
    void PopupFadeIn(GameObject panel, float dur = 0.12f)
    {
        if (panel == null) return;
        StartCoroutine(PopupFadeInCo(panel, dur));
    }

    IEnumerator PopupFadeInCo(GameObject panel, float dur)
    {
        var cg = panel.GetComponent<CanvasGroup>() ?? panel.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        float t = 0;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            cg.alpha = Mathf.Clamp01(t / dur);
            yield return null;
        }
        cg.alpha = 1f;
    }

    /// <summary>弹窗标题下 accent 短线 — 弹窗家族统一的精致细节 (56×2px, alpha 0.55).
    /// 挂在标题 GO 下, 不参与 VL 排版; 位于文字 rect 下方 3px, 无裁剪.</summary>
    void AddTitleAccentLine(Transform titleTf, Color accent)
    {
        if (titleTf == null) return;
        var line = new GameObject("TitleAccent", typeof(RectTransform), typeof(Image));
        line.transform.SetParent(titleTf, false);
        var lRT = line.GetComponent<RectTransform>();
        lRT.anchorMin = new Vector2(0.5f, 0f);
        lRT.anchorMax = new Vector2(0.5f, 0f);
        lRT.pivot = new Vector2(0.5f, 0.5f);
        lRT.anchoredPosition = new Vector2(0, -3);
        lRT.sizeDelta = new Vector2(56, 2);
        var lImg = line.GetComponent<Image>();
        lImg.sprite = WhiteSprite;
        lImg.color = new Color(accent.r, accent.g, accent.b, 0.55f);
        lImg.raycastTarget = false;
    }

    GameObject BtnGo(Transform parent, string label, int fontSize, Color accent, float h)
    {
        // 显式分步创建: 多类型构造器偶尔不会真正挂上 Button, 导致 GetComponent<Button>() 为 null
        var go = new GameObject("Btn", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.AddComponent<LayoutElement>().preferredHeight = h;

        var buttonBg = go.GetComponent<Image>();
        buttonBg.color = BtnBg;
        buttonBg.raycastTarget = true;

        var txt = new GameObject("T", typeof(RectTransform));
        txt.transform.SetParent(go.transform, false);
        Stretch(txt);
        var t = txt.AddComponent<Text>();
        t.font = F(); t.text = label; t.fontSize = fontSize; t.color = accent;
        t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false;
        t.fontStyle = FontStyle.Bold;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        // 关闭 BestFit: 它会先按最大字号栅格化再缩放, 是小字号发糊的主因
        t.resizeTextForBestFit = false;

        var btn = go.GetComponent<Button>() ?? go.AddComponent<Button>();
        btn.targetGraphic = buttonBg;
        var colors = btn.colors;
        colors.normalColor = BtnBg;
        colors.highlightedColor = Color.Lerp(BtnBg, Color.white, 0.12f);
        // ★ 按压微亮替代变暗 — 深色 UI 标准: 按下提亮 18%, 快速衰减 (0.08s) 手感脆
        colors.pressedColor = Color.Lerp(BtnBg, Color.white, 0.18f);
        colors.fadeDuration = 0.08f;
        colors.disabledColor = new Color(BtnBg.r * 0.5f, BtnBg.g * 0.5f, BtnBg.b * 0.5f, 0.65f);
        btn.colors = colors;

        btn.onClick.AddListener(() => AudioManager.Instance?.PlaySFX("click"));

        go.AddComponent<ButtonPressFeedback>();
        return go;
    }

    GameObject CardGo(Transform parent, Color bg, float h)
    {
        var go = new GameObject("Card", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        bg.a = Mathf.Max(bg.a, 0.88f);
        go.GetComponent<Image>().color = bg;
        go.GetComponent<Image>().raycastTarget = false;
        go.AddComponent<LayoutElement>().preferredHeight = h;
        return go;
    }

    // ═══════════════════════════════════════════════════════════
    // 视觉增强基元 — 生物朋克质感升级
    // ═══════════════════════════════════════════════════════════

    /// <summary>渐变矩形：用 RawImage + MakeGradientTex 绘制垂直渐变。</summary>
    GameObject GradientRect(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax,
        Color top, Color bottom, bool raycast = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin; rt.offsetMax = offsetMax;
        var ri = go.GetComponent<RawImage>();
        ri.texture = MakeGradientTex(64, top, bottom);
        ri.color = Color.white;
        ri.raycastTarget = raycast;
        return go;
    }

    /// <summary>增强卡片：底色 + 微妙垂直渐变 + 发光描边 + 顶部高光带 + 右下立体阴影。</summary>
    (GameObject root, Image baseImg, Outline glowOl, Outline edgeOl) EnhancedCardGo(
        Transform parent, Color baseColor, Color accent, float height, float width,
        string cardName = "EnhCard")
    {
        // 底托：纯色 + 极暗半透 — 让底图透出
        var baseGo = new GameObject(cardName, typeof(RectTransform), typeof(Image));
        baseGo.transform.SetParent(parent, false);
        var baseImg = baseGo.GetComponent<Image>();
        baseImg.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Max(baseColor.a, 0.82f));
        baseImg.raycastTarget = false;
        // ★ v4: 直接设宽高 + minWidth + 非 flexible, 不被父容器拉满
        var le = baseGo.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.preferredWidth = width;
        le.minWidth = width * 0.9f;
        le.flexibleWidth = 0;
        le.flexibleHeight = 0;

        // ★ v4: 渐变方向修正 — 顶部稍亮、底部稍暗, 卡片有"凸出来"的体积感
        var gradTex = MakeGradientTex(64,
            new Color(baseColor.r * 1.05f, baseColor.g * 1.05f, baseColor.b * 1.05f, 0.38f),
            new Color(baseColor.r * 0.85f, baseColor.g * 0.85f, baseColor.b * 0.85f, 0.18f));
        var gradGo = new GameObject("Grad", typeof(RectTransform), typeof(RawImage));
        gradGo.transform.SetParent(baseGo.transform, false);
        Stretch(gradGo);
        gradGo.GetComponent<RawImage>().texture = gradTex;
        gradGo.GetComponent<RawImage>().raycastTarget = false;

        // ★ v4: 顶部高光带 alpha 0.25→0.30, 更明显
        var topHL = GradientRect(baseGo.transform, "TopHL",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(8, -2), new Vector2(-8, 0),
            new Color(accent.r, accent.g, accent.b, 0.30f),
            new Color(accent.r, accent.g, accent.b, 0f), false);

        // 双层描边：
        // 内层黑边 — 定义锐利轮廓, alpha 0.42→0.50
        var edgeOl = baseGo.AddComponent<Outline>();
        edgeOl.effectColor = new Color(0, 0, 0, 0.50f);
        edgeOl.effectDistance = new Vector2(1, 1);

        // ★ v4: 外层 accent 发光 alpha 0.10→0.26 (和 GlowBorder 统一)
        var glowOl = baseGo.AddComponent<Outline>();
        glowOl.effectColor = new Color(accent.r, accent.g, accent.b, 0.26f);
        glowOl.effectDistance = new Vector2(2, 2);

        // 立体阴影（右下偏移，极弱）
        var sh = baseGo.AddComponent<Shadow>();
        sh.effectColor = new Color(0, 0, 0, 0.22f);
        sh.effectDistance = new Vector2(2, -2);

        return (baseGo, baseImg, glowOl, edgeOl);
    }

    /// <summary>StylizedHeader: 标题 — 保持默认黑 Outline 清晰度 + 加一层极淡柔发光。</summary>
    void StylizedHeader(Transform parent, string title, int fontSize, Color accent, bool centered = true)
    {
        var titleTxt = TxtGo(parent, title, fontSize, accent);
        titleTxt.fontStyle = FontStyle.Bold;
        titleTxt.alignment = centered ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
        // 只额外加一层极淡柔发光（alpha 0.08 距离 4px）
        var glow = titleTxt.gameObject.AddComponent<Outline>();
        glow.effectColor = new Color(accent.r, accent.g, accent.b, 0.08f);
        glow.effectDistance = new Vector2(4, 4);
    }

    /// <summary>渐变分隔线：中间极淡 accent，两端淡出透明。</summary>
    GameObject GradientSeparator(Transform parent, float height = 1f, float accentWidth = 0.4f,
        Color? accent = null)
    {
        Color c = accent ?? ParasiteTowerColorScheme.GlowAccent;
        var go = new GameObject("GradSep", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.08f, 0.5f);
        rt.anchorMax = new Vector2(0.92f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(0, height);
        var ri = go.GetComponent<RawImage>();
        ri.color = Color.white;
        ri.raycastTarget = false;

        // 水平渐变: 左透明 → accent(极淡) → 透明
        var w = 128;
        var tex = new Texture2D(w, 1, TextureFormat.ARGB32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float a = Mathf.Clamp01(accentWidth);
        for (int x = 0; x < w; x++)
        {
            float dist = Mathf.Abs((float)x / w - 0.5f);
            float alpha = dist < a / 2f ? 1f : Mathf.Clamp01(1f - (dist - a / 2f) / (0.5f - a / 2f));
            tex.SetPixel(x, 0, new Color(c.r, c.g, c.b, alpha * 0.12f));
        }
        tex.Apply();
        ri.texture = tex;
        return go;
    }

    /// <summary>按钮增强：渐变底 + 顶部高光 + 双层描边。</summary>
    void EnhanceButton(GameObject btnGo, Color accent, Color baseColor)
    {
        var baseImg = btnGo.GetComponent<Image>();
        if (baseImg == null) return;
        var rt = btnGo.GetComponent<RectTransform>();
        bool raycast = baseImg.raycastTarget;
        baseImg.raycastTarget = false;

        // ★ v4: 渐变方向修正 — 顶部稍亮、底部稍暗, 让按钮看起来"凸出来"
        var gradGo = new GameObject("Grad", typeof(RectTransform), typeof(RawImage));
        gradGo.transform.SetParent(btnGo.transform, false);
        gradGo.transform.SetAsFirstSibling();
        Stretch(gradGo);
        var tex = MakeGradientTex(64,
            new Color(baseColor.r * 1.05f, baseColor.g * 1.05f, baseColor.b * 1.05f, 1f),
            new Color(baseColor.r * 0.85f, baseColor.g * 0.85f, baseColor.b * 0.85f, 1f));
        gradGo.GetComponent<RawImage>().texture = tex;
        gradGo.GetComponent<RawImage>().raycastTarget = false;

        // ★ v4: 顶部高光 alpha 0.10→0.18, 更明显
        var topHL = GradientRect(btnGo.transform, "TopHL",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(6, -1), new Vector2(-6, 0),
            new Color(accent.r, accent.g, accent.b, 0.18f),
            new Color(accent.r, accent.g, accent.b, 0f), false);
        topHL.transform.SetAsLastSibling();

        // 双层描边：
        var oldOLs = btnGo.GetComponents<Outline>();
        foreach (var ol in oldOLs) Destroy(ol);
        var edge = btnGo.AddComponent<Outline>();
        edge.effectColor = new Color(0, 0, 0, 0.50f);
        edge.effectDistance = new Vector2(1, 1);
        // 外层 accent 发光 alpha 0.28→0.32, 让按钮外发光更明显
        var glow = btnGo.AddComponent<Outline>();
        glow.effectColor = new Color(accent.r, accent.g, accent.b, 0.32f);
        glow.effectDistance = new Vector2(2, 2);

        baseImg.raycastTarget = raycast;
    }

    Text TxtGo(Transform parent, string text, int size, Color col)
    {
        var go = new GameObject("T", typeof(RectTransform), typeof(Text), typeof(Shadow));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = F();
        t.text = LocalizationManager.T(text);
        t.fontSize = size;
        t.color = col;
        t.alignment = TextAnchor.MiddleLeft;
        t.raycastTarget = false;

        // 防超框核心：换行 + 截断 + 自动缩小（小字号不缩小，避免发糊）
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = size > 14;
        t.resizeTextMinSize = Mathf.Max(8, size - 8);
        t.resizeTextMaxSize = size;

        if (col.a > 0.8f)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, 0.4f);
            outline.effectDistance = new Vector2(1, 1);
        }

        return t;
    }

    GameObject Rect(RectTransform parent, Color bg, Vector2 pos, Vector2 size)
    {
        var go = new GameObject("R", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<RectTransform>().anchoredPosition = pos;
        go.GetComponent<RectTransform>().sizeDelta = size;
        go.GetComponent<Image>().color = bg;
        return go;
    }

    // Anchor helpers for non-layout panels
    Vector4 AnchorTop(float offsetX, float height, float topOffset = 0)
    { return new Vector4(offsetX, height, 0, topOffset); }
    Vector4 AnchorBot(float offsetX, float maxY)
    { return new Vector4(offsetX, 0, 0, maxY); }
    Vector4 AnchorStretch(float left, float top, float right, float bottom)
    { return new Vector4(left, top, right, bottom); }

    GameObject Rect(RectTransform parent, Color bg, Vector4 anchor)
    {
        var go = new GameObject("R", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = bg;
        // Simplified: just set sizeDelta
        go.GetComponent<RectTransform>().anchorMin = Vector2.zero;
        go.GetComponent<RectTransform>().anchorMax = Vector2.one;
        go.GetComponent<RectTransform>().offsetMin = Vector2.zero;
        go.GetComponent<RectTransform>().offsetMax = Vector2.zero;
        return go;
    }

    Image Bar(Transform parent, Color fill, Vector2 pos, Vector2 size, out Text valTxt)
    {
        var bg = new GameObject("Bar", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(parent, false);
        bg.GetComponent<RectTransform>().anchoredPosition = pos;
        bg.GetComponent<RectTransform>().sizeDelta = size;
        bg.GetComponent<Image>().color = new Color(0.18f,0.14f,0.25f);

        var fg = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fg.transform.SetParent(bg.transform, false);
        Stretch(fg);
        var img = fg.GetComponent<Image>();
        img.color = fill; img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Horizontal;

        var t = new GameObject("V", typeof(RectTransform), typeof(Text));
        t.transform.SetParent(bg.transform, false);
        Stretch(t);
        valTxt = t.GetComponent<Text>();
        valTxt.font = F(); valTxt.fontSize = 10; valTxt.color = Color.white; valTxt.alignment = TextAnchor.MiddleCenter;
        return img;
    }

    // Overload for anchor-based bars
    Image Bar(Transform parent, Color fill, Vector4 anch, out Text valTxt)
    {
        return Bar(parent, fill, Vector2.zero, new Vector2(200, 16), out valTxt);
    }

    Image ImgChild(Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject("Img", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<RectTransform>().anchoredPosition = pos;
        go.GetComponent<RectTransform>().sizeDelta = size;
        return go.GetComponent<Image>();
    }

    Image ImgAnchored(RectTransform parent, Vector2 ancMin, Vector2 ancMax)
    {
        var go = new GameObject("Img", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<RectTransform>();
        r.anchorMin = ancMin; r.anchorMax = ancMax;
        r.offsetMin = new Vector2(4, 2); r.offsetMax = new Vector2(-4, -2);
        var img = go.GetComponent<Image>();
        img.preserveAspect = true;
        img.color = new Color(1,1,1,0.9f);
        return img;
    }

    Button ActBtn(Transform parent, string label, Color accent, Vector2 pos, Vector2 size, Action act)
    {
        var go = new GameObject("AB", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.GetComponent<RectTransform>().anchoredPosition = pos;
        go.GetComponent<RectTransform>().sizeDelta = size;
        go.GetComponent<Image>().color = BtnBg;
        var t = new GameObject("T", typeof(RectTransform), typeof(Text));
        t.transform.SetParent(go.transform, false); Stretch(t);
        var tx = t.GetComponent<Text>();
        tx.font = F(); tx.text = label; tx.fontSize = 16; tx.color = accent; tx.alignment = TextAnchor.MiddleCenter;
        tx.fontStyle = FontStyle.Bold;
        tx.raycastTarget = false;
        var btn = go.GetComponent<Button>();
        btn.targetGraphic = go.GetComponent<Image>();
        var cols = btn.colors;
        cols.normalColor = BtnBg;
        cols.highlightedColor = Color.Lerp(BtnBg, accent, 0.25f);
        cols.pressedColor = Color.Lerp(BtnBg, Color.black, 0.3f);
        cols.disabledColor = new Color(BtnBg.r * 0.5f, BtnBg.g * 0.5f, BtnBg.b * 0.5f, 0.6f);
        btn.colors = cols;
        btn.onClick.AddListener(() => act?.Invoke());
        go.AddComponent<ButtonPressFeedback>();
        return btn;
    }

    Button CreateCombatButton(Transform parent, string label, Color accent, float anchorMinX, float anchorMinY, float anchorMaxX, float anchorMaxY, Action act = null)
    {
        var go = new GameObject("CB", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(anchorMinX, anchorMinY);
        rt.anchorMax = new Vector2(anchorMaxX, anchorMaxY);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        go.GetComponent<Image>().color = BtnBg;
        var t = new GameObject("T", typeof(RectTransform), typeof(Text));
        t.transform.SetParent(go.transform, false); Stretch(t);
        var tx = t.GetComponent<Text>();
        tx.font = F(); tx.text = label; tx.fontSize = 16; tx.color = accent; tx.alignment = TextAnchor.MiddleCenter;
        tx.fontStyle = FontStyle.Bold;
        tx.raycastTarget = false;
        var btn = go.GetComponent<Button>();
        btn.targetGraphic = go.GetComponent<Image>();
        var cols = btn.colors;
        cols.normalColor = BtnBg;
        cols.highlightedColor = Color.Lerp(BtnBg, accent, 0.25f);
        cols.pressedColor = Color.Lerp(BtnBg, Color.black, 0.3f);
        cols.disabledColor = new Color(BtnBg.r * 0.5f, BtnBg.g * 0.5f, BtnBg.b * 0.5f, 0.6f);
        btn.colors = cols;
        btn.onClick.AddListener(() => act?.Invoke());
        go.AddComponent<ButtonPressFeedback>();
        return btn;
    }

    void HoldBtn(Transform parent, string label, Vector2 pos, float size, Action act)
    {
        var go = new GameObject("HB", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.GetComponent<RectTransform>().anchoredPosition = pos;
        go.GetComponent<RectTransform>().sizeDelta = new Vector2(size, size);
        go.GetComponent<Image>().color = BtnBg;
        var t = new GameObject("T", typeof(RectTransform), typeof(Text));
        t.transform.SetParent(go.transform, false); Stretch(t);
        var tx = t.GetComponent<Text>();
        tx.font = F(); tx.text = label; tx.fontSize = 24; tx.color = Cyan; tx.alignment = TextAnchor.MiddleCenter;
        tx.raycastTarget = false;
        var hold = go.AddComponent<HoldButton>();
        hold.onTrigger = act;
        hold.firstDelay = 0.25f;
        hold.repeatInterval = 0.1f;
    }

    void SetAnchPos(Text t, Vector2 pos)
    {
        if (t) t.GetComponent<RectTransform>().anchoredPosition = pos;
    }

    Text TxtAnchored(RectTransform parent, string text, int fontSize, Color col, Vector2 ancMin, Vector2 ancMax, float padL, float padR)
    {
        var go = new GameObject("T", typeof(RectTransform), typeof(Text), typeof(Outline));
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<RectTransform>();
        r.anchorMin = ancMin; r.anchorMax = ancMax;
        r.offsetMin = new Vector2(padL, 0);
        r.offsetMax = new Vector2(-padR, 0);
        var t = go.GetComponent<Text>();
        t.font = F(); t.text = LocalizationManager.T(text); t.fontSize = fontSize; t.color = col;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;       // Overflow → Wrap，不再超框
        t.verticalOverflow = VerticalWrapMode.Truncate;       // 垂直截断，不超框
        t.resizeTextForBestFit = true;                        // 自动缩小适配
        t.resizeTextMinSize = Mathf.Max(10, fontSize - 10);  // 不低于10px，保证可读
        t.resizeTextMaxSize = fontSize;
        t.raycastTarget = false;
        var outline = go.GetComponent<Outline>();
        outline.effectColor = new Color(0.05f, 0.02f, 0.10f, 0.55f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        return t;
    }

    Image BarAnchored(RectTransform parent, Color fill, Vector2 ancMin, Vector2 ancMax, out Text valTxt, bool enemy = false)
    {
        var bgGo = new GameObject("BarBg", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(parent, false);
        var bgR = bgGo.GetComponent<RectTransform>();
        bgR.anchorMin = ancMin; bgR.anchorMax = ancMax;
        bgR.offsetMin = Vector2.zero; bgR.offsetMax = Vector2.zero;
        // ★ 描边质感: 底框用填充色的暗色同系版 — fill 3px 内缩露出的边缘即成 1px 描边
        var bgImg = bgGo.GetComponent<Image>();
        bgImg.color = enemy
            ? new Color(0.17f, 0.05f, 0.08f, 0.95f)   // 敌方: 暗红描边底
            : new Color(0.04f, 0.12f, 0.11f, 0.95f);  // 玩家: teal 暗描边底
        // ★ 精品化: 圆角血条底框 — 告别直角硬边
        bgImg.sprite = RoundedSprite;
        bgImg.type = Image.Type.Sliced;

        var fgGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fgGo.transform.SetParent(bgGo.transform, false);
        var fgR = fgGo.GetComponent<RectTransform>();
        fgR.anchorMin = new Vector2(0, 0);
        fgR.anchorMax = new Vector2(1, 1);
        fgR.offsetMin = new Vector2(3, 3);
        fgR.offsetMax = new Vector2(-3, -3);
        var img = fgGo.GetComponent<Image>();
        img.color = fill;
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)Image.OriginHorizontal.Left;
        // ★ 精品化: 渐变填充纹理 (顶部受光) — 血条有圆柱立体感, 不再平涂
        if (PanelSprite != null)
        {
            img.sprite = PanelSprite;
        }
        // ★ 真机修复: GradientHealthBar shader 在部分移动端 GPU 渲染异常 → 血条整条发白
        //   回归 UGUI 原生 Filled Image — 三档变色由 SyncCombat 的 fillAmount 分支处理, 100% 兼容

        var tGo = new GameObject("V", typeof(RectTransform), typeof(Text), typeof(Outline), typeof(UnityEngine.UI.Shadow));
        tGo.transform.SetParent(bgGo.transform, false);
        var tR = tGo.GetComponent<RectTransform>();
        tR.anchorMin = new Vector2(0, 0);
        tR.anchorMax = new Vector2(1, 1);
        tR.offsetMin = Vector2.zero;
        tR.offsetMax = Vector2.zero;
        valTxt = tGo.GetComponent<Text>();
        valTxt.font = F(); 
        valTxt.fontSize = 14; 
        valTxt.color = new Color(1f, 1f, 1f); 
        valTxt.alignment = TextAnchor.MiddleCenter;
        valTxt.fontStyle = FontStyle.Bold;
        valTxt.raycastTarget = false;
        valTxt.supportRichText = true;
        
        var outline = tGo.GetComponent<Outline>();
        outline.effectColor = new Color(0.05f, 0.02f, 0.10f, 0.55f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        // HP 数字发光 Shadow — 玩家 accent 青, 敌人 警示红
        var hpShadow = tGo.GetComponent<UnityEngine.UI.Shadow>();
        hpShadow.effectColor = enemy
            ? ParasiteTowerColorScheme.TextCriticalGlow
            : ParasiteTowerColorScheme.TextBrightGlow;
        hpShadow.effectDistance = new Vector2(1.5f, 1.5f);
        
        tGo.transform.SetAsLastSibling();
        
        return img;
    }

    // ═══════════════════════════════════════════════════════
    // 标准化 UI Builder 方法
    // ═══════════════════════════════════════════════════════

    // 分区标题：16pt bold + 可选右侧计数徽章
    Text SectionHeader(VerticalLayoutGroup parent, string text, Color color, string badge = null)
    {
        var row = new GameObject("SH", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        row.transform.SetParent(parent.transform, false);
        row.GetComponent<LayoutElement>().preferredHeight = 26;
        var hl = row.GetComponent<HorizontalLayoutGroup>();
        hl.spacing = 6; hl.childAlignment = TextAnchor.MiddleLeft;
        hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;

        var title = TxtGo(row.transform, text, 16, color);
        title.fontStyle = FontStyle.Bold;
        title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

        if (!string.IsNullOrEmpty(badge))
        {
            var b = TxtGo(row.transform, badge, 12, Dim);
            b.gameObject.AddComponent<LayoutElement>().preferredWidth = 50;
            b.alignment = TextAnchor.MiddleRight;
        }
        return title;
    }

    // 小标签：11pt，默认 MutedPurp
    Text Label(VerticalLayoutGroup parent, string text, Color? color = null, int fontSize = 11, int height = 16)
    {
        return Txt(parent, text, fontSize, color ?? MutedPurp, height).GetComponent<Text>();
    }

    // 分区分割线：SepLine + 居中文字 + SepLine
    void SectionDivider(VerticalLayoutGroup parent, string text, Color color)
    {
        Spacer(parent, SpaceSmall);
        var row = new GameObject("SD", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        row.transform.SetParent(parent.transform, false);
        row.GetComponent<LayoutElement>().preferredHeight = 20;
        var hl = row.GetComponent<HorizontalLayoutGroup>();
        hl.spacing = 8; hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;

        var lineL = new GameObject("L", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        lineL.transform.SetParent(row.transform, false);
        lineL.GetComponent<Image>().color = new Color(color.r, color.g, color.b, 0.25f);
        lineL.GetComponent<LayoutElement>().flexibleWidth = 1;
        lineL.GetComponent<LayoutElement>().preferredHeight = 1;

        var t = TxtGo(row.transform, text, 13, color);
        t.alignment = TextAnchor.MiddleCenter;

        var lineR = new GameObject("R", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        lineR.transform.SetParent(row.transform, false);
        lineR.GetComponent<Image>().color = new Color(color.r, color.g, color.b, 0.25f);
        lineR.GetComponent<LayoutElement>().flexibleWidth = 1;
        lineR.GetComponent<LayoutElement>().preferredHeight = 1;
    }

    // 主按钮：深青背景 + Cyan 文字 + outline 发光
    GameObject PrimaryBtn(Transform parent, string label, int fontSize = 16, int height = 56)
    {
        var go = new GameObject("PriBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = height;
        var img = go.GetComponent<Image>();
        img.color = ParasiteTowerColorScheme.GlowAccent;
        img.raycastTarget = true;
        var btn = go.GetComponent<Button>() ?? go.AddComponent<Button>();
        btn.targetGraphic = img;
        var cb = btn.colors;
        cb.normalColor = img.color;
        cb.highlightedColor = new Color(0.08f, 0.24f, 0.20f, 1f);
        cb.pressedColor = new Color(0.04f, 0.12f, 0.10f, 1f);
        cb.disabledColor = ParasiteTowerColorScheme.NearBlack;
        btn.colors = cb;
        // 视觉增强：渐变底 + 顶部高光 + 双层描边
        EnhanceButton(go, Cyan, img.color);
        go.AddComponent<ButtonPressFeedback>();
        var txt = TxtGo(go.transform, label, fontSize, Cyan);
        txt.fontStyle = FontStyle.Bold;
        txt.alignment = TextAnchor.MiddleCenter;
        Stretch(txt.gameObject);
        return go;
    }

    // 次按钮：透明背景 + accent 色 outline
    GameObject SecondaryBtn(Transform parent, string label, Color accent, int fontSize = 14, int height = 44)
    {
        var go = new GameObject("SecBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = height;
        var img = go.GetComponent<Image>();
        img.color = new Color(0.08f, 0.06f, 0.12f, 0.35f);
        img.raycastTarget = true;
        var btn = go.GetComponent<Button>() ?? go.AddComponent<Button>();
        btn.targetGraphic = img;
        var cb = btn.colors;
        cb.normalColor = img.color;
        cb.highlightedColor = new Color(accent.r * 0.18f, accent.g * 0.18f, accent.b * 0.18f, 0.65f);
        cb.pressedColor = new Color(0.10f, 0.12f, 0.20f, 0.92f);
        btn.colors = cb;
        EnhanceButton(go, accent, img.color);
        go.AddComponent<ButtonPressFeedback>();
        var txt = TxtGo(go.transform, label, fontSize, accent);
        txt.alignment = TextAnchor.MiddleCenter;
        Stretch(txt.gameObject);
        return go;
    }

    // 危险按钮：暗红背景 + SoftRed 文字
    GameObject DangerBtn(Transform parent, string label, int fontSize = 14, int height = 44)
    {
        var go = new GameObject("DanBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = height;
        var img = go.GetComponent<Image>();
        img.color = new Color(0.15f, 0.05f, 0.05f, 0.9f);
        img.raycastTarget = true;
        var btn = go.GetComponent<Button>() ?? go.AddComponent<Button>();
        btn.targetGraphic = img;
        var cb = btn.colors;
        cb.normalColor = img.color;
        cb.highlightedColor = new Color(0.24f, 0.09f, 0.09f, 1f);
        cb.pressedColor = new Color(0.10f, 0.03f, 0.03f, 1f);
        btn.colors = cb;
        EnhanceButton(go, SoftRed, img.color);
        go.AddComponent<ButtonPressFeedback>();
        var txt = TxtGo(go.transform, label, fontSize, SoftRed);
        txt.alignment = TextAnchor.MiddleCenter;
        Stretch(txt.gameObject);
        return go;
    }

    // 信息卡片：CardGo + AddVL
    (GameObject card, VerticalLayoutGroup vl) InfoCard(Transform parent, Color bg, int height = 70)
    {
        var card = CardGo(parent, bg, height);
        var vl = AddVL(card, 10, 4);
        return (card, vl);
    }

    // 可点击卡片：附加 Button + targetGraphic
    (GameObject card, VerticalLayoutGroup vl) ClickCard(Transform parent, Color bg, int height = 70)
    {
        var card = CardGo(parent, bg, height);
        var vl = AddVL(card, 10, 4);
        var btn = card.AddComponent<Button>();
        btn.targetGraphic = card.GetComponent<Image>();
        return (card, vl);
    }

    // 列表行：HorizontalLayoutGroup
    GameObject ListRow(Transform parent, int height = 24)
    {
        var row = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        row.transform.SetParent(parent, false);
        row.GetComponent<LayoutElement>().preferredHeight = height;
        var hl = row.GetComponent<HorizontalLayoutGroup>();
        hl.spacing = 4; hl.childAlignment = TextAnchor.MiddleLeft;
        hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
        return row;
    }

    // Tab 按钮
    GameObject TabBtn(Transform parent, string label, bool active, Color activeColor, Color? activeBg = null, float width = 0, int fontSize = 12)
    {
        var go = new GameObject("Tab", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        var le = go.GetComponent<LayoutElement>();
        if (width > 0) le.preferredWidth = width;
        else le.flexibleWidth = 1;
        le.preferredHeight = 32;
        var img = go.GetComponent<Image>();
        var ol = go.GetComponent<Outline>();
        var btn = go.GetComponent<Button>() ?? go.AddComponent<Button>();
        btn.targetGraphic = img;
        if (active)
        {
            img.color = activeBg ?? new Color(activeColor.r * 0.15f, activeColor.g * 0.15f, activeColor.b * 0.15f, 0.9f);
            ol.effectColor = new Color(activeColor.r, activeColor.g, activeColor.b, 0.5f);
            ol.effectDistance = new Vector2(1, 1);
        }
        else
        {
            img.color = DarkItemBg;
            ol.effectColor = new Color(0.3f, 0.3f, 0.4f, 0.2f);
            ol.effectDistance = new Vector2(1, 1);
        }
        var txt = TxtGo(go.transform, label, fontSize, active ? activeColor : SlateText);
        if (active) txt.fontStyle = FontStyle.Bold;
        txt.alignment = TextAnchor.MiddleCenter;
        Stretch(txt.gameObject);
        return go;
    }

    string GetZoneName(int zone)
    {
        switch (zone)
        {
            case 1: return "入口通道";
            case 2: return "生物实验室";
            case 3: return "污染核心";
            case 4: return "数据中心";
            case 5: return "中枢控制";
            default: return $"区域{zone}";
        }
    }

    void LoadIcon(Image img, string id, ThemedIconDisplay.IconTier tier = ThemedIconDisplay.IconTier.Normal)
    {
        if (!img) return;
        string cleanId = id;
        if (cleanId.Contains(" ")) cleanId = cleanId.Substring(cleanId.LastIndexOf(' ') + 1);

        if (_spriteCache.TryGetValue(cleanId, out var spr) && spr != null)
        {
            img.sprite = spr;
            img.color = Color.white;
            var themed = img.GetComponent<ThemedIconDisplay>() ?? img.gameObject.AddComponent<ThemedIconDisplay>();
            if (cleanId.StartsWith("c_"))
                tier = ThemedIconDisplay.IconTier.Class;
            themed.Configure(tier);
            return;
        }

        var tex = LoadTex("Icons/Monsters/" + cleanId);
        if (!tex) tex = LoadTex("Icons/Classes/" + cleanId);
        if (tex)
        {
            spr = Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            _spriteCache[cleanId] = spr;
        }
        else
        {
            var fallbackKey = "fallback_" + cleanId;
            if (_spriteCache.TryGetValue(fallbackKey, out spr) && spr != null)
            {
                _spriteCache[cleanId] = spr;
                img.sprite = spr;
                img.color = Color.white;
                var themed = img.GetComponent<ThemedIconDisplay>() ?? img.gameObject.AddComponent<ThemedIconDisplay>();
                if (cleanId.StartsWith("c_"))
                    tier = ThemedIconDisplay.IconTier.Class;
                themed.Configure(tier);
                return;
            }
            spr = CreateFallbackIcon(cleanId);
            _spriteCache[fallbackKey] = spr;
            _spriteCache[cleanId] = spr;
        }

        if (spr != null)
        {
            img.sprite = spr;
            img.color = Color.white;
            var themed = img.GetComponent<ThemedIconDisplay>() ?? img.gameObject.AddComponent<ThemedIconDisplay>();
            if (cleanId.StartsWith("c_"))
                tier = ThemedIconDisplay.IconTier.Class;
            themed.Configure(tier);
        }
    }

}