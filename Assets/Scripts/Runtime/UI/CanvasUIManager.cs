using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public partial class CanvasUIManager : MonoBehaviour
{
    public static CanvasUIManager Instance { get; private set; }

    // Simple main-thread action queue for background tasks to schedule Unity API work.
    static readonly Queue<Action> _mainThreadActions = new Queue<Action>();
    public static void RunOnMainThread(Action a)
    {
        if (a == null) return;
        lock (_mainThreadActions) _mainThreadActions.Enqueue(a);
    }

    static Font _font;
    public static Font F()
    {
        // 字体基础 size 24: 匹配项目里常用的 fontSize 范围 (10~24), 
        // 避免 CreateDynamicFontFromOSFont(48) 把 48px 字形缩小到 14px 的过度插值糊字
        _font = ThemeUIFonts.Get(24);
        return _font;
    }

    Canvas _canvas;
    RectTransform _root;
    bool _ready;

    /// <summary>暴露 SafeArea (所有 Panel 共用的参考系, 跟随设备安全区偏移)</summary>
    public RectTransform SafeArea => _root;
    /// <summary>暴露根 Canvas</summary>
    public Canvas Canvas => _canvas;
    /// <summary>暴露战斗面板根 (给外部系统挂战斗期 UI 用, 比如共生面板)</summary>
    public RectTransform CombatPanelRoot => _combatPanel != null ? _combatPanel.GetComponent<RectTransform>() : null;

    // Panel roots
    GameObject _menuPanel, _classPanel, _explorePanel, _combatPanel, _overPanel, _endPanel, _stageTransPanel;
    GameObject _avatarBtn;
    UnityEngine.UI.RawImage _menuAvatarImg;   // ★ 存 TopBar 头像 RawImage, 点选时直接刷新
    // ★ 批次6: 探索↔战斗切换淡黑幕
    Image _transBlack;
    // Login panel
    GameObject _loginPanel;
    InputField _loginNickInput;
    // Profile panel
    GameObject _profileOvl;
    GameObject _editNickOvl;
    Text _profNick, _profId, _profGames, _profFloor, _profKills, _profPossess, _profDeaths, _profPoll;
    Image _profAvatarBig;   // ★ 存 ProfilePanel 大头像, 方便点击直接刷新
    // Menu top bar
    Text _menuPlayerName, _menuPlayerLevel;
    Texture2D _avatarTex;
    static readonly string[] HeroIconPaths = { "Icons/Classes/c_titan", "Icons/Classes/c_swarm", "Icons/Classes/c_ghost", "Icons/Classes/c_blood", "Icons/Classes/c_mech" };
    static readonly string[] HeroNames = { "泰坦", "虫群", "幽影", "血裔", "机械" };
    Text _menuEpTxt, _menuFragTxt;
    RawImage _eFloorBg;
    Image _eBgShaderOverlay;  // ParasiteBackground 动态叠加层
    int _eFloorBgIdx = -1;
    Sprite _eFloorCellSprite;    // 地板格子 sprite (主题色 + 生物膜纹理 + 暗角)
    Sprite _eWallCellSprite;     // 墙壁格子 sprite (暗 + 立体高光 + 右下阴影)
    Sprite _eFogCellSprite;      // 迷雾格子 sprite
    GameObject _floorBanner;
    CanvasGroup _floorBannerCG;
    Image _ePlayerGlow;   // 玩家光标光晕 CircleSprite
    Image _eExitGlow1, _eExitGlow2;   // 出口脉冲圈 (2 层)
    Vector2Int _lastPlayerGlowPos = new Vector2Int(-1, -1);
    Vector2Int _lastExitGlowPos = new Vector2Int(-1, -1);
    Coroutine _eFxPulseCoroutine;
    GameObject _altarOvl, _echoAltarOvl, _collapseOvl, _possessOvl, _routeOvl, _deathFormOvl, _storyOvl, _fragChoiceOvl;
    GameObject _storyBlocker, _storyPanel;
    GameObject _deathRollbackOvl;
    GameObject _formReplaceOvl;
    GameObject _chalOvl;
    GameObject _synthConfirmOvl;
    Text _synthTitle, _synthDesc, _synthPreview;
    Transform _skillBarRow;
    Button[] _skillBarBtns = new Button[3];
    Text[] _skillBarLabels = new Text[3];
    Text[] _skillBarUses = new Text[3];
    Image _cPollVignette;
    Image _cPollPulse;
    Image _cBgShaderOverlay;   // 战斗界面 ParasiteBackground 动态背景
    int _cBgShaderFloor = -1;
    Image _cPollScanlines;
    float _lastPollShakeTime = -999f;
    Coroutine _evoRedDotCoroutine;
    CompleteGameSystem.RunScreen _lastScreen = (CompleteGameSystem.RunScreen)(-1);
    CompleteGameSystem.RunScreen _prevScreen = (CompleteGameSystem.RunScreen)(-1);
    // 游戏内菜单按钮 — 渐进解锁
    List<GameObject> _menuInGameBtns = new List<GameObject>();  // 游戏内菜单功能按钮 (4 组化后 6 个)
    GameObject _menuSolidifyBtn;  // 固化记忆按钮 (S4+)

    // Explore refs
    Text _eMsg, _eFloor, _eStats, _eHpTxt, _ePollTxt, _eProg, _eTimer, _eTutTxt, _eEvoTxt, _eFormName, _eFragments, _eEvoLvl;
    Text _eTutTitle, _eTutStep;
    GameObject _eTutSkipBtn;
    Image[,] _mapImg = new Image[13,13];
    Outline[,] _mapCellOutline = new Outline[13,13];
    Shadow[,] _mapCellShadow = new Shadow[13,13];
    Outline[,] _mapCellHighlight = new Outline[13,13];   // 墙壁右上高光 (立体)
    Image[,] _mapPattern = new Image[13,13];            // 地板/墙壁纹理层 (生物膜颗粒)
    Text[,] _mapTxt = new Text[13,13];
    Image[,] _mapIcon = new Image[13,13];
    Outline[,] _mapOutline = new Outline[13,13];
    Image[,] _mapGlow = new Image[13,13];               // 图标光晕层 (scale 1.3x, alpha 0.20)
    Image[,] _mapBadge = new Image[13,13];
    Image[,] _mapFog = new Image[13,13];
    Image[,] _mapPlayerHalo = new Image[13,13];  // 玩家呼吸光环层 (仅玩家所在格激活)
    string[,] _mapLastGlyph = new string[13,13];
    byte[,] _mapLastCellState = new byte[13,13];  // 0=未发现, 1=地板, 2=墙壁 —— 脏标记, 避免每帧 Image/Outline 赋值触发 Canvas Rebuild
    bool _mapLogged;
    bool _iconLogged;
    HashSet<string> _iconFailed = new HashSet<string>();

    int _lastExploreFloor = -1;
    float _cachedCellSize = -1f;          // 地图 cell 最短边尺寸缓存, 避免每帧 ForceUpdateCanvases
    Vector2Int _cachedScreenSize;         // 上次缓存时的屏幕分辨率, 窗口缩放时失效
    HashSet<Vector2Int> _mapIconCellsPrev = new HashSet<Vector2Int>();  // 上一帧有 icon 的格子, 只清这些而非全 169 格

    GameObject _eTutGo;
    GameObject _softHintBubble;
    Text _softHintText;
    Text _softHintHand;          //  手指引导 emoji
    Coroutine _handBreath;
    // Explore host bar
    GameObject _eHostBar, _ePossessBadge;
    Transform _eFormRow;
    string _eFormSlotsSig = "";   // 形态栏内容签名 — 未变化时跳过重建, 消除每帧闪烁
    Text _eHostName, _eHostTraits;
    // Explore action buttons
    GameObject _eEvoBtn, _eSaveBtn, _eSkillBtn, _eMenuBtn;
    Action _onPossessEndHandler;
    bool _hasPossessedThisRun;
    // Tutorial guide system
    GameObject _guideBubble;
    Text _guideBubbleText;
    RectTransform _guideBubbleRT;
    float _guideShowTime;
    string _guideTargetId;
    Coroutine _guideCoroutine;
    int _guideFindRetries;
    const int MaxGuideFindRetries = 10;

    // Guide target refs (removed, using dynamic lookup instead)

    // Combat refs
    Text _cPName, _cPHpTxt, _cPStat, _cEName, _cEHpTxt, _cEStat, _cRate, _cMsg;
    ScrollRect _cLogScroll;
    RectTransform _cLogContentRT;
    Text _cBtmHud;
    Image _cPIcon, _cPHpFill, _cEIcon, _cEHpFill;
    Transform _cFormRow;
    int _lastPlayerHp = -1, _lastEnemyHp = -1;
    float _playerHpDisplay = 1f, _enemyHpDisplay = 1f;
    Coroutine _pHpFlash, _eHpFlash;
    Color _pLastHpColor; Color _eLastHpColor;
    bool _pColorDirty = true, _eColorDirty = true;
    int _lastPlayerAtk = -1, _lastPlayerDef = -1;
    // 复用 StringBuilder — SyncCombat 每帧构建日志 UI 文本
    readonly System.Text.StringBuilder _logSb = new System.Text.StringBuilder(1024);
    bool _ultPulsing;
    Coroutine _ultPulse;

    // Over/End
    Text _oStats, _oMsg, _enTitle, _enSub, _enBody;

    // Altar
    Text _alAggN, _alAggD, _alConN, _alConD;

    // Achievement toast
    GameObject _achToast;
    Text _achToastIcon, _achToastName, _achToastDesc;
    Queue<AchievementData> _achToastQueue = new Queue<AchievementData>();

    // Tutorial Toast & Progress
    GameObject _toastContainer;
    RectTransform _toastContainerRT;
    GameObject _toastCurtain;  // 黑幕遮罩, 引导文字时显示
    GameObject _tutorialProgressBar;
    Image _tutorialProgressFill;
    Text _tutorialProgressText;
    Text _tutorialStageText;

    // 主色调 - 生物朋克配色 (来自 ParasiteTowerColorScheme)
    static readonly Color Cyan = ParasiteTowerColorScheme.TextPrimary;  // 冷灰白: 按钮文字/Trait/占位符
    static readonly Color InfoCyan = ParasiteTowerColorScheme.InfoBlue;  // 冷灰蓝: 状态/DEF色
    static readonly Color Mag = ParasiteTowerColorScheme.CriticalRed;
    static readonly Color Purp = ParasiteTowerColorScheme.AbyssPurple;
    static readonly Color Gold = ParasiteTowerColorScheme.AccentGold;

    // 文本颜色
    static readonly Color Dim = ParasiteTowerColorScheme.MidGray;
    static readonly Color MidGrayBright = ParasiteTowerColorScheme.LightGray;  // 比 Dim 亮一档, 图鉴属性用
    static readonly Color Bright = ParasiteTowerColorScheme.White;
    static readonly Color DarkText = ParasiteTowerColorScheme.LightGray;

    // 背景颜色
    static readonly Color PanelBg = ParasiteTowerColorScheme.UiPanelBg;
    static readonly Color CardBg = ParasiteTowerColorScheme.UiCardBg;
    static readonly Color CardBgHover = ParasiteTowerColorScheme.UiCardBgHover;
    static readonly Color BtnBg = ParasiteTowerColorScheme.UiBtnBg;
    static readonly Color BtnBgHover = ParasiteTowerColorScheme.UiBtnBgHover;

    // 边框和发光
    static readonly Color BorderColor = ParasiteTowerColorScheme.UiBorder;
    static readonly Color GlowColor = ParasiteTowerColorScheme.BioGlowCyan;
    static readonly Color HighlightColor = ParasiteTowerColorScheme.HealthGreen;

    // 高频复用颜色
    static readonly Color SlateText = ParasiteTowerColorScheme.UiSlateText;
    static readonly Color SteelBlue = ParasiteTowerColorScheme.UiSteelBlue;
    static readonly Color DarkItemBg = ParasiteTowerColorScheme.UiPanelBg;
    static readonly Color OvlBg = ParasiteTowerColorScheme.UiOverlayBg;
    static readonly Color OvlBgDense = ParasiteTowerColorScheme.UiOverlayBgDense;
    static readonly Color Mask70 = new Color(0, 0, 0, 0.7f);
    static readonly Color Mask80 = new Color(0, 0, 0, 0.8f);
    static readonly Color SoftRed = ParasiteTowerColorScheme.UiSoftRed;
    static readonly Color BrightRed = ParasiteTowerColorScheme.UiBrightRed;
    static readonly Color LightRed = ParasiteTowerColorScheme.CriticalRed;
    static readonly Color MutedPurp = ParasiteTowerColorScheme.UiMutedPurple;
    static readonly Color DarkStatText = ParasiteTowerColorScheme.UiDarkStat;

    // 状态颜色 — v4: 统一用 ColorScheme 语义色
    static readonly Color SuccessGreen = ParasiteTowerColorScheme.UiSuccessGreen;
    static readonly Color UnlockedCardBg = ParasiteTowerColorScheme.CardUnlockedBg;
    static readonly Color CanUnlockCardBg = ParasiteTowerColorScheme.CardCanUnlockBg;
    static readonly Color LockedCardBg = ParasiteTowerColorScheme.UiPanelBg;
    static readonly Color SolidCardBg = ParasiteTowerColorScheme.CardSolidBg;
    static readonly Color LockedCardSolidBg = ParasiteTowerColorScheme.CardLockedSolidBg;
    static readonly Color CyanBorder15 = ParasiteTowerColorScheme.GlowBorderDim;
    static readonly Color CyanBorder25 = ParasiteTowerColorScheme.GlowBorder;

    // 间距令牌
    const float SpaceTiny = 4f;
    const float SpaceSmall = 8f;
    const float SpaceMed = 16f;
    const float SpaceLarge = 24f;

    float _evoDotPollTimer;   // ★ EP 达标轮询计时
    const float EvoDotPollInterval = 0.5f;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        EventBus.Register(EventTypes.PlayerStatsChanged, OnPlayerStatsChanged);
        EventBus.Register(EventTypes.RunStart, OnRunStart);
        EventBus.Register<string>(EventTypes.ShowHint, OnShowHint);
        EventBus.Register<string, string>(EventTypes.ShowButtonGuide, OnShowButtonGuide);
        EventBus.Register(EventTypes.PossessEnd, _onPossessEndHandler = () => {
            _hasPossessedThisRun = true;
            if (_eEvoBtn != null) _eEvoBtn.SetActive(true);
            if (_eSaveBtn != null) _eSaveBtn.SetActive(true);
            if (_eSkillBtn != null) _eSkillBtn.SetActive(true);
        });
        // 存档损坏事件 — 让玩家知道存档坏了（UI 层感知）
        if (SaveSystem.Instance != null)
            SaveSystem.Instance.OnSaveCorrupted += OnSaveCorrupted;
    }

    void OnDestroy()
    {
        EventBus.Unregister(EventTypes.PlayerStatsChanged, OnPlayerStatsChanged);
        EventBus.Unregister(EventTypes.RunStart, OnRunStart);
        EventBus.Unregister<string>(EventTypes.ShowHint, OnShowHint);
        EventBus.Unregister<string, string>(EventTypes.ShowButtonGuide, OnShowButtonGuide);
        EventBus.Unregister(EventTypes.PossessEnd, _onPossessEndHandler);
        EventBus.Unregister(EventTypes.PollutionTierUp, OnFlashPollutionTierUp);
        EventBus.Unregister(EventTypes.PollutionTierDown, OnFlashPollutionTierDown);
        EventBus.Unregister<LegacyAbility>(EventTypes.LegacyAdded, OnFlashLegacyAdded);
        EventBus.Unregister<int, LegacyAbility>(EventTypes.LegacyReplaced, OnFlashLegacyReplaced);
        // FormSlotFull 事件已废弃 — 槽满弹窗统一走 CompleteGameSystem.ShowingFormReplace
        EventBus.Unregister<List<LegacyAbility>, string>(EventTypes.LegacySelection, OnLegacySelection);
        EventBus.Unregister<string, string>(EventTypes.FeatureUnlocked, OnFlashFeatureUnlocked);
        EventBus.Unregister<Module>(EventTypes.ModuleUnlocked, OnFlashModuleUnlocked);
        if (AchievementManager.Instance != null)
            AchievementManager.Instance.OnAchievementUnlocked -= OnAchievementUnlocked;
        if (SaveSystem.Instance != null)
            SaveSystem.Instance.OnSaveCorrupted -= OnSaveCorrupted;
        if (_evoRedDotCoroutine != null)
            StopCoroutine(_evoRedDotCoroutine);
        // 清理 cell sprite 的 Texture2D —— 防止 GPU 纹理泄漏
        DestroyCellSpriteTextures();
    }

    void OnSaveCorrupted(int slotIndex)
    {
        // 存档损坏 — 在主线程 Toast 提示用户
        string msg = slotIndex == 0 ? "存档已损坏，已创建新存档" : $"存档槽 {slotIndex + 1} 已损坏";
        RunOnMainThread(() => ShowNotification(msg));
    }

    /// <summary>
    /// 语言切换后全量重建 UI: 退订事件 → 销毁 Canvas → 重置 built 标记 → Update() 下帧 Init() 重建。
    /// Sync() 每帧按 CompleteGameSystem.CurrentScreen 恢复正确界面, 战斗/探索中断切语言也安全。
    /// </summary>
    public void RebuildForLanguage()
    {
        if (!_ready) return;

        // 事件退订 (OnDestroy 同款 + FlashBanner 组)
        EventBus.Unregister(EventTypes.PlayerStatsChanged, OnPlayerStatsChanged);
        EventBus.Unregister(EventTypes.RunStart, OnRunStart);
        EventBus.Unregister<string>(EventTypes.ShowHint, OnShowHint);
        EventBus.Unregister<string, string>(EventTypes.ShowButtonGuide, OnShowButtonGuide);
        EventBus.Unregister(EventTypes.PossessEnd, _onPossessEndHandler);
        EventBus.Unregister(EventTypes.PollutionTierUp, OnFlashPollutionTierUp);
        EventBus.Unregister(EventTypes.PollutionTierDown, OnFlashPollutionTierDown);
        EventBus.Unregister<LegacyAbility>(EventTypes.LegacyAdded, OnFlashLegacyAdded);
        EventBus.Unregister<int, LegacyAbility>(EventTypes.LegacyReplaced, OnFlashLegacyReplaced);
        EventBus.Unregister<List<LegacyAbility>, string>(EventTypes.LegacySelection, OnLegacySelection);
        EventBus.Unregister<string, string>(EventTypes.FeatureUnlocked, OnFlashFeatureUnlocked);
        EventBus.Unregister<Module>(EventTypes.ModuleUnlocked, OnFlashModuleUnlocked);
        if (AchievementManager.Instance != null)
            AchievementManager.Instance.OnAchievementUnlocked -= OnAchievementUnlocked;
        if (SaveSystem.Instance != null)
            SaveSystem.Instance.OnSaveCorrupted -= OnSaveCorrupted;

        // 协程全停 (旧 GO 即将销毁, 句柄必须清)
        if (_menuBtnPulseCo != null) { StopCoroutine(_menuBtnPulseCo); _menuBtnPulseCo = null; }
        if (_evoRedDotCoroutine != null) { StopCoroutine(_evoRedDotCoroutine); _evoRedDotCoroutine = null; }
        if (_eFxPulseCoroutine != null) { StopCoroutine(_eFxPulseCoroutine); _eFxPulseCoroutine = null; }
        if (_guideCoroutine != null) { StopCoroutine(_guideCoroutine); _guideCoroutine = null; }
        if (_achToastCo != null) { StopCoroutine(_achToastCo); _achToastCo = null; }

        DestroyCellSpriteTextures();
        if (_canvas != null) Destroy(_canvas.gameObject);
        _canvas = null;
        _root = null;
        _ready = false;

        // 重置一次性构建标记 — 否则面板销毁后内容列表引用悬空
        _evoPanelBuilt = _shopPanelBuilt = _bestPanelBuilt = _achPanelBuilt = false;
        _deathFormBuilt = false;
        _classPanelBuiltWithAllModes = false;

        // Update() 检测 !_ready → Init() 全量重建 (词库已在切换时换好) → Sync() 恢复当前屏
    }

    void DestroyCellSpriteTextures()
    {
        if (_eFloorCellSprite != null && _eFloorCellSprite.texture != null)
            Destroy(_eFloorCellSprite.texture);
        if (_eWallCellSprite != null && _eWallCellSprite.texture != null)
            Destroy(_eWallCellSprite.texture);
        if (_eFogCellSprite != null && _eFogCellSprite.texture != null)
            Destroy(_eFogCellSprite.texture);
        _eFloorCellSprite = null;
        _eWallCellSprite = null;
        _eFogCellSprite = null;
    }

    void OnRunStart()
    {
        // ★ 新一局开始 → 重置附身标记 (等附身解锁)
        _hasPossessedThisRun = false;

        for (int y = 0; y < 13; y++)
        {
            for (int x = 0; x < 13; x++)
            {
                _mapLastGlyph[y, x] = null;
            }
        }
        _lastExploreFloor = -1;
    }

    void Update()
    {
        if (!_ready) { Init(); return; }
        UpdateAchievementToast();
        UpdateFragBorderAnimation();
        UpdateTutorialProgress();
        UpdateGuideAnimation();

        // ★ 进化红点/抖动轮询 — PlayerStatsChanged 事件只有注册没有发布方 (链路断裂),
        //   EP 达标瞬间无人通知 → 0.5s 轮询兜底, 覆盖击杀/QTE/剧情/祭坛等一切 EP 来源.
        //   CanEvolve 只是轻量数值比较, 轮询开销可忽略.
        _evoDotPollTimer += Time.deltaTime;
        if (_evoDotPollTimer >= EvoDotPollInterval)
        {
            _evoDotPollTimer = 0f;
            UpdateEvoRedDot();
        }

        // 校正布局完成后的图标尺寸（确保在布局系统运行后获取正确的父容器rect）
        FlushAspectIcons();
        var gs = CompleteGameSystem.Instance;
        if (gs != null)
        {
            Sync(gs);
        }
        else
        {
            SyncMainMenu();
            SyncEvolution();
        }

        // Drain main-thread actions queued from background tasks.
        if (_mainThreadActions.Count > 0)
        {
            Action a = null;
            lock (_mainThreadActions)
            {
                if (_mainThreadActions.Count > 0) a = _mainThreadActions.Dequeue();
            }
            while (a != null)
            {
                try { a(); } catch (Exception ex) { LogHelper.Exception(ex); }
                lock (_mainThreadActions)
                {
                    if (_mainThreadActions.Count > 0) a = _mainThreadActions.Dequeue(); else a = null;
                }
            }
        }
    }

    void Init()
    {
        if (_ready) return;
        _spriteCache.Clear();
        _texCache.Clear();
        var go = new GameObject("GameUI");
        go.transform.SetParent(transform);
        _canvas = go.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 200;
        _canvas.pixelPerfect = false;  // ★ 性能: pixelPerfect 在移动端每帧做像素对齐 + 非整数缩放时边缘 1px 跳动(闪烁感来源), 关闭
        var sc = go.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(540, 960);
        sc.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        var safeGo = new GameObject("SafeArea", typeof(RectTransform));
        safeGo.transform.SetParent(go.transform, false);
        var safeRT = safeGo.GetComponent<RectTransform>();
        safeRT.anchorMin = Vector2.zero;
        safeRT.anchorMax = Vector2.one;
        safeRT.offsetMin = Vector2.zero;
        safeRT.offsetMax = Vector2.zero;
        safeGo.AddComponent<SafeAreaFitter>();

        _root = safeRT;
        _ready = true;

        Build();
        BuildGlobalEffects();
        EnsurePosterShareSystem();

        // ★ 批次6: 探索↔战斗切换淡黑幕 — 全屏黑色 Image, 默认 inactive
        {
            var tGo = new GameObject("TransBlack", typeof(RectTransform), typeof(Image));
            tGo.transform.SetParent(_canvas.transform, false);
            var tRT = tGo.GetComponent<RectTransform>();
            tRT.anchorMin = Vector2.zero; tRT.anchorMax = Vector2.one;
            tRT.offsetMin = Vector2.zero; tRT.offsetMax = Vector2.zero;
            _transBlack = tGo.GetComponent<Image>();
            _transBlack.color = Color.black;
            _transBlack.raycastTarget = true;  // 淡黑期间拦截点击防误触
            _transBlack.gameObject.SetActive(false);
            tGo.transform.SetAsLastSibling();
        }
        if (GuestAuthManager.Instance != null && GuestAuthManager.Instance.IsLoggedIn)
        {
            SA(_loginPanel, false);
            Show(CompleteGameSystem.RunScreen.MainMenu);
        }
        else
        {
            SA(_loginPanel, true);
            SA(_menuPanel, false);
        }

        if (AchievementManager.Instance != null)
            AchievementManager.Instance.OnAchievementUnlocked += OnAchievementUnlocked;
    }

    void EnsurePosterShareSystem()
    {
        if (PosterShareSystem.Instance != null) return;

        var posterGo = new GameObject("PosterShareSystem");
        posterGo.transform.SetParent(transform, false);
        posterGo.AddComponent<PosterShareSystem>();
    }

    void Build()
    {
        BuildLoginPanel();
        BuildMenu();
        BuildProfilePanel();
        BuildClass();
        BuildExplore();
        BuildCombat();
        BuildOver();
        BuildEnd();
        BuildStageTransition();
        BuildAltar();
        BuildCollapse();
        BuildPossessPanel();
        BuildRoutePanel();
        BuildDeathFormPanel();
        BuildDeathRollbackPanel();
        BuildFormReplacePanel();
        // BuildFormReplacementPanel() 已移除 — 槽满弹窗统一走 GameplayOvl 的 SyncFormReplace
        BuildLegacySelectionPanel();
        BuildStoryPanel();
        BuildFragChoicePanel();
        BuildSynthConfirmPanel();
        BuildMenuPanel();
        BuildAchievementToast();
        BuildFlashBanner();
        RegisterFlashEvents();
        BuildSoftHintBubble();
        if (_avatarBtn) _avatarBtn.transform.SetAsLastSibling();
        if (_eTutGo) _eTutGo.transform.SetAsLastSibling();
        if (_softHintBubble) _softHintBubble.transform.SetAsLastSibling();
        if (_fragChoiceOvl) _fragChoiceOvl.transform.SetAsLastSibling();
        if (_possessOvl) _possessOvl.transform.SetAsLastSibling();
    }

    void Show(CompleteGameSystem.RunScreen s)
    {
        bool isLoggedIn = GuestAuthManager.Instance != null && GuestAuthManager.Instance.IsLoggedIn;

        // ★ 注销后 → 强制显 loginPanel 隐 menuPanel; 登录后 → 反之
        if (s == CompleteGameSystem.RunScreen.MainMenu)
        {
            SA(_loginPanel, !isLoggedIn);
            SA(_menuPanel, isLoggedIn);
            SA(_avatarBtn, isLoggedIn);
        }
        else
        {
            SA(_loginPanel, false);
            SA(_menuPanel, s == CompleteGameSystem.RunScreen.MainMenu && isLoggedIn);
            SA(_avatarBtn, s == CompleteGameSystem.RunScreen.MainMenu && isLoggedIn);
        }

        SA(_classPanel, s == CompleteGameSystem.RunScreen.CharacterSelect);
        SA(_explorePanel, s == CompleteGameSystem.RunScreen.Exploration);
        SA(_combatPanel, s == CompleteGameSystem.RunScreen.Combat);
        SA(_overPanel, s == CompleteGameSystem.RunScreen.GameOver);
        SA(_endPanel, s == CompleteGameSystem.RunScreen.Ending);
        SA(_stageTransPanel, s == CompleteGameSystem.RunScreen.StageTransition);

        bool inGame = s == CompleteGameSystem.RunScreen.Exploration || s == CompleteGameSystem.RunScreen.Combat;
        if (!inGame)
        {
            SA(_eTutGo, false);
            SA(_softHintBubble, false);
        }

        bool screenChanged = s != _lastScreen;
        _lastScreen = s;

        if (screenChanged && s == CompleteGameSystem.RunScreen.MainMenu)
            _menuSyncTime = 0;

        // ★ 批次6: 探索↔战斗切换淡黑幕 — 0.18s fade in + 0.05s 停顿 + 0.18s fade out
        if (screenChanged)
        {
            bool wasExplore = _lastScreen == CompleteGameSystem.RunScreen.Exploration;
            bool wasCombat = _lastScreen == CompleteGameSystem.RunScreen.Combat;
            bool toCombat = s == CompleteGameSystem.RunScreen.Combat;
            bool toExplore = s == CompleteGameSystem.RunScreen.Exploration;
            if ((wasExplore && toCombat) || (wasCombat && toExplore))
            {
                StartCoroutine(AnimateScreenFade());
            }
        }

        if (screenChanged && s == CompleteGameSystem.RunScreen.Combat)
        {
            _lastPlayerHp = -1;
            _lastEnemyHp = -1;
            _lastPlayerAtk = -1;
            _lastPlayerDef = -1;
            _playerHpDisplay = 1f;
            _enemyHpDisplay = 1f;
            _pColorDirty = true; _eColorDirty = true;
            if (_pHpFlash != null) { StopCoroutine(_pHpFlash); _pHpFlash = null; }
            if (_eHpFlash != null) { StopCoroutine(_eHpFlash); _eHpFlash = null; }
            _ultPulsing = false;
            _lastCombatLogCount = -1;
            if (_ultPulse != null) { StopCoroutine(_ultPulse); _ultPulse = null; }
            if (_combatPanel != null && _combatPanel.activeSelf)
                StartCoroutine(AnimateCombatEntrance());
        }

        // ★ 虚影修复: 移除 PanelEntrance 叠加调用 — 它与下方主通道 FadeIn 同时写同一 CanvasGroup.alpha,
        // 双协程每帧互抢导致切换时闪烁残影 + 0.35~0.45s 拖慢. 屏幕切换动画统一走主通道 (单一来源).

        // Hide possess overlay when not in combat
        if (s != CompleteGameSystem.RunScreen.Combat)
        {
            SA(_possessOvl, false);
        }

        // Hide menu overlay panels only when screen actually changes
        if (screenChanged)
        {
            SA(_evoOvl, false);
            SA(_shopOvl, false);
            SA(_bestOvl, false);
            SA(_achOvl, false);
            SA(_setOvl, false);
            SA(_rankOvl, false);
            SA(_fragOvl, false);
            SA(_echoAltarOvl, false);
            SA(_dailyOvl, false);
            SA(_menuOvl, false);
            SA(_pollSkillOvl, false);
            SA(_bondOvl, false);
            SA(_anchorOvl, false);
            SA(_buildOvl, false);
            SA(_recOvl, false);

            // 屏幕切换动画 — 根据场景类型差异化
            GameObject active = null;
            switch(s) {
                case CompleteGameSystem.RunScreen.MainMenu: active = _menuPanel; break;
                case CompleteGameSystem.RunScreen.CharacterSelect: active = _classPanel; break;
                case CompleteGameSystem.RunScreen.Exploration: active = _explorePanel; break;
                case CompleteGameSystem.RunScreen.Combat: active = _combatPanel; break;
                case CompleteGameSystem.RunScreen.GameOver: active = _overPanel; break;
                case CompleteGameSystem.RunScreen.Ending: active = _endPanel; break;
                case CompleteGameSystem.RunScreen.StageTransition: active = _stageTransPanel; break;
            }
            if (active != null)
            {
                var rt = active.GetComponent<RectTransform>();
                if (s == CompleteGameSystem.RunScreen.Combat && _prevScreen == CompleteGameSystem.RunScreen.Exploration)
                {
                    // 战斗入场由 AnimateCombatEntrance 独立负责 — 这里不再叠加 FadeIn (防双协程抢 alpha)
                    ScreenEffectsManager.Instance?.FlashDamage();
                }
                else if (s == CompleteGameSystem.RunScreen.GameOver || s == CompleteGameSystem.RunScreen.Ending
                    || s == CompleteGameSystem.RunScreen.StageTransition)
                {
                    StartCoroutine(UIAnimationSystem.SlideInFromBottom(rt, 0.25f));
                }
                else if (s == CompleteGameSystem.RunScreen.Exploration && _prevScreen == CompleteGameSystem.RunScreen.Combat)
                {
                    StartCoroutine(UIAnimationSystem.FadeIn(rt, 0.15f));
                }
                else
                {
                    // ★ 提速: 0.25 → 0.14 — 切换干脆, 不拖泥带水
                    StartCoroutine(UIAnimationSystem.FadeIn(rt, 0.14f));
                }
            }
            _prevScreen = s;
        }
    }

    // 强制UI刷新 - 在教程阶段推进时调用
    public void ForceRefresh()
    {
        var gs = CompleteGameSystem.Instance;
        if (gs != null)
        {
            Sync(gs);
        }
    }

    void Sync(CompleteGameSystem gs)
    {
        Show(gs.CurrentScreen);
        var p = GameManager.Instance?.Player;
        if (p == null) return;

        // 屏幕切换时清理引导气泡
        if (gs.CurrentScreen != CompleteGameSystem.RunScreen.Exploration &&
            gs.CurrentScreen != CompleteGameSystem.RunScreen.Combat)
        {
            HideGuideBubble();
        }

        if (gs.CurrentScreen == CompleteGameSystem.RunScreen.MainMenu) SyncMainMenu();
        if (gs.CurrentScreen == CompleteGameSystem.RunScreen.Exploration) SyncExplore(gs, p);
        if (gs.CurrentScreen == CompleteGameSystem.RunScreen.Combat) SyncCombat(gs, p);
        if (gs.CurrentScreen == CompleteGameSystem.RunScreen.GameOver) SyncOver(gs, p);
        if (gs.CurrentScreen == CompleteGameSystem.RunScreen.Ending) SyncEnd(gs);
        if (gs.CurrentScreen == CompleteGameSystem.RunScreen.StageTransition) SyncStageTransition(gs);

        SA(_altarOvl, gs.ShowingAltar && gs.PendingAltar != null);
        SA(_collapseOvl, gs.ShowingCollapse);
        SA(_routeOvl, gs.ShowingRouteSelect);
        SA(_deathFormOvl, gs.ShowingDeathFormSelect);
        if (!gs.ShowingDeathFormSelect) _deathFormBuilt = false;
        SA(_deathRollbackOvl, gs.ShowingDeathRollback);
        if (gs.ShowingDeathRollback) SyncDeathRollback(gs);
        if (!gs.ShowingDeathRollback) _rollbackBuilt = false;
        // 卡槽已满弹窗弹出时补警告音 (状态驱动显隐, 无独立 Show 方法, 在 SA 前检测翻转)
        bool showFormReplace = gs.ShowingFormReplace;
        if (showFormReplace && _formReplaceOvl != null && !_formReplaceOvl.activeSelf)
            AudioManager.Instance?.PlaySFX("alert", 0.9f);
        SA(_formReplaceOvl, showFormReplace);
        if (gs.ShowingFormReplace) SyncFormReplace(gs);
        if (!gs.ShowingFormReplace) _formReplaceBuilt = false;
        SA(_fragChoiceOvl, gs.ShowingFragmentChoice);
        if (_cBtmHudGo != null) _cBtmHudGo.SetActive(!gs.ShowingFragmentChoice);
        SA(_storyOvl, gs.ShowingStoryEvent);
        SA(_storyPanel, gs.ShowingStoryEvent);
        if (gs.ShowingAltar && gs.PendingAltar != null) SyncAltar(gs);
        if (gs.ShowingRouteSelect) SyncRoute(gs);
        if (gs.ShowingDeathFormSelect) SyncDeathForm(gs);
        if (gs.ShowingStoryEvent) SyncStory(gs);
        UpdateStoryEffects();

        if (gs.IsIntroPlaying())
        {
            LogHelper.Debug($"[Intro] Active: index={StorySystem.Instance?.introCurrentIndex}/{StorySystem.Instance?.introLines.Count}, playing={gs.IsIntroPlaying()}, showing={gs.ShowingStoryEvent}");
        }

        SyncEvolution();
        SyncPollutionSkill();
        SyncFormBond();
        SyncAnchor();
        SyncRecord();
        SyncLegacy();
        SyncFragChoice(gs);
        if (!gs.ShowingFragmentChoice) _fragChoiceBuilt = false;
        SyncSynthConfirm(gs);
        SyncSkillBar(gs);
        if (_hudMenuRedDot != null) _hudMenuRedDot.SetActive(CanEvolve());
    }

    // ========== SYNC ==========
    void SyncExplore(CompleteGameSystem gs, GameManager.PlayerData p)
    {
        int currentFloor = GameManager.Instance != null ? GameManager.Instance.CurrentFloor : 1;
        if (_lastExploreFloor != currentFloor)
        {
            _lastExploreFloor = currentFloor;
            _mapLogged = false;
            for (int y = 0; y < 13; y++)
                for (int x = 0; x < 13; x++)
                {
                    _mapLastGlyph[y, x] = "";
                }
            // 主题 sprite 重建 (每层主题色不同 → cell sprite 要重新生成)
            DestroyCellSpriteTextures();  // 先释放旧的 GPU 纹理资源
            var rebuildTheme = ShaderMaterialManager.GetFloorTheme(currentFloor);
            _eFloorCellSprite = CreateFloorCellSprite(rebuildTheme.FloorTint, rebuildTheme.Accent);
            _eWallCellSprite  = CreateWallCellSprite(rebuildTheme.WallTint, rebuildTheme.Accent);
            _eFogCellSprite   = CreateFogCellSprite();
            // 把新 sprite 应用到所有已创建的格子 Image / Fog overlay
            // 同时重置脏标记 —— sprite 对象已换新, 必须让 SyncExplore 下次重新赋值
            for (int y = 0; y < 13; y++)
                for (int x = 0; x < 13; x++)
                {
                    _mapLastCellState[y, x] = 0xFF;  // 强制脏 (0xFF != 0/1/2)
                    if (_mapImg[y, x] != null) _mapImg[y, x].sprite = _eFloorCellSprite;
                    if (_mapFog[y, x] != null)
                    {
                        _mapFog[y, x].sprite = _eFogCellSprite;
                        _mapFog[y, x].color = Color.white;
                    }
                }
            // 楼层氛围横幅
            ShowFloorBanner(currentFloor);
        }
        
        int floor = GameManager.Instance != null ? GameManager.Instance.CurrentFloor : 1;

        // Shader 主背景: 每层独特 procedural pattern, 固定 alpha 1.0
        if (_eBgShaderOverlay != null)
        {
            var bgMat = ShaderMaterialManager.Instance != null
                ? ShaderMaterialManager.Instance.GetFloorBackgroundMat(floor)
                : null;
            if (bgMat != null)
            {
                _eBgShaderOverlay.material = bgMat;
                _eBgShaderOverlay.color = new Color(1, 1, 1, 1f);
            }
        }

        // floor_bg 纹理 (占位, 全透明, 不参与渲染)
        int bgIdx = floor <= 4 ? 1 : floor <= 8 ? 2 : 3;
        if (_eFloorBg != null && bgIdx != _eFloorBgIdx)
        {
            _eFloorBgIdx = bgIdx;
            string variant = (floor % 2 == 0) ? "a" : "b";
            var tex = LoadTex($"UI/floor_bg_{bgIdx}{variant}");
            if (tex == null) tex = LoadTex($"UI/floor_bg_{bgIdx}a");
            _eFloorBg.texture = tex;
            _eFloorBg.color = new Color(1f, 1f, 1f, 0f);  // 全透明, shader 主背景透出
        }
        // 楼层和区域信息
        int zone = gs.CurrentFloorState?.zone ?? 1;
        string zoneName = GetZoneName(zone);
        string specialLabel = SpecialFloorSystem.Instance?.GetSpecialFloorName(GameManager.Instance.CurrentFloor) ?? "";
        string sigLabel = "";
        var sig = CompleteGameSystem.Instance?.ActiveSignature;
        if (sig != null)
            sigLabel = $" {sig.icon}{sig.name}";
        string stagePrefix = GameManager.Instance.CurrentMode == GameMode.Expedition
            ? $"第{GameManager.Instance.CurrentStage}关 " : "";
        if (!string.IsNullOrEmpty(specialLabel))
            ST(_eFloor, $"{stagePrefix}F{GameManager.Instance.CurrentFloor} {zoneName} {specialLabel}{sigLabel}");
        else
            ST(_eFloor, $"{stagePrefix}F{GameManager.Instance.CurrentFloor} {zoneName}{sigLabel}");

        // 当前形态名称 + 寄主技能条
        bool isPossessed = p.currentFormId != "human";
        bool hasTraits = p.traits != null && p.traits.Count > 0;
        string formName = p.currentFormId == "human" ? CName(p.selectedClass) : MName(p.currentFormId);

        // 附身后隐藏 _eFormName（_eHostBar 代替），未附身时正常显示
        if (_eFormName)
        {
            _eFormName.gameObject.SetActive(!isPossessed);
            ST(_eFormName, formName);
        }

        // 探索界面寄主技能条
        if (_eHostBar != null)
        {
            _eHostBar.SetActive(isPossessed);
            if (isPossessed)
            {
                ST(_eHostName, formName);
                ST(_eHostTraits, hasTraits ? string.Join(" · ", p.traits) : "无特性");
                
                var ehBg = _eHostBar.GetComponent<Image>();
                if (ehBg != null)
                {
                    // 已禁用呼吸: 固定颜色
                    ehBg.color = ParasiteTowerColorScheme.NearBlack;
                }
                
                var ehOutline = _eHostBar.GetComponent<Outline>();
                if (ehOutline != null)
                {
                    // 已禁用呼吸: 固定 alpha 0.55
                    ehOutline.effectColor = new Color(0f, 1f, 0.816f, 0.55f);
                }
            }
        }

        // 更新探索界面形态卡槽
        UpdateExploreFormSlots(gs, p);

        float hr = (float)p.hp / Mathf.Max(1, p.maxHp);
        // HP 文字统一白色+黑色描边(在 TxtAnchored 中已设置),HP 条颜色仍可动态变化以传达状态
        if (_eHpTxt) { _eHpTxt.text = $"HP {p.hp}/{p.maxHp}"; _eHpTxt.color = Color.white; }

        if (_ePollTxt) { _ePollTxt.text = $"污染 {p.pollution:F0}%"; _ePollTxt.color = Color.white; }

        // 底部状态栏 — 语义化配色
        ST(_eMsg, gs.LastMessage);
        string atkC = ColorUtility.ToHtmlStringRGB(ParasiteTowerColorScheme.DangerOrange);
        string defC = ColorUtility.ToHtmlStringRGB(ParasiteTowerColorScheme.InfoBlue);
        string epC = ColorUtility.ToHtmlStringRGB(ParasiteTowerColorScheme.HealthGreen);
        if (_eProg) { _eProg.supportRichText = true; int atkTotal = p.attack + Mathf.CeilToInt(p.attackBonus); int defTotal = p.defense + Mathf.CeilToInt(p.defenseBonus); string atkStr = p.attackBonus > 0 ? $"{atkTotal}(+{Mathf.CeilToInt(p.attackBonus)})" : $"{p.attack}"; string defStr = p.defenseBonus > 0 ? $"{defTotal}(+{Mathf.CeilToInt(p.defenseBonus)})" : $"{p.defense}"; _eProg.text = $"<color=#{atkC}>ATK {atkStr}</color> · <color=#{defC}>DEF {defStr}</color> · <color=#{epC}>EP {p.evolutionPoints}</color>"; }

        // 记忆碎片和进化等级
        ST(_eFragments, $"碎片 ×{gs.SkillFragments.Count}");
        ST(_eEvoLvl, "");

        if (gs.ShortModeTimerActive)
        {
            int m=Mathf.FloorToInt(gs.ShortModeTimer/60f), s=Mathf.FloorToInt(gs.ShortModeTimer%60f);
            ST(_eTimer, $"{m:D2}:{s:D2}");
            if (_eTimer) _eTimer.color = gs.ShortModeTimer<60?BrightRed:Gold;
        }
        else ST(_eTimer, "");

        SyncTutorialPanel(gs);
        SyncSoftHint(gs);

        SyncExploreActionButtons(gs);

        // 同步 13×13 地图单元格
        if (gs.CurrentFloorState != null)
        {
            var floorState = gs.CurrentFloorState;

            if (floorState.discovered == null)
            {
                floorState.discovered = new bool[13, 13];
            }
            if (floorState.walkable == null)
            {
                floorState.walkable = new bool[13, 13];
            }

            // 图标尺寸辅助: 按类型合理设置, 避免溢出邻格
            // ratio = 图标占格子最短边的比例; glowPad = glow 向外扩张的归一化 padding
            // 默认 glowPad 0.03 → glow 覆盖 (ratio+0.06) 的格子 → 不溢出相邻格
            void SetIconSize(int gx, int gy, float ratio, float glowPad = 0.03f)
            {
                var iconImg = _mapIcon[gy, gx];
                var cellImg = _mapImg[gy, gx];
                if (iconImg == null || cellImg == null) return;

                // 缓存 cell 最短边 —— 避免每帧 Canvas.ForceUpdateCanvases() 全 Canvas 重建
                var curScr = new Vector2Int(Screen.width, Screen.height);
                if (_cachedCellSize < 1f || curScr != _cachedScreenSize)
                {
                    Canvas.ForceUpdateCanvases();
                    var cellRT = cellImg.rectTransform;
                    _cachedCellSize = Mathf.Min(cellRT.rect.width, cellRT.rect.height);
                    _cachedScreenSize = curScr;
                    if (_cachedCellSize < 1f) return;  // 布局还没完成
                }
                float baseSize = _cachedCellSize;
                if (baseSize < 1f) return;

                float iconSide = baseSize * ratio;
                var iconRT = iconImg.rectTransform;
                iconRT.anchorMin = new Vector2(0.5f, 0.5f);
                iconRT.anchorMax = new Vector2(0.5f, 0.5f);
                iconRT.pivot = new Vector2(0.5f, 0.5f);
                iconRT.sizeDelta = new Vector2(iconSide, iconSide);
                iconImg.preserveAspect = true;

                // Glow Ring 匹配 icon 尺寸 → 不溢出
                var glowImg = _mapGlow[gy, gx];
                if (glowImg != null)
                {
                    var glowRT = glowImg.rectTransform;
                    glowRT.anchorMin = new Vector2(0.5f - ratio * 0.5f - glowPad,
                                                   0.5f - ratio * 0.5f - glowPad);
                    glowRT.anchorMax = new Vector2(0.5f + ratio * 0.5f + glowPad,
                                                   0.5f + ratio * 0.5f + glowPad);
                    glowRT.offsetMin = Vector2.zero;
                    glowRT.offsetMax = Vector2.zero;
                }

                // 追踪: 本帧设置过 icon 的位置 → SyncExplore 开头只清这些格子
                _mapIconCellsPrev.Add(new Vector2Int(gx, gy));
            }

            // 1. 清空所有格子 + 应用迷雾
            // 调试: 检查迷雾系统状态
            int discoveredCount = 0;
            for (int y = 0; y < 13; y++)
                for (int x = 0; x < 13; x++)
                    if (floorState.discovered[y, x]) discoveredCount++;

            // 1. 渲染 floor/wall 格子底色 + 边框 (一次性区分地板与墙壁)
            // 主题色提前到循环外 — 整个 SyncExplore 调用内 currentFloor 不变, 主题常量
            var floorTheme = ShaderMaterialManager.GetFloorTheme(currentFloor);
            Color floorColor = floorTheme.FloorTint;
            Color wallColor = floorTheme.WallTint;
            Color accentColor = floorTheme.Accent;

            // 优化: 只清上一帧有 icon 的格子, 而不是每帧清空全部 169 格
            foreach (var pos in _mapIconCellsPrev)
            {
                if (pos.x >= 0 && pos.x < 13 && pos.y >= 0 && pos.y < 13)
                {
                    if (_mapIcon[pos.y, pos.x] != null)
                    {
                        _mapIcon[pos.y, pos.x].sprite = null;
                        _mapIcon[pos.y, pos.x].color = new Color(1, 1, 1, 0);
                    }
                    if (_mapOutline[pos.y, pos.x] != null)
                        _mapOutline[pos.y, pos.x].effectColor = new Color(0, 0, 0, 0);
                    if (_mapBadge[pos.y, pos.x] != null)
                        _mapBadge[pos.y, pos.x].gameObject.SetActive(false);
                }
            }
            _mapIconCellsPrev.Clear();

            for (int y = 0; y < 13; y++)
            {
                for (int x = 0; x < 13; x++)
                {

                    bool discovered = floorState.discovered[y, x];
                    bool walkable = floorState.walkable[y, x];

                    // 计算 cell 状态 byte: 0=未发现, 1=地板, 2=墙壁
                    byte state = discovered ? (walkable ? (byte)1 : (byte)2) : (byte)0;
                    byte last = _mapLastCellState[y, x];

                    // 迷雾层: 发现→透明, 未发现→sprite 自带深蓝黑
                    // 只有 state 变化或 fog sprite 刚重建过才赋值 (Fog sprite 固定, 但 color 必须跟 discovered 联动)
                    if (_mapFog[y, x] != null)
                    {
                        if (state != last)
                        {
                            _mapFog[y, x].sprite = _eFogCellSprite != null ? _eFogCellSprite : WhiteSprite;
                            _mapFog[y, x].color = discovered ? new Color(1, 1, 1, 0) : Color.white;
                        }
                        _mapFog[y, x].raycastTarget = false;
                    }

                    if (state == last) continue;  // 状态没变 — 跳过 Image/Outline/Shadow 赋值 (防 Canvas 每帧 Rebuild)

                    if (!discovered)
                    {
                        if (_mapImg[y, x] != null)
                        {
                            _mapImg[y, x].sprite = _eFloorCellSprite != null ? _eFloorCellSprite : WhiteSprite;
                            _mapImg[y, x].color = new Color(1, 1, 1, 0);
                        }
                        if (_mapCellOutline[y, x] != null)
                            _mapCellOutline[y, x].effectDistance = new Vector2(0, 0);
                        if (_mapCellShadow[y, x] != null)
                            _mapCellShadow[y, x].enabled = false;
                        if (_mapCellHighlight[y, x] != null)
                            _mapCellHighlight[y, x].enabled = false;
                        if (_mapPattern[y, x] != null)
                        {
                            _mapPattern[y, x].color = new Color(1, 1, 1, 0);
                            _mapPattern[y, x].sprite = null;
                        }
                        if (_mapGlow[y, x] != null)
                            _mapGlow[y, x].gameObject.SetActive(false);
                    }
                    else if (walkable)
                    {
                        // 地板: 预生成 cell sprite (主题 FloorTint + 暗角 + 噪点)
                        // ★ 补丁: Outline 几乎清零, 让 13x13 地板格拼成一整块
                        if (_mapImg[y, x] != null)
                        {
                            _mapImg[y, x].sprite = _eFloorCellSprite != null ? _eFloorCellSprite : WhiteSprite;
                            _mapImg[y, x].color = Color.white;
                        }
                        if (_mapCellOutline[y, x] != null)
                        {
                            _mapCellOutline[y, x].effectColor = new Color(accentColor.r, accentColor.g, accentColor.b, 0.06f);
                            _mapCellOutline[y, x].effectDistance = new Vector2(0, 0);
                        }
                        if (_mapCellShadow[y, x] != null)
                            _mapCellShadow[y, x].enabled = false;
                        if (_mapCellHighlight[y, x] != null)
                            _mapCellHighlight[y, x].enabled = false;
                        if (_mapPattern[y, x] != null)
                        {
                            _mapPattern[y, x].sprite = ShaderMaterialManager.Instance != null
                                ? ShaderMaterialManager.Instance.GetFloorPatternSprite(currentFloor)
                                : WhiteSprite;
                            _mapPattern[y, x].color = new Color(1, 1, 1, 0.18f);
                        }
                        if (_mapGlow[y, x] != null)
                            _mapGlow[y, x].gameObject.SetActive(false);
                    }
                    else
                    {
                        // 墙壁: 预生成 cell sprite (WallTint + 顶部高光 + 右下阴影 + 立体凹凸)
                        // ★ 补丁: 只在墙壁区域的"外边缘"渲染高光/阴影 — 邻居是墙壁就关闭
                        // 邻居检查: 直接用 floorState.walkable (数据源真相)
                        bool topWall    = (y + 1 < 13) && !floorState.walkable[y + 1, x];
                        bool bottomWall = (y - 1 >= 0)  && !floorState.walkable[y - 1, x];
                        bool leftWall   = (x - 1 >= 0)  && !floorState.walkable[y, x - 1];
                        bool rightWall  = (x + 1 < 13)  && !floorState.walkable[y, x + 1];
                        bool isIsolatedWall = !topWall && !bottomWall && !leftWall && !rightWall;

                        if (_mapImg[y, x] != null)
                        {
                            _mapImg[y, x].sprite = _eWallCellSprite != null ? _eWallCellSprite : WhiteSprite;
                            _mapImg[y, x].color = Color.white;
                        }
                        if (_mapCellOutline[y, x] != null)
                            _mapCellOutline[y, x].effectDistance = new Vector2(0, 0);

                        // 高光: 只在上/左邻格不是墙时显示 (外边缘才受光)
                        if (_mapCellHighlight[y, x] != null)
                        {
                            bool needHighlight = !topWall || !rightWall || isIsolatedWall;
                            _mapCellHighlight[y, x].enabled = needHighlight;
                            if (needHighlight)
                            {
                                _mapCellHighlight[y, x].effectColor = new Color(
                                    accentColor.r * 1.2f, accentColor.g * 1.2f, accentColor.b * 1.2f,
                                    isIsolatedWall ? 0.28f : 0.16f);
                                _mapCellHighlight[y, x].effectDistance = new Vector2(-0.5f, 0.5f);
                            }
                        }
                        // 阴影: 只在下/右邻格不是墙时显示 (外边缘才投阴影)
                        if (_mapCellShadow[y, x] != null)
                        {
                            bool needShadow = !bottomWall || !leftWall || isIsolatedWall;
                            _mapCellShadow[y, x].enabled = needShadow;
                            if (needShadow)
                            {
                                _mapCellShadow[y, x].effectDistance = new Vector2(0.8f, -0.8f);
                                _mapCellShadow[y, x].effectColor = new Color(
                                    accentColor.r * 0.12f,
                                    accentColor.g * 0.12f,
                                    accentColor.b * 0.12f,
                                    isIsolatedWall ? 0.5f : 0.3f);
                            }
                        }
                        if (_mapPattern[y, x] != null)
                        {
                            _mapPattern[y, x].sprite = ShaderMaterialManager.Instance != null
                                ? ShaderMaterialManager.Instance.GetFloorPatternSprite(currentFloor)
                                : WhiteSprite;
                            _mapPattern[y, x].color = new Color(1, 1, 1, 0.12f);
                        }
                        if (_mapGlow[y, x] != null)
                            _mapGlow[y, x].gameObject.SetActive(false);
                    }
                    _mapLastCellState[y, x] = state;
                }
            }
            
            // 辅助: 设置图标 Outline 发光边框 + 呼吸脉冲
            // 统一呼吸风格: 慢 (1.4~2.0 rad/s) + 细 (baseThickness 1~2) + 弱 (pulseStrength 0.35~0.5)
            void SetOutline(int gx, int gy, Color baseColor, float baseThickness, float pulseSpeed, float pulseStrength)
            {
                var outline = _mapOutline[gy, gx];
                if (outline == null) return;
                // 已禁用呼吸: 固定 alpha 和 thickness
                float alpha = baseColor.a;
                outline.effectColor = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
                float thick = baseThickness;
                outline.effectDistance = new Vector2(Mathf.Max(0.5f, thick), Mathf.Max(0.5f, thick));
            }

            // 辅助: 设置图标 Glow Ring — 同 sprite, 1.3x 放大, Outline 色 alpha 0.22
            void SetGlow(int gx, int gy, Color outlineColor)
            {
                var glow = _mapGlow[gy, gx];
                var icon = _mapIcon[gy, gx];
                if (glow == null || icon == null || icon.sprite == null) return;
                glow.gameObject.SetActive(true);
                glow.sprite = icon.sprite;
                glow.color = new Color(outlineColor.r, outlineColor.g, outlineColor.b, 0.22f);
            }

            // === 颜色派生: 主题 Accent + 品类偏移, 让每个楼层都有独特视觉 ===
            // 地板 L ≈ 0.06~0.09, 墙 L ≈ 0.02~0.04
            // 底托必须 L ≥ 0.15 才能跳出来 (亮度差 ≥ 0.06)
            Func<Color, float, Color> DimColor = (c, dim) => new Color(c.r * dim, c.g * dim, c.b * dim, c.a);

            // 统一底托生成 — (主题偏移色, 品类强化色) → 混合 + 提高 alpha 保证对比
            Func<Color, Color, Color> MakeTint = (themeAccent, category) => {
                Color mixed = Color.Lerp(themeAccent, category, 0.55f);
                // 强制 alpha ≥ 0.78, 保证跟地板拉开对比
                mixed.a = Mathf.Max(mixed.a, 0.78f);
                // 强制 RGB 最低 0.12 — 避免过暗的楼层底托被地板吞
                mixed.r = Mathf.Max(mixed.r, 0.12f);
                mixed.g = Mathf.Max(mixed.g, 0.12f);
                mixed.b = Mathf.Max(mixed.b, 0.12f);
                return mixed;
            };

            // 2. 渲染出口 — (发现后) 金色底托 + 呼吸边框
            Vector2Int exitPos = floorState.exitPos;
            if (exitPos.x >= 0 && exitPos.x < 13 && exitPos.y >= 0 && exitPos.y < 13)
            {
                bool exitDiscovered = floorState.discovered[exitPos.y, exitPos.x];
                if (exitDiscovered)
                {
                    // 出口格子底托: 金色 (统一提示色)
                    var eCellImg = _mapImg[exitPos.y, exitPos.x];
                    if (eCellImg != null)
                        eCellImg.color = MakeTint(accentColor, new Color(1f, 0.9f, 0.3f, 0.82f));
                    // 图标
                    if (_mapIcon[exitPos.y, exitPos.x] != null && _mapGlyphToType.TryGetValue("⇧", out var eType)
                        && _mapElementTypeColors.TryGetValue(eType, out var eColor))
                    {
                        _mapIcon[exitPos.y, exitPos.x].sprite = CreateMapElementSprite(eType, eColor);
                        _mapIcon[exitPos.y, exitPos.x].color = Color.white;
                    }
                    // Exit 图标尺寸: 0.72 (需要被玩家看到, 但不抢 Boss 风头)
                    SetIconSize(exitPos.x, exitPos.y, 0.72f, 0.03f);
                    // Exit Glow Ring: 图标放大 1.35x + 金色 alpha 0.12 (WarningYellow 体系)
                    if (_mapGlow[exitPos.y, exitPos.x] != null && _mapIcon[exitPos.y, exitPos.x] != null)
                    {
                        _mapGlow[exitPos.y, exitPos.x].gameObject.SetActive(true);
                        _mapGlow[exitPos.y, exitPos.x].sprite = _mapIcon[exitPos.y, exitPos.x].sprite;
                        _mapGlow[exitPos.y, exitPos.x].color = new Color(0.78f, 0.70f, 0.38f, 0.18f);
                    }
                    // Outline: 金色 (WarningYellow 统一提示色)
                    Color exitOutline = MakeTint(accentColor, new Color(0.92f, 0.82f, 0.42f, 0.75f));
                    SetOutline(exitPos.x, exitPos.y, exitOutline, 2f, 1.6f, 0.4f);
                }
            }

            // 3. 渲染所有 action (怪物/事件/商店/碎片) — 统一有格子底托
            if (floorState.actions != null)
            {
                foreach (var kvp in floorState.actions)
                {
                    var pos = kvp.Key;
                    var action = kvp.Value;
                    if (action == null || pos.x < 0 || pos.x >= 13 || pos.y < 0 || pos.y >= 13) continue;
                    if (!floorState.discovered[pos.y, pos.x]) continue;

                    var cellImg = _mapImg[pos.y, pos.x];     // 格子底托 (覆盖者)
                    var cellIcon = _mapIcon[pos.y, pos.x];   // 图标 (不变)
                    var cellBadge = _mapBadge[pos.y, pos.x];

                    switch (action.type)
                    {
                        case ExploreActionType.Monster:
                            if (action.monster == null || action.consumed) break;
                            {
                                bool isBoss = action.monster.isBoss;
                                bool isElite = action.monster.isElite || action.monster._elite;
                                bool isStairGuard = action.monster.stairGuard;

                                SetCellIcon(cellIcon, action.monster.id);

                                // 怪物图标尺寸: 类型决定, 视觉层级清晰
                                // Boss 最大 0.82 → Elite 0.76 → StairGuard 0.74 → Normal 0.70
                                float mRatio;
                                // ★ 怪物图标放大 — 用户反馈看着太小 (普通 0.70→0.84, 品类梯度保持)
                                if (isBoss) mRatio = 0.96f;
                                else if (isElite) mRatio = 0.90f;
                                else if (isStairGuard) mRatio = 0.87f;
                                else mRatio = 0.84f;
                                SetIconSize(pos.x, pos.y, mRatio, 0.03f);

                                // 怪物格子底托: ★ 配色块收敛 v2 — 品类色占比再降 (25~35%)
                                // 用户反馈仍偏暖 → 底托整体更贴楼层主题, 危险度靠细弱品类残余 + 描边强度辨识
                                Color tint;
                                if (isBoss)
                                    tint = Color.Lerp(accentColor, new Color(0.90f, 0.10f, 0.22f, 0.88f), 0.35f);
                                else if (isStairGuard)
                                    tint = Color.Lerp(accentColor, new Color(0.82f, 0.60f, 0.10f, 0.84f), 0.28f);
                                else if (isElite)
                                    tint = Color.Lerp(accentColor, new Color(0.80f, 0.40f, 0.10f, 0.84f), 0.32f);
                                else
                                    tint = Color.Lerp(accentColor, new Color(0.70f, 0.12f, 0.20f, 0.84f), 0.25f);
                                if (cellImg != null) cellImg.color = tint;

                                // Outline: ★ 与底托同步再降品类占比
                                Color ol; float thickness, speed, strength;
                                if (isBoss)
                                {
                                    ol = Color.Lerp(accentColor, new Color(0.95f, 0.15f, 0.30f, 0.92f), 0.35f);
                                    thickness = 3f; speed = 2.0f; strength = 0.5f;
                                }
                                else if (isElite)
                                {
                                    ol = Color.Lerp(accentColor, new Color(0.90f, 0.50f, 0.15f, 0.82f), 0.32f);
                                    thickness = 2f; speed = 1.8f; strength = 0.4f;
                                }
                                else if (isStairGuard)
                                {
                                    ol = Color.Lerp(accentColor, new Color(0.90f, 0.68f, 0.15f, 0.88f), 0.28f);
                                    thickness = 2f; speed = 1.6f; strength = 0.4f;
                                }
                                else
                                {
                                    ol = Color.Lerp(accentColor, new Color(0.85f, 0.25f, 0.32f, 0.78f), 0.25f);
                                    thickness = 2f; speed = 1.4f; strength = 0.35f;
                                }
                                SetOutline(pos.x, pos.y, ol, thickness, speed, strength);
                                SetGlow(pos.x, pos.y, ol);

                                // Badge
                                if (cellBadge != null && (isBoss || isElite || isStairGuard))
                                {
                                    cellBadge.gameObject.SetActive(true);
                                    if (isBoss)
                                        cellBadge.sprite = CreateBadgeSprite(BadgeType.BossStar, MakeTint(accentColor, new Color(1f, 0.35f, 0.6f, 0.9f)));
                                    else if (isElite)
                                        cellBadge.sprite = CreateBadgeSprite(BadgeType.Star, MakeTint(accentColor, new Color(1f, 0.65f, 0.3f, 0.9f)));
                                    else
                                        cellBadge.sprite = CreateBadgeSprite(BadgeType.StairGate, MakeTint(accentColor, new Color(1f, 0.85f, 0.15f, 0.9f)));
                                }
                            }
                            break;

                        case ExploreActionType.Event:
                            if (action.consumed || cellIcon == null) break;
                            {
                                // 底托 + Outline: 紫蓝色 (神秘事件)
                                if (cellImg != null)
                                    cellImg.color = MakeTint(accentColor, new Color(0.55f, 0.28f, 1f, 0.78f));
                                if (_mapElementTypeColors.TryGetValue(MapElementType.Event, out var eColor))
                                    cellIcon.sprite = CreateMapElementSprite(MapElementType.Event, eColor);
                                cellIcon.color = Color.white;
                                SetIconSize(pos.x, pos.y, 0.66f, 0.03f);
                                Color ol = MakeTint(accentColor, new Color(0.60f, 0.32f, 1f, 0.75f));
                                SetOutline(pos.x, pos.y, ol, 1.5f, 1.2f, 0.35f);
                                SetGlow(pos.x, pos.y, ol);
                            }
                            break;

                        case ExploreActionType.Shop:
                            if (action.consumed || cellIcon == null) break;
                            {
                                // 底托 + Outline: 金橙色 (交易)
                                if (cellImg != null)
                                    cellImg.color = MakeTint(accentColor, new Color(1f, 0.78f, 0.30f, 0.80f));
                                if (_mapElementTypeColors.TryGetValue(MapElementType.Shop, out var sColor))
                                    cellIcon.sprite = CreateMapElementSprite(MapElementType.Shop, sColor);
                                cellIcon.color = Color.white;
                                SetIconSize(pos.x, pos.y, 0.68f, 0.03f);
                                Color ol = MakeTint(accentColor, new Color(1f, 0.85f, 0.35f, 0.85f));
                                SetOutline(pos.x, pos.y, ol, 2f, 1.0f, 0.35f);
                                SetGlow(pos.x, pos.y, ol);
                            }
                            break;

                        case ExploreActionType.Fragment:
                            if (action.consumed || cellIcon == null) break;
                            {
                                // 底托 + Outline: 青蓝色 (记忆碎片)
                                if (cellImg != null)
                                    cellImg.color = MakeTint(accentColor, new Color(0.28f, 0.85f, 0.95f, 0.78f));
                                if (_mapElementTypeColors.TryGetValue(MapElementType.Fragment, out var fColor))
                                    cellIcon.sprite = CreateMapElementSprite(MapElementType.Fragment, fColor);
                                cellIcon.color = Color.white;
                                SetIconSize(pos.x, pos.y, 0.64f, 0.03f);
                                Color ol = MakeTint(accentColor, new Color(0.32f, 0.90f, 1f, 0.82f));
                                SetOutline(pos.x, pos.y, ol, 1.5f, 1.5f, 0.4f);
                                SetGlow(pos.x, pos.y, ol);
                            }
                            break;
                    }
                }
            }

            // 4. 渲染玩家 — 地图上唯一"跳出"的焦点，跳过 MakeTint 直接用纯色
            Vector2Int playerPos = floorState.playerPos;
            if (playerPos.x >= 0 && playerPos.x < 13 && playerPos.y >= 0 && playerPos.y < 13)
            {
                // 玩家格子底托: 直接用 HealthGreen 主色, 不跟主题 accent 混 — 保证每层地图上玩家都一眼跳出
                var pCellImg = _mapImg[playerPos.y, playerPos.x];
                if (pCellImg != null)
                    pCellImg.color = new Color(0.08f, 0.88f, 0.68f, 0.88f);

                Color pOutline = new Color(0.12f, 0.95f, 0.75f, 1f);
                SetOutline(playerPos.x, playerPos.y, pOutline, 4f, 2.5f, 0.65f);
                SetGlow(playerPos.x, playerPos.y, pOutline);

                if (_mapIcon[playerPos.y, playerPos.x] != null)
                {
                    string playerIconId = p.currentFormId == "human" ? "c_" + p.selectedClass : p.currentFormId;
                    SetCellIcon(_mapIcon[playerPos.y, playerPos.x], playerIconId);
                    _mapIcon[playerPos.y, playerPos.x].color = new Color(1f, 1f, 0.88f, 1f);
                    // 玩家图标尺寸 0.82 — 比普通怪物(0.70)大一圈, 一眼可辨
                    SetIconSize(playerPos.x, playerPos.y, 0.88f, 0.03f);
                    _mapIcon[playerPos.y, playerPos.x].rectTransform.SetAsLastSibling();
                }

                // 玩家专属呼吸光环: 0.12~0.26 alpha + 0.96x~1.08x 尺寸脉动
                if (_mapPlayerHalo[playerPos.y, playerPos.x] != null)
                {
                    var halo = _mapPlayerHalo[playerPos.y, playerPos.x];
                    halo.gameObject.SetActive(true);
                    float breath = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f);
                    // ★ 增强脉动 + 楼层主题色联动 — 每层光环随 accent 变化, 更贴"寄生搏动"感
                    float haloAlpha = Mathf.Lerp(0.16f, 0.34f, breath);
                    halo.color = new Color(accentColor.r, accentColor.g, accentColor.b, haloAlpha);
                    // halo 尺寸: 格子最短边 × 1.02 (略超出图标 glow)
                    if (_cachedCellSize > 1f)
                    {
                        float haloSize = _cachedCellSize * Mathf.Lerp(0.96f, 1.08f, breath);
                        halo.rectTransform.sizeDelta = new Vector2(haloSize, haloSize);
                    }
                    halo.rectTransform.SetAsFirstSibling();  // 最底层, 在 pattern 之后 fog 之前
                }
            }
            else
            {
                // 玩家位置无效 — 隐藏所有 halo
                for (int y = 0; y < 13; y++)
                    for (int x = 0; x < 13; x++)
                        if (_mapPlayerHalo[y, x] != null)
                            _mapPlayerHalo[y, x].gameObject.SetActive(false);
            }

            // 非玩家格的 halo 也要隐藏 (玩家移动时旧位置需要关掉)
            for (int y = 0; y < 13; y++)
            {
                for (int x = 0; x < 13; x++)
                {
                    if ((x == playerPos.x && y == playerPos.y)) continue;
                    if (_mapPlayerHalo[y, x] != null && _mapPlayerHalo[y, x].gameObject.activeSelf)
                        _mapPlayerHalo[y, x].gameObject.SetActive(false);
                }
            }

            // 调试: 打印迷雾系统状态
            if (Time.frameCount % 300 == 0)
            {
                LogHelper.Debug($"[Map Fog] Discovered: {discoveredCount}/169, Player: ({playerPos.x},{playerPos.y})");
            }
        }

        // 清理旧教程面板和箭头
        SyncTutorialPanel(gs);
    }
    
}
