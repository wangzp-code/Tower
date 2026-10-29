using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BioAssembly;

/// <summary>
/// 生物拼装 HUD —— Step 2 UI
/// 战斗界面左下角 5 槽横排显示当前拼装状态
/// 污染 >= 30% 时失控器官轻微抖动, >= 60% 时紫色 + 红色警告闪烁
/// Combo 触发时调 CanvasUIManager.ShowFlashBanner 播动画
/// </summary>
public class BioAssemblyHUD : MonoBehaviour
{
    public static BioAssemblyHUD Instance { get; private set; }

    // ===== 配置 =====
    [Header("位置")]
    // 540×960 Canvas: 战斗按钮区 anchorMin.y=0.08→anchorMax.y=0.30 (Y=77~288)
    // HUD slotHeight=100 + combo bar ≈ 180px 总高 → 需 anchoredY ≥ 300 才能完全避开
    public float anchoredX = 0f;
    public float anchoredY = 320f;        // 从底部往上 320px (避开 0~288 的战斗按钮区)
    public float slotWidth = 100f;       // 单槽宽度
    public float slotHeight = 100f;      // 单槽高度
    public float slotGap = 12f;          // 槽间距

    [Header("污染阈值 (和 BioAssemblySystem 一致)")]
    public float chaosStartPollution = 30f;
    public float chaosActivePollution = 60f;

    // ===== 运行时 =====
    RectTransform _rootRT;
    readonly RectTransform[] _slotRTs = new RectTransform[5];
    readonly Image[] _slotImgs = new Image[5];
    readonly Image[] _slotOutlines = new Image[5];
    readonly Text[] _slotIcons = new Text[5];
    readonly Text[] _slotChaosMarks = new Text[5];
    Text _comboBarText;
    RectTransform _comboBarRT;
    Image _comboBarBg;
    CanvasGroup _cg;
    Font _font;
    Canvas _canvas;

    // 抖动用
    float[] _chaosTimers = new float[5];
    float _chaosActiveTimer;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        gameObject.name = "BioAssemblyHUD";
    }

    bool _built;

    void Start()
    {
        // 订阅 GameManager 状态切换 —— 只在 Playing/Combat 时构建
        var gm = GameManager.Instance;
        if (gm != null)
        {
            gm.OnGameStateChanged += HandleGameStateChanged;
            HandleGameStateChanged(gm.CurrentState);
        }
        else
        {
            // 兜底: 默认隐藏, 等 GameManager 就绪后状态切换事件会重新触发
            gameObject.SetActive(false);
        }
    }

    void OnDestroy()
    {
        var gm = GameManager.Instance;
        if (gm != null) gm.OnGameStateChanged -= HandleGameStateChanged;

        var bas = BioAssemblySystem.Instance;
        if (bas != null)
        {
            bas.OnOrganChanged -= HandleOrganChanged;
            bas.OnComboTriggered -= HandleComboTriggered;
            bas.OnOrganChaos -= HandleOrganChaos;
            bas.OnChaosFusion -= HandleChaosFusion;
            bas.OnBodyComplete -= HandleBodyComplete;
        }
    }

    void HandleGameStateChanged(GameManager.GameState state)
    {
        try
        {
            // HUD 只在"战斗"或"战斗中暂停"显示
            // Playing = 地图探索, 不显示; MainMenu = 菜单, 不显示
            bool show = state == GameManager.GameState.Combat
                     || state == GameManager.GameState.Paused;

            if (show)
            {
                if (!_built)
                {
                    BuildHUD();
                    HookEvents();
                    StartCoroutine(UpdateLoop());
                    _built = true;
                }
                if (_rootRT != null) _rootRT.gameObject.SetActive(true);
                RefreshAll();
            }
            else
            {
                // 地图探索 / 菜单 / 过场 / GameOver → 隐藏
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
        bas.OnComboTriggered += HandleComboTriggered;
        bas.OnOrganChaos += HandleOrganChaos;
        bas.OnChaosFusion += HandleChaosFusion;
        bas.OnBodyComplete += HandleBodyComplete;
    }

    IEnumerator UpdateLoop()
    {
        var wait = new WaitForSeconds(0.05f);
        while (true)
        {
            try { UpdateChaosVisuals(); }
            catch (System.Exception e) { Debug.LogWarning($"[BioAssemblyHUD] UpdateLoop: {e.Message}"); }
            yield return wait;
        }
    }

    // ==================== 构建 ====================

    void BuildHUD()
    {
        Canvas canvas = null;
        var uiMgr = CanvasUIManager.Instance;
        if (uiMgr != null) canvas = uiMgr.GetComponentInChildren<Canvas>();

        if (canvas == null)
        {
            // Fallback: 自己造一个 Canvas
            var canvasGo = new GameObject("BioAssemblyHUD_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(540, 960);
            scaler.matchWidthOrHeight = 0.5f;
        }
        _font = CanvasUIManager.F();
        _canvas = canvas;

        // Root — 底部中间锚定, 避开底部战斗按钮区 (anchoredY=120)
        var rootGo = new GameObject("BioAssemblyHUD", typeof(RectTransform));
        rootGo.transform.SetParent(_canvas.transform, false);
        _rootRT = rootGo.GetComponent<RectTransform>();
        _rootRT.anchorMin = new Vector2(0.5f, 0f);
        _rootRT.anchorMax = new Vector2(0.5f, 0f);
        _rootRT.pivot = new Vector2(0.5f, 0f);
        _rootRT.sizeDelta = new Vector2(5 * slotWidth + 4 * slotGap, slotHeight + 80);
        _rootRT.anchoredPosition = new Vector2(anchoredX, anchoredY);

        // CanvasGroup for fade
        _cg = rootGo.AddComponent<CanvasGroup>();
        _cg.alpha = 1f;

        // 5 个槽
        var partSlots = new[] { PartSlot.Head, PartSlot.Torso, PartSlot.ArmL, PartSlot.ArmR, PartSlot.Legs };
        for (int i = 0; i < 5; i++)
        {
            float x = i * (slotWidth + slotGap);
            float y = 10;

            var slotGo = new GameObject("Slot_" + partSlots[i], typeof(RectTransform), typeof(Image));
            slotGo.transform.SetParent(_rootRT, false);
            var rt = slotGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(0, 0);
            rt.pivot = new Vector2(0, 0);
            rt.sizeDelta = new Vector2(slotWidth, slotHeight);
            rt.anchoredPosition = new Vector2(x, y);

            var img = slotGo.GetComponent<Image>();
            img.color = new Color(0.06f, 0.04f, 0.1f, 0.75f);
            _slotImgs[i] = img;
            _slotRTs[i] = rt;

            // Outline (用 Image 画, 更稳定)
            var olGo = new GameObject("Outline", typeof(RectTransform), typeof(Image));
            olGo.transform.SetParent(slotGo.transform, false);
            var olRT = olGo.GetComponent<RectTransform>();
            olRT.anchorMin = Vector2.zero; olRT.anchorMax = Vector2.one;
            olRT.sizeDelta = new Vector2(6, 6);
            olRT.anchoredPosition = Vector2.zero;
            var olImg = olGo.GetComponent<Image>();
            olImg.color = new Color(0.3f, 0.5f, 0.7f, 0.4f);
            olImg.raycastTarget = false;
            _slotOutlines[i] = olImg;

            // 图标 (emoji or character)
            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Text));
            iconGo.transform.SetParent(slotGo.transform, false);
            var iconRT = iconGo.GetComponent<RectTransform>();
            iconRT.anchorMin = iconRT.anchorMax = new Vector2(0.5f, 0.5f);
            iconRT.pivot = new Vector2(0.5f, 0.5f);
            iconRT.sizeDelta = new Vector2(slotWidth, slotHeight);
            iconRT.anchoredPosition = Vector2.zero;
            var iconTxt = iconGo.GetComponent<Text>();
            iconTxt.font = _font; iconTxt.fontSize = Mathf.FloorToInt(slotHeight * 0.6f);
            iconTxt.color = new Color(0.4f, 0.4f, 0.5f, 0.5f);
            iconTxt.alignment = TextAnchor.MiddleCenter; iconTxt.raycastTarget = false;
            _slotIcons[i] = iconTxt;

            // 槽位名 (底部小字)
            var nameGo = new GameObject("Name", typeof(RectTransform), typeof(Text));
            nameGo.transform.SetParent(slotGo.transform, false);
            var nRT = nameGo.GetComponent<RectTransform>();
            nRT.anchorMin = nRT.anchorMax = new Vector2(0.5f, 0f);
            nRT.pivot = new Vector2(0.5f, 0f);
            nRT.sizeDelta = new Vector2(slotWidth, 20);
            nRT.anchoredPosition = new Vector2(0, -2);
            var nTxt = nameGo.GetComponent<Text>();
            nTxt.font = _font; nTxt.fontSize = 14;
            nTxt.color = new Color(0.55f, 0.6f, 0.7f, 0.7f);
            nTxt.alignment = TextAnchor.MiddleCenter; nTxt.raycastTarget = false;
            nTxt.text = partSlots[i] switch
            {
                PartSlot.Head => "头",
                PartSlot.Torso => "躯干",
                PartSlot.ArmL => "左臂",
                PartSlot.ArmR => "右臂",
                PartSlot.Legs => "腿",
                _ => "?"
            };

            // 失控标记 (默认隐藏)
            var chaosGo = new GameObject("Chaos", typeof(RectTransform), typeof(Text));
            chaosGo.transform.SetParent(slotGo.transform, false);
            var cRT = chaosGo.GetComponent<RectTransform>();
            cRT.anchorMin = new Vector2(1f, 1f); cRT.anchorMax = new Vector2(1f, 1f);
            cRT.pivot = new Vector2(1f, 1f);
            cRT.sizeDelta = new Vector2(28, 28);
            cRT.anchoredPosition = new Vector2(-4, -4);
            var cTxt = chaosGo.GetComponent<Text>();
            cTxt.font = _font; cTxt.fontSize = 18;
            cTxt.color = new Color(1f, 0.3f, 0.3f, 0.9f);
            cTxt.alignment = TextAnchor.MiddleCenter; cTxt.raycastTarget = false;
            cTxt.text = "⚠";
            chaosGo.SetActive(false);
            _slotChaosMarks[i] = cTxt;
        }

        // ===== Combo 条 (5 槽上方) =====
        var cbGo = new GameObject("ComboBar", typeof(RectTransform), typeof(Image));
        cbGo.transform.SetParent(_rootRT, false);
        _comboBarRT = cbGo.GetComponent<RectTransform>();
        _comboBarRT.anchorMin = new Vector2(0, 1); _comboBarRT.anchorMax = new Vector2(1, 1);
        _comboBarRT.pivot = new Vector2(0.5f, 1f);
        _comboBarRT.sizeDelta = new Vector2(0, 36);
        _comboBarRT.anchoredPosition = new Vector2(0, -4);

        _comboBarBg = cbGo.GetComponent<Image>();
        _comboBarBg.color = new Color(0.1f, 0.05f, 0.2f, 0.85f);
        _comboBarBg.raycastTarget = false;

        var cbTxtGo = new GameObject("ComboText", typeof(RectTransform), typeof(Text));
        cbTxtGo.transform.SetParent(cbGo.transform, false);
        var cbT = cbTxtGo.GetComponent<RectTransform>();
        cbT.anchorMin = cbT.anchorMax = new Vector2(0.5f, 0.5f);
        cbT.pivot = new Vector2(0.5f, 0.5f);
        cbT.sizeDelta = new Vector2(_rootRT.sizeDelta.x - 20, 32);
        cbT.anchoredPosition = Vector2.zero;

        _comboBarText = cbTxtGo.GetComponent<Text>();
        _comboBarText.font = _font;
        _comboBarText.fontSize = 16;
        _comboBarText.color = new Color(0.7f, 0.7f, 0.8f, 0.9f);
        _comboBarText.alignment = TextAnchor.MiddleCenter;
        _comboBarText.raycastTarget = false;
        _comboBarText.text = "🧬 拼装系统就绪 — 附身怪物获取器官";

        // 初始刷新
        RefreshAll();
    }

    // ==================== 刷新 ====================

    void HandleOrganChanged(PartSlot slot, InstalledOrgan organ)
    {
        RefreshSlot(slot);
        RefreshComboBar();
    }

    void HandleComboTriggered(ComboResult result)
    {
        CanvasUIManager.Instance?.ShowFlashBanner(
            $"{result.emoji} {result.displayName}!",
            new Color(0.3f, 1f, 0.7f), 2.5f);
        RefreshComboBar();
    }

    void HandleOrganChaos(PartSlot slot)
    {
        int idx = (int)slot;
        if (idx >= 0 && idx < 5)
        {
            _slotChaosMarks[idx].gameObject.SetActive(true);
            _chaosTimers[idx] = 0f;
        }
    }

    void HandleChaosFusion()
    {
        // 全槽紫色闪烁 + 黑场 2s
        StartCoroutine(ChaosFusionAnim());
    }

    /// <summary>5 槽全满 — 炫酷拼装完成特效</summary>
    void HandleBodyComplete()
    {
        StartCoroutine(BodyCompleteAnim());
    }

    System.Collections.IEnumerator BodyCompleteAnim()
    {
        // 1. 横幅提示
        CanvasUIManager.Instance?.ShowFlashBanner("✨ 身体拼装完成！", new Color(0.5f, 1f, 0.8f), 3.0f);

        // 2. 脉冲放大 + 彩虹轮廓闪烁
        float dur = 1.8f;
        float t = 0;
        while (t < dur)
        {
            t += Time.deltaTime;
            float p = t / dur;

            // root 脉冲缩放 (1→1.15→1)
            float pulse = 1f + Mathf.Sin(p * Mathf.PI) * 0.12f;
            _rootRT.localScale = new Vector3(pulse, pulse, 1f);

            // 每个槽彩虹轮廓循环
            for (int i = 0; i < 5; i++)
            {
                if (_slotOutlines[i] == null) continue;
                float hue = (p + i * 0.2f) % 1f;
                _slotOutlines[i].color = Color.HSVToRGB(hue, 0.9f, 1f);
                var c = _slotOutlines[i].color; c.a = 0.9f; _slotOutlines[i].color = c;

                // 槽背景闪白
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
            CanvasUIManager.Instance.ShowFlashBanner("💀 污染融合！所有器官重组...", new Color(0.7f, 0.2f, 1f), 2.5f);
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
        if (_comboBarText == null) return;
        var bas = BioAssemblySystem.Instance;
        if (bas == null)
        {
            _comboBarText.text = "🧬 拼装系统就绪";
            return;
        }

        var combos = bas.DetectAllCombos();
        int filled = bas.FilledCount;

        if (combos.Count > 0)
        {
            var parts = new List<string>();
            foreach (var c in combos) parts.Add($"{c.emoji}{c.displayName}");
            _comboBarText.text = $"✨ {string.Join("  ", parts)}";
            _comboBarText.color = new Color(0.5f, 1f, 0.7f, 1f);
            _comboBarBg.color = new Color(0.15f, 0.25f, 0.1f, 0.9f);
        }
        else if (filled > 0)
        {
            _comboBarText.text = $"🧬 已装 {filled}/5 器官 — 继续拼装触发 Combo";
            _comboBarText.color = new Color(0.7f, 0.7f, 0.8f, 0.9f);
            _comboBarBg.color = new Color(0.1f, 0.05f, 0.2f, 0.85f);
        }
        else
        {
            _comboBarText.text = "🧬 附身怪物获取器官";
            _comboBarText.color = new Color(0.5f, 0.5f, 0.6f, 0.8f);
            _comboBarBg.color = new Color(0.08f, 0.04f, 0.15f, 0.6f);
        }
    }

    void RefreshSlot(PartSlot slot)
    {
        int i = (int)slot;
        if (i < 0 || i >= 5) return;
        var bas = BioAssemblySystem.Instance;
        if (bas == null) return;

        var organ = bas.GetSlotPublic(slot);
        if (organ == null || organ.def == null)
        {
            // 空槽
            _slotIcons[i].text = "";
            _slotIcons[i].color = new Color(0.4f, 0.4f, 0.5f, 0.3f);
            _slotImgs[i].color = new Color(0.06f, 0.04f, 0.1f, 0.55f);
            _slotOutlines[i].color = new Color(0.25f, 0.4f, 0.6f, 0.3f);
            _slotChaosMarks[i].gameObject.SetActive(false);
            return;
        }

        // 有器官
        _slotIcons[i].text = organ.def.iconChar;
        _slotIcons[i].color = TagColor(organ.def.comboTag);

        // 污染联动视觉
        float p = GetPollution();
        if (p >= chaosActivePollution)
        {
            _slotImgs[i].color = new Color(0.15f, 0.05f, 0.2f, 0.95f);
            _slotOutlines[i].color = new Color(1f, 0.3f, 1f, 0.6f);
            if (organ.isChaos) _slotChaosMarks[i].gameObject.SetActive(true);
        }
        else if (p >= chaosStartPollution)
        {
            _slotImgs[i].color = new Color(0.1f, 0.07f, 0.15f, 0.9f);
            _slotOutlines[i].color = new Color(0.6f, 0.4f, 0.8f, 0.5f);
        }
        else
        {
            _slotImgs[i].color = new Color(0.07f, 0.05f, 0.12f, 0.85f);
            _slotOutlines[i].color = TagColor(organ.def.comboTag);
            var _tmpC = _slotOutlines[i].color; _tmpC.a = 0.5f; _slotOutlines[i].color = _tmpC;
        }
    }

    void UpdateChaosVisuals()
    {
        float p = GetPollution();

        // 30-60%: 已装器官轻微抖动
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
                        Vector2 orig = new Vector2(i * (slotWidth + slotGap), 10);
                        rt.anchoredPosition = orig + new Vector2(Random.Range(-3f, 3f), Random.Range(-2f, 2f));
                    }
                }
            }
        }
        else if (p >= chaosActivePollution)
        {
            // 60%+: 更激烈的抖动 + 失控标记红色闪烁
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
                        Vector2 orig = new Vector2(i * (slotWidth + slotGap), 10);
                        rt.anchoredPosition = orig + new Vector2(Random.Range(-5f, 5f), Random.Range(-4f, 4f));
                    }
                }
                // 失控标记闪烁
                if (_slotChaosMarks[i].gameObject.activeSelf)
                {
                    float t = Time.time;
                    _slotChaosMarks[i].color = new Color(1f, 0.2f, 0.2f, Mathf.PingPong(t * 4f, 0.9f));
                }
            }
        }
        else
        {
            // 恢复原位
            for (int i = 0; i < 5; i++)
            {
                _chaosTimers[i] = 0f;
                var rt = _slotRTs[i];
                if (rt != null)
                {
                    Vector2 orig = new Vector2(i * (slotWidth + slotGap), 10);
                    if ((rt.anchoredPosition - orig).sqrMagnitude > 0.01f)
                        rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, orig, 0.3f);
                }
                _slotChaosMarks[i].gameObject.SetActive(false);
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
}
