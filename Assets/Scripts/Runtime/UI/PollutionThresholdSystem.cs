using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 污染阈值抉择系统 — 污染满 30/60/90% 触发弹窗
/// 每个阈值只触发一次，通过 PlayerPrefs 记录
/// </summary>
public class PollutionThresholdSystem : MonoBehaviour
{
    public static PollutionThresholdSystem Instance { get; private set; }

    public float threshold30 = 30f;
    public float threshold60 = 60f;
    public float threshold90 = 90f;

    Canvas _canvas;
    RectTransform _overlay;
    Text _titleText;
    Text _descText;
    Text _optAText;
    Text _optBText;
    GameObject _optABtn;
    GameObject _optBBtn;
    int _pendingThreshold; // 30/60/90

    bool _triggered30, _triggered60, _triggered90;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        gameObject.name = "PollutionThresholdSystem";
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>新 run 开始时重置所有阈值触发标志 —— Bug#3 修复</summary>
    public void ResetTriggers()
    {
        _triggered30 = false;
        _triggered60 = false;
        _triggered90 = false;
    }

    void Update()
    {
        if (_overlay != null) return; // 弹窗中不重复触发

        var ps = PollutionSystem.Instance;
        var player = GameManager.Instance.Player;
        if (ps == null || player == null) return;
        float p = player.pollution;

        // Bug#3 安全网: 污染降到真正接近清零时自动重置所有标志
        // 只在 run 彻底重置 (如新游戏) 时才触发, 正常小幅净化不影响
        if (p < 1f)
        {
            _triggered30 = false;
            _triggered60 = false;
            _triggered90 = false;
        }

        // 只有在战斗中 / 探索中才触发（非主菜单）
        var gs = CompleteGameSystem.Instance;
        if (gs == null) return;
        var screen = gs.CurrentScreen;
        if (screen != CompleteGameSystem.RunScreen.Combat && screen != CompleteGameSystem.RunScreen.Exploration) return;

        // ★ 投放节奏: 污染阈值抵抗事件第 2 轮解锁 (前期减少系统密度, 阈值标志不置位避免跨轮误触发)
        if (!CompleteGameSystem.StageGateUnlocked(CompleteGameSystem.StageGates.PollutionResist)) return;

        //  门控: 如果任何流程弹窗正在显示 (遗产选择/替换、器官面板、祭坛抉择等), 跳过阈值检查
        // 避免附身流程刚结束就和其他弹窗抢戏
        if (gs.AnyPopupActive)
            return;

        if (p >= threshold90 && !_triggered90)
        {
            _triggered90 = true;
            ShowThresholdChoice(90);
        }
        else if (p >= threshold60 && !_triggered60)
        {
            _triggered60 = true;
            ShowThresholdChoice(60);
        }
        else if (p >= threshold30 && !_triggered30)
        {
            _triggered30 = true;
            ShowThresholdChoice(30);
        }
    }

    void ShowThresholdChoice(int threshold)
    {
        _pendingThreshold = threshold;
        BuildOverlay(threshold);
    }

    void OnOptionA() { ApplyChoice(true); DestroyOverlay(); }
    void OnOptionB() { ApplyChoice(false); DestroyOverlay(); }

    void ApplyChoice(bool choiceA)
    {
        var player = GameManager.Instance.Player;
        var ps = PollutionSystem.Instance;
        var gs = CompleteGameSystem.Instance;

        switch (_pendingThreshold)
        {
            case 30:
                if (choiceA)
                {
                    player.attackBonus += player.attack * 0.2f;
                    player.possessionBonus -= 0.05f;
                    gs?.AddCombatLog("接受变异: ATK +20%, 附身率 -5%");
                }
                else
                {
                    ps.ReducePollution(15f);
                    if (CompleteGameSystem.FragmentsUnlocked)
                    {
                        player.fragments += 1;
                        gs?.AddCombatLog("抵抗: 污染-15%, 残响+1");
                    }
                    else
                    {
                        gs?.AddCombatLog("抵抗: 污染-15%");   // ★ 碎片屏蔽期/第 4 轮解锁前: 只保留污染减免, 不提残响
                    }
                }
                break;
            case 60:
                if (choiceA)
                {
                    // 获得随机敌人 Trait (简化: 直接给 DangerOrange +5 ATK)
                    player.attackBonus += 10;CanvasUIManager.Instance?.ShowFlashBanner("[生] 获得变异 Trait: 狂暴", new Color(0.9f, 0.3f, 0.2f), 1.5f);
                    gs?.AddCombatLog("[生] 变异: ATK +10 (永久)");
                }
                else
                {
                    // 下次附身必成
                    player.possessionBonus += 2f;CanvasUIManager.Instance?.ShowFlashBanner("锚定意志: 下次附身必成功", new Color(0.3f, 0.6f, 1f), 1.5f);
                    gs?.AddCombatLog("锚定意志激活");
                }
                break;
            case 90:
                if (choiceA)
                {
                    // 污染归零, 但标记游戏要困难
                    ps.ReducePollution(999f);
                    player.defenseBonus -= Mathf.CeilToInt(player.defense * 0.3f);CanvasUIManager.Instance?.ShowFlashBanner("[吸血] 蜕变: 污染清零, DEF -30%", new Color(0.10f, 0.78f, 0.62f), 2f);
                    gs?.AddCombatLog("[吸血] 完全蜕变");
                }
                else
                {
                    // 立即死亡但解锁 Legacy (简化: 游戏结束 + 给 EP)
                    player.hp = 0;
                    player.evolutionPoints += 200;CanvasUIManager.Instance?.ShowFlashBanner("[快攻] 崩溃: HP→0, EP +200", new Color(1f, 0.2f, 0.2f), 2f);
                    gs?.AddCombatLog("[快攻] 崩溃, EP+200");
                }
                break;
        }
        GameManager.Instance?.NotifyPlayerStatsChanged();
    }

    // ————————————————————————————————————————
    void BuildOverlay(int threshold)
    {
        if (_canvas == null) _canvas = FindObjectOfType<Canvas>();
        if (_canvas == null)
        {
            var go = new GameObject("PTCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas = go.GetComponent<Canvas>();
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(540, 960);
            sc.matchWidthOrHeight = 0.5f;
        }

        var ovGo = new GameObject("PTOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(GraphicRaycaster));
        ovGo.transform.SetParent(_canvas.transform, false);
        _overlay = ovGo.GetComponent<RectTransform>();
        _overlay.anchorMin = Vector2.zero;
        _overlay.anchorMax = Vector2.one;
        _overlay.offsetMin = Vector2.zero;
        _overlay.offsetMax = Vector2.zero;
        ovGo.GetComponent<Image>().color = new Color(0.07f, 0.08f, 0.14f, 0.55f);  // slate 蓝灰遮罩, 底下隐约可见
        StartCoroutine(FadeIn(ovGo.GetComponent<CanvasGroup>(), 0.4f));

        // 中央面板 — 暗中性 slate, 不染色, 保证所有文字高对比
        var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelGo.transform.SetParent(_overlay, false);
        var panelRT = panelGo.GetComponent<RectTransform>();
        panelRT.anchorMin = new Vector2(0.5f, 0.5f);
        panelRT.anchorMax = new Vector2(0.5f, 0.5f);
        panelRT.sizeDelta = new Vector2(440, 540);
        panelRT.anchoredPosition = Vector2.zero;
        panelGo.GetComponent<Image>().color = new Color(0.13f, 0.15f, 0.24f, 0.90f);  // slate 蓝灰面板, 不偏紫

        // 装饰边 — 极低 alpha, 仅做边框不染色面板
        var edgeGo = new GameObject("Edge", typeof(RectTransform), typeof(Image));
        edgeGo.transform.SetParent(panelGo.transform, false);
        var edgeRT = edgeGo.GetComponent<RectTransform>();
        edgeRT.anchorMin = Vector2.zero;
        edgeRT.anchorMax = Vector2.one;
        edgeRT.offsetMin = new Vector2(4, 4);
        edgeRT.offsetMax = new Vector2(-4, -4);
        edgeGo.GetComponent<Image>().color = new Color(0.10f, 0.78f, 0.62f, 0.12f);  // alpha 0.12 — 几乎透明, 只显边框

        var font = ThemeUIFonts.Get();
        var (title, desc, optA, optB, tA, tB) = GetThresholdContent(threshold);

        // —— 统一用面板顶锚 (0,1) pivot(0.5,1) 从上往下堆叠 ——
        float y = -40f;  // 起始 y, 从面板顶往下 40px

        // 标题 — 亮珊瑚色, 暗底高对比
        _titleText = MakeText(panelGo.transform, title, 24, new Color(1f, 0.55f, 0.35f), font);
        PinTop(_titleText.GetComponent<RectTransform>(), ref y, 60f);

        // 描述 — 纯白, 暗底上清晰
        _descText = MakeText(panelGo.transform, desc, 15, Color.white, font);
        _descText.supportRichText = true;
        _descText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _descText.verticalOverflow = VerticalWrapMode.Truncate;
        PinTop(_descText.GetComponent<RectTransform>(), ref y, 140f);

        y -= 20f;

        // 选项 A —— 纯白字 + 暗 slate 按钮底 (红色语义留给标题/边框)
        _optABtn = MakeBtn(panelGo.transform, optA, 16, Color.white, font, OnOptionA);
        PinTop(_optABtn.GetComponent<RectTransform>(), ref y, 78f);
        _optAText = _optABtn.GetComponentInChildren<Text>();
        var aImg = _optABtn.GetComponent<Image>();
        aImg.color = new Color(0.22f, 0.14f, 0.16f, 0.92f);  // 柔危险红底, 不刺眼

        y -= 22f;

        // 选项 B —— 纯白字 + 暗 slate 按钮底
        _optBBtn = MakeBtn(panelGo.transform, optB, 16, Color.white, font, OnOptionB);
        PinTop(_optBBtn.GetComponent<RectTransform>(), ref y, 78f);
        _optBText = _optBBtn.GetComponentInChildren<Text>();
        var bImg = _optBBtn.GetComponent<Image>();
        bImg.color = new Color(0.14f, 0.20f, 0.28f, 0.92f);  // 冷静蓝 slate, 不偏黑
    }

    /// <summary>把 RectTransform 锚到面板顶, 上沿对齐到 y, 高度 h, 宽度默认 400, y 下移 h</summary>
    void PinTop(RectTransform rt, ref float y, float h, float w = 400f)
    {
        rt.anchorMin = new Vector2(0.5f, 1);
        rt.anchorMax = new Vector2(0.5f, 1);
        rt.pivot = new Vector2(0.5f, 1);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(0, y);
        y -= h;
    }

    void DestroyOverlay()
    {
        if (_overlay != null)
        {
            var cg = _overlay.GetComponent<CanvasGroup>();
            StartCoroutine(FadeOutAndDestroy(cg, 0.3f));
            _overlay = null;
        }
    }

    IEnumerator FadeIn(CanvasGroup cg, float dur)
    {
        float t = 0;
        while (t < dur) { t += Time.deltaTime; cg.alpha = t / dur; yield return null; }
        cg.alpha = 1f;
    }

    IEnumerator FadeOutAndDestroy(CanvasGroup cg, float dur)
    {
        float t = 0;
        while (t < dur) { t += Time.deltaTime; cg.alpha = 1f - t / dur; yield return null; }
        if (cg != null && cg.gameObject != null) Destroy(cg.gameObject);
    }

    // ————————————————————————————————————————
    Text MakeText(Transform parent, string s, int size, Color c, Font f)
    {
        var go = new GameObject("Txt", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.text = s; t.font = f; t.fontSize = size; t.color = c;
        t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        var o = go.AddComponent<UnityEngine.UI.Shadow>();
        o.effectColor = new Color(0f, 0f, 0f, 0.8f);
        o.effectDistance = new Vector2(2f, -2f);
        return t;
    }

    GameObject MakeBtn(Transform parent, string label, int size, Color c, Font f, System.Action onClick)
    {
        var go = new GameObject("Btn", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = new Color(0.17f, 0.20f, 0.30f, 0.92f);  // 默认 slate 蓝灰按钮底
        var tGo = new GameObject("T", typeof(RectTransform), typeof(Text));
        tGo.transform.SetParent(go.transform, false);
        var tRT = tGo.GetComponent<RectTransform>();
        tRT.anchorMin = Vector2.zero; tRT.anchorMax = Vector2.one;
        tRT.offsetMin = Vector2.zero; tRT.offsetMax = Vector2.zero;
        var t = tGo.GetComponent<Text>();
        t.font = f;
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = Mathf.Max(8, size - 8);
        t.resizeTextMaxSize = size;
        t.fontStyle = FontStyle.Bold;
        t.raycastTarget = false;
        t.enabled = true;
        t.text = label;
        t.color = c;
        var sh = tGo.AddComponent<UnityEngine.UI.Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.8f);
        sh.effectDistance = new Vector2(2f, -2f);
        go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
        return go;
    }

    // ————————————————————————————————————————
    (string title, string desc, string optA, string optB, string tA, string tB) GetThresholdContent(int thr)
    {
        switch (thr)
        {
            case 30:
                return ("变异的低语",
                        "<b>你的细胞在低语...</b>\n" +
                        "寄生虫开始显现它的意志。\n" +
                        "是抵抗，还是接受？",
                        "[接受变异] 攻击+20% 附身率-5%",
                        "[抵抗]    污染-15% 残响+1", "", "");
            case 60:
                return ("意识模糊",
                        "<b>现实开始松动...</b>\n" +
                        "你能听见敌人的记忆。\n" +
                        "吞噬，还是锚定？",
                        "[吞噬记忆] 永久攻击+10",
                        "[锚定意志] 下次附身必成功", "", "");
            case 90:
                return ("[吸血] 临界点",
                        "<b>你已不再是人类...</b>\n" +
                        "下一刻，要么蜕变，要么崩溃。\n" +
                        "此刻的选择，定义你最后的形态。",
                        "[完全蜕变] 污染清零 防御-30%",
                        "[崩溃]    HP归零 EP+200", "", "");
            default:
                return ("", "", "", "", "", "");
        }
    }
}
