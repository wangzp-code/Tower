using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public partial class CanvasUIManager
{
    // ========== GAME OVER ==========
    // Report refs
    Text _rptTitle, _rptSubtitle, _rptRank, _rptFloor, _rptPossess, _rptKills;
    Text _rptTime, _rptHost, _rptPollution, _rptForm, _rptScore, _rptEcho, _rptQuote;
    Text _rptBuildLegacy, _rptBuildTier, _rptBuildForms;
    GameObject _rptShareBtn;
    bool _rptBuilt;
    // ★ 批次4 新增
    Image _rptFloorFill;
    Text _rptNewRecord;

    void BuildOver()
    {
        _overPanel = Panel("Over", ParasiteTowerColorScheme.NearBlack);
        var rt = _overPanel.GetComponent<RectTransform>();

        // 面板双层描边 — 和批次2 OverlayScaffold 统一
        {
            var edgeOl = _overPanel.GetComponent<Outline>();
            edgeOl.effectColor = ParasiteTowerColorScheme.SlateMid;
            edgeOl.effectDistance = new Vector2(1, 1);
            var glowOl = _overPanel.AddComponent<Outline>();
            glowOl.effectColor = ParasiteTowerColorScheme.GlowBorder;  // accent 青 alpha 0.22
            glowOl.effectDistance = new Vector2(2, 2);
            var sh = _overPanel.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.25f);
            sh.effectDistance = new Vector2(2, -2);
        }

        // 背景图
        var bgTex = LoadTex("UI/death_report_bg");
        if (bgTex != null)
        {
            var bgGo = new GameObject("BgImg", typeof(RectTransform), typeof(RawImage));
            bgGo.transform.SetParent(rt, false);
            Stretch(bgGo);
            var bgRI = bgGo.GetComponent<RawImage>();
            bgRI.texture = bgTex;
            bgRI.color = new Color(1f, 1f, 1f, 0.5f);  // 降低让前景字更清晰
            bgRI.raycastTarget = false;
        }

        // 顶部渐变遮罩
        var gradTop = new GameObject("GradTop", typeof(RectTransform), typeof(RawImage));
        gradTop.transform.SetParent(rt, false);
        var gtRI = gradTop.GetComponent<RawImage>();
        gtRI.texture = MakeGradientTex(64, new Color(0.04f, 0.05f, 0.10f, 0.92f), Color.clear);
        gtRI.raycastTarget = false;
        var gtRT = gradTop.GetComponent<RectTransform>();
        gtRT.anchorMin = new Vector2(0, 0.75f); gtRT.anchorMax = Vector2.one;
        gtRT.offsetMin = Vector2.zero; gtRT.offsetMax = Vector2.zero;

        // 底部渐变遮罩
        var gradBot = new GameObject("GradBot", typeof(RectTransform), typeof(RawImage));
        gradBot.transform.SetParent(rt, false);
        var gbRI = gradBot.GetComponent<RawImage>();
        gbRI.texture = MakeGradientTex(64, Color.clear, new Color(0.04f, 0.05f, 0.10f, 0.95f));
        gbRI.raycastTarget = false;
        var gbRT = gradBot.GetComponent<RectTransform>();
        gbRT.anchorMin = Vector2.zero; gbRT.anchorMax = new Vector2(1, 0.3f);
        gbRT.offsetMin = Vector2.zero; gbRT.offsetMax = Vector2.zero;

        // 内容滚动区
        var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.transform.SetParent(rt, false);
        Stretch(scrollGo);
        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;

        var vpGo = new GameObject("VP", typeof(RectTransform), typeof(Image), typeof(Mask));
        vpGo.transform.SetParent(scrollGo.transform, false);
        Stretch(vpGo);
        vpGo.GetComponent<Image>().color = new Color(1,1,1,0.003f);
        vpGo.GetComponent<Mask>().showMaskGraphic = false;
        scroll.viewport = vpGo.GetComponent<RectTransform>();

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(vpGo.transform, false);
        var contentRT = contentGo.GetComponent<RectTransform>();
        contentRT.anchorMin = new Vector2(0, 1); contentRT.anchorMax = new Vector2(1, 1);
        contentRT.pivot = new Vector2(0.5f, 1);
        contentRT.sizeDelta = Vector2.zero;
        var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(24, 24, 0, 30);
        vlg.spacing = 5;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = contentRT;

        var vl = vlg;

        Spacer(vl, 50);

        // 英文副标题
        _rptSubtitle = Txt(vl, "", 11, new Color(0.5f, 0.8f, 0.8f), 18).GetComponent<Text>();
        _rptSubtitle.alignment = TextAnchor.MiddleCenter;

        Spacer(vl, 4);

        // 大标题 — accent 青 (胜利) / CriticalRed (失败) + 标题下划线 (弹窗家族语言)
        _rptTitle = Txt(vl, "", 34, ParasiteTowerColorScheme.TextPrimary, 48).GetComponent<Text>();
        _rptTitle.fontStyle = FontStyle.Bold;
        _rptTitle.alignment = TextAnchor.MiddleCenter;
        _rptTitle.GetComponent<Outline>().effectColor = ParasiteTowerColorScheme.GlowBorder;
        _rptTitle.GetComponent<Outline>().effectDistance = new Vector2(2f, 2f);
        AddTitleAccentLine(_rptTitle.transform, ParasiteTowerColorScheme.GlowBorder);

        // 评级 — 金色保持 + 字号加大成为结算页视觉锚点 + 金色投影
        _rptRank = Txt(vl, "", 52, ParasiteTowerColorScheme.WarningYellow, 64).GetComponent<Text>();
        _rptRank.fontStyle = FontStyle.Bold;
        _rptRank.alignment = TextAnchor.MiddleCenter;
        _rptRank.GetComponent<Outline>().effectColor = ParasiteTowerColorScheme.GlowGold;
        _rptRank.GetComponent<Outline>().effectDistance = new Vector2(2f, 2f);
        var rankShadow = _rptRank.gameObject.AddComponent<Shadow>();
        rankShadow.effectColor = new Color(1f, 0.75f, 0.25f, 0.45f);
        rankShadow.effectDistance = new Vector2(2, -2);

        Spacer(vl, 4);

        // ★ 新纪录横幅 (默认隐藏, SyncOver 里判断破纪录时激活)
        _rptNewRecord = Txt(vl, "新纪录", 14, ParasiteTowerColorScheme.WarningYellow, 22).GetComponent<Text>();
        _rptNewRecord.alignment = TextAnchor.MiddleCenter;
        _rptNewRecord.fontStyle = FontStyle.Bold;
        _rptNewRecord.gameObject.SetActive(false);

        Spacer(vl, 6);

        // 分隔线 — accent 青细线
        var sep1 = new GameObject("Sep1", typeof(RectTransform), typeof(Image));
        sep1.transform.SetParent(vl.transform, false);
        sep1.AddComponent<LayoutElement>().preferredHeight = 1;
        sep1.GetComponent<Image>().color = new Color(0.10f, 0.78f, 0.62f, 0.14f);

        Spacer(vl, 10);

        // ★ 楼层进度条 (在"到达层数"之前)
        var floorBarRow = new GameObject("FloorBarRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        floorBarRow.transform.SetParent(vl.transform, false);
        floorBarRow.AddComponent<LayoutElement>().preferredHeight = 22;
        var fblHL = floorBarRow.GetComponent<HorizontalLayoutGroup>();
        fblHL.childAlignment = TextAnchor.MiddleCenter;
        fblHL.childForceExpandWidth = true; fblHL.childForceExpandHeight = true;

        var floorLbl = new GameObject("L", typeof(RectTransform), typeof(Text));
        floorLbl.transform.SetParent(floorBarRow.transform, false);
        var flt = floorLbl.GetComponent<Text>();
        flt.font = F(); flt.text = "楼层进度"; flt.fontSize = 12; flt.color = ParasiteTowerColorScheme.TextSecondary;
        flt.alignment = TextAnchor.MiddleLeft;

        var fillWrap = new GameObject("BarWrap", typeof(RectTransform), typeof(Image));
        fillWrap.transform.SetParent(floorBarRow.transform, false);
        fillWrap.GetComponent<Image>().color = ParasiteTowerColorScheme.NearBlack;
        var fillWrapRT = fillWrap.GetComponent<RectTransform>();
        fillWrapRT.offsetMin = Vector2.zero; fillWrapRT.offsetMax = Vector2.zero;
        var fillWrapLE = fillWrap.AddComponent<LayoutElement>();
        fillWrapLE.flexibleWidth = 1;
        fillWrapLE.minHeight = 10;
        fillWrapLE.preferredHeight = 10;

        var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(fillWrap.transform, false);
        var fillRT = fillGo.GetComponent<RectTransform>();
        fillRT.anchorMin = new Vector2(0, 0.5f);
        fillRT.anchorMax = new Vector2(0, 0.5f);
        fillRT.pivot = new Vector2(0, 0.5f);
        fillRT.offsetMin = new Vector2(2, -3);
        fillRT.offsetMax = new Vector2(2, 3);
        _rptFloorFill = fillGo.GetComponent<Image>();
        _rptFloorFill.color = ParasiteTowerColorScheme.HealthGreen;

        var floorVal = new GameObject("V", typeof(RectTransform), typeof(Text));
        floorVal.transform.SetParent(floorBarRow.transform, false);
        _rptFloor = floorVal.GetComponent<Text>();
        _rptFloor.font = F(); _rptFloor.fontSize = 13; _rptFloor.color = ParasiteTowerColorScheme.HealthGreen;
        _rptFloor.alignment = TextAnchor.MiddleRight;

        Spacer(vl, 8);

        // 数据行 — 全部用 TextSecondary/Bright 替代硬编码 Cyan
        _rptPossess = MakeReportRow(vl, "附身次数");
        _rptKills = MakeReportRow(vl, "击杀数");
        _rptTime = MakeReportRow(vl, "存活时长");
        _rptHost = MakeReportRow(vl, "最久宿主");
        _rptPollution = MakeReportRow(vl, "最高污染");
        _rptForm = MakeReportRow(vl, "最终形态");

        Spacer(vl, 8);

        var sep2 = new GameObject("Sep2", typeof(RectTransform), typeof(Image));
        sep2.transform.SetParent(vl.transform, false);
        sep2.AddComponent<LayoutElement>().preferredHeight = 1;
        sep2.GetComponent<Image>().color = new Color(0.10f, 0.78f, 0.62f, 0.08f);

        Spacer(vl, 10);

        // 分数 — accent 青发光
        _rptScore = Txt(vl, "", 22, ParasiteTowerColorScheme.HealthGreen, 32).GetComponent<Text>();
        _rptScore.fontStyle = FontStyle.Bold;
        _rptScore.alignment = TextAnchor.MiddleCenter;
        _rptScore.GetComponent<Outline>().effectColor = ParasiteTowerColorScheme.GlowBorder;
        _rptScore.GetComponent<Outline>().effectDistance = new Vector2(1f, 1f);

        _rptEcho = Txt(vl, "", 13, ParasiteTowerColorScheme.WarningYellow, 20).GetComponent<Text>();
        _rptEcho.alignment = TextAnchor.MiddleCenter;

        Spacer(vl, 10);

        // 构筑回顾区段
        var sep3 = new GameObject("Sep3", typeof(RectTransform), typeof(Image));
        sep3.transform.SetParent(vl.transform, false);
        sep3.AddComponent<LayoutElement>().preferredHeight = 1;
        sep3.GetComponent<Image>().color = new Color(0.10f, 0.78f, 0.62f, 0.06f);

        Txt(vl, "⊞ 构筑回顾", 13, ParasiteTowerColorScheme.HealthGreen, 22).GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
        Spacer(vl, 4);
        _rptBuildTier = MakeReportRow(vl, "污染阶段");
        _rptBuildForms = MakeReportRow(vl, "收集形态");
        _rptBuildLegacy = MakeReportRow(vl, "遗产组合");

        Spacer(vl, 10);

        // 引言
        _rptQuote = Txt(vl, "", 12, ParasiteTowerColorScheme.TextSecondary, 30).GetComponent<Text>();
        _rptQuote.alignment = TextAnchor.MiddleCenter;
        _rptQuote.fontStyle = FontStyle.Italic;

        Spacer(vl, 20);

        // 按钮行
        var row = new GameObject("BtnRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        row.transform.SetParent(vl.transform, false);
        row.AddComponent<LayoutElement>().preferredHeight = 55;
        var hl = row.GetComponent<HorizontalLayoutGroup>();
        hl.spacing = 12; hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;

        var retryBtn = PrimaryBtn(row.transform, "再开一局", 16, 50);
        retryBtn.GetComponent<Button>().onClick.AddListener(() => {
            _rptBuilt = false;
            string currentMode = GameManager.Instance?.CurrentMode.ToString() ?? "Classic";
            GameManager.Instance?.StartNewGame(currentMode);
        });

        _rptShareBtn = SecondaryBtn(row.transform, "分享海报", ParasiteTowerColorScheme.InfoBlue, 14, 50);
        _rptShareBtn.GetComponent<Button>().onClick.AddListener(() => {
            var report = CompleteGameSystem.Instance?.LastReport;
            if (report != null)
            {
                // ★ 修复: 旧代码硬编码 "short" — 远征/宿命模式分享出的海报全是短局模板
                string shareMode = GameManager.Instance != null
                    ? GameManager.Instance.CurrentMode.ToString().ToLower()
                    : "short";
                CanvasUIManager.Instance?.ShareRunReportPoster(report, shareMode);
            }
            else
            {
                CanvasUIManager.Instance?.ShowFlashBanner("死亡报告数据不可用", ParasiteTowerColorScheme.CriticalRed, 1.2f);
            }
        });

        var homeBtn = SecondaryBtn(row.transform, "返回主页", ParasiteTowerColorScheme.TextMuted, 14, 50);
        homeBtn.GetComponent<Button>().onClick.AddListener(() => {
            _rptBuilt = false;
            CompleteGameSystem.Instance?.ReturnToMenu();
        });

        Spacer(vl, 30);
    }

    Text MakeReportRow(VerticalLayoutGroup vl, string label)
    {
        var row = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        row.transform.SetParent(vl.transform, false);
        row.AddComponent<LayoutElement>().preferredHeight = 28;
        var hl = row.GetComponent<HorizontalLayoutGroup>();
        hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;

        var lbl = new GameObject("L", typeof(RectTransform), typeof(Text));
        lbl.transform.SetParent(row.transform, false);
        var lt = lbl.GetComponent<Text>();
        lt.font = F(); lt.text = label; lt.fontSize = 12; lt.color = ParasiteTowerColorScheme.TextSecondary;
        lt.alignment = TextAnchor.MiddleLeft;

        var val = new GameObject("V", typeof(RectTransform), typeof(Text));
        val.transform.SetParent(row.transform, false);
        var vt = val.GetComponent<Text>();
        vt.font = F(); vt.fontSize = 14; vt.color = ParasiteTowerColorScheme.TextPrimary;
        vt.alignment = TextAnchor.MiddleRight;

        return vt;
    }

    // ========== ENDING ==========
    void BuildEnd()
    {
        _endPanel = Panel("End", ParasiteTowerColorScheme.NearBlack);
        var vl = AddVL(_endPanel, 25, 8);
        Spacer(vl, 60);
        _enTitle = Txt(vl, "", 30, Gold, 45).GetComponent<Text>();
        _enSub = Txt(vl, "", 14, Purp, 25).GetComponent<Text>();
        Spacer(vl, 15);
        _enBody = Txt(vl, "", 13, Bright, 500).GetComponent<Text>();
        _enBody.alignment = TextAnchor.UpperCenter;
        Spacer(vl, SpaceMed);
        var btn = PrimaryBtn(vl.transform, "再来一次", 18, 55);
        btn.GetComponent<Button>().onClick.AddListener(() => CompleteGameSystem.Instance?.ReturnToMenu());
    }

    // ========== STAGE TRANSITION ==========
    Text _stTitle, _stSub, _stKills, _stTime;
    GameObject _stReward1, _stReward2, _stNextBtn;
    Text _stR1Name, _stR1Desc, _stR2Name, _stR2Desc;
    string _stSelectedReward;
    bool _stBuilt;

    void BuildStageTransition()
    {
        _stageTransPanel = Panel("StageTrans", ParasiteTowerColorScheme.NearBlack);
        var rt = _stageTransPanel.GetComponent<RectTransform>();

        // ★ 批次6: 面板双层描边 — 与结算面板批次4 统一
        {
            var edgeOl = _stageTransPanel.GetComponent<Outline>();
            edgeOl.effectColor = ParasiteTowerColorScheme.SlateMid;
            edgeOl.effectDistance = new Vector2(1, 1);
            var glowOl = _stageTransPanel.AddComponent<Outline>();
            glowOl.effectColor = ParasiteTowerColorScheme.GlowBorder;  // accent 青 alpha 0.22
            glowOl.effectDistance = new Vector2(2, 2);
            var sh = _stageTransPanel.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.25f);
            sh.effectDistance = new Vector2(2, -2);
        }

        var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.transform.SetParent(rt, false);
        Stretch(scrollGo);
        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;

        var vpGo = new GameObject("VP", typeof(RectTransform), typeof(Image), typeof(Mask));
        vpGo.transform.SetParent(scrollGo.transform, false);
        Stretch(vpGo);
        vpGo.GetComponent<Image>().color = new Color(1, 1, 1, 0.003f);
        vpGo.GetComponent<Mask>().showMaskGraphic = false;
        scroll.viewport = vpGo.GetComponent<RectTransform>();

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(vpGo.transform, false);
        var contentRT = contentGo.GetComponent<RectTransform>();
        contentRT.anchorMin = new Vector2(0, 1); contentRT.anchorMax = new Vector2(1, 1);
        contentRT.pivot = new Vector2(0.5f, 1);
        contentRT.sizeDelta = Vector2.zero;
        var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(24, 24, 0, 30);
        vlg.spacing = 8;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = contentRT;

        var vl = vlg;

        Spacer(vl, 60);

        // ★ 楼层标题 accent 青 + 发光 Outline
        _stTitle = Txt(vl, "", 28, ParasiteTowerColorScheme.HealthGreen, 42).GetComponent<Text>();
        _stTitle.fontStyle = FontStyle.Bold;
        _stTitle.alignment = TextAnchor.MiddleCenter;
        _stTitle.GetComponent<Outline>().effectColor = ParasiteTowerColorScheme.GlowBorder;
        _stTitle.GetComponent<Outline>().effectDistance = new Vector2(2f, 2f);

        _stSub = Txt(vl, "", 12, new Color(0.5f, 0.8f, 0.8f), 20).GetComponent<Text>();
        _stSub.alignment = TextAnchor.MiddleCenter;

        Spacer(vl, 10);

        var sep = new GameObject("Sep", typeof(RectTransform), typeof(Image));
        sep.transform.SetParent(vl.transform, false);
        sep.AddComponent<LayoutElement>().preferredHeight = 1;
        sep.GetComponent<Image>().color = new Color(0.10f, 0.78f, 0.62f, 0.10f);

        Spacer(vl, 8);
        _stKills = MakeReportRow(vl, "击杀数");
        _stTime = MakeReportRow(vl, "用时");

        Spacer(vl, 15);

        Txt(vl, "选择跨关奖励", 16, ParasiteTowerColorScheme.WarningYellow, 26).GetComponent<Text>().alignment = TextAnchor.MiddleCenter;

        Spacer(vl, 8);

        _stReward1 = MakeRewardCard(vl, out _stR1Name, out _stR1Desc, 0);
        Spacer(vl, 6);
        _stReward2 = MakeRewardCard(vl, out _stR2Name, out _stR2Desc, 1);

        Spacer(vl, 20);

        _stNextBtn = PrimaryBtn(vl.transform, "进入下一关", 18, 55);
        _stNextBtn.GetComponent<Button>().onClick.AddListener(OnStageNextClicked);
        _stNextBtn.SetActive(false);

        Spacer(vl, 30);
    }

    GameObject MakeRewardCard(VerticalLayoutGroup vl, out Text nameText, out Text descText, int index)
    {
        var card = new GameObject($"Reward{index}", typeof(RectTransform), typeof(Image), typeof(Button));
        card.transform.SetParent(vl.transform, false);
        card.AddComponent<LayoutElement>().preferredHeight = 70;
        var img = card.GetComponent<Image>();
        img.color = ParasiteTowerColorScheme.SlateMid;

        var cardVl = card.AddComponent<VerticalLayoutGroup>();
        cardVl.padding = new RectOffset(16, 16, 8, 8);
        cardVl.spacing = 4;
        cardVl.childAlignment = TextAnchor.MiddleCenter;
        cardVl.childForceExpandWidth = true;
        cardVl.childForceExpandHeight = false;

        nameText = Txt(cardVl, "", 16, ParasiteTowerColorScheme.HealthGreen, 24).GetComponent<Text>();
        nameText.fontStyle = FontStyle.Bold;
        nameText.alignment = TextAnchor.MiddleCenter;
        descText = Txt(cardVl, "", 13, ParasiteTowerColorScheme.TextPrimary, 20).GetComponent<Text>();
        descText.alignment = TextAnchor.MiddleCenter;

        int idx = index;
        card.GetComponent<Button>().onClick.AddListener(() => OnRewardCardClicked(idx));
        return card;
    }

    void OnRewardCardClicked(int index)
    {
        var gs = CompleteGameSystem.Instance;
        if (gs?.PendingStageRewards == null || index >= gs.PendingStageRewards.Length) return;

        _stSelectedReward = gs.PendingStageRewards[index].id;

        var c1 = _stReward1?.GetComponent<Image>();
        var c2 = _stReward2?.GetComponent<Image>();
        if (c1) c1.color = index == 0 ? new Color(0.08f, 0.30f, 0.28f) : ParasiteTowerColorScheme.SlateMid;
        if (c2) c2.color = index == 1 ? new Color(0.08f, 0.30f, 0.28f) : ParasiteTowerColorScheme.SlateMid;

        if (_stNextBtn) _stNextBtn.SetActive(true);
    }

    void OnStageNextClicked()
    {
        if (string.IsNullOrEmpty(_stSelectedReward)) return;
        string reward = _stSelectedReward;
        _stBuilt = false;
        _stSelectedReward = null;
        if (_stNextBtn) _stNextBtn.SetActive(false);
        CompleteGameSystem.Instance?.ApplyExpeditionReward(reward);
    }

    void SyncStageTransition(CompleteGameSystem gs)
    {
        if (_stBuilt) return;
        _stBuilt = true;
        _stSelectedReward = null;
        if (_stNextBtn) _stNextBtn.SetActive(false);

        int stage = GameManager.Instance.CurrentStage;
        ST(_stTitle, $"第 {stage} 关 通关！");
        ST(_stSub, $"STAGE {stage} CLEARED");
        ST(_stKills, $"{gs.StageKills}");

        int mins = Mathf.FloorToInt(gs.StageTime / 60f);
        int secs = Mathf.FloorToInt(gs.StageTime % 60f);
        ST(_stTime, $"{mins}分{secs}秒");

        var rewards = gs.PendingStageRewards;
        if (rewards != null && rewards.Length >= 2)
        {
            ST(_stR1Name, $"{rewards[0].icon} {rewards[0].name}");
            ST(_stR1Desc, rewards[0].desc);
            ST(_stR2Name, $"{rewards[1].icon} {rewards[1].name}");
            ST(_stR2Desc, rewards[1].desc);
        }

        var c1 = _stReward1?.GetComponent<Image>();
        var c2 = _stReward2?.GetComponent<Image>();
        if (c1) c1.color = ParasiteTowerColorScheme.SlateMid;
        if (c2) c2.color = ParasiteTowerColorScheme.SlateMid;

        // ★ 批次6: 楼层过场入场 fade-in 0.4s ease-out + 标题 accent 青脉冲
        StartCoroutine(AnimateStageTransEntrance(stage));
    }

    System.Collections.IEnumerator AnimateStageTransEntrance(int stage)
    {
        // 面板整体 alpha 0→1, scale 0.94→1.00, 0.4s ease-out
        var cg = _stageTransPanel.GetComponent<CanvasGroup>();
        bool added = false;
        if (cg == null) { cg = _stageTransPanel.AddComponent<CanvasGroup>(); added = true; }
        var rt = _stageTransPanel.GetComponent<RectTransform>();
        cg.alpha = 0f;
        rt.localScale = new Vector3(0.94f, 0.94f, 1f);
        float dur = 0.40f;
        float t = 0;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float p = t / dur;
            float e = 1f - Mathf.Pow(1f - p, 3f);  // ease-out cubic
            cg.alpha = e;
            rt.localScale = new Vector3(
                Mathf.Lerp(0.94f, 1f, e),
                Mathf.Lerp(0.94f, 1f, e),
                1f);
            yield return null;
        }
        cg.alpha = 1f; rt.localScale = Vector3.one;

        // 楼层标题 accent 青脉冲: 小→大→原, 颜色跳极亮 accent 青再恢复
        if (_stTitle != null)
        {
            float pulseDur = 0.55f;
            t = 0;
            var origColor = _stTitle.color;
            var brightAccent = ParasiteTowerColorScheme.HealthGreen;
            brightAccent = Color.Lerp(brightAccent, Color.white, 0.4f);  // 极亮 accent 青
            var origOutline = _stTitle.GetComponent<Outline>().effectColor;
            while (t < pulseDur)
            {
                t += Time.deltaTime;
                float p = t / pulseDur;
                float imp = Mathf.Sin(p * Mathf.PI);  // 0→1→0
                _stTitle.color = Color.Lerp(origColor, brightAccent, imp * 0.8f);
                _stTitle.GetComponent<Outline>().effectColor = Color.Lerp(
                    ParasiteTowerColorScheme.GlowBorder,
                    Color.white,
                    imp * 0.6f);
                yield return null;
            }
            _stTitle.color = origColor;
            _stTitle.GetComponent<Outline>().effectColor = origOutline;
        }
    }
}
