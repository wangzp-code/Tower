using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using BioAssembly;

public partial class CompleteGameSystem
{
    public void StartRun(GameMode mode)
    {
        ActiveChallengeModifier = null;
        CurrentScreen = RunScreen.CharacterSelect;
        AutoCombatEnabled = false;
        _autoCombatTimer = 0f;
        LastMessage = GetModeIntro(mode);
        CombatLog.Clear(); LastCombatMessage = "";
        CurrentEnemy = null;
        CurrentFloorState = null;

        PlayerPrefs.DeleteKey("IntroShown_" + mode.ToString());
        PlayerPrefs.Save();

        // 重置所有局内状态
        EvolutionLevel = 0;
        _polStormSteps = 0;
        _consecutiveDeaths = 0;
        StageKills = 0;
        StageTime = 0f;
        BountyTargetId = null;
        BountyTargetName = null;
        _judgmentKillOrder = null;
        _judgmentKillIdx = 0;

        // 清理 softHint 状态（上一局残留的提示要清掉）
        _softHintTime = 0; ActiveSoftHint = ""; ActiveSoftHintTarget = "";

        // 楼层签名
        _floorSignatureMap.Clear();
        CurrentFloorSignature = "";
        FloorSignatureAtkMult = 1f;
        FloorSignatureDefMult = 1f;
        FloorSignatureEpMult = 1f;
        ActiveSignature = null;

        // UI交互状态
        ShowingRouteSelect = false;
        ShowingDeathFormSelect = false;
        ShowingDeathRollback = false;
        ShowingFormReplace = false;
        ShowingFragmentChoice = false;
        ShowingAltar = false;
        ShowingCollapse = false;
        ShowingStoryEvent = false;
        InWaveDefense = false;
        PendingStoryTitle = "";
        PendingStoryText = "";
        LastEndingTitle = "";
        LastEndingText = "";
        PendingRoutes = null;
        PendingRouteDescs = null;
        FormReplaceOptions = null;
        FragmentChoices = null;
        FragmentChoiceDescs = null;
        PendingStageRewards = null;
        _usedAltarIds.Clear();

        // 碎片/技能系统
        SkillFragments.Clear();
        ActiveSkills.Clear();
        PassiveEffects.Clear();
        ShowingSynthConfirm = false;
        PendingSynthTrait = null;
        CurrentFragCandidates = null;
        CurrentFragTraits = null;
        _fragDropCount = 0;
        _nextAtkMult = 1f;
        _nextCrit = false;
        _shieldTurns = 0;
        _dodgeTurns = 0;
        _enemyStunTurns = 0;
        _enemyPoisonTurns = 0;
        _enemyPoisonRate = 0f;
        _enemyBleedRate = 0f;
        _perfectCounterNext = false;
        _decoyActive = false;

        // 污染系统
        PollutionSystem.Instance?.ResetState();

        // ★ 注册内置特质钩子 —— 不调的话所有 trait (暴击/多重攻击/闪避/铁壁/棘甲等) 静默失效
        TraitHooks.InitializeBuiltinHooks(this);

        // 初始化玩家形态属性
        var player = GameManager.Instance.Player;
        if (player != null && !string.IsNullOrEmpty(player.currentFormId))
        {
            LoadForm(player.currentFormId);
            player.formHpMap[player.currentFormId] = player.maxHp;
            player.formMaxHpMap[player.currentFormId] = player.maxHp;
        }

        // ===== FeatureFlag: 根据 GameMode 裁剪玩法复杂度 =====
        // 默认全开，按模式主动关闭高阶玩法
        _featureFlags = FeatureFlag.Possession | FeatureFlag.BioAssembly | FeatureFlag.Resonance
            | FeatureFlag.Altars | FeatureFlag.WaveDefense | FeatureFlag.Bounty | FeatureFlag.Judgment
            | FeatureFlag.FloorSignature | FeatureFlag.StoryEvents | FeatureFlag.BurstMode;

        switch (mode)
        {
            case GameMode.Short:
                //  新手首选（12层约15分钟）：核心玩法+正反馈，关掉高阶抉择/条件奖励/全局modifier
                // 正面共鸣 combo 永远有（FormResonanceSystem 不检查 flag），只关反噬
                _featureFlags = FeatureFlag.Possession | FeatureFlag.BioAssembly
                    | FeatureFlag.StoryEvents | FeatureFlag.BurstMode;
                break;
            case GameMode.Classic:
            case GameMode.Expedition:
            case GameMode.Daily:
            case GameMode.Weekly:
            default:
                // 成熟玩家模式：全开
                break;
        }

        // 渐进解锁合并：玩家通关后在"轻量模式"里也能逐步解锁高阶玩法
        // （默认全开的模式此步无影响，Short 轻量模式生效）
        _featureFlags |= MetaProgressSystem.Instance?.GetUnlockedFeatureFlags() ?? 0;
    }

    public void StartChallengeMode(string type, string seed = "")
    {


        GameMode mode;
        ChallengeModifier mod;
        if (type == "weekly")
        {
            mode = GameMode.Weekly;
            mod = GetThisWeekModifier();
        }
        else if (type == "custom")
        {
            mode = GameMode.Daily;
            int seedHash = string.IsNullOrEmpty(seed) ? UnityEngine.Random.Range(0, 99999) : seed.GetHashCode();
            int idx = Mathf.Abs(seedHash) % DailyModPool.Length;
            mod = DailyModPool[idx];
        }
        else
        {
            mode = GameMode.Daily;
            mod = GetTodayDailyModifier();
        }

        ActiveChallengeModifier = mod;

        GameManager.Instance.CurrentMode = mode;
        GameManager.Instance.MaxFloor = mode == GameMode.Weekly ? 30 : 20;
        GameManager.Instance.CurrentStage = 1;
        GameManager.Instance.ExpeditionData = null;
        GameManager.Instance.CreateNewPlayer();
        GameManager.Instance.CurrentFloor = 1;
        GameManager.Instance.IsNewGame = true;
        GameManager.Instance.ChangeState(GameManager.GameState.Playing);

        string modeLabel = type == "weekly" ? "本周挑战" : "每日挑战";
        StartRun(mode);
        ActiveChallengeModifier = mod;
        string weeklyBonus = type == "weekly" ? "\n 通关额外+100残响" : "";
        LastMessage = $"{modeLabel}开始！{mod.icon} {mod.name}：{mod.desc}{weeklyBonus}";
    }

    public void ResumeRun(GameMode mode)
    {
        AutoCombatEnabled = false;
        _autoCombatTimer = 0f;
        CombatLog.Clear(); LastCombatMessage = "";
        CurrentEnemy = null;

        // ResumeRun 也要清理 softHint
        _softHintTime = 0; ActiveSoftHint = ""; ActiveSoftHintTarget = "";

        // ===== 恢复存档也要正确初始化 FeatureFlag =====
        // （StartRun 做过同样的初始化，ResumeRun 不能跳过——否则 flag 是上一局残留）
        _featureFlags = FeatureFlag.Possession | FeatureFlag.BioAssembly | FeatureFlag.Resonance
            | FeatureFlag.Altars | FeatureFlag.WaveDefense | FeatureFlag.Bounty | FeatureFlag.Judgment
            | FeatureFlag.FloorSignature | FeatureFlag.StoryEvents | FeatureFlag.BurstMode;
        switch (mode)
        {
            case GameMode.Short:
                _featureFlags = FeatureFlag.Possession | FeatureFlag.BioAssembly
                    | FeatureFlag.StoryEvents | FeatureFlag.BurstMode;
                break;
            default: break;
        }
        _featureFlags |= MetaProgressSystem.Instance?.GetUnlockedFeatureFlags() ?? 0;

        AssignFloorSignatures();
        
        if (CurrentFloorState == null)
        {
            LoadSavedFloorState();
            if (CurrentFloorState == null)
            {
                GenerateFloor(GameManager.Instance.CurrentFloor);
            }
        }
        CurrentScreen = RunScreen.Exploration;

        if (mode == GameMode.Short)
        {
            // ★ 恢复存档时沿用上次倒计时, 只有全新开局才重置 900
            ShortModeTimer = _shortTimerRestorePending >= 0f ? _shortTimerRestorePending : 900f;
            ShortModeTimerActive = true;
            _shortTimerRestorePending = -1f;
        }
        else
        {
            ShortModeTimerActive = false;
        }

        // 恢复存档时也初始化新系统
        LegacyManager.Instance?.Initialize();
        LegacyManager.Instance?.SubscribeHooks();
        FormResonanceSystem.Instance?.Initialize();
        CorruptionSkillManager.Instance?.Initialize();
        FloorEventManager.Instance?.Initialize();
        BossAIManager.Instance?.Initialize();

        // 恢复引导阶段
        var saveInfo = SaveSystem.Instance?.GetSaveInfo(0);
        if (saveInfo?.player != null)
        {
            AdvanceTutorialStage(saveInfo.player.tutorialStage);
            SetForceTutorial(saveInfo.player.forceTutorial);

            if (saveInfo.player.tutorialStage < 4)
                TutorialManager.Instance?.NotifyTutorialShown(saveInfo.player.tutorialStage, "restore");
        }

        LastMessage = $"存档已恢复。第 {GameManager.Instance.CurrentFloor} 层。";
        GameManager.Instance.NotifyPlayerStatsChanged();
    }

    public void SelectClass(string classId)
    {
        var classStats = Array.Find(OriginalGameData.ClassBaseStats, s => s.id == classId);
        if (classStats == null)
        {
            classStats = OriginalGameData.ClassBaseStats[0];
        }

        // 防御性：如果 StartRun 没先初始化（极少数独立路径），这里兜底
        if ((int)_featureFlags == 0)
        {
            _featureFlags = FeatureFlag.Possession | FeatureFlag.BioAssembly | FeatureFlag.Resonance
                | FeatureFlag.Altars | FeatureFlag.WaveDefense | FeatureFlag.Bounty | FeatureFlag.Judgment
                | FeatureFlag.FloorSignature | FeatureFlag.StoryEvents | FeatureFlag.BurstMode;
            if (GameManager.Instance != null && GameManager.Instance.CurrentMode == GameMode.Short)
                _featureFlags = FeatureFlag.Possession | FeatureFlag.BioAssembly
                    | FeatureFlag.StoryEvents | FeatureFlag.BurstMode;
            _featureFlags |= MetaProgressSystem.Instance?.GetUnlockedFeatureFlags() ?? 0;
        }

        GameManager.Instance.SetClassBaseStats(classStats.id, classStats.maxHp, classStats.atk, classStats.def, classStats.fogRadius);
        ApplyClassIdentity(classStats.id);
        AssignFloorSignatures();
        GenerateFloor(GameManager.Instance.CurrentFloor);
        CurrentScreen = RunScreen.Exploration;

        // Init run statistics
        var p = GameManager.Instance.Player;
        p.runStartTime = Time.time;
        p.maxPollutionReached = 0f;
        p.longestFormId = "human";
        p.longestFormDuration = 0f;
        p.currentFormStartTime = Time.time;
        p.runNumber++;

        TutorialStage = 0;
        ForceTutorial = true;
        _shownTutorials.Clear();       // 本局已显示的（跨 run 重置）
        _shownSoftHints.Clear();
        // ★ 保留持久化标记 — 跨 run 不重置, 已引导过的步骤永远不再出现
        // _persistentShownTutorials / _persistentShownSoftHints 在 Awake 里 LoadPersistentTutorials 已加载
        _currentTutStepId = "";
        _pendingTutTriggerIds.Clear();
        _tutCheckPending = false;
        CancelInvoke(nameof(DelayedTutorialCheck));
        _consecutiveDeaths = 0;

        // ★ 让 TutorialManager 也恢复持久化进度
        TutorialManager.Instance?.LoadTutorialProgress();

        // ★ 仅检查是否所有必需步骤都完成（用于 SkipTutorial），不推进 stage / 不关 ForceTutorial
        // ForceTutorial=true + TutorialStage=0 → Floor 1 强制先打鼠再附身狗的逻辑原样保留
        CheckPersistentTutorialCompletion();

        // 先执行第一个教程的检查
        CheckTutorial("move");

        if (GameManager.Instance.CurrentMode == GameMode.Short)
        {
            // ★ 恢复存档时沿用上次倒计时, 只有全新开局才重置 900
            ShortModeTimer = _shortTimerRestorePending >= 0f ? _shortTimerRestorePending : 900f;
            ShortModeTimerActive = true;
            _shortTimerRestorePending = -1f;
        }
        else
        {
            ShortModeTimerActive = false;
        }

        // 初始化新系统
        LegacyManager.Instance?.Initialize();
        LegacyManager.Instance?.CheckUnlockConditions();
        LegacyManager.Instance?.SubscribeHooks();
        FormResonanceSystem.Instance?.Initialize();
        CorruptionSkillManager.Instance?.Initialize();
        FloorEventManager.Instance?.Initialize();
        FloorEventManager.Instance?.OnNewRun();
        BossAIManager.Instance?.Initialize();
        EventBus.Emit(EventTypes.RunStart);

        LastMessage = $"{GetClassName(classStats.id)} 已接入。第 {GameManager.Instance.CurrentFloor} 层开始。";
        GameManager.Instance.NotifyPlayerStatsChanged();

        bool introShown = PlayerPrefs.GetInt("IntroShown_" + GameManager.Instance.CurrentMode, 0) == 1;
        if (!introShown)
        {
            LogHelper.Debug($"[Intro] Triggering intro dialogue for mode: {GameManager.Instance.CurrentMode}");
            StartIntroDialogue();
        }
        else
        {
            LogHelper.Debug($"[Intro] Already shown for mode: {GameManager.Instance.CurrentMode}, skipping.");
        }
    }

}