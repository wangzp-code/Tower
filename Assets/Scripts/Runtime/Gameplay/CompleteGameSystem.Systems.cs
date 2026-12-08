using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using BioAssembly;

public partial class CompleteGameSystem
{
    #region Altar System
    public void ReturnToAnchor(int floor, int consecutiveDeaths = 0)
    {
        GameManager.Instance.CurrentFloor = floor;
        GenerateFloor(floor);
        CurrentScreen = RunScreen.Exploration;
        var p = GameManager.Instance.Player;
        // JS: 回滚后最低30%HP
        p.hp = Mathf.Max(1, Mathf.FloorToInt(p.maxHp * 0.3f));
        // JS: 连续死亡>=3次时额外强化
        if (consecutiveDeaths >= 3)
        {
            p.hp = p.maxHp;
            p.attack += Mathf.FloorToInt(p.attack * 0.2f);
            p.defense += Mathf.FloorToInt(p.defense * 0.2f);
            AddCombatLog("记忆共鸣强化: HP回满, ATK/防御+20%");
        }
        AddCombatLog($"⏪ 返回至锚点 F{floor}");
        GameManager.Instance.NotifyPlayerStatsChanged();
    }

    public void TriggerAltarIfAvailable()
    {
        if (ShowingAltar || ShowingCollapse) return;
        if (!StageGateUnlocked(StageGates.Altar)) return;   // ★ 投放节奏: 第 3 轮解锁祭坛
        var available = new List<AltarData.AltarPair>();
        foreach (var pair in AltarData.Pairs)
        {
            if (!_usedAltarIds.Contains(pair.id))
                available.Add(pair);
        }
        if (available.Count == 0) return;

        PendingAltar = available[UnityEngine.Random.Range(0, available.Count)];
        ShowingAltar = true;
        // ★ vNext 埋点: 祭坛出现 — 追踪祭坛触发频率
        EventBus.Emit(EventTypes.AltarPresented, PendingAltar.id);
        if (!_shownSoftHints.Contains("hint_altar")) { _shownSoftHints.Add("hint_altar"); AddCombatLog("<color=#ffcc00>◆ 祭坛抉择：两个选项各有利弊，选择影响本局走向</color>"); }
        LastMessage = $"祭坛出现: {PendingAltar.aggressiveName} 或 {PendingAltar.conservativeName}";
    }

    public void ChooseAltar(bool aggressive)
    {
        if (PendingAltar == null) return;
        _usedAltarIds.Add(PendingAltar.id);

        // ★ vNext 埋点: 祭坛选择结果 — 追踪激进 vs 保守的选择比例 (判断哪边设计更好)
        EventBus.Emit(EventTypes.AltarChosen, aggressive, PendingAltar.id);

        if (aggressive)
        {
            PendingAltar.applyAggressive?.Invoke(GameManager.Instance.Player);
            LastMessage = $"你选择了: {PendingAltar.aggressiveName}";
        }
        else
        {
            PendingAltar.applyConservative?.Invoke(GameManager.Instance.Player);
            LastMessage = $"你选择了: {PendingAltar.conservativeName}";
        }

        ShowingAltar = false;
        PendingAltar = null;
        GameManager.Instance.NotifyPlayerStatsChanged();
    }
    #endregion

    #region Route System
    public void SelectRoute(int index)
    {
        ShowingRouteSelect = false;
        LastMessage = $"选择了路线: {PendingRoutes[index]}";
        GameManager.Instance.NotifyPlayerStatsChanged();
    }
    #endregion

    #region Wave Defense
    public void StartWaveDefense()
    {
        InWaveDefense = true;
        WaveNumber = 1;
        int zone = CurrentFloorState != null ? CurrentFloorState.zone : 1;
        WaveMonstersRemaining = 3 + zone / 2;
        SpawnWaveMonster();
        LastMessage = $"波次防御开始！第 {WaveNumber}/3 波，{WaveMonstersRemaining} 只敌人。";
    }

    private void SpawnWaveMonster()
    {
        int zone = CurrentFloorState != null ? CurrentFloorState.zone : 1;
        int floor = GameManager.Instance.CurrentFloor;
        CurrentEnemy = CreateMonsterForFloor(zone, floor, false);
        CurrentScreen = RunScreen.Combat;
        AudioManager.Instance?.DuckBGM(0.3f);
        GameManager.Instance.ResetCombatCounters();
        GameManager.Instance.ChangeState(GameManager.GameState.Combat);
        AddCombatLog($"波次 {WaveNumber}: {CurrentEnemy.name} 出现。剩余 {WaveMonstersRemaining}。");
    }

    public void OnWaveMonsterDefeated()
    {
        WaveMonstersRemaining--;
        if (WaveMonstersRemaining <= 0)
        {
            WaveNumber++;
            if (WaveNumber > 3)
            {
                InWaveDefense = false;
                CurrentScreen = RunScreen.Exploration;
                GameManager.Instance.EndCombat(true);
                LastMessage = "所有波次已清除！楼梯解锁。";
                return;
            }
            int zone = CurrentFloorState != null ? CurrentFloorState.zone : 1;
            WaveMonstersRemaining = 3 + zone / 2;
            LastMessage = $"第 {WaveNumber}/3 波开始。";
        }
        SpawnWaveMonster();
    }
    #endregion

    #region Floor Signatures
    // 原版逻辑：游戏开始时一次性预分配签名到楼层（Short模式不出签名）
    private void AssignFloorSignatures()
    {
        _floorSignatureMap.Clear();

        // Short 模式不出签名，没有 FloorSignature 特性也不出
        if (!HasFeature(FeatureFlag.FloorSignature)) return;
        if (GameManager.Instance.CurrentMode == GameMode.Short) return;

        int maxFloor = GameManager.Instance.MaxFloor;

        // 签名池洗牌
        var sigIds = new List<string>();
        foreach (var s in FloorSignatureData.Signatures)
            sigIds.Add(s.id);
        for (int i = sigIds.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            var tmp = sigIds[i]; sigIds[i] = sigIds[j]; sigIds[j] = tmp;
        }

        // 可用楼层池：F2~maxFloor-1，排除10的倍数(Boss层)
        var floors = new List<int>();
        for (int f = 2; f <= maxFloor - 1; f++)
        {
            if (f % 10 != 0) floors.Add(f);
        }
        for (int i = floors.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            int tmp = floors[i]; floors[i] = floors[j]; floors[j] = tmp;
        }

        // 每个签名分配到一个楼层（1:1），需满足 minFloor
        foreach (var sigId in sigIds)
        {
            var sig = System.Array.Find(FloorSignatureData.Signatures, s => s.id == sigId);
            if (sig == null) continue;

            bool assigned = false;
            for (int j = 0; j < floors.Count; j++)
            {
                if (sig.minFloor <= 0 || floors[j] >= sig.minFloor)
                {
                    _floorSignatureMap[floors[j]] = sigId;
                    floors.RemoveAt(j);
                    assigned = true;
                    break;
                }
            }
        }
    }

    private void ApplyFloorSignature()
    {
        ClearFloorSignature();

        int floor = GameManager.Instance.CurrentFloor;
        if (!_floorSignatureMap.TryGetValue(floor, out string sigId)) return;

        var sig = System.Array.Find(FloorSignatureData.Signatures, s => s.id == sigId);
        if (sig == null) return;

        ActiveSignature = sig;
        CurrentFloorSignature = sig.name;
        FloorSignatureAtkMult = 1f;
        FloorSignatureDefMult = 1f;
        FloorSignatureEpMult = sig.epMult > 0 ? sig.epMult : 1f;

        AddCombatLog($"{sig.icon} 楼层签名: {sig.name} — {sig.desc}");
    }

    private void ClearFloorSignature()
    {
        ActiveSignature = null;
        CurrentFloorSignature = "";
        FloorSignatureAtkMult = 1f;
        FloorSignatureDefMult = 1f;
        FloorSignatureEpMult = 1f;
        BountyTargetId = null;
        BountyTargetName = null;
        _judgmentKillOrder = null;
        _judgmentKillIdx = 0;
        _polStormSteps = 0;
    }
    #endregion

    #region Tutorial
    private void OnTutorialStageUp(int stage)
    {
        AdvanceTutorialStage(stage);
    }
    #endregion

    #region Story Events
    public bool ShowingStoryEvent { get; private set; }
    public string CurrentStoryEventTitle { get; private set; }
    public string CurrentStoryEventText { get; private set; }

    public void ShowStoryEvent(string title, string text)
    {
        ShowingStoryEvent = true;
        CurrentStoryEventTitle = title;
        CurrentStoryEventText = text;
    }

    public void DismissStoryEvent()
    {
        ShowingStoryEvent = false;
    }

    public void StartIntroDialogue()
    {
        var intro = StorySystem.Instance?.GetIntroScript();
        if (intro == null || intro.Count == 0)
        {
            LogHelper.Error("[Intro] GetIntroScript returned null or empty!");
            return;
        }

        LogHelper.Debug($"[Intro] Starting intro dialogue, {intro.Count} lines total.");
        StorySystem.Instance.introCurrentIndex = 0;
        StorySystem.Instance.introPlaying = true;
        ShowingStoryEvent = true;
        ShowIntroLine(0);
    }

    public void AdvanceIntroDialogue()
    {
        var ss = StorySystem.Instance;
        if (ss == null || !ss.introPlaying) return;

        ss.introCurrentIndex++;
        var intro = ss.introLines;

        LogHelper.Debug($"[Intro] Advancing to line {ss.introCurrentIndex}/{intro.Count}");

        if (ss.introCurrentIndex >= intro.Count)
        {
            ss.introPlaying = false;
            ShowingStoryEvent = false;
            PlayerPrefs.SetInt("IntroShown_" + GameManager.Instance.CurrentMode, 1);
            PlayerPrefs.Save();
            LogHelper.Debug("[Intro] Intro complete. PlayerPrefs saved.");
            return;
        }

        ShowIntroLine(ss.introCurrentIndex);
    }

    void ShowIntroLine(int index)
    {
        var ss = StorySystem.Instance;
        if (ss == null || index < 0 || index >= ss.introLines.Count) return;

        var line = ss.introLines[index];
        CurrentStoryEventTitle = line.speaker;
        CurrentStoryEventText = line.text;
        ShowingStoryEvent = true;
        LogHelper.Debug($"[Intro] Line {index}: [{line.speaker}] {line.text}");
    }

    public bool IsIntroPlaying() => StorySystem.Instance?.introPlaying ?? false;

    #region Fragment Choice System
    // 碎片系统完整实现在 FragmentSystem.cs (partial class)
    #endregion
    #endregion

    #region Collapse System
    public void TriggerCollapseIfAvailable()
    {
        if (ShowingAltar || ShowingCollapse) return;
        if (!StageGateUnlocked(StageGates.Collapse)) return;   // ★ 投放节奏: 第 4 轮解锁坍塌事件
        ShowingCollapse = true;
        LastMessage = "警告：崩溃区域！";
    }

    public void ChooseCollapse(bool escape)
    {
        ShowingCollapse = false;
        if (escape)
        {
            LastMessage = "逃离崩溃区域！";
        }
        else
        {
            int damage = Mathf.RoundToInt(GameManager.Instance.Player.maxHp * 0.3f);
            GameManager.Instance.Player.hp = Mathf.Max(0, GameManager.Instance.Player.hp - damage);
            LastMessage = $"被崩溃吞噬！受到 {damage} 点伤害。";
        }
        GameManager.Instance.NotifyPlayerStatsChanged();
    }
    #endregion

    #region Helpers
    private string GetClassName(string classId)
    {
        switch (classId)
        {
            case "parasite": return "寄生体";
            case "swarm": return "虫群";
            case "hunter": return "猎手";
            case "blood": return "血裔";
            default: return classId;
        }
    }

    private string GetModeIntro(GameMode mode)
    {
        int maxF = GameManager.Instance.MaxFloor;
        switch (mode)
        {
            case GameMode.Classic: return $"宿命轮回开始。{maxF}层挑战。";
            case GameMode.Short: return $"暗影穿行开始。{maxF}层挑战。";
            case GameMode.Expedition: return $"远征模式开始。{maxF}层挑战。";
            default: return "游戏开始。";
        }
    }

    private float GetFloorAdvancePollutionDecay()
    {
        if (GameManager.Instance.CurrentMode == GameMode.Expedition)
        {
            return 5f;
        }
        return 0f;
    }

    private void ApplyClassIdentity(string classId)
    {
        var player = GameManager.Instance.Player;
        // 原版：初始形态是人类(human)，基础属性来自classBaseStats
        player.currentFormId = "human";
        if (!player.ownedForms.Contains("human"))
            player.ownedForms.Insert(0, "human");
        PollutionSystem.Instance?.SetPollutionTo(0f);
        // 职业起点污染差异化：让污染系统从开局就有职业特色
        // blood: 血族天生与污染共鸣 +15, swarm: 虫群集体意识 +5, 其他 0
        switch (classId)
        {
            case "blood": PollutionSystem.Instance?.GainPollution(15f); break;
            case "swarm": PollutionSystem.Instance?.GainPollution(5f); break;
        }
        player.gold = 0;
        player.evolutionPoints = 0;
        player.fragments = 0;
        player.formSlots = 3;
        player.collapseResistCharges = 0;
        player.deathReviveCharges = 0;
        player.noDeathRun = true;
        player.possessionCountThisRun = 0;
        player.totalKillsThisRun = 0;
        player.monstersKilled = 0;
        player.totalDamageDealt = 0;
        player.maxPollutionReached = 0f;
        player.formBondCounts.Clear();
        player.seenMonsterTypes.Clear();
        player.equippedFragments.Clear();

        _firstPossession = true;
        _resonanceTriggersThisRun.Clear();
        _maxDamageThisRun = 0;
        _maxDamageComboThisRun = "";
    }

    public bool HasEvolutionPassive(string classId, int level)
    {
        if (EvolutionLevel < level) return false;
        var player = GameManager.Instance.Player;
        return player.selectedClass == classId;
    }

    public void UseUltimate()
    {
        if (CurrentScreen != RunScreen.Combat || CurrentEnemy == null) return;
        if (_ultCooldown > 0)
        {
            AddCombatLog($"终极技能冷却中（还需 {_ultCooldown} 场战斗）");
            return;
        }
        if (_isCombatActionBusy) { LogHelper.Warn("[UseUltimate]  _isCombatActionBusy=true, 跳过"); return; }
        StartCoroutine(UseUltimateCo());
    }

    System.Collections.IEnumerator UseUltimateCo()
    {
        _isCombatActionBusy = true;
        bool _resetDone = false;
        try
        {
        var player = GameManager.Instance.Player;

        switch (player.selectedClass)
        {
            case "titan":
                // 基于 baseMaxHp 的固定增量，而非当前值的乘法 (避免指数爆炸)
                int hpBonus = Mathf.RoundToInt(player.baseMaxHp * 0.3f);
                player.maxHp += hpBonus;
                player.hp += 20;
                player.attack += 8;
                player.defense += 8;
                AddCombatLog($"泰坦之怒！HP+{hpBonus} 攻击+8 防御+8");
                break;
            case "ghost":
                int burstDmg = player.attack * 5;
                CurrentEnemy.hp = Mathf.Max(0, CurrentEnemy.hp - burstDmg);
                AddCombatLog($"虚空行者！暴击×5 造成{burstDmg}伤害");
                DamageNumberPool.Instance?.SpawnDamage(burstDmg, true);
                break;
            case "swarm":
                int clones = Mathf.Max(1, Mathf.FloorToInt(player.pollution / 10f));
                int cloneDmg = Mathf.RoundToInt(player.attack * 0.8f) * clones;
                CurrentEnemy.hp = Mathf.Max(0, CurrentEnemy.hp - cloneDmg);
                AddCombatLog($"虫群之心！{clones}分身 造成{cloneDmg}伤害");
                DamageNumberPool.Instance?.SpawnDamage(cloneDmg, true);
                break;
            case "blood":
                int heal = Mathf.RoundToInt(player.maxHp * 0.5f);
                player.hp = Mathf.Min(player.maxHp, player.hp + heal);
                player.attack = Mathf.RoundToInt(player.attack * 1.5f);
                AddCombatLog($"血月狂宴！ATK×1.5 回复{heal}HP");
                break;
            case "mech":
                int shieldDmg = Mathf.RoundToInt(player.pollution * 2f);
                CurrentEnemy.hp = Mathf.Max(0, CurrentEnemy.hp - shieldDmg);
                player.defense += 10;
                PollutionSystem.Instance?.SetPollutionTo(0f);
                AddCombatLog($"过载核心！AOE{shieldDmg}伤害 防御+10 污染清零");
                DamageNumberPool.Instance?.SpawnDamage(shieldDmg, true);
                break;
        }

        ScreenEffectsManager.Instance?.FlashCrit();
        GameManager.Instance.NotifyPlayerStatsChanged();

        // 设置冷却 (原版: titan/ghost/swarm/blood=3, mech=4)
        _ultCooldown = player.selectedClass == "mech" ? 4 : 3;

        // 等 0.5s 让终极技飘字/闪光播完, 再进击败流程
        yield return new WaitForSeconds(0.5f);
        _resetDone = true;
        _isCombatActionBusy = false;

        if (CurrentEnemy != null && CurrentEnemy.hp <= 0)
        {
            yield return OnEnemyDefeatedCo(false);
        }
        }
        finally
        {
            if (!_resetDone && _isCombatActionBusy) { LogHelper.Warn("[UseUltimateCo] 协程异常退出！强制清锁"); _isCombatActionBusy = false; }
        }
    }

    public void ReturnToMenu()
    {
        CurrentScreen = RunScreen.MainMenu;
        CurrentFloorState = null;
        CurrentEnemy = null;
        AutoCombatEnabled = false;
        ShowingAltar = false;
        ShowingCollapse = false;
        ShowingRouteSelect = false;
        ShowingDeathFormSelect = false;
        ShowingDeathRollback = false;
        ShowingFormReplace = false;
        ShowingStoryEvent = false;
        InWaveDefense = false;
        EvolutionLevel = 0;
        _usedAltarIds.Clear();
        CombatLog.Clear();
        LastCombatMessage = "";
        LastMessage = "";
        GameManager.Instance.ChangeState(GameManager.GameState.MainMenu);
    }

    public void ShowModeSelect()
    {
        CurrentScreen = RunScreen.CharacterSelect;
    }

    public void ResolveCollapse(int index)
    {
        ChooseCollapse(index == 0);
    }

    public void SelectDeathFormByFormId(string formId)
    {
        ShowingDeathFormSelect = false;

        var player = GameManager.Instance.Player;

        // 检查目标形态是否为死亡状态
        int idx = player.ownedForms.IndexOf(formId);
        if (idx < 0 || idx >= player.deadForms.Count || player.deadForms[idx])
        {
            AddCombatLog($"<color=#ff4444>形态 {GetDisplayName(formId)} 已死亡，无法切换！</color>");
            return;
        }

        // 保存旧形态ID（必须在LoadForm之前，因为LoadForm会修改currentFormId）
        string oldFormId = player.currentFormId;

        // 保存当前（濒死）形态HP到formHpMap，避免死亡丢失血量数据
        player.formHpMap[oldFormId] = player.hp;
        player.formMaxHpMap[oldFormId] = player.maxHp;

        // 使用LoadForm计算属性（与PlayerSwitchForm保持一致）
        bool loadSuccess = LoadForm(formId);
        if (!loadSuccess)
        {
            AddCombatLog($"<color=#ff4444>无法加载形态 {formId}！</color>");
            return;
        }

        player.currentFormStartTime = Time.time;

        // 熟练度加成（按比例增加HP）
        float prof = FormResonanceSystem.Instance?.GetProficiencyBonus(formId) ?? 0;
        if (prof > 0)
        {
            player.attack = Mathf.CeilToInt(player.attack * (1f + prof));
            player.defense = Mathf.CeilToInt(player.defense * (1f + prof));
            player.maxHp = Mathf.CeilToInt(player.maxHp * (1f + prof));
            player.hp = Mathf.RoundToInt(player.hp * (1f + prof));
        }

        // 共鸣加成（按比例增加HP）
        ApplyResonanceBonuses(formId);

        // 恢复目标形态的独立HP（在所有加成应用之后）
        if (player.formHpMap.TryGetValue(formId, out int savedHp))
        {
            if (player.formMaxHpMap.TryGetValue(formId, out int savedMaxHp) && savedMaxHp > 0)
            {
                float hpRatio = (float)savedHp / savedMaxHp;
                int restoredHp = Mathf.RoundToInt(player.maxHp * hpRatio);
                player.hp = Mathf.Clamp(restoredHp, 1, player.maxHp);
            }
            else
            {
                player.hp = Mathf.Clamp(savedHp, 1, player.maxHp);
            }
        }
        else
        {
            player.hp = player.maxHp;
        }

        // 共鸣效果处理
        FormResonanceSystem.Instance?.OnFormSwitch(oldFormId, formId);
        player.switchShieldTurns = FormResonanceSystem.Instance?.HasActiveEffect("shield") == true ? 1 : 0;

        // ===== 战斗状态清理（濒死转移后可能残留死敌/锁） =====
        _isCombatActionBusy = false;  // 强制清防重入锁，防止上一场协程异常后卡死

        if (CurrentEnemy != null && CurrentEnemy.hp <= 0)
        {
            // 敌人已死亡（边打边死的边界条件：打死敌人同时自己也挂了）
            AddCombatLog($"<color=#ff8800>敌人 {CurrentEnemy.name} 已死亡，战斗结束</color>");
            CurrentEnemy = null;
            CurrentScreen = RunScreen.Exploration;
            AudioManager.Instance?.RestoreBGM(0.3f);
            GameManager.Instance.ChangeState(GameManager.GameState.Playing);
        }
        else if (CurrentEnemy == null)
        {
            // 没有当前敌人（死亡发生在探索阶段），回到探索
            CurrentScreen = RunScreen.Exploration;
            GameManager.Instance.ChangeState(GameManager.GameState.Playing);
        }
        // else: CurrentEnemy 存活，正常回到 Combat 继续

        // Back to combat (only if enemy alive; otherwise above already set Exploration)
        if (CurrentEnemy != null && CurrentEnemy.hp > 0)
        {
            CurrentScreen = RunScreen.Combat;
            AudioManager.Instance?.DuckBGM(0.3f);
        }

        AddCombatLog($"濒死转移！→{GetDisplayName(formId)} HP:{player.hp}/{player.maxHp} ATK:{player.attack} DEF:{player.defense}");
        GameManager.Instance.NotifyPlayerStatsChanged();
    }

    public void SelectDeathForm(int index)
    {
        ShowingDeathFormSelect = false;
        
        var player = GameManager.Instance.Player;
        
        // index = -1 表示没有可用形态，游戏结束
        if (index < 0 || index >= player.ownedForms.Count)
        {
            GameManager.Instance.ChangeState(GameManager.GameState.GameOver);
            TriggerDeathReport();
            return;
        }
        
        // 获取选中的形态ID（跳过当前形态）
        string selectedFormId = "";
        int count = 0;
        foreach (var formId in player.ownedForms)
        {
            if (formId == player.currentFormId) continue;
            if (count == index)
            {
                selectedFormId = formId;
                break;
            }
            count++;
        }
        
        if (!string.IsNullOrEmpty(selectedFormId))
        {
            SelectDeathFormByFormId(selectedFormId);
        }
        else
        {
            GameManager.Instance.ChangeState(GameManager.GameState.GameOver);
            TriggerDeathReport();
        }
    }

    public string GetResonanceLevelName(int level)
    {
        switch (level)
        {
            case 1: return "陌生";
            case 2: return "熟悉";
            case 3: return "共鸣";
            case 4: return "同步";
            case 5: return "融合";
            default: return "未知";
        }
    }
    
    public int GetFormResonanceLevel(string formId)
    {
        var player = GameManager.Instance.Player;
        if (player.formResonanceLevels.TryGetValue(formId, out int level))
        {
            return level;
        }
        return 1;
    }
    
    public void AddFormResonance(string formId)
    {
        var player = GameManager.Instance.Player;
        if (!player.formResonanceLevels.TryGetValue(formId, out int level))
        {
            level = 1;
        }
        level = Mathf.Min(level + 1, 5);
        player.formResonanceLevels[formId] = level;
        AddCombatLog($"★ {formId} 共鸣等级提升至 {GetResonanceLevelName(level)}");
    }
    
    public float GetResonanceAttackBonus(string formId)
    {
        int level = GetFormResonanceLevel(formId);
        switch (level)
        {
            case 2: return 1.05f;
            case 3: return 1.10f;
            case 4: return 1.15f;
            case 5: return 1.25f;
            default: return 1.0f;
        }
    }
    
    public float GetResonanceDefenseBonus(string formId)
    {
        int level = GetFormResonanceLevel(formId);
        switch (level)
        {
            case 2: return 1.05f;
            case 3: return 1.10f;
            case 4: return 1.15f;
            case 5: return 1.25f;
            default: return 1.0f;
        }
    }
    
    public float GetResonancePossessBonus(string formId)
    {
        int level = GetFormResonanceLevel(formId);
        switch (level)
        {
            case 3: return 0.05f;
            case 4: return 0.10f;
            case 5: return 0.15f;
            default: return 0f;
        }
    }

    public float CalculatePossessChance(MonsterRuntime enemy)
    {
        if (enemy == null) return 0f;
        // 原版公式: 0.4 * hpFactor - defResist + possessionBonus
        float hpRatio = enemy.maxHp > 0 ? (float)enemy.hp / enemy.maxHp : 0.5f;
        float hpFactor = Mathf.Max(0f, 1f - hpRatio * 0.6f);
        float defResist = Mathf.Min(0.15f, enemy.def * 0.005f);
        float sigPossBonus = ActiveSignature != null ? ActiveSignature.possessBonus : 0f;
        float rate = 0.4f * hpFactor - defResist + GameManager.Instance.Player.possessionBonus + sigPossBonus;
        return Mathf.Clamp(rate, 0.01f, 0.95f);
    }

    public int GetFormBond(string id)
    {
        return GetFormResonanceLevel(id);
    }

    public int GetBondLevel(string id)
    {
        return GetFormResonanceLevel(id);
    }

    public float GetExploreProgress()
    {
        if (CurrentFloorState == null) return 0f;
        return 0.5f;
    }

    public EvolutionData.EvolutionNode GetNextEvolutionNode()
    {
        return new EvolutionData.EvolutionNode { level = EvolutionLevel + 1, name = "进化", epCost = GetEvolutionCost(), description = "提升进化等级" };
    }

    public void TriggerGameOver()
    {
        GameManager.Instance.GameOver();
    }

    public void NotifyDeathChoice(List<string> availableForms)
    {
        ShowingDeathFormSelect = true;
    }

    public string GetDisplayName(string formId)
    {
        if (string.IsNullOrEmpty(formId) || formId == "human") return "基础形态";
        // Check standard definitions
        var def = GameDataImporter.MonsterDefinitions.FirstOrDefault(m => m.id == formId);
        if (!string.IsNullOrEmpty(def.id)) return def.name;
        // Check if it's a tutorial/custom monster - look up in current floor actions
        if (CurrentFloorState != null)
        {
            foreach (var kvp in CurrentFloorState.actions)
            {
                if (kvp.Value.monster != null && kvp.Value.monster.id == formId)
                    return kvp.Value.monster.name;
            }
        }
        // Check current enemy
        if (CurrentEnemy != null && CurrentEnemy.id == formId)
            return CurrentEnemy.name;
        return formId;
    }

    public string GetBondLevelName(string formId)
    {
        int level = GetFormResonanceLevel(formId);
        return GetResonanceLevelName(level);
    }
    #endregion

    public string GetExploreCellGlyph(int x, int y)
    {
        if (CurrentFloorState == null) return " ";
        if (CurrentFloorState.discovered == null || CurrentFloorState.walkable == null) return " ";
        if (x < 0 || x >= MapSize || y < 0 || y >= MapSize) return " ";
        var pos = new Vector2Int(x, y);
        if (!CurrentFloorState.discovered[y, x]) return "·";
        if (CurrentFloorState.playerPos == pos) return "你";
        if (CurrentFloorState.exitPos == pos) return "⇧";
        if (!CurrentFloorState.walkable[y, x]) return "█";
        if (CurrentFloorState.actions != null && CurrentFloorState.actions.TryGetValue(pos, out var action) && !action.consumed)
        {
            switch (action.type)
            {
                case ExploreActionType.Monster: return action.monster != null && action.monster.isBoss ? "王" : "敌";
                case ExploreActionType.Event: return "事";
                case ExploreActionType.Fragment: return "◆";
                default: return "□";
            }
        }
        return "□";
    }
}

[System.Serializable]
public class FloorRuntime
{
    public int floor;
    public int zone;
    public bool[,] discovered;
    public bool[,] walkable;
    public Vector2Int playerPos;
    public Vector2Int exitPos;
    public Dictionary<Vector2Int, ExploreAction> actions;
    public Dictionary<Vector2Int, MapDecoration> decorations;
    public int stepsTaken;
}

public enum DecorationType
{
    River,
    Mountain,
    Crystal,
    Fungus,
    Bioluminescence,
    BrokenMachine,
    ToxicPuddle,
    Growth,
    Hologram
}

public class MapDecoration
{
    public DecorationType type;
    public string icon;
    public Color color;
    public bool isAnimated;
    public float animationSpeed;
}

[System.Serializable]
public class ExploreAction
{
    public ExploreActionType type;
    public string title;
    public string description;
    public MonsterRuntime monster;
    public bool consumed;
}

public enum ExploreActionType
{
    Monster,
    Event,
    Shop,
    Fragment
}

public enum MonsterIntentType
{
    attack,
    heavy,
    buff,
    heal,
    charge,
    explode
}

[System.Serializable]
public class MonsterIntent
{
    public MonsterIntentType type;
    public float buffAmt;
    public float healAmt;
    public float mult;
}

[System.Serializable]
public class MonsterRuntime
{
    public string id;
    public string name;
    public int hp;
    public int maxHp;
    public int atk;
    public int def;
    public int zone;
    public bool isBoss;
    public string[] traits;
    public string[] axes;
    public Color color;
    public float possessBaseChance;
    public int phaseIndex;
    public string ability;
    
    // 意图系统相关字段
    public MonsterIntent _intent;
    public float _intentAtkBuff;
    public bool _stunned;
    public int _netStunTurns;
    public bool _ambush;
    public bool _elite;
    public bool _possessWindowUsed;
    public bool _breakWindowDone;
    
    // 特性状态字段
    public bool hasExplodeWarned;
    public bool hasRevived;
    public bool hasBleedApplied;
    public bool isElite;
    
    // 状态效果
    public float _atkDebuff;
    public int _atkDebuffTurns;
    public int _corrodeApplied;
    
    // AI相关字段
    public MonsterAIType aiType;
    public int homeX;
    public int homeY;
    public int x;
    public int y;
    public int prevX;
    public int prevY;
    public int alertLevel;
    public int alertDecay;
    public int lastSeenX;
    public int lastSeenY;
    public int detectRange;
    public int fleeImmunity;
    public int[] lastDir;
    public bool hasInitializedAI;
    public bool isPossessed;
    public bool isAmbush;
    public bool isTutorialPinned;
    public bool stairGuard;
    
    // 检查是否拥有指定特性
    public bool HasTrait(string trait)
    {
        if (traits == null) return false;
        foreach (var t in traits)
        {
            if (t.Equals(trait, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}