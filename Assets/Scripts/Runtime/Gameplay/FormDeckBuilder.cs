using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 形态卡组 Builder — 战斗前构筑面板
/// 玩家从已收集的形态卡里选 3 张组卡组, 按顺序激活
/// 同色 3 张 → 共鸣加成 +30%
/// 异色 3 张 → 污染免疫 +10%
/// 战斗中每回合可切换, CD 1 回合
/// </summary>
public class FormDeckBuilder : MonoBehaviour
{
    public static FormDeckBuilder Instance { get; private set; }

    Canvas _canvas;
    public bool IsShowing => _overlay != null && _overlay.gameObject.activeSelf;
    public bool Confirmed { get; private set; }
    public List<string> ResultDeck { get; private set; }
    RectTransform _overlay;
    int _currentSelected = -1;
    readonly List<string> _deck = new List<string>(); // 选好的 3 张
    System.Action<List<string>> _onConfirm;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        gameObject.name = "FormDeckBuilder";
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>过滤掉 human 和 dead forms, 返回可用于卡组的形态列表</summary>
    List<string> GetAliveForms()
    {
        var player = GameManager.Instance?.Player;
        if (player == null || player.ownedForms == null) return new List<string>();
        var alive = new List<string>();
        for (int i = 0; i < player.ownedForms.Count; i++)
        {
            if (player.ownedForms[i] == "human") continue;
            if (i < player.deadForms.Count && player.deadForms[i]) continue;
            alive.Add(player.ownedForms[i]);
        }
        return alive;
    }

    public void TryShow(System.Action<List<string>> onConfirm)
    {
        var aliveForms = GetAliveForms();
        if (aliveForms.Count < 3)
        {
            // 不够 3 张非 human 非 dead 的形态, 跳过卡组构筑
            onConfirm?.Invoke(aliveForms);
            return;
        }
        Confirmed = false;
        ResultDeck = null;
        _onConfirm = onConfirm;
        _deck.Clear();
        BuildOverlay();
    }

    // ————————————————————————————————————————
    void BuildOverlay()
    {
        if (_canvas == null) _canvas = FindObjectOfType<Canvas>();
        if (_canvas == null)
        {
            var go = new GameObject("FDBCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas = go.GetComponent<Canvas>();
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(540, 960);
            sc.matchWidthOrHeight = 0.5f;
        }

        var ovGo = new GameObject("FDBOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(GraphicRaycaster));
        ovGo.transform.SetParent(_canvas.transform, false);
        _overlay = ovGo.GetComponent<RectTransform>();
        _overlay.anchorMin = Vector2.zero; _overlay.anchorMax = Vector2.one;
        _overlay.offsetMin = Vector2.zero; _overlay.offsetMax = Vector2.zero;
        ovGo.GetComponent<Image>().color = new Color(0.07f, 0.08f, 0.14f, 0.55f);
        StartCoroutine(FadeIn(ovGo.GetComponent<CanvasGroup>(), 0.4f));

        var font = ThemeUIFonts.Get();
        var gs = CompleteGameSystem.Instance;
        var player = GameManager.Instance.Player;

        // 标题
        var title = MakeText(ovGo.transform, " 形态卡组构筑", 24, new Color(0.6f, 0.8f, 0.95f), font);
        var tRT = title.GetComponent<RectTransform>();
        tRT.anchorMin = new Vector2(0, 1); tRT.anchorMax = new Vector2(1, 1);
        tRT.pivot = new Vector2(0.5f, 1); tRT.sizeDelta = new Vector2(tRT.sizeDelta.x, 50f);
        tRT.anchoredPosition = new Vector2(0, -50f);

        var hint = MakeText(ovGo.transform, "选择 3 张形态卡构筑卡组", 13, new Color(0.9f, 0.9f, 0.95f), font);
        var hRT = hint.GetComponent<RectTransform>();
        hRT.anchorMin = new Vector2(0, 1); hRT.anchorMax = new Vector2(1, 1);
        hRT.pivot = new Vector2(0.5f, 1); hRT.sizeDelta = new Vector2(hRT.sizeDelta.x, 30f);
        hRT.anchoredPosition = new Vector2(0, -100f);

        // 已选槽位 (底部)
        var slotGo = new GameObject("Slots", typeof(RectTransform));
        slotGo.transform.SetParent(_overlay, false);
        var slotRT = slotGo.GetComponent<RectTransform>();
        slotRT.anchorMin = new Vector2(0, 0); slotRT.anchorMax = new Vector2(1, 0);
        slotRT.pivot = new Vector2(0.5f, 0); slotRT.sizeDelta = new Vector2(slotRT.sizeDelta.x, 100f);
        slotRT.anchoredPosition = new Vector2(0, 140f);

        // 可用卡组列表 (中间)
        var listGo = new GameObject("List", typeof(RectTransform));
        listGo.transform.SetParent(_overlay, false);
        var listRT = listGo.GetComponent<RectTransform>();
        listRT.anchorMin = new Vector2(0, 0); listRT.anchorMax = new Vector2(1, 1);
        listRT.offsetMin = new Vector2(20, 180);
        listRT.offsetMax = new Vector2(-20, -170);

        // 渲染可用形态 (简单网格)
        // 过滤 human 和 dead
        var forms = new List<string>();
        for (int i = 0; i < player.ownedForms.Count; i++)
        {
            if (player.ownedForms[i] == "human") continue;
            if (i < player.deadForms.Count && player.deadForms[i]) continue;
            forms.Add(player.ownedForms[i]);
        }
        if (forms.Count == 0) return;
        float cellW = 120f, cellH = 80f;
        int cols = 4;
        int idx = 0;
        foreach (var formId in forms)
        {
            var displayName = gs?.GetDisplayName(formId) ?? formId;
            var cell = new GameObject($"Form_{formId}", typeof(RectTransform), typeof(Image), typeof(Button));
            cell.transform.SetParent(listGo.transform, false);
            var cellRT = cell.GetComponent<RectTransform>();
            int col = idx % cols, row = idx / cols;
            cellRT.sizeDelta = new Vector2(cellW - 10, cellH - 10);
            cellRT.anchoredPosition = new Vector2(col * cellW + 5, -row * cellH - 5);
            cell.GetComponent<Image>().color = new Color(0.1f, 0.07f, 0.14f, 0.9f);

            var lbl = MakeText(cell.transform, displayName, 12, new Color(0.8f, 0.9f, 1f), font);
            var lblRT = lbl.GetComponent<RectTransform>();
            lblRT.anchorMin = Vector2.zero; lblRT.anchorMax = Vector2.one;
            lblRT.offsetMin = Vector2.zero; lblRT.offsetMax = Vector2.zero;

            int capturedIdx = idx;
            int capturedFormIdx = idx;
            cell.GetComponent<Button>().onClick.AddListener(() =>
            {
                ToggleForm(formId, capturedIdx);
            });
            idx++;
        }

        // 确认按钮
        var confirmBtn = MakeBtn(ovGo.transform, "[确认出战]", 16, new Color(0.3f, 1f, 0.6f), font, OnConfirm);
        var cRT = confirmBtn.GetComponent<RectTransform>();
        cRT.anchorMin = new Vector2(0.5f, 0); cRT.anchorMax = new Vector2(0.5f, 0);
        cRT.pivot = new Vector2(0.5f, 0); cRT.sizeDelta = new Vector2(280, 60);
        cRT.anchoredPosition = new Vector2(0, 60f);
    }

    void ToggleForm(string formId, int idx)
    {
        if (_deck.Contains(formId))
        {
            _deck.Remove(formId);
        }
        else
        {
            if (_deck.Count >= 3) return;
            _deck.Add(formId);
        }
        RefreshSlots();
    }

    void RefreshSlots()
    {
        // 简化: 直接重建整个 overlay (快照保留已选项)
        var savedDeck = new List<string>(_deck);
        DestroyOverlay();
        BuildOverlay();
        _deck.Clear();
        _deck.AddRange(savedDeck);
    }

    void OnConfirm()
    {
        // Bug#1 修复: 空卡组时自动填前 3 张 aliveForms (不包含 human/dead),
        // 而不是把 ownedForms 全部灌进去 (会注入 human 和 dead)
        if (_deck.Count == 0)
        {
            var autoForms = GetAliveForms();
            for (int i = 0; i < Mathf.Min(3, autoForms.Count); i++)
                _deck.Add(autoForms[i]);
        }
        DestroyOverlay();

        // 计算加成
        var gs = CompleteGameSystem.Instance;
        bool hasSynergy = CheckSynergyBonus(_deck);
        bool hasPollutionResist = CheckPollutionResist(_deck);
        if (hasSynergy)
        {
            CanvasUIManager.Instance?.ShowFlashBanner("同色共鸣! ATK +30%", new Color(0.6f, 0.3f, 1f), 2f);
            var player = GameManager.Instance?.Player;
            if (player != null) player.attackBonus += Mathf.CeilToInt(player.attack * 0.3f);
        }
        if (hasPollutionResist)
        {
            CanvasUIManager.Instance?.ShowFlashBanner("DEF 异质免疫! 污染 -10%", new Color(0.3f, 0.8f, 0.9f), 2f);
            PollutionSystem.Instance?.ReducePollution(10f);
        }

        _onConfirm?.Invoke(_deck);
    }

    bool CheckSynergyBonus(List<string> deck)
    {
        if (deck.Count < 3) return false;
        // 简化: 所有 ID 首字相同判定同色
        string first = deck[0].Substring(0, Mathf.Min(3, deck[0].Length));
        foreach (var d in deck)
        {
            if (!d.StartsWith(first)) return false;
        }
        return true;
    }

    bool CheckPollutionResist(List<string> deck)
    {
        if (deck.Count < 3) return false;
        // 简化: 至少两个不同首字
        HashSet<string> heads = new HashSet<string>();
        foreach (var d in deck)
            heads.Add(d.Substring(0, Mathf.Min(3, d.Length)));
        return heads.Count >= 2;
    }

    void DestroyOverlay()
    {
        // Bug#2 修复: 立即 Destroy, 不等异步 FadeOut
        // 旧实现是 StartCoroutine(FadeOutAndDestroy) + 设 _overlay=null,
        // 但 GameObject 还在场景里 0.3s, 导致 RefreshSlots/DestroyOverlay/BuildOverlay
        // 三连期间场景里同时存在两个 Overlay, GraphicRaycaster 拦截顺序不确定,
        // 玩家第一次点击很可能被打到"正在淡出的旧 Overlay"上 → 无响应
        if (_overlay != null)
        {
            Destroy(_overlay.gameObject);
            _overlay = null;
        }
    }

    IEnumerator FadeIn(CanvasGroup cg, float dur)
    {
        float t = 0;
        while (t < dur) { t += Time.deltaTime; cg.alpha = t / dur; yield return null; }
        cg.alpha = 1f;
    }

    Text MakeText(Transform parent, string s, int size, Color c, Font f)
    {
        var go = new GameObject("Txt", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.text = s; t.font = f; t.fontSize = size; t.color = c;
        t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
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
