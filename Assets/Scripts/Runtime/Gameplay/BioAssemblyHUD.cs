using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BioAssembly;

/// <summary>
/// 生物拼装 HUD —— 战斗界面 5 槽横排显示拼装状态
/// 每个槽: 顶部槽名 → 中部 icon → 中下 stats → 底部来源
/// 独立 Canvas (sortingOrder=1000), 不与 CanvasUIManager 共享
/// </summary>
public class BioAssemblyHUD : MonoBehaviour
{
    public static BioAssemblyHUD Instance { get; private set; }

    // ===== 配置 =====
    const float AnchoredX = 0f;
    const float AnchoredY = 42f;   // Canvas 底部 42px — 和 CanvasUIManager.Combat 按钮区对齐

    [Header("污染阈值 (和 BioAssemblySystem 一致)")]
    // ★ Chaos 抖动阈值大幅拉高 — 之前 30/60 太低, 玩家很早就看到抖, 体验差
    // 改到 80/95: pollution < 80% 底部完全安静, ≥80% 才弱抖, ≥95% 才剧烈
    public float chaosStartPollution = 80f;
    public float chaosActivePollution = 95f;

    // ===== 运行时 =====
    RectTransform _rootRT;
    float _slotW;       // 动态计算的 slot 宽度 (canvas 实际宽 → 等比缩放)
    float _slotGap;     // slot 间 gap
    float _slotBottomY; // slot 底距 root 底
    readonly RectTransform[] _slotRTs = new RectTransform[5];
    readonly Image[] _slotImgs = new Image[5];
    readonly Image[] _slotOutlines = new Image[5];
    readonly Image[] _slotAccents = new Image[5];   // 顶部彩色标签条
    static Sprite _roundSprite;                     // 运行时生成的圆角九宫格 sprite
    static Sprite _sheenSprite;                     // 上亮下透明的柔光 sprite
    readonly Text[] _slotIcons = new Text[5];
    readonly Image[] _slotIconBgs = new Image[5];   // icon 底色圆角方块 — 有器官时显示 tag 色半透明
    readonly Text[] _slotNames = new Text[5];         // 器官 displayName (犬首/兽骨) — 白色 + Outline 描边防模糊
    readonly Text[] _slotSlotLabels = new Text[5];    // 槽位名 (头/躯干/...)
    readonly RectTransform[] _slotTagBadges = new RectTransform[5];  // comboTag 徽章
    readonly Text[] _slotTagBadgeTxts = new Text[5];
    readonly Text[] _slotChaosMarks = new Text[5];
    public RectTransform SlotRowContainer => _slotRTs.Length > 0 ? _slotRTs[0]?.parent as RectTransform : null;

    RectTransform _comboBarRT;
    public RectTransform ComboBarRT => _comboBarRT;
    Text _comboBarText;
    Image _comboBarBg;
    // 已装器官胶囊 — 只显示"已装配的部位", 缺的部位不显示
    readonly RectTransform[] _comboPillRTs = new RectTransform[5];
    readonly Image[] _comboPillBgs = new Image[5];
    readonly Image[] _comboPillInners = new Image[5];
    readonly Text[] _comboPillTxts = new Text[5];
    Image _comboProgressFill;
    RectTransform _comboIconsRow;

    CanvasGroup _cg;
    Font _font;
    Canvas _canvas;

    /// <summary>外部强制刷新 — QTE 结束 / 器官安装完调用</summary>
    public void ForceRefresh()
    {
        RefreshAll();
    }

    Coroutine _updateLoop;

    // 抖动用
    float[] _chaosTimers = new float[5];
    float _chaosActiveTimer;
    bool _eventsHooked;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        gameObject.name = "BioAssemblyHUD";
    }

    bool _built;

    void Start()
    {
        var gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnGameStateChanged += HandleGameStateChanged;
            HandleGameStateChanged(gm.CurrentState);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    void OnDisable()
    {
        if (_updateLoop != null) { StopCoroutine(_updateLoop); _updateLoop = null; }
    }

    void OnDestroy()
    {
        var gm = GameManager.Instance;
        if (gm != null) gm.OnGameStateChanged -= HandleGameStateChanged;

        var bas = BioAssemblySystem.Instance;
        if (bas != null)
        {
            bas.OnOrganChanged -= HandleOrganChanged;
            bas.OnComboBatchTriggered -= HandleComboBatch;
            bas.OnOrganChaos -= HandleOrganChaos;
            bas.OnChaosFusion -= HandleChaosFusion;
            bas.OnBodyComplete -= HandleBodyComplete;
        }

        if (_canvas != null)
        {
            var canvasGo = _canvas.gameObject;
            if (canvasGo != null && canvasGo.name.Contains("BioAssemblyHUD_Canvas"))
                Destroy(canvasGo);
        }
        Instance = null;
    }

    void HandleGameStateChanged(GameManager.GameState state)
    {
        try
        {
            bool show = state == GameManager.GameState.Combat
                     || state == GameManager.GameState.Paused;

            if (show)
            {
                // ★ 强制每次都重建 —— 旧参数可能已构建过
                if (_rootRT != null) Destroy(_rootRT.gameObject);
                _rootRT = null; _built = false;
                BuildHUD();
                if (!_eventsHooked) { HookEvents(); _eventsHooked = true; }
                if (_updateLoop == null) _updateLoop = StartCoroutine(UpdateLoop());
                if (_rootRT != null) _rootRT.gameObject.SetActive(true);
                RefreshAll();
                LogHelper.Debug($"[BioAssemblyHUD] Built: AnchoredY={AnchoredY}, rootH={_rootRT?.sizeDelta.y}, comboBar=top(按钮下方)");
            }
            else
            {
                if (_rootRT != null) _rootRT.gameObject.SetActive(false);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[BioAssemblyHUD] HandleGameStateChanged 异常: {e.Message}\n{e.StackTrace}");
        }
    }

    void HookEvents()
    {
        var bas = BioAssemblySystem.Instance;
        if (bas == null) return;
        bas.OnOrganChanged += HandleOrganChanged;
        bas.OnComboBatchTriggered += HandleComboBatch;
        bas.OnOrganChaos += HandleOrganChaos;
        bas.OnChaosFusion += HandleChaosFusion;
        bas.OnBodyComplete += HandleBodyComplete;
    }

    IEnumerator UpdateLoop()
    {
        // ★ v4 终极保险: 污染 < chaosStartPollution 时直接跳过所有工作, 不做任何 SetActive/color/position 变更
        // 彻底杜绝"污染0%也在闪"的问题
        var wait = new WaitForSeconds(0.1f);  // 0.05→0.1f 降频, 不浪费 CPU
        float t = 0f;
        while (this != null && enabled)
        {
            t += 0.1f;
            float p = GetPollution();
            
            // ★ 污染阈值以下: 完全安静, 不碰任何 slot position / outline / color
            if (p < chaosStartPollution)
            {
                yield return wait;
                continue;
            }
            
            try { UpdateChaosVisuals(); }
            catch (System.Exception e) { LogHelper.Warn($"[BioAssemblyHUD] UpdateLoop chaos: {e.Message}"); }
            try { UpdateSlotBreathing(t); }
            catch (System.Exception e) { LogHelper.Warn($"[BioAssemblyHUD] UpdateLoop breath: {e.Message}"); }
            yield return wait;
        }
        _updateLoop = null;
    }

    /// <summary>器官槽呼吸脉动 — 暂时关闭, 用户反馈污染0%也闪得慌</summary>
    void UpdateSlotBreathing(float t)
    {
        // 已禁用: 呼吸脉动 alpha 0.32↔0.58 会让底部持续闪, 用户视觉体验差
        // 污染 tier 视觉提示改由状态条颜色渐变承担, 不需要常驻呼吸
        return;
    }

    // ==================== 构建 ====================

    void BuildHUD()
    {
        // ★ 直接用 CanvasUIManager 的根 Canvas, 不要 GetComponentInChildren (可能拿到子 Canvas 导致尺寸错误)
        Canvas canvas = null;
        var uiMgr = CanvasUIManager.Instance;
        if (uiMgr != null)
        {
            canvas = uiMgr.Canvas;
            if (canvas == null) canvas = uiMgr.GetComponentInChildren<Canvas>();
        }
        if (canvas == null)
        {
            var canvasGo = new GameObject("BioAssemblyHUD_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(540, 960);
            scaler.matchWidthOrHeight = 0.5f;
        }
        // ★★★ 字体获取 — 强制永不为 null, 否则后面所有 Text 都崩 ★★★
        _font = GetFontRobust();
        LogHelper.Debug($"[BioAssemblyHUD.BuildHUD] font={(_font != null ? _font.name : "NULL!")}");
        _canvas = canvas;

        // ★ root 宽度 = Canvas 实际宽度 — 硬编码 540 可能因 SafeArea/Scaler 被裁
        var canvasRT = canvas.GetComponent<RectTransform>();
        float rootW = canvasRT != null ? canvasRT.rect.width : 540f;
        // ★ Canvas 尚未布局时 rect.width 可能是 0/负数 → 兜底成设计宽度, 否则 slotW 变负数导致全部不可见
        if (rootW < 100f) rootW = 540f;
        // ★ slot 等比缩放 — 5 槽 + 4 gap 填满 root 宽
        const float Gap = 10f;
        float slotW = Mathf.Floor((rootW - 4 * Gap) / 5f);  // 约 104 (540 canvas) 或 96 (500 canvas)
        slotW = Mathf.Max(40f, slotW);
        float slotH = slotW;  // 正方形

        // ★ y 布局: rootH = 底pad(slotBottomPad) + slotH + gap(slotToComboGap) + comboBarH + 顶pad(topPad)
        const float slotBottomPad = 4f;
        const float slotToComboGap = 2f;
        const float comboBarH = 30f;
        const float topPad = 0f;
        float RootH = slotBottomPad + slotH + slotToComboGap + comboBarH + topPad;  // ≈ 136
        float slotTopY = slotBottomPad + slotH;           // slot 顶距 root 底
        float comboBarBottomY = slotTopY + slotToComboGap; // ComboBar 底距 root 底
        float comboBarTopY = comboBarBottomY + comboBarH;  // ComboBar 顶距 root 底
        float SlotBottomY = slotBottomPad;                 // slot 底距 root 底

        // ★ 存字段 — 抖动方法要用
        _slotW = slotW;
        _slotGap = Gap;
        _slotBottomY = SlotBottomY;

        // Root — 底部中间锚定
        var rootGo = new GameObject("BioAssemblyHUD", typeof(RectTransform));
        rootGo.transform.SetParent(_canvas.transform, false);
        _rootRT = rootGo.GetComponent<RectTransform>();
        _rootRT.anchorMin = new Vector2(0.5f, 0f);
        _rootRT.anchorMax = new Vector2(0.5f, 0f);
        _rootRT.pivot = new Vector2(0.5f, 0f);
        _rootRT.sizeDelta = new Vector2(rootW, RootH);
        _rootRT.anchoredPosition = new Vector2(AnchoredX, AnchoredY);

        _cg = rootGo.AddComponent<CanvasGroup>();
        _cg.alpha = 1f;

        LogHelper.Debug($"[BioAssemblyHUD.BuildHUD] canvasW={rootW}, slotW={slotW}, gap={Gap}, 5slot+4gap={5*slotW+4*Gap}");

        // 5 槽 — offsetMin/Max 绝对定位
        var partSlots = new[] { PartSlot.Head, PartSlot.Torso, PartSlot.ArmL, PartSlot.ArmR, PartSlot.Legs };
        string[] slotNames = { "头", "躯干", "左臂", "右臂", "腿" };
        for (int i = 0; i < 5; i++)
        {
            float x = i * (slotW + Gap);

            var slotGo = new GameObject("Slot_" + partSlots[i], typeof(RectTransform));
            slotGo.AddComponent<Image>();
            slotGo.transform.SetParent(_rootRT, false);
            var rt = slotGo.GetComponent<RectTransform>();
            // 绝对定位: 锚点(0,0), offsetMin=slot左下, offsetMax=slot右上
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.offsetMin = new Vector2(x, SlotBottomY);
            rt.offsetMax = new Vector2(x + slotW, SlotBottomY + slotH);

            var img = slotGo.GetComponent<Image>();
            img.sprite = RoundSprite();
            img.type = Image.Type.Sliced;
            img.color = new Color(0.16f, 0.30f, 0.33f, 0.95f);   // 外框(描边色)
            _slotImgs[i] = img;
            _slotRTs[i] = rt;

            // 内层填充 — 比外框内缩 2px, 形成 2px 描边
            var olGo = new GameObject("Inner", typeof(RectTransform));
            olGo.AddComponent<Image>();
            olGo.transform.SetParent(slotGo.transform, false);
            var olRT = olGo.GetComponent<RectTransform>();
            olRT.anchorMin = Vector2.zero; olRT.anchorMax = Vector2.one;
            olRT.offsetMin = new Vector2(2, 2); olRT.offsetMax = new Vector2(-2, -2);
            var olImg = olGo.GetComponent<Image>();
            olImg.sprite = RoundSprite();
            olImg.type = Image.Type.Sliced;
            olImg.color = new Color(0.07f, 0.09f, 0.15f, 0.98f);
            olImg.raycastTarget = false;
            _slotOutlines[i] = olImg;

            // 顶部彩色标签条 — 有器官时显示 tag 色
            var acGo = new GameObject("Accent", typeof(RectTransform));
            acGo.AddComponent<Image>();
            acGo.transform.SetParent(slotGo.transform, false);
            var acRT = acGo.GetComponent<RectTransform>();
            acRT.anchorMin = new Vector2(0f, 1f); acRT.anchorMax = new Vector2(1f, 1f);
            acRT.pivot = new Vector2(0.5f, 1f);
            acRT.offsetMin = new Vector2(8f, -6f);
            acRT.offsetMax = new Vector2(-8f, -2f);
            var acImg = acGo.GetComponent<Image>();
            acImg.sprite = RoundSprite();
            acImg.type = Image.Type.Simple;
            acImg.color = new Color(0.3f, 0.6f, 0.6f, 0.8f);
            acImg.raycastTarget = false;
            _slotAccents[i] = acImg;

            // —— icon 底色圆角方块（tag 色半透明, 让 icon 像符文印记而非裸字）——
            var iconBgGo = new GameObject("IconBg", typeof(RectTransform));
            iconBgGo.AddComponent<Image>();
            iconBgGo.transform.SetParent(slotGo.transform, false);
            var iconBgRT = iconBgGo.GetComponent<RectTransform>();
            iconBgRT.anchorMin = iconBgRT.anchorMax = new Vector2(0.5f, 1f);
            iconBgRT.pivot = new Vector2(0.5f, 1f);
            iconBgRT.sizeDelta = new Vector2(slotW - slotW * 0.14f, slotH * 0.44f);
            iconBgRT.anchoredPosition = new Vector2(0, -slotH * 0.11f);
            var iconBgImg = iconBgGo.GetComponent<Image>();
            iconBgImg.sprite = RoundSprite();
            iconBgImg.type = Image.Type.Sliced;
            iconBgImg.color = new Color(0.2f, 0.25f, 0.3f, 0.3f);  // 空槽时暗色占位
            iconBgImg.raycastTarget = false;
            _slotIconBgs[i] = iconBgImg;

            // —— icon 文字 ——
            var iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.AddComponent<Text>();
            iconGo.transform.SetParent(slotGo.transform, false);
            var iconRT = iconGo.GetComponent<RectTransform>();
            iconRT.anchorMin = iconRT.anchorMax = new Vector2(0.5f, 1f);
            iconRT.pivot = new Vector2(0.5f, 1f);
            iconRT.sizeDelta = new Vector2(slotW - slotW * 0.12f, slotH * 0.42f);
            iconRT.anchoredPosition = new Vector2(0, -slotH * 0.10f);
            var iconTxt = iconGo.GetComponent<Text>();
            if (iconTxt == null) { UnityEngine.Debug.LogError($"[BioAssemblyHUD] iconTxt is NULL! slot idx=299"); continue; }
            // ★ 字号微放大 0.34→0.36, 让单字符文有力量感
            iconTxt.font = _font; iconTxt.fontSize = Mathf.RoundToInt(slotW * 0.36f);
            iconTxt.color = Color.white;
            iconTxt.alignment = TextAnchor.MiddleCenter; iconTxt.raycastTarget = false;
            _slotIcons[i] = iconTxt;

            // ★ 4 方向全包围 Outline 描边 —— 比单方向 Outline 或 Shadow 更能让字有硬边
            // 单方向 Outline 只是"偏移阴影"，4 个方向小偏移 (distance=1) 模拟真正的全方向描边
            var outlineColor = new Color(0, 0, 0, 0.92f);
            UnityEngine.UI.Outline MakeOutline(Vector2 dir)
            {
                var o = iconGo.AddComponent<UnityEngine.UI.Outline>();
                o.effectDistance = dir;
                o.effectColor = outlineColor;
                return o;
            }
            MakeOutline(new Vector2( 1f,  0f));  // 右
            MakeOutline(new Vector2(-1f,  0f));  // 左
            MakeOutline(new Vector2( 0f,  1f));  // 上
            MakeOutline(new Vector2( 0f, -1f));  // 下

            // —— 器官名 displayName ——
            var nameGo = new GameObject("OrganName", typeof(RectTransform));
            nameGo.AddComponent<Text>();
            nameGo.transform.SetParent(slotGo.transform, false);
            var nRT = nameGo.GetComponent<RectTransform>();
            nRT.anchorMin = nRT.anchorMax = new Vector2(0.5f, 0f);
            nRT.pivot = new Vector2(0.5f, 0f);
            nRT.sizeDelta = new Vector2(slotW - slotW * 0.08f, slotH * 0.19f);
            nRT.anchoredPosition = new Vector2(0, slotH * 0.21f);
            var nTxt = nameGo.GetComponent<Text>();
            if (nTxt == null) { UnityEngine.Debug.LogError($"[BioAssemblyHUD] nTxt is NULL! slot idx=319"); continue; }
            nTxt.font = _font;
            nTxt.fontSize = Mathf.Max(10, Mathf.RoundToInt(slotW * 0.13f));
            nTxt.color = new Color(0.95f, 0.95f, 1f, 1f);
            nTxt.alignment = TextAnchor.MiddleCenter; nTxt.raycastTarget = false;
            nTxt.text = "";
            // BestFit 会按最大字号栅格化再缩放 → 小字号发糊, 这里固定整数磅值
            nTxt.resizeTextForBestFit = false;
            nTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            nTxt.verticalOverflow = VerticalWrapMode.Overflow;
            _slotNames[i] = nTxt;
            nameGo.AddComponent<UnityEngine.UI.Outline>().effectDistance = new Vector2(1f, -1f);

            // —— 槽位名 ——
            var slotLabelGo = new GameObject("SlotLabel", typeof(RectTransform));
            slotLabelGo.AddComponent<Text>();
            slotLabelGo.transform.SetParent(slotGo.transform, false);
            var sRT = slotLabelGo.GetComponent<RectTransform>();
            sRT.anchorMin = sRT.anchorMax = new Vector2(0.5f, 0f);
            sRT.pivot = new Vector2(0.5f, 0f);
            sRT.sizeDelta = new Vector2(slotW, slotH * 0.17f);
            sRT.anchoredPosition = new Vector2(0, slotH * 0.02f);
            var sTxt = slotLabelGo.GetComponent<Text>();
            if (sTxt == null) { UnityEngine.Debug.LogError($"[BioAssemblyHUD] sTxt is NULL! slot idx=339"); continue; }
            sTxt.font = _font; sTxt.fontSize = Mathf.RoundToInt(slotW * 0.12f);
            sTxt.color = new Color(0.58f, 0.66f, 0.78f, 0.95f);
            sTxt.alignment = TextAnchor.MiddleCenter; sTxt.raycastTarget = false;
            sTxt.text = slotNames[i];
            _slotSlotLabels[i] = sTxt;

            // —— comboTag 徽章 ——
            // ★ Unity 的 Graphic 带 [DisallowMultipleComponent], 同一个 GameObject 上
            //   不能同时挂 Image 和 Text — AddComponent<Text>() 会静默失败返回 null。
            //   所以底色 Image 留在 badgeGo, 文字放到子节点。
            var badgeGo = new GameObject("TagBadge", typeof(RectTransform));
            badgeGo.transform.SetParent(slotGo.transform, false);
            var bRT = badgeGo.GetComponent<RectTransform>();
            bRT.anchorMin = new Vector2(0, 1f); bRT.anchorMax = new Vector2(0, 1f);
            bRT.pivot = new Vector2(0, 1f);
            bRT.sizeDelta = new Vector2(slotW * 0.20f, slotW * 0.18f);
            bRT.anchoredPosition = new Vector2(slotW * 0.06f, -slotW * 0.13f);
            var bImg = badgeGo.AddComponent<Image>();
            bImg.color = new Color(0, 0, 0, 0.5f);
            bImg.raycastTarget = false;

            var bTxtGo = new GameObject("T", typeof(RectTransform));
            bTxtGo.transform.SetParent(badgeGo.transform, false);
            var bTxtRT = bTxtGo.GetComponent<RectTransform>();
            bTxtRT.anchorMin = Vector2.zero; bTxtRT.anchorMax = Vector2.one;
            bTxtRT.offsetMin = Vector2.zero; bTxtRT.offsetMax = Vector2.zero;
            var bTxt = bTxtGo.AddComponent<Text>();
            bTxt.font = _font; bTxt.fontSize = Mathf.Max(8, Mathf.RoundToInt(slotW * 0.11f));
            bTxt.color = new Color(1, 1, 1, 1f);
            bTxt.alignment = TextAnchor.MiddleCenter; bTxt.raycastTarget = false;
            bTxt.text = "";
            badgeGo.SetActive(false);
            _slotTagBadges[i] = bRT;
            _slotTagBadgeTxts[i] = bTxt;

            // —— 失控标记 ——
            var chaosGo = new GameObject("Chaos", typeof(RectTransform));
            chaosGo.AddComponent<Text>();
            chaosGo.transform.SetParent(slotGo.transform, false);
            var cRT = chaosGo.GetComponent<RectTransform>();
            cRT.anchorMin = new Vector2(1f, 1f); cRT.anchorMax = new Vector2(1f, 1f);
            cRT.pivot = new Vector2(1f, 1f);
            cRT.sizeDelta = new Vector2(slotW * 0.22f, slotW * 0.22f);
            cRT.anchoredPosition = new Vector2(-slotW * 0.05f, -slotW * 0.12f);
            var cTxt = chaosGo.GetComponent<Text>();
            if (cTxt == null) { UnityEngine.Debug.LogError($"[BioAssemblyHUD] cTxt is NULL! slot idx=378"); continue; }
            cTxt.font = _font; cTxt.fontSize = Mathf.RoundToInt(slotW * 0.16f);
            cTxt.color = new Color(1f, 0.3f, 0.3f, 0.9f);
            cTxt.alignment = TextAnchor.MiddleCenter; cTxt.raycastTarget = false;
            cTxt.text = "⚠";
            chaosGo.SetActive(false);
            _slotChaosMarks[i] = cTxt;
        }

        // ===== Combo 条 — root 顶部 =====
        var cbGo = new GameObject("ComboBar", typeof(RectTransform));
        cbGo.AddComponent<Image>();
        cbGo.transform.SetParent(_rootRT, false);
        _comboBarRT = cbGo.GetComponent<RectTransform>();
        _comboBarRT.anchorMin = Vector2.zero;
        _comboBarRT.anchorMax = Vector2.one;
        // ★ anchorMin=(0,0) anchorMax=(1,1) 时:
        //   offsetMin.y = 相对父节点"底边"的距离
        //   offsetMax.y = 相对父节点"顶边"的距离 (负值=向内)
        float xPad = 4f;
        _comboBarRT.offsetMin = new Vector2(xPad, comboBarBottomY);   // 底: root 底往上 comboBarBottomY
        _comboBarRT.offsetMax = new Vector2(-xPad, -topPad);          // 顶: root 顶往下 topPad

        _comboBarBg = cbGo.GetComponent<Image>();
        _comboBarBg.sprite = RoundSprite();
        _comboBarBg.type = Image.Type.Sliced;
        _comboBarBg.color = new Color(0.05f, 0.06f, 0.11f, 0.96f);
        _comboBarBg.raycastTarget = false;

        // 顶部 1px 高光线 — 玻璃边缘质感
        var tlGo = new GameObject("TopLine", typeof(RectTransform));
        tlGo.AddComponent<Image>();
        tlGo.transform.SetParent(cbGo.transform, false);
        var tlRT = tlGo.GetComponent<RectTransform>();
        tlRT.anchorMin = new Vector2(0f, 1f);
        tlRT.anchorMax = new Vector2(1f, 1f);
        tlRT.pivot = new Vector2(0.5f, 1f);
        tlRT.offsetMin = new Vector2(10f, -1.5f);
        tlRT.offsetMax = new Vector2(-10f, -0.5f);
        var tlImg = tlGo.GetComponent<Image>();
        tlImg.color = new Color(1f, 1f, 1f, 0.10f);
        tlImg.raycastTarget = false;

        // 内部柔光 — 上亮下透明
        var shGo = new GameObject("Sheen", typeof(RectTransform));
        shGo.AddComponent<Image>();
        shGo.transform.SetParent(cbGo.transform, false);
        var shRT = shGo.GetComponent<RectTransform>();
        shRT.anchorMin = Vector2.zero;
        shRT.anchorMax = Vector2.one;
        shRT.offsetMin = new Vector2(8f, 2f);
        shRT.offsetMax = new Vector2(-8f, -2f);
        var shImg = shGo.GetComponent<Image>();
        shImg.sprite = SheenSprite();
        shImg.type = Image.Type.Simple;
        shImg.color = new Color(0.55f, 0.75f, 1f, 0.07f);
        shImg.raycastTarget = false;

        var cbTxtGo = new GameObject("ComboText", typeof(RectTransform));
        cbTxtGo.AddComponent<Text>();
        cbTxtGo.transform.SetParent(cbGo.transform, false);
        var cbT = cbTxtGo.GetComponent<RectTransform>();
        cbT.anchorMin = cbT.anchorMax = new Vector2(0.5f, 0.5f);
        cbT.pivot = new Vector2(0.5f, 0.5f);
        cbT.sizeDelta = new Vector2(_rootRT.sizeDelta.x - 20, 24);
        cbT.anchoredPosition = Vector2.zero;

        _comboBarText = cbTxtGo.GetComponent<Text>();
        if (_comboBarText == null) { UnityEngine.Debug.LogError("[BioAssemblyHUD] _comboBarText is NULL!"); return; }
        _comboBarText.font = _font;
        _comboBarText.fontSize = 13;
        _comboBarText.color = new Color(0.55f, 0.60f, 0.72f, 0.9f);
        _comboBarText.alignment = TextAnchor.MiddleCenter;
        _comboBarText.raycastTarget = false;
        _comboBarText.horizontalOverflow = HorizontalWrapMode.Overflow;
        _comboBarText.verticalOverflow = VerticalWrapMode.Overflow;
        _comboBarText.text = "附身怪物获取器官";

        // —— 已装器官胶囊 (双层描边 + 阴影, 缺的部位隐藏不显示) ——
        for (int p = 0; p < 5; p++)
        {
            var pillGo = new GameObject("Pill" + p, typeof(RectTransform));
            pillGo.AddComponent<Image>();
            pillGo.transform.SetParent(cbGo.transform, false);
            var pRT = pillGo.GetComponent<RectTransform>();
            pRT.anchorMin = pRT.anchorMax = new Vector2(0.5f, 0.5f);
            pRT.pivot = new Vector2(0f, 0.5f);
            pRT.sizeDelta = new Vector2(92f, 24f);
            pRT.anchoredPosition = Vector2.zero;
            var pImg = pillGo.GetComponent<Image>();
            pImg.sprite = RoundSprite();
            pImg.type = Image.Type.Sliced;
            pImg.color = new Color(0.45f, 0.75f, 0.85f, 0.9f);
            pImg.raycastTarget = false;
            _comboPillBgs[p] = pImg;
            _comboPillRTs[p] = pRT;

            // 内层 — 形成 1.5px 彩色描边
            var inGo = new GameObject("Inner", typeof(RectTransform));
            inGo.AddComponent<Image>();
            inGo.transform.SetParent(pillGo.transform, false);
            var inRT = inGo.GetComponent<RectTransform>();
            inRT.anchorMin = Vector2.zero;
            inRT.anchorMax = Vector2.one;
            inRT.offsetMin = new Vector2(1.5f, 1.5f);
            inRT.offsetMax = new Vector2(-1.5f, -1.5f);
            var inImg = inGo.GetComponent<Image>();
            inImg.sprite = RoundSprite();
            inImg.type = Image.Type.Sliced;
            inImg.color = new Color(0.08f, 0.09f, 0.14f, 1f);
            inImg.raycastTarget = false;
            _comboPillInners[p] = inImg;

            var ptGo = new GameObject("T", typeof(RectTransform));
            ptGo.AddComponent<Text>();
            ptGo.transform.SetParent(pillGo.transform, false);
            var ptRT = ptGo.GetComponent<RectTransform>();
            ptRT.anchorMin = Vector2.zero;
            ptRT.anchorMax = Vector2.one;
            ptRT.offsetMin = Vector2.zero;
            ptRT.offsetMax = Vector2.zero;
            var ptTxt = ptGo.GetComponent<Text>();
            ptTxt.font = _font;
            ptTxt.fontSize = 13;
            ptTxt.supportRichText = true;   // icon 段用富文本染色
            ptTxt.alignment = TextAnchor.MiddleCenter;
            ptTxt.raycastTarget = false;
            ptTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            ptTxt.verticalOverflow = VerticalWrapMode.Overflow;
            _comboPillTxts[p] = ptTxt;

            pillGo.SetActive(false);
        }

        // ★ 保证 HUD 渲染在同 Canvas 其他 UI 之上
        _rootRT.SetAsLastSibling();

        // 初始刷新
        RefreshAll();

        // ★ 强制校验 — 逐 slot 打印 canvas 绝对坐标, 排查到底哪个 slot 飞出屏幕
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("[BioAssemblyHUD BuildHUD 校验]");
        if (_canvas != null)
        {
            sb.AppendLine($"  Canvas: size={_canvas.GetComponent<RectTransform>()?.sizeDelta}, anchoredPos={_canvas.GetComponent<RectTransform>()?.anchoredPosition}");
        }
        sb.AppendLine($"  root: anchoredPos={_rootRT?.anchoredPosition}, size={_rootRT?.sizeDelta}");
        sb.AppendLine($"  root 宽={_rootRT?.sizeDelta.x}, 5×_slotW+4×_slotGap={5*_slotW+4*_slotGap}");
        // 计算 root 左下在 canvas 的绝对位置
        if (_rootRT != null)
        {
            float rootLeft = _rootRT.anchoredPosition.x - _rootRT.pivot.x * _rootRT.sizeDelta.x;
            float rootBottom = _rootRT.anchoredPosition.y - _rootRT.pivot.y * _rootRT.sizeDelta.y;
            sb.AppendLine($"  root 左下 canvas绝对=({rootLeft:F1}, {rootBottom:F1}), 右上=({rootLeft+_rootRT.sizeDelta.x:F1}, {rootBottom+_rootRT.sizeDelta.y:F1})");
            for (int i = 0; i < 5; i++)
            {
                if (_slotRTs[i] == null) continue;
                var s = _slotRTs[i];
                float sLeft = rootLeft + s.offsetMin.x;
                float sRight = rootLeft + s.offsetMax.x;
                sb.AppendLine($"  slot[{i}] x_root={s.offsetMin.x:F1}..{s.offsetMax.x:F1}  canvas绝对x={sLeft:F1}..{sRight:F1}  宽={s.offsetMax.x-s.offsetMin.x:F1}");
            }
        }
        LogHelper.Debug(sb.ToString());
    }

    // ==================== 刷新 ====================

    void HandleOrganChanged(PartSlot slot, InstalledOrgan organ)
    {
        RefreshSlot(slot);
        RefreshComboBar();
    }

    void HandleComboBatch(List<ComboResult> results)
    {
        // ★ 一次附身只弹一条: 单个直接显示, 多个合并为"套装共鸣 ×N"汇总
        if (results == null || results.Count == 0)
        {
            RefreshComboBar();
            return;
        }
        if (results.Count == 1)
        {
            var r = results[0];
            CanvasUIManager.Instance?.ShowFlashBanner(
                $"{r.emoji} {r.displayName} 触发!",
                new Color(0.3f, 1f, 0.7f), 1.6f);
        }
        else
        {
            var names = string.Join(" · ", results.ConvertAll(r => r.displayName));
            CanvasUIManager.Instance?.ShowFlashBanner(
                $"{results[0].emoji} 套装共鸣 ×{results.Count}: {names}",
                new Color(0.3f, 1f, 0.7f), 2.4f);
        }
        RefreshComboBar();
    }

    void HandleOrganChaos(PartSlot slot)
    {
        int idx = (int)slot;
        if (idx >= 0 && idx < 5)
        {
            if (_slotChaosMarks[idx] != null) _slotChaosMarks[idx].gameObject.SetActive(true);
            _chaosTimers[idx] = 0f;
        }
    }

    void HandleChaosFusion()
    {
        StartCoroutine(ChaosFusionAnim());
    }

    void HandleBodyComplete()
    {
        StartCoroutine(BodyCompleteAnim());
    }

    System.Collections.IEnumerator BodyCompleteAnim()
    {
        CanvasUIManager.Instance?.ShowFlashBanner("» 身体拼装完成！", new Color(0.5f, 1f, 0.8f), 3.0f);

        float dur = 1.8f;
        float t = 0;
        while (t < dur)
        {
            t += Time.deltaTime;
            float p = t / dur;

            float pulse = 1f + Mathf.Sin(p * Mathf.PI) * 0.12f;
            _rootRT.localScale = new Vector3(pulse, pulse, 1f);

            for (int i = 0; i < 5; i++)
            {
                if (_slotOutlines[i] == null) continue;
                float hue = (p + i * 0.2f) % 1f;
                _slotOutlines[i].color = Color.HSVToRGB(hue, 0.9f, 1f);
                var c = _slotOutlines[i].color; c.a = 0.9f; _slotOutlines[i].color = c;

                if (_slotImgs[i] != null)
                {
                    float flash = Mathf.Sin((p * 8f + i) * Mathf.PI) * 0.5f + 0.5f;
                    var ic = _slotImgs[i].color;
                    ic.r = Mathf.Lerp(ic.r, 0.8f, flash * 0.3f);
                    ic.g = Mathf.Lerp(ic.g, 1f, flash * 0.4f);
                    ic.b = Mathf.Lerp(ic.b, 0.9f, flash * 0.3f);
                    _slotImgs[i].color = ic;
                }
            }
            yield return null;
        }
        _rootRT.localScale = Vector3.one;
        RefreshAll();
    }

    System.Collections.IEnumerator ChaosFusionAnim()
    {
        if (_cg != null) _cg.alpha = 0f;
        if (CanvasUIManager.Instance != null)
            CanvasUIManager.Instance.ShowFlashBanner("污染融合！所有器官重组...", new Color(0.7f, 0.2f, 1f), 2.5f);
        yield return new WaitForSeconds(2.5f);
        RefreshAll();
        if (_cg != null) _cg.alpha = 1f;
    }

    void RefreshAll()
    {
        if (_canvas == null) return;
        var bas = BioAssemblySystem.Instance;
        if (bas == null) return;

        var slots = new[] { PartSlot.Head, PartSlot.Torso, PartSlot.ArmL, PartSlot.ArmR, PartSlot.Legs };
        for (int i = 0; i < 5; i++) RefreshSlot(slots[i]);

        RefreshComboBar();
    }

    void RefreshComboBar()
    {
        var bas = BioAssemblySystem.Instance;

        // 收集已装器官 (按槽位顺序) — 只展示已装配的部位
        var equipped = new List<InstalledOrgan>();
        if (bas != null)
        {
            for (int s = 0; s < 5; s++)
            {
                var o = bas.GetSlotPublic((PartSlot)s);
                if (o != null && o.def != null) equipped.Add(o);
            }
        }

        if (equipped.Count == 0)
        {
            for (int p = 0; p < 5; p++)
                if (_comboPillBgs[p] != null) _comboPillBgs[p].gameObject.SetActive(false);
            if (_comboBarText != null)
            {
                _comboBarText.gameObject.SetActive(true);
                _comboBarText.text = "附身怪物获取器官";
                _comboBarText.color = new Color(0.55f, 0.55f, 0.65f, 0.9f);
            }
            if (_comboBarBg != null) _comboBarBg.color = new Color(0.06f, 0.05f, 0.11f, 0.92f);
            return;
        }

        // 有器官 → 隐藏提示文字, 显示器官胶囊
        if (_comboBarText != null) _comboBarText.gameObject.SetActive(false);

        var combos = bas.DetectAllCombos();

        // 计算总宽并居中排布 —— 两段式: icon 字 + 名称
        float gap = 6f;
        float total = 0f;
        var widths = new float[equipped.Count];
        var icons = new string[equipped.Count];
        for (int k = 0; k < equipped.Count; k++)
        {
            string nm = equipped[k].def.displayName ?? "";
            string ic = equipped[k].def.iconChar ?? "";
            icons[k] = ic;
            // 左右内边距 28 + icon(14px) + 间隔 4 + 名称(12px/字)
            widths[k] = Mathf.Clamp(32f + ic.Length * 14f + (ic.Length > 0 ? 4f : 0f) + nm.Length * 12f, 70f, 108f);
            total += widths[k];
        }
        total += gap * (equipped.Count - 1);

        // 超出条宽时等比压缩, 保证全部装下
        float barW = _comboBarRT != null ? _comboBarRT.rect.width : 0f;
        if (barW < 100f) barW = 532f;          // Canvas 未布局时兜底
        float maxW = barW - 12f;
        if (total > maxW && total > 0f)
        {
            float s = maxW / total;
            for (int k = 0; k < widths.Length; k++) widths[k] *= s;
            gap *= s;
            total = maxW;
        }

        float x = -total * 0.5f;
        for (int k = 0; k < 5; k++)
        {
            if (_comboPillBgs[k] == null) continue;
            if (k >= equipped.Count)
            {
                _comboPillBgs[k].gameObject.SetActive(false);
                continue;
            }
            var def = equipped[k].def;
            var tagC = TagColor(def.comboTag);

            _comboPillBgs[k].gameObject.SetActive(true);
            _comboPillRTs[k].sizeDelta = new Vector2(widths[k], 24f);
            _comboPillRTs[k].anchoredPosition = new Vector2(x, 0f);
            // 外圈 = 亮 tag 色描边
            _comboPillBgs[k].color = new Color(
                Mathf.Lerp(tagC.r, 1f, 0.20f),
                Mathf.Lerp(tagC.g, 1f, 0.20f),
                Mathf.Lerp(tagC.b, 1f, 0.20f), 0.85f);
            // 内层 = 深底混 tag 色 14%
            if (_comboPillInners[k] != null)
            {
                _comboPillInners[k].color = new Color(
                    Mathf.Lerp(0.07f, tagC.r, 0.14f),
                    Mathf.Lerp(0.08f, tagC.g, 0.14f),
                    Mathf.Lerp(0.13f, tagC.b, 0.14f), 1f);
            }

            if (_comboPillTxts[k] != null)
            {
                var iconC = new Color(
                    Mathf.Lerp(tagC.r, 1f, 0.35f),
                    Mathf.Lerp(tagC.g, 1f, 0.35f),
                    Mathf.Lerp(tagC.b, 1f, 0.35f), 1f);
                string hex = ColorUtility.ToHtmlStringRGB(iconC);
                string nm = def.displayName ?? "";
                // 段1: icon 字(高亮加粗) · 段2: 名称(近白)
                _comboPillTxts[k].text = string.IsNullOrEmpty(icons[k])
                    ? $"<color=#{hex}>{nm}</color>"
                    : $"<size=14><color=#{hex}><b>{icons[k]}</b></color></size>  {nm}";
                _comboPillTxts[k].color = new Color(0.93f, 0.95f, 0.99f, 1f);
            }
            x += widths[k] + gap;
        }

        // 条底色: 有 Combo 触发时染成该 Combo 的 tag 色
        if (_comboBarBg != null)
        {
            if (combos.Count > 0)
            {
                // 有套装生效 → 底色染成青绿, 配合胶囊的彩色更醒目
                _comboBarBg.color = new Color(0.09f, 0.20f, 0.15f, 0.97f);
            }
            else
            {
                _comboBarBg.color = new Color(0.08f, 0.07f, 0.14f, 0.95f);
            }
        }
    }

    void RefreshSlot(PartSlot slot)
    {
        int i = (int)slot;
        if (i < 0 || i >= 5) return;
        // 构建中断 (某元素 null) 时直接跳过, 避免 refresh 阶段 NRE
        if (_slotIcons[i] == null || _slotImgs[i] == null || _slotOutlines[i] == null) return;
        var bas = BioAssemblySystem.Instance;
        if (bas == null) return;

        var organ = bas.GetSlotPublic(slot);
        if (organ == null || organ.def == null)
        {
            // —— 空槽: 暗色卡 + "+" 占位 + 槽位名 ——
            _slotIcons[i].text = "＋";
            _slotIcons[i].fontSize = Mathf.RoundToInt(_slotW * 0.30f);
            _slotIcons[i].color = new Color(0.40f, 0.46f, 0.58f, 0.55f);
            if (_slotImgs[i] != null) _slotImgs[i].color = new Color(0.20f, 0.26f, 0.32f, 0.85f);
            if (_slotOutlines[i] != null) _slotOutlines[i].color = new Color(0.08f, 0.10f, 0.16f, 0.98f);
            if (_slotAccents[i] != null) _slotAccents[i].color = new Color(0.30f, 0.38f, 0.45f, 0.45f);
            if (_slotChaosMarks[i] != null) _slotChaosMarks[i].gameObject.SetActive(false);
            // ★ 空槽时 icon 底色方块也暗淡 (半透明暗灰)
            if (_slotIconBgs[i] != null) _slotIconBgs[i].color = new Color(0.20f, 0.25f, 0.30f, 0.25f);
            if (_slotNames[i] != null) _slotNames[i].text = "";
            if (_slotTagBadges[i] != null) _slotTagBadges[i].gameObject.SetActive(false);
            return;
        }

        // —— 有器官 ——
        var def = organ.def;
        var tagC = TagColor(def.comboTag);
        _slotIcons[i].text = def.iconChar;
        // ★ icon 统一纯白 + 4 方向全包围黑描边 —— 高对比清晰, tag 色交给底色方块/徽章/accent 条
        _slotIcons[i].color = Color.white;

        // ★ icon 底色方块 —— tag 色半透明, 让 icon 像"元素符文印记"而非裸字
        if (_slotIconBgs[i] != null)
        {
            _slotIconBgs[i].color = new Color(tagC.r, tagC.g, tagC.b, 0.32f);
        }

        // ★ 器官名 — 白色 + 黑描边, Outline 防模糊
        if (_slotNames[i] != null)
        {
            _slotNames[i].text = def.displayName ?? "";
            _slotNames[i].color = new Color(0.96f, 0.96f, 1f, 1f);
        }

        // ★ comboTag 徽章 — emoji + tag 色
        if (_slotTagBadges[i] != null && _slotTagBadgeTxts[i] != null)
        {
            string tagEmoji = TagBadgeEmoji(def.comboTag);
            if (!string.IsNullOrEmpty(tagEmoji))
            {
                _slotTagBadges[i].gameObject.SetActive(true);
                _slotTagBadgeTxts[i].text = tagEmoji;
                _slotTagBadgeTxts[i].color = tagC;
                // 徽章背景色跟随 tag 色但很暗
                var badgeImg = _slotTagBadges[i].GetComponent<Image>();
                if (badgeImg != null)
                {
                    badgeImg.color = new Color(tagC.r * 0.15f, tagC.g * 0.15f, tagC.b * 0.15f, 0.7f);
                }
            }
            else
            {
                _slotTagBadges[i].gameObject.SetActive(false);
            }
        }

        // 污染联动视觉 — 外框=描边色, 内层=底色, 顶条=tag 色
        float p = GetPollution();
        if (p >= chaosActivePollution)
        {
            if (_slotImgs[i] != null) _slotImgs[i].color = new Color(1f, 0.25f, 0.75f, 0.90f);
            if (_slotOutlines[i] != null) _slotOutlines[i].color = new Color(0.16f, 0.05f, 0.20f, 0.98f);
            if (_slotAccents[i] != null) _slotAccents[i].color = new Color(1f, 0.30f, 0.85f, 0.95f);
            if (organ.isChaos && _slotChaosMarks[i] != null) _slotChaosMarks[i].gameObject.SetActive(true);
        }
        else if (p >= chaosStartPollution)
        {
            if (_slotImgs[i] != null) _slotImgs[i].color = new Color(0.62f, 0.38f, 0.85f, 0.85f);
            if (_slotOutlines[i] != null) _slotOutlines[i].color = new Color(0.10f, 0.06f, 0.16f, 0.98f);
            if (_slotAccents[i] != null) _slotAccents[i].color = new Color(tagC.r, tagC.g, tagC.b, 0.95f);
        }
        else
        {
            var outer = new Color(tagC.r, tagC.g, tagC.b, 0.70f);
            if (_slotImgs[i] != null) _slotImgs[i].color = outer;
            if (_slotOutlines[i] != null) _slotOutlines[i].color = new Color(0.07f, 0.09f, 0.15f, 0.98f);
            if (_slotAccents[i] != null) _slotAccents[i].color = new Color(tagC.r, tagC.g, tagC.b, 0.95f);
        }
    }

    /// <summary>运行时生成 48×48 圆角九宫格 sprite (白色, 用 Image.color 染色)</summary>
    static Sprite RoundSprite()
    {
        if (_roundSprite != null) return _roundSprite;
        const int size = 48;
        const int radius = 10;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = 0f, dy = 0f;
                if (x < radius) dx = radius - x - 0.5f;
                else if (x >= size - radius) dx = x - (size - radius) + 0.5f;
                if (y < radius) dy = radius - y - 0.5f;
                else if (y >= size - radius) dy = y - (size - radius) + 0.5f;
                float a = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        _roundSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
        return _roundSprite;
    }

    /// <summary>运行时生成 8×64 竖向柔光 sprite (顶部亮 → 底部透明)</summary>
    static Sprite SheenSprite()
    {
        if (_sheenSprite != null) return _sheenSprite;
        const int w = 8, h = 64;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < h; y++)
        {
            float t = (float)y / (h - 1);              // 0=底 1=顶
            float a = Mathf.Clamp01((t - 0.30f) / 0.70f);
            a = a * a * 0.9f;
            for (int x = 0; x < w; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        _sheenSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return _sheenSprite;
    }

    /// <summary>空槽占位符号 — 身体部位字, 和生物拼装主题一致, LegacyRuntime 肯定能渲染</summary>
    static string PartPlaceholderEmoji(PartSlot s) => s switch
    {
        PartSlot.Head   => "首",
        PartSlot.Torso  => "躯",
        PartSlot.ArmL   => "臂",
        PartSlot.ArmR   => "臂",
        PartSlot.Legs   => "腿",
        _ => "?"
    };

    /// <summary>被动效果简写 — 2-4 字</summary>
    static string PassiveStatsLabel(PassiveEffect t, float v)
    {
        switch (t)
        {
            case PassiveEffect.RegenPerTurn: return "自愈";
            case PassiveEffect.BleedOnHit:   return "流血";
            case PassiveEffect.BleedDot:     return "流血";
            case PassiveEffect.FirstStrike:  return "先攻";
            case PassiveEffect.CritRate:     return "暴击";
            case PassiveEffect.DodgeRate:    return "闪避";
            case PassiveEffect.DefReduceEnemy: return "破防";
            case PassiveEffect.AoeAttack:    return "群攻";
            case PassiveEffect.IgnoreDef:    return "穿甲";
            case PassiveEffect.MultiAttack:  return "连击";
            case PassiveEffect.PoisonDot:    return "毒DOT";
            case PassiveEffect.SilkWebStun:  return "蛛网";
            case PassiveEffect.PhaseDodge:   return "相位";
            case PassiveEffect.LifeSteal:    return "吸血";
            case PassiveEffect.FearChance:   return "恐惧";
            case PassiveEffect.CounterChance: return "反击";
            case PassiveEffect.OverloadCdReduction: return "超频";
            case PassiveEffect.PollutionDrain: return "排污";
            case PassiveEffect.PollutionDamage: return "爆污";
            default: return "";
        }
    }

    void UpdateChaosVisuals()
    {
        float p = GetPollution();

        if (p >= chaosStartPollution && p < chaosActivePollution)
        {
            for (int i = 0; i < 5; i++)
            {
                var organ = BioAssemblySystem.Instance?.GetSlotPublic((PartSlot)i);
                if (organ == null) continue;
                _chaosTimers[i] += Time.deltaTime;
                if (_chaosTimers[i] > 0.5f)
                {
                    _chaosTimers[i] = 0f;
                    var rt = _slotRTs[i];
                    if (rt != null)
                    {
                        Vector2 orig = new Vector2(i * (_slotW + _slotGap), _slotBottomY);
                        rt.anchoredPosition = orig + new Vector2(Random.Range(-3f, 3f), Random.Range(-2f, 2f));
                    }
                }
            }
        }
        else if (p >= chaosActivePollution)
        {
            for (int i = 0; i < 5; i++)
            {
                var organ = BioAssemblySystem.Instance?.GetSlotPublic((PartSlot)i);
                if (organ == null) continue;
                _chaosTimers[i] += Time.deltaTime;
                if (_chaosTimers[i] > 0.15f)
                {
                    _chaosTimers[i] = 0f;
                    var rt = _slotRTs[i];
                    if (rt != null)
                    {
                        Vector2 orig = new Vector2(i * (_slotW + _slotGap), _slotBottomY);
                        rt.anchoredPosition = orig + new Vector2(Random.Range(-5f, 5f), Random.Range(-4f, 4f));
                    }
                }
                if (_slotChaosMarks[i] != null && _slotChaosMarks[i].gameObject.activeSelf)
                {
                    float t = Time.time;
                    _slotChaosMarks[i].color = new Color(1f, 0.2f, 0.2f, Mathf.PingPong(t * 4f, 0.9f));
                }
            }
        }
        else
        {
            for (int i = 0; i < 5; i++)
            {
                _chaosTimers[i] = 0f;
                var rt = _slotRTs[i];
                if (rt != null)
                {
                    Vector2 orig = new Vector2(i * (_slotW + _slotGap), _slotBottomY);
                    if ((rt.anchoredPosition - orig).sqrMagnitude > 0.01f)
                        rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, orig, 0.3f);
                }
                if (_slotChaosMarks[i] != null) _slotChaosMarks[i].gameObject.SetActive(false);
            }
        }
    }

    float GetPollution()
    {
        if (GameManager.Instance == null || GameManager.Instance.Player == null) return 0f;
        return GameManager.Instance.Player.pollution;
    }

    Color TagColor(ComboTag tag)
    {
        switch (tag)
        {
            case ComboTag.Animal: return new Color(0.9f, 0.7f, 0.3f);
            case ComboTag.Plant: return new Color(0.3f, 0.9f, 0.5f);
            case ComboTag.Bug: return new Color(0.9f, 0.5f, 0.3f);
            case ComboTag.Mech: return new Color(0.4f, 0.7f, 1f);
            case ComboTag.Void: return new Color(0.75f, 0.4f, 1f);
            case ComboTag.Chaos: return new Color(1f, 0.4f, 0.6f);
            case ComboTag.Boss: return new Color(1f, 0.85f, 0.3f);
            default: return new Color(0.5f, 0.5f, 0.7f);
        }
    }

    /// <summary>comboTag → 徽章中文缩写 (slot 左上角小徽章用, 避免 emoji 在 Unity 里渲染成方框)</summary>
    static string TagBadgeEmoji(ComboTag tag) => tag switch
    {
        ComboTag.Animal => "兽",
        ComboTag.Plant  => "植",
        ComboTag.Bug    => "虫",
        ComboTag.Mech   => "械",
        ComboTag.Void   => "虚",
        ComboTag.Chaos  => "混",
        ComboTag.Boss   => "王",
        _ => ""
    };

    /// <summary>永不为 null 的字体获取 — 5 层兜底, 任何平台都能拿到可用 Font</summary>
    static Font GetFontRobust()
    {
        // 1. CanvasUIManager 单例字体
        try { var f = CanvasUIManager.F(); if (f != null) return f; } catch { }
        // 2. ThemeUIFonts (系统字体动态创建)
        try { var f = ThemeUIFonts.Get(24); if (f != null) return f; } catch { }
        // 3. LegacyRuntime.ttf (Unity 内置, 路径不确定)
        try { var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (f != null) return f; } catch { }
        // 4. 直接枚举系统字体
        try
        {
            var names = Font.GetOSInstalledFontNames();
            if (names != null && names.Length > 0)
            {
                foreach (var name in names)
                {
                    var f = Font.CreateDynamicFontFromOSFont(name, 24);
                    if (f != null) return f;
                }
            }
        }
        catch { }
        // 5. 硬编码 macOS 常用中文字体名 (CreateDynamicFontFromOSFont 只找名字)
        string[] hardcoded = { "PingFang SC", "Hiragino Sans GB", "Heiti SC", "STHeiti", "Arial Unicode MS", "Noto Sans CJK SC", "Microsoft YaHei" };
        foreach (var name in hardcoded)
        {
            try { var f = Font.CreateDynamicFontFromOSFont(name, 24); if (f != null) return f; } catch { }
        }
        // 终极: Unity 自带的 Arial
        try { var f = Resources.GetBuiltinResource<Font>("Arial.ttf"); if (f != null) return f; } catch { }
        // 绝望兜底
        UnityEngine.Debug.LogError("[BioAssemblyHUD] GetFontRobust 所有 5 层兜底全部失败!");
        return Font.CreateDynamicFontFromOSFont("Arial", 24);
    }
}
