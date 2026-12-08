using UnityEngine;
using System.Collections.Generic;

public class MetaProgressSystem : SingletonBase<MetaProgressSystem>
{
    // ===== FeatureFlag 渐进解锁持久化 =====
    private const string FeatureUnlockKey = "pt_feature_unlocked_v1";
    /// <summary>已渐进解锁的 FeatureFlag（跨 run 持久）</summary>
    private HashSet<string> _unlockedFeatures = new HashSet<string>();
    /// <summary>各模式的累计通关次数（渐进解锁条件）</summary>
    private Dictionary<GameMode, int> _modeClears = new Dictionary<GameMode, int>();

    public struct MetaData
    {
        public int totalGamesPlayed;
        public int totalFloorsCleared;
        public int totalKills;
        public int totalEvoPointsEarned;
        public int maxFloorReached;
        public int maxPollution;
        public int deaths;
        public int possessions;
        public int achievementsUnlocked;
        public List<string> endingsAchieved;
        public List<string> traitsUnlocked;
        public List<string> monstersEncountered;
        public int currentRun;
        public int noDeathRuns;
        public int perfectRuns;
        public Dictionary<string, int> classLevel;
        public Dictionary<string, int> formBond;
        public bool newGamePlus;
        public int ngpLevel;
        public int maxExpeditionStage;
        public int expeditionFullClears;
    }

    public MetaData metaData = new MetaData();

    /// <summary>
    /// 脏标记：数据变更后置 true，定时器或生命周期事件统一写盘
    /// </summary>
    private bool isDirty;

    /// <summary>
    /// 自动保存间隔（秒）
    /// </summary>
    private const float AutoSaveInterval = 60f;
    private float lastSaveTime;

    protected override void Awake()
    {
        base.Awake();
        LoadMetaProgress();
        LoadFeatureUnlocks();
        LoadModeClears();
        lastSaveTime = Time.unscaledTime;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        FlushIfDirty();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        FlushIfDirty();
    }

    private void Update()
    {
        // 定时自动保存（每 AutoSaveInterval 秒）
        if (isDirty && Time.unscaledTime - lastSaveTime >= AutoSaveInterval)
        {
            FlushIfDirty();
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            FlushIfDirty();
        }
    }

    private void OnApplicationQuit()
    {
        FlushIfDirty();
    }

    /// <summary>
    /// 如果有脏数据，执行同步写盘
    /// </summary>
    private void FlushIfDirty()
    {
        if (!isDirty) return;
        lastSaveTime = Time.unscaledTime;
        if (SaveSystem.Instance.SaveMetaProgress(metaData))
        {
            isDirty = false;
        }
    }

    /// <summary>
    /// 标记数据已变更，等待下一个写盘时机
    /// </summary>
    private void MarkDirty()
    {
        isDirty = true;
    }

    void LoadMetaProgress()
    {
        var data = SaveSystem.Instance.LoadMetaProgress();
        if (data.HasValue && data.Value.totalGamesPlayed > 0)
        {
            metaData = data.Value;
        }
        else
        {
            InitializeDefault();
        }
    }

    void InitializeDefault()
    {
        metaData = new MetaData
        {
            totalGamesPlayed = 0,
            totalFloorsCleared = 0,
            totalKills = 0,
            totalEvoPointsEarned = 0,
            maxFloorReached = 0,
            maxPollution = 0,
            deaths = 0,
            possessions = 0,
            achievementsUnlocked = 0,
            endingsAchieved = new List<string>(),
            traitsUnlocked = new List<string>(),
            monstersEncountered = new List<string>(),
            currentRun = 1,
            noDeathRuns = 0,
            perfectRuns = 0,
            classLevel = new Dictionary<string, int>(),
            formBond = new Dictionary<string, int>(),
            newGamePlus = false,
            ngpLevel = 0,
            maxExpeditionStage = 0,
            expeditionFullClears = 0
        };
    }

    public void ResetAll()
    {
        InitializeDefault();
    }

    /// <summary>
    /// 立即同步写盘（仅供外部强制保存场景使用，如切换场景前）
    /// </summary>
    public void SaveMetaProgress()
    {
        isDirty = true;
        FlushIfDirty();
    }

    public void OnNewGame()
    {
        metaData.totalGamesPlayed++;
        metaData.currentRun++;
        MarkDirty();
    }

    public void OnFloorClear(int floor)
    {
        metaData.totalFloorsCleared++;
        if (floor > metaData.maxFloorReached)
        {
            metaData.maxFloorReached = floor;
        }
        MarkDirty();
    }

    public void OnKill()
    {
        metaData.totalKills++;
        MarkDirty();
    }

    public void OnEvoPointsEarned(int amount)
    {
        metaData.totalEvoPointsEarned += amount;
        MarkDirty();
    }

    public void OnPollution(int pollution)
    {
        if (pollution > metaData.maxPollution)
        {
            metaData.maxPollution = pollution;
        }
        MarkDirty();
    }

    public void OnDeath()
    {
        metaData.deaths++;
        MarkDirty();
    }

    public void OnPossession()
    {
        metaData.possessions++;
        MarkDirty();
    }

    public void OnAchievementUnlock()
    {
        metaData.achievementsUnlocked++;
        MarkDirty();
    }

    public void OnEndingAchieved(string endingId)
    {
        if (!metaData.endingsAchieved.Contains(endingId))
        {
            metaData.endingsAchieved.Add(endingId);
        }
        MarkDirty();
    }

    public void OnTraitUnlock(string traitId)
    {
        if (!metaData.traitsUnlocked.Contains(traitId))
        {
            metaData.traitsUnlocked.Add(traitId);
        }
        MarkDirty();
    }

    public void OnMonsterEncounter(string monsterId)
    {
        if (!metaData.monstersEncountered.Contains(monsterId))
        {
            metaData.monstersEncountered.Add(monsterId);
        }
        MarkDirty();
    }

    public void OnNoDeathRun()
    {
        metaData.noDeathRuns++;
        MarkDirty();
    }

    public void OnPerfectRun()
    {
        metaData.perfectRuns++;
        MarkDirty();
    }

    public void OnClassLevelUp(string className)
    {
        if (!metaData.classLevel.ContainsKey(className))
        {
            metaData.classLevel[className] = 0;
        }
        metaData.classLevel[className]++;
        MarkDirty();
    }

    public void OnFormBondIncrease(string formId, int amount)
    {
        if (!metaData.formBond.ContainsKey(formId))
        {
            metaData.formBond[formId] = 0;
        }
        metaData.formBond[formId] += amount;
        MarkDirty();
    }

    public void OnNewGamePlus()
    {
        metaData.newGamePlus = true;
        metaData.ngpLevel++;
        MarkDirty();
    }

    public void OnExpeditionStageCleared(int stage)
    {
        if (stage > metaData.maxExpeditionStage)
            metaData.maxExpeditionStage = stage;
        MarkDirty();
    }

    public void OnExpeditionFullClear()
    {
        metaData.expeditionFullClears++;
        MarkDirty();
    }

    public void ResetProgress()
    {
        InitializeDefault();
        // ResetProgress 需要立即写盘
        SaveMetaProgress();
    }

    public int GetClassLevel(string className)
    {
        return metaData.classLevel.TryGetValue(className, out int level) ? level : 0;
    }

    public int GetFormBond(string formId)
    {
        return metaData.formBond.TryGetValue(formId, out int bond) ? bond : 0;
    }

    public bool HasEnding(string endingId)
    {
        return metaData.endingsAchieved.Contains(endingId);
    }

    public bool HasTrait(string traitId)
    {
        return metaData.traitsUnlocked.Contains(traitId);
    }

    public bool HasMonster(string monsterId)
    {
        return metaData.monstersEncountered.Contains(monsterId);
    }

    public int GetCompletionPercent()
    {
        int total = 0;
        int max = 0;

        // Achievements
        max += 50;
        total += Mathf.Min(50, metaData.achievementsUnlocked);

        // Endings
        max += 20;
        total += Mathf.Min(20, metaData.endingsAchieved.Count * 5);

        // Monsters
        max += 15;
        int monsterPercent = Mathf.RoundToInt((float)metaData.monstersEncountered.Count / 50 * 15);
        total += monsterPercent;

        // Traits
        max += 15;
        int traitPercent = Mathf.RoundToInt((float)metaData.traitsUnlocked.Count / 30 * 15);
        total += traitPercent;

        return Mathf.RoundToInt((float)total / max * 100);
    }

    // ═══════════════════════════════════════════════════════════
    // FeatureFlag 渐进解锁系统
    // ═══════════════════════════════════════════════════════════

    /// <summary>run 完成（无论胜负），通关时触发解锁检查</summary>
    public void OnRunComplete(GameMode mode, bool victory)
    {
        // ★ 无论胜负，完成一次 run 就算一次经历 → 推进职业解锁条件
        metaData.totalGamesPlayed++;
        metaData.currentRun++;

        if (victory)
        {
            // 累计模式通关次数
            if (!_modeClears.ContainsKey(mode)) _modeClears[mode] = 0;
            _modeClears[mode]++;
            SaveModeClears();

            CheckFeatureUnlocks();
        }

        // 模块解锁按"参与次数 + 通关次数"推进, 胜负都算 (否则新号永远停留在极简菜单)
        CheckModuleUnlocks();
        MarkDirty();
    }

    /// <summary>
    /// 玩过 1 局 Short（无论胜负）→ 全部模块解锁。
    /// （之前的阶梯解锁条件太苛刻，Short 通关本身难度就高，
    ///  新号跑完第一局就能看到完整主菜单，不会停在"极简菜单"里。）
    /// </summary>
    void CheckModuleUnlocks()
    {
        var mu = ModuleUnlockSystem.Instance;
        if (mu == null) return;

        if (metaData.totalGamesPlayed >= 1)
        {
            mu.UnlockModule(Module.Bestiary);
            mu.UnlockModule(Module.Shop);
            mu.UnlockModule(Module.ClassicMode);
            mu.UnlockModule(Module.ExpeditionMode);
            mu.UnlockModule(Module.ChallengeMode);
            mu.UnlockModule(Module.Achievements);
            mu.UnlockModule(Module.Archive);
            mu.UnlockModule(Module.DailyReward);
            mu.UnlockModule(Module.Leaderboard);
            mu.UnlockModule(Module.EchoAltar);
        }
    }

    /// <summary>
    /// 渐进解锁条件表（按累计 Short 通关次数阶梯式解锁高阶玩法）
    /// — 所有 flag 只在 Short 轻量模式里关掉，Classic/Expedition 等本来全开，
    ///  所以条件只依赖 Short 通关次数即可（Classic 通关不触发解锁弹窗，因为本来就开）
    /// </summary>
    void CheckFeatureUnlocks()
    {
        int shortClears = GetModeClears(GameMode.Short);

        // ── 阶梯 1：Short 通关 1 次 → 解锁祭坛 ──
        if (shortClears >= 1 && IsNotYetUnlocked("Altars"))
            UnlockFeature("Altars", "⛯ 祭坛事件");

        // ── 阶梯 2：Short 通关 3 次 → 解锁楼层签名 ──
        if (shortClears >= 3 && IsNotYetUnlocked("FloorSignature"))
            UnlockFeature("FloorSignature", "楼层签名");

        // ── 阶梯 3：Short 通关 5 次 → 解锁波次/赏金/审判/共鸣反噬 ──
        if (shortClears >= 5)
        {
            if (IsNotYetUnlocked("WaveDefense"))
                UnlockFeature("WaveDefense", "波次防守");
            if (IsNotYetUnlocked("Bounty"))
                UnlockFeature("Bounty", " 猎杀令");
            if (IsNotYetUnlocked("Judgment"))
                UnlockFeature("Judgment", " 审判签名");
            if (IsNotYetUnlocked("Resonance"))
                UnlockFeature("Resonance", "共鸣反噬");
        }
    }

    bool IsNotYetUnlocked(string flagName) => !_unlockedFeatures.Contains(flagName);

    void UnlockFeature(string flagName, string displayName)
    {
        _unlockedFeatures.Add(flagName);
        SaveFeatureUnlocks();
        MarkDirty();
        // 通知 UI 弹出解锁提示（事件解耦，避免 MetaProgress 绑 UI 引用）
        EventBus.Emit(EventTypes.FeatureUnlocked, flagName, displayName);
    }

    /// <summary>外部查询：某 FeatureFlag 是否已被渐进解锁（不依赖 CompleteGameSystem 单例）</summary>
    public bool IsFeatureUnlocked(string flagName)
    {
        return _unlockedFeatures.Contains(flagName);
    }

    /// <summary>CompleteGameSystem.StartRun 调用：合并模式默认 flag 与渐进解锁 flag</summary>
    public CompleteGameSystem.FeatureFlag GetUnlockedFeatureFlags()
    {
        var result = (CompleteGameSystem.FeatureFlag)0;
        foreach (var name in _unlockedFeatures)
        {
            if (System.Enum.TryParse<CompleteGameSystem.FeatureFlag>(name, out var flag))
                result |= flag;
        }
        return result;
    }

    // ── 持久化读写（PlayerPrefs 风格，与 ModuleUnlockSystem 保持一致） ──

    void LoadFeatureUnlocks()
    {
        _unlockedFeatures = new HashSet<string>();
        string data = PlayerPrefs.GetString(FeatureUnlockKey, "");
        if (string.IsNullOrEmpty(data)) return;
        foreach (var part in data.Split(','))
        {
            if (!string.IsNullOrEmpty(part)) _unlockedFeatures.Add(part);
        }
    }

    void SaveFeatureUnlocks()
    {
        PlayerPrefs.SetString(FeatureUnlockKey, string.Join(",", _unlockedFeatures));
        PlayerPrefs.Save();
    }

    const string ModeClearKeyPrefix = "pt_mode_clears_";
    int GetModeClears(GameMode mode)
    {
        _modeClears.TryGetValue(mode, out int c);
        return c;
    }

    void LoadModeClears()
    {
        _modeClears = new Dictionary<GameMode, int>();
        foreach (GameMode m in System.Enum.GetValues(typeof(GameMode)))
        {
            string key = ModeClearKeyPrefix + m.ToString();
            _modeClears[m] = PlayerPrefs.GetInt(key, 0);
        }
    }

    void SaveModeClears()
    {
        foreach (GameMode m in System.Enum.GetValues(typeof(GameMode)))
        {
            string key = ModeClearKeyPrefix + m.ToString();
            PlayerPrefs.SetInt(key, _modeClears.TryGetValue(m, out int c) ? c : 0);
        }
        PlayerPrefs.Save();
    }
}
