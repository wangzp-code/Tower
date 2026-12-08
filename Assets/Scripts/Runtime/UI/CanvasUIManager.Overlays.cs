using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public partial class CanvasUIManager
{
    void ShowMenuPanel()
    {
        UpdateMenuByTutorialStage();
        UpdateSolidifyBtn();
        UpdateEvoRedDot();
        OpenOverlayAnimated(_menuOvl);
    }

    /// <summary>
    /// ★ 菜单项常显 + 楼层级灰态刷新 — 未解锁项灰色显示 (玩家可提前了解系统存在),
    ///   每次打开菜单按 当前轮×层 实时刷新 (F3 开构筑档案 / F4 开进化+污染技能 / 跨轮按轮解锁)
    /// </summary>
    void UpdateMenuByTutorialStage()
    {
        for (int i = 0; i < _menuInGameBtns.Count; i++)
        {
            if (_menuInGameBtns[i] == null) continue;
            _menuInGameBtns[i].SetActive(true);
        }

        // ★ 楼层级灰态刷新 — 构建时只固化一次, 跨层解锁必须在这里实时刷
        for (int i = 0; i < _menuBtnLocks.Count; i++)
        {
            var (txt, col, stage, floor) = _menuBtnLocks[i];
            if (txt == null) continue;
            txt.color = CompleteGameSystem.StageFloorGate(stage, floor)
                ? col : new Color(0.45f, 0.5f, 0.58f, 0.85f);
        }

        // 固化记忆按钮 — 一并常显 + 灰态刷新 (第 2 轮解锁)
        if (_menuSolidifyBtn != null)
        {
            _menuSolidifyBtn.SetActive(true);
            if (_solidifyBtnImg != null)
                _solidifyBtnImg.color = CompleteGameSystem.StageGateUnlocked(CompleteGameSystem.StageGates.Solidify)
                    ? DarkItemBg : new Color(0.28f, 0.26f, 0.34f, 0.85f);
        }
    }

    bool _evoShakeArmed = true;   // ★ 抖动武装: true=有待提醒的可进化状态 (首次达标/再次达标都抖一次)

    void UpdateEvoRedDot()
    {
        bool canEvolve = CanEvolve();

        if (_evoRedDot != null)
        {
            _evoRedDot.SetActive(canEvolve);
        }
        else if (canEvolve && _menuOvl != null)
        {
            // 如果红点不存在但需要显示，尝试找到进化按钮并创建红点
            var evoBtn = _menuOvl.transform.Find("MenuVL/MenuBtn_0");
            if (evoBtn != null)
            {
                CreateEvoRedDot(evoBtn);
            }
        }

        // ★ EP 达标瞬间, ★ 进化按钮抖一次 — armed 语义修复:
        //   旧边沿检测 (_lastCanEvolve) 会被 ShowMenuPanel 等早期调用吃掉跳变
        //   (打开菜单瞬间 EP 已达标 → 边沿在那时置位 → 之后轮询全是 true→true 永不抖).
        //   armed 语义: 攒够必抖一次, 进化消耗后自动重新武装, 下次攒够再抖.
        if (canEvolve && _evoShakeArmed)
        {
            var evoRT = _eEvoBtn?.GetComponent<RectTransform>();
            if (evoRT != null && gameObject.activeInHierarchy)
                StartCoroutine(UIAnimationSystem.DamageShake(evoRT, 12f, 0.4f));
            _evoShakeArmed = false;
        }
        else if (!canEvolve)
        {
            _evoShakeArmed = true;
        }
    }

    void CreateEvoRedDot(Transform parent)
    {
        _evoRedDot = new GameObject("EvoRedDot", typeof(RectTransform));
        _evoRedDot.transform.SetParent(parent, false);
        var rdRT = _evoRedDot.GetComponent<RectTransform>();
        rdRT.anchorMin = new Vector2(1, 1);
        rdRT.anchorMax = new Vector2(1, 1);
        rdRT.pivot = new Vector2(0.5f, 0.5f);
        rdRT.anchoredPosition = new Vector2(-15, -15);
        rdRT.sizeDelta = new Vector2(16, 16);

        // 创建外圈光晕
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

        // 创建红点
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

        _evoRedDot.SetActive(true);
        if (_evoRedDotCoroutine == null)
            _evoRedDotCoroutine = StartCoroutine(EvoRedDotPulse());
    }

    void OnPlayerStatsChanged()
    {
        UpdateEvoRedDot();
    }

    IEnumerator DelayedUpdateRedDot()
    {
        yield return null; // 延迟一帧
        UpdateEvoRedDot();
    }

    void MenuButtonHover(GameObject btnGo, bool isEnter)
    {
        var btnImg = btnGo.GetComponent<Image>();
        var outline = btnGo.GetComponent<Outline>();
        var txt = btnGo.transform.Find("Txt")?.GetComponent<Text>();

        if (isEnter)
        {
            btnImg.color = new Color(0.12f, 0.10f, 0.20f);
            outline.effectColor = new Color(0f, 1f, 0.82f, 0.6f);
            outline.effectDistance = new Vector2(2, 2);
            if (txt != null)
            {
                txt.fontSize = 17;
                txt.color = new Color(0.3f, 1f, 0.9f);
            }
            btnGo.transform.localScale = Vector3.Lerp(btnGo.transform.localScale, new Vector3(1.02f, 1.02f, 1f), 0.2f);
        }
        else
        {
            btnImg.color = DarkItemBg;
            outline.effectColor = new Color(0f, 1f, 0.82f, 0.3f);
            outline.effectDistance = new Vector2(1, 1);
            if (txt != null)
            {
                txt.fontSize = 16;
                txt.color = ParseColor("00ffd0");
            }
            btnGo.transform.localScale = Vector3.Lerp(btnGo.transform.localScale, Vector3.one, 0.2f);
        }
    }

    IEnumerator MenuButtonClickAnim(GameObject btnGo)
    {
        Vector3 originalScale = btnGo.transform.localScale;

        // 按下缩小
        btnGo.transform.localScale = new Vector3(0.95f, 0.95f, 1f);
        yield return new WaitForSeconds(0.08f);

        // 弹回
        btnGo.transform.localScale = new Vector3(1.05f, 1.05f, 1f);
        yield return new WaitForSeconds(0.05f);

        // 恢复原状
        btnGo.transform.localScale = originalScale;
    }

    void UpdateSolidifyBtn()
    {
        if (_solidifyBtnTxt == null) return;
        var p = GameManager.Instance?.Player;
        bool canAfford = p != null && p.evolutionPoints >= 200;
        _solidifyBtnTxt.text = canAfford ? "巨 固化记忆 (200EP)" : "巨 固化(需200EP)";
        _solidifyBtnTxt.color = canAfford ? Cyan : new Color(0.35f, 0.35f, 0.35f);
        if (_solidifyBtnImg != null)
        {
            var ol = _solidifyBtnImg.GetComponent<Outline>();
            if (ol) ol.effectColor = canAfford ? new Color(0f, 1f, 0.82f, 0.4f) : new Color(0.2f, 0.2f, 0.2f, 0.2f);
        }
    }

    void DoSaveGame()
    {
        try
        {
            bool success = SaveSystem.Instance?.Save(0) ?? false;
            if (success)
            {
                CompleteGameSystem.Instance?.AddCombatLog("游戏已保存");
                ShowFlashBanner("游戏已保存", new Color(0.3f, 0.85f, 0.55f), 1.5f);
            }
            else
            {
                ShowFlashBanner("保存失败", new Color(1f, 0.3f, 0.3f), 1.5f);
            }
        }
        catch (System.Exception ex)
        {
            ShowFlashBanner("保存失败", new Color(1f, 0.3f, 0.3f), 1.5f);
        }
    }

    void DoSolidifyMemory()
    {
        var p = GameManager.Instance?.Player;
        if (p == null || p.evolutionPoints < 200)
        {
            CompleteGameSystem.Instance?.AddCombatLog("✕ 需要200EP来固化记忆");
            return;
        }
        AnchorSystem.Instance?.TryActivateAltar();
    }

    // Phase 3 panel refs
    GameObject _evoOvl, _shopOvl, _bestOvl, _achOvl, _setOvl, _rankOvl, _dailyOvl, _fragOvl;
    GameObject _confirmOvl;  // 二次确认弹窗（退出登录等危险操作）
    Transform _evoList, _shopList, _bestList, _achList;
    bool _evoPanelBuilt, _shopPanelBuilt, _bestPanelBuilt, _achPanelBuilt;

    // Shared overlay builder: title bar (with close button) + scrollable content area
    Transform BuildOverlayScaffold(ref GameObject ovl, string panelName, string title, Color titleColor, Color bgColor, string bgTexture = null, string titleIcon = null)
    {
        ovl = Panel(panelName, bgColor);
        var panel = ovl;
        var root = panel.GetComponent<RectTransform>();

        // ── 关键修复: 重构图层顺序 ──
        // Unity UI 子物体总是渲染在父物体 Image 之上
        // 旧结构: Panel Image(半透明) → BgImg(上层,穿透!) → BgDarken
        // 新结构: Panel Image(透明容器) → BgImg(底层艺术) → BlockBg(中层遮挡+暗化) → BgDarken(顶层极薄)

        // Panel Image 改为完全透明容器, 仅负责 raycast 阻挡
        var panelImg = panel.GetComponent<Image>();
        panelImg.color = new Color(bgColor.r, bgColor.g, bgColor.b, 0f);

        // 移除 Panel 自带的 Outline/Shadow (移到 BlockBg 上才能可见)
        foreach (var ol in panel.GetComponents<Outline>()) Destroy(ol);
        foreach (var sh in panel.GetComponents<Shadow>()) Destroy(sh);

        bool hasArt = false;
        if (!string.IsNullOrEmpty(bgTexture))
        {
            var tex = LoadTex("UI/" + bgTexture);
            if (tex != null)
            {
                hasArt = true;
                // ═══ 底层: 艺术纹理 (完全不透明, 自身即可阻挡主页面) ═══
                var bgGo = new GameObject("BgImg", typeof(RectTransform), typeof(RawImage), typeof(CanvasGroup));
                bgGo.transform.SetParent(root, false);
                Stretch(bgGo);
                var bgRI = bgGo.GetComponent<RawImage>();
                bgRI.texture = tex;
                bgRI.color = new Color(1f, 1f, 1f, 1f);  // 完全不透明!
                bgGo.GetComponent<CanvasGroup>().blocksRaycasts = false;
            }
        }

        // ═══ 中层: 深色遮挡+暗化层 (始终存在, 保证完全遮盖主页面) ═══
        // 有艺术纹理时 alpha=0.60 → 60% 暗化 + 40% 艺术透出
        // 无艺术纹理时 alpha=0.62 → 底下能隐约看见, 不再一团黑
        float blockAlpha = hasArt ? 0.60f : 0.62f;
        var blockGo = new GameObject("BlockBg", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Shadow));
        blockGo.transform.SetParent(root, false);
        Stretch(blockGo);
        var blockImg = blockGo.GetComponent<Image>();
        blockImg.color = new Color(bgColor.r, bgColor.g, bgColor.b, blockAlpha);

        // 内层描边: 深蓝锐利轮廓 (1px, alpha 0.50) — 定义形状, 保证清晰可读
        var edgeOl = blockGo.GetComponent<Outline>();  // 第一个 Outline 自动挂在上面
        edgeOl.effectColor = ParasiteTowerColorScheme.SlateMid;  // 深蓝基调
        edgeOl.effectDistance = new Vector2(1, 1);

        // ★ 性能: 移除外层 glow Outline — 双层描边在低端机顶点翻倍, 0.22 alpha 视觉收益近零
        // (原 glowOl 已删除, 单层锐利描边足够)

        // 立体阴影 (右下 2px, alpha 0.25)
        var blockSh = blockGo.GetComponent<Shadow>();
        blockSh.effectColor = new Color(0, 0, 0, 0.25f);
        blockSh.effectDistance = new Vector2(2, -2);

        if (hasArt)
        {
            // ═══ 顶层: 极薄暗化 (仅保证文字边缘可读) ═══
            var darkGo = new GameObject("BgDarken", typeof(RectTransform), typeof(Image));
            darkGo.transform.SetParent(root, false);
            Stretch(darkGo);
            darkGo.GetComponent<Image>().color = new Color(0.02f, 0.015f, 0.05f, 0.08f);
            darkGo.GetComponent<Image>().raycastTarget = false;
        }

        // Header bar (fixed top 8%)
        var header = new GameObject("Header", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        header.transform.SetParent(root, false);
        var hRT = header.GetComponent<RectTransform>();
        hRT.anchorMin = new Vector2(0, 0.92f); hRT.anchorMax = Vector2.one;
        hRT.offsetMin = new Vector2(15, 0); hRT.offsetMax = new Vector2(-15, -8);
        var hhl = header.GetComponent<HorizontalLayoutGroup>();
        hhl.childAlignment = TextAnchor.MiddleCenter;
        hhl.childForceExpandWidth = false; hhl.childForceExpandHeight = false;
        hhl.childControlWidth = true; hhl.childControlHeight = true;
        hhl.spacing = 8;

        // Header 底部渐变条（极薄暗色向下淡出）
        GradientSeparator(header.transform, height: 1f, accentWidth: 0.35f, accent: titleColor);

        if (!string.IsNullOrEmpty(titleIcon))
        {
            var iconTex = LoadTex("UI/" + titleIcon);
            if (iconTex != null)
            {
                var icoWrap = new GameObject("TitleIconWrap", typeof(RectTransform), typeof(LayoutElement));
                icoWrap.transform.SetParent(header.transform, false);
                var wrapRT = icoWrap.GetComponent<RectTransform>();
                icoWrap.GetComponent<LayoutElement>().preferredWidth = 40;
                icoWrap.GetComponent<LayoutElement>().preferredHeight = 40;
                icoWrap.GetComponent<LayoutElement>().minWidth = 40;
                icoWrap.GetComponent<LayoutElement>().minHeight = 40;
                // 强制立即刷新 Layout，确保 rect 正确
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(header.GetComponent<RectTransform>());
                wrapRT.sizeDelta = new Vector2(40, 40); // 兜底
                BuildAspectIcon(icoWrap.transform, iconTex, 0, 1); // cover, 0 padding
                // ★ 性能: 图标外层发光描边已移除 — 静态装饰描边在低端机是纯顶点开销
            }
        }

        // 标题：保持 TxtGo 默认的黑色锐利 Outline (清晰度关键!)
        // ★ 性能: 极淡柔发光层(alpha 0.08)已移除 — 视觉收益近零
        var titleTxt = TxtGo(header.transform, title, 22, titleColor);
        titleTxt.fontStyle = FontStyle.Bold;
        titleTxt.alignment = TextAnchor.MiddleLeft;
        titleTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

        var closeGo = new GameObject("X", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        closeGo.transform.SetParent(header.transform, false);
        var closeLe = closeGo.AddComponent<LayoutElement>();
        closeLe.preferredWidth = 44;
        closeLe.preferredHeight = 36;

        var closeRT = closeGo.GetComponent<RectTransform>();
        closeRT.sizeDelta = new Vector2(36, 36);

        var closeImg = closeGo.GetComponent<Image>();
        closeImg.color = ParasiteTowerArtOptimization.UIPolish.ButtonStyle.CloseButton.NormalBg;
        closeImg.raycastTarget = true;

        var closeOl = closeGo.GetComponent<Outline>();
        closeOl.effectColor = ParasiteTowerArtOptimization.UIPolish.ButtonStyle.CloseButton.NormalBorder;
        closeOl.effectDistance = new Vector2(2, 2);

        var closeTxt = TxtGo(closeGo.transform, "X", 22, ParasiteTowerArtOptimization.UIPolish.ButtonStyle.CloseButton.NormalText);
        closeTxt.alignment = TextAnchor.MiddleCenter;
        closeTxt.fontStyle = FontStyle.Bold;
        Stretch(closeTxt.gameObject);

        var closeBtn = closeGo.GetComponent<Button>();
        closeBtn.targetGraphic = closeImg;
        var closeBtnColors = closeBtn.colors;
        closeBtnColors.normalColor = ParasiteTowerArtOptimization.UIPolish.ButtonStyle.CloseButton.NormalBg;
        closeBtnColors.highlightedColor = ParasiteTowerArtOptimization.UIPolish.ButtonStyle.CloseButton.HoverBg;
        closeBtnColors.pressedColor = ParasiteTowerArtOptimization.UIPolish.ButtonStyle.CloseButton.PressBg;
        closeBtnColors.selectedColor = ParasiteTowerArtOptimization.UIPolish.ButtonStyle.CloseButton.HoverBg;
        closeBtnColors.disabledColor = new Color(0.1f, 0.08f, 0.1f, 0.6f);
        closeBtnColors.colorMultiplier = 1f;
        closeBtnColors.fadeDuration = 0.1f;
        closeBtn.colors = closeBtnColors;
        closeBtn.onClick.AddListener(() => StartCoroutine(CloseOverlayAnimated(panel)));

        var closeShadow = closeGo.AddComponent<Shadow>();
        closeShadow.effectColor = new Color(0.3f, 0.05f, 0.08f, 0.15f);
        closeShadow.effectDistance = new Vector2(1, -1);

        var closeFeedback = closeGo.AddComponent<ButtonPressFeedback>();
        closeFeedback.SetCloseButtonStyle(true);

        // Separator line under header — 中间 accent 亮色, 两端淡出
        var sepGo = GradientSeparator(root, height: 1f, accentWidth: 0.5f, accent: titleColor);
        var sepRT = sepGo.GetComponent<RectTransform>();
        sepRT.anchorMin = new Vector2(0.06f, 0.915f); sepRT.anchorMax = new Vector2(0.94f, 0.917f);
        sepRT.offsetMin = Vector2.zero; sepRT.offsetMax = Vector2.zero;

        // Scrollable content area (92% of screen)
        var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.transform.SetParent(root, false);
        var sRT = scrollGo.GetComponent<RectTransform>();
        sRT.anchorMin = Vector2.zero; sRT.anchorMax = new Vector2(1, 0.91f);
        sRT.offsetMin = Vector2.zero; sRT.offsetMax = Vector2.zero;
        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 30f;

        var vpGo = new GameObject("VP", typeof(RectTransform), typeof(Image), typeof(Mask));
        vpGo.transform.SetParent(scrollGo.transform, false);
        Stretch(vpGo);
        var vpImg = vpGo.GetComponent<Image>();
        vpImg.color = new Color(1,1,1,0.003f);
        vpImg.raycastTarget = false;  // 关键: 允许 raycast 穿透到 Content 里的 Button，同时 ScrollRect 拖拽通过 parent 链生效
        vpGo.GetComponent<Mask>().showMaskGraphic = false;
        scroll.viewport = vpGo.GetComponent<RectTransform>();

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(vpGo.transform, false);
        var cRT = contentGo.GetComponent<RectTransform>();
        cRT.anchorMin = new Vector2(0, 1); cRT.anchorMax = new Vector2(1, 1);
        cRT.pivot = new Vector2(0.5f, 1); cRT.sizeDelta = Vector2.zero;
        var cvl = contentGo.GetComponent<VerticalLayoutGroup>();
        cvl.padding = new RectOffset(15, 15, 10, 30);
        cvl.spacing = 8;
        cvl.childAlignment = TextAnchor.UpperCenter;
        cvl.childForceExpandWidth = true;
        cvl.childForceExpandHeight = false;
        contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = cRT;

        panel.SetActive(false);
        return contentGo.transform;
    }

    IEnumerator CloseOverlayAnimated(GameObject panel)
    {
        yield return UIAnimationSystem.ScaleOutSmooth(panel.GetComponent<RectTransform>(), 0.9f, 0.15f);
        // ★ 动画期间面板可能被 Destroy (图鉴每次 Show 前重建 / 页签与菜单快速连点) —
        //   ScaleOutSmooth 内部有 null 防护会提前退出, 外层必须同步防护, 否则对已销毁对象 SetActive 抛 MissingReferenceException
        if (panel == null) yield break;
        panel.SetActive(false);
        var cg = panel.GetComponent<CanvasGroup>();
        if (cg) cg.alpha = 1f;
        panel.GetComponent<RectTransform>().localScale = Vector3.one;
    }

    void OpenOverlayAnimated(GameObject panel)
    {
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();   // ★ 置顶: 菜单等旧面板的关闭动画/遮罩不再盖住新面板 (点击失效根治)
        var rt = panel.GetComponent<RectTransform>();
        rt.localScale = Vector3.one;

        // 重置所有 ScrollRect 到顶部 — 避免旧 Scroll 位置残留导致只显示底部
        var scrolls = panel.GetComponentsInChildren<ScrollRect>();
        foreach (var s in scrolls)
        {
            s.verticalNormalizedPosition = 1f;
            s.horizontalNormalizedPosition = 1f;
        }

        StartCoroutine(UIAnimationSystem.ScaleInSmooth(rt, 0.85f, 0.25f));
    }
}
