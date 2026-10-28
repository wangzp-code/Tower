using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BioAssembly;

/// <summary>
/// 附身器官选择面板 —— Step 2 UI
/// QTE 成功后弹出: 从目标怪身上选 2 个器官装入身体槽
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

    /// <summary>最终选中的器官 (供调用方安装)</summary>
    public List<OrganDefinition> ResultOrgans { get; private set; }

    // ===== 配置 =====
    public int pickCountMin = 1;
    public int pickCountMax = 2;
    public Color panelBg = new Color(0.05f, 0.03f, 0.08f, 0.94f);
    public Color accentGreen = new Color(0.3f, 1f, 0.7f);
    public Color accentCyan  = new Color(0.4f, 0.9f, 1f);
    public Color accentPurple = new Color(0.75f, 0.4f, 1f);
    public Color accentRed = new Color(1f, 0.35f, 0.3f);

    // ===== 运行时 =====
    readonly List<OrganDefinition> _picked = new List<OrganDefinition>();
    readonly List<OrganDefinition> _available = new List<OrganDefinition>();
    System.Action<List<OrganDefinition>> _onConfirm;
    string _monsterName;
    Font _font;
    RectTransform _slotRows;
    Text _slotLabel;
    Text _hintText;
    Text _countdownText;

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
    /// <param name="onConfirm">玩家确认选择后的回调 (传入选中的器官列表)</param>
    public void Show(string monsterId, System.Action<List<OrganDefinition>> onConfirm)
    {
        _onConfirm = onConfirm;
        Confirmed = false;
        ResultOrgans = null;
        _picked.Clear();
        _available.Clear();

        // 从 OrganDatabase 拿这只怪的全部器官
        var all = OrganDatabase.GetByMonster(monsterId);
        if (all == null || all.Count == 0)
        {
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
        _countdownText.text = secs > 0 ? $"⏱ {secs}s" : "⏱ 0s";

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
            _countdownText.color = accentGreen;
        }
    }

    // ==================== UI 构建 ====================

    void BuildOverlay()
    {
        // 获取 Canvas
        var uiMgr = CanvasUIManager.Instance;
        Canvas canvas = null;
        if (uiMgr != null) canvas = uiMgr.GetComponentInChildren<Canvas>();
        if (canvas == null)
        {
            var canvasGo = new GameObject("OrganSelect_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform.parent != null ? transform.parent : gameObject.transform, false);
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
        }
        _font = CanvasUIManager.F();

        // Overlay — 全屏覆盖
        var ovGo = new GameObject("OrganSelectOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        ovGo.transform.SetParent(canvas.transform, false);
        var ovRT = ovGo.GetComponent<RectTransform>();
        ovRT.anchorMin = Vector2.zero; ovRT.anchorMax = Vector2.one;
        ovRT.sizeDelta = Vector2.zero;
        ovRT.offsetMin = Vector2.zero; ovRT.offsetMax = Vector2.zero;
        _cg = ovGo.GetComponent<CanvasGroup>();
        _cg.alpha = 0; _cg.blocksRaycasts = true;
        var ovImg = ovGo.GetComponent<Image>();
        ovImg.color = new Color(0, 0, 0, 0.6f);
        _overlay = ovGo;

        // ===============================================
        // 面板 (referenceResolution 1080×1920)
        // 用 bottom-anchored 固定像素布局 (最稳):
        //   Panel  : 四边 anchor (0.05, 0.03) → (0.95, 0.97)
        //   Header : 从 panel top 往下 140px
        //   Subtitle: Header 下 50px
        //   Grid   : 2x2 卡片, 从 Subtitle 下开始, 高度=panel剩余-top-bottom
        //   SlotRow: 底部 260px (含标题)
        //   Btns   : 底部 180px
        //   hint   : SlotRow 和 Btns 之间 40px
        // ===============================================

        // 面板背景
        var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelGo.transform.SetParent(ovGo.transform, false);
        var panelRT = panelGo.GetComponent<RectTransform>();
        panelRT.anchorMin = new Vector2(0.06f, 0.04f);
        panelRT.anchorMax = new Vector2(0.94f, 0.96f);
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;
        var panelImg = panelGo.GetComponent<Image>();
        panelImg.color = panelBg;
        AddOutline(panelGo, new Color(0.3f, 0.7f, 1f, 0.25f));

        // ===== Btn 区: 从 panel 底部锚定 180px 高 =====
        var btnContainerGo = new GameObject("Btns", typeof(RectTransform));
        btnContainerGo.transform.SetParent(panelGo.transform, false);
        PinBottom(btnContainerGo.transform, panelGo.transform, new Vector2(40, 40), 1000, 180);
        var btnHLG = btnContainerGo.AddComponent<HorizontalLayoutGroup>();
        btnHLG.spacing = 18;
        btnHLG.childAlignment = TextAnchor.MiddleCenter;
        btnHLG.childControlWidth = true;
        btnHLG.childControlHeight = true;
        btnHLG.childForceExpandWidth = true;
        btnHLG.childForceExpandHeight = true;

        var okBtn = MakeBtn(btnContainerGo.transform, "✅ 确认拼装", 28, accentGreen, _font, OnConfirm);
        var okRT = okBtn.GetComponent<RectTransform>();
        okRT.sizeDelta = new Vector2(0, 0);

        var skipBtn = MakeBtn(btnContainerGo.transform, "⏭ 跳过附身", 22, new Color(0.7f, 0.7f, 0.85f), _font, OnSkip);
        var skRT = skipBtn.GetComponent<RectTransform>();
        skRT.sizeDelta = new Vector2(0, 0);

        // ===== hint: Btn 上方 20px 间隔, 40px 高 =====
        _hintText = MakeText(panelGo.transform, "", 18, accentRed, _font);
        var hintRT = _hintText.rectTransform;
        PinBottom(_hintText.transform, panelGo.transform, new Vector2(60, 240), 960, 40);
        _hintText.alignment = TextAnchor.MiddleCenter;
        _hintText.gameObject.SetActive(false);

        // ===== SlotRow: hint 上方 20px 间隔, 300px 高 =====
        var slotAreaGo = new GameObject("SlotArea", typeof(RectTransform));
        slotAreaGo.transform.SetParent(panelGo.transform, false);
        PinBottom(slotAreaGo.transform, panelGo.transform, new Vector2(30, 300), 1020, 300);

        // SlotArea 内部标题
        var slotAreaTitle = MakeText(slotAreaGo.transform, "身体槽位状态", 18, new Color(0.5f, 0.65f, 0.85f), _font);
        var satRT = slotAreaTitle.rectTransform;
        satRT.anchorMin = new Vector2(0.02f, 0.88f);
        satRT.anchorMax = new Vector2(0.98f, 1f);
        satRT.offsetMin = Vector2.zero; satRT.offsetMax = Vector2.zero;
        slotAreaTitle.alignment = TextAnchor.MiddleLeft;

        // 分隔线 (SlotRow 顶部)
        var dividerGo = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        dividerGo.transform.SetParent(slotAreaGo.transform, false);
        var divRT = dividerGo.GetComponent<RectTransform>();
        divRT.anchorMin = new Vector2(0.02f, 1f);
        divRT.anchorMax = new Vector2(0.98f, 1f);
        divRT.pivot = new Vector2(0.5f, 1f);
        divRT.sizeDelta = new Vector2(0, 2);
        divRT.anchoredPosition = new Vector2(0, -4);
        dividerGo.GetComponent<Image>().color = new Color(0.4f, 0.6f, 0.9f, 0.5f);

        // 5 槽 (占 SlotArea 剩余空间, 标题以下)
        _slotRows = new GameObject("SlotRow", typeof(RectTransform)).GetComponent<RectTransform>();
        _slotRows.SetParent(slotAreaGo.transform, false);
        _slotRows.anchorMin = new Vector2(0.02f, 0.02f);
        _slotRows.anchorMax = new Vector2(0.98f, 0.82f);
        _slotRows.offsetMin = Vector2.zero;
        _slotRows.offsetMax = Vector2.zero;

        // ===== Grid: SlotRow 上方 30px 间隔, 高度 = 到 subtitle 为止 =====
        var gridGo = new GameObject("Grid", typeof(RectTransform));
        gridGo.transform.SetParent(panelGo.transform, false);
        var gridRT = gridGo.GetComponent<RectTransform>();
        // Grid bottom = slotArea bottom + slotArea height + 30 gap = 300 + 300 + 30 = 630
        // Grid top = panel height - header(140) - subtitle(60) - gaps
        // 简化: 等一帧后用 LayoutGridNextFrame 动态算
        gridRT.anchorMin = new Vector2(0.04f, 0.38f);
        gridRT.anchorMax = new Vector2(0.96f, 0.84f);
        gridRT.offsetMin = Vector2.zero;
        gridRT.offsetMax = Vector2.zero;

        int cols = 2;
        int rows = Mathf.Max(1, Mathf.CeilToInt((float)_available.Count / cols));
        float gapX = 14;
        float gapY = 14;
        StartCoroutine(LayoutGridNextFrame(gridRT, gridGo, cols, rows, gapX, gapY));

        // ===== Subtitle: panel top 往下 200px =====
        var subTxt = MakeText(panelGo.transform, "点击选择 " + pickCountMin + "-" + pickCountMax + " 个器官装入手套", 22, new Color(0.7f, 0.75f, 0.9f), _font);
        var subRT = subTxt.rectTransform;
        PinTop(subTxt.transform, panelGo.transform, new Vector2(40, 200), 1000, 50);
        subTxt.alignment = TextAnchor.MiddleLeft;

        // ===== Header: panel top 往下 60px, 高度 120px =====
        var titleGo = new GameObject("Title", typeof(RectTransform));
        titleGo.transform.SetParent(panelGo.transform, false);
        PinTop(titleGo.transform, panelGo.transform, new Vector2(40, 60), 1000, 120);
        var titleHLG = titleGo.AddComponent<HorizontalLayoutGroup>();
        titleHLG.spacing = 12;
        titleHLG.childAlignment = TextAnchor.MiddleLeft;
        titleHLG.childControlWidth = true;
        titleHLG.childControlHeight = true;
        titleHLG.childForceExpandWidth = true;
        titleHLG.childForceExpandHeight = true;

        var titleTxt = MakeText(titleGo.transform, $"🧬 从 <color={ColorHex(accentGreen)}>{_monsterName}</color> 身上拆器官", 36, Color.white, _font);
        titleTxt.alignment = TextAnchor.MiddleLeft;
        AddShadow(titleTxt, new Color(0, 0, 0, 0.6f), new Vector2(2, -2));

        // 倒计时 (Header 区最右侧)
        var cdGo = new GameObject("Countdown", typeof(RectTransform));
        cdGo.transform.SetParent(titleGo.transform, false);
        var cdRT = cdGo.GetComponent<RectTransform>();
        cdRT.sizeDelta = new Vector2(140, 0);
        _countdownText = MakeText(cdGo.transform, "⏱ 90s", 24, accentGreen, _font);
        _countdownText.alignment = TextAnchor.MiddleRight;
        AddShadow(_countdownText, new Color(0, 0, 0, 0.6f), new Vector2(1, -1));

        // Fade in
        StartCoroutine(FadeIn(_cg, 0.2f));
    }

    /// <summary>锚定到 parent 底部, 距 bottom offsetY, 宽 w 高 h</summary>
    static void PinBottom(Transform child, Transform parent, Vector2 offset, float w, float h)
    {
        var rt = child as RectTransform;
        var pRT = parent as RectTransform;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(offset.x, offset.y);
    }

    /// <summary>锚定到 parent 顶部, 距 top offsetY, 宽 w 高 h</summary>
    static void PinTop(Transform child, Transform parent, Vector2 offset, float w, float h)
    {
        var rt = child as RectTransform;
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(offset.x, -offset.y);
    }

    /// <summary>
    /// 下一帧获取 gridRT 实际尺寸后, 按比例摆 2x2 卡片
    /// </summary>
    IEnumerator LayoutGridNextFrame(RectTransform gridRT, GameObject gridGo, int cols, int rows, float gapX, float gapY)
    {
        yield return null; // 等 Layout 计算完

        BuildSlotRow(); // slotRows 也需要等 anchor 计算完

        float gw = gridRT.rect.width;
        float gh = gridRT.rect.height;
        if (gw < 100) gw = 700; // fallback
        if (gh < 100) gh = 600;

        float cellW = (gw - gapX * (cols - 1)) / cols;
        float cellH = (gh - gapY * (rows - 1)) / rows;
        cellW = Mathf.Min(cellW, 380);
        cellH = Mathf.Min(cellH, 300);

        for (int i = 0; i < _available.Count; i++)
        {
            var def = _available[i];
            int col = i % cols;
            int row = i / cols;
            float x = -gw / 2f + cellW / 2f + col * (cellW + gapX);
            float y = gh / 2f - cellH / 2f - row * (cellH + gapY);

            var cellGo = BuildOrganCell(gridGo.transform, def, cellW, cellH);
            var rt = cellGo.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(cellW, cellH);
            rt.anchoredPosition = new Vector2(x, y);
        }
    }

    GameObject BuildOrganCell(Transform parent, OrganDefinition def, float w, float h)
    {
        var go = new GameObject("Cell_" + def.id, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(w, h);

        var img = go.GetComponent<Image>();
        img.color = new Color(0.1f, 0.08f, 0.15f, 0.92f);
        AddOutline(go, TagColor(def.comboTag));

        // 用 VerticalLayoutGroup 自动排列内部内容
        var innerGo = new GameObject("Inner", typeof(RectTransform));
        innerGo.transform.SetParent(go.transform, false);
        var innerRT = innerGo.GetComponent<RectTransform>();
        innerRT.anchorMin = new Vector2(0, 0); innerRT.anchorMax = new Vector2(1, 1);
        innerRT.offsetMin = new Vector2(10, 8); innerRT.offsetMax = new Vector2(-10, -8);
        var vlg = innerGo.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 2;
        vlg.padding = new RectOffset(0, 0, 4, 4);
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlHeight = true;
        vlg.childControlWidth = true;
        vlg.childForceExpandHeight = false;
        vlg.childForceExpandWidth = true;

        // 图标 (emoji / 单字)
        var iconGo = new GameObject("Icon", typeof(RectTransform));
        iconGo.transform.SetParent(innerGo.transform, false);
        var iconRT = iconGo.GetComponent<RectTransform>();
        iconRT.sizeDelta = new Vector2(0, h * 0.32f);
        var iconTxt = MakeText(iconGo.transform, def.iconChar, Mathf.FloorToInt(h * 0.28f), TagColor(def.comboTag), _font);
        AddShadow(iconTxt, new Color(0, 0, 0, 0.5f), new Vector2(2, -2));

        // 名称
        var nameFontSize = Mathf.Max(14, Mathf.FloorToInt(h * 0.11f));
        var nameTxt = MakeText(innerGo.transform, def.displayName, nameFontSize, Color.white, _font);
        AddShadow(nameTxt, new Color(0, 0, 0, 0.55f), new Vector2(1, -1));

        // 标签
        var tagFontSize = Mathf.Max(10, Mathf.FloorToInt(h * 0.075f));
        var tagTxt = MakeText(innerGo.transform, TagName(def.comboTag), tagFontSize, TagColor(def.comboTag), _font);

        // 属性加成
        var stats = "";
        if (def.atkBonus != 0) stats += $"ATK+{def.atkBonus} ";
        if (def.hpBonus != 0) stats += $"HP+{def.hpBonus} ";
        if (def.defBonus != 0) stats += $"DEF+{def.defBonus} ";
        var statFontSize = Mathf.Max(11, Mathf.FloorToInt(h * 0.08f));
        var statTxt = MakeText(innerGo.transform, stats.Trim().Length > 0 ? stats.Trim() : "—", statFontSize, new Color(0.9f, 0.9f, 1f), _font);

        // 被动
        string passiveText = PassiveName(def.passiveType, def.passiveValue);
        var passFontSize = Mathf.Max(10, Mathf.FloorToInt(h * 0.07f));
        var passTxt = MakeText(innerGo.transform, passiveText, passFontSize, new Color(0.8f, 0.9f, 1f), _font);
        passTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
        passTxt.verticalOverflow = VerticalWrapMode.Overflow;

        // Boss 标记
        if (def.isBossOrgan || def.isEliteOrgan)
        {
            var bossFontSize = Mathf.Max(9, Mathf.FloorToInt(h * 0.06f));
            var bossTxt = MakeText(go.transform, def.isBossOrgan ? "👑 BOSS" : "💠 精英", bossFontSize, def.isBossOrgan ? new Color(1f, 0.85f, 0.3f) : accentCyan, _font);
            var bRT = bossTxt.rectTransform;
            bRT.anchorMin = new Vector2(0f, 0f); bRT.anchorMax = new Vector2(0f, 0f);
            bRT.pivot = new Vector2(0f, 0f);
            bRT.sizeDelta = new Vector2(200, 24);
            bRT.anchoredPosition = new Vector2(10, 10);
        }

        // 点击按钮
        var btn = go.GetComponent<Button>();
        btn.onClick.AddListener(() => TogglePick(def, go));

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
                ShowHint($"⚠ 最多选择 {pickCountMax} 个器官");
                return;
            }
            _picked.Add(def);
        }

        // 视觉反馈: 选中的边框变绿
        var img = cellGo.GetComponent<Image>();
        if (picked)
        {
            img.color = new Color(0.1f, 0.08f, 0.15f, 0.92f);
            var ol = cellGo.GetComponent<UnityEngine.UI.Outline>();
            if (ol != null) Destroy(ol);
            AddOutline(cellGo, TagColor(def.comboTag));
        }
        else
        {
            img.color = new Color(0.12f, 0.2f, 0.15f, 0.92f);
            var ol = cellGo.GetComponent<UnityEngine.UI.Outline>();
            if (ol != null) Destroy(ol);
            AddOutline(cellGo, accentGreen);
        }

        // 更新槽位显示
        BuildSlotRow();
        _hintText.gameObject.SetActive(false);
    }

    void BuildSlotRow()
    {
        if (_slotRows == null) return;
        // 清空旧子元素
        for (int i = _slotRows.childCount - 1; i >= 0; i--) Destroy(_slotRows.GetChild(i).gameObject);

        // 确保有 HorizontalLayoutGroup
        var hlg = _slotRows.GetComponent<HorizontalLayoutGroup>();
        if (hlg == null)
        {
            hlg = _slotRows.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
        }

        var partSlots = new[] { PartSlot.Head, PartSlot.Torso, PartSlot.ArmL, PartSlot.ArmR, PartSlot.Legs };
        var partNames = new[] { "头", "躯干", "左臂", "右臂", "腿" };
        var currentOrgan = new Dictionary<PartSlot, InstalledOrgan>();
        foreach (var s in partSlots) currentOrgan[s] = BioAssemblySystem.Instance != null ? BioAssemblySystem.Instance.GetSlotPublic(s) : null;

        for (int i = 0; i < 5; i++)
        {
            var slot = partSlots[i];
            var cellGo = new GameObject("slot_" + partNames[i], typeof(RectTransform), typeof(Image));
            cellGo.transform.SetParent(_slotRows.transform, false);
            var rt = cellGo.GetComponent<RectTransform>();
            var img = cellGo.GetComponent<Image>();
            img.color = new Color(0.06f, 0.05f, 0.1f, 0.85f);
            AddOutline(cellGo, new Color(0.3f, 0.5f, 0.7f, 0.4f));

            // 内部用 VerticalLayoutGroup 叠图标+名字
            var innerGo = new GameObject("Inner", typeof(RectTransform));
            innerGo.transform.SetParent(cellGo.transform, false);
            var innerRT = innerGo.GetComponent<RectTransform>();
            innerRT.anchorMin = Vector2.zero; innerRT.anchorMax = Vector2.one;
            innerRT.offsetMin = Vector2.zero; innerRT.offsetMax = Vector2.zero;
            var ivlg = innerGo.AddComponent<VerticalLayoutGroup>();
            ivlg.spacing = 2;
            ivlg.padding = new RectOffset(4, 4, 4, 4);
            ivlg.childAlignment = TextAnchor.MiddleCenter;
            ivlg.childControlHeight = true;
            ivlg.childControlWidth = true;
            ivlg.childForceExpandHeight = true;
            ivlg.childForceExpandWidth = true;

            // 已装器官图标 (如果选了的器官装在这个槽)
            OrganDefinition pickedForSlot = _picked.Find(p => p.slot == slot);
            if (pickedForSlot != null)
            {
                var organTxt = MakeText(innerGo.transform, pickedForSlot.iconChar, 24, TagColor(pickedForSlot.comboTag), _font);
                var oRT = organTxt.rectTransform;
                oRT.sizeDelta = new Vector2(0, 0);
                cellGo.GetComponent<Image>().color = new Color(0.1f, 0.2f, 0.15f, 0.9f);
                var ol = cellGo.GetComponent<UnityEngine.UI.Outline>();
                if (ol != null) Destroy(ol);
                AddOutline(cellGo, accentGreen);
            }
            else if (currentOrgan[slot] != null)
            {
                // 显示当前已装
                var organTxt = MakeText(innerGo.transform, currentOrgan[slot].def.iconChar, 22, TagColor(currentOrgan[slot].def.comboTag), _font);
                var oRT = organTxt.rectTransform;
                oRT.sizeDelta = new Vector2(0, 0);
            }

            // 槽位名 (始终显示)
            var nameFontSize = Mathf.Max(10, Mathf.FloorToInt(_slotRows.rect.height * 0.22f));
            MakeText(innerGo.transform, partNames[i], nameFontSize, new Color(0.6f, 0.7f, 0.85f), _font);
        }
    }

    void OnConfirm()
    {
        if (_picked.Count < pickCountMin)
        {
            ShowHint($"⚠ 至少选择 {pickCountMin} 个器官");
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
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = Mathf.Max(8, size - 10);
        t.resizeTextMaxSize = size;
        t.enabled = true; t.text = s;
        return t;
    }

    GameObject MakeBtn(Transform parent, string label, int size, Color c, Font f, System.Action onClick)
    {
        var go = new GameObject("Btn", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = new Color(Mathf.Max(c.r * 0.2f, 0.05f), Mathf.Max(c.g * 0.2f, 0.03f), Mathf.Max(c.b * 0.25f, 0.08f), 0.94f);
        AddOutline(go, c);
        var tGo = new GameObject("Label", typeof(RectTransform));
        tGo.transform.SetParent(go.transform, false);
        var tRT = tGo.GetComponent<RectTransform>();
        tRT.anchorMin = Vector2.zero; tRT.anchorMax = Vector2.one;
        tRT.sizeDelta = Vector2.zero;
        var t = tGo.AddComponent<Text>();
        t.font = f; t.fontSize = size; t.color = c; t.alignment = TextAnchor.MiddleCenter;
        t.fontStyle = FontStyle.Bold;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = Mathf.Max(8, size - 8);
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

    void AddShadow(Graphic g, Color c, Vector2 d)
    {
        var sh = g.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        sh.effectColor = c; sh.effectDistance = d;
    }

    static string ColorHex(Color c) => $"#{(int)(c.r*255):X2}{(int)(c.g*255):X2}{(int)(c.b*255):X2}";

    void PinTop(RectTransform child, RectTransform parentTop, float yOffset, float anchorX, float h)
    {
        child.anchorMin = new Vector2(anchorX, 1f); child.anchorMax = new Vector2(anchorX, 1f);
        child.pivot = new Vector2(anchorX, 1f);
        child.sizeDelta = new Vector2(child.sizeDelta.x == 0 ? 800 : child.sizeDelta.x, h);
        child.anchoredPosition = new Vector2(0, yOffset);
    }

    void PinBottomCenterLeft(RectTransform rt, RectTransform parent, Vector2 posFromBottom, float w, float h)
    {
        rt.anchorMin = new Vector2(0.5f, 0f); rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = posFromBottom;
    }

    // ==================== Tag / Passive 映射 ====================

    static Color TagColor(ComboTag tag)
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
            default: return new Color(0.7f, 0.7f, 0.85f);
        }
    }

    static string TagName(ComboTag tag)
    {
        switch (tag)
        {
            case ComboTag.Animal: return "🐾 动物";
            case ComboTag.Plant: return "🌿 植物";
            case ComboTag.Bug: return "🦠 虫类";
            case ComboTag.Mech: return "⚙️ 机械";
            case ComboTag.Void: return "🌑 虚空";
            case ComboTag.Chaos: return "🌋 混沌";
            case ComboTag.Boss: return "👑 Boss";
            default: return "—";
        }
    }

    static string PassiveName(PassiveEffect pe, float val)
    {
        string fmt = val >= 1 ? $"{val:0}" : $"{val*100:0}%";
        switch (pe)
        {
            case PassiveEffect.None: return "—";
            case PassiveEffect.RegenPerTurn: return $"💚 每回合回 {fmt} HP";
            case PassiveEffect.BleedOnHit: return $"🩸 {fmt} 概率流血";
            case PassiveEffect.FirstStrike: return $"⚡ {fmt} 先攻概率";
            case PassiveEffect.CritRate: return $"💥 {fmt} 暴击率";
            case PassiveEffect.DodgeRate: return $"👟 {fmt} 闪避率";
            case PassiveEffect.DefReduceEnemy: return $"🛠 降低敌人 DEF {(int)val}";
            case PassiveEffect.AoeAttack: return "🌊 AOE 攻击";
            case PassiveEffect.IgnoreDef: return $"🔧 {fmt} 无视 DEF";
            case PassiveEffect.MultiAttack: return "⚔ 额外一次攻击";
            case PassiveEffect.PoisonDot: return $"☠ {fmt} DOT";
            case PassiveEffect.SilkWebStun: return $"🕸 {fmt} 概率眩晕";
            case PassiveEffect.PhaseDodge: return $"🌫 {fmt} 相位躲避";
            case PassiveEffect.LifeSteal: return $"🩸 吸血 {fmt}";
            case PassiveEffect.FearChance: return $"😱 {fmt} 恐惧";
            case PassiveEffect.CounterChance: return $"🛡 {fmt} 反击概率";
            case PassiveEffect.OverloadCdReduction: return $"🔄 CD -{fmt}";
            case PassiveEffect.PollutionDrain: return $"💠 {fmt} 减少污染";
            case PassiveEffect.PollutionDamage: return "🔮 污染爆发";
            default: return pe.ToString();
        }
    }
}
