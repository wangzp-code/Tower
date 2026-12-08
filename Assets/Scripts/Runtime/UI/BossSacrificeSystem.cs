using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boss 战前献祭面板 — 进入 Boss 战斗前弹出
/// 三选一: 锚点 / Legacy / 当前形态
/// 献祭带来永久或本局内 Debuff, 但给 Boss 战斗带来优势
/// </summary>
public class BossSacrificeSystem : MonoBehaviour
{
    public static BossSacrificeSystem Instance { get; private set; }

    Canvas _canvas;
    RectTransform _overlay;
    bool _active;
    public bool Confirmed { get; private set; }
    public bool IsShowing => _active;

    System.Action _onProceed;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        gameObject.name = "BossSacrificeSystem";
        DontDestroyOnLoad(gameObject);
    }

    public bool TryShow(System.Action onProceed)
    {
        if (_active) return false;
        Confirmed = false;
        _onProceed = onProceed;
        StartCoroutine(ShowPanel());
        return true;
    }

    IEnumerator ShowPanel()
    {
        _active = true;
        BuildOverlay();

        // 等待玩家选择 (最多 30s 自动跳过)
        float timeout = 30f;
        var start = Time.time;
        while (_active && Time.time - start < timeout)
            yield return null;

        // 超时自动 proceed
        if (_active)
        {
            _active = false;
            CleanupOverlay();
            _onProceed?.Invoke();
        }
    }

    // ————————————————————————————————————————
    void OnSacrificeAnchor()
    {
        var gs = CompleteGameSystem.Instance;
        var player = GameManager.Instance.Player;
        var anchor = AnchorSystem.Instance;
        if (anchor != null && AnchorSystem.Instance != null && AnchorSystem.Instance.HasAnyAnchor())
        {
            string anchorKey = AnchorSystem.Instance.GetTopAnchorKey();
            AnchorSystem.Instance.RemoveTopAnchor();
            gs?.AddCombatLog($" 献祭锚点[{anchorKey}] → Boss ATK -20%");CanvasUIManager.Instance?.ShowFlashBanner($" 锚点已献祭", new Color(0.9f, 0.4f, 0.2f), 1.5f);
            // 给 Boss 加 Debuff (找当前敌人)
            if (gs != null && gs.CurrentEnemy != null)
            {
                gs.CurrentEnemy.atk = Mathf.FloorToInt(gs.CurrentEnemy.atk * 0.8f);
            }
        }
        else
        {
            gs?.AddCombatLog("没有可献祭的锚点, 跳过");
        }
        Proceed();
    }

    void OnSacrificeLegacy()
    {
        var gs = CompleteGameSystem.Instance;
        // 简化: 直接清 30% 污染
        var ps = PollutionSystem.Instance;
        if (ps != null)
        {
            ps.ReducePollution(30f);
            gs?.AddCombatLog(" 献祭 Legacy → 污染-30%");CanvasUIManager.Instance?.ShowFlashBanner(" Legacy 已献祭", new Color(0.9f, 0.4f, 0.2f), 1.5f);
        }
        Proceed();
    }

    void OnSacrificeForm()
    {
        var gs = CompleteGameSystem.Instance;
        var player = GameManager.Instance.Player;
        // 移除当前形态, 但给强化
        gs?.AddCombatLog($" 献祭形态[{player.currentFormId}] → Boss 难度 -15%");CanvasUIManager.Instance?.ShowFlashBanner(" 形态已献祭", new Color(0.9f, 0.4f, 0.2f), 1.5f);
        if (gs != null && gs.CurrentEnemy != null)
        {
            gs.CurrentEnemy.hp = Mathf.FloorToInt(gs.CurrentEnemy.hp * 0.85f);
        }
        Proceed();
    }

    void Proceed()
    {
        _active = false;
        CleanupOverlay();
        _onProceed?.Invoke();
    }

    void OnSkip()
    {
        var gs = CompleteGameSystem.Instance;
        gs?.AddCombatLog("未献祭任何东西, Boss 按完整强度应战");
        Proceed();
    }

    // ————————————————————————————————————————
    void BuildOverlay()
    {
        if (_canvas == null) _canvas = FindObjectOfType<Canvas>();
        if (_canvas == null)
        {
            var go = new GameObject("BSCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas = go.GetComponent<Canvas>();
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(540, 960);
            sc.matchWidthOrHeight = 0.5f;
        }

        var ovGo = new GameObject("BSOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(GraphicRaycaster));
        ovGo.transform.SetParent(_canvas.transform, false);
        _overlay = ovGo.GetComponent<RectTransform>();
        _overlay.anchorMin = Vector2.zero; _overlay.anchorMax = Vector2.one;
        _overlay.offsetMin = Vector2.zero; _overlay.offsetMax = Vector2.zero;
        ovGo.GetComponent<Image>().color = new Color(0.04f, 0.015f, 0.02f, 0.94f);
        StartCoroutine(FadeIn(ovGo.GetComponent<CanvasGroup>(), 0.4f));

        var font = ThemeUIFonts.Get();

        // 标题
        var title = MakeText(ovGo.transform, "ATK BOSS 战 · 献祭时刻", 26, new Color(0.9f, 0.3f, 0.2f), font);
        var tRT = title.GetComponent<RectTransform>();
        tRT.anchorMin = new Vector2(0, 1); tRT.anchorMax = new Vector2(1, 1);
        tRT.pivot = new Vector2(0.5f, 1); tRT.sizeDelta = new Vector2(tRT.sizeDelta.x, 70f);
        tRT.anchoredPosition = new Vector2(0, -80f);

        var desc = MakeText(ovGo.transform, "选择献祭一项，为即将到来的战斗换取优势。\n被献祭的东西本局不会再回来。", 16, new Color(0.85f, 0.8f, 0.9f), font);
        var dRT = desc.GetComponent<RectTransform>();
        dRT.anchorMin = new Vector2(0, 1); dRT.anchorMax = new Vector2(1, 1);
        dRT.pivot = new Vector2(0.5f, 1); dRT.sizeDelta = new Vector2(dRT.sizeDelta.x, 60f);
        dRT.anchoredPosition = new Vector2(0, -150f);

        // 选项 1: 献祭锚点
        MakeOptionBtn(ovGo.transform, " 献祭锚点", "Boss ATK -20%", new Color(0.9f, 0.4f, 0.2f), font, OnSacrificeAnchor, 250f);
        MakeOptionBtn(ovGo.transform, " 献祭 Legacy", "污染 -30%", new Color(0.78f, 0.70f, 0.38f), font, OnSacrificeLegacy, 165f);
        MakeOptionBtn(ovGo.transform, " 献祭当前形态", "Boss HP -15%", new Color(0.3f, 0.8f, 0.6f), font, OnSacrificeForm, 80f);

        // 跳过
        var skip = MakeBtn(ovGo.transform, "[跳过]", 14, new Color(0.85f, 0.85f, 0.85f), font, OnSkip);
        var sRT = skip.GetComponent<RectTransform>();
        sRT.anchorMin = new Vector2(0.5f, 0); sRT.anchorMax = new Vector2(0.5f, 0);
        sRT.pivot = new Vector2(0.5f, 0); sRT.sizeDelta = new Vector2(160, 44);
        sRT.anchoredPosition = new Vector2(0, 40f);
    }

    void MakeOptionBtn(Transform parent, string label, string sub, Color accent, Font font, System.Action onClick, float yPos)
    {
        var btnGo = new GameObject("OptBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(parent, false);
        var bRT = btnGo.GetComponent<RectTransform>();
        bRT.anchorMin = new Vector2(0.5f, 0); bRT.anchorMax = new Vector2(0.5f, 0);
        bRT.pivot = new Vector2(0.5f, 0); bRT.sizeDelta = new Vector2(400, 70);
        bRT.anchoredPosition = new Vector2(0, yPos);
        btnGo.GetComponent<Image>().color = new Color(0.08f, 0.05f, 0.1f, 0.95f);

        var lbl = MakeText(btnGo.transform, label, 18, accent, font);
        var lblRT = lbl.GetComponent<RectTransform>();
        lblRT.anchorMin = new Vector2(0, 1); lblRT.anchorMax = new Vector2(1, 1);
        lblRT.pivot = new Vector2(0.5f, 1); lblRT.sizeDelta = new Vector2(lblRT.sizeDelta.x, 32f);
        lblRT.anchoredPosition = new Vector2(0, -12f);

        var sb = MakeText(btnGo.transform, sub, 12, new Color(0.9f, 0.9f, 0.9f), font);
        var sbRT = sb.GetComponent<RectTransform>();
        sbRT.anchorMin = new Vector2(0, 0); sbRT.anchorMax = new Vector2(1, 0);
        sbRT.pivot = new Vector2(0.5f, 0); sbRT.sizeDelta = new Vector2(sbRT.sizeDelta.x, 24f);
        sbRT.anchoredPosition = new Vector2(0, 10f);

        btnGo.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
    }

    void CleanupOverlay()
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

    Text MakeText(Transform parent, string s, int size, Color c, Font f)
    {
        var go = new GameObject("Txt", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.text = s; t.font = f; t.fontSize = size; t.color = c;
        t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = Mathf.Max(8, size - 8);
        t.resizeTextMaxSize = size;
        var o = go.AddComponent<UnityEngine.UI.Shadow>();
        o.effectColor = new Color(0f, 0f, 0f, 0.55f);
        o.effectDistance = new Vector2(1f, -1f);
        o.effectDistance = new Vector2(1f, 1f);
        return t;
    }

    GameObject MakeBtn(Transform parent, string label, int size, Color c, Font f, System.Action onClick)
    {
        var go = new GameObject("Btn", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = new Color(0.12f, 0.08f, 0.16f, 0.95f);
        var tGo = new GameObject("T", typeof(RectTransform), typeof(Text));
        tGo.transform.SetParent(go.transform, false);
        var tRT = tGo.GetComponent<RectTransform>();
        tRT.anchorMin = Vector2.zero; tRT.anchorMax = Vector2.one;
        tRT.offsetMin = Vector2.zero; tRT.offsetMax = Vector2.zero;
        var t = tGo.GetComponent<Text>();
        t.font = f; t.fontSize = size; t.color = c;
        t.alignment = TextAnchor.MiddleCenter; t.fontStyle = FontStyle.Bold;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = Mathf.Max(8, size - 8);
        t.resizeTextMaxSize = size;
        t.enabled = true; t.text = label;
        var sh = tGo.AddComponent<UnityEngine.UI.Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
        sh.effectDistance = new Vector2(1f, -1f);
        go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
        return go;
    }
}
