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
            canvasGo.transform.SetParent(transform.parent, false);
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
        }
        _font = CanvasUIManager.F();

        // Overlay
        var ovGo = new GameObject("OrganSelectOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        ovGo.transform.SetParent(canvas.transform, false);
        var ovRT = ovGo.GetComponent<RectTransform>();
        ovRT.anchorMin = Vector2.zero; ovRT.anchorMax = Vector2.one;
        ovRT.sizeDelta = Vector2.zero;
        _cg = ovGo.GetComponent<CanvasGroup>();
        _cg.alpha = 0; _cg.blocksRaycasts = true;
        var ovImg = ovGo.GetComponent<Image>();
        ovImg.color = new Color(0, 0, 0, 0.6f);
        _overlay = ovGo;

        // 面板背景
        var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelGo.transform.SetParent(ovGo.transform, false);
        var panelRT = panelGo.GetComponent<RectTransform>();
        panelRT.anchorMin = new Vector2(0.5f, 0.5f); panelRT.anchorMax = new Vector2(0.5f, 0.5f);
        panelRT.sizeDelta = new Vector2(900, 1400);
        panelRT.anchoredPosition = Vector2.zero;
        var panelImg = panelGo.GetComponent<Image>();
        panelImg.color = panelBg;
        AddOutline(panelGo, new Color(0.3f, 0.7f, 1f, 0.25f));

        // 标题
        var titleGo = new GameObject("Title", typeof(RectTransform));
        titleGo.transform.SetParent(panelGo.transform, false);
        var titleRT = titleGo.GetComponent<RectTransform>();
        titleRT.anchorMin = titleRT.anchorMax = new Vector2(0.5f, 1f);
        titleRT.pivot = new Vector2(0.5f, 1f);
        titleRT.anchoredPosition = new Vector2(0, -60);
        titleRT.sizeDelta = new Vector2(800, 80);
        var titleTxt = MakeText(titleGo.transform, $"🧬 从 <color={ColorHex(accentGreen)}>{_monsterName}</color> 身上拆器官", 42, Color.white, _font);
        AddShadow(titleTxt, new Color(0, 0, 0, 0.6f), new Vector2(2, -2));

        // 副标题
        var subTxt = MakeText(panelGo.transform, "点击选择 " + pickCountMin + "-" + pickCountMax + " 个器官装入手套", 24, new Color(0.8f, 0.85f, 0.95f), _font);
        PinTop(subTxt.rectTransform, titleRT, -70, 0, 60);

        // ===== 器官选择区 =====
        var gridGo = new GameObject("Grid", typeof(RectTransform));
        gridGo.transform.SetParent(panelGo.transform, false);
        var gridRT = gridGo.GetComponent<RectTransform>();
        gridRT.anchorMin = gridRT.anchorMax = new Vector2(0.5f, 0.5f);
        gridRT.pivot = new Vector2(0.5f, 0.5f);
        gridRT.sizeDelta = new Vector2(820, 720);
        gridRT.anchoredPosition = new Vector2(0, 100);

        // 2 列布局
        int cols = 2;
        float cellW = 400;
        float cellH = 330;
        float gapX = 20;
        float gapY = 30;

        for (int i = 0; i < _available.Count; i++)
        {
            var def = _available[i];
            int col = i % cols;
            int row = i / cols;
            float x = -cellW / 2f + col * (cellW + gapX) + gapX / 2f;
            float y = cellH / 2f - row * (cellH + gapY) - gapY / 2f;

            var cellGo = BuildOrganCell(gridGo.transform, def, cellW, cellH);
            var rt = cellGo.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(x, y);
        }

        // ===== 当前槽位状态 =====
        _slotRows = new GameObject("SlotRow", typeof(RectTransform)).GetComponent<RectTransform>();
        _slotRows.SetParent(panelGo.transform, false);
        _slotRows.anchorMin = _slotRows.anchorMax = new Vector2(0.5f, 0f);
        _slotRows.pivot = new Vector2(0.5f, 0f);
        _slotRows.sizeDelta = new Vector2(800, 80);
        _slotRows.anchoredPosition = new Vector2(0, 340);
        BuildSlotRow();

        // ===== 确认/跳过按钮 =====
        var confirmBtn = MakeBtn(panelGo.transform, "[ 确认拼装 ]", 32, accentGreen, _font, OnConfirm);
        var confRT = confirmBtn.GetComponent<RectTransform>();
        confRT.anchorMin = confRT.anchorMax = new Vector2(0.5f, 0f);
        confRT.pivot = new Vector2(0.5f, 0f);
        confRT.sizeDelta = new Vector2(360, 72);
        confRT.anchoredPosition = new Vector2(-190, 180);
        confRT.SetParent(panelGo.transform, true);
        // 重新 anchor

        // 算了直接手动摆 btn
        Destroy(confirmBtn);
        var okBtn = MakeBtn(panelGo.transform, "✅ 确认拼装", 28, accentGreen, _font, OnConfirm);
        var okRT = okBtn.GetComponent<RectTransform>();
        PinBottomCenterLeft(okRT, panelRT, new Vector2(-190, 180), 360, 72);

        var skipBtn = MakeBtn(panelGo.transform, "⏭ 跳过 (直接附身)", 22, new Color(0.7f, 0.7f, 0.85f), _font, OnSkip);
        var skRT = skipBtn.GetComponent<RectTransform>();
        PinBottomCenterLeft(skRT, panelRT, new Vector2(190, 180), 320, 60);

        _hintText = MakeText(panelGo.transform, "", 18, accentRed, _font);
        var hintRT = _hintText.rectTransform;
        hintRT.anchorMin = hintRT.anchorMax = new Vector2(0.5f, 0f);
        hintRT.pivot = new Vector2(0.5f, 0f);
        hintRT.sizeDelta = new Vector2(600, 30);
        hintRT.anchoredPosition = new Vector2(0, 100);
        _hintText.gameObject.SetActive(false);

        // Fade in
        StartCoroutine(FadeIn(_cg, 0.2f));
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

        // 图标
        var iconGo = new GameObject("Icon", typeof(RectTransform));
        iconGo.transform.SetParent(go.transform, false);
        var iconRT = iconGo.GetComponent<RectTransform>();
        iconRT.anchorMin = iconRT.anchorMax = new Vector2(0.5f, 1f);
        iconRT.pivot = new Vector2(0.5f, 1f);
        iconRT.sizeDelta = new Vector2(w, 120);
        iconRT.anchoredPosition = new Vector2(0, -10);
        var iconTxt = MakeText(iconGo.transform, def.iconChar, 68, TagColor(def.comboTag), _font);
        AddShadow(iconTxt, new Color(0, 0, 0, 0.5f), new Vector2(2, -2));

        // 名称
        var nameTxt = MakeText(go.transform, def.displayName, 26, Color.white, _font);
        var nRT = nameTxt.rectTransform;
        nRT.anchorMin = nRT.anchorMax = new Vector2(0.5f, 1f);
        nRT.pivot = new Vector2(0.5f, 1f);
        nRT.sizeDelta = new Vector2(w - 20, 36);
        nRT.anchoredPosition = new Vector2(0, -125);
        AddShadow(nameTxt, new Color(0, 0, 0, 0.55f), new Vector2(1, -1));

        // 标签
        var tagTxt = MakeText(go.transform, TagName(def.comboTag), 18, TagColor(def.comboTag), _font);
        var tRT = tagTxt.rectTransform;
        tRT.anchorMin = tRT.anchorMax = new Vector2(0.5f, 1f);
        tRT.pivot = new Vector2(0.5f, 1f);
        tRT.sizeDelta = new Vector2(200, 28);
        tRT.anchoredPosition = new Vector2(0, -162);

        // 属性加成
        var stats = "";
        if (def.atkBonus != 0) stats += $"ATK+{def.atkBonus} ";
        if (def.hpBonus != 0) stats += $"HP+{def.hpBonus} ";
        if (def.defBonus != 0) stats += $"DEF+{def.defBonus} ";
        var statTxt = MakeText(go.transform, stats.Trim(), 20, new Color(0.9f, 0.9f, 1f), _font);
        var sRT = statTxt.rectTransform;
        sRT.anchorMin = sRT.anchorMax = new Vector2(0.5f, 1f);
        sRT.pivot = new Vector2(0.5f, 1f);
        sRT.sizeDelta = new Vector2(w - 20, 28);
        sRT.anchoredPosition = new Vector2(0, -195);

        // 被动
        string passiveText = PassiveName(def.passiveType, def.passiveValue);
        var passTxt = MakeText(go.transform, passiveText, 18, new Color(0.8f, 0.9f, 1f), _font);
        var pRT = passTxt.rectTransform;
        pRT.anchorMin = pRT.anchorMax = new Vector2(0.5f, 1f);
        pRT.pivot = new Vector2(0.5f, 1f);
        pRT.sizeDelta = new Vector2(w - 20, 48);
        pRT.anchoredPosition = new Vector2(0, -225);
        passTxt.horizontalOverflow = HorizontalWrapMode.Wrap;

        // Boss 标记
        if (def.isBossOrgan || def.isEliteOrgan)
        {
            var bossTxt = MakeText(go.transform, def.isBossOrgan ? "👑 BOSS 器官" : "💠 精英器官", 14, def.isBossOrgan ? new Color(1f, 0.85f, 0.3f) : accentCyan, _font);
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

        var partSlots = new[] { PartSlot.Head, PartSlot.Torso, PartSlot.ArmL, PartSlot.ArmR, PartSlot.Legs };
        var partNames = new[] { "头", "躯干", "左臂", "右臂", "腿" };
        var currentOrgan = new Dictionary<PartSlot, InstalledOrgan>();
        foreach (var s in partSlots) currentOrgan[s] = BioAssemblySystem.Instance != null ? BioAssemblySystem.Instance.GetSlotPublic(s) : null;

        float slotW = 140;
        float slotH = 70;
        float gap = 15;
        float totalW = 5 * slotW + 4 * gap;
        float startX = -totalW / 2f + slotW / 2f;

        for (int i = 0; i < 5; i++)
        {
            var slot = partSlots[i];
            float x = startX + i * (slotW + gap);

            var cellGo = new GameObject("slot_" + partNames[i], typeof(RectTransform), typeof(Image));
            cellGo.transform.SetParent(_slotRows.transform, false);
            var rt = cellGo.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(slotW, slotH);
            rt.anchoredPosition = new Vector2(x, 0);
            var img = cellGo.GetComponent<Image>();
            img.color = new Color(0.06f, 0.05f, 0.1f, 0.85f);
            AddOutline(cellGo, new Color(0.3f, 0.5f, 0.7f, 0.4f));

            // 槽位名
            MakeText(cellGo.transform, partNames[i], 16, new Color(0.6f, 0.7f, 0.85f), _font);

            // 已装器官 (如果选了的器官装在这个槽)
            OrganDefinition pickedForSlot = _picked.Find(p => p.slot == slot);
            if (pickedForSlot != null)
            {
                var organTxt = MakeText(cellGo.transform, pickedForSlot.iconChar, 28, TagColor(pickedForSlot.comboTag), _font);
                var oRT = organTxt.rectTransform;
                oRT.anchorMin = oRT.anchorMax = new Vector2(0.5f, 0.5f);
                oRT.pivot = new Vector2(0.5f, 0.5f);
                oRT.sizeDelta = new Vector2(slotW, slotH);
                oRT.anchoredPosition = Vector2.zero;
                cellGo.GetComponent<Image>().color = new Color(0.1f, 0.2f, 0.15f, 0.9f);
                var ol = cellGo.GetComponent<UnityEngine.UI.Outline>();
                if (ol != null) Destroy(ol);
                AddOutline(cellGo, accentGreen);
            }
            else if (currentOrgan[slot] != null)
            {
                // 显示当前已装
                var organTxt = MakeText(cellGo.transform, currentOrgan[slot].def.iconChar, 22, TagColor(currentOrgan[slot].def.comboTag), _font);
                var oRT = organTxt.rectTransform;
                oRT.anchorMin = oRT.anchorMax = new Vector2(0.5f, 0.5f);
                oRT.pivot = new Vector2(0.5f, 0.5f);
                oRT.sizeDelta = new Vector2(slotW, slotH);
                oRT.anchoredPosition = Vector2.zero;
            }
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
        t.fontStyle = FontStyle.Bold; t.horizontalOverflow = HorizontalWrapMode.Overflow;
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
        t.fontStyle = FontStyle.Bold; t.horizontalOverflow = HorizontalWrapMode.Overflow;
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
