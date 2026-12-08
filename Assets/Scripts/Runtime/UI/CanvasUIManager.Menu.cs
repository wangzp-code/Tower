using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public partial class CanvasUIManager
{
    // ========== MENU ==========
    // Menu dynamic refs
    Text _menuLastRunHost, _menuLastRunPoll, _menuSaveTimeTxt;
    Text _menuRunStatus;
    GameObject _menuContinueBtn;
    GameObject _menuNewBtn;
    GameObject _menuLastRunCard;
    Image _menuPollBar;

    float _menuSyncTime;
    bool _menuBuiltWithPeripherals;

    void SyncMainMenu()
    {
        // ★ 先读存档 + 刷卡片 — 轻操作, 必须每次都跑 (注销后立刻隐藏存档卡)
        // ★ 双保险: 先硬查文件系统, 再读 GetSaveInfo
        string savePath = System.IO.Path.Combine(Application.persistentDataPath, "Saves", "save_0.json");
        string bakPath = savePath + ".bak";
        bool fileOnDisk = System.IO.File.Exists(savePath) || System.IO.File.Exists(bakPath);
        
        var save = fileOnDisk ? SaveSystem.Instance?.GetSaveInfo(0) : null;
        bool hasSave = fileOnDisk && save != null && save.player != null && save.currentFloor > 0;

        if (_menuLastRunCard != null) SA(_menuLastRunCard, hasSave);
        if (_menuContinueBtn != null) SA(_menuContinueBtn, hasSave);
        if (_menuNewBtn != null) SA(_menuNewBtn, true);

        if (hasSave)
        {
            string progressLabel = $"第{save.currentStage}轮 · F{save.currentFloor}层";
            ST(_menuRunStatus, progressLabel);
            if (save.player != null)
            {
                ST(_menuLastRunHost, CName(save.player.selectedClass));
                float poll = save.player.pollution;
                ST(_menuLastRunPoll, $"{poll:F0}%");
                if (_menuPollBar != null)
                {
                    float pct = Mathf.Clamp01(poll / 100f);
                    var pRT = _menuPollBar.GetComponent<RectTransform>();
                    pRT.anchorMax = new Vector2(pct, 1);
                    _menuPollBar.color = pct < 0.3f ? Cyan : pct < 0.6f ? Purp : Mag;
                }
            }
            string timeStr = save.saveTime.Year > 2000 ? save.saveTime.ToString("MM/dd HH:mm") : "已保存";
            ST(_menuSaveTimeTxt, $"最近保存 {timeStr}");
            if (_menuContinueBtn != null)
            {
                var t = _menuContinueBtn.GetComponentInChildren<Text>();
                if (t != null) t.text = "▶  继续寄生";
            }
        }
        else
        {
            ST(_menuRunStatus, "新的实验等待启动");
            ST(_menuLastRunHost, "尚未建档");
            ST(_menuLastRunPoll, "0%");
            if (_menuPollBar != null)
            {
                var pRT = _menuPollBar.GetComponent<RectTransform>();
                pRT.anchorMax = new Vector2(0f, 1);
            }
            ST(_menuSaveTimeTxt, "点击下方按钮启动");
            // 主按钮文案: 无存档 → 开始实验
            if (_menuContinueBtn != null)
            {
                var t = _menuContinueBtn.GetComponentInChildren<Text>();
                if (t != null) t.text = "▶  开始实验";
            }
        }

        if (_menuPollBar != null)
        {
            var p = GameManager.Instance?.Player;
            float poll = 0f;
            if (p != null)
                poll = p.pollution;
            else if (hasSave && save.player != null)
                poll = save.player.pollution;
            float pct = Mathf.Clamp01(poll / 100f);
            var pRT = _menuPollBar.GetComponent<RectTransform>();
            pRT.anchorMax = new Vector2(pct, 1);
            _menuPollBar.color = pct < 0.3f ? Cyan : pct < 0.6f ? Purp : Mag;
        }

        // ★ 顶部身份栏/头像每次同步都刷新
        SyncMenuPlayerBar();
        RefreshMenuAvatar();

        // ★ 2秒冷却 — 只挡 BuildMenu 这种重操作, 不挡上面的存档卡片刷新
        if (Time.time - _menuSyncTime < 2f) return;
        _menuSyncTime = Time.time;

        bool hasPeripherals = ModuleUnlockSystem.Instance != null && ModuleUnlockSystem.Instance.IsAnyPeripheralModuleUnlocked();
        if (_menuBuiltWithPeripherals != hasPeripherals && _menuPanel != null)
        {
            Destroy(_menuPanel);
            _menuPanel = null;
            if (_avatarBtn != null) { Destroy(_avatarBtn); _avatarBtn = null; }
            BuildMenu();
            if (_avatarBtn) _avatarBtn.transform.SetAsLastSibling();
        }
    }

    void BuildLoginPanel()
    {
        _loginPanel = Panel("Login", ParasiteTowerColorScheme.BioBgDeep);
        var loginBg = _loginPanel.GetComponent<Image>();
        // ★ 不透明底板: Panel() 默认 alpha 0.35 会透出下层 shader 垃圾帧(绿色), 登录页直接盖死
        loginBg.color = new Color(ParasiteTowerColorScheme.NearBlack.r, ParasiteTowerColorScheme.NearBlack.g, ParasiteTowerColorScheme.NearBlack.b, 1f);
        var rt = _loginPanel.GetComponent<RectTransform>();

        // ── 背景: 登录页专用塔+雾主视觉 (即梦 AI 生成, v3 已裁 AI 生成角标+水印) ──
        var heroTex = LoadTex("UI/menu_login_bg_v3");
        LogHelper.Debug($"[LoginBg] menu_login_bg_v3 加载结果: {(heroTex != null ? "OK " + heroTex.width + "x" + heroTex.height : "NULL — 走 fallback 红色判案层")}");
        if (heroTex != null)
        {
            var bgGo = new GameObject("BgHero", typeof(RectTransform), typeof(RawImage));
            bgGo.transform.SetParent(rt, false);
            bgGo.transform.SetAsFirstSibling();
            var bgRI = bgGo.GetComponent<RawImage>();
            bgRI.texture = heroTex;
            // ★ 关键: Panel 本体挂了 VerticalLayoutGroup, 会把 BgHero 当布局子项压成小条带
            //   ignoreLayout = true 让 VL 跳过它, anchor stretch 才能生效
            var bgIgnore = bgGo.AddComponent<LayoutElement>();
            bgIgnore.ignoreLayout = true;
            // ★ cover 模式全屏: 方图高度撑满竖屏, 左右裁边塔居中 — 下半部不再留纯色底
            float texAspect = (float)heroTex.width / heroTex.height;
            float rectAspect = 540f / 960f;   // Canvas 参考分辨率
            if (texAspect > rectAspect)
            {
                float uvW = rectAspect / texAspect;
                bgRI.uvRect = new Rect((1f - uvW) * 0.5f, 0f, uvW, 1f);
            }
            else
            {
                float uvH = texAspect / rectAspect;
                bgRI.uvRect = new Rect(0f, (1f - uvH) * 0.5f, 1f, uvH);
            }
            // ★ alpha 1.0: 新 AI 图本身为暗色成品图, 半透明反而让底色反客为主冲淡细节
            ThemeUIHelper.ApplyArtBackgroundTint(bgRI, 1f);
            bgRI.raycastTarget = false;
            var bgRT = bgGo.GetComponent<RectTransform>();
            bgRT.anchorMin = Vector2.zero; bgRT.anchorMax = Vector2.one;
            bgRT.offsetMin = Vector2.zero; bgRT.offsetMax = Vector2.zero;
        }
        else
        {
            var fallbackBg = new GameObject("FallbackBg", typeof(RectTransform), typeof(RawImage));
            fallbackBg.transform.SetParent(rt, false);
            fallbackBg.transform.SetAsFirstSibling();
            var fbRI = fallbackBg.GetComponent<RawImage>();
            // ★ 判案色: 暗红 — Play 后看到红色 = 新代码在跑且图未导入; 看到绿色 = 旧程序集
            fbRI.texture = MakeGradientTex(256, new Color(0.30f, 0.03f, 0.04f), new Color(0.18f, 0.02f, 0.06f));
            fbRI.color = Color.white;
            fbRI.raycastTarget = false;
            var fbRT = fallbackBg.GetComponent<RectTransform>();
            fbRT.anchorMin = Vector2.zero; fbRT.anchorMax = Vector2.one;
            fbRT.offsetMin = Vector2.zero; fbRT.offsetMax = Vector2.zero;
        }

        var vl = AddVL(_loginPanel, 30, 12);
        Spacer(vl, 160);

        var title = Txt(vl, "血 肉 拼 装 塔", 42, Bright, 60).GetComponent<Text>();
        title.fontStyle = FontStyle.Bold;
        title.alignment = TextAnchor.MiddleCenter;

        Spacer(vl, 6);
        // ★ 副标题提亮 0.35→0.50
        var sub = Txt(vl, "F L E S H   A S S E M B L Y   T O W E R", 9, new Color(0.50f, 0.52f, 0.62f), 18).GetComponent<Text>();
        sub.alignment = TextAnchor.MiddleCenter;

        Spacer(vl, 20);
        var quote = Txt(vl, "「你每夺走一个身体，就离自己更远一步。」", 13, MutedPurp, 25).GetComponent<Text>();
        quote.alignment = TextAnchor.MiddleCenter;

        Spacer(vl, 50);

        // 游客登录标签
        var loginLabel = Txt(vl, "— 游客登录 —", 16, Cyan, 30).GetComponent<Text>();
        loginLabel.alignment = TextAnchor.MiddleCenter;
        loginLabel.fontStyle = FontStyle.Bold;

        Spacer(vl, 20);

        Txt(vl, "输入昵称（留空自动生成）", 11, Dim, 20).GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
        Spacer(vl, 6);

        var inputGo = new GameObject("NickInput", typeof(RectTransform), typeof(Image), typeof(InputField));
        inputGo.transform.SetParent(vl.transform, false);
        inputGo.AddComponent<LayoutElement>().preferredHeight = 48;
        inputGo.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.14f, 0.9f);
        // ★ 关掉 Outline — 和 NavBar 一样避免渲染抖动闪烁
        var inpOL = inputGo.AddComponent<Outline>();
        inpOL.enabled = false;
        // ★ placeholder 0.4→0.50
        var phTxt = TxtGo(inputGo.transform, "请输入昵称...", 14, new Color(0.50f, 0.45f, 0.60f));
        phTxt.alignment = TextAnchor.MiddleCenter;
        Stretch(phTxt.gameObject);
        var inputTxt = TxtGo(inputGo.transform, "", 14, Bright);
        inputTxt.alignment = TextAnchor.MiddleCenter;
        Stretch(inputTxt.gameObject);
        _loginNickInput = inputGo.GetComponent<InputField>();
        _loginNickInput.textComponent = inputTxt;
        _loginNickInput.placeholder = phTxt;
        _loginNickInput.targetGraphic = inputGo.GetComponent<Image>();
        _loginNickInput.characterLimit = 12;

        Spacer(vl, 30);

        var startBtn = new GameObject("StartBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        startBtn.transform.SetParent(vl.transform, false);
        startBtn.AddComponent<LayoutElement>().preferredHeight = 56;
        var startImg = startBtn.GetComponent<Image>();
        startImg.color = ParasiteTowerColorScheme.GlowAccent;
        var startOL = startBtn.GetComponent<Outline>();
        startOL.effectColor = ParasiteTowerArtOptimization.UIPolish.ButtonStyle.NormalBorder;
        startOL.effectDistance = new Vector2(1, 1);
        var startShadow = startBtn.AddComponent<Shadow>();
        startShadow.effectColor = new Color(0, 0, 0, 0.28f);
        startShadow.effectDistance = new Vector2(0, -2);
        var startTxt = TxtGo(startBtn.transform, "开 始 旅 程", 20, Cyan);
        startTxt.alignment = TextAnchor.MiddleCenter;
        startTxt.fontStyle = FontStyle.Bold;
        Stretch(startTxt.gameObject);
        var startButton = startBtn.GetComponent<Button>();
        startButton.targetGraphic = startImg;
        var startColors = startButton.colors;
        startColors.highlightedColor = new Color(0.08f, 0.24f, 0.20f, 1f);
        startColors.pressedColor = new Color(0.04f, 0.12f, 0.10f, 1f);
        startButton.colors = startColors;
        startBtn.AddComponent<ButtonPressFeedback>();
        startButton.onClick.AddListener(() => {
            if (GuestAuthManager.Instance == null) return;
            string nick = _loginNickInput != null ? _loginNickInput.text : "";
            GuestAuthManager.Instance.GuestLogin(string.IsNullOrEmpty(nick) ? null : nick);
            SA(_loginPanel, false);
            
            bool isFirstRun = !ModuleUnlockSystem.Instance.IsAnyPeripheralModuleUnlocked();
            if (isFirstRun)
            {
                GameManager.Instance?.StartNewGame("Short");
            }
            else
            {
                Show(CompleteGameSystem.RunScreen.MainMenu);
                SyncMenuPlayerBar();
            }
        });

        Spacer(vl, 60);
        Txt(vl, $"v{Application.version}", 9, new Color(0.3f, 0.3f, 0.35f), 16).GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
    }

    void BuildMenu()
    {
        // ★ 主菜单面板底色 — 从纯黑(0.06,0.04,0.10)→冷石板蓝(0.08,0.10,0.16), 有基调不发闷
        _menuPanel = Panel("Menu", new Color(0.08f, 0.10f, 0.16f, 1f));
        EnsureEventSystem();

        // ★ 主菜单头像: 读 PlayerPrefs 选中的职业, 不随机
        string selectedHeroId = PlayerPrefs.GetString("pt_selected_avatar_class", "titan");
        int heroIdx = 0;
        for (int i = 0; i < ClassCards.Length; i++)
        {
            if (ClassCards[i].id == selectedHeroId) { heroIdx = i; break; }
        }
        _avatarTex = LoadTex(HeroIconPaths[heroIdx]);

        // === Background art layers ===
        BuildMenuBackground(_menuPanel.transform);

        // Scrollable content (created first so TopBar/NavBar render on top)
        var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.transform.SetParent(_menuPanel.transform, false);
        var scrollRT = scrollGo.GetComponent<RectTransform>();
        scrollRT.anchorMin = Vector2.zero;
        scrollRT.anchorMax = new Vector2(1, 1);
        // 滚动区域底部留出导航栏空间 - 使用设计令牌
        scrollRT.offsetMin = new Vector2(0, UIDesignTokens.Layout.ScrollBottomOffset);
        scrollRT.offsetMax = new Vector2(0, -UIDesignTokens.Component.TopBarHeight - UIDesignTokens.Space.M);
        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;  // Clamped 而非 Elastic — 防止持续回弹导致的布局抖动/闪烁
        scroll.scrollSensitivity = 30f;

        var vpGo = new GameObject("VP", typeof(RectTransform), typeof(Image), typeof(Mask));
        vpGo.transform.SetParent(scrollGo.transform, false);
        Stretch(vpGo);
        vpGo.GetComponent<Image>().color = new Color(1,1,1,0.003f);
        vpGo.GetComponent<Mask>().showMaskGraphic = false;
        scroll.viewport = vpGo.GetComponent<RectTransform>();

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(vpGo.transform, false);
        var contentRT = contentGo.GetComponent<RectTransform>();
        contentRT.anchorMin = new Vector2(0, 1);
        contentRT.anchorMax = new Vector2(1, 1);
        contentRT.pivot = new Vector2(0.5f, 1);
        contentRT.sizeDelta = new Vector2(0, 0);
        var contentVL = contentGo.GetComponent<VerticalLayoutGroup>();
        contentVL.padding = new RectOffset(24, 24, 0, 30);
        contentVL.spacing = 0;
        contentVL.childAlignment = TextAnchor.UpperCenter;
        // ★ v4 关键修复: childForceExpandWidth=false, 让卡片和按钮用 preferredWidth 居中而不是被拉成全宽长条
        contentVL.childForceExpandWidth = false;
        contentVL.childForceExpandHeight = false;
        var csf = contentGo.GetComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = contentRT;

        // ── Section 1: Title area — 主标题 + 副标题 + 描述 + 渐变分隔线 ──
        Spacer(contentVL, 16);  // ★ v4.6: 顶部留白 44→16, 页面整体下移

        var titleTxt = Txt(contentVL, LocalizationData.T("血肉拼装塔"), 29,
            ParasiteTowerColorScheme.White, 36);
        var titleText = titleTxt.GetComponent<Text>();
        titleText.fontStyle = FontStyle.Bold;
        titleText.alignment = TextAnchor.MiddleCenter;
        var gl = titleTxt.gameObject.AddComponent<Outline>();
        gl.effectColor = new Color(ParasiteTowerColorScheme.HealthGreen.r,
            ParasiteTowerColorScheme.HealthGreen.g, ParasiteTowerColorScheme.HealthGreen.b, 0.18f);
        gl.effectDistance = new Vector2(2, 2);

        Spacer(contentVL, 8);
        // ★ v4.6: 副标题字号 9→11, 描述字号 10→12
        var subTxt = Txt(contentVL, "F L E S H   A S S E M B L Y   T O W E R", 11,
            new Color(ParasiteTowerColorScheme.HealthGreen.r,
                ParasiteTowerColorScheme.HealthGreen.g,
                ParasiteTowerColorScheme.HealthGreen.b, 0.70f), 14);
        subTxt.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;

        Spacer(contentVL, 8);
        var descTxt = Txt(contentVL, "感染 · 变异 · 重组，向深塔顶端进化", 12,
            ParasiteTowerColorScheme.MidGray, 16);
        descTxt.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;

        // 发光渐变分隔线
        var hlSep = GradientSeparator(contentGo.transform, height: 1.5f, accentWidth: 0.45f,
            accent: ParasiteTowerColorScheme.HealthGreen);
        var hlSepLE = hlSep.AddComponent<LayoutElement>();
        hlSepLE.preferredHeight = 10; hlSepLE.flexibleHeight = 0;

        // ★ v4.6: 用户要求删掉中间发光方块 (Hero 剪影), 换成柔和 spacer 留白
        // 背景角色大图已经在 BGRoot 里, 中间不需要额外的装饰块
        Spacer(contentVL, 16);

        // ★ v4.6: 对齐参考图 — 存档卡+按钮直接放 contentVL, 不套 ContinueGroup
        // ── 存档卡 ──
        BuildMenuLastRunCard(contentGo.transform);

        Spacer(contentVL, 14);

        // ── 主按钮: 继续寄生 ──
        _menuContinueBtn = BuildMenuMainButton(contentGo.transform, LocalizationData.T("▶  继续寄生"), 17, Bright,
            new Color(ParasiteTowerColorScheme.HealthGreen.r, ParasiteTowerColorScheme.HealthGreen.g, ParasiteTowerColorScheme.HealthGreen.b, 0.45f),
            new Color(ParasiteTowerColorScheme.HealthGreen.r, ParasiteTowerColorScheme.HealthGreen.g, ParasiteTowerColorScheme.HealthGreen.b, 0.65f), true);
        _menuContinueBtn.GetComponent<Button>().onClick.AddListener(() => {
            if (SaveSystem.Instance != null && SaveSystem.Instance.GetSaveInfo(0) != null)
                GameManager.Instance?.LoadGame(0);
            else
                GoToModeSelect();
        });

        Spacer(contentVL, 14);

        // ★ v4.5: 文案改为用户方案 — "开启新一轮"
        _menuNewBtn = BuildMenuMainButton(contentGo.transform, LocalizationData.T("开启新一轮"), 14, Bright,
            ParasiteTowerColorScheme.UiBtnBgHover, ParasiteTowerColorScheme.HealthGreen, false);
        _menuNewBtn.GetComponent<Button>().onClick.AddListener(() => GoToModeSelect());

        Spacer(contentVL, 20);

        // ── Section 5: Side function entries ──
        // 首局隐藏次要入口，专注体验核心玩法
        if (ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.Archive))
            BuildSideButton(_menuPanel.transform, "记忆", "icon_archive", 0.06f, 0.50f, Purp, "记忆档案");
        if (ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.EchoAltar))
            BuildSideButton(_menuPanel.transform, "圣坛", "icon_altar", 0.06f, 0.39f, Purp, "残响圣坛");
        if (ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.DailyReward))
            BuildSideButton(_menuPanel.transform, "签到", "icon_daily", 0.06f, 0.28f, Purp, "每日登录");
        if (ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.ChallengeMode))
            BuildSideButton(_menuPanel.transform, "挑战", "挑战", 0.94f, 0.50f, Cyan, "挑战模式");
        if (ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.Achievements))
            BuildSideButton(_menuPanel.transform, "记录", "icon_records", 0.94f, 0.39f, Cyan, "记录管理");
        if (ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.Leaderboard))
            BuildSideButton(_menuPanel.transform, "排行", "icon_ranking", 0.94f, 0.28f, Cyan, "暗塔排行");

        // === Bottom navigation bar (fixed, above scroll) ===
        BuildMenuNavBar(_menuPanel.transform);

        // === Top identity bar (rendered last, on top of everything) ===
        BuildMenuTopBar(_menuPanel.transform);

        SyncMenuPlayerBar();
        // ★ 必须先记录本次构建时的解锁状态, 再调 SyncMainMenu —
        //   否则 SyncMainMenu 里的"解锁状态变化则重建"判断会在递归里反复触发
        _menuBuiltWithPeripherals = ModuleUnlockSystem.Instance != null && ModuleUnlockSystem.Instance.IsAnyPeripheralModuleUnlocked();
        _menuSyncTime = 0f;  // ★ 强制清冷却, 让 SyncMainMenu 立刻跑一次同步存档卡
        SyncMainMenu();

        // === Menu entrance animation - staggered fade-in ===
        if (_menuEntranceCo != null) StopCoroutine(_menuEntranceCo);  // 先停旧协程, 防多个协程并发闪烁
        _menuEntranceCo = StartCoroutine(AnimateMenuEntrance());
    }

    Coroutine _menuEntranceCo;  // 跟踪入场动画协程, 防止重复启动

    /// <summary>
    /// 菜单入场动画 - 分阶段渐入各元素，提供层次感和仪式感
    /// </summary>
    IEnumerator AnimateMenuEntrance()
    {
        if (_menuPanel == null) yield break;

        float stagger = UIDesignTokens.Motion.StaggerDelay;
        float fadeDur = UIDesignTokens.Motion.StateChange;
        float slideDur = UIDesignTokens.Motion.PanelSlide;

        // 1. 面板整体淡入
        var panelRT = _menuPanel.GetComponent<RectTransform>();
        var panelCG = _menuPanel.GetComponent<CanvasGroup>() ?? _menuPanel.AddComponent<CanvasGroup>();
        panelCG.alpha = 0f;
        float elapsed = 0f;
        while (elapsed < fadeDur)
        {
            elapsed += Time.deltaTime;
            panelCG.alpha = Mathf.Clamp01(elapsed / fadeDur);
            yield return null;
        }
        panelCG.alpha = 1f;

        // 2. 导航栏从底部滑入
        var navBar = _menuPanel.transform.Find("NavBar");
        if (navBar != null)
        {
            var navRT = navBar.GetComponent<RectTransform>();
            Vector2 origPos = navRT.anchoredPosition;
            navRT.anchoredPosition = origPos + new Vector2(0, -20f);
            var navCG = navBar.GetComponent<CanvasGroup>() ?? navBar.gameObject.AddComponent<CanvasGroup>();
            navCG.alpha = 0f;

            elapsed = 0f;
            while (elapsed < slideDur)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / slideDur;
                float ease = 1f - Mathf.Pow(1f - t, 3f); // easeOutCubic
                navRT.anchoredPosition = origPos + new Vector2(0, -20f * (1f - ease));
                navCG.alpha = ease;
                yield return null;
            }
            navRT.anchoredPosition = origPos;
            navCG.alpha = 1f;
        }

        // 3. 顶部栏从顶部滑入
        var topBar = _menuPanel.transform.Find("TopBar");
        if (topBar != null)
        {
            var topRT = topBar.GetComponent<RectTransform>();
            Vector2 origPos = topRT.anchoredPosition;
            topRT.anchoredPosition = origPos + new Vector2(0, 15f);
            var topCG = topBar.GetComponent<CanvasGroup>() ?? topBar.gameObject.AddComponent<CanvasGroup>();
            topCG.alpha = 0f;

            elapsed = 0f;
            while (elapsed < slideDur)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / slideDur;
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                topRT.anchoredPosition = origPos + new Vector2(0, 15f * (1f - ease));
                topCG.alpha = ease;
                yield return null;
            }
            topRT.anchoredPosition = origPos;
            topCG.alpha = 1f;
        }

        // 4. 侧边按钮错落淡入
        string[] sideBtnNames = { "Side_记忆档案", "Side_残响圣坛", "Side_每日登录", "Side_挑战模式", "Side_记录管理", "Side_暗塔排行" };
        for (int i = 0; i < sideBtnNames.Length; i++)
        {
            var sideBtn = _menuPanel.transform.Find(sideBtnNames[i]);
            if (sideBtn == null) continue;

            var btnRT = sideBtn.GetComponent<RectTransform>();
            var btnCG = sideBtn.GetComponent<CanvasGroup>() ?? sideBtn.gameObject.AddComponent<CanvasGroup>();
            btnCG.alpha = 0f;
            btnRT.localScale = Vector3.one * 0.85f;

            // 错落延迟
            yield return new WaitForSeconds(stagger);

            elapsed = 0f;
            float localDur = UIDesignTokens.Motion.Hover;
            while (elapsed < localDur)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / localDur;
                btnCG.alpha = Mathf.Clamp01(t);
                btnRT.localScale = Vector3.Lerp(Vector3.one * 0.85f, Vector3.one, t);
                yield return null;
            }
            btnCG.alpha = 1f;
            btnRT.localScale = Vector3.one;
        }
    }

    void BuildMenuBackground(Transform parent)
    {
        // ★ 主菜单背景: 血肉拱门内部视角 (即梦 AI 生成, 已裁水印) — 中央暗部留给 UI
        var heroTex = LoadTex("UI/menu_home_bg");
        if (heroTex != null)
        {
            var heroGo = new GameObject("BgHero", typeof(RectTransform), typeof(RawImage));
            heroGo.transform.SetParent(parent, false);
            heroGo.transform.SetAsFirstSibling();
            var heroRI = heroGo.GetComponent<RawImage>();
            heroRI.texture = heroTex;
            // ★ alpha 1.0: 拱门图中央天然深暗, 不透明呈现完整氛围
            ThemeUIHelper.ApplyArtBackgroundTint(heroRI, 1f);
            heroRI.raycastTarget = false;
            var hRT = heroGo.GetComponent<RectTransform>();
            hRT.anchorMin = Vector2.zero;
            hRT.anchorMax = Vector2.one;
            hRT.offsetMin = Vector2.zero; hRT.offsetMax = Vector2.zero;
        }
        else
        {
            var fallbackBg = new GameObject("FallbackBg", typeof(RectTransform), typeof(RawImage));
            fallbackBg.transform.SetParent(parent, false);
            fallbackBg.transform.SetAsFirstSibling();
            var fbRI = fallbackBg.GetComponent<RawImage>();
            fbRI.texture = MakeGradientTex(256, ParasiteTowerColorScheme.NearBlack, new Color(0.12f, 0.08f, 0.22f));
            fbRI.color = Color.white;
            fbRI.raycastTarget = false;
            var fbRT = fallbackBg.GetComponent<RectTransform>();
            fbRT.anchorMin = Vector2.zero; fbRT.anchorMax = Vector2.one;
            fbRT.offsetMin = Vector2.zero; fbRT.offsetMax = Vector2.zero;
        }

        var monsterTex = LoadTex("UI/menu_monsters");
        if (monsterTex != null)
        {
            var monGo = new GameObject("BgMonsters", typeof(RectTransform), typeof(RawImage));
            monGo.transform.SetParent(parent, false);
            monGo.transform.SetSiblingIndex(1);
            var monRI = monGo.GetComponent<RawImage>();
            monRI.texture = monsterTex;
            ThemeUIHelper.ApplyArtBackgroundTint(monRI, 0.45f);
            monRI.raycastTarget = false;
            var mRT = monGo.GetComponent<RectTransform>();
            mRT.anchorMin = Vector2.zero;
            mRT.anchorMax = new Vector2(1, 0.4f);
            mRT.offsetMin = Vector2.zero; mRT.offsetMax = Vector2.zero;
        }

        // ★ v4.5: 对齐用户方案 — 三层压暗遮罩, 让文字立即清晰
        // 背景角色大图 + 怪物剪影 + 三层渐变压暗, 背景氛围但不抢 UI
        var bgSibling = 2;

        // ★ v4.6: 用户要求再压暗 25%, 让视觉焦点顺序: 按钮 > 存档卡 > 标题 > 背景角色
        // ── Layer 1: TopShadow — alpha 0.45→0.55, anchor 0.78→0.70 ──
        var topShadow = new GameObject("TopShadow", typeof(RectTransform), typeof(RawImage));
        topShadow.transform.SetParent(parent, false);
        topShadow.transform.SetSiblingIndex(bgSibling++);
        var tsRI = topShadow.GetComponent<RawImage>();
        tsRI.texture = MakeGradientTex(64, new Color(0, 0, 0, 0.55f), Color.clear);
        tsRI.raycastTarget = false;
        var tsRT = topShadow.GetComponent<RectTransform>();
        tsRT.anchorMin = new Vector2(0, 0.70f); tsRT.anchorMax = Vector2.one;
        tsRT.offsetMin = Vector2.zero; tsRT.offsetMax = Vector2.zero;

        // ── Layer 2: CenterOverlay — 中部黑色透明层 alpha 0.25→0.35 ──
        var centerOverlay = new GameObject("CenterOverlay", typeof(RectTransform), typeof(Image));
        centerOverlay.transform.SetParent(parent, false);
        centerOverlay.transform.SetSiblingIndex(bgSibling++);
        centerOverlay.GetComponent<Image>().color = new Color(0, 0, 0, 0.35f);
        centerOverlay.GetComponent<Image>().raycastTarget = false;
        var coRT = centerOverlay.GetComponent<RectTransform>();
        coRT.anchorMin = Vector2.zero; coRT.anchorMax = Vector2.one;
        coRT.offsetMin = Vector2.zero; coRT.offsetMax = Vector2.zero;

        // ── Layer 3: BottomShadow — ★ 已按用户要求删除: 底部黑色渐变遮罩挡住拱门图下半部氛围
        bgSibling++; // 占位保持后续层 sibling 顺序稳定

        // ── Layer 4: Vignette — 暗角 ──
        var vignette = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage));
        vignette.transform.SetParent(parent, false);
        vignette.transform.SetSiblingIndex(bgSibling++);
        var vigRI = vignette.GetComponent<RawImage>();
        vigRI.texture = MakeGradientTex(128, new Color(0, 0, 0, 0.8f), Color.clear);
        vigRI.color = new Color(0, 0, 0, 0.55f);
        vigRI.raycastTarget = false;
        var vigRT = vignette.GetComponent<RectTransform>();
        vigRT.anchorMin = Vector2.zero; vigRT.anchorMax = Vector2.one;
        vigRT.offsetMin = Vector2.zero; vigRT.offsetMax = Vector2.zero;
    }

    static Texture2D MakeGradientTex(int h, Color top, Color bottom)
    {
        var tex = new Texture2D(1, h, TextureFormat.ARGB32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < h; y++)
        {
            float t = (float)y / (h - 1);
            tex.SetPixel(0, y, Color.Lerp(bottom, top, t));
        }
        tex.Apply();
        return tex;
    }

    void BuildMenuNavBar(Transform parent)
    {
        float navBarHeight = UIDesignTokens.Component.NavBarHeight;

        var navBar = new GameObject("NavBar", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(Outline));
        navBar.transform.SetParent(parent, false);
        // ★ 去紫化: 深蓝基调 + 主题色顶部描边
        var navImg = navBar.GetComponent<Image>();
        navImg.color = ParasiteTowerColorScheme.NearBlack;
        navBar.GetComponent<CanvasGroup>().alpha = 1f;
        navBar.GetComponent<CanvasGroup>().interactable = true;

        // ★ v4.6: 用户要求底部别闪 — 去掉顶部 Outline 发光, 只用一条极细的暗绿分隔线
        var navOL = navBar.GetComponent<Outline>();
        navOL.enabled = false;  // 彻底关掉 Outline, 消除渲染抖动来源

        var navBarRT = navBar.GetComponent<RectTransform>();
        navBarRT.anchorMin = Vector2.zero;
        navBarRT.anchorMax = new Vector2(1, 0);
        navBarRT.offsetMin = Vector2.zero;
        navBarRT.offsetMax = new Vector2(0, navBarHeight);

        // ★ 只留一条极细的暗绿分隔线 (alpha 0.12, 几乎看不见但有层次)
        BuildImg(navBar.transform, "NavSep", new Color(0.10f, 0.78f, 0.62f, 0.12f),
            new Vector2(0.04f, 1), new Vector2(0.96f, 1), new Vector2(0.5f, 1),
            new Vector2(0, 1), Vector2.zero);

        // 导航栏水平布局 (不依赖 LayoutGroup, 纯锚点定位)
        var navHL = new GameObject("NavHL", typeof(RectTransform));
        navHL.transform.SetParent(navBar.transform, false);
        Stretch(navHL);

        // ★ v4.7: 修复"全解锁后图鉴/成就不见" — 之前数组写死 主塔+设置 (v4.5 临时保守方案),
        // 外围模块解锁后 NavBar 永远不显示它们. 现按解锁状态动态展开:
        // 主塔 / 图鉴 / 成就 / 商店 / 排行 / 设置
        var navNamesL = new List<string> { "主塔" };
        var navIconsL = new List<string> { "icon_center" };
        if (ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.Bestiary)) { navNamesL.Add("图鉴"); navIconsL.Add("icon_bestiary"); }
        if (ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.Achievements)) { navNamesL.Add("成就"); navIconsL.Add("icon_records"); }
        if (ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.Shop)) { navNamesL.Add("商店"); navIconsL.Add("icon_shop"); }
        if (ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.Leaderboard)) { navNamesL.Add("排行"); navIconsL.Add("icon_ranking"); }
        navNamesL.Add("设置"); navIconsL.Add("icon_settings");
        string[] navNames = navNamesL.ToArray();
        string[] navIconTex = navIconsL.ToArray();
        string[] navFallbackIcons = new string[navNames.Length];

        // ★ 放大图标 + 按钮高度
        float cellHNormal = navBarHeight * 0.88f;
        float cellHCenter = navBarHeight * 1.02f;
        float iconSize = cellHNormal * 0.80f;  // ★ 从 0.72 → 0.80, 更大更醒目
        float cellLabelFontNormal = 11f;

        int[] unlocked = new int[navNames.Length];
        int cellCount = 0;
        for (int ni = 0; ni < navNames.Length; ni++)
        {
            if (IsNavModuleUnlocked(navNames[ni])) unlocked[cellCount++] = ni;
        }
        if (cellCount == 0) return;

        for (int ci = 0; ci < cellCount; ci++)
        {
            int ni = unlocked[ci];
            string navName = navNames[ni];
            bool isCenter = navName == "主塔";
            float cellH = isCenter ? cellHCenter : cellHNormal;

            var navCell = new GameObject("Nav_" + navName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            navCell.transform.SetParent(navHL.transform, false);
            var navCellImg = navCell.GetComponent<Image>();

            if (isCenter)
            {
                // ★ v4.6: 关掉所有 Outline, 避免渲染抖动形成"绿色一栏"
                navCellImg.color = UIDesignTokens.Colors.BtnCenterBg;
                var navOLCenter = navCell.GetComponent<Outline>();
                navOLCenter.enabled = false;
            }
            else
            {
                // ★ v4.6: 普通按钮也关掉 Outline, 彻底消除闪烁来源
                navCellImg.color = new Color(ParasiteTowerColorScheme.NearBlack.r, ParasiteTowerColorScheme.NearBlack.g, ParasiteTowerColorScheme.NearBlack.b, 0.55f);
                var navOLNormal = navCell.GetComponent<Outline>();
                navOLNormal.enabled = false;
            }

            var crt = navCell.GetComponent<RectTransform>();
            float x0 = (float)ci / cellCount;
            float x1 = (float)(ci + 1) / cellCount;
            crt.anchorMin = new Vector2(x0, 0.5f);
            crt.anchorMax = new Vector2(x1, 0.5f);
            crt.pivot = new Vector2(0.5f, 0.5f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = new Vector2(0f, cellH);

            // ★ v4.6: 用户要求 NavBar 去掉中间竖线 — 2 tab 不需要细分隔线
            // (CellSep 已删除)

            float cellIconSize = iconSize;
            float cellLabelFont = isCenter ? cellLabelFontNormal + 1 : cellLabelFontNormal;

            string iconTexName = navIconTex[ni];
            var navTex = !string.IsNullOrEmpty(iconTexName) ? LoadTex("UI/" + iconTexName) : null;
            if (navTex != null)
            {
                var iconWrap = new GameObject("IconWrap", typeof(RectTransform));
                iconWrap.transform.SetParent(navCell.transform, false);
                var wrapRT = iconWrap.GetComponent<RectTransform>();
                wrapRT.anchorMin = new Vector2(0.5f, 0.62f);
                wrapRT.anchorMax = new Vector2(0.5f, 0.62f);
                wrapRT.pivot = new Vector2(0.5f, 0.5f);
                wrapRT.anchoredPosition = Vector2.zero;
                wrapRT.sizeDelta = new Vector2(cellIconSize, cellIconSize);
                BuildAspectIcon(iconWrap.transform, navTex, 0, 1);
            }
            else
            {
                string fallbackIcon = navFallbackIcons[ni];
                float fallbackSize = cellIconSize;
                // ★ 纹理缺失时用导航项名称首字兜底 ("设置"→设) — 原来兜底显示"攻"字, 莫名其妙 (用户反馈)
                var niIcon = TxtAnchored(crt,
                    !string.IsNullOrEmpty(fallbackIcon) ? fallbackIcon
                        : (navNames[ni].Length > 0 ? navNames[ni].Substring(0, 1) : "■"),
                    isCenter ? 28 : (int)(cellLabelFont + 8),
                    isCenter ? UIDesignTokens.Colors.TextBright : UIDesignTokens.Colors.TextBright,
                    new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), 0, 0);
                niIcon.fontStyle = FontStyle.Bold;
                var niIconRT = niIcon.GetComponent<RectTransform>();
                niIconRT.sizeDelta = new Vector2(fallbackSize, fallbackSize);
                var niIconOL = niIcon.GetComponent<Outline>();
                if (niIconOL != null)
                {
                    niIconOL.effectColor = isCenter
                        ? new Color(0f, 1f, 0.816f, 0.95f)
                        : new Color(0f, 0f, 0f, 0.7f);
                    niIconOL.effectDistance = isCenter
                        ? new Vector2(2f, 2f)
                        : new Vector2(1.5f, 1.5f);
                }
            }

            // ★ 标签: 从 TextPrimary(暗灰) → TextBright(亮白), 保证可读性
            var niName = TxtAnchored(crt, navName, (int)cellLabelFont,
                isCenter ? UIDesignTokens.Colors.Primary : UIDesignTokens.Colors.TextBright,
                new Vector2(0.5f, 0.18f), new Vector2(0.5f, 0.18f), 0, 0);
            niName.fontStyle = FontStyle.Bold;

            navCell.GetComponent<Button>().targetGraphic = navCellImg;
            var navBtnColors = navCell.GetComponent<Button>().colors;
            navBtnColors.normalColor = navCellImg.color;
            navBtnColors.highlightedColor = Color.Lerp(navCellImg.color, Color.white, 0.18f);
            navBtnColors.pressedColor = Color.Lerp(navCellImg.color, Color.black, 0.18f);
            navCell.GetComponent<Button>().colors = navBtnColors;

            var feedback = navCell.AddComponent<ButtonPressFeedback>();
            feedback.SetAccentColor(isCenter ? UIDesignTokens.Colors.Primary
                                             : new Color(0.10f, 0.78f, 0.62f, 0.55f));

            navCell.GetComponent<Button>().onClick.AddListener(() => OnNavButtonClick(navName));
        }
    }

    void BuildMenuTopBar(Transform parent)
    {
        // 使用设计令牌 - 统一管理顶部栏尺寸
        float topBarHeight = UIDesignTokens.Component.TopBarHeight;
        float topBarFont = UIDesignTokens.Component.TopBarFont;
        float topBarSmallFont = UIDesignTokens.Component.TopBarSmallFont;
        float avatarSize = UIDesignTokens.Component.AvatarSize;
        float avatarFontSize = UIDesignTokens.Component.AvatarFont;

        var topBar = new GameObject("TopBar", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        topBar.transform.SetParent(parent, false);
        var topBarImg = topBar.GetComponent<Image>();
        topBarImg.color = UIDesignTokens.Colors.TopBarBg;
        topBarImg.raycastTarget = false;
        topBar.GetComponent<CanvasGroup>().alpha = 1f;
        var topBarRT = topBar.GetComponent<RectTransform>();
        topBarRT.anchorMin = new Vector2(0, 1);
        topBarRT.anchorMax = new Vector2(1, 1);
        topBarRT.offsetMin = new Vector2(0, -topBarHeight);
        topBarRT.offsetMax = Vector2.zero;

        // 头像按钮 — 自定义子元素 (BuildAspectIcon 或 "?" Text), 不适合 BuildBtn
        var avatarBtn = new GameObject("AvatarBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        _avatarBtn = avatarBtn;
        avatarBtn.transform.SetParent(_root, false);
        var avRT = avatarBtn.GetComponent<RectTransform>();
        avRT.anchorMin = new Vector2(0, 1); avRT.anchorMax = new Vector2(0, 1);
        avRT.pivot = new Vector2(0, 1);
        avRT.anchoredPosition = new Vector2(UIDesignTokens.Space.M + 2, -(UIDesignTokens.Space.M + 1));
        avRT.sizeDelta = new Vector2(avatarSize, avatarSize);
        avatarBtn.GetComponent<Image>().color = ParasiteTowerColorScheme.GlowAccent;
        var avOL = avatarBtn.GetComponent<Outline>();
        avOL.effectColor = UIDesignTokens.Colors.PrimaryBorder;
        avOL.effectDistance = new Vector2(UIDesignTokens.Effect.OutlineNormal * 2, UIDesignTokens.Effect.OutlineNormal * 2);
        if (_avatarTex != null)
        {
            _menuAvatarImg = BuildAspectIcon(avatarBtn.transform, _avatarTex, (int)UIDesignTokens.Space.S);
        }
        else
        {
            var avIcon = TxtAnchored(avRT, "?", (int)avatarFontSize, Bright, Vector2.zero, Vector2.one, 0, 0);
            avIcon.alignment = TextAnchor.MiddleCenter;
        }
        avatarBtn.GetComponent<Button>().targetGraphic = avatarBtn.GetComponent<Image>();
        avatarBtn.GetComponent<Button>().onClick.AddListener(() => ShowProfilePanel());

        // 玩家名字
        _menuPlayerName = TxtAnchored(topBarRT, "寄生体", (int)topBarFont, UIDesignTokens.Colors.TextBright, new Vector2(0, 0.52f), new Vector2(0.55f, 1), 70, 0);
        _menuPlayerName.alignment = TextAnchor.MiddleLeft;
        _menuPlayerName.fontStyle = FontStyle.Bold;

        _menuPlayerLevel = TxtAnchored(topBarRT, "", (int)topBarSmallFont, UIDesignTokens.Colors.TextSecondary, new Vector2(0, 0.05f), new Vector2(0.55f, 0.50f), 70, 0);
        _menuPlayerLevel.alignment = TextAnchor.MiddleLeft;

        // EP resource
        var epLabel = TxtAnchored(topBarRT, "演化能级", (int)topBarSmallFont, UIDesignTokens.Colors.TextSecondary, new Vector2(0.58f, 0.55f), new Vector2(0.78f, 0.9f), 0, 0);
        epLabel.alignment = TextAnchor.MiddleRight;
        _menuEpTxt = TxtAnchored(topBarRT, "0", (int)topBarFont, UIDesignTokens.Colors.Primary, new Vector2(0.78f, 0.52f), new Vector2(0.98f, 0.95f), 4, 0);
        _menuEpTxt.alignment = TextAnchor.MiddleLeft;
        _menuEpTxt.fontStyle = FontStyle.Bold;

        // KO resource — ★ 碎片屏蔽期隐藏 (sys_fragments=1 恢复时显示); 用条件构建, 不留空 UI
        bool fragUiOn = CompleteGameSystem.FragmentsEnabled;
        var koLabel = TxtAnchored(topBarRT, "回收样本", (int)topBarSmallFont, UIDesignTokens.Colors.TextSecondary, new Vector2(0.58f, 0.1f), new Vector2(0.78f, 0.5f), 0, 0);
        koLabel.alignment = TextAnchor.MiddleRight;
        koLabel.gameObject.SetActive(fragUiOn);
        _menuFragTxt = TxtAnchored(topBarRT, "0", (int)topBarFont, UIDesignTokens.Colors.Secondary, new Vector2(0.78f, 0.08f), new Vector2(0.98f, 0.5f), 4, 0);
        _menuFragTxt.alignment = TextAnchor.MiddleLeft;
        _menuFragTxt.fontStyle = FontStyle.Bold;
        _menuFragTxt.gameObject.SetActive(fragUiOn);

        // 分隔线
        var topSepImg = BuildImg(parent, "TopSep", UIDesignTokens.Colors.PrimaryBorder,
            new Vector2(0.04f, 1), new Vector2(0.96f, 1), new Vector2(0.5f, 0.5f),
            new Vector2(0, 2), new Vector2(0, -topBarHeight + 3));
        topSepImg.raycastTarget = false;
    }

    void BuildProfilePanel()
    {
        // 深遮罩 alpha 0.88 — 彻底挡住主页
        _profileOvl = ModalPanel("ProfileOvl", ParasiteTowerColorScheme.NearBlack);
        _profileOvl.SetActive(false);

        // 滚动容器 — 放大到 90%x92%
        var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.transform.SetParent(_profileOvl.transform, false);
        var scrollRT = scrollGo.GetComponent<RectTransform>();
        scrollRT.anchorMin = new Vector2(0.05f, 0.04f);
        scrollRT.anchorMax = new Vector2(0.95f, 0.96f);
        scrollRT.offsetMin = Vector2.zero; scrollRT.offsetMax = Vector2.zero;
        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 28f;

        var vpGo = new GameObject("VP", typeof(RectTransform), typeof(Image), typeof(Mask));
        vpGo.transform.SetParent(scrollGo.transform, false);
        Stretch(vpGo);
        vpGo.GetComponent<Image>().color = new Color(1, 1, 1, 0.003f);
        vpGo.GetComponent<Mask>().showMaskGraphic = false;
        scroll.viewport = vpGo.GetComponent<RectTransform>();

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(vpGo.transform, false);
        var contentRT = contentGo.GetComponent<RectTransform>();
        contentRT.anchorMin = new Vector2(0, 1);
        contentRT.anchorMax = new Vector2(1, 1);
        contentRT.pivot = new Vector2(0.5f, 1);
        contentRT.sizeDelta = new Vector2(0, 0);
        var vl = contentGo.GetComponent<VerticalLayoutGroup>();
        vl.padding = new RectOffset(20, 20, 16, 20);
        vl.spacing = 6;
        vl.childAlignment = TextAnchor.UpperCenter;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        var csf = contentGo.GetComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = contentRT;

        Spacer(vl, 8);

        // 标题
        var headerTxt = Txt(vl, "个 人 信 息", 20, Cyan, 28).GetComponent<Text>();
        headerTxt.alignment = TextAnchor.MiddleCenter;
        headerTxt.fontStyle = FontStyle.Bold;

        Spacer(vl, 6);
        var sep1 = new GameObject("Sep", typeof(RectTransform), typeof(Image));
        sep1.transform.SetParent(contentGo.transform, false);
        sep1.AddComponent<LayoutElement>().preferredHeight = 1;
        sep1.GetComponent<Image>().color = new Color(0f, 1f, 0.816f, 0.15f);

        Spacer(vl, 10);

        // ═══ 头像 + 昵称 + 修改按钮 ═══
        var avatarRow = new GameObject("AvatarRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        avatarRow.transform.SetParent(contentGo.transform, false);
        avatarRow.AddComponent<LayoutElement>().preferredHeight = 70;
        var arHL = avatarRow.GetComponent<HorizontalLayoutGroup>();
        arHL.spacing = 14; arHL.childAlignment = TextAnchor.MiddleCenter;
        arHL.childForceExpandWidth = false; arHL.childForceExpandHeight = false;

        // 头像框 — 显示当前选中的职业图标（动态切换）
        var avBig = new GameObject("AvatarBig", typeof(RectTransform), typeof(Image), typeof(Outline));
        avBig.transform.SetParent(avatarRow.transform, false);
        var avLE = avBig.AddComponent<LayoutElement>();
        avLE.preferredWidth = 62; avLE.preferredHeight = 62;
        var avBigImg = avBig.GetComponent<Image>();
        avBigImg.color = DarkItemBg;
        avBig.GetComponent<Outline>().effectColor = new Color(0f, 1f, 0.816f, 0.5f);
        avBig.GetComponent<Outline>().effectDistance = new Vector2(2, 2);
        _profAvatarBig = avBigImg;  // ★ 存字段, 点击直接刷新, 不重建面板

        // 根据 pt_selected_avatar_class 加载头像，默认泰坦
        string selectedAvatarId = PlayerPrefs.GetString("pt_selected_avatar_class", "titan");
        ClassCardInfo selectedClassInfo = ClassCards[0];
        for (int i = 0; i < ClassCards.Length; i++)
        {
            if (ClassCards[i].id == selectedAvatarId) { selectedClassInfo = ClassCards[i]; break; }
        }
        // 大头像 — PlaceClassIcon (Sprite + Image, padding=12)
        PlaceClassIcon(avBig.transform, selectedClassInfo.iconPath, selectedClassInfo.name[0].ToString(), true, 12);

        // 昵称列
        var nickCol = new GameObject("NickCol", typeof(RectTransform), typeof(VerticalLayoutGroup));
        nickCol.transform.SetParent(avatarRow.transform, false);
        var ncLE = nickCol.AddComponent<LayoutElement>();
        ncLE.flexibleWidth = 1; ncLE.preferredHeight = 70;
        var ncVL = nickCol.GetComponent<VerticalLayoutGroup>();
        ncVL.spacing = 4; ncVL.childAlignment = TextAnchor.MiddleLeft;
        ncVL.childForceExpandWidth = true; ncVL.childForceExpandHeight = false;

        _profNick = Txt(ncVL, "", 17, Bright, 24).GetComponent<Text>();
        _profNick.fontStyle = FontStyle.Bold;
        _profNick.alignment = TextAnchor.MiddleLeft;

        _profId = Txt(ncVL, "", 11, Dim, 16).GetComponent<Text>();
        _profId.alignment = TextAnchor.MiddleLeft;

        // 修改昵称按钮
        var editNickBtn = new GameObject("EditNickBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        editNickBtn.transform.SetParent(nickCol.transform, false);
        var enLE = editNickBtn.AddComponent<LayoutElement>();
        enLE.preferredWidth = 80; enLE.preferredHeight = 26;
        var enImg = editNickBtn.GetComponent<Image>();
        enImg.color = CardBg;
        var enOl = editNickBtn.GetComponent<Outline>();
        enOl.effectColor = new Color(0f, 1f, 0.816f, 0.3f);
        enOl.effectDistance = new Vector2(1, 1);
        var enTxtGo = new GameObject("T", typeof(RectTransform), typeof(Text));
        enTxtGo.transform.SetParent(editNickBtn.transform, false);
        Stretch(enTxtGo);
        var enTxt = enTxtGo.GetComponent<Text>();
        enTxt.font = F(); enTxt.fontSize = 11; enTxt.color = Cyan;
        enTxt.text = "修改昵称"; enTxt.alignment = TextAnchor.MiddleCenter;
        var enBtn = editNickBtn.GetComponent<Button>();
        enBtn.targetGraphic = enImg;
        enBtn.onClick.AddListener(ShowEditNicknameDialog);

        Spacer(vl, 14);

        // ═══ 统计数据：最高楼层 ═══
        SectionDivider(vl, "闯关记录", Bright);
        Spacer(vl, 6);

        _profFloor = Txt(vl, "", 14, Bright, 22).GetComponent<Text>();
        _profFloor.fontStyle = FontStyle.Bold;
        _profFloor.alignment = TextAnchor.MiddleLeft;

        _profGames = Txt(vl, "", 12, Dim, 20).GetComponent<Text>();
        _profGames.alignment = TextAnchor.MiddleLeft;

        _profKills = Txt(vl, "", 12, Dim, 20).GetComponent<Text>();
        _profKills.alignment = TextAnchor.MiddleLeft;

        _profPossess = Txt(vl, "", 12, Dim, 20).GetComponent<Text>();
        _profPossess.alignment = TextAnchor.MiddleLeft;

        // ★ 补充: 死亡次数 / 历史最高污染 (MetaProgress 已有真实累计数据源, 之前未展示)
        _profDeaths = Txt(vl, "", 12, Dim, 20).GetComponent<Text>();
        _profDeaths.alignment = TextAnchor.MiddleLeft;
        _profPoll = Txt(vl, "", 12, Dim, 20).GetComponent<Text>();
        _profPoll.alignment = TextAnchor.MiddleLeft;

        Spacer(vl, 14);

        // ═══ 选择头像 ═══
        SectionDivider(vl, "选择头像", Bright);
        Spacer(vl, 8);

        string currentAvatarId = PlayerPrefs.GetString("pt_selected_avatar_class", "titan");

        // 5 个圆形头像 — ★ 全显式尺寸实现: 每个 RectTransform 直接 sizeDelta 固定,
        // 完全不依赖 LayoutGroup 控制链 (真机上布局链未稳定时 BuildAspectIcon 回退 100px 导致溢出遮挡)
        const float AV = 64f;                     // 头像本座 (用户反馈 50 太小 → 64)
        const float ICON = 56f;                   // 图标显示区
        const float SLOT_W = 74f;                 // 槽宽 (头像 64 + 余量)
        const float SLOT_H = 86f;                 // 槽高 (头像 64 + 3 + 名字 14)
        var avRow = new GameObject("AvatarRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        avRow.transform.SetParent(contentGo.transform, false);
        var avRowLE = avRow.AddComponent<LayoutElement>();
        avRowLE.preferredHeight = SLOT_H;
        avRowLE.flexibleWidth = 1;                // 拉满行宽, 槽从中间排开
        var avHlg = avRow.GetComponent<HorizontalLayoutGroup>();
        avHlg.childControlWidth = false; avHlg.childControlHeight = false;   // ★ 不控制: 槽自带显式尺寸
        avHlg.childForceExpandWidth = false; avHlg.childForceExpandHeight = false;
        avHlg.childAlignment = TextAnchor.MiddleCenter;
        avHlg.spacing = 8f;

        foreach (var cInfo in ClassCards)
        {
            bool unlocked = IsClassUnlocked(cInfo);
            bool isCurrent = unlocked && cInfo.id == currentAvatarId;

            // 竖排槽 (头像 + 职业名) — 显式尺寸, 布局链失效也不变形
            var slot = new GameObject("Avatar_" + cInfo.id, typeof(RectTransform));
            slot.transform.SetParent(avRow.transform, false);
            var slotRT = slot.GetComponent<RectTransform>();
            slotRT.sizeDelta = new Vector2(SLOT_W, SLOT_H);
            var slotLE = slot.AddComponent<LayoutElement>();
            slotLE.preferredWidth = SLOT_W; slotLE.preferredHeight = SLOT_H; slotLE.minWidth = SLOT_W; slotLE.minHeight = SLOT_H;
            var slotV = slot.AddComponent<VerticalLayoutGroup>();
            slotV.childControlWidth = false; slotV.childControlHeight = false;
            slotV.childForceExpandWidth = false; slotV.childForceExpandHeight = false;
            slotV.childAlignment = TextAnchor.UpperCenter;
            slotV.spacing = 3f;

            // 头像本座 — 圆角底座, 显式 50×50
            var card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            card.transform.SetParent(slot.transform, false);
            var cardRT = card.GetComponent<RectTransform>();
            cardRT.sizeDelta = new Vector2(AV, AV);
            var cardLE = card.AddComponent<LayoutElement>();
            cardLE.preferredWidth = AV; cardLE.preferredHeight = AV; cardLE.minWidth = AV; cardLE.minHeight = AV;
            var cardImg = card.GetComponent<Image>();
            cardImg.sprite = RoundedSprite;
            cardImg.type = Image.Type.Sliced;

            if (isCurrent)
            {
                // ★ 选中态: 提亮底座 + 发光描边
                cardImg.color = ParasiteTowerColorScheme.SlateMid;
                var ol = card.GetComponent<Outline>();
                ol.effectColor = ParasiteTowerColorScheme.GlowBorder;
                ol.effectDistance = new Vector2(2, 2);
            }
            else
            {
                cardImg.color = unlocked ? CardBg : ParasiteTowerColorScheme.NearBlack;
                var ol = card.GetComponent<Outline>();
                ol.effectColor = new Color(0, 0, 0, 0);
                ol.effectDistance = Vector2.zero;
            }

            // 图标 — 内联显式 42×42 居中 (不走 BuildAspectIcon 布局回退链)
            var tex = LoadTex(cInfo.iconPath);
            if (tex != null)
            {
                var icoGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                icoGo.transform.SetParent(card.transform, false);
                var ri = icoGo.GetComponent<RawImage>();
                ri.texture = tex;
                ri.raycastTarget = false;
                if (!unlocked) ri.color = new Color(0.72f, 0.66f, 0.78f, 0.75f);   // 未解锁灰化 (减轻: 头像内容隐约可见, 不至于漆黑一片)
                var irt = icoGo.GetComponent<RectTransform>();
                irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f);
                irt.sizeDelta = new Vector2(ICON, ICON);
                irt.anchoredPosition = Vector2.zero;
            }
            else
            {
                // 首字母兜底
                var fbGo = new GameObject("Fallback", typeof(RectTransform), typeof(Text));
                fbGo.transform.SetParent(card.transform, false);
                var fb = fbGo.GetComponent<Text>();
                fb.font = F();
                fb.text = cInfo.name[0].ToString();
                fb.fontSize = 22;
                fb.alignment = TextAnchor.MiddleCenter;
                fb.color = unlocked ? Cyan : Dim;
                var fbRT = fbGo.GetComponent<RectTransform>();
                fbRT.anchorMin = fbRT.anchorMax = fbRT.pivot = new Vector2(0.5f, 0.5f);
                fbRT.sizeDelta = new Vector2(AV, AV);
                fbRT.anchoredPosition = Vector2.zero;
            }

            // ★ 未解锁: 程序绘制小巧挂锁居中 — 纯几何不依赖字体.
            //   去掉大垫底+粗金环 (上一版喧宾夺主把头像全遮住), 只留细描边小锁
            if (!unlocked)
            {
                Color lockGold = new Color(0.95f, 0.78f, 0.35f, 0.9f);
                // 微暗垫 — 仅衬托锁形, 头像大面积透出
                var lockBadge = new GameObject("LockBadge", typeof(RectTransform), typeof(Image));
                lockBadge.transform.SetParent(card.transform, false);
                var lbImg = lockBadge.GetComponent<Image>();
                lbImg.sprite = RoundedSprite;
                lbImg.type = Image.Type.Sliced;
                lbImg.color = new Color(0.03f, 0.03f, 0.06f, 0.45f);
                lbImg.raycastTarget = false;
                var lbRT = lockBadge.GetComponent<RectTransform>();
                lbRT.anchorMin = lbRT.anchorMax = lbRT.pivot = new Vector2(0.5f, 0.5f);
                lbRT.sizeDelta = new Vector2(22, 22);
                lbRT.anchoredPosition = Vector2.zero;

                // 锁梁 — 圆环 (下半被锁体遮住 → 挂锁形)
                var shackleGo = new GameObject("Shackle", typeof(RectTransform), typeof(Image));
                shackleGo.transform.SetParent(lockBadge.transform, false);
                var shImg = shackleGo.GetComponent<Image>();
                shImg.sprite = RingSprite;
                shImg.color = lockGold;
                shImg.raycastTarget = false;
                var shRT = shackleGo.GetComponent<RectTransform>();
                shRT.anchorMin = shRT.anchorMax = shRT.pivot = new Vector2(0.5f, 0.5f);
                shRT.sizeDelta = new Vector2(11, 11);
                shRT.anchoredPosition = new Vector2(0f, 3f);
                // 锁体 — 金色圆角方块
                var bodyGo = new GameObject("LockBody", typeof(RectTransform), typeof(Image));
                bodyGo.transform.SetParent(lockBadge.transform, false);
                var bdImg = bodyGo.GetComponent<Image>();
                bdImg.sprite = RoundedSprite;
                bdImg.type = Image.Type.Sliced;
                bdImg.color = lockGold;
                bdImg.raycastTarget = false;
                var bdRT = bodyGo.GetComponent<RectTransform>();
                bdRT.anchorMin = bdRT.anchorMax = bdRT.pivot = new Vector2(0.5f, 0.5f);
                bdRT.sizeDelta = new Vector2(13, 10);
                bdRT.anchoredPosition = new Vector2(0f, -2.5f);
            }

            // ★ 职业名 — 选中金色高亮, 未解锁暗色
            var nameGo = new GameObject("Name", typeof(RectTransform), typeof(Text));
            nameGo.transform.SetParent(slot.transform, false);
            var nameT = nameGo.GetComponent<Text>();
            nameT.font = F();
            nameT.text = cInfo.name;
            nameT.fontSize = 10;
            nameT.alignment = TextAnchor.MiddleCenter;
            nameT.raycastTarget = false;
            nameT.color = isCurrent ? Gold : (unlocked ? Cyan : Dim);
            var nameRT = nameGo.GetComponent<RectTransform>();
            nameRT.sizeDelta = new Vector2(SLOT_W, 14);
            var nameLE = nameGo.AddComponent<LayoutElement>();
            nameLE.preferredHeight = 14; nameLE.preferredWidth = SLOT_W;

            var cardBtn = card.GetComponent<Button>();
            cardBtn.targetGraphic = cardImg;
            card.gameObject.AddComponent<ButtonPressFeedback>();   // ★ 按压缩放反馈
            if (unlocked)
            {
                string classId = cInfo.id;  // 闭包捕获
                cardBtn.onClick.AddListener(() => {
                    PlayerPrefs.SetString("pt_selected_avatar_class", classId);
                    PlayerPrefs.Save();
                    // ★ 1. 立即刷新 ProfilePanel 内部大头像
                    if (_profAvatarBig != null)
                    {
                        var tex1 = LoadTex(cInfo.iconPath);
                        if (tex1 != null) _profAvatarBig.sprite = Sprite.Create(tex1, new Rect(0, 0, tex1.width, tex1.height), new Vector2(0.5f, 0.5f));
                    }
                    // ★ 2. 立即刷新主菜单 TopBar 头像
                    if (_menuAvatarImg != null)
                    {
                        var tex2 = LoadTex(cInfo.iconPath);
                        if (tex2 != null) _menuAvatarImg.texture = tex2;
                    }
                    // ★ 3. 重建 ProfilePanel 刷新选中态
                    Destroy(_profileOvl); _profileOvl = null;
                    ShowProfilePanel();
                    ShowFlashBanner($"头像已更换为 {cInfo.name}", ParasiteTowerColorScheme.HealthGreen, 1.5f);
                    if (_flashBanner != null) _flashBanner.transform.SetAsLastSibling();
                    AudioManager.Instance?.PlaySFX("click");
                });
            }
            else
            {
                cardBtn.enabled = false;  // 未解锁不可点
            }
        }

        Spacer(vl, 20);

        // ═══ 危险操作 — 注销账号 (从设置页迁入) ═══
        var logoutBtn = BtnGo(contentGo.transform, "注销账号", 12, LightRed, 36);
        logoutBtn.GetComponent<Button>().onClick.AddListener(() => {
            ShowConfirmDialog(
                "确认注销账号？",
                "注销后将清除本机所有存档、渐进解锁和 meta 数据。\n重新登录将从零开始。此操作不可撤销！",
                () => {
                    // ★ 静默注销 — 不弹任何提示, 直接回登录页
                    HideAllFlashBanners();
                    GuestAuthManager.Instance?.Logout();
                    Destroy(_profileOvl); _profileOvl = null;
                    if (_confirmOvl != null) { Destroy(_confirmOvl); _confirmOvl = null; }
                    if (_setOvl != null) { Destroy(_setOvl); _setOvl = null; }
                    // ★ 必须调 CompleteGameSystem.ReturnToMenu() — 它同时改 CompleteGameSystem.CurrentScreen
                    CompleteGameSystem.Instance?.ReturnToMenu();
                    // ★ Logout 内部解锁横幅兜底清理
                    HideAllFlashBanners();
                    AudioManager.Instance?.PlaySFX("click");
                },
                null
            );
        });

        // ═══ 关闭按钮 ═══
        var closeBtn = PrimaryBtn(contentGo.transform, "关 闭", 14, 44);
        closeBtn.GetComponent<LayoutElement>().preferredHeight = 44;
        closeBtn.GetComponent<Button>().onClick.AddListener(() => _profileOvl.SetActive(false));

        Spacer(vl, 12);
    }

    /// <summary>修改昵称弹窗 — 简单的 InputField 对话框</summary>
    void ShowEditNicknameDialog()
    {
        if (_editNickOvl != null) Destroy(_editNickOvl);

        var panel = ModalPanel("EditNickOvl", OvlBgDense);
        _editNickOvl = panel;
        var root = panel.GetComponent<RectTransform>();

        // 标题
        var titleTxtGo = Txt(root, "修 改 昵 称", 18, Cyan, 28);
        var titleRT = titleTxtGo.GetComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.1f, 0.78f); titleRT.anchorMax = new Vector2(0.9f, 0.88f);
        titleRT.pivot = new Vector2(0.5f, 0.5f);
        titleRT.anchoredPosition = Vector2.zero;
        var titleTxt = titleTxtGo.GetComponent<Text>();
        titleTxt.alignment = TextAnchor.MiddleCenter;
        titleTxt.fontStyle = FontStyle.Bold;

        // InputField
        var inputGo = new GameObject("NickInput", typeof(RectTransform), typeof(Image), typeof(InputField));
        inputGo.transform.SetParent(root, false);
        var inputRT = inputGo.GetComponent<RectTransform>();
        inputRT.anchorMin = new Vector2(0.15f, 0.58f); inputRT.anchorMax = new Vector2(0.85f, 0.70f);
        inputRT.pivot = new Vector2(0.5f, 0.5f);
        inputRT.anchoredPosition = Vector2.zero;
        var inputImg = inputGo.GetComponent<Image>();
        inputImg.color = DarkItemBg;
        var input = inputGo.GetComponent<InputField>();
        input.text = GuestAuthManager.Instance?.Profile?.nickname ?? "";
        input.characterLimit = GuestAuthManager.MAX_NICKNAME_BYTES;

        var inputTxtGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
        inputTxtGo.transform.SetParent(inputGo.transform, false);
        Stretch(inputTxtGo);
        var inputTxt = inputTxtGo.GetComponent<Text>();
        inputTxt.font = F(); inputTxt.fontSize = 15; inputTxt.color = Bright;
        inputTxt.alignment = TextAnchor.MiddleCenter;
        input.textComponent = inputTxt;

        var placeholderGo = new GameObject("Placeholder", typeof(RectTransform), typeof(Text));
        placeholderGo.transform.SetParent(inputGo.transform, false);
        Stretch(placeholderGo);
        var placeholderTxt = placeholderGo.GetComponent<Text>();
        placeholderTxt.font = F(); placeholderTxt.fontSize = 14;
        placeholderTxt.color = new Color(0.5f, 0.5f, 0.6f);
        placeholderTxt.text = "请输入新昵称（最多8字）";
        placeholderTxt.alignment = TextAnchor.MiddleCenter;
        input.placeholder = placeholderTxt;

        // 提示文字
        var hintTxtGo = Txt(root, $"昵称最多 {GuestAuthManager.MAX_NICKNAME_BYTES} 字节（中文算3字节/字）", 10, Dim, 16);
        var hintRT = hintTxtGo.GetComponent<RectTransform>();
        hintRT.anchorMin = new Vector2(0.1f, 0.48f); hintRT.anchorMax = new Vector2(0.9f, 0.56f);
        hintRT.pivot = new Vector2(0.5f, 0.5f);
        hintRT.anchoredPosition = Vector2.zero;

        // 确认按钮
        var confirmGo = new GameObject("ConfirmBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        confirmGo.transform.SetParent(root, false);
        var confirmRT = confirmGo.GetComponent<RectTransform>();
        confirmRT.anchorMin = new Vector2(0.52f, 0.22f); confirmRT.anchorMax = new Vector2(0.92f, 0.34f);
        confirmRT.pivot = new Vector2(0.5f, 0.5f);
        confirmRT.anchoredPosition = Vector2.zero;
        var confirmImg = confirmGo.GetComponent<Image>();
        confirmImg.color = new Color(0.08f, 0.55f, 0.45f, 0.9f);
        var confirmOl = confirmGo.GetComponent<Outline>();
        confirmOl.effectColor = Cyan;
        confirmOl.effectDistance = new Vector2(1, 1);
        var confirmTxtGo = Txt(confirmGo.transform, "确认修改", 15, Bright, 24);
        confirmTxtGo.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
        var confirmBtn = confirmGo.GetComponent<Button>();
        confirmBtn.targetGraphic = confirmImg;
        confirmBtn.onClick.AddListener(() => {
            var newNick = input.text?.Trim();
            if (!string.IsNullOrEmpty(newNick))
            {
                GuestAuthManager.Instance?.UpdateNickname(newNick);
                ShowFlashBanner("昵称修改成功", Cyan, 1.5f);
            }
            Destroy(panel); _editNickOvl = null;
            ShowProfilePanel();  // 刷新
        });

        // 取消按钮
        var cancelGo = new GameObject("CancelBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        cancelGo.transform.SetParent(root, false);
        var cancelRT = cancelGo.GetComponent<RectTransform>();
        cancelRT.anchorMin = new Vector2(0.08f, 0.22f); cancelRT.anchorMax = new Vector2(0.48f, 0.34f);
        cancelRT.pivot = new Vector2(0.5f, 0.5f);
        cancelRT.anchoredPosition = Vector2.zero;
        var cancelImg = cancelGo.GetComponent<Image>();
        cancelImg.color = DarkItemBg;
        var cancelOl = cancelGo.GetComponent<Outline>();
        cancelOl.effectColor = Dim;
        cancelOl.effectDistance = new Vector2(1, 1);
        var cancelTxtGo = Txt(cancelGo.transform, "取消", 15, Bright, 24);
        cancelTxtGo.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
        var cancelBtn = cancelGo.GetComponent<Button>();
        cancelBtn.targetGraphic = cancelImg;
        cancelBtn.onClick.AddListener(() => { Destroy(panel); _editNickOvl = null; });

        OpenOverlayAnimated(panel);
    }

    void BuildMenuLastRunCard(Transform parent)
    {
        // ★ v4.6: 卡片 380×140 → 280×160 (宽度收窄, 高度增加)
        var (card, cardImg, _, _) = EnhancedCardGo(parent,
            baseColor: ParasiteTowerColorScheme.NearBlack,
            accent: ParasiteTowerColorScheme.HealthGreen,
            height: 160f,
            width: 280f,
            cardName: "LastRunCard");
        cardImg.raycastTarget = true;
        // ★ 关键: 必须记录引用, 否则 SyncMainMenu 无法在无存档时隐藏这张卡
        _menuLastRunCard = card;

        var innerVL = new GameObject("Inner", typeof(RectTransform), typeof(VerticalLayoutGroup));
        innerVL.transform.SetParent(card.transform, false);
        Stretch(innerVL);
        var ivl = innerVL.GetComponent<VerticalLayoutGroup>();
        ivl.padding = new RectOffset(18, 18, 10, 10);
        ivl.spacing = 3;
        ivl.childAlignment = TextAnchor.UpperLeft;
        ivl.childForceExpandWidth = true;
        ivl.childForceExpandHeight = false;

        // ★ v4.5: Status 标签 — 进行中 (小 tag 样式)
        var statusRow = new GameObject("StatusRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        statusRow.transform.SetParent(innerVL.transform, false);
        statusRow.AddComponent<LayoutElement>().preferredHeight = 18;
        var sHL = statusRow.GetComponent<HorizontalLayoutGroup>();
        sHL.spacing = 8; sHL.childAlignment = TextAnchor.MiddleLeft;
        sHL.childForceExpandWidth = false; sHL.childForceExpandHeight = false;

        var statusTag = new GameObject("Tag", typeof(RectTransform), typeof(Image));
        statusTag.transform.SetParent(statusRow.transform, false);
        statusTag.AddComponent<LayoutElement>().preferredWidth = 44;
        statusTag.GetComponent<Image>().color = new Color(ParasiteTowerColorScheme.HealthGreen.r,
            ParasiteTowerColorScheme.HealthGreen.g, ParasiteTowerColorScheme.HealthGreen.b, 0.22f);
        var statusTagOL = statusTag.AddComponent<Outline>();
        statusTagOL.effectColor = ParasiteTowerColorScheme.HealthGreen;
        statusTagOL.effectDistance = new Vector2(1, 1);
        var statusTagTxt = TxtGo(statusTag.transform, "进行中", 8,
            ParasiteTowerColorScheme.HealthGreen);
        statusTagTxt.alignment = TextAnchor.MiddleCenter;
        Stretch(statusTagTxt.gameObject);

        // ★ v4.5: 构筑名 — 暗影泰坦 (主标题 加粗)
        _menuLastRunHost = TxtGo(statusRow.transform, "暗影泰坦", 15, Bright);
        _menuLastRunHost.fontStyle = FontStyle.Bold;
        _menuLastRunHost.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

        // ★ v4.5: 进度 — 第1轮 · F1层
        _menuRunStatus = TxtGo(innerVL.transform, "第1轮 · F1层", 11,
            ParasiteTowerColorScheme.LightGray);
        _menuRunStatus.gameObject.AddComponent<LayoutElement>().preferredHeight = 16;

        // ★ v4.5: 污染度 + 进度条
        var pollRow = new GameObject("PollRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        pollRow.transform.SetParent(innerVL.transform, false);
        pollRow.AddComponent<LayoutElement>().preferredHeight = 14;
        var prHL = pollRow.GetComponent<HorizontalLayoutGroup>();
        prHL.spacing = 6; prHL.childAlignment = TextAnchor.MiddleLeft;
        prHL.childForceExpandWidth = false; prHL.childForceExpandHeight = false;

        var pollLbl = TxtGo(pollRow.transform, "污染度", 9, ParasiteTowerColorScheme.MidGray);
        pollLbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 34;

        _menuLastRunPoll = TxtGo(pollRow.transform, "0%", 10,
            ParasiteTowerColorScheme.HealthGreen);
        _menuLastRunPoll.fontStyle = FontStyle.Bold;
        _menuLastRunPoll.gameObject.AddComponent<LayoutElement>().preferredWidth = 28;

        // Poll bar background (加深 + 边框描边)
        var barBg = new GameObject("BarBg", typeof(RectTransform), typeof(Image), typeof(LayoutElement), typeof(Outline));
        barBg.transform.SetParent(pollRow.transform, false);
        // ★ v4: barBg 用 NearBlack, outline alpha 0.12→0.28 更明显
        barBg.GetComponent<Image>().color = ParasiteTowerColorScheme.NearBlack;
        barBg.GetComponent<LayoutElement>().flexibleWidth = 1;
        // ★ v4.6: 用户要求污染条加粗到 12px, 带底槽感
        barBg.GetComponent<LayoutElement>().preferredHeight = 12;
        var barBgOl = barBg.GetComponent<Outline>();
        barBgOl.effectColor = new Color(ParasiteTowerColorScheme.HealthGreen.r, ParasiteTowerColorScheme.HealthGreen.g, ParasiteTowerColorScheme.HealthGreen.b, 0.28f);
        barBgOl.effectDistance = new Vector2(1, 1);

        // 填充条 + 发光效果
        var barFill = new GameObject("BarFill", typeof(RectTransform), typeof(Image), typeof(Outline));
        barFill.transform.SetParent(barBg.transform, false);
        _menuPollBar = barFill.GetComponent<Image>();
        _menuPollBar.color = ParasiteTowerColorScheme.HealthGreen;
        var bfRT = barFill.GetComponent<RectTransform>();
        bfRT.anchorMin = Vector2.zero;
        bfRT.anchorMax = new Vector2(0.09f, 1);
        bfRT.offsetMin = Vector2.zero; bfRT.offsetMax = Vector2.zero;
        // ★ v4: 填充条发光 alpha 0.5→0.65 更明显
        var fillGlow = barFill.GetComponent<Outline>();
        fillGlow.effectColor = new Color(ParasiteTowerColorScheme.HealthGreen.r, ParasiteTowerColorScheme.HealthGreen.g, ParasiteTowerColorScheme.HealthGreen.b, 0.65f);
        fillGlow.effectDistance = new Vector2(1, 1);

        // ★ v4.5: 保存时间行 — 对齐用户方案
        var saveTimeRow = new GameObject("SaveTime", typeof(RectTransform), typeof(Text));
        saveTimeRow.transform.SetParent(innerVL.transform, false);
        var stRT = saveTimeRow.GetComponent<RectTransform>();
        stRT.anchorMin = new Vector2(0, 0); stRT.anchorMax = new Vector2(1, 0);
        stRT.pivot = new Vector2(0.5f, 0.5f);
        stRT.sizeDelta = new Vector2(0, 14);
        var stTxt = saveTimeRow.GetComponent<Text>();
        stTxt.font = F(); stTxt.fontSize = 9;
        stTxt.color = ParasiteTowerColorScheme.MidGray;
        stTxt.alignment = TextAnchor.MiddleRight;
        stTxt.text = "最近保存 —";
        _menuSaveTimeTxt = stTxt;

        // LastRunCard 点击反馈 + 悬停发光
        var btn = card.AddComponent<Button>();
        btn.targetGraphic = cardImg;
        btn.transition = Selectable.Transition.ColorTint;
        var btnCols = btn.colors;
        btnCols.normalColor = Color.white;
        btnCols.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f); // 略亮
        btnCols.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
        btn.colors = btnCols;
        card.AddComponent<ButtonPressFeedback>();
        btn.onClick.AddListener(() => {
            if (SaveSystem.Instance != null && SaveSystem.Instance.GetSaveInfo(0) != null)
                GameManager.Instance?.LoadGame(0);
        });
    }

    GameObject BuildMenuMainButton(Transform parent, string label, int fontSize, Color textColor,
        Color bgColor, Color hoverColor, bool filled)
    {
        var btnGo = new GameObject("MainBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(parent, false);
        // ★ v4.6: 两个按钮完全对齐 — 宽度统一 300, 高度统一 46
        var btnLE = btnGo.AddComponent<LayoutElement>();
        btnLE.preferredWidth = 300;
        btnLE.preferredHeight = 46;
        btnLE.minWidth = 280;
        btnLE.flexibleWidth = 0;
        btnLE.flexibleHeight = 0;

        var btnImg = btnGo.GetComponent<Image>();
        btnImg.color = bgColor;
        btnImg.raycastTarget = true;

        // 文字层（先创建，EnhanceButton 会处理 Outline）
        var txtGo = new GameObject("T", typeof(RectTransform), typeof(Text), typeof(Outline));
        txtGo.transform.SetParent(btnGo.transform, false);
        Stretch(txtGo);
        var txt = txtGo.GetComponent<Text>();
        txt.font = F();
        txt.fontSize = fontSize;
        txt.color = textColor;
        txt.fontStyle = FontStyle.Bold;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.text = label;
        txt.raycastTarget = false;
        var textOl = txtGo.GetComponent<Outline>();
        textOl.effectColor = new Color(0, 0, 0, 0.45f);
        textOl.effectDistance = new Vector2(1, 1);

        // 按钮视觉增强：渐变底 + 顶部高光 + 双层描边 + 立体阴影
        EnhanceButton(btnGo, textColor, bgColor);

        var btn = btnGo.GetComponent<Button>();
        btn.targetGraphic = btnImg;
        var colors = btn.colors;
        colors.normalColor = bgColor;
        colors.highlightedColor = hoverColor;
        colors.pressedColor = Color.Lerp(bgColor, Color.black, 0.2f);
        colors.disabledColor = new Color(bgColor.r * 0.55f, bgColor.g * 0.55f, bgColor.b * 0.55f, 0.65f);
        btn.colors = colors;
        btnGo.AddComponent<ButtonPressFeedback>();

        return btnGo;
    }

    void BuildMenuNavRow(Transform parent, string[] names, string[] icons, Color[] colors)
    {
        var row = new GameObject("NavRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        row.transform.SetParent(parent, false);
        row.AddComponent<LayoutElement>().preferredHeight = 72;
        var hl = row.GetComponent<HorizontalLayoutGroup>();
        hl.spacing = 8;
        hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childForceExpandWidth = true;
        hl.childForceExpandHeight = true;

        for (int i = 0; i < names.Length; i++)
        {
            string name = names[i];
            bool isShop = name == "残响商店";
            Color col = colors[i];

            var cell = new GameObject("Nav_" + name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            cell.transform.SetParent(row.transform, false);

            var cellImg = cell.GetComponent<Image>();
            cellImg.color = isShop ? new Color(0.10f, 0.07f, 0.16f) : new Color(0.08f, 0.06f, 0.12f);

            var ol = cell.GetComponent<Outline>();
            ol.effectColor = isShop ? new Color(Gold.r, Gold.g, Gold.b, 0.4f) : new Color(0f, 1f, 0.8f, 0.35f);
            ol.effectDistance = new Vector2(1, 1);

            var sh = cell.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.24f);
            sh.effectDistance = new Vector2(0, -2);
            cell.AddComponent<ButtonPressFeedback>();

            var inner = new GameObject("Inner", typeof(RectTransform), typeof(VerticalLayoutGroup));
            inner.transform.SetParent(cell.transform, false);
            Stretch(inner);
            var ivl = inner.GetComponent<VerticalLayoutGroup>();
            ivl.spacing = 4;
            ivl.padding = new RectOffset(4, 4, 10, 6);
            ivl.childAlignment = TextAnchor.MiddleCenter;
            ivl.childForceExpandWidth = true;
            ivl.childForceExpandHeight = false;

            var iconTxt = TxtGo(inner.transform, icons[i], 20, col);
            iconTxt.alignment = TextAnchor.MiddleCenter;
            iconTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 28;

            var nameTxt = TxtGo(inner.transform, LocalizationData.T(name), 10, isShop ? Gold : Bright);
            nameTxt.alignment = TextAnchor.MiddleCenter;
            nameTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 16;

            var btn = cell.GetComponent<Button>();
            btn.targetGraphic = cellImg;
            btn.onClick.AddListener(() => OnNavButtonClick(name));
        }
    }

    void BuildMenuFooter(Transform parent)
    {
        // Footer row 1: links (full width, evenly spaced)
        var row1 = new GameObject("FooterRow1", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        row1.transform.SetParent(parent, false);
        row1.AddComponent<LayoutElement>().preferredHeight = 30;
        var hl1 = row1.GetComponent<HorizontalLayoutGroup>();
        hl1.spacing = 0;
        hl1.childAlignment = TextAnchor.MiddleCenter;
        hl1.childForceExpandWidth = true;
        hl1.childForceExpandHeight = true;

        var altarBtn = FooterLink(row1.transform, "残响圣坛", Dim, true);
        altarBtn.onClick.AddListener(() => ShowShopPanel());

        var dailyBtn = FooterLink(row1.transform, "每日登录", Dim, true);
        dailyBtn.onClick.AddListener(() => ShowAchievementPanel());

        var recordBtn = FooterLink(row1.transform, "记录管理", Dim, true);
        recordBtn.onClick.AddListener(() => ShowRecordPanel());

        Spacer(parent, 4);

        // Footer row 2: version
        var row2 = new GameObject("FooterRow2", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        row2.transform.SetParent(parent, false);
        row2.AddComponent<LayoutElement>().preferredHeight = 18;
        var hl2 = row2.GetComponent<HorizontalLayoutGroup>();
        hl2.spacing = 8;
        hl2.childAlignment = TextAnchor.MiddleCenter;
        hl2.childForceExpandWidth = false;

        TxtGo(row2.transform, $"v{Application.version}", 9, Dim);
        TxtGo(row2.transform, "·", 9, Dim);

        int runNum = MetaProgressSystem.Instance?.metaData.currentRun ?? 1;
        TxtGo(row2.transform, $"第 {runNum} 轮实验", 9, Dim);
    }

    Button FooterLink(Transform parent, string label, Color color, bool expand = false)
    {
        var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var bg = go.GetComponent<Image>();
        bg.color = new Color(0.08f, 0.06f, 0.12f, 0.35f);
        bg.raycastTarget = true;
        var ol = go.AddComponent<Outline>();
        ol.effectColor = new Color(color.r, color.g, color.b, 0.35f);
        ol.effectDistance = new Vector2(1, 1);

        var txt = TxtGo(go.transform, LocalizationData.T(label), 12, color);
        txt.alignment = TextAnchor.MiddleCenter;
        txt.raycastTarget = false;
        Stretch(txt.gameObject);

        if (expand)
            go.AddComponent<LayoutElement>().flexibleWidth = 1;
        else
            go.AddComponent<LayoutElement>().preferredWidth = 60;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = bg;
        var colors = btn.colors;
        colors.normalColor = bg.color;
        colors.highlightedColor = new Color(color.r * 0.18f, color.g * 0.18f, color.b * 0.18f, 0.75f);
        colors.pressedColor = ParasiteTowerColorScheme.NearBlack;
        btn.colors = colors;
        go.AddComponent<ButtonPressFeedback>();
        return btn;
    }

    void EnsureEventSystem()
    {
        var eventSystem = FindObjectOfType<UnityEngine.EventSystems.EventSystem>();
        if (eventSystem == null)
        {
            var eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystemObj.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }
    }

    /// <summary>装饰粒子: 一个小 Image, 2×2 px, 半透明 accent 色。</summary>
    void MakeParticle(Transform parent, float offsetX, float offsetY, Color accent)
    {
        var p = new GameObject("P", typeof(RectTransform), typeof(Image));
        p.transform.SetParent(parent, false);
        var rt = p.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(offsetX, -offsetY);
        rt.sizeDelta = new Vector2(3, 3);
        var img = p.GetComponent<Image>();
        img.color = new Color(accent.r, accent.g, accent.b, 0.60f);
        img.raycastTarget = false;
    }

    void BuildSideButton(Transform parent, string label, string texName, float anchorX, float anchorY, Color col, string navTarget)
    {
        var tex = !string.IsNullOrEmpty(texName) ? LoadTex("UI/" + texName) : null;

        // 使用设计令牌 - 基于参考分辨率 (540x960)
        float btnSize = 56f;
        float labelH = 16f;
        float labelFontSize = 12f;
        float iconSize = 50f;
        float padXS = UIDesignTokens.Space.XS;
        float padS = UIDesignTokens.Space.S;

        // 创建按钮容器（包含图标和标签）
        var container = new GameObject("Side_" + navTarget, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(CanvasGroup));
        container.GetComponent<CanvasGroup>().alpha = 1f;
        container.transform.SetParent(parent, false);
        var cRT = container.GetComponent<RectTransform>();
        cRT.anchorMin = new Vector2(anchorX, anchorY);
        cRT.anchorMax = new Vector2(anchorX, anchorY);
        cRT.pivot = new Vector2(0.5f, 0.5f);
        float containerW = btnSize + padS * 2;
        float containerH = btnSize + labelH + padS * 2 + padXS;
        cRT.sizeDelta = new Vector2(containerW, containerH);

        var vlg = container.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = padXS;
        vlg.padding = new RectOffset((int)padXS, (int)padXS, (int)padXS, (int)padXS);
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;

        // 图标按钮容器
        var btn = new GameObject("IconBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        btn.transform.SetParent(container.transform, false);
        btn.GetComponent<Image>().color = ParasiteTowerColorScheme.UiCardBg;
        var btnOutline = btn.GetComponent<Outline>();
        btnOutline.effectColor = new Color(col.r, col.g, col.b, 0.12f);
        btnOutline.effectDistance = new Vector2(UIDesignTokens.Effect.OutlineNormal, UIDesignTokens.Effect.OutlineNormal);

        // 添加内层发光边框
        var btnGlowOutline = btn.AddComponent<Outline>();
        btnGlowOutline.effectColor = new Color(col.r, col.g, col.b, 0.08f);
        btnGlowOutline.effectDistance = new Vector2(UIDesignTokens.Effect.OutlineLarge * 2, UIDesignTokens.Effect.OutlineLarge * 2);

        var btnLE = btn.AddComponent<LayoutElement>();
        btnLE.preferredWidth = btnSize;
        btnLE.preferredHeight = btnSize;
        btnLE.minWidth = btnSize;
        btnLE.minHeight = btnSize;

        // 强制立即刷新布局, 确保 sizeDelta 生效
        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(cRT);

        if (tex != null)
        {
            var iconWrap = new GameObject("IconWrap", typeof(RectTransform), typeof(LayoutElement));
            iconWrap.transform.SetParent(btn.transform, false);
            // 关键修复: btn 没有 LayoutGroup, LayoutElement 会被忽略
            // 必须直接设置 sizeDelta, 否则图标卡在默认 100x100
            var wrapRT = iconWrap.GetComponent<RectTransform>();
            wrapRT.anchorMin = new Vector2(0.5f, 0.5f);
            wrapRT.anchorMax = new Vector2(0.5f, 0.5f);
            wrapRT.pivot = new Vector2(0.5f, 0.5f);
            wrapRT.anchoredPosition = Vector2.zero;
            wrapRT.sizeDelta = new Vector2(iconSize, iconSize);
            BuildAspectIcon(iconWrap.transform, tex, 0, 1); // cover, 0 padding
        }
        else
        {
            var icoTxt = TxtGo(btn.transform, label.Length > 0 ? label.Substring(0, 1) : "?", (int)(labelFontSize * 1.6f), col);
            icoTxt.alignment = TextAnchor.MiddleCenter;
            icoTxt.fontStyle = FontStyle.Bold;
            var icoLE = icoTxt.gameObject.AddComponent<LayoutElement>();
            icoLE.preferredHeight = iconSize;
            icoLE.preferredWidth = iconSize;
            icoLE.minHeight = iconSize;
            icoLE.minWidth = iconSize;
            Stretch(icoTxt.gameObject);
        }

        // 标签
        var lblTxt = TxtGo(container.transform, label, (int)labelFontSize, UIDesignTokens.Colors.TextSecondary);
        lblTxt.alignment = TextAnchor.MiddleCenter;
        lblTxt.raycastTarget = false;
        lblTxt.fontStyle = FontStyle.Bold;
        lblTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
        var lblLE = lblTxt.gameObject.AddComponent<LayoutElement>();
        lblLE.preferredHeight = labelH;
        lblLE.preferredWidth = btnSize + padS * 2;
        lblLE.minHeight = labelH;
        lblLE.minWidth = btnSize + padS * 2;
        lblLE.flexibleWidth = 0;

        btn.GetComponent<Button>().targetGraphic = btn.GetComponent<Image>();
        var sideBtn = btn.GetComponent<Button>();
        var sideBtnImg = btn.GetComponent<Image>();
        var sideColors = sideBtn.colors;
        sideColors.normalColor = sideBtnImg.color;
        sideColors.highlightedColor = Color.Lerp(sideBtnImg.color, new Color(col.r * 0.3f, col.g * 0.3f, col.b * 0.3f, 0.8f), 1f);
        sideColors.pressedColor = Color.Lerp(sideBtnImg.color, new Color(col.r * 0.15f, col.g * 0.15f, col.b * 0.15f, 0.9f), 1f);
        sideBtn.colors = sideColors;

        // 添加微交互反馈 - 使用自定义强调色实现hover/press状态变化
        var feedback = btn.AddComponent<ButtonPressFeedback>();
        feedback.SetAccentColor(col);

        btn.GetComponent<Button>().onClick.AddListener(() => OnNavButtonClick(navTarget));
    }

    void SyncMenuPlayerBar()
    {
        var auth = GuestAuthManager.Instance;
        if (auth == null || !auth.IsLoggedIn) return;

        ST(_menuPlayerName, auth.Profile.nickname);
        int runs = MetaProgressSystem.Instance?.metaData.totalGamesPlayed ?? 0;
        string phase = runs == 0 ? "初始感染" : runs < 5 ? "稳定侵蚀" : runs < 15 ? "深度同化" : "完全融合";
        ST(_menuPlayerLevel, $"第{runs + 1}轮实验 · {phase}");

        var meta = MetaProgressSystem.Instance?.metaData;
        if (meta != null)
        {
            var p = GameManager.Instance?.Player;
            int ep = p != null ? p.evolutionPoints : meta.Value.totalEvoPointsEarned;
            ST(_menuEpTxt, ep.ToString());
            // ★ 修复语义错位: "回收样本"应绑真实碎片资源 player.fragments (RewardManager/污染阈值/剧情奖励发放),
            //   之前错绑 totalKills (击杀数) — 数值与名称完全对不上
            int frags = p != null ? p.fragments : 0;
            ST(_menuFragTxt, frags.ToString());
        }
    }

    /// <summary>按 PlayerPrefs 当前选择刷新顶部栏头像（换号/清档后调用）</summary>
    void RefreshMenuAvatar()
    {
        if (_menuAvatarImg == null) return;
        string id = PlayerPrefs.GetString("pt_selected_avatar_class", "titan");
        int idx = 0;
        for (int i = 0; i < ClassCards.Length; i++)
        {
            if (ClassCards[i].id == id) { idx = i; break; }
        }
        var tex = LoadTex(HeroIconPaths[idx]);
        if (tex != null) _menuAvatarImg.texture = tex;
    }

    void ShowProfilePanel()
    {
        // 如果被 Destroy 了（比如换头像时），重新构建
        if (_profileOvl == null) BuildProfilePanel();

        var auth = GuestAuthManager.Instance;
        var nick = auth != null && auth.IsLoggedIn ? auth.Profile.nickname : "寄生体";
        var gid = auth != null && auth.IsLoggedIn ? auth.Profile.guestId : "---";

        ST(_profNick, nick);
        ST(_profId, $"游客ID: {gid}");

        var meta = MetaProgressSystem.Instance?.metaData;
        // ★ 全部为 MetaProgressSystem 真实累计数据 (OnRunComplete/OnFloorClear/OnKill/OnPossession/OnDeath/OnPollution)
        ST(_profFloor, $"最高楼层: {meta?.maxFloorReached ?? 0}");
        ST(_profGames, $"总实验轮次: {meta?.totalGamesPlayed ?? 0}");   // 命名与"第N轮实验"叙事统一
        ST(_profKills, $"总击杀数: {meta?.totalKills ?? 0}");
        ST(_profPossess, $"总附身数: {meta?.possessions ?? 0}");
        ST(_profDeaths, $"死亡次数: {meta?.deaths ?? 0}");
        ST(_profPoll, $"历史最高污染: {meta?.maxPollution ?? 0}%");

        _profileOvl.transform.SetAsLastSibling();
        _profileOvl.SetActive(true);
    }

    void OnNavButtonClick(string name)
    {
        switch (name)
        {
            case "成就回响": case "成就": ShowAchievementPanel(); break;
            case "异种图鉴": case "图鉴": ShowBestiaryPanel(); break;
            case "记忆档案": ShowFragmentPanel(); break;
            case "暗塔排行": case "排行": ShowLeaderboardPanel(); break;
            case "终端设置": case "设置": ShowSettingsPanel(); break;
            case "残响商店": case "商店": ShowShopPanel(); break;
            case "挑战模式": ShowChallengePanel(); break;
            case "主塔": case "闯塔": GoToModeSelect(); break;
            case "记录管理": ShowRecordPanel(); break;
            case "残响圣坛": ShowEchoAltarPanel(); break;
            case "每日登录": ShowDailyRewardPanel(); break;
        }
    }

    static string GetModeDisplayName(string gameMode)
    {
        if (string.IsNullOrEmpty(gameMode)) return "经典";
        switch (gameMode)
        {
            case "Classic": return "经典";
            case "Short": return "暗影";
            case "Expedition": return "远征";
            case "Daily": return "每日挑战";
            case "Weekly": return "每周挑战";
            default: return gameMode;
        }
    }

    bool IsNavModuleUnlocked(string navName)
    {
        switch (navName)
        {
            case "成就": return ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.Achievements);
            case "图鉴": return ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.Bestiary);
            case "闯塔": return true;
            case "设置": return ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.Settings);
            case "商店": return ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.Shop);
            default: return true;
        }
    }

    static CompleteGameSystem.ChallengeModifier FindChallengeModById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        return CompleteGameSystem.FindModifierById(id);
    }


}
