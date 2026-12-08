using UnityEngine;
using System;

public enum Module
{
    MainMenu,
    ShortMode,
    ClassicMode,
    ExpeditionMode,
    Achievements,
    Bestiary,
    Archive,
    EchoAltar,
    Leaderboard,
    Settings,
    Shop,
    DailyReward,
    ChallengeMode
}

public class ModuleUnlockSystem : SingletonBase<ModuleUnlockSystem>
{

    private const string MigrationKey = "pt_migration_v1";

    protected override void Awake()
    {
        base.Awake();
        MigrateLegacyData();
        InitializeDefaultUnlocks();

        // ★ 订阅 RunEnd — Short 模式完成一局后解锁 Classic/Expedition/Challenge
        EventBus.Register<GameMode, bool, string>(EventTypes.RunEnd, OnRunEnd);
    }

    protected override void OnDestroy()
    {
        // 反订阅
        EventBus.Unregister<GameMode, bool, string>(EventTypes.RunEnd, OnRunEnd);
        base.OnDestroy();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
    }

    // ★ Short 模式完成一局（无论胜负）→ 解锁所有其他模式
    void OnRunEnd(GameMode mode, bool victory, string causeWithTime)
    {
        if (mode != GameMode.Short) return;

        // 解锁另外两个正式模式 + 挑战模式
        bool unlockedAny = false;
        if (!IsModuleUnlocked(Module.ClassicMode)) { UnlockModule(Module.ClassicMode); unlockedAny = true; }
        if (!IsModuleUnlocked(Module.ExpeditionMode)) { UnlockModule(Module.ExpeditionMode); unlockedAny = true; }
        if (!IsModuleUnlocked(Module.ChallengeMode)) { UnlockModule(Module.ChallengeMode); unlockedAny = true; }

        if (unlockedAny)
        {
            LogHelper.Debug($"[ModuleUnlock] Short 模式完成(victory={victory}), 已解锁 Classic/Expedition/Challenge 模式");
        }
    }

    private void MigrateLegacyData()
    {
        if (PlayerPrefs.GetInt(MigrationKey, 0) == 1)
            return;

        PlayerPrefs.SetInt(MigrationKey, 1);
        PlayerPrefs.Save();
    }

    private const string UnlockKeyPrefix = "pt_unlock_";

    public bool IsModuleUnlocked(Module module)
    {
        string key = UnlockKeyPrefix + module.ToString();
        return PlayerPrefs.GetInt(key, 0) == 1;
    }

    public void UnlockModule(Module module)
    {
        string key = UnlockKeyPrefix + module.ToString();
        bool wasUnlocked = PlayerPrefs.GetInt(key, 0) == 1;
        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
        // 仅在真正解锁（之前未解锁）时才触发事件，避免重复提示
        if (!wasUnlocked)
            EventBus.Emit(EventTypes.ModuleUnlocked, module);
    }

    public void LockModule(Module module)
    {
        string key = UnlockKeyPrefix + module.ToString();
        PlayerPrefs.SetInt(key, 0);
        PlayerPrefs.Save();
    }

    public void UnlockModules(params Module[] modules)
    {
        foreach (var module in modules)
        {
            UnlockModule(module);
        }
    }

    public void ResetAllUnlocks()
    {
        foreach (Module module in Enum.GetValues(typeof(Module)))
        {
            LockModule(module);
        }
        InitializeDefaultUnlocks();
    }

    public void InitializeDefaultUnlocks()
    {
        // ★ 渐进解锁体系: 新号默认只开 3 个 — 核心玩法入口 + 设置
        //   Settings 含"退出游戏"按钮, 必须默认解锁, 方便不想玩的用户直接退出
        UnlockModule(Module.MainMenu);
        UnlockModule(Module.ShortMode);
        UnlockModule(Module.Settings);
    }

    public bool IsAnyPeripheralModuleUnlocked()
    {
        return IsModuleUnlocked(Module.Achievements) ||
               IsModuleUnlocked(Module.Bestiary) ||
               IsModuleUnlocked(Module.Archive) ||
               IsModuleUnlocked(Module.EchoAltar) ||
               IsModuleUnlocked(Module.Leaderboard) ||
               IsModuleUnlocked(Module.Shop) ||
               IsModuleUnlocked(Module.DailyReward) ||
               IsModuleUnlocked(Module.ChallengeMode) ||
               IsModuleUnlocked(Module.ClassicMode);
    }

    [ContextMenu("Log Unlock Status")]
    public void LogUnlockStatus()
    {
        LogHelper.Debug("=== Module Unlock Status ===");
        foreach (Module module in Enum.GetValues(typeof(Module)))
        {
            LogHelper.Debug($"{module}: {IsModuleUnlocked(module)}");
        }
        LogHelper.Debug($"IsAnyPeripheralModuleUnlocked: {IsAnyPeripheralModuleUnlocked()}");
    }

    [ContextMenu("Reset All Unlocks")]
    public void DebugResetAllUnlocks()
    {
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
        LogHelper.Debug("All PlayerPrefs cleared!");
    }
}