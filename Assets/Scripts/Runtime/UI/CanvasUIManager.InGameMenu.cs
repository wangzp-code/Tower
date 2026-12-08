using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public partial class CanvasUIManager
{
    // ★ 楼层级投放: 菜单按钮灰态刷新引用 (txt, 正常色, 解锁轮, 解锁层) — 与 _menuInGameBtns 同序, ShowMenuPanel 每次打开刷新
    List<(Text txt, Color color, int stage, int floor)> _menuBtnLocks = new();

    void BuildMenuPanel()
    {
        _menuOvl = ModalPanel("MenuOvl", new Color(0.10f, 0.07f, 0.18f, 0.95f));
        var root = _menuOvl.GetComponent<RectTransform>();

        var bgImg = _menuOvl.GetComponent<Image>();
        bgImg.color = new Color(0.10f, 0.07f, 0.18f, 0.95f);
        bgImg.material = null;

        var menuBgTex = LoadTex("UI/菜单背景图");
        if (menuBgTex != null)
        {
            var bgGo = new GameObject("BgImg", typeof(RectTransform), typeof(RawImage));
            bgGo.transform.SetParent(root, false);
            Stretch(bgGo);
            var bgRI = bgGo.GetComponent<RawImage>();
            bgRI.texture = menuBgTex;
            bgRI.color = new Color(1f, 1f, 1f, 0.7f);
            bgRI.raycastTarget = false;
        }

        var vl = new GameObject("MenuVL", typeof(RectTransform), typeof(VerticalLayoutGroup));
        vl.transform.SetParent(root, false);
        var vlRT = vl.GetComponent<RectTransform>();
        vlRT.anchorMin = new Vector2(0.1f, 0.06f);
        vlRT.anchorMax = new Vector2(0.9f, 0.92f);
        vlRT.offsetMin = Vector2.zero;
        vlRT.offsetMax = Vector2.zero;
        var vlg = vl.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 6;
        vlg.padding = new RectOffset(12, 12, 10, 10);
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var titleGo = Txt(vl, "菜单", 20, Cyan, 28);
        titleGo.GetComponent<Text>().fontStyle = FontStyle.Bold;

        SepLine(vl);

        // ★ 菜单 4 组化 (系统减负): 成长 / 拼装 / 冒险 / 资产 — 6 个功能入口
        //   形态羁绊 + 战斗图鉴 收进"构筑档案"三页签 (档案三合一)
        var buildPlan = new List<(string kind, string label, string colorHex, int actionIdx, int unlockStage, int unlockFloor)>
        {
            ("group", "— 成 长 —", "", -1, 1, 1),
            ("item",  "★ 进化",     "00ffd0", 0, 1, 4),
            ("group", "— 拼 装 —", "", -1, 1, 1),
            ("item",  "✦ 污染技能",  "00ffd0", 1, 1, 4),
            ("item",  "⊞ 构筑档案",  "00ffd0", 2, 1, 3),
            ("group", "— 冒 险 —", "", -1, 1, 1),
            ("item",  "🏛️ 神秘商店", "ff9933", 3, 2, 1),
            ("item",  "⚓ 锚点管理",  "00ffd0", 4, 3, 1),
            ("group", "— 资 产 —", "", -1, 1, 1),
            ("item",  "🗡️ 附身遗产", "a040f0", 5, 2, 1),
        };   // (unlockStage, unlockFloor): 楼层级投放闸门 — F3 开构筑档案(拼装教程), F4 开进化+污染技能(教程Stage3), 跨轮按轮

        // ★ 点击失效根治: 先开目标面板 (SetAsLastSibling 置顶) 再关菜单 —
        //   旧顺序 (先关菜单) 的关闭动画/遮罩会盖住刚打开的面板; try-catch 让构建异常可见 (LogError 不被裁剪)
        Action[] menuActions = {
            () => { SafeShowPanel("进化", ShowEvolutionPanel); },
            () => { SafeShowPanel("污染技能", ShowPollutionSkillPanel); },
            () => { SafeShowPanel("构筑档案", ShowBuildOverviewPanel); },   // ★ 档案三合一入口
            () => { SafeShowPanel("神秘商店", ShowItemShopPanel); },
            () => { SafeShowPanel("锚点管理", ShowAnchorPanel); },
            () => { SafeShowPanel("附身遗产", ShowLegacyPanel); },
        };

        foreach (var step in buildPlan)
        {
            if (step.kind == "group")
            {
                // 组标题 — 非按钮小字分隔
                var gGo = new GameObject("GroupTitle", typeof(RectTransform), typeof(Text));
                gGo.transform.SetParent(vl.transform, false);
                gGo.AddComponent<LayoutElement>().preferredHeight = 22;
                var gt = gGo.GetComponent<Text>();
                gt.font = F(); gt.fontSize = 12; gt.color = Dim;
                gt.alignment = TextAnchor.MiddleCenter; gt.fontStyle = FontStyle.Bold;
                gt.text = step.label; gt.raycastTarget = false;
                continue;
            }

            int idx = step.actionIdx;
            string itemLabel = step.label;
            bool locked = !CompleteGameSystem.StageFloorGate(step.unlockStage, step.unlockFloor);
            Color itemColor = locked ? new Color(0.45f, 0.5f, 0.58f, 0.85f) : ParseColor(step.colorHex);

            var btnGo = new GameObject($"MenuBtn_{idx}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.transform.SetParent(vl.transform, false);
            btnGo.AddComponent<LayoutElement>().preferredHeight = 54;
            _menuInGameBtns.Add(btnGo);

            var btnImg = btnGo.GetComponent<Image>();
            btnImg.color = DarkItemBg;
            var mat = Resources.Load<Material>("Materials/UI/Default");
            if (mat != null) btnImg.material = mat;

            var ol = btnGo.GetComponent<Outline>();
            ol.effectColor = new Color(0f, 1f, 0.82f, 0.3f);
            ol.effectDistance = new Vector2(1, 1);

            var btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = btnImg;
            int lockStage = step.unlockStage, lockFloor = step.unlockFloor;
            btn.onClick.AddListener(() =>
            {
                StartCoroutine(MenuButtonClickAnim(btnGo));
                if (!CompleteGameSystem.StageFloorGate(lockStage, lockFloor))
                { ShowFlashBanner($"[锁] {itemLabel} — {CompleteGameSystem.StageFloorGateNote(lockStage, lockFloor)}", new Color(1f, 0.75f, 0.3f), 1.6f); return; }   // ★ 楼层级投放: 点击时实时判定, 跨层解锁后无需重建
                menuActions[idx]();
            });

            // 添加悬停效果
            var eventTrigger = btnGo.AddComponent<EventTrigger>();

            var enterTrigger = new EventTrigger.Entry();
            enterTrigger.eventID = EventTriggerType.PointerEnter;
            enterTrigger.callback.AddListener((data) => MenuButtonHover(btnGo, true));
            eventTrigger.triggers.Add(enterTrigger);

            var exitTrigger = new EventTrigger.Entry();
            exitTrigger.eventID = EventTriggerType.PointerExit;
            exitTrigger.callback.AddListener((data) => MenuButtonHover(btnGo, false));
            eventTrigger.triggers.Add(exitTrigger);

            var txt = new GameObject("Txt", typeof(RectTransform), typeof(Text));
            txt.transform.SetParent(btnGo.transform, false);
            Stretch(txt);
            var t = txt.GetComponent<Text>();
            t.font = F(); t.fontSize = 16; t.color = itemColor;
            t.alignment = TextAnchor.MiddleCenter; t.fontStyle = FontStyle.Bold;
            t.text = itemLabel; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 8; t.resizeTextMaxSize = 16;

            _menuBtnLocks.Add((t, ParseColor(step.colorHex), step.unlockStage, step.unlockFloor));   // ★ 楼层级灰态刷新引用 (与 _menuInGameBtns 同序)

            // 进化按钮添加红点提示
            if (idx == 0) // 进化按钮是第一个
            {
                _evoRedDot = new GameObject("EvoRedDot", typeof(RectTransform));
                _evoRedDot.transform.SetParent(btnGo.transform, false);
                var rdRT = _evoRedDot.GetComponent<RectTransform>();
                rdRT.anchorMin = new Vector2(1, 1);
                rdRT.anchorMax = new Vector2(1, 1);
                rdRT.pivot = new Vector2(0.5f, 0.5f);
                rdRT.anchoredPosition = new Vector2(-15, -15);
                rdRT.sizeDelta = new Vector2(16, 16);

                // 创建外圈光晕（先创建，放在底层）
                var glow = new GameObject("Glow", typeof(RectTransform), typeof(Text));
                glow.transform.SetParent(_evoRedDot.transform, false);
                var glowRT = glow.GetComponent<RectTransform>();
                glowRT.anchorMin = Vector2.zero;
                glowRT.anchorMax = Vector2.one;
                var glowTxt = glow.GetComponent<Text>();
                glowTxt.font = F();
                glowTxt.fontSize = 24;
                glowTxt.color = new Color(1f, 0.2f, 0.2f, 0.6f);
                glowTxt.alignment = TextAnchor.MiddleCenter;
                glowTxt.text = "●";

                // 创建红点（使用文字●）
                var dot = new GameObject("Dot", typeof(RectTransform), typeof(Text));
                dot.transform.SetParent(_evoRedDot.transform, false);
                var dotRT = dot.GetComponent<RectTransform>();
                dotRT.anchorMin = Vector2.zero;
                dotRT.anchorMax = Vector2.one;
                var dotTxt = dot.GetComponent<Text>();
                dotTxt.font = F();
                dotTxt.fontSize = 16;
                dotTxt.color = LightRed;
                dotTxt.alignment = TextAnchor.MiddleCenter;
                dotTxt.text = "●";

                // 先强制显示红点，验证是否能显示
                _evoRedDot.SetActive(true);
                if (_evoRedDotCoroutine == null)
                    _evoRedDotCoroutine = StartCoroutine(EvoRedDotPulse());

                // 延迟一帧后再根据实际条件更新状态
                StartCoroutine(DelayedUpdateRedDot());
            }
        }

        // 固化记忆 (200EP) — special button with dynamic state
        {
            var btnGo = new GameObject("SolidifyBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.transform.SetParent(vl.transform, false);
            btnGo.AddComponent<LayoutElement>().preferredHeight = 50;
            _menuSolidifyBtn = btnGo;
            _solidifyBtnImg = btnGo.GetComponent<Image>();
            _solidifyBtnImg.color = CompleteGameSystem.StageGateUnlocked(CompleteGameSystem.StageGates.Solidify)
                ? DarkItemBg : new Color(0.28f, 0.26f, 0.34f, 0.85f);   // ★ 投放节奏: 第 2 轮解锁, 未解锁灰化
            var ol = btnGo.GetComponent<Outline>();
            ol.effectColor = new Color(0f, 1f, 0.82f, 0.3f);
            ol.effectDistance = new Vector2(1, 1);
            var sh = btnGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.24f);
            sh.effectDistance = new Vector2(0, -2);
            var btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = _solidifyBtnImg;
            btn.onClick.AddListener(() =>
            {
                if (!CompleteGameSystem.StageGateUnlocked(CompleteGameSystem.StageGates.Solidify))
                { ShowFlashBanner($"[锁] 固化记忆 — {CompleteGameSystem.StageGateNote(CompleteGameSystem.StageGates.Solidify)}", new Color(1f, 0.75f, 0.3f), 1.6f); return; }   // ★ 投放节奏闸门
                StartCoroutine(CloseOverlayAnimated(_menuOvl)); DoSolidifyMemory();
            });
            btnGo.AddComponent<ButtonPressFeedback>();
            var txt = new GameObject("Txt", typeof(RectTransform), typeof(Text));
            txt.transform.SetParent(btnGo.transform, false);
            Stretch(txt);
            _solidifyBtnTxt = txt.GetComponent<Text>();
            _solidifyBtnTxt.font = F(); _solidifyBtnTxt.fontSize = 15; _solidifyBtnTxt.alignment = TextAnchor.MiddleCenter;
            _solidifyBtnTxt.fontStyle = FontStyle.Bold; _solidifyBtnTxt.raycastTarget = false;
            _solidifyBtnTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            _solidifyBtnTxt.verticalOverflow = VerticalWrapMode.Truncate;
            _solidifyBtnTxt.resizeTextForBestFit = true;
            _solidifyBtnTxt.resizeTextMinSize = 8; _solidifyBtnTxt.resizeTextMaxSize = 15;
        }

        // 退出游戏
        {
            var btnGo = new GameObject("ExitBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.transform.SetParent(vl.transform, false);
            btnGo.AddComponent<LayoutElement>().preferredHeight = 50;
            var img = btnGo.GetComponent<Image>();
            img.color = DarkItemBg;
            var ol = btnGo.GetComponent<Outline>();
            ol.effectColor = new Color(0.8f, 0.2f, 0.2f, 0.35f);
            ol.effectDistance = new Vector2(1, 1);
            var sh = btnGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.24f);
            sh.effectDistance = new Vector2(0, -2);
            var btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => { StartCoroutine(CloseOverlayAnimated(_menuOvl)); ExitGame(); });
            btnGo.AddComponent<ButtonPressFeedback>();
            var txt = new GameObject("Txt", typeof(RectTransform), typeof(Text));
            txt.transform.SetParent(btnGo.transform, false);
            Stretch(txt);
            var t = txt.GetComponent<Text>();
            t.font = F(); t.fontSize = 15; t.color = SoftRed;
            t.alignment = TextAnchor.MiddleCenter; t.fontStyle = FontStyle.Bold;
            t.text = "✕ 退出游戏"; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 8; t.resizeTextMaxSize = 15;
        }

        Spacer(vl, 2);

        // 关闭
        var closeBtnGo = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        closeBtnGo.transform.SetParent(vl.transform, false);
        closeBtnGo.AddComponent<LayoutElement>().preferredHeight = 44;
        closeBtnGo.GetComponent<Image>().color = ParasiteTowerColorScheme.UiCardBg;
        var closeBtn = closeBtnGo.GetComponent<Button>();
        closeBtn.targetGraphic = closeBtnGo.GetComponent<Image>();
        closeBtn.onClick.AddListener(() => StartCoroutine(CloseOverlayAnimated(_menuOvl)));
        var closeTxt = new GameObject("T", typeof(RectTransform), typeof(Text));
        closeTxt.transform.SetParent(closeBtnGo.transform, false);
        Stretch(closeTxt);
        var ct = closeTxt.GetComponent<Text>();
        ct.font = F(); ct.text = "✕ 关闭"; ct.fontSize = 15; ct.color = Dim;
        ct.alignment = TextAnchor.MiddleCenter; ct.raycastTarget = false;
        ct.horizontalOverflow = HorizontalWrapMode.Wrap;
        ct.verticalOverflow = VerticalWrapMode.Truncate;
        ct.resizeTextForBestFit = true;
        ct.resizeTextMinSize = 8; ct.resizeTextMaxSize = 15;

        _menuOvl.SetActive(false);
    }

    /// <summary>
    /// ★ 安全打开子面板: 先开面板 (内部 SetAsLastSibling 置顶) 再关菜单;
    ///   异常捕获并 LogError 直调 (正式包可见) — 菜单点击失效时日志可定位
    /// </summary>
    void SafeShowPanel(string name, Action openPanel)
    {
        try
        {
            openPanel?.Invoke();
            StartCoroutine(CloseOverlayAnimated(_menuOvl));
        }
        catch (Exception ex)
        {
            Debug.LogError($"[Menu] 打开「{name}」面板异常: {ex}");
        }
    }

    Color ParseColor(string hex)
    {
        hex = hex.TrimStart('#');
        float r = int.Parse(hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber) / 255f;
        float g = int.Parse(hex.Substring(2, 2), System.Globalization.NumberStyles.HexNumber) / 255f;
        float b = int.Parse(hex.Substring(4, 2), System.Globalization.NumberStyles.HexNumber) / 255f;
        return new Color(r, g, b);
    }
}
