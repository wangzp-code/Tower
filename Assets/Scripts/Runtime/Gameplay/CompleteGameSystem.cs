using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using BioAssembly;

public partial class CompleteGameSystem : SingletonBase<CompleteGameSystem>
{
    public enum RunScreen
    {
        MainMenu,
        CharacterSelect,
        Exploration,
        Combat,
        Victory,
        Defeat,
        RunEnd,
        GameOver,
        Ending,
        StageTransition
    }

    /// <summary>运行时玩法特性开关 — 根据 GameMode 渐进解锁，入口守卫用位掩码检查</summary>
    [System.Flags]
    public enum FeatureFlag : int
    {
        Possession = 1,         // 附身 QTE
        BioAssembly = 2,        // 器官拼装
        Resonance = 4,          // 形态共鸣（反噬+加成）
        Altars = 8,             // 祭坛事件
        WaveDefense = 16,       // 波次防守
        Bounty = 32,            // 猎杀令
        Judgment = 64,          // 审判签名
        FloorSignature = 128,   // 楼层签名（buff/debuff 全局 modifier）
        StoryEvents = 256,      // 故事事件触发
        BurstMode = 512,        // 爆发模式（污染满100 暴走）
    }

    private FeatureFlag _featureFlags = FeatureFlag.Possession | FeatureFlag.BioAssembly | FeatureFlag.Resonance
        | FeatureFlag.Altars | FeatureFlag.WaveDefense | FeatureFlag.Bounty | FeatureFlag.Judgment
        | FeatureFlag.FloorSignature | FeatureFlag.StoryEvents | FeatureFlag.BurstMode;

    /// <summary>默认全开（兼容旧存档/未初始化场景），StartRun 根据 GameMode 主动裁剪</summary>
    public bool HasFeature(FeatureFlag flag) => (_featureFlags & flag) == flag;

    // ===== 地图边界常量 =====
    public const int MapSize = 13;
    public const int PlayerMin = 1;
    public const int PlayerMax = 11;
    public static Vector2Int ClampPlayerPos(Vector2Int p) => new Vector2Int(
        Mathf.Clamp(p.x, PlayerMin, PlayerMax),
        Mathf.Clamp(p.y, PlayerMin, PlayerMax));

    private RunScreen _currentScreen = RunScreen.MainMenu;
    public RunScreen CurrentScreen { get => _currentScreen; private set { 
        if (_currentScreen != value) { 
            if (_currentScreen == RunScreen.Combat && value != RunScreen.Combat)
                AudioManager.Instance?.RestoreBGM(0.3f);
            // GameOver/Ending 等终局状态 —— 强制清理 QTE overlay (防止游戏结束界面残留)
            if (value == RunScreen.GameOver || value == RunScreen.Ending || value == RunScreen.MainMenu)
                PossessionQTESystem.Instance?.ForceCleanup();
            _currentScreen = value; 
            AudioManager.Instance?.SetScreenBGM(value); 
        } 
    } }
    public FloorRuntime CurrentFloorState { get; private set; }
    public void SetFloorState(FloorRuntime state)
    {
        if (state != null)
        {
            if (state.discovered == null) state.discovered = new bool[MapSize, MapSize];
            if (state.walkable == null) state.walkable = new bool[MapSize, MapSize];
            if (state.actions == null) state.actions = new Dictionary<Vector2Int, ExploreAction>();
        }
        CurrentFloorState = state;
    }

    public void LoadSavedFloorState()
    {
        var saveInfo = SaveSystem.Instance?.GetSaveInfo(0);
        if (saveInfo?.floorState == null) return;

        var fs = saveInfo.floorState;
        var floorState = new FloorRuntime
        {
            floor = fs.floor,
            zone = fs.zone,
            playerPos = new Vector2Int(fs.playerPosX, fs.playerPosY),
            exitPos = new Vector2Int(fs.exitPosX, fs.exitPosY),
            stepsTaken = fs.stepsTaken,
            discovered = new bool[MapSize, MapSize],
            walkable = new bool[MapSize, MapSize],
            actions = new Dictionary<Vector2Int, ExploreAction>()
        };

        foreach (var cell in fs.discoveredCells ?? new List<string>())
        {
            var parts = cell.Split(',');
            if (parts.Length == 2 && int.TryParse(parts[0], out int x) && int.TryParse(parts[1], out int y))
            {
                if (x >= 0 && x < MapSize && y >= 0 && y < MapSize)
                    floorState.discovered[y, x] = true;
            }
        }

        foreach (var cell in fs.walkableCells ?? new List<string>())
        {
            var parts = cell.Split(',');
            if (parts.Length == 2 && int.TryParse(parts[0], out int x) && int.TryParse(parts[1], out int y))
            {
                if (x >= 0 && x < MapSize && y >= 0 && y < MapSize)
                    floorState.walkable[y, x] = true;
            }
        }

        foreach (var actionSave in fs.actions ?? new List<ExploreActionSave>())
        {
            var pos = new Vector2Int(actionSave.posX, actionSave.posY);
            var action = new ExploreAction
            {
                type = (ExploreActionType)actionSave.type,
                title = actionSave.title,
                description = actionSave.description,
                consumed = actionSave.consumed
            };

            if (actionSave.monster != null)
            {
                var m = actionSave.monster;
                Color color = Color.white;
                if (!string.IsNullOrEmpty(m.colorHex))
                    ColorUtility.TryParseHtmlString("#" + m.colorHex, out color);

                action.monster = new MonsterRuntime
                {
                    id = m.id,
                    name = m.name,
                    hp = m.hp,
                    maxHp = m.maxHp,
                    atk = m.atk,
                    def = m.def,
                    zone = m.zone,
                    isBoss = m.isBoss,
                    traits = m.traits,
                    axes = m.axes,
                    possessBaseChance = m.possessBaseChance,
                    color = color,
                    stairGuard = m.stairGuard
                };
            }

            floorState.actions[pos] = action;
        }

        CurrentFloorState = floorState;
    }

    public MonsterRuntime CurrentEnemy { get; private set; }
    private Vector2Int? _peacefulMonsterPos;
    public string LastMessage { get; private set; } = "";
    public string LastCombatMessage { get; private set; } = "";
    public string LastEndingTitle { get; private set; } = "";
    public string LastEndingText { get; private set; } = "";
    public bool AutoCombatEnabled { get; private set; }
    public string PendingStoryTitle { get; private set; } = "";
    public string PendingStoryText { get; private set; } = "";
    public class Report
    {
        public bool isVictory;
        public string modeName;
        public string deathCause;
        public string rank;
        public int floorsReached;
        public int maxFloors;
        public int possessions;
        public int kills;
        public float survivalSeconds;
        public string longestHost;
        public float longestHostSeconds;
        public float maxPollution;
        public string finalForm;
        public int score;
        public int echoReward;
        public int legacyCount;
        public string legacySummary;
        public string pollutionTier;
        public int formCount;
        public int stagesCleared;
        public List<string> possessedForms;
        public List<string> legacyNames;
        public List<string> resonanceTriggers;
        public int maxDamage;
        public string maxDamageCombo;
        public string defeatAdvice;
    }

    public Report LastReport { get; private set; } = null;

    // Expedition stage transition
    public class ExpeditionRewardOption
    {
        public string id;
        public string name;
        public string desc;
        public string icon;
    }

    public static readonly ExpeditionRewardOption[] AllExpeditionRewards = new[]
    {
        new ExpeditionRewardOption { id = "atk", name = "寄生强化", desc = "永久攻击+3", icon = "攻" },
        new ExpeditionRewardOption { id = "def", name = "宿主适应", desc = "永久防御+2", icon = "◈" },
        new ExpeditionRewardOption { id = "hp",  name = "生命回路", desc = "永久生命上限+15", icon = "生" },
        new ExpeditionRewardOption { id = "pol", name = "腐蚀抵抗", desc = "永久回复+1/回合", icon = "辐" },
        new ExpeditionRewardOption { id = "ep",  name = "进化记忆", desc = "每关起始EP+20", icon = "★" },
        new ExpeditionRewardOption { id = "pos", name = "形态亲和", desc = "附身率+5%", icon = "◆" },
    };

    public ExpeditionRewardOption[] PendingStageRewards { get; private set; }
    public int StageKills { get; private set; }
    public float StageTime { get; private set; }

    // Combat log (multi-line)
    public List<string> CombatLog { get; private set; } = new List<string>();
    public void AddCombatLog(string msg) { CombatLog.Add(msg); if (CombatLog.Count > 30) CombatLog.RemoveAt(0); LastCombatMessage = msg; EventBus.Emit(EventTypes.CombatLogUpdated); }

    // Route selection
    public bool ShowingRouteSelect { get; private set; }
    public string[] PendingRoutes { get; private set; }
    public string[] PendingRouteDescs { get; private set; }

    // Death form selection
    public bool ShowingDeathFormSelect { get; private set; }

    // Death rollback selection
    public bool ShowingDeathRollback { get; private set; }
    public int DeathRollbackEpCost { get; private set; }
    public int DeathRollbackAnchorFloor { get; private set; }

    // Form replace selection (possession when slots full)
    public bool ShowingFormReplace { get; private set; }
    public List<(int index, string formId)> FormReplaceOptions { get; private set; }

    // Fragment pick-up choice
    public bool ShowingFragmentChoice { get; private set; }
    public string[] FragmentChoices { get; private set; }
    public string[] FragmentChoiceDescs { get; private set; }

    /// <summary>
    /// 聚合: 当前是否有任何流程弹窗正在显示 (门控 PollutionThresholdSystem 等)
    /// </summary>
    public bool AnyPopupActive =>
        ShowingRouteSelect || ShowingDeathFormSelect || ShowingDeathRollback
        || ShowingFormReplace || ShowingFragmentChoice || ShowingAltar || ShowingCollapse;

    // Floor signature
    public string CurrentFloorSignature { get; private set; } = "";
    public float FloorSignatureAtkMult { get; private set; } = 1f;
    public float FloorSignatureDefMult { get; private set; } = 1f;
    public float FloorSignatureEpMult { get; private set; } = 1f;
    public FloorSignatureData.Signature ActiveSignature { get; private set; }
    private Dictionary<int, string> _floorSignatureMap = new Dictionary<int, string>();
    // 猎杀令目标
    public string BountyTargetId { get; private set; }
    public string BountyTargetName { get; private set; }
    // 审判系统
    private List<string> _judgmentKillOrder;
    private int _judgmentKillIdx;
    // 污染风暴步数计数
    private int _polStormSteps;

    // ======== 每日/每周挑战词条系统 ========
    public class ChallengeModifier
    {
        public string id;
        public string name;
        public string icon;
        public string desc;
        public float monsterHpMult;
        public float monsterAtkMult;
        public float epMult;
        public float eliteRateAdd;
        public float pollutionMult;
        public float playerDmgTakenMult;
        public float playerDmgDealtMult;
        public float healMult;
        public bool monsterRegen;
        public bool enrage;        // HP<50% 伤害×1.5
        public bool vampiric;      // 怪物吸血
        public bool thorns;        // 反伤
        public bool noFlee;        // 禁止逃跑
        public bool fog;           // 视野缩小
    }

    static readonly ChallengeModifier[] DailyModPool = new ChallengeModifier[]
    {
        new ChallengeModifier { id="enrage_night", name="狂暴之夜", icon="",
            desc="所有怪物狂暴（HP<50%伤害×1.5）",
            monsterHpMult=1.2f, monsterAtkMult=1.0f, epMult=1.5f, enrage=true },
        new ChallengeModifier { id="iron_skin", name="铁皮浪潮", icon="防",
            desc="怪物HP×1.8，但EP奖励×2",
            monsterHpMult=1.8f, monsterAtkMult=1.0f, epMult=2.0f },
        new ChallengeModifier { id="glass_cannon", name="玻璃大炮", icon="爆",
            desc="怪物ATK×2，但HP×0.6",
            monsterHpMult=0.6f, monsterAtkMult=2.0f, epMult=1.3f },
        new ChallengeModifier { id="toxic_fog", name="毒雾弥漫", icon="辐",
            desc="污染增长×2，视野缩小",
            pollutionMult=2.0f, epMult=1.5f, fog=true },
        new ChallengeModifier { id="elite_surge", name="精英涌潮", icon="攻",
            desc="精英怪率+30%，EP奖励×1.8",
            eliteRateAdd=0.30f, epMult=1.8f },
        new ChallengeModifier { id="vampiric", name="血族之夜", icon="",
            desc="怪物吸血（造成伤害回复HP），ATK×1.3",
            monsterAtkMult=1.3f, epMult=1.5f, vampiric=true },
        new ChallengeModifier { id="thorns", name="荆棘迷宫", icon="[植]",
            desc="怪物反伤20%，HP×1.3",
            monsterHpMult=1.3f, epMult=1.5f, thorns=true },
        new ChallengeModifier { id="no_retreat", name="绝地求生", icon="",
            desc="禁止逃跑，怪物ATK×1.2，EP×2",
            monsterAtkMult=1.2f, epMult=2.0f, noFlee=true },
        new ChallengeModifier { id="regen_horde", name="再生军团", icon="",
            desc="怪物每回合回复5%HP",
            monsterHpMult=1.0f, epMult=1.8f, monsterRegen=true },
        new ChallengeModifier { id="fragile", name="脆弱之体", icon="",
            desc="玩家受到伤害×1.5，但造成伤害×1.3",
            playerDmgTakenMult=1.5f, playerDmgDealtMult=1.3f, epMult=1.5f },
        new ChallengeModifier { id="bounty_hunt", name="赏金猎人", icon="",
            desc="EP奖励×2.5，但怪物全面强化×1.3",
            monsterHpMult=1.3f, monsterAtkMult=1.3f, epMult=2.5f },
        new ChallengeModifier { id="famine", name="饥荒时代", icon="",
            desc="治疗效果×0.5，怪物HP×0.8，EP×1.8",
            monsterHpMult=0.8f, epMult=1.8f, healMult=0.5f },
        new ChallengeModifier { id="berserk_all", name="全面战争", icon="闪",
            desc="怪物ATK×1.5 HP×1.5，EP×2.5",
            monsterHpMult=1.5f, monsterAtkMult=1.5f, epMult=2.5f },
        new ChallengeModifier { id="pollution_surge", name="污染风暴", icon="☣",
            desc="污染增长×3，但每层获得额外EP",
            pollutionMult=3.0f, epMult=2.0f },
        new ChallengeModifier { id="mirror_world", name="镜像世界", icon="",
            desc="玩家造成伤害×0.7，受到伤害×0.7，EP×2",
            playerDmgDealtMult=0.7f, playerDmgTakenMult=0.7f, epMult=2.0f },
        new ChallengeModifier { id="blood_moon", name="血月降临", icon="",
            desc="怪物ATK×1.8，全部吸血，但HP×0.7",
            monsterHpMult=0.7f, monsterAtkMult=1.8f, vampiric=true, epMult=1.8f },
        new ChallengeModifier { id="steel_wall", name="铜墙铁壁", icon="",
            desc="怪物HP×2.5，ATK×0.7，EP×2.5",
            monsterHpMult=2.5f, monsterAtkMult=0.7f, epMult=2.5f },
        new ChallengeModifier { id="speed_run", name="极速冲锋", icon="",
            desc="怪物HP×0.5，但禁止逃跑+反伤15%",
            monsterHpMult=0.5f, noFlee=true, thorns=true, epMult=1.5f },
        new ChallengeModifier { id="dark_maze", name="暗黑迷宫", icon="[虚]",
            desc="视野极小，精英率+20%，EP×2",
            fog=true, eliteRateAdd=0.20f, epMult=2.0f },
        new ChallengeModifier { id="thorn_garden", name="荆棘花园", icon="",
            desc="反伤30%+怪物再生，但ATK×0.8，EP×2",
            monsterAtkMult=0.8f, thorns=true, monsterRegen=true, epMult=2.0f },
        new ChallengeModifier { id="treasure_hunt", name="寻宝猎人", icon="",
            desc="EP×3，但怪物HP×2 ATK×1.5",
            monsterHpMult=2.0f, monsterAtkMult=1.5f, epMult=3.0f },
        new ChallengeModifier { id="infection", name="感染扩散", icon="[虫]",
            desc="污染×2.5+治疗×0.6，精英率+15%，EP×2",
            pollutionMult=2.5f, healMult=0.6f, eliteRateAdd=0.15f, epMult=2.0f },
        new ChallengeModifier { id="last_stand", name="背水一战", icon="",
            desc="禁逃+怪物狂暴+ATK×1.3，EP×2.5",
            monsterAtkMult=1.3f, noFlee=true, enrage=true, epMult=2.5f },
        new ChallengeModifier { id="titan_rush", name="巨人来袭", icon="",
            desc="怪物HP×3 ATK×0.5，再生5%/回合，EP×2",
            monsterHpMult=3.0f, monsterAtkMult=0.5f, monsterRegen=true, epMult=2.0f },
    };

    static readonly ChallengeModifier[] WeeklyModPool = new ChallengeModifier[]
    {
        new ChallengeModifier { id="w_nightmare", name="噩梦协议", icon="[快攻]",
            desc="怪物全属性×1.8，精英率+25%，EP×3",
            monsterHpMult=1.8f, monsterAtkMult=1.8f, eliteRateAdd=0.25f, epMult=3.0f },
        new ChallengeModifier { id="w_corruption", name="深度腐蚀", icon="辐",
            desc="污染增长×2.5，怪物吸血，视野缩小",
            pollutionMult=2.5f, vampiric=true, fog=true, epMult=2.0f },
        new ChallengeModifier { id="w_siege", name="围城之战", icon="",
            desc="精英率+40%，怪物HP×2，禁止逃跑，EP×3",
            monsterHpMult=2.0f, eliteRateAdd=0.40f, noFlee=true, epMult=3.0f },
        new ChallengeModifier { id="w_glass_world", name="玻璃世界", icon="",
            desc="双方伤害×2，治疗×0.5",
            playerDmgTakenMult=2.0f, playerDmgDealtMult=2.0f, monsterAtkMult=2.0f, healMult=0.5f, epMult=2.5f },
        new ChallengeModifier { id="w_death_march", name="死亡行军", icon="[快攻]",
            desc="禁逃+怪物狂暴+吸血+HP×1.5，EP×3.5",
            monsterHpMult=1.5f, noFlee=true, enrage=true, vampiric=true, epMult=3.5f },
        new ChallengeModifier { id="w_hell_fog", name="地狱迷雾", icon="雾",
            desc="视野极小+污染×3+精英+30%+反伤，EP×3",
            fog=true, pollutionMult=3.0f, eliteRateAdd=0.30f, thorns=true, epMult=3.0f },
        new ChallengeModifier { id="w_titan_siege", name="巨神攻城", icon="攻",
            desc="怪物HP×3 ATK×2，再生+吸血，EP×4",
            monsterHpMult=3.0f, monsterAtkMult=2.0f, monsterRegen=true, vampiric=true, epMult=4.0f },
        new ChallengeModifier { id="w_chaos", name="混沌试炼", icon="新模式",
            desc="全词条叠加：狂暴+反伤+再生+迷雾，EP×3",
            enrage=true, thorns=true, monsterRegen=true, fog=true, monsterHpMult=1.3f, epMult=3.0f },
    };

    public ChallengeModifier ActiveChallengeModifier { get; private set; }

    public static ChallengeModifier GetTodayDailyModifier()
    {
        int daySeed = System.DateTime.Now.Year * 10000 + System.DateTime.Now.Month * 100 + System.DateTime.Now.Day;
        int idx = Mathf.Abs(daySeed * 2654435761.GetHashCode()) % DailyModPool.Length;
        return DailyModPool[Mathf.Abs(idx) % DailyModPool.Length];
    }

    public static ChallengeModifier GetThisWeekModifier()
    {
        var now = System.DateTime.Now;
        int weekSeed = now.Year * 100 + (now.DayOfYear / 7);
        int idx = Mathf.Abs(weekSeed * 2654435761.GetHashCode()) % WeeklyModPool.Length;
        return WeeklyModPool[Mathf.Abs(idx) % WeeklyModPool.Length];
    }

    public void RestoreChallengeModifier(string modId)
    {
        ActiveChallengeModifier = FindModifierById(modId);
    }

    public static ChallengeModifier FindModifierById(string modId)
    {
        if (string.IsNullOrEmpty(modId)) return null;
        foreach (var m in DailyModPool)
            if (m.id == modId) return m;
        foreach (var m in WeeklyModPool)
            if (m.id == modId) return m;
        return null;
    }

    public int EvolutionLevel { get; private set; }
    public AltarData.AltarPair PendingAltar { get; private set; }
    public bool ShowingAltar { get; private set; }
    public bool ShowingCollapse { get; private set; }
    public bool InWaveDefense { get; private set; }
    public int WaveNumber { get; private set; }
    public int WaveMonstersRemaining { get; private set; }

    // 原版5阶段新手引导系统
    public int TutorialStage { get; private set; }
    public string TutorialHint { get; private set; } = "";
    public string TutorialTitle { get; private set; } = "";
    public string TutorialTarget { get; private set; } = "";
    public string TutorialPos { get; private set; } = "";
    public bool IsInTutorial { get; private set; }
    public bool FirstRunDone { get; private set; }
    public bool TutorialRequired { get; private set; }
    public string TutorialStepLabel { get; private set; } = "";
    public bool ForceTutorial { get; private set; }
    public void SetForceTutorial(bool value) { ForceTutorial = value; }

    // 软提示气泡
    public string ActiveSoftHint { get; private set; } = "";
    public string ActiveSoftHintTarget { get; private set; } = "";
    float _softHintTime;
    HashSet<string> _shownSoftHints = new HashSet<string>();
    HashSet<string> _persistentShownSoftHints = new HashSet<string>();
    public HashSet<string> ShownSoftHintIds => _shownSoftHints;
    const string PersistentSoftHintKey = "ShownSoftHints_" + TutorialVersion;

    public enum TutorialType
    {
        Info,
        Action
    }

    public enum TutorialAction
    {
        None,
        Attack,
        Defend,
        Possess,
        Blessing
    }

    [System.Serializable]
    public class TutorialStep
    {
        public string id;
        public int stage;
        public string title;
        public string desc;
        public string trigger;
        public bool required;
        public string target;
        public string pos;
        public string icon;
        public TutorialType type = TutorialType.Info;
        public TutorialAction actionType = TutorialAction.None;
        public string nextButtonText;
    }

    static readonly TutorialStep[] AllTutorialSteps = new TutorialStep[]
    {
        // ═══════════════════════════════════════════════════════════
        // S0 觉醒 — F1 移动+攻击
        // ═══════════════════════════════════════════════════════════
        new TutorialStep{id="move",     stage=0, title="探索",     desc="点击方向键或滑动屏幕移动\n周围区域会逐渐显露", trigger="move", required=true, target="dpad-container", pos="top", icon="移"},
        new TutorialStep{id="attack",   stage=0, title="战斗",     desc="遭遇怪物 → 点击攻击按钮开战", trigger="combat", required=true, target="btn-attack-bottom", pos="top", icon="战"},

        // ═══════════════════════════════════════════════════════════
        // S1 战术基础 — F2 附身+QTE+防御+逃跑
        // ═══════════════════════════════════════════════════════════
        new TutorialStep{id="possess",  stage=1, title="附身",     desc="击败虚弱怪物可附身\n目标 HP<50% 时出现意识裂隙", trigger="firstKill", required=true, target="btn-possess-bottom", pos="top", icon="附"},
        new TutorialStep{id="qte",      stage=1, title="神经同步", desc="神经连接：拖拽节点复刻神经通路\nPerfect 永久获得这只怪物的身体蓝图", trigger="qteSuccess", required=true, target=null, pos="center", icon="同"},
        new TutorialStep{id="defend",   stage=1, title="防御",     desc="防御 = 减半伤害 + 回少量 HP\n面对强敌时善用", trigger="defendHint", required=false, target="btn-defend-bottom", pos="top", icon="防"},
        new TutorialStep{id="flee",     stage=1, title="逃跑",     desc="打不过？逃跑保全实力\n但会额外积累污染", trigger="fleeHint", required=false, target="btn-flee-bottom", pos="top", icon="逃"},

        // ═══════════════════════════════════════════════════════════
        // S2 拼装系统 — F3 拆组件+宿主槽+查看
        // ═══════════════════════════════════════════════════════════
        new TutorialStep{id="organSelect",  stage=2, title="拆组件",  desc="从刚附身的怪物身上\n选择 1-2 个组件装入宿主槽", trigger="firstOrganPanel", required=true, target=null, pos="center", icon="拆"},
        new TutorialStep{id="bodySlots",    stage=2, title="宿主槽",  desc="你有 5 个宿主槽：\n头 / 躯干 / 左臂 / 右臂 / 腿\n每个槽装一个组件", trigger="firstOrganInstall", required=true, target="bio-slot-row", pos="bottom", icon="槽"},
        new TutorialStep{id="inspect",      stage=2, title="查看",    desc="长按地图怪物可查看属性\n血量/攻击/防御力一目了然", trigger="inspect", required=false, target=null, pos="center", icon="查"},

        // ═══════════════════════════════════════════════════════════
        // S3 Combo + 污染 + 进化 — F4
        // ═══════════════════════════════════════════════════════════
        new TutorialStep{id="combo",        stage=3, title="Combo",   desc="相同 ComboTag 组件同时装入\n触发强力 Combo！", trigger="firstCombo", required=true, target="bio-combo-bar", pos="top", icon="组"},
        new TutorialStep{id="pollutionIntro",stage=3,title="污染",    desc="附身和拼装会积累污染\n≥30%组件开始抖动\n≥90%强制融合重组", trigger="firstPollution30", required=true, target="pol-badge", pos="bottom", icon="污"},
        new TutorialStep{id="evolution",    stage=3, title="进化点",  desc="菜单 → 进化 消耗 EP 强化能力", trigger="evoHint", required=false, target="btn-menu-icon", pos="bottom", icon="进"},

        // ═══════════════════════════════════════════════════════════
        // S4 高级系统 — F5+ 终极/锚定/商店/签名 (逐步解锁)
        // ═══════════════════════════════════════════════════════════
        new TutorialStep{id="ultimate",   stage=4, title="终极技能",desc="右下技能球：危急时使用", trigger="ultReady", required=false, target="btn-ultimate", pos="top", icon="极"},
        new TutorialStep{id="anchor",     stage=4, title="记忆锚定",desc="祭坛可固化记忆\n死亡回到锚定楼层", trigger="anchorHint", required=false, target="anchor-bar", pos="bottom", icon="锚"},
        new TutorialStep{id="shop",       stage=4, title="残雪商店",desc="消耗 EP 购买补给和强化", trigger="shop", required=false, target="btn-menu-icon", pos="bottom", icon="店"},
        new TutorialStep{id="signature",  stage=4, title="楼层签名",desc="每层有特殊规则\n注意状态栏的签名提示", trigger="signature", required=false, target=null, pos="center", icon="签"},
    };

    static readonly string[] StageSummary = {
        "",
        "✓ 觉醒完成 — 尝试附身获取新身体蓝图",
        "✓ 附身完成 — 拆器官装宿主槽",
        "✓ 拼装完成 — 警惕污染，进化强化",
        "✓ 战术完成 — 全系统已开放"
    };
    
    // 教程版本号 — bump 这个值会清空所有"已显示"标记
    const string TutorialVersion = "v9";
    
    // 持久化的已显示教程步骤（跨运行保存）
    HashSet<string> _persistentShownTutorials = new HashSet<string>();
    const string PersistentTutorialKey = "ShownTutorials_" + TutorialVersion;
    
    // 软提示系统（柔性教程）
    public class SoftHint {
        public string id;
        public int stage;
        public string target;
        public string targetId;
        public string text;
        public string trigger;
    }
    
    static readonly SoftHint[] SoftHints = new SoftHint[] {
        new SoftHint{id="hint_attack",stage=0,target=".act-btn.fight",targetId="attack",text="点击攻击开始战斗！",trigger="attack"},
        new SoftHint{id="hint_possess",stage=1,target=null,targetId="possess",text="虚弱时按「附身」获取怪物身体蓝图",trigger="possess"},
        // S2 拼装系统 (F3)
        new SoftHint{id="hint_organ_select",stage=2,target=null,targetId="organSelect",text="选 1-2 个器官装入手套\n不同器官组合能触发 Combo！",trigger="organSelect"},
        new SoftHint{id="hint_body_slots",stage=2,target=null,targetId="bodySlots",text="5 个宿主槽：头/躯干/左臂/右臂/腿",trigger="bodySlots"},
        // S3 Combo + 污染 (F4)
        new SoftHint{id="hint_combo",stage=3,target=null,targetId="combo",text="★ Combo 触发！相同标签器官凑一起有加成",trigger="combo"},
        new SoftHint{id="hint_pollution",stage=3,target=null,targetId="pollution",text="污染≥30%器官开始抖动\n≥90%会强制融合重组",trigger="pollution"},
        // S4 深度系统 (F5 全开)
        new SoftHint{id="hint_defend",stage=4,target=null,targetId="defend",text="防御可减半伤害+恢复HP",trigger="defend"},
        new SoftHint{id="hint_evolution",stage=4,target=null,targetId="evolution",text="菜单→进化：消耗EP强化能力",trigger="evolution"},
        new SoftHint{id="hint_ultimate",stage=4,target=null,targetId="ultimate",text="终极技能就绪！危急时使用",trigger="ultimate"},
        new SoftHint{id="hint_anchor",stage=4,target=null,targetId="anchor",text="点击锚点栏查看记忆锚定",trigger="anchor"},
        new SoftHint{id="hint_shop",stage=4,target=null,targetId="shop",text="残雪商店：消耗EP购买补给",trigger="shop"},
        new SoftHint{id="hint_flee",stage=2,target=null,targetId="flee",text="打不过？试试逃跑保全实力",trigger="flee"},
    };

    bool _firstPossession = true;
    List<string> _resonanceTriggersThisRun = new List<string>();
    int _maxDamageThisRun = 0;
    string _maxDamageComboThisRun = "";

    HashSet<string> _shownTutorials = new HashSet<string>();
    float _tutLastShownTime;
    string _currentTutStepId;
    bool _tutorialDismissed;
    List<string> _pendingTutTriggerIds = new List<string>();
    public float ShortModeTimer { get; private set; }
    public bool ShortModeTimerActive { get; private set; }

    // ★ Short 模式倒计时持久化: 存档恢复时暂存上次剩余时间, 供开局重置点沿用
    float _shortTimerRestorePending = -1f;
    public void RestoreShortModeTimer(float remaining)
    {
        _shortTimerRestorePending = Mathf.Max(0f, remaining);
    }

    void LoadPersistentTutorials()
    {
        _persistentShownTutorials = new HashSet<string>();
        if (PlayerPrefs.HasKey(PersistentTutorialKey))
        {
            string data = PlayerPrefs.GetString(PersistentTutorialKey, "");
            if (!string.IsNullOrEmpty(data))
            {
                foreach (var id in data.Split(','))
                {
                    if (!string.IsNullOrEmpty(id))
                        _persistentShownTutorials.Add(id);
                }
            }
        }

        _persistentShownSoftHints = new HashSet<string>();
        if (PlayerPrefs.HasKey(PersistentSoftHintKey))
        {
            string data = PlayerPrefs.GetString(PersistentSoftHintKey, "");
            if (!string.IsNullOrEmpty(data))
            {
                foreach (var id in data.Split(','))
                {
                    if (!string.IsNullOrEmpty(id))
                        _persistentShownSoftHints.Add(id);
                }
            }
        }
    }

    void SavePersistentTutorial(string stepId)
    {
        if (string.IsNullOrEmpty(stepId)) return;
        if (_persistentShownTutorials.Contains(stepId)) return;
        _persistentShownTutorials.Add(stepId);
        PlayerPrefs.SetString(PersistentTutorialKey, string.Join(",", _persistentShownTutorials));
        PlayerPrefs.Save();
    }

    void SavePersistentSoftHint(string hintId)
    {
        if (string.IsNullOrEmpty(hintId)) return;
        if (_persistentShownSoftHints.Contains(hintId)) return;
        _persistentShownSoftHints.Add(hintId);
        PlayerPrefs.SetString(PersistentSoftHintKey, string.Join(",", _persistentShownSoftHints));
        PlayerPrefs.Save();
    }

    public bool IsTutorialStepShown(string stepId)
    {
        if (string.IsNullOrEmpty(stepId)) return false;
        return _persistentShownTutorials.Contains(stepId) || _shownTutorials.Contains(stepId);
    }

    public bool IsSoftHintShown(string hintId)
    {
        if (string.IsNullOrEmpty(hintId)) return false;
        return _persistentShownSoftHints.Contains(hintId) || _shownSoftHints.Contains(hintId);
    }

    void MarkSoftHintShown(string hintId)
    {
        _shownSoftHints.Add(hintId);
        SavePersistentSoftHint(hintId);
    }

    private float _autoCombatTimer;
    private const float AutoCombatInterval = 0.3f;
    private readonly HashSet<string> _usedNegotiationOptions = new HashSet<string>();
    private readonly HashSet<int> _usedAltarIds = new HashSet<int>();

    // 战斗系统字段
    private int _combatRound = 0;
    public int CombatRound => _combatRound;
    private int _attackRounds = 0;
    private bool _fleePollProtect = false;
    private bool _isCombatActionBusy = false; // 战斗动作协程防重入锁
    
    // 附身相关字段
    private string _pendingPossessFormId = null;
    private Action _pendingPossessCallback = null;
    private bool _firstPossessionSuccess = false;
    private int _comboCount = 0;
    private float _comboTimer = 0f;

    // 终极技能CD (原版: 每场战斗用1次, cooldown=战斗次数)
    private int _ultCooldown = 0;
    public int UltCooldown => _ultCooldown;
    public bool UltReady => _ultCooldown <= 0;
    
    // 教程触发检查（原版逻辑）
    bool _tutCheckPending;
    
    public void CheckTutorial(string triggerId)
    {
        if (_shownTutorials == null) _shownTutorials = new HashSet<string>();
        if (string.IsNullOrEmpty(triggerId)) return;
        
        LogHelper.Debug($"[Tutorial] CheckTutorial: triggerId={triggerId}, stage={TutorialStage}, currentTutStepId={_currentTutStepId}, tutCheckPending={_tutCheckPending}");
        LogHelper.Debug($"[Tutorial] persistentShown count={_persistentShownTutorials.Count}, shown count={_shownTutorials.Count}");
        
        if (!string.IsNullOrEmpty(_currentTutStepId))
        {
            LogHelper.Debug($"[Tutorial] QUEUE: _currentTutStepId is set ({_currentTutStepId}), defer {triggerId}");
            ScheduleTutorialCheck(triggerId);
            return;
        }
        if (_tutCheckPending)
        {
            LogHelper.Debug($"[Tutorial] QUEUE: _tutCheckPending, defer {triggerId}");
            ScheduleTutorialCheck(triggerId);
            return;
        }
        
        // 4秒冷却时间
        float now = Time.time;
        if (now - _tutLastShownTime < 4f) {
            LogHelper.Debug($"[Tutorial] SKIP: cooldown {now - _tutLastShownTime:F1}s < 4s");
            ScheduleTutorialCheck(triggerId);
            return;
        }
        
        // 等待overlay关闭
        if (IsAnyOverlayOpen(triggerId == "combat" || triggerId == "defendHint" ? "combat-overlay" : null)) {
            LogHelper.Debug($"[Tutorial] SKIP: overlay open");
            ScheduleTutorialCheck(triggerId);
            return;
        }

        int stage = TutorialStage;
        for (int i = 0; i < AllTutorialSteps.Length; i++)
        {
            var step = AllTutorialSteps[i];
            
            LogHelper.Debug($"[Tutorial] Checking step: id={step.id}, trigger={step.trigger}, step.stage={step.stage}, condition: " +
                     $"persistent={_persistentShownTutorials.Contains(step.id)}, shown={_shownTutorials.Contains(step.id)}, " +
                     $"stageOk={step.stage <= stage}, triggerOk={step.trigger == triggerId}");
            
            if (_persistentShownTutorials.Contains(step.id)) continue;
            if (_shownTutorials.Contains(step.id)) continue;
            if (step.stage > stage) continue;
            if (step.trigger != triggerId) continue;
            
            // 攻击教程只在stage 0显示，stage >= 1时不再显示
            if (step.id == "attack" && stage > 0) continue;
            
            // combat触发需要检查目标存在
            if (step.trigger == "combat" && CurrentEnemy == null) continue;
            
            // possess触发需要检查目标可附身
            if (step.trigger == "firstKill" && CurrentEnemy == null) continue;
            
            // ultReady触发需要检查终极技能就绪
            if (step.trigger == "ultReady" && !UltReady) continue;
            
            // shop触发需要检查是否在商店区域
            if (step.trigger == "shop" && CurrentScreen != RunScreen.Exploration) continue;

            LogHelper.Debug($"[Tutorial] FOUND step: id={step.id}, showing tutorial");
            ShowTutorialStep(step);
            return;
        }
        
        LogHelper.Debug($"[Tutorial] No matching step found for triggerId={triggerId}");
    }
    
    void ScheduleTutorialCheck(string triggerId) {
        if (!_pendingTutTriggerIds.Contains(triggerId))
            _pendingTutTriggerIds.Add(triggerId);
        if (!_tutCheckPending) {
            _tutCheckPending = true;
            Invoke(nameof(DelayedTutorialCheck), 3f);
        }
    }

    // Delayed invoke target must be a class member for Unity's Invoke to find it
    void DelayedTutorialCheck()
    {
        _tutCheckPending = false;
        if (_pendingTutTriggerIds.Count == 0) return;

        // 取出第一个 trigger 尝试匹配
        var trig = _pendingTutTriggerIds[0];
        _pendingTutTriggerIds.RemoveAt(0);
        CheckTutorial(trig);

        // 如果还有 pending triggers，排下一轮
        if (_pendingTutTriggerIds.Count > 0)
        {
            _tutCheckPending = true;
            Invoke(nameof(DelayedTutorialCheck), 3f);
        }
    }
    
    bool IsAnyOverlayOpen(string excludeId) {
        // 检查是否有overlay打开（与原项目保持一致）
        bool combatOpen = CurrentScreen == RunScreen.Combat;
        if (excludeId == "combat-overlay") combatOpen = false;
        
        return combatOpen ||
               ShowingAltar ||
               ShowingCollapse ||
               ShowingFragmentChoice ||
               ShowingDeathFormSelect ||
               ShowingDeathRollback ||
               ShowingFormReplace ||
               ShowingRouteSelect ||
               ShowingStoryEvent;
    }

    void ShowTutorialStep(TutorialStep step)
    {
        _currentTutStepId = step.id;
        _tutLastShownTime = Time.time;
        _shownTutorials.Add(step.id);
        SavePersistentTutorial(step.id);
        TutorialTitle = step.title;
        TutorialHint = step.desc;
        TutorialRequired = step.required;
        IsInTutorial = step.required;
        TutorialTarget = step.target ?? "";
        TutorialPos = step.pos ?? "center";
        int shown = _shownTutorials.Count + _persistentShownTutorials.Count;
        TutorialStepLabel = $"引导 {shown}/{AllTutorialSteps.Length}";
        AddCombatLog($"<color=#ffb340>◆ {step.title}: {step.desc.Replace("\n", " ")}</color>");
        LogHelper.Debug($"[CompleteGameSystem] ShowTutorialStep: id={step.id} stage={step.stage} shown={shown}");

        // 通知TutorialManager并触发Toast软提示
        TutorialManager.Instance?.NotifyTutorialShown(step.stage, step.id);
        
        // 使用Toast显示教程提示
        TutorialManager.Instance?.ShowTutorialToast(step);
        
        // Toast模式: 显示后自动清除currentTutStepId，允许后续教程触发
        StartCoroutine(ClearTutorialStepAfterDelay(4f));
    }
    
    System.Collections.IEnumerator ClearTutorialStepAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        _currentTutStepId = "";
        TutorialHint = "";
        TutorialTitle = "";
        TutorialTarget = "";
        TutorialPos = "";
        TutorialRequired = false;
        IsInTutorial = false;
        TutorialStepLabel = "";
        _tutCheckPending = false;
        _pendingTutTriggerIds.Clear();
        TutorialManager.Instance?.NotifyTutorialDismissed();
    }

    public void DismissTutorial(string fromActionId = null, bool force = false)
    {
        if (!force && TutorialRequired && !string.IsNullOrEmpty(_currentTutStepId) && fromActionId != _currentTutStepId && fromActionId != "skip") return;
        _currentTutStepId = "";
        TutorialHint = "";
        TutorialTitle = "";
        TutorialTarget = "";
        TutorialPos = "";
        TutorialRequired = false;
        IsInTutorial = false;
        TutorialStepLabel = "";
        _tutCheckPending = false;
        _pendingTutTriggerIds.Clear();
        CancelInvoke(nameof(DelayedTutorialCheck));

        TutorialManager.Instance?.NotifyTutorialDismissed();
    }

    /// <summary>
    /// 根据持久化记录标记引导完成（仅当所有必需步骤都看过）。
    /// ★ 不推进 TutorialStage、不关 ForceTutorial — Floor 1 的强制流程（先打鼠→再附身狗）必须原样保留。
    /// 持久化只用来让 CheckTutorial 跳过已弹过的 Toast。
    /// </summary>
    void CheckPersistentTutorialCompletion()
    {
        bool allRequiredShown = true;
        foreach (var step in AllTutorialSteps)
        {
            if (!step.required) continue;
            if (!_persistentShownTutorials.Contains(step.id)) { allRequiredShown = false; break; }
        }

        if (allRequiredShown && !FirstRunDone)
        {
            FirstRunDone = true;
            TutorialManager.Instance?.SkipTutorial();
            LogHelper.Debug($"[Tutorial] 所有必需步骤已持久化 → SkipTutorial");
        }
    }

    public void AdvanceTutorialStage(int newStage)
    {
        if (newStage <= TutorialStage) return;
        int oldStage = TutorialStage;
        TutorialStage = newStage;
        LogHelper.Debug($"[Tutorial] AdvanceTutorialStage: {oldStage} -> {newStage}");
        // ForceTutorial 只在 S0（F1 学移动+攻击）期间强制
        // S1 起不再强制附身才能下楼 — 给玩家自由探索
        if (newStage >= 1) ForceTutorial = false;
        if (newStage < StageSummary.Length && !string.IsNullOrEmpty(StageSummary[newStage]))
        {
            LastMessage = StageSummary[newStage];
            AddCombatLog($"<color=#ffb340>{StageSummary[newStage]}</color>");
        }

        TutorialManager.Instance?.NotifyStageAdvanced(newStage);

        // 强制UI刷新 - 确保按钮状态立即更新
        if (CanvasUIManager.Instance != null)
        {
            CanvasUIManager.Instance.ForceRefresh();
        }

        if (newStage >= 4)
            TutorialManager.Instance?.NotifyTutorialCompleted();

        bool isFirstRun = PlayerPrefs.GetInt("FirstRunComplete", 0) == 0;
        if (isFirstRun)
        {
            string[] stageNames = { "start", "attack_done", "possess_done", "new_body_done", "floor_3", "floor_5" };
            string stageName = newStage < stageNames.Length ? stageNames[newStage] : $"stage_{newStage}";
            Analytics.Track("first_run_tutorial", ("stage", stageName), ("floor", GameManager.Instance.CurrentFloor));
        }
    }

    // 软提示气泡系统
    public void CheckSoftHint()
    {
        if (!string.IsNullOrEmpty(_currentTutStepId)) return;
        if (CurrentScreen != RunScreen.Combat || CurrentEnemy == null) return;

        int floor = GameManager.Instance.CurrentFloor;

        // 如果已有提示，不替换
        if (!string.IsNullOrEmpty(ActiveSoftHint)) return;

        // 根据教程阶段显示相应的软提示，每个提示只显示一次
        // 按优先级排序，高阶段提示优先显示
        string[][] defs;
        if (TutorialStage >= 1)
        {
            defs = new string[][]
            {
                new string[]{"hint_possess", "1", "0", "possess", "尝试「附身」获取怪物能力！"},
                new string[]{"hint_trait", "1", "0", "trait", "点击怪物技能栏 [查看] 了解敌人能力"},
                new string[]{"hint_defend", "2", "2", "defend", "「防御」可减半本回合受到的伤害"},
                new string[]{"hint_flee", "2", "2", "flee", "打不过？试试「逃跑」保全实力"},
                new string[]{"hint_attack", "0", "0", "attack", "点击「攻击」开始战斗！"},
            };
        }
        else
        {
            defs = new string[][]
            {
                new string[]{"hint_attack", "0", "0", "attack", "点击「攻击」开始战斗！"},
                new string[]{"hint_possess", "1", "0", "possess", "尝试「附身」获取怪物能力！"},
                new string[]{"hint_trait", "1", "0", "trait", "点击怪物技能栏 [查看] 了解敌人能力"},
                new string[]{"hint_defend", "2", "2", "defend", "「防御」可减半本回合受到的伤害"},
                new string[]{"hint_flee", "2", "2", "flee", "打不过？试试「逃跑」保全实力"},
            };
        }

        foreach (var h in defs)
        {
            string hintId = h[0];
            int requiredStage = int.Parse(h[1]);
            int requiredFloor = int.Parse(h[2]);
            string target = h[3];
            string message = h[4];

            // 检查条件：未显示过、达到教程阶段、达到楼层要求
            if (_persistentShownSoftHints.Contains(hintId)) continue;
            if (_shownSoftHints.Contains(hintId)) continue;
            if (TutorialStage < requiredStage) continue;
            if (floor < requiredFloor) continue;

            // 攻击提示只在新手阶段（stage 0）显示
            if (hintId == "hint_attack" && TutorialStage != 0) continue;

            // ★ 逃跑提示动态门控: F2 仅"残血或实力悬殊"时弹 (引导时机=真正打不过时),
            //   F3 最后机会无条件弹 (最迟承诺), F3 之后窗口关闭不再打扰
            if (hintId == "hint_flee")
            {
                if (floor > 3) continue;
                if (floor == 2)
                {
                    var p = GameManager.Instance.Player;
                    var e = CurrentEnemy;
                    bool lowHp = p != null && p.maxHp > 0 && (float)p.hp / p.maxHp < 0.35f;
                    bool outmatched = e != null && p != null &&
                        (e.atk > p.attack + p.defense * 0.5f || (p.hp > 0 && e.hp >= p.hp * 2f));
                    if (!lowHp && !outmatched) continue;   // 条件未满足 → 留到下一场战斗再判
                }
                // floor == 3: 无条件弹 (最迟在第 3 关)
            }

            ActiveSoftHint = message;
            ActiveSoftHintTarget = target;
            _softHintTime = Time.time;
            _shownSoftHints.Add(hintId);
            SavePersistentSoftHint(hintId);
            return;
        }
    }

    public void DismissSoftHint(string action = null)
    {
        if (string.IsNullOrEmpty(ActiveSoftHint)) return;
        if (action != null && ActiveSoftHintTarget != action) return;
        ActiveSoftHint = "";
        ActiveSoftHintTarget = "";
    }

    void UpdateSoftHint()
    {
        if (!string.IsNullOrEmpty(ActiveSoftHint) && Time.time - _softHintTime > 8f)
        {
            ActiveSoftHint = "";
            ActiveSoftHintTarget = "";
        }
    }

    protected override void Awake()
    {
        base.Awake();
        LoadTutorialProgress();
        LoadPersistentTutorials();
    }

    private void LoadTutorialProgress()
    {
        FirstRunDone = SaveSystem.Instance.LoadTutorialCompleted();
    }

    private void Start()
    {
        AudioManager.Instance?.StartBGM();

        // ★ 确保拼装系统 + 器官选择面板已初始化 —— 这俩是 MonoBehaviour, 没挂 Prefab 就必须动态创建
        if (BioAssemblySystem.Instance == null)
        {
            var go = new GameObject("BioAssemblySystem");
            go.AddComponent<BioAssemblySystem>();
            LogHelper.Debug("[CompleteGameSystem.Start] 动态创建 BioAssemblySystem");
        }
        if (OrganSelectPanel.Instance == null)
        {
            var go = new GameObject("OrganSelectPanel");
            go.AddComponent<OrganSelectPanel>();
            LogHelper.Debug("[CompleteGameSystem.Start] 动态创建 OrganSelectPanel");
        }
    }

    private void Update()
    {
        if (CurrentScreen == RunScreen.Exploration)
        {
            HandleExplorationInput();
            UpdateAutoCombat();
        }
        HandleKeyboardInput();
        UpdateSoftHint();

        // 短局模式计时器
        if (ShortModeTimerActive && ShortModeTimer > 0)
        {
            ShortModeTimer -= Time.deltaTime;
            if (ShortModeTimer <= 0)
            {
                ShortModeTimer = 0;
                ShortModeTimerActive = false;
                OnShortModeTimeUp();
            }
        }
    }

    private void HandleExplorationInput()
    {
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            if (ShowingAltar) { ChooseAltar(false); return; }
            if (ShowingCollapse) { ChooseCollapse(false); return; }
            if (ShowingRouteSelect) { SelectRoute(0); return; }
            if (ShowingStoryEvent)
            {
                if (IsIntroPlaying())
                {
                    AdvanceIntroDialogue();
                }
                else
                {
                    DismissStoryEvent();
                }
                return;
            }
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (ShowingAltar) { ChooseAltar(false); return; }
            if (ShowingCollapse) { ChooseCollapse(false); return; }
            if (ShowingRouteSelect) { SelectRoute(0); return; }
            if (ShowingStoryEvent)
            {
                if (IsIntroPlaying())
                {
                    AdvanceIntroDialogue();
                }
                else
                {
                    DismissStoryEvent();
                }
                return;
            }
        }
    }

    private void UpdateAutoCombat()
    {
        if (!AutoCombatEnabled || CurrentScreen != RunScreen.Combat || CurrentEnemy == null
            || ShowingDeathFormSelect || ShowingDeathRollback || ShowingFormReplace || ShowingCollapse)
        {
            return;
        }

        _autoCombatTimer += Time.deltaTime;
        if (_autoCombatTimer >= AutoCombatInterval)
        {
            _autoCombatTimer = 0f;
            PlayerAttack();
        }
    }

    private void HandleKeyboardInput()
    {
        if (CurrentScreen == RunScreen.Exploration && !ShowingAltar && !ShowingCollapse && !ShowingRouteSelect && !ShowingStoryEvent)
        {
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))    Move(Vector2Int.up);
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))  Move(Vector2Int.down);
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))  Move(Vector2Int.left);
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) Move(Vector2Int.right);
            if (Input.GetKeyDown(KeyCode.E)) ExploreCurrentTile();
            if (Input.GetKeyDown(KeyCode.R)) Rest();
            if (Input.GetKeyDown(KeyCode.V) && CanEvolve()) Evolve();
        }
        else if (CurrentScreen == RunScreen.Combat && CurrentEnemy != null && !AutoCombatEnabled && !ShowingDeathFormSelect)
        {
            if (Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.Alpha1)) PlayerAttack();
            if (Input.GetKeyDown(KeyCode.K) || Input.GetKeyDown(KeyCode.Alpha2)) PlayerDefend();
            if (Input.GetKeyDown(KeyCode.L) || Input.GetKeyDown(KeyCode.Alpha3)) PlayerFlee();
            if (Input.GetKeyDown(KeyCode.Space)) ToggleAutoCombat();
            if (Input.GetKeyDown(KeyCode.P)) TryPossess("resonance");
        }
    }

}
