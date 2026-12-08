using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BioAssembly;

/// <summary>
/// 附身器官选择面板 —— Step 2 UI
/// QTE 成功后弹出: 从目标怪身上选 2 个组件装入宿主槽
/// 复用 FormDeckBuilder 的 IsShowing/Confirmed/PinTop/MakeBtn/MakeText 模式
/// </summary>
public class OrganSelectPanel : MonoBehaviour
{
    public static OrganSelectPanel Instance { get; private set; }

    GameObject _overlay;
    CanvasGroup _cg;

    /// <summary>面板是否正在显示 (阻塞协程用)</summary>
    public bool IsShowing => _overlay != null && _overlay.activeSelf;

    /// <summary>玩家是否已确认选择</summary>
    public bool Confirmed { get; private set; }

    /// <summary>最终选中的组件 (供调用方安装)</summary>
    public List<OrganDefinition> ResultOrgans { get; private set; }

    // ===== 配色 — 全部对齐 ParasiteTowerColorScheme v3 4 主色体系 =====
    public int pickCountMin = 1;
    public int pickCountMax = 2;
    public Color panelBg = ParasiteTowerColorScheme.NearBlack;          // 去紫冷石板 (0.08,0.09,0.13, 0.92)
    public Color accentTeal => ParasiteTowerColorScheme.HealthGreen;    // 生物青 (0.10,0.78,0.62)
    public Color accentBlue => ParasiteTowerColorScheme.InfoBlue;       // 信息蓝 (0.42,0.62,0.92) — 替代旧 accentCyan/Purple
    public Color accentRed => ParasiteTowerColorScheme.CriticalRed;     // 警示红 (0.88,0.18,0.22)

    // ===== 运行时 =====
    readonly List<OrganDefinition> _picked = new List<OrganDefinition>();
    readonly List<OrganDefinition> _available = new List<OrganDefinition>();
    System.Action<List<OrganDefinition>> _onConfirm;
    string _monsterName;
    Font _font;
    RectTransform _slotRows;
    Text _hintText;
    Text _countdownText;
    Text _summaryText;
    Text _comboText;   // ★ 套装进度摘要 (slotArea title 行右侧)

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        gameObject.name = "OrganSelectPanel";
    }

    void Start()
    {
        // 订阅状态切换 — 切出 Combat 时自动关闭弹框, 避免场景残留
        var gm = GameManager.Instance;
        if (gm != null) gm.OnGameStateChanged += HandleGameStateChanged;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        var gm = GameManager.Instance;
        if (gm != null) gm.OnGameStateChanged -= HandleGameStateChanged;

        // 清理自建的独立 Canvas
        var canvasGo = GameObject.Find("OrganSelect_Canvas");
        if (canvasGo != null) Destroy(canvasGo);
    }

    void HandleGameStateChanged(GameManager.GameState state)
    {
        // 切出战斗 → 强制关闭器官选择面板
        if (state != GameManager.GameState.Combat && IsShowing)
        {
            ForceClose();
        }
    }

    /// <summary>显示面板</summary>
    /// <param name="monsterId">目标怪物的唯一 ID</param>
    /// <param name="onConfirm">玩家确认选择后的回调 (传入选中的组件列表)</param>
    public void Show(string monsterId, System.Action<List<OrganDefinition>> onConfirm)
    {
        LogHelper.Debug($"[OrganSelectPanel.Show] monsterId={monsterId}, onConfirm={onConfirm != null}");
        _onConfirm = onConfirm;
        Confirmed = false;
        ResultOrgans = null;
        _picked.Clear();
        _available.Clear();

        // 从 OrganDatabase 拿这只怪的全部器官
        var all = OrganDatabase.GetByMonster(monsterId);
        LogHelper.Debug($"[OrganSelectPanel.Show] OrganDatabase.GetByMonster → {(all == null ? "null" : all.Count.ToString())} 条");
        if (all == null || all.Count == 0)
        {
            LogHelper.Warn($"[OrganSelectPanel.Show] monsterId={monsterId} 没有器官! 直接回调空列表.");
            // 没有器官 —— 直接跳过 (让附身继续走)
            onConfirm?.Invoke(new List<OrganDefinition>());
            return;
        }

        // 最多给 4 个选项 (如果超过 4 个, 优先非 Boss 槽 + 非 human)
        foreach (var o in all)
        {
            if (_available.Count >= 4) break;
            _available.Add(o);
        }

        _monsterName = all[0].sourceMonsterName;
        BuildOverlay();
    }

    /// <summary>外部强制关闭面板 (不触发 onConfirm 回调)</summary>
    public void ForceClose()
    {
        DestroyOverlay();
    }

    /// <summary>
    /// 更新右上角倒计时显示 — 由 CompleteGameSystem 协程每帧调用
    /// </summary>
    /// <param name="remaining">剩余秒数</param>
    public void UpdateCountdown(float remaining)
    {
        if (_countdownText == null || !_countdownText.gameObject.activeSelf) return;
        int secs = Mathf.CeilToInt(remaining);
        _countdownText.text = secs > 0 ? $"{secs}s" : "0s";

        // 最后 15 秒变黄, 最后 5 秒变红闪烁
        if (secs <= 5)
        {
            float flash = Mathf.PingPong(Time.unscaledTime * 6f, 0.6f) + 0.4f;
            _countdownText.color = Color.Lerp(new Color(1f, 0.2f, 0.2f), new Color(1f, 0.6f, 0.4f), 1f - flash);
        }
        else if (secs <= 15)
        {
            _countdownText.color = new Color(1f, 0.85f, 0.3f);
        }
        else
        {
            _countdownText.color = new Color(0.10f, 0.78f, 0.62f);
        }
    }

    // ==================== UI 构建 ====================

    void BuildOverlay()
    {
        // Show 可能多次触发 — 先清理旧 Canvas, 防残留叠加
        var oldCanvas = GameObject.Find("OrganSelect_Canvas");
        if (oldCanvas != null) Destroy(oldCanvas);

        // 关键: 始终自建独立 Canvas (sortingOrder=3000)
        // 比 QTE(2000)、HUD(1000)、CanvasUIManager(200) 都高 → 永远置顶
        var canvasGo = new GameObject("OrganSelect_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform.parent != null ? transform.parent : gameObject.transform, false);
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 3000;
        canvas.overrideSorting = true;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(540, 960);
        scaler.matchWidthOrHeight = 0.5f;

        // 自建 SafeArea (全屏, 不依赖 CanvasUIManager)
        var safeGo = new GameObject("SafeArea", typeof(RectTransform));
        safeGo.transform.SetParent(canvasGo.transform, false);
        RectTransform parentRT = safeGo.GetComponent<RectTransform>();
        parentRT.anchorMin = Vector2.zero; parentRT.anchorMax = Vector2.one;
        parentRT.offsetMin = Vector2.zero; parentRT.offsetMax = Vector2.zero;

        _font = CanvasUIManager.F();
        Color midGray = ParasiteTowerColorScheme.TextSecondary;

        // Overlay — 全屏覆盖 (挂 SafeArea, 坐标统一)
        var ovGo = new GameObject("OrganSelectOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        ovGo.transform.SetParent(parentRT, false);
        var ovRT = ovGo.GetComponent<RectTransform>();
        ovRT.anchorMin = Vector2.zero; ovRT.anchorMax = Vector2.one;
        ovRT.offsetMin = Vector2.zero; ovRT.offsetMax = Vector2.zero;
        _cg = ovGo.GetComponent<CanvasGroup>();
        _cg.alpha = 0; _cg.blocksRaycasts = true;
        ovGo.GetComponent<Image>().color = new Color(0, 0, 0, 0.48f);
        _overlay = ovGo;

        // ===============================================
        // 面板 (540×960): 宽 92% × 高 74% — 紧凑无空洞
        // 全 anchor 布局: 所有子元素都钳制在面板内, 数学上不可能超框
        // 纵向节奏: Header10-32 | 分隔线46 | 副标题48-64 | 卡片区170-620 | 槽位64-160 | 提示40-54 | 按钮2-38
        // ===============================================
        var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelGo.transform.SetParent(ovGo.transform, false);
        var panelRT = panelGo.GetComponent<RectTransform>();
        panelRT.anchorMin = new Vector2(0.04f, 0.14f);
        panelRT.anchorMax = new Vector2(0.96f, 0.86f);
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;
        panelGo.GetComponent<Image>().color = panelBg;
        AddOutline(panelGo, new Color(accentTeal.r, accentTeal.g, accentTeal.b, 0.30f));

        // ===== Header: 顶部 12, 高 34 — 标题 + 倒计时 (左右 anchor 分区) =====
        var headerGo = new GameObject("Header", typeof(RectTransform));
        headerGo.transform.SetParent(panelGo.transform, false);
        var hRT = headerGo.GetComponent<RectTransform>();
        hRT.anchorMin = new Vector2(0.05f, 1f); hRT.anchorMax = new Vector2(0.95f, 1f);
        hRT.pivot = new Vector2(0.5f, 1f);
        hRT.sizeDelta = new Vector2(0, 34);
        hRT.anchoredPosition = new Vector2(0, -12);

        var titleTxt = MakeText(headerGo.transform, $"从 <color={ColorHex(accentTeal)}>{_monsterName}</color> 身上拆组件", 17, Color.white, _font);
        var tRT = titleTxt.rectTransform;
        tRT.anchorMin = new Vector2(0f, 0f); tRT.anchorMax = new Vector2(0.76f, 1f);
        tRT.offsetMin = Vector2.zero; tRT.offsetMax = Vector2.zero;
        titleTxt.alignment = TextAnchor.MiddleLeft;
        AddShadow(titleTxt, new Color(0, 0, 0, 0.6f), new Vector2(2, -2));

        var cdGo = new GameObject("Countdown", typeof(RectTransform));
        cdGo.transform.SetParent(headerGo.transform, false);
        var cdRT = cdGo.GetComponent<RectTransform>();
        cdRT.anchorMin = new Vector2(0.76f, 0f); cdRT.anchorMax = new Vector2(1f, 1f);
        cdRT.offsetMin = Vector2.zero; cdRT.offsetMax = Vector2.zero;
        _countdownText = MakeText(cdGo.transform, "90s", 14, accentTeal, _font);
        _countdownText.alignment = TextAnchor.MiddleRight;
        AddShadow(_countdownText, new Color(0, 0, 0, 0.6f), new Vector2(1, -1));

        // ===== 分隔线: header 下 4px, accent 青 16% =====
        var sepGo = new GameObject("Sep", typeof(RectTransform), typeof(Image));
        sepGo.transform.SetParent(panelGo.transform, false);
        var sepRT = sepGo.GetComponent<RectTransform>();
        sepRT.anchorMin = new Vector2(0.06f, 1f); sepRT.anchorMax = new Vector2(0.94f, 1f);
        sepRT.pivot = new Vector2(0.5f, 1f);
        sepRT.sizeDelta = new Vector2(0, 1);
        sepRT.anchoredPosition = new Vector2(0, -50);
        sepGo.GetComponent<Image>().color = new Color(accentTeal.r, accentTeal.g, accentTeal.b, 0.16f);

        // ===== Subtitle =====
        var subTxt = MakeText(panelGo.transform, $"点击选择 {pickCountMin}-{pickCountMax} 个组件装入宿主", 12, midGray, _font);
        var subRT = subTxt.rectTransform;
        subRT.anchorMin = new Vector2(0.05f, 1f); subRT.anchorMax = new Vector2(0.95f, 1f);
        subRT.pivot = new Vector2(0.5f, 1f);
        subRT.sizeDelta = new Vector2(0, 16);
        subRT.anchoredPosition = new Vector2(0, -54);
        subTxt.alignment = TextAnchor.MiddleLeft;

        // ===== Grid (2×2): 夹在 Subtitle ↔ 底部功能区之间 =====
        var gridGo = new GameObject("Grid", typeof(RectTransform));
        gridGo.transform.SetParent(panelGo.transform, false);
        var gridRT = gridGo.GetComponent<RectTransform>();
        gridRT.anchorMin = new Vector2(0.045f, 0f);
        gridRT.anchorMax = new Vector2(0.955f, 1f);
        gridRT.offsetMin = new Vector2(0, 158);   // 底: 槽位区顶 148 + 10 间距
        gridRT.offsetMax = new Vector2(0, -60);   // 顶: subtitle 底 48 + 12

        // 卡片 anchor 四象限摆放 — 同帧完成, 不测尺寸不等协程, 不可能超框
        for (int i = 0; i < _available.Count && i < 4; i++)
        {
            int col = i % 2, row = i / 2;   // row 0 = 上排
            var cellGo = BuildOrganCell(gridGo.transform, _available[i]);
            var rt = cellGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(col == 0 ? 0f : 0.5f, row == 0 ? 0.5f : 0f);
            rt.anchorMax = new Vector2(col == 0 ? 0.5f : 1f, row == 0 ? 1f : 0.5f);
            // 间距: 横 12 (各让 6), 纵 10 (上排抬 5 / 下排压 5)
            rt.offsetMin = new Vector2(col == 0 ? 0f : 6f, row == 0 ? 5f : 0f);
            rt.offsetMax = new Vector2(col == 0 ? -6f : 0f, row == 0 ? 0f : -5f);
        }

        // ===== SlotArea (身体槽位): 高 96, 底部 64 之上 =====
        var slotAreaGo = new GameObject("SlotArea", typeof(RectTransform));
        slotAreaGo.transform.SetParent(panelGo.transform, false);
        var saRT = slotAreaGo.GetComponent<RectTransform>();
        saRT.anchorMin = new Vector2(0.05f, 0f); saRT.anchorMax = new Vector2(0.95f, 0f);
        saRT.pivot = new Vector2(0.5f, 0f);
        saRT.sizeDelta = new Vector2(0, 96);
        saRT.anchoredPosition = new Vector2(0, 64);

        var slotAreaTitle = MakeText(slotAreaGo.transform, "身体槽位状态", 12, midGray, _font);
        var satRT = slotAreaTitle.rectTransform;
        satRT.anchorMin = new Vector2(0f, 0.76f); satRT.anchorMax = new Vector2(0.5f, 1f);
        satRT.offsetMin = Vector2.zero; satRT.offsetMax = Vector2.zero;
        slotAreaTitle.alignment = TextAnchor.MiddleLeft;

        // ★ 套装进度摘要 — title 行右半 (金色), 由 BuildComboText() 刷新
        _comboText = MakeText(slotAreaGo.transform, "", 11, new Color(1f, 0.85f, 0.35f), _font);
        var cbRT = _comboText.rectTransform;
        cbRT.anchorMin = new Vector2(0.42f, 0.76f); cbRT.anchorMax = new Vector2(1f, 1f);
        cbRT.offsetMin = Vector2.zero; cbRT.offsetMax = Vector2.zero;
        _comboText.alignment = TextAnchor.MiddleRight;

        _slotRows = new GameObject("SlotRow", typeof(RectTransform)).GetComponent<RectTransform>();
        _slotRows.SetParent(slotAreaGo.transform, false);
        _slotRows.anchorMin = new Vector2(0f, 0.02f);
        _slotRows.anchorMax = new Vector2(1f, 0.55f);  // 从 0.72 缩到 0.55, 空出上部放对比行
        _slotRows.offsetMin = Vector2.zero;
        _slotRows.offsetMax = Vector2.zero;
        BuildSlotRow();   // 同步构建, 不再等协程

        // ===== 总属性对比行 (slot rows 上方, title 下方) =====
        _summaryText = MakeText(slotAreaGo.transform, "", 11, new Color(0.85f, 0.90f, 1f), _font);
        var sumRT = _summaryText.rectTransform;
        sumRT.anchorMin = new Vector2(0f, 0.57f);
        sumRT.anchorMax = new Vector2(1f, 0.74f);
        sumRT.offsetMin = Vector2.zero;
        sumRT.offsetMax = Vector2.zero;
        _summaryText.alignment = TextAnchor.MiddleCenter;
        _summaryText.fontStyle = FontStyle.Bold;

        // ===== hint: 槽位区与按钮之间 =====
        _hintText = MakeText(panelGo.transform, "", 12, accentRed, _font);
        var hintRT = _hintText.rectTransform;
        hintRT.anchorMin = new Vector2(0.05f, 0f); hintRT.anchorMax = new Vector2(0.95f, 0f);
        hintRT.pivot = new Vector2(0.5f, 0f);
        hintRT.sizeDelta = new Vector2(0, 16);
        hintRT.anchoredPosition = new Vector2(0, 52);
        _hintText.alignment = TextAnchor.MiddleCenter;
        _hintText.gameObject.SetActive(false);

        // ===== Btn 区: 底部 2, 高 38 — 左右 anchor 对半, 无 HLG 不可能溢出 =====
        var btnContainerGo = new GameObject("Btns", typeof(RectTransform));
        btnContainerGo.transform.SetParent(panelGo.transform, false);
        var bRT = btnContainerGo.GetComponent<RectTransform>();
        bRT.anchorMin = new Vector2(0.05f, 0f); bRT.anchorMax = new Vector2(0.95f, 0f);
        bRT.pivot = new Vector2(0.5f, 0f);
        bRT.sizeDelta = new Vector2(0, 38);
        bRT.anchoredPosition = new Vector2(0, 2);

        var okBtn = MakeBtn(btnContainerGo.transform, "确认拼装", 14, accentTeal, _font, OnConfirm);
        var okRT = okBtn.GetComponent<RectTransform>();
        okRT.anchorMin = new Vector2(0f, 0f); okRT.anchorMax = new Vector2(0.505f, 1f);
        okRT.offsetMin = Vector2.zero; okRT.offsetMax = new Vector2(-4, 0);

        var skipBtn = MakeBtn(btnContainerGo.transform, "跳过附身", 12, new Color(0.87f, 0.89f, 0.94f), _font, OnSkip);
        var skRT = skipBtn.GetComponent<RectTransform>();
        skRT.anchorMin = new Vector2(0.505f, 0f); skRT.anchorMax = new Vector2(1f, 1f);
        skRT.offsetMin = new Vector2(4, 0); skRT.offsetMax = Vector2.zero;

        // Fade in
        StartCoroutine(FadeIn(_cg, 0.2f));
    }

    GameObject BuildOrganCell(Transform parent, OrganDefinition def)
    {
        var go = new GameObject("Cell_" + def.id, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        var img = go.GetComponent<Image>();
        img.color = new Color(0.07f, 0.08f, 0.13f, 0.90f);   // slate-deep
        AddOutline(go, new Color(0.10f, 0.78f, 0.62f, 0.22f));

        var innerGo = new GameObject("Inner", typeof(RectTransform));
        innerGo.transform.SetParent(go.transform, false);
        var innerRT = innerGo.GetComponent<RectTransform>();
        innerRT.anchorMin = Vector2.zero; innerRT.anchorMax = Vector2.one;
        innerRT.offsetMin = new Vector2(6, 4); innerRT.offsetMax = new Vector2(-6, -4);
        var vlg = innerGo.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 2;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlHeight = true;
        vlg.childControlWidth = true;
        vlg.childForceExpandHeight = false;
        vlg.childForceExpandWidth = true;

        // 图标 — 固定 18 (纯汉字, 用中文字体)
        var iconTxt = MakeText(innerGo.transform, def.iconChar, 18, TagColor(def.comboTag), _font);
        AddShadow(iconTxt, new Color(0, 0, 0, 0.5f), new Vector2(1, -1));

        // 名称
        var nameTxt = MakeText(innerGo.transform, def.displayName, 16, Color.white, _font);
        AddShadow(nameTxt, new Color(0, 0, 0, 0.55f), new Vector2(1, -1));

        // 标签 (TagName 已含 爪[植] 等前缀)
        MakeText(innerGo.transform, TagName(def.comboTag), 10, TagColor(def.comboTag), _font);

        // 流派标签 — [快攻]快攻 DEF坦克 [吸血]吸血 [混乱]混乱 (仅非 None 时显示)
        string faction = FactionLabel(def.comboTag);
        if (!string.IsNullOrEmpty(faction))
            MakeText(innerGo.transform, faction, 10, accentTeal, _font);

        // 属性加成 — 带符号 + 颜色区分 (正绿/负红) + 0 跳过
        string RichStat(string icon, int v) {
            if (v == 0) return null;
            string sign = v > 0 ? "+" : "";
            string color = v > 0 ? "#80ffa0" : "#ff7070";
            return $"<color={color}>{icon}{sign}{v}</color>";
        }
        var statParts = new List<string>();
        statParts.Add(RichStat("攻", def.atkBonus));
        statParts.Add(RichStat("生", def.hpBonus));
        statParts.Add(RichStat("防", def.defBonus));
        statParts.RemoveAll(s => s == null);
        string stats = statParts.Count > 0 ? string.Join(" ", statParts) : "—";
        MakeText(innerGo.transform, stats, 12, new Color(0.95f, 0.95f, 1f), _font);

        // 被动
        var passTxt = MakeText(innerGo.transform, PassiveName(def.passiveType, def.passiveValue), 10, new Color(0.78f, 0.85f, 1f), _font);
        passTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
        passTxt.verticalOverflow = VerticalWrapMode.Truncate;

        // ★ 套装预览 + 覆盖警示 (方案1+2): 模拟装上本组件后的套装变化
        var bas2 = BioAssemblySystem.Instance;
        if (bas2 != null)
        {
            var curPrev = PreviewComboState(null);      // 当前(已装+已选)状态
            var aftPrev = PreviewComboState(def);       // 装上本组件后状态
            foreach (var pr in aftPrev)
            {
                // ★ 新触发: 装上后满足且当前未满足
                if (pr.triggered && !curPrev.Exists(p => p.rule.id == pr.rule.id && p.triggered))
                {
                    var starTxt = MakeText(innerGo.transform, $"★ 装上触发「{pr.rule.displayName}」", 10, new Color(1f, 0.85f, 0.35f), _font);
                    starTxt.fontStyle = FontStyle.Bold;
                }
                // ⚠ 覆盖警示: 该套装当前激活, 但装上本组件后会失效 (本组件顶掉了贡献槽)
                else if (bas2.IsComboActive(pr.rule.id) && !pr.triggered && curPrev.Exists(p => p.rule.id == pr.rule.id && p.triggered))
                {
                    var warnTxt = MakeText(innerGo.transform, $"⚠ 将拆散「{pr.rule.displayName}」", 10, accentRed, _font);
                    warnTxt.fontStyle = FontStyle.Bold;
                }
            }
        }

        // Boss 标记 (左上小标)
        if (def.isBossOrgan || def.isEliteOrgan)
        {
            var bossTxt = MakeText(go.transform, def.isBossOrgan ? "BOSS" : "精英", 11,
                def.isBossOrgan ? new Color(1f, 0.85f, 0.3f) : new Color(0.4f, 0.9f, 1f), _font);
            var bRT = bossTxt.rectTransform;
            bRT.anchorMin = new Vector2(0f, 1f); bRT.anchorMax = new Vector2(0f, 1f);
            bRT.pivot = new Vector2(0f, 1f);
            bRT.sizeDelta = new Vector2(120, 18);
            bRT.anchoredPosition = new Vector2(8, -8);
        }

        go.GetComponent<Button>().onClick.AddListener(() => TogglePick(def, go));
        return go;
    }

    void TogglePick(OrganDefinition def, GameObject cellGo)
    {
        bool picked = _picked.Contains(def);
        if (picked)
        {
            _picked.Remove(def);
        }
        else
        {
            if (_picked.Count >= pickCountMax)
            {
                ShowHint($"最多选择 {pickCountMax} 个组件");
                return;
            }
            _picked.Add(def);
        }

        // 视觉反馈: 选中态 accent 青高亮, 未选中态 slate 淡
        var img = cellGo.GetComponent<Image>();
        var accentTeal = new Color(0.10f, 0.78f, 0.62f);
        if (picked)
        {
            // 取消选中 → 恢复 slate-deep
            img.color = new Color(0.07f, 0.08f, 0.13f, 0.88f);
            var ol = cellGo.GetComponent<UnityEngine.UI.Outline>();
            if (ol != null) Destroy(ol);
            AddOutline(cellGo, new Color(accentTeal.r, accentTeal.g, accentTeal.b, 0.22f));
        }
        else
        {
            // 选中 → accent 青半透明底 + 加粗 outline
            img.color = new Color(accentTeal.r * 0.45f, accentTeal.g * 0.45f, accentTeal.b * 0.45f, 0.50f);
            var ol = cellGo.GetComponent<UnityEngine.UI.Outline>();
            if (ol != null) Destroy(ol);
            AddOutline(cellGo, accentTeal, new Vector2(3, -3));
        }

        // 更新槽位显示
        BuildSlotRow();
        _hintText.gameObject.SetActive(false);
    }

    void BuildSlotRow()
    {
        if (_slotRows == null) return;
        for (int i = _slotRows.childCount - 1; i >= 0; i--) Destroy(_slotRows.GetChild(i).gameObject);

        // 清理旧的 HorizontalLayoutGroup — 它会强制覆盖子物体 anchor, 跟手动 anchor 均分冲突
        var oldHLG = _slotRows.GetComponent<HorizontalLayoutGroup>();
        if (oldHLG != null) Destroy(oldHLG);
        int slotCount = 5;
        float slotGap = 0.015f;  // 槽之间的 anchor 空隙比例 (SlotRow 内)
        float spanPerSlot = (1f - slotGap * (slotCount - 1)) / slotCount;  // 每槽占比
        float padX = 0.01f;  // 每槽左右额外内缩 (避免 Outline effectDistance 溢出)

        var partSlots = new[] { PartSlot.Head, PartSlot.Torso, PartSlot.ArmL, PartSlot.ArmR, PartSlot.Legs };
        var partNames = new[] { "头", "躯干", "左臂", "右臂", "腿" };
        var currentOrgan = new Dictionary<PartSlot, InstalledOrgan>();
        foreach (var s in partSlots) currentOrgan[s] = BioAssemblySystem.Instance != null ? BioAssemblySystem.Instance.GetSlotPublic(s) : null;

        Color slateDeep = ParasiteTowerColorScheme.NearBlack;

        for (int i = 0; i < 5; i++)
        {
            var slot = partSlots[i];
            var cellGo = new GameObject("slot_" + partNames[i], typeof(RectTransform), typeof(Image));
            cellGo.transform.SetParent(_slotRows.transform, false);
            var slotRT = cellGo.GetComponent<RectTransform>();
            // 手动 anchor 均分 — 绝对不超 SlotRow 边界
            float axMin = i * (spanPerSlot + slotGap) + padX;
            float axMax = axMin + spanPerSlot - padX * 2;
            slotRT.anchorMin = new Vector2(Mathf.Clamp01(axMin), 0f);
            slotRT.anchorMax = new Vector2(Mathf.Clamp01(axMax), 1f);
            slotRT.offsetMin = Vector2.zero;
            slotRT.offsetMax = Vector2.zero;

            var img = cellGo.GetComponent<Image>();
            img.color = new Color(slateDeep.r, slateDeep.g, slateDeep.b, 0.35f);  // 空槽默认更透

            var innerGo = new GameObject("Inner", typeof(RectTransform));
            innerGo.transform.SetParent(cellGo.transform, false);
            var innerRT = innerGo.GetComponent<RectTransform>();
            innerRT.anchorMin = Vector2.zero; innerRT.anchorMax = Vector2.one;
            innerRT.offsetMin = Vector2.zero; innerRT.offsetMax = Vector2.zero;
            var ivlg = innerGo.AddComponent<VerticalLayoutGroup>();
            ivlg.spacing = 1;
            ivlg.padding = new RectOffset(4, 4, 3, 3);
            ivlg.childAlignment = TextAnchor.MiddleCenter;
            ivlg.childControlHeight = true; ivlg.childControlWidth = true;
            ivlg.childForceExpandHeight = true; ivlg.childForceExpandWidth = true;

            // — 玩家选中的新组件 (高亮强化, 覆盖) —
            OrganDefinition pickedForSlot = _picked.Find(p => p.slot == slot);
            if (pickedForSlot != null)
            {
                img.color = new Color(accentTeal.r * 0.5f, accentTeal.g * 0.5f, accentTeal.b * 0.5f, 0.65f);  // accent 青半透明底
                Destroy(cellGo.GetComponent<UnityEngine.UI.Outline>());
                AddOutline(cellGo, accentTeal, new Vector2(3, -3));  // outline 加粗更醒目
                var ic = MakeText(innerGo.transform, pickedForSlot.iconChar, 20, TagColor(pickedForSlot.comboTag), _font);
                AddShadow(ic, new Color(0, 0, 0, 0.5f), new Vector2(1, -1));
                // 槽位 stats — 过滤 0 + 颜色区分 (正绿/负红)
                string SlotRichStat(string icon, int v) {
                    if (v == 0) return null;
                    string sign = v > 0 ? "+" : "";
                    string color = v > 0 ? "#80ffa0" : "#ff7070";
                    return $"<color={color}>{icon}{sign}{v}</color>";
                }
                var slotStatParts = new List<string>();
                slotStatParts.Add(SlotRichStat("攻", pickedForSlot.atkBonus));
                slotStatParts.Add(SlotRichStat("生",  pickedForSlot.hpBonus));
                slotStatParts.Add(SlotRichStat("防", pickedForSlot.defBonus));
                slotStatParts.RemoveAll(s => s == null);
                MakeText(innerGo.transform, slotStatParts.Count > 0 ? string.Join(" ", slotStatParts) : "—", 10, new Color(0.8f, 0.95f, 0.85f, 0.9f), _font);
                MakeText(innerGo.transform, pickedForSlot.sourceMonsterName, 10, new Color(0.75f, 0.85f, 0.95f, 0.9f), _font);
                var hint = MakeText(innerGo.transform, $"新 · {partNames[i]}", 12, accentTeal, _font);
                hint.fontStyle = FontStyle.Bold;
            }
            else if (currentOrgan[slot] != null && currentOrgan[slot].def != null)
            {
                // — 已装组件 —
                var def = currentOrgan[slot].def;
                img.color = new Color(slateDeep.r, slateDeep.g, slateDeep.b, 0.45f);
                Destroy(cellGo.GetComponent<UnityEngine.UI.Outline>());
                var tagC = TagColor(def.comboTag);
                var tagO = new Color(tagC.r, tagC.g, tagC.b, 0.55f);
                AddOutline(cellGo, tagO);  // comboTag 色 outline 暗示已装
                MakeText(innerGo.transform, def.iconChar, 20, tagC, _font);
                MakeText(innerGo.transform, def.sourceMonsterName, 10, new Color(0.85f, 0.90f, 0.97f), _font);
                MakeText(innerGo.transform, partNames[i], 12, new Color(0.82f, 0.87f, 0.95f), _font);
            }
            else
            {
                // — 空槽 —
                img.color = new Color(slateDeep.r, slateDeep.g, slateDeep.b, 0.32f);
                Destroy(cellGo.GetComponent<UnityEngine.UI.Outline>());
                var emptyO = new Color(accentTeal.r, accentTeal.g, accentTeal.b, 0.22f);
                AddOutline(cellGo, emptyO);  // accent 青极淡 outline 暗示"可装"
                MakeText(innerGo.transform, "防", 16, new Color(0.70f, 0.78f, 0.88f), _font);
                MakeText(innerGo.transform, partNames[i], 12, new Color(0.75f, 0.82f, 0.92f), _font);
            }
        }

        // — 总属性对比预览 —
        BuildSummary();
        // ★ 套装进度摘要刷新 (选/取消选择时联动)
        BuildComboText();
    }

    /// <summary>构建总属性对比行: 当前 → 预期 (Δ)</summary>
    void BuildSummary()
    {
        if (_summaryText == null) return;

        // — 1. 计算当前已装组件总加成 —
        int curAtk = 0, curHp = 0, curDef = 0;
        var bas = BioAssemblySystem.Instance;
        if (bas != null)
        {
            curAtk = bas.TotalAtkBonus();
            curHp = bas.TotalHpBonus();
            curDef = bas.TotalDefBonus();
        }

        // — 2. 计算预期值 (当前值 - 被替换器官加成 + 新选中器官加成) —
        int projAtk = curAtk, projHp = curHp, projDef = curDef;
        var partSlots = new[] { PartSlot.Head, PartSlot.Torso, PartSlot.ArmL, PartSlot.ArmR, PartSlot.Legs };
        foreach (var slot in partSlots)
        {
            // 这个槽位当前有没有已装组件
            InstalledOrgan existing = null;
            if (bas != null) existing = bas.GetSlotPublic(slot);

            // 这个槽位有没有新选中的组件
            var pickedForSlot = _picked.Find(p => p.slot == slot);
            if (pickedForSlot != null)
            {
                // 先减去旧的 (如果有)
                if (existing != null && existing.def != null)
                {
                    projAtk -= existing.def.atkBonus;
                    projHp  -= existing.def.hpBonus;
                    projDef -= existing.def.defBonus;
                }
                // 再加新的
                projAtk += pickedForSlot.atkBonus;
                projHp  += pickedForSlot.hpBonus;
                projDef += pickedForSlot.defBonus;
            }
        }

        // — 3. 构建 RichText —
        string FormatDelta(string icon, int cur, int proj)
        {
            int delta = proj - cur;
            string deltaStr = delta == 0 ? "(0)" :
                              delta > 0 ? $"(+{delta})" :
                              $"({delta})";
            string deltaColor = delta > 0 ? "#80ffa0" : delta < 0 ? "#ff7070" : "#c8d0dc";
            string curStr = cur == 0 ? "0" : cur > 0 ? $"+{cur}" : $"{cur}";
            string projStr = proj == 0 ? "0" : proj > 0 ? $"+{proj}" : $"{proj}";
            string projColor = proj > cur ? "#80ffa0" : proj < cur ? "#ff7070" : "#e8ecf4";
            return $"{icon}<color=#d8dce8>{curStr}</color>→<color={projColor}>{projStr}</color> <color={deltaColor}>{deltaStr}</color>";
        }

        if (_picked.Count == 0)
        {
            _summaryText.text = $"当前总加成  ATK{FormatStat(curAtk)}  HP{FormatStat(curHp)}  DEF{FormatStat(curDef)}  <color=#c8d0dc>选器官看预期</color>";
        }
        else
        {
            var parts = new List<string>();
            parts.Add(FormatDelta("攻", curAtk, projAtk));
            parts.Add(FormatDelta("生", curHp, projHp));
            parts.Add(FormatDelta("防", curDef, projDef));
            _summaryText.text = string.Join("  ", parts);
        }
    }

    static string FormatStat(int v) => v == 0 ? "0" : v > 0 ? $"+{v}" : $"{v}";

    // ==================== ★ 套装预览 (方案1+2 核心) ====================

    struct ComboPreview
    {
        public ComboRule rule;
        public int tagCount;    // requiredTags 命中次数
        public int seenCount;   // 不同 tag 种类数 (chaos_fusion 用)
        public bool triggered;
    }

    static readonly PartSlot[] _previewSlots = { PartSlot.Head, PartSlot.Torso, PartSlot.ArmL, PartSlot.ArmR, PartSlot.Legs };

    /// <summary>
    /// 模拟套装状态: 当前 5 槽 + 已选组件 (_picked) + 可选的 incoming (预览"装上这张"后).
    /// 复刻 BioAssemblySystem.CheckComboRule 的判定逻辑 (纯 tag 类规则; corrupt_symbiosis 依赖动态污染值, 预览跳过).
    /// </summary>
    List<ComboPreview> PreviewComboState(OrganDefinition incoming)
    {
        var bas = BioAssemblySystem.Instance;
        var sim = new Dictionary<PartSlot, OrganDefinition>();
        foreach (var s in _previewSlots)
        {
            var cur = bas != null ? bas.GetSlotPublic(s) : null;
            sim[s] = cur != null && cur.def != null ? cur.def : null;
        }
        foreach (var p in _picked) sim[p.slot] = p;      // 已选组件按槽覆盖
        if (incoming != null) sim[incoming.slot] = incoming;

        var result = new List<ComboPreview>();
        ComboDatabase.EnsureInitialized();
        foreach (var rule in ComboDatabase.GetAll())
        {
            if (rule.id == "corrupt_symbiosis") continue;   // 污染条件动态变化, 不做静态预览

            int tagCount = 0;
            var seen = new HashSet<ComboTag>();
            bool hasBoss = false;
            int filled = 0;
            foreach (var s in _previewSlots)
            {
                var d = sim[s];
                if (d == null) continue;
                filled++;
                if (d.comboTag == ComboTag.None) continue;
                foreach (var req in rule.requiredTags)
                {
                    if (d.comboTag == req) { tagCount++; seen.Add(d.comboTag); break; }
                }
                if (d.isBossOrgan) hasBoss = true;
            }

            bool triggered;
            if (rule.id == "singularity") triggered = filled >= 5 && hasBoss;
            else if (rule.id == "chaos_fusion") triggered = seen.Count >= 4;
            else triggered = tagCount >= rule.minTagCount;

            result.Add(new ComboPreview { rule = rule, tagCount = tagCount, seenCount = seen.Count, triggered = triggered });
        }
        return result;
    }

    /// <summary>套装进度摘要 (slotArea 右上): 激活中的 + 差 1 件就完成的</summary>
    void BuildComboText()
    {
        if (_comboText == null) return;
        var parts = new List<string>();
        foreach (var pr in PreviewComboState(null))
        {
            if (pr.triggered)
            {
                parts.Add($"<color=#ffd45e>★{pr.rule.displayName}✓</color>");
            }
            else if (pr.rule.minTagCount >= 2)
            {
                int cur = pr.rule.id == "chaos_fusion" ? pr.seenCount : pr.tagCount;
                int need = pr.rule.id == "chaos_fusion" ? 4 : pr.rule.minTagCount;
                if (cur > 0 && need - cur <= 1)   // 只亮出"差一件就成"的, 避免信息过载
                    parts.Add($"{pr.rule.displayName}{cur}/{need}");
            }
        }
        _comboText.text = parts.Count > 0 ? string.Join("  ", parts) : "<color=#8a93a5>套装: 同类标签可组合</color>";
    }

    void OnConfirm()
    {
        if (_picked.Count < pickCountMin)
        {
            ShowHint($"至少选择 {pickCountMin} 个组件");
            return;
        }
        Confirmed = true;
        ResultOrgans = new List<OrganDefinition>(_picked);
        _onConfirm?.Invoke(ResultOrgans);
        DestroyOverlay();
    }

    void OnSkip()
    {
        Confirmed = true;
        ResultOrgans = new List<OrganDefinition>();
        _onConfirm?.Invoke(ResultOrgans);
        DestroyOverlay();
    }

    void ShowHint(string msg)
    {
        if (_hintText == null) return;
        _hintText.text = msg;
        _hintText.gameObject.SetActive(true);
        CancelInvoke(nameof(HideHint));
        Invoke(nameof(HideHint), 2f);
    }

    void HideHint()
    {
        if (_hintText != null) _hintText.gameObject.SetActive(false);
    }

    // ==================== 销毁 ====================

    void DestroyOverlay()
    {
        if (_overlay != null)
        {
            StartCoroutine(FadeOutAndDestroy(_cg, 0.2f));
            _overlay = null;
        }
    }

    // ==================== 辅助方法 ====================

    IEnumerator FadeIn(CanvasGroup cg, float dur)
    {
        float t = 0;
        while (t < dur) { t += Time.unscaledDeltaTime; cg.alpha = Mathf.Clamp01(t / dur); yield return null; }
        cg.alpha = 1f;
    }

    IEnumerator FadeOutAndDestroy(CanvasGroup cg, float dur)
    {
        float t = 0;
        while (t < dur) { t += Time.unscaledDeltaTime; cg.alpha = 1f - t / dur; yield return null; }
        if (cg != null && cg.gameObject != null) Destroy(cg.gameObject);
    }

    Text MakeText(Transform parent, string s, int size, Color c, Font f)
    {
        var go = new GameObject("Txt", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = f; t.fontSize = size; t.color = c; t.alignment = TextAnchor.MiddleCenter;
        t.fontStyle = FontStyle.Bold;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = Mathf.Max(14, size - 6);  // 原12+size-8 → 14+size-6 整体抬高
        t.resizeTextMaxSize = size;
        t.enabled = true; t.text = s;
        return t;
    }

    GameObject MakeBtn(Transform parent, string label, int size, Color c, Font f, System.Action onClick)
    {
        var go = new GameObject("Btn", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = new Color(Mathf.Max(c.r * 0.2f, 0.08f), Mathf.Max(c.g * 0.2f, 0.06f), Mathf.Max(c.b * 0.25f, 0.10f), 0.50f);
        AddOutline(go, c);
        var tGo = new GameObject("Label", typeof(RectTransform));
        tGo.transform.SetParent(go.transform, false);
        var tRT = tGo.GetComponent<RectTransform>();
        tRT.anchorMin = Vector2.zero; tRT.anchorMax = Vector2.one;
        tRT.sizeDelta = Vector2.zero;
        var t = tGo.AddComponent<Text>();
        t.font = f; t.fontSize = size; t.color = c; t.alignment = TextAnchor.MiddleCenter;
        t.fontStyle = FontStyle.Bold;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = Mathf.Max(14, size - 4);  // 原12+size-6 → 14+size-4 整体抬高
        t.resizeTextMaxSize = size;
        t.enabled = true; t.text = label;
        AddShadow(t, new Color(0, 0, 0, 0.4f), new Vector2(1, -1));
        go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
        return go;
    }

    void AddOutline(GameObject go, Color c)
    {
        var existing = go.GetComponent<UnityEngine.UI.Outline>();
        if (existing != null) Destroy(existing);
        var o = go.AddComponent<UnityEngine.UI.Outline>();
        o.effectColor = c; o.effectDistance = new Vector2(2, -2);
    }

    /// <summary>AddOutline 重载 — 可指定 effectDistance</summary>
    void AddOutline(GameObject go, Color c, Vector2 effectDist)
    {
        var existing = go.GetComponent<UnityEngine.UI.Outline>();
        if (existing != null) Destroy(existing);
        var o = go.AddComponent<UnityEngine.UI.Outline>();
        o.effectColor = c; o.effectDistance = effectDist;
    }

    void AddShadow(Graphic g, Color c, Vector2 d)
    {
        var sh = g.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        sh.effectColor = c; sh.effectDistance = d;
    }

    static string ColorHex(Color c) => $"#{(int)(c.r*255):X2}{(int)(c.g*255):X2}{(int)(c.b*255):X2}";

    // ==================== Tag / Passive 映射 ====================

    static Color TagColor(ComboTag tag)
    {
        // 统一 slate 家族细分色 (无紫/棕乱色调, 视觉协调)
        switch (tag)
        {
            case ComboTag.Animal: return new Color(0.55f, 0.62f, 0.52f);  // 绿灰
            case ComboTag.Plant:  return new Color(0.40f, 0.62f, 0.45f);  // 青绿灰
            case ComboTag.Bug:    return new Color(0.58f, 0.55f, 0.48f);  // 黄灰
            case ComboTag.Mech:   return new Color(0.42f, 0.52f, 0.65f);  // 蓝灰
            case ComboTag.Void:   return new Color(0.50f, 0.45f, 0.60f);  // 紫灰 (极淡)
            case ComboTag.Chaos:  return new Color(0.55f, 0.45f, 0.48f);  // 红灰
            case ComboTag.Boss:   return new Color(0.10f, 0.78f, 0.62f);  // ★ accent 青 (唯一彩色)
            default:              return new Color(0.55f, 0.60f, 0.70f);  // MidGray
        }
    }

    static string TagName(ComboTag tag)
    {
        switch (tag)
        {
            case ComboTag.Animal: return "兽 动物";
            case ComboTag.Plant:  return "植 植物";
            case ComboTag.Bug:    return "虫 虫类";
            case ComboTag.Mech:   return "械 机械";
            case ComboTag.Void:   return "虚 虚空";
            case ComboTag.Chaos:  return "混 混沌";
            case ComboTag.Boss:   return "王 Boss";
            default: return "—";
        }
    }

    /// <summary>根据 ComboTag → 4 大流派标签 (快攻/坦克/吸血/混乱)</summary>
    static string FactionLabel(ComboTag tag)
    {
        switch (tag)
        {
            case ComboTag.Animal:
            case ComboTag.Chaos:
            case ComboTag.Boss:
                return "[快攻] 快攻";
            case ComboTag.Plant:
            case ComboTag.Mech:
                return "DEF 坦克";
            case ComboTag.Bug:
                return "[吸血] 吸血";
            case ComboTag.Void:
                return "[混乱] 混乱";
            default:
                return "";
        }
    }

    static string PassiveName(PassiveEffect pe, float val)
    {
        string fmt = val >= 1 ? $"{val:0}" : $"{val*100:0}%";
        switch (pe)
        {
            case PassiveEffect.None: return "—";
            case PassiveEffect.RegenPerTurn: return $"每回合回 {fmt} HP";
            case PassiveEffect.BleedOnHit: return $"概率流血 {fmt}";
            case PassiveEffect.FirstStrike: return $"先攻概率 {fmt}";
            case PassiveEffect.CritRate: return $"暴击率 {fmt}";
            case PassiveEffect.DodgeRate: return $"闪避率 {fmt}";
            case PassiveEffect.DefReduceEnemy: return $"降低敌人 DEF {(int)val}";
            case PassiveEffect.AoeAttack: return "AOE 攻击";
            case PassiveEffect.IgnoreDef: return $"无视 DEF {fmt}";
            case PassiveEffect.MultiAttack: return "额外攻击一次";
            case PassiveEffect.PoisonDot: return $"中毒 每回合 {fmt} 伤害";
            case PassiveEffect.SilkWebStun: return $"概率眩晕 {fmt}";
            case PassiveEffect.PhaseDodge: return $"相位躲避 {fmt}";
            case PassiveEffect.LifeSteal: return $"吸血 {fmt}";
            case PassiveEffect.FearChance: return $"概率恐惧 {fmt}";
            case PassiveEffect.CounterChance: return $"DEF {fmt} 反击概率";
            case PassiveEffect.OverloadCdReduction: return $" CD -{fmt}";
            case PassiveEffect.PollutionDrain: return $" {fmt} 减少污染";
            case PassiveEffect.PollutionDamage: return " 污染爆发";
            default: return pe.ToString();
        }
    }
}
