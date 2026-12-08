using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using BioAssembly;

public partial class CompleteGameSystem
{
    public bool StartCombat(MonsterRuntime monster)
    {
        if (monster == null) return false;

        // 新手引导：关卡1必须按顺序进行
        if (ForceTutorial && GameManager.Instance.CurrentFloor == 1)
        {
            if (TutorialStage == 0 && monster.id != "rat" && GameManager.Instance.Player.totalKillsThisRun == 0)
            {
                // 还没攻击过虚弱鼠，先提醒玩家
                LastMessage = "先去攻击那只虚弱实验鼠！了解战斗基础操作";
                AddCombatLog("<color=#ff8c00>⚠ 请先攻击前方的虚弱实验鼠，了解战斗基础操作</color>");
                return false;
            }
            if (TutorialStage == 0 && monster.id != "dog" && GameManager.Instance.Player.totalKillsThisRun > 0)
            {
                // 已攻击过，现在应该去附身看门犬
                LastMessage = "去附身那只看门犬！学习核心机制";
                AddCombatLog("<color=#ff8c00>⚠ 请去附身看门犬，学习核心附身机制</color>");
                return false;
            }
        }

        CombatLog.Clear();
        LastCombatMessage = "";

        // 卡组构筑 + Boss 献祭 + 战斗初始化 — 协程阻塞等待玩家输入
        StartCoroutine(StartCombatFlow(monster));
        return true;
    }

    /// <summary>StartCombat 的阻塞协程 — 卡组构筑 / Boss 献祭真正等玩家确认</summary>
    System.Collections.IEnumerator StartCombatFlow(MonsterRuntime monster)
    {
        // 1. 卡组构筑 (非阻塞即自动跳过)
        var fdb = FormDeckBuilder.Instance;
        if (fdb != null)
        {
            fdb.TryShow(_ => { });
            while (fdb.IsShowing) yield return null;
        }

        CurrentEnemy = monster;

        // 2. Boss 献祭
        if (monster.isBoss && !(ForceTutorial && GameManager.Instance.CurrentFloor == 1))
        {
            var bss = BossSacrificeSystem.Instance;
            if (bss != null)
            {
                bss.TryShow(() => { });
                while (bss.IsShowing) yield return null;
            }
            AudioManager.Instance?.PlaySFX("boss");
            if (monster.isBoss) AudioManager.Instance?.PlayBossBGM();  // ★ Boss 战专属曲切入
            MetaProgressSystem.Instance?.OnMonsterEncounter(monster.id);
        }

        AudioManager.Instance?.PlaySFX(monster.isBoss ? "boss" : "alert");
        if (monster.isBoss) AudioManager.Instance?.PlayBossBGM();  // ★ Boss 战专属曲切入
        MetaProgressSystem.Instance?.OnMonsterEncounter(monster.id);
        
        // 新战斗开始 → 强制重置 formBroken (防御跨战斗残留)
        if (GameManager.Instance.Player != null) GameManager.Instance.Player.formBroken = false;

        // 关键：新战斗强制清防重入锁，避免上一轮战斗协程异常后锁卡死
        _isCombatActionBusy = false;

        CurrentScreen = RunScreen.Combat;
        AudioManager.Instance?.DuckBGM(0.3f);
        GameManager.Instance.ResetCombatCounters();
        GameManager.Instance.ChangeState(GameManager.GameState.Combat);

        EventBus.Emit(EventTypes.CombatStarted);
        CorruptionSkillManager.Instance?.OnCombatStart();

        // 共生双形态尝试激活
        SymbioticFormSystem.Instance?.TryEnterCombat();

        // 进入战斗时强制关闭 move 教程
        if (_currentTutStepId == "move") DismissTutorial("move");
        
        // 看门犬战斗时不显示攻击教程，直接显示附身引导
        if (!(ForceTutorial && GameManager.Instance.CurrentFloor == 1 && 
              TutorialStage == 0 && GameManager.Instance.Player.totalKillsThisRun > 0 && monster.id == "dog"))
        {
            CheckTutorial("combat");
        }
        
        // 重置战斗计数
        _combatRound = 0;
        _attackRounds = 0;
        _comboCount = 0;
        _comboTimer = 0f;

        // 终极技能CD递减
        if (_ultCooldown > 0) _ultCooldown--;

        AddCombatLog($"ATK 遭遇 {monster.name}！(HP:{monster.hp} ATK:{monster.atk} DEF:{monster.def})");

        // 起源故事触发 (30% 概率, 持有 3+ 形态时)
        if (UnityEngine.Random.value < 0.3f)
        {
            OriginStorySystem.Instance?.TryTrigger();
        }
        if (UltReady) CheckTutorial("ultReady");
        
        // 伏击：怪物先手攻击
        if (monster._ambush)
        {
            AddCombatLog($"<color=#ff006e>【伏击！】敌人突袭 — 第1回合你无法反击！</color>");
            _combatRound++;
            EnemyTurn();
        }
        // [生] 器官先攻: 有 FirstStrike 器官时 20% 概率让敌人首回合跳过
        else if (BioAssemblyHelper.FirstStrikeChance() > 0 && UnityEngine.Random.value < BioAssemblyHelper.FirstStrikeChance())
        {
            AddCombatLog($"<color=#66ffcc>[生] 先攻！器官让敌人首回合跳过，你抢占先机！</color>");
            _combatRound++;
            _enemyStunTurns = Mathf.Max(_enemyStunTurns, 1);
        }
        
        // 攻击提示只在第一次战斗时显示（玩家还没有击杀记录时）
        if (GameManager.Instance.Player.totalKillsThisRun > 0)
        {
            MarkSoftHintShown("hint_attack"); // 标记攻击提示已显示，避免重复
        }
        
        // 看门犬战斗时强制显示附身引导
        if (ForceTutorial && GameManager.Instance.CurrentFloor == 1 && 
            TutorialStage == 0 && GameManager.Instance.Player.totalKillsThisRun > 0 && monster.id == "dog")
        {
            ActiveSoftHint = "尝试「附身」获取怪物能力！";
            ActiveSoftHintTarget = "possess";
            _softHintTime = Time.time;
            MarkSoftHintShown("hint_possess");
        }
        else
        {
            CheckSoftHint();
        }
        yield break;
    }

    public void PlayerAttack()
    {
        // 如果不在战斗中但附近有和平区怪物，可以主动攻击 (保持原同步行为)
        if (CurrentEnemy == null && CurrentScreen != RunScreen.Combat && _peacefulMonsterPos.HasValue)
        {
            if (CurrentFloorState.actions.TryGetValue(_peacefulMonsterPos.Value, out var action) 
                && action.type == ExploreActionType.Monster && action.monster != null)
            {
                StartCombat(action.monster);
                _peacefulMonsterPos = null;
                return;
            }
        }

        if (_isCombatActionBusy) { LogHelper.Warn("[PlayerAttack]  _isCombatActionBusy=true, 跳过"); return; }
        StartCoroutine(PlayerAttackCo());
    }

    System.Collections.IEnumerator PlayerAttackCo()
    {
        if (CurrentEnemy == null || CurrentScreen != RunScreen.Combat) yield break;
        // ★ 快照 CurrentEnemy — yield 后属性可能被置 null
        var enemy = CurrentEnemy;
        _isCombatActionBusy = true;
        bool _resetDone = false;
        try
        {

        // 检查是否是看门犬且在教程阶段（只有当玩家还不是看门犬形态时才触发）
        // 只有当看门犬已被攻击过（HP <= 50%）时才提示去附身
        bool isTutorialDog = enemy != null && enemy.id == "dog" && GameManager.Instance.CurrentFloor == 1 && 
                             GameManager.Instance.Player.currentFormId != "dog" && enemy.hp <= enemy.maxHp * 0.5f;
        
        if (isTutorialDog)
        {
            AddCombatLog("<color=#ff0>看门犬已被削弱！尝试附身它！</color>");
            _isCombatActionBusy = false;
            yield break; // 不执行攻击，提示去附身
        }

        _combatRound++;
        _attackRounds++;
        _comboTimer = 2f;
        _comboCount++;

        if (_comboCount == 3 || _comboCount == 5 || _comboCount == 8 || _comboCount == 12 || _comboCount == 20)
        {
            AudioManager.Instance?.PlaySFX("comboUp");
        }

        TutorialManager.Instance?.RecordAction(TutorialAction.Attack);
        TutorialManager.Instance?.RecordCombo(_comboCount);
        DismissSoftHint("attack");

        EventBus.Emit(EventTypes.TurnStart);
        EventBus.Emit(EventTypes.PlayerAttack);

        var player = GameManager.Instance.Player;
        var dmgTags = new System.Collections.Generic.List<string>();

        // 原项目公式：calcPlayerDamage逻辑
        float baseAtk = player.attack + player.attackBonus;

        // 血族被动：血怒（HP<30%时+50%攻击）
        if (player.playerClass == "blood" && player.hp < player.maxHp * 0.3f)
        {
            baseAtk = Mathf.RoundToInt(baseAtk * 1.5f);
            dmgTags.Add("<color=#cc4444>♦血怒</color>");
        }
        
        float finalAtk = baseAtk * FloorSignatureAtkMult;
        // JS original: 护甲特性前3回合 def×2
        int effectiveDef = enemy.def;
        if (HasTrait(CurrentEnemy, "护甲") && _combatRound <= 3)
            effectiveDef *= 2;

        // [生] 器官: 降低敌人 DEF 固定值 + 无视 DEF 比例
        int bioDefReduce = BioAssemblyHelper.DefReduceFlat();
        if (bioDefReduce > 0)
        {
            effectiveDef = Mathf.Max(0, effectiveDef - bioDefReduce);
            dmgTags.Add($"<color=#66ffcc>[生]防御-{bioDefReduce}</color>");
        }
        float bioIgnoreDef = BioAssemblyHelper.IgnoreDefRatio();
        if (bioIgnoreDef > 0)
        {
            int ignore = Mathf.RoundToInt(enemy.def * bioIgnoreDef);
            effectiveDef = Mathf.Max(0, effectiveDef - ignore);
            dmgTags.Add($"<color=#66ffcc>[生]无视{Mathf.RoundToInt(bioIgnoreDef*100)}%DEF</color>");
        }

        int rawDamage = Mathf.Max(1, Mathf.RoundToInt(finalAtk - effectiveDef));

        // 连击加成
        float comboBonus = GetComboBonus();
        int damage = comboBonus > 0 ? Mathf.RoundToInt(rawDamage * (1 + comboBonus)) : rawDamage;
        if (comboBonus > 0) dmgTags.Add($"<color=#ffcc00>连击+{Mathf.RoundToInt(comboBonus*100)}%</color>");

        // 赌徒天堂：伤害 0.5x~2x 随机
        if (ActiveSignature != null && ActiveSignature.randomDmg)
        {
            float rMult = 0.5f + UnityEngine.Random.value * 1.5f;
            damage = Mathf.Max(1, Mathf.RoundToInt(damage * rMult));
        }

        // 脆弱结界：所有伤害×2
        if (ActiveSignature != null && ActiveSignature.dmgMult > 0)
            damage = Mathf.RoundToInt(damage * ActiveSignature.dmgMult);

        // 暴击场：30% 暴击率，暴击伤害×2
        if (ActiveSignature != null && ActiveSignature.critBonus > 0 && UnityEngine.Random.value < ActiveSignature.critBonus)
        {
            damage *= 2;
            AddCombatLog("怒 暴击！");
            AudioManager.Instance?.PlaySFX("crit", 1.2f);
        }

        // 持久战加成：攻击回合超过6回合后，每回合增加怪物最大HP 8%的额外伤害
        if (_attackRounds > 6)
        {
            int overRounds = _attackRounds - 6;
            int bonusDmg = Mathf.RoundToInt(enemy.maxHp * 0.08f * overRounds);
            damage += bonusDmg;
            if (bonusDmg > 0) AddCombatLog($"持久战加成 +{bonusDmg}");
        }

        // 铁壁：10% 完全格挡
        bool ironBlock = false;
        if (damage > 0 && HasTrait(CurrentEnemy, "铁壁") && UnityEngine.Random.value < 0.1f)
        {
            ironBlock = true;
            AddCombatLog($"◆ {enemy.name} 铁壁！完全格挡 -{damage}");
            damage = 0;
        }

        // 职业被动加成
        ClassAbilityData.ApplyPassiveOnAttack(player, ref damage, false);
        // 特质钩子加成
        damage = TraitEffects.ApplyOnPlayerAttack(player.traits?.ToArray(), damage);
        // 构筑轴线协同
        float synergyBonus = BuildAxesData.GetSynergyBonus(enemy.axes, player.selectedClass);
        if (synergyBonus > 0)
        {
            damage = Mathf.RoundToInt(damage * (1f + synergyBonus));
            dmgTags.Add($"<color=#88ddff>轴线+{Mathf.RoundToInt(synergyBonus*100)}%</color>");
        }

        // 遗产Boss伤害加成
        if (enemy.isBoss)
        {
            float bossBonusLegacy = LegacyManager.Instance?.GetActiveLegacyEffectValue("boss_damage_bonus") ?? 0;
            if (bossBonusLegacy > 0)
            {
                damage = Mathf.RoundToInt(damage * (1f + bossBonusLegacy));
                dmgTags.Add($"<color=#ffcc00>★Boss+{Mathf.RoundToInt(bossBonusLegacy*100)}%</color>");
            }
        }

        // 共鸣效果：攻击加成
        float resonanceAtkBoost = FormResonanceSystem.Instance?.GetActiveEffectValue("atk_boost") ?? 0;
        if (resonanceAtkBoost > 0)
        {
            damage = Mathf.RoundToInt(damage * (1f + resonanceAtkBoost));
            dmgTags.Add($"<color=#00ccff>◈共鸣+{Mathf.RoundToInt(resonanceAtkBoost*100)}%</color>");
        }
        // 共鸣效果：无视防御
        float resonanceIgnoreDef = FormResonanceSystem.Instance?.GetActiveEffectValue("ignore_def") ?? 0;
        if (resonanceIgnoreDef > 0)
        {
            int defIgnored = Mathf.RoundToInt(enemy.def * resonanceIgnoreDef);
            damage += defIgnored;
        }
        // 共鸣效果：暴击加成
        float resonanceCritBoost = FormResonanceSystem.Instance?.GetActiveEffectValue("crit_boost") ?? 0;
        if (resonanceCritBoost > 0 && UnityEngine.Random.value < resonanceCritBoost)
        {
            damage *= 2;
            AddCombatLog("<color=#ffcc00>怒 共鸣暴击！</color>");
        }

        // 遗产暴击
        if (player.critRate > 0 && UnityEngine.Random.value < player.critRate)
        {
            damage *= 2;
            dmgTags.Add("<color=#ffcc00>★暴击</color>");
        }

        // 共鸣效果：二连击
        float resonanceDoubleAtk = FormResonanceSystem.Instance?.GetActiveEffectValue("double_attack") ?? 0;
        if (resonanceDoubleAtk > 0)
        {
            int bonusDmg = Mathf.RoundToInt(damage * resonanceDoubleAtk);
            damage += bonusDmg;
            AddCombatLog($"<color=#ffaa44>◈ 二连击 +{bonusDmg}</color>");
        }

        // Soft cap：总倍率超过2.0时超出部分×0.6
        if (rawDamage > 0 && damage > rawDamage * 2)
        {
            damage = Mathf.RoundToInt(rawDamage * 2f + (damage - rawDamage * 2f) * 0.6f);
        }

        // 挑战词条：玩家伤害倍率
        if (ActiveChallengeModifier != null && ActiveChallengeModifier.playerDmgDealtMult > 0f)
            damage = Mathf.RoundToInt(damage * ActiveChallengeModifier.playerDmgDealtMult);

        enemy.hp = Mathf.Max(0, enemy.hp - damage);
        float hitVol = Mathf.Clamp01((float)damage / Mathf.Max(1, enemy.maxHp)) * 0.5f + 0.5f;
        AudioManager.Instance?.PlaySFX("hit", hitVol);
        if (ActiveChallengeModifier != null && ActiveChallengeModifier.thorns && damage > 0)
        {
            int thornsDmg = Mathf.Max(1, Mathf.RoundToInt(damage * 0.2f));
            player.hp = Mathf.Max(1, player.hp - thornsDmg);
            AddCombatLog($"<color=#88aa44>[植] 荆棘反伤 -{thornsDmg}HP</color>");
        }

        // === 共生协同攻击 — 主形态攻击后副形态追加 ===
        if (damage > 0 && enemy.hp > 0)
            SymbioticFormSystem.Instance?.DealSynergyDamage(this);

        // 共鸣效果：毒DOT
        float resonancePoisonDot = FormResonanceSystem.Instance?.GetActiveEffectValue("poison_dot") ?? 0;
        if (resonancePoisonDot > 0 && enemy.hp > 0)
        {
            int poisonDmg = Mathf.CeilToInt(enemy.maxHp * resonancePoisonDot);
            enemy.hp = Mathf.Max(0, enemy.hp - poisonDmg);
            AddCombatLog($"<color=#aa44ff>◈ 毒蚀 -{poisonDmg}HP</color>");
        }

        // 遗产中毒
        if (player.poisonChance > 0 && enemy.hp > 0 && UnityEngine.Random.value < player.poisonChance)
        {
            int poisonDmg = Mathf.Max(1, Mathf.CeilToInt(enemy.maxHp * 0.05f));
            enemy.hp = Mathf.Max(0, enemy.hp - poisonDmg);
            AddCombatLog($"<color=#aa44ff>● 遗产毒素 -{poisonDmg}HP</color>");
        }

        // === [生] 器官被动: 流血/中毒DOT ===
        if (damage > 0 && enemy.hp > 0)
        {
            float bleedChance = BioAssemblyHelper.BleedChance();
            if (bleedChance > 0 && UnityEngine.Random.value < bleedChance)
            {
                enemy.hasBleedApplied = true;
                AddCombatLog($"<color=#ff6666>[生] 流血触发！</color>");
            }
            int poisonFlat = BioAssemblyHelper.PoisonDotFlat();
            if (poisonFlat > 0)
            {
                int pdmg = Mathf.Min(poisonFlat, enemy.hp - 1);
                if (pdmg > 0)
                {
                    enemy.hp -= pdmg;
                    AddCombatLog($"<color=#aa44ff>[生] 器官毒素 -{pdmg}HP</color>");
                }
            }
            // 器官流血DOT (直接伤害, 因为游戏当前没有DOT框架)
            int bleedFlat = BioAssemblyHelper.BleedDot();
            if (bleedFlat > 0)
            {
                int bdmg = Mathf.Min(bleedFlat, enemy.hp - 1);
                if (bdmg > 0)
                {
                    enemy.hp -= bdmg;
                    AddCombatLog($"<color=#ff6666>[生] 流血 -{bdmg}HP</color>");
                }
            }
            // 器官恐惧 (跳过下次攻击)
            float fear = BioAssemblyHelper.FearChance();
            if (fear > 0 && UnityEngine.Random.value < fear)
            {
                AddCombatLog($"<color=#cc66ff>[生] 恐惧！敌人下回合跳过！</color>");
                _enemyStunTurns = Mathf.Max(_enemyStunTurns, 1);
            }
            // 器官蛛网眩晕 (跳过下次攻击)
            float silk = BioAssemblyHelper.SilkStunChance();
            if (silk > 0 && UnityEngine.Random.value < silk)
            {
                AddCombatLog($"<color=#cc99ff>[生] 蛛网眩晕！敌人下回合跳过！</color>");
                _enemyStunTurns = Mathf.Max(_enemyStunTurns, 1);
            }
            // 器官 AOE (对所有敌人伤害)
            if (BioAssemblyHelper.HasAoe())
            {
                AddCombatLog($"<color=#66ffff>[生] AOE 横扫！</color>");
                // 当前只有单敌人, 所以额外+20%伤害
                int aoeBonus = Mathf.RoundToInt(damage * 0.2f);
                damage += aoeBonus;
                enemy.hp = Mathf.Max(0, enemy.hp - aoeBonus);
            }
        }

        // === [生] 器官被动: 额外攻击 (MultiAttack) ===
        int extraAtks = BioAssemblyHelper.ExtraAttackCount();
        for (int e = 0; e < extraAtks && enemy.hp > 0; e++)
        {
            int extraDmg = Mathf.Max(1, Mathf.RoundToInt(damage * 0.6f));
            enemy.hp = Mathf.Max(0, enemy.hp - extraDmg);
            AudioManager.Instance?.PlaySFX("hit", 0.4f);
            DamageNumberPool.Instance?.SpawnDamage(extraDmg, false);
            AddCombatLog($"<color=#ffaa66>[生] 额外攻击! -{extraDmg}HP</color>");
        }

        // === [生] 器官被动: 污染爆发 ===
        if (enemy.hp > 0)
        {
            int pollBurst = BioAssemblyHelper.PollutionBurstDamage(player.pollution);
            if (pollBurst > 0)
            {
                enemy.hp = Mathf.Max(0, enemy.hp - pollBurst);
                AddCombatLog($"<color=#aa66ff>[生] 污染爆发！-{pollBurst}HP</color>");
            }
        }

        // 特效：伤害飘字 + 暴击闪烁 + 屏幕震动
        if (damage > 0)
        {
            DamageNumberPool.Instance?.SpawnDamage(damage, false);
            ScreenEffectsManager.Instance?.Shake(0.05f, 0.08f);
        }

        // 等一帧让飘字/震动开始显示
        yield return null;

        // 统计伤害
        player.totalDamageDealt += damage;

        // 吸血回复
        if (damage > 0 && player.lifesteal > 0)
        {
            float lsMult = player.lifesteal;
            // Blood Lv3+: 高污染时吸血×1.5
            if (player.selectedClass == "blood" && EvolutionLevel >= 3 && player.pollution >= 60f)
                lsMult *= 1.5f;
            // 共鸣效果：满吸血
            float resonanceLS = FormResonanceSystem.Instance?.GetActiveEffectValue("lifesteal_full") ?? 0;
            if (resonanceLS > 0) lsMult += resonanceLS;

            int lsHeal = Mathf.Max(1, Mathf.CeilToInt(damage * lsMult));
            if (ActiveChallengeModifier != null && ActiveChallengeModifier.healMult > 0f)
                lsHeal = Mathf.Max(1, Mathf.RoundToInt(lsHeal * ActiveChallengeModifier.healMult));
            player.hp = Mathf.Min(player.hp + lsHeal, player.maxHp);
            AddCombatLog($"<color=#88ff88>HP 吸血 +{lsHeal}HP</color>");
        }
        else if (damage > 0)
        {
            // 无吸血属性但有共鸣全吸血
            float resonanceLS = FormResonanceSystem.Instance?.GetActiveEffectValue("lifesteal_full") ?? 0;
            if (resonanceLS > 0)
            {
                int lsHeal = Mathf.CeilToInt(damage * resonanceLS);
                player.hp = Mathf.Min(player.hp + lsHeal, player.maxHp);
                AddCombatLog($"<color=#88ff88>◈ 寄生吸取 +{lsHeal}HP</color>");
            }
        }

        // 辐 污染共鸣：50%+ 污染时 15% 概率追加额外伤害
        int resonanceDmg = PollutionPassiveSystem.ApplyResonanceDamage(player.pollution);
        if (resonanceDmg > 0 && enemy.hp > 0)
        {
            enemy.hp = Mathf.Max(0, enemy.hp - resonanceDmg);
            AddCombatLog($"<color=#ff66cc>辐 污染共鸣 +{resonanceDmg}</color>");
        }

        // 构建回合日志
        string roundLog = $"R{_combatRound} 你→<color=#4a4>{damage}</color>";
        if (comboBonus > 0) roundLog += $" <color=#ff0>(连击+{Mathf.RoundToInt(comboBonus * 100)}%)</color>";
        if (!ironBlock && damage > 0) roundLog += $" 对 {enemy.name} 造成 {damage} 点伤害";
        if (dmgTags.Count > 0) roundLog += " " + string.Join(" ", dmgTags);

        AddCombatLog(roundLog);

        // 等 0.15s 让玩家看清回合日志, 再处理后续 (破防提示/Boss转换/敌人死亡/敌人回合)
        yield return new WaitForSeconds(0.15f);

        // 附身窗口 — 破防（HP首次低于50%）
        if (enemy.hp > 0 && !enemy._possessWindowUsed && !enemy._breakWindowDone && enemy.hp <= enemy.maxHp * 0.5f)
        {
            enemy._breakWindowDone = true;
            AddCombatLog($"<color=#c6f>{enemy.name} 意识裂隙 — 附身窗口开启!</color>");
            
            LogHelper.Debug($"[Tutorial] Break window: TutorialStage={TutorialStage}, ForceTutorial={ForceTutorial}, Enemy={enemy.id}");
            
            // 教程阶段：怪物破防时显示提示，但不推进阶段（F1只显示攻击按钮）
            if (TutorialStage == 0 && ForceTutorial)
            {
                LogHelper.Debug("[Tutorial] Break window on F1 - keeping stage 0, attack-only mode");
            }
        }

        // 教程阶段：看门犬不能被杀死，必须附身 — 打到 0 血回 40% HP, 给玩家附身窗口
        if (ForceTutorial && GameManager.Instance.CurrentFloor == 1 && TutorialStage == 0 && GameManager.Instance.Player.totalKillsThisRun > 0 && enemy.id == "dog" && enemy.hp <= 0)
        {
            enemy.hp = Mathf.Max(enemy.maxHp / 4, 20); // 回 25% HP (至少20), 不是1!
            AddCombatLog("<color=#ff8c00>⚠ 看门犬不会倒下！使用附身按钮 (威压/交易/共鸣/加入) 吧</color>");
            LastMessage = "看门犬必须被附身！使用附身按钮";
            _isCombatActionBusy = false;
            yield break;
        }

        // Boss阶段转换检查
        if (enemy.hp > 0 && BossAIManager.Instance != null && BossAIManager.Instance.IsActiveBoss())
        {
            BossAIManager.Instance.CheckPhaseTransition(CurrentEnemy);
        }

        if (enemy.hp <= 0)
        {
            enemy.hp = 0;
            player.monstersKilled++;
            player.totalKillsThisRun++;
            _isCombatActionBusy = false;
            yield return OnEnemyDefeatedCo(false);
            yield break;
        }

        // 等 0.3s 让玩家看清伤害飘字, 再进入敌人回合
        yield return new WaitForSeconds(0.3f);
        _resetDone = true;
        _isCombatActionBusy = false;
        EnemyTurn();
        }
        finally
        {
            if (!_resetDone && _isCombatActionBusy) { LogHelper.Warn("[PlayerAttackCo] 协程异常退出！强制清锁"); _isCombatActionBusy = false; }
        }
    }

    public void ApplyDamageToEnemy(int damage)
    {
        if (CurrentEnemy == null || CurrentScreen != RunScreen.Combat) return;
        CurrentEnemy.hp = Mathf.Max(0, CurrentEnemy.hp - damage);
        AddCombatLog($"造成 {damage} 点污染伤害");

        if (damage > _maxDamageThisRun)
        {
            _maxDamageThisRun = damage;
            _maxDamageComboThisRun = "污染共鸣";
        }

        // Boss阶段转换
        if (CurrentEnemy.hp > 0 && BossAIManager.Instance != null && BossAIManager.Instance.IsActiveBoss())
        {
            BossAIManager.Instance.CheckPhaseTransition(CurrentEnemy);
        }

        if (CurrentEnemy.hp <= 0)
        {
            CurrentEnemy.hp = 0;
            var player = GameManager.Instance?.Player;
            if (player != null)
            {
                player.monstersKilled++;
                player.totalKillsThisRun++;
            }
            OnEnemyDefeated(false);
        }
    }

    private float GetComboBonus()
    {
        // JS original: 6-tier combo {1:0, 3:0.05, 5:0.10, 8:0.15, 12:0.25, 20:0.35}
        float baseBonus;
        if (_comboCount >= 20) baseBonus = 0.35f;
        else if (_comboCount >= 12) baseBonus = 0.25f;
        else if (_comboCount >= 8) baseBonus = 0.15f;
        else if (_comboCount >= 5) baseBonus = 0.10f;
        else if (_comboCount >= 3) baseBonus = 0.05f;
        else return 0f;
        // JS original: pollution multiplier (pol>=70: ×1.5, pol>=50: ×1.25)
        float pol = GameManager.Instance.Player.pollution;
        float polMult = pol >= 70 ? 1.5f : pol >= 50 ? 1.25f : 1f;
        // 封顶: combo 倍率 × 污染倍数后最多 +100% (即 2.0x 伤害)
        return Mathf.Min(1.0f, baseBonus * polMult);
    }

    private bool HasTrait(MonsterRuntime monster, string traitName)
    {
        return monster.traits != null && System.Array.Exists(monster.traits, t => t == traitName);
    }

    public void PlayerDefend()
    {
        if (CurrentScreen != RunScreen.Combat || CurrentEnemy == null) return;
        if (_isCombatActionBusy) { LogHelper.Warn("[PlayerDefend]  _isCombatActionBusy=true, 跳过"); return; }
        StartCoroutine(PlayerDefendCo());
    }

    System.Collections.IEnumerator PlayerDefendCo()
    {
        _isCombatActionBusy = true;
        bool _resetDone = false;
        try
        {
        AudioManager.Instance?.PlaySFX("defend");
        var player = GameManager.Instance.Player;
        _combatRound++;
        player.defendCountThisCombat++;
        player.defendedLastTurn = true;

        EventBus.Emit(EventTypes.TurnStart);
        EventBus.Emit(EventTypes.PlayerDefend);

        AchievementManager.Instance?.UpdateProgress("defend10", player.defendCountThisCombat);

        // 原版防御回复：前3次8%，第4次5%，第5次3%，第6次+1%
        float healRate = 0.08f;
        int dc = player.defendCountThisCombat;
        if (dc > 3) healRate = Mathf.Max(0.01f, 0.08f - (dc - 3) * 0.025f);
        int heal = Mathf.FloorToInt(player.maxHp * healRate);
        player.hp = Mathf.Min(player.maxHp, player.hp + heal);

        AddCombatLog($"◆ 防御！回复{heal}HP ({Mathf.RoundToInt(healRate * 100)}%)");
        DamageNumberPool.Instance?.SpawnHeal(heal);
        TutorialManager.Instance?.RecordAction(TutorialAction.Defend);
        CheckTutorial("defendHint");
        DismissTutorial("defend");
        DismissSoftHint("defend");

        // 重置连击
        if (_comboCount > 0)
        {
            AudioManager.Instance?.PlaySFX("comboBreak");
        }
        _comboCount = 0;
        _attackRounds = 0;

        // 等 0.3s 让玩家看清治疗飘字, 再进入敌人回合
        yield return new WaitForSeconds(0.3f);
        _resetDone = true;
        _isCombatActionBusy = false;
        EnemyTurn(true);
        }
        finally
        {
            if (!_resetDone && _isCombatActionBusy) { LogHelper.Warn("[PlayerDefendCo] 协程异常退出！强制清锁"); _isCombatActionBusy = false; }
        }
    }

    public void PlayerFlee()
    {
        if (CurrentScreen != RunScreen.Combat || CurrentEnemy == null) return;
        if (_isCombatActionBusy) { LogHelper.Warn("[PlayerFlee]  _isCombatActionBusy=true, 跳过"); return; } // 防重入: 不能在攻击/防御/附身过程中逃跑
        DismissSoftHint("flee");
        if (CurrentEnemy.isBoss)
        {
            AddCombatLog("Boss战无法逃跑！");
            AudioManager.Instance?.PlaySFX("error");
            return;
        }
        if (ActiveChallengeModifier != null && ActiveChallengeModifier.noFlee)
        {
            AddCombatLog("<color=#ff4444> 挑战词条：禁止逃跑！</color>");
            AudioManager.Instance?.PlaySFX("error");
            return;
        }
        int fleeCost = Mathf.Max(5, Mathf.FloorToInt(GameManager.Instance.Player.maxHp * 0.05f));
        CanvasUIManager.Instance?.ShowFleeConfirm(fleeCost);
    }

    public void ExecuteFlee()
    {
        if (CurrentScreen != RunScreen.Combat || CurrentEnemy == null) return;
        AudioManager.Instance?.PlaySFX("evade");
        DismissTutorial("flee");
        DismissSoftHint("flee");

        int fleeCost = Mathf.Max(5, Mathf.FloorToInt(GameManager.Instance.Player.maxHp * 0.05f));
        var player = GameManager.Instance.Player;

        // 恢复怪物到地图上（逃跑不消灭怪物）
        Vector2Int monsterPos = Vector2Int.zero;
        bool restoredMonster = false;
        if (CurrentFloorState != null)
        {
            monsterPos = CurrentFloorState.playerPos;
            if (CurrentFloorState.actions.TryGetValue(monsterPos, out var action)
                && action.type == ExploreActionType.Monster
                && action.monster == CurrentEnemy)
            {
                action.consumed = false;
                restoredMonster = true;
            }
        }

        // 逃跑保护 — 免除本次战斗的污染后果
        _fleePollProtect = true;

        // 血量不够 → 当前形态死亡
        if (player.hp <= fleeCost)
        {
            player.hp = 0;
            AddCombatLog($"逃跑失败 — 体力耗尽，当前形态崩溃！");
            MarkCurrentFormAsDead(player);
            EndCombat(false);
            // 移到安全位置
            if (restoredMonster) MovePlayerAwayFrom(monsterPos, 2);
            HandleFormDeathAfterFlee(player);
            return;
        }

        player.hp = Mathf.Max(0, player.hp - fleeCost);

        // 逃跑补偿 — 基于战斗回合给予少量EP
        int roundsEP = Mathf.FloorToInt(_combatRound * 3);
        string fleeBonus = "";
        if (roundsEP > 0)
        {
            player.evolutionPoints += roundsEP;
            fleeBonus = $" 回合补偿+{roundsEP}EP";
        }

        AddCombatLog($"逃跑成功 HP-{fleeCost}{fleeBonus}");
        EndCombat(false);

        // 逃跑后远离怪物2格
        if (restoredMonster) MovePlayerAwayFrom(monsterPos, 2);
    }

    private void HandleFormDeathAfterFlee(GameManager.PlayerData player)
    {
        bool hasAliveBackup = false;
        for (int i = 0; i < player.ownedForms.Count; i++)
        {
            if (player.ownedForms[i] == player.currentFormId) continue;
            if (player.ownedForms[i] == "human") continue;
            bool isDead = i < player.deadForms.Count && player.deadForms[i];
            if (!isDead) { hasAliveBackup = true; break; }
        }

        if (hasAliveBackup)
        {
            ShowingDeathFormSelect = true;
        }
        else if (player.currentFormId != "human")
        {
            // 回退到本命英雄
            LoadForm("human");
            player.currentFormId = "human";
            // 恢复本命英雄HP
            if (player.formHpMap.TryGetValue("human", out int humanHp))
                player.hp = Mathf.Clamp(humanHp, 1, player.maxHp);
            else
                player.hp = player.maxHp;
            AddCombatLog("意识回归本命英雄...");
            GameManager.Instance.NotifyPlayerStatsChanged();
        }
        else
        {
            // 本命也死了 → GameOver
            CurrentScreen = RunScreen.GameOver;
            GameManager.Instance.ChangeState(GameManager.GameState.GameOver);
            TriggerDeathReport();
        }
    }

    private void MovePlayerAwayFrom(Vector2Int dangerPos, int dist)
    {
        if (CurrentFloorState == null) return;
        Vector2Int best = CurrentFloorState.playerPos;
        int bestDist = 0;
        for (int dy = -dist; dy <= dist; dy++)
        {
            for (int dx = -dist; dx <= dist; dx++)
            {
                int nx = dangerPos.x + dx, ny = dangerPos.y + dy;
                if (nx < PlayerMin || nx > PlayerMax || ny < PlayerMin || ny > PlayerMax) continue;
                if (!CurrentFloorState.walkable[ny, nx]) continue;
                var candidate = new Vector2Int(nx, ny);
                if (CurrentFloorState.actions.TryGetValue(candidate, out var act) && !act.consumed) continue;
                int d = Mathf.Abs(dx) + Mathf.Abs(dy);
                if (d >= 2 && d > bestDist)
                {
                    bestDist = d;
                    best = candidate;
                }
            }
        }
        CurrentFloorState.playerPos = best;
    }

    public void CancelFlee()
    {
        // 取消逃跑，继续战斗
        CanvasUIManager.Instance?.HideFleeConfirm();
    }

    public void PlayerSwitchForm(string formId)
    {
        if (CurrentScreen != RunScreen.Combat && CurrentScreen != RunScreen.Exploration) return;
        // 战斗中形态切换也需要等当前动作结束
        if (CurrentScreen == RunScreen.Combat && _isCombatActionBusy) return;
        var player = GameManager.Instance.Player;

        if (formId == player.currentFormId) return;
        if (!player.ownedForms.Contains(formId)) return;

        int idx = player.ownedForms.IndexOf(formId);
        if (idx >= 0 && idx < player.deadForms.Count && player.deadForms[idx]) return;

        // 保存当前形态HP和maxHp到formHpMap
        player.formHpMap[player.currentFormId] = player.hp;
        player.formMaxHpMap[player.currentFormId] = player.maxHp;

        // 形态共鸣
        string oldFormForResonance = player.currentFormId;

        // 使用LoadForm计算属性
        bool loadSuccess = LoadForm(formId);
        if (!loadSuccess)
        {
            AddCombatLog($"<color=#ff4444>无法加载形态 {formId}！</color>");
            return;
        }

        player.currentFormStartTime = Time.time;
        player.switchCountThisCombat++;
        AchievementManager.Instance?.UpdateProgress("switch3", player.switchCountThisCombat);

        FormResonanceSystem.Instance?.OnFormSwitch(oldFormForResonance, formId);
        player.switchShieldTurns = FormResonanceSystem.Instance?.HasActiveEffect("shield") == true ? 1 : 0;

        var activeEffects = FormResonanceSystem.Instance?.GetAllActiveEffects();
        if (activeEffects != null && activeEffects.Count > 0 && !IsSoftHintShown("hint_resonance"))
        {
            MarkSoftHintShown("hint_resonance");
            AddCombatLog("<color=#00ccff>共鸣 = 不同形态组合的被动效果。多切换形态提升熟练度！</color>");
        }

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
            // 按比例恢复HP，保持血量百分比不变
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

        AddCombatLog($"切换→{GetDisplayName(formId)} HP:{player.hp}/{player.maxHp} ATK:{player.attack} DEF:{player.defense}");
        GameManager.Instance.NotifyPlayerStatsChanged();
    }

    private void ApplyResonanceBonuses(string formId)
    {
        var player = GameManager.Instance.Player;
        int level = GetFormResonanceLevel(formId);

        // Bond level bonuses applied on top of LoadForm stats
        if (level >= 1) // 熟悉: HP+10%
        {
            player.maxHp = Mathf.RoundToInt(player.maxHp * 1.1f);
            player.hp = Mathf.RoundToInt(player.hp * 1.1f);
        }
        if (level >= 2) // 挚友: class passive
        {
            switch (player.selectedClass)
            {
                case "titan": player.defense += 3; break;
                case "ghost": player.attack += 3; break;
                case "swarm": player.maxHp += 20; player.hp += 20; break;
                case "blood": player.attack += 2; break;
                case "mech": player.defense += 2; break;
            }
        }
        if (level >= 3) // 共生: all +5%
        {
            player.maxHp = Mathf.RoundToInt(player.maxHp * 1.05f);
            player.hp = Mathf.RoundToInt(player.hp * 1.05f);
            player.attack = Mathf.RoundToInt(player.attack * 1.05f);
            player.defense = Mathf.RoundToInt(player.defense * 1.05f);
        }
        player.hp = Mathf.Clamp(player.hp, 1, player.maxHp);
    }
    
    private void SwitchToPossessedForm(string formId)
    {
        var player = GameManager.Instance.Player;
        string oldFormId = player.currentFormId;

        // 保存旧形态HP和maxHp
        player.formHpMap[oldFormId] = player.hp;
        player.formMaxHpMap[oldFormId] = player.maxHp;

        if (!player.ownedForms.Contains(oldFormId))
            player.ownedForms.Add(oldFormId);

        if (!player.ownedForms.Contains(formId))
        {
            // 计算卡槽占用 (活的+死的都占槽, ownedForms.Count 总不能超过 formSlots)
            int deadCount = 0;
            for (int i = 0; i < player.deadForms.Count && i < player.ownedForms.Count; i++)
                if (player.deadForms[i]) deadCount++;
            int aliveSlots = player.ownedForms.Count - deadCount;

            // 剩余卡槽 = formSlots 总槽 - 已占用 ownedForms 数
            int availableSlots = Mathf.Max(0, player.formSlots - player.ownedForms.Count);
            if (availableSlots > 0 && aliveSlots < player.formSlots - deadCount)
            {
                // 还有空闲的活卡槽位，直接添加
                player.ownedForms.Add(formId);
                while (player.deadForms.Count < player.ownedForms.Count)
                    player.deadForms.Add(false);
                // formUnlock 已废弃（BioAssembly 取代），不再触发教程
            }
            else
            {
                // 所有活卡槽都满了，替换当前形态所在卡槽
                int currentIdx = player.ownedForms.IndexOf(oldFormId);
                if (currentIdx >= 0)
                {
                    player.ownedForms[currentIdx] = formId;
                }
                else
                {
                    // fallback：替换第一个活着的非human非当前
                    for (int i = 0; i < player.ownedForms.Count; i++)
                    {
                        bool isDead = i < player.deadForms.Count && player.deadForms[i];
                        if (isDead) continue;
                        if (player.ownedForms[i] == "human") continue;
                        if (player.ownedForms[i] == oldFormId) continue;
                        player.ownedForms[i] = formId;
                        break;
                    }
                }
            }
        }

        // Track longest form
        float dur = Time.time - player.currentFormStartTime;
        if (dur > player.longestFormDuration)
        {
            player.longestFormDuration = dur;
            player.longestFormId = oldFormId;
        }
        player.currentFormStartTime = Time.time;

        // Apply new form stats (base + weighted)
        LoadForm(formId);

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

        // 附身新形态时设置为满血
        player.hp = player.maxHp;

        // Cinematic
        PossessionCinematic.Instance?.Play(oldFormId, formId, GetDisplayName(formId), player.maxHp, player.attack, player.defense);
        ScreenEffectsManager.Instance?.FlashPossess();


        AddCombatLog($"附身→{GetDisplayName(formId)} HP:{player.hp}/{player.maxHp} ATK:{player.attack} DEF:{player.defense}");
        GameManager.Instance.NotifyPlayerStatsChanged();
    }
    
    private void ApplyPossessionPollution(string type)
    {
        // 原版公式：base=10 + 策略修正，再乘楼层曲线倍率
        float basePollution = 10f;
        float extraPollution = 0f;

        switch (type)
        {
            case "intimidate": extraPollution = 0f; break;   // 威压: 10+0=10
            case "trade": extraPollution = 10f; break;       // 交易: 10+10=20
            case "resonance": extraPollution = -5f; break;   // 共鸣: 10-5=5
            case "join": extraPollution = 15f; break;        // 加入: 10+15=25
        }

        float polAdd = basePollution + extraPollution;

        // 楼层曲线倍率
        var curveParams = ModeFloorCurves.GetParams(GameManager.Instance.CurrentMode, GameManager.Instance.CurrentFloor, GameManager.Instance.CurrentStage);
        polAdd = Mathf.Round(polAdd * curveParams.possessPollMult);

        // 进化减免（虫群Lv3: -2）
        var player = GameManager.Instance.Player;
        if (player.selectedClass == "swarm" && EvolutionLevel >= 3)
            polAdd = Mathf.Max(0, polAdd - 2);

        PollutionSystem.Instance.GainPollution(polAdd);
        AddCombatLog($"污染 +{polAdd:F0} ({type})");
    }

    private bool LoadForm(string formId)
    {
        var player = GameManager.Instance.Player;
        player.currentFormId = formId;

        if (formId == "human")
        {
            var cls = System.Array.Find(OriginalGameData.ClassBaseStats, s => s.id == player.selectedClass);
            if (cls != null)
            {
                player.baseMaxHp = cls.maxHp;
                player.baseAttack = cls.atk;
                player.baseDefense = cls.def;
            }
            player.maxHp = player.baseMaxHp;
            player.attack = player.baseAttack;
            player.defense = player.baseDefense;
            player.hp = player.maxHp;
            player.traits.Clear();
            return true;
        }

        var monsterDef = GameDataImporter.MonsterDefinitions.FirstOrDefault(m => m.id == formId);
        if (!string.IsNullOrEmpty(monsterDef.id))
        {
            // 附身形态数值 = 怪物原始数值（zone 1~4 各层怪物的 HP/ATK/DEF 本身就是为附身形态设计的区间）
            // 不再额外 +50% ATK / +65% DEF / +85% HP — 那会导致 zone 1 附身形态碾压关卡
            // 成长交由 ApplyResonanceBonuses（共鸣熟练度）/器官拼装/污染 tier 去叠加
            player.baseMaxHp = monsterDef.hp;
            player.baseAttack = monsterDef.atk;
            player.baseDefense = monsterDef.def;
            player.maxHp = player.baseMaxHp;
            player.attack = player.baseAttack;
            player.defense = player.baseDefense;
            player.hp = player.maxHp;
            player.traits.Clear();
            if (monsterDef.traits != null)
                player.traits.AddRange(monsterDef.traits);
            if (player.traits.Count > 0)
                AudioManager.Instance?.PlaySFX("trait");
            return true;
        }

        return false;
    }

    public void ToggleAutoCombat()
    {
        AutoCombatEnabled = !AutoCombatEnabled;
        AddCombatLog(AutoCombatEnabled ? "[械] 自动战斗开启" : "[械] 自动战斗关闭");
    }

    // void 薄壳 — 保持对外接口稳定 (给未来可能的非协程调用留口子)
    private void EnemyTurn(bool playerDefending = false) { StartCoroutine(EnemyTurnCo(playerDefending)); }

    private System.Collections.IEnumerator EnemyTurnCo(bool playerDefending = false)
    {
        if (CurrentEnemy == null) yield break;

        var player = GameManager.Instance.Player;

        // [生] 器官恐惧/蛛网眩晕: 敌人跳过本回合
        if (_enemyStunTurns > 0)
        {
            _enemyStunTurns--;
            CurrentEnemy._intent = RollMonsterIntent(CurrentEnemy);
            AddCombatLog($"<color=#cc66ff>[生] {CurrentEnemy.name} 被眩晕/恐惧, 跳过本回合!</color>");
            EventBus.Emit(EventTypes.TurnEnd);
            CorruptionSkillManager.Instance?.OnTurnEnd();
            BioAssemblySystem.Instance?.OnTurnEnd();
            GameManager.Instance.NotifyPlayerStatsChanged();
            yield return new WaitForSeconds(0.15f);
            yield break;
        }

        // 滚动本回合敌人意图
        if (CurrentEnemy._intent == null)
        {
            CurrentEnemy._intent = RollMonsterIntent(CurrentEnemy);
        }
        var currentIntent = CurrentEnemy._intent;

        bool intentSkipAtk = false;
        string intentLog = "";

        // 处理怪物意图
        if (currentIntent != null)
        {
            switch (currentIntent.type)
            {
                case MonsterIntentType.buff:
                    float buffAmt = currentIntent.buffAmt > 0 ? currentIntent.buffAmt : 0.2f;
                    CurrentEnemy._intentAtkBuff += buffAmt;
                    intentLog = $"▲ <color=#ff8800>{CurrentEnemy.name} 强化了自身!(攻击+{Mathf.RoundToInt(buffAmt * 100)}%)</color>";
                    intentSkipAtk = true;
                    break;
                case MonsterIntentType.heal:
                    int healAmt = currentIntent.healAmt > 0 ? Mathf.RoundToInt(currentIntent.healAmt) : Mathf.RoundToInt(CurrentEnemy.maxHp * 0.1f);
                    CurrentEnemy.hp = Mathf.Min(CurrentEnemy.maxHp, CurrentEnemy.hp + healAmt);
                    intentLog = $"HP <color=#00ffd0>{CurrentEnemy.name} 恢复了 {healAmt} HP!</color>";
                    intentSkipAtk = true;
                    break;
                case MonsterIntentType.charge:
                    intentLog = $"★ <color=#ff3344>{CurrentEnemy.name} 正在蓄力...</color>";
                    intentSkipAtk = true;
                    break;
                case MonsterIntentType.explode:
                    intentLog = $"▼ <color=#f80>{CurrentEnemy.name} 散发出危险的气息！</color>";
                    intentSkipAtk = true;
                    break;
            }
        }

        if (!string.IsNullOrEmpty(intentLog))
        {
            AddCombatLog(intentLog);
            yield return new WaitForSeconds(0.15f);
        }

        // 非攻击意图，跳过反击
        if (intentSkipAtk)
        {
            // 滚动下一回合意图
            CurrentEnemy._intent = RollMonsterIntent(CurrentEnemy);
            yield break;
        }

        // 挑战词条：怪物每回合回血5%
        if (ActiveChallengeModifier != null && ActiveChallengeModifier.monsterRegen && CurrentEnemy.hp < CurrentEnemy.maxHp)
        {
            int regen = Mathf.Max(1, Mathf.RoundToInt(CurrentEnemy.maxHp * 0.05f));
            CurrentEnemy.hp = Mathf.Min(CurrentEnemy.maxHp, CurrentEnemy.hp + regen);
            AddCombatLog($"<color=#44cc44> 再生 +{regen}HP</color>");
        }

        // Boss回合特性效果（再生等）
        if (BossAIManager.Instance != null && BossAIManager.Instance.IsActiveBoss())
        {
            BossAIManager.Instance.ApplyTraitEffects(CurrentEnemy);

            // Boss技能：50%概率使用技能代替普通攻击
            if (UnityEngine.Random.value < 0.5f)
            {
                string skill = BossAIManager.Instance.GetBossSkillAction(CurrentEnemy);
                if (skill != "attack")
                {
                    int skillDmg = BossAIManager.Instance.ExecuteBossSkill(skill, CurrentEnemy, player);
                    // ★ -2 = 纯 debuff (corrupt 等), 不走 hp 判断, 污染已在 ExecuteBossSkill 内部加了
                    if (skillDmg == -2)
                    {
                        CurrentEnemy._intent = RollMonsterIntent(CurrentEnemy);
                        EventBus.Emit(EventTypes.TurnEnd);
                        CorruptionSkillManager.Instance?.OnTurnEnd();
                        BioAssemblySystem.Instance?.OnTurnEnd();
                        GameManager.Instance.NotifyPlayerStatsChanged();
                        yield return new WaitForSeconds(0.2f);
                        yield break;
                    }
                    if (skillDmg > 0)
                    {
                        if (player.hp <= 0)
                        {
                            bool chained = false;
                            if (SymbioticFormSystem.Instance != null)
                                chained = SymbioticFormSystem.Instance.TryFormChain(this);
                            if (!chained)
                            {
                                player.hp = 0;
                                OnPlayerDefeated();
                            }
                        }
                        CurrentEnemy._intent = RollMonsterIntent(CurrentEnemy);
                        EventBus.Emit(EventTypes.TurnEnd);
                        CorruptionSkillManager.Instance?.OnTurnEnd();
                        BioAssemblySystem.Instance?.OnTurnEnd();
                        GameManager.Instance.NotifyPlayerStatsChanged();
                        yield return new WaitForSeconds(0.2f);
                        yield break;
                    }
                }
            }
        }

        // 检查眩晕状态
        if (CurrentEnemy._netStunTurns > 0)
        {
            CurrentEnemy._netStunTurns--;
            if (CurrentEnemy._netStunTurns <= 0) CurrentEnemy._stunned = false;
            AddCombatLog($"« {CurrentEnemy.name} 在网中无法行动");
            yield return new WaitForSeconds(0.15f);
            CurrentEnemy._intent = RollMonsterIntent(CurrentEnemy);
            yield break;
        }

        // 原项目公式：calcMonsterDamage逻辑
        float baseAtk = CurrentEnemy.atk;
        
        // Z3污染核心：第3区首回合怪物ATK×1.2
        int zone = Mathf.Min(5, Mathf.CeilToInt(GameManager.Instance.CurrentFloor / 10f));
        if (zone == 3 && _combatRound == 1)
        {
            baseAtk = Mathf.RoundToInt(baseAtk * 1.2f);
        }

        // 狂暴：HP<50%时攻击+50%
        if ((CurrentEnemy.axes != null && System.Array.Exists(CurrentEnemy.axes, a => a == "berserk") || HasTrait(CurrentEnemy, "狂暴")) && CurrentEnemy.hp < CurrentEnemy.maxHp * 0.5f)
        {
            baseAtk = Mathf.RoundToInt(baseAtk * 1.5f);
        }

        float finalDef = (player.defense + player.defenseBonus) * FloorSignatureDefMult;
        int damage = Mathf.Max(1, Mathf.RoundToInt(baseAtk - finalDef));

        // 赌徒天堂：伤害 0.5x~2x 随机
        if (ActiveSignature != null && ActiveSignature.randomDmg)
        {
            float rMult = 0.5f + UnityEngine.Random.value * 1.5f;
            damage = Mathf.Max(1, Mathf.RoundToInt(damage * rMult));
        }

        // 脆弱结界：所有伤害×2
        if (ActiveSignature != null && ActiveSignature.dmgMult > 0)
            damage = Mathf.RoundToInt(damage * ActiveSignature.dmgMult);

        // 时间加速：怪物伤害×2
        if (ActiveSignature != null && ActiveSignature.monsterDoubleHit)
            damage = Mathf.FloorToInt(damage * 2);

        // heavy意图伤害翻倍
        if (currentIntent != null && currentIntent.type == MonsterIntentType.heavy)
        {
            float mult = currentIntent.mult > 0 ? currentIntent.mult : 1.5f;
            damage = Mathf.RoundToInt(damage * mult);
            AddCombatLog($"怒 <color=#ff006e>重击!</color>");
            yield return new WaitForSeconds(0.1f);
        }

        // 永久ATK buff叠加
        if (CurrentEnemy._intentAtkBuff > 0)
        {
            damage = Mathf.RoundToInt(damage * (1 + CurrentEnemy._intentAtkBuff));
        }

        // 伏击：第1回合怪物伤害×1.5
        bool isAmbushRound = CurrentEnemy._ambush && _combatRound == 1;
        if (isAmbushRound)
        {
            damage = Mathf.RoundToInt(damage * 1.5f);
            AddCombatLog($"<color=#ff006e>[突袭]</color>");
            yield return new WaitForSeconds(0.1f);
        }

        // 吸血：恢复造成伤害的30%
        if ((CurrentEnemy.axes != null && System.Array.Exists(CurrentEnemy.axes, a => a == "vampiric") || HasTrait(CurrentEnemy, "吸血")) && damage > 0)
        {
            int vHeal = Mathf.RoundToInt(damage * 0.3f);
            CurrentEnemy.hp = Mathf.Min(CurrentEnemy.maxHp, CurrentEnemy.hp + vHeal);
            AddCombatLog($"<color=#a4a>吸血+{vHeal}</color>");
            yield return new WaitForSeconds(0.1f);
        }

        if (playerDefending)
        {
            // 原版防御减伤：前3次50%，第4次65%，第5次80%，第6次+不再减伤
            int dc = player.defendCountThisCombat;
            float defReduce = 0.5f;
            if (dc > 3) defReduce = Mathf.Min(1.0f, 0.5f + (dc - 3) * 0.15f);
            if (defReduce < 1.0f)
            {
                damage = Mathf.RoundToInt(damage * defReduce);
                AddCombatLog($"◆ 防御减伤{Mathf.RoundToInt((1f - defReduce) * 100)}%");
                yield return new WaitForSeconds(0.1f);
            }
            else
            {
                AddCombatLog("连续防御过多，减伤失效！");
                yield return new WaitForSeconds(0.1f);
            }
        }

        // 职业被动减伤
        damage = ClassAbilityData.ApplyPassiveOnDefend(player, damage);
        // 敌人特质加成（狂暴/多重攻击等）
        float eHpRatio = CurrentEnemy.maxHp > 0 ? (float)CurrentEnemy.hp / CurrentEnemy.maxHp : 1f;
        damage = TraitEffects.ApplyOnEnemyAttack(CurrentEnemy.traits, damage, eHpRatio);

        // 挑战词条：怪物狂暴（HP<50%伤害×1.5）
        if (ActiveChallengeModifier != null && ActiveChallengeModifier.enrage
            && CurrentEnemy.hp < CurrentEnemy.maxHp * 0.5f)
        {
            damage = Mathf.RoundToInt(damage * 1.5f);
            AddCombatLog("<color=#ff4444> 狂暴！</color>");
        }
        // 挑战词条：玩家受伤倍率
        if (ActiveChallengeModifier != null && ActiveChallengeModifier.playerDmgTakenMult > 0f)
            damage = Mathf.RoundToInt(damage * ActiveChallengeModifier.playerDmgTakenMult);
        // 挑战词条：怪物吸血
        if (ActiveChallengeModifier != null && ActiveChallengeModifier.vampiric && damage > 0)
        {
            int vHeal = Mathf.RoundToInt(damage * 0.25f);
            CurrentEnemy.hp = Mathf.Min(CurrentEnemy.maxHp, CurrentEnemy.hp + vHeal);
            AddCombatLog($"<color=#cc44aa> 词条吸血 +{vHeal}HP</color>");
        }

        player.hp = Mathf.Max(0, player.hp - damage);

        // 辐 腐蚀之体：70%+ 污染时 10% 概率反击腐蚀敌人
        if (PollutionPassiveSystem.ApplyCorrodeBody(player.pollution))
        {
            int corrodeDmg = Mathf.CeilToInt(damage * 0.5f);
            CurrentEnemy.hp = Mathf.Max(0, CurrentEnemy.hp - corrodeDmg);
            AddCombatLog($"<color=#ff66cc>辐 腐蚀之体 反击-{corrodeDmg}</color>");
        }

        // === [生] 器官被动: 闪避 / 相位闪避 ===
        if (damage > 0)
        {
            // 相位闪避: 完全躲避所有伤害
            float phase = BioAssemblyHelper.PhaseDodgeChance();
            if (phase > 0 && UnityEngine.Random.value < phase)
            {
                player.hp += damage; // 加回去
                damage = 0;
                AddCombatLog($"<color=#88ccff>[生] 相位躲避！完全无伤！</color>");
                AudioManager.Instance?.PlaySFX("evade");
                yield return new WaitForSeconds(0.1f);
            }
            else
            {
                // 普通闪避: 30% 几率让伤害减半
                float dodge = BioAssemblyHelper.DodgeRate();
                if (dodge > 0 && UnityEngine.Random.value < dodge)
                {
                    int reduced = Mathf.RoundToInt(damage * 0.5f);
                    int save = damage - reduced;
                    player.hp += save;
                    damage = reduced;
                    AddCombatLog($"<color=#88ccff>[生] 闪避成功！伤害减半 → {reduced}</color>");
                    yield return new WaitForSeconds(0.1f);
                }
            }
        }

        // === [生] 器官被动: 污染吸收 ===
        if (damage > 0)
        {
            float drain = BioAssemblyHelper.PollutionDrainChance();
            if (drain > 0 && UnityEngine.Random.value < drain)
            {
                // 走 PollutionSystem 统一入口 — 触发 UI 刷新 + 阶段检查 + 事件派发
                PollutionSystem.Instance?.ReducePollution(1f);
                AddCombatLog($"<color=#66cc88>[生] 污染吸收 -1%</color>");
            }
        }

        // === [生] 器官被动: 反击 ===
        if (damage > 0 && CurrentEnemy.hp > 0)
        {
            float counter = BioAssemblyHelper.CounterChance();
            if (counter > 0 && UnityEngine.Random.value < counter)
            {
                int counterDmg = Mathf.Max(1, Mathf.RoundToInt(player.attack * 0.4f));
                CurrentEnemy.hp = Mathf.Max(0, CurrentEnemy.hp - counterDmg);
                AddCombatLog($"<color=#ffaa66>[生] 反击！-{counterDmg}HP</color>");
                DamageNumberPool.Instance?.SpawnDamage(counterDmg, false);
                yield return new WaitForSeconds(0.1f);
            }
        }

        // 特效：受伤红闪 + 伤害飘字
        if (damage > 0)
        {
            ScreenEffectsManager.Instance?.FlashDamage();
            DamageNumberPool.Instance?.SpawnDamage(damage, false);
        }

        AddCombatLog($"{CurrentEnemy.name}→<color=#ff006e>{damage}</color> 对你造成 {damage} 点伤害");
        yield return new WaitForSeconds(0.2f);

        EventBus.Emit(EventTypes.PlayerDamaged, damage);

        if (player.hp <= 0)
        {
            // 形态链: 共生副形态替死
            bool chained = false;
            if (SymbioticFormSystem.Instance != null)
                chained = SymbioticFormSystem.Instance.TryFormChain(this);
            if (!chained)
            {
                player.hp = 0;
                OnPlayerDefeated();
            }
        }

        // 滚动下一回合意图
        CurrentEnemy._intent = RollMonsterIntent(CurrentEnemy);

        EventBus.Emit(EventTypes.TurnEnd);
        CorruptionSkillManager.Instance?.OnTurnEnd();
        FormResonanceSystem.Instance?.OnTurnEnd();
        BioAssemblySystem.Instance?.OnTurnEnd();

        // [生] 器官 flat regen (每回合直接 HP 数, 区别于遗产比例 regenPerTurn)
        int bioFlatRegen = BioAssemblySystem.Instance?.GetFlatRegenPerTurn() ?? 0;
        if (bioFlatRegen > 0 && player.hp > 0 && player.hp < player.maxHp)
        {
            int actual = Mathf.Min(bioFlatRegen, player.maxHp - player.hp);
            player.hp += actual;
            AddCombatLog($"<color=#66ffcc>[生] 器官再生 +{actual}HP</color>");
        }

        // 净化回血（低污染奖励）
        int pureRegen = PollutionPassiveSystem.GetPurificationRegen(player.pollution, player.maxHp);
        if (pureRegen > 0 && player.hp > 0 && player.hp < player.maxHp)
        {
            player.hp = Mathf.Min(player.hp + pureRegen, player.maxHp);
            AddCombatLog($"<color=#88cc88>DEF 净化回复 +{pureRegen}HP</color>");
        }

        // 遗产回血
        if (player.regenPerTurn > 0 && player.hp > 0 && player.hp < player.maxHp)
        {
            int legacyRegen = Mathf.Max(1, Mathf.RoundToInt(player.maxHp * player.regenPerTurn));
            player.hp = Mathf.Min(player.hp + legacyRegen, player.maxHp);
            AddCombatLog($"<color=#88ff88>巨 遗产回复 +{legacyRegen}HP</color>");
        }

        // Expedition 永久回血（跨 run 累计的 permRegen）
        if (player.permRegen > 0 && player.hp > 0 && player.hp < player.maxHp)
        {
            int permRegen = Mathf.Max(1, Mathf.RoundToInt(player.permRegen));
            player.hp = Mathf.Min(player.hp + permRegen, player.maxHp);
            AddCombatLog($"<color=#ffaa66>◈ 永久回复 +{permRegen}HP</color>");
        }

        GameManager.Instance.NotifyPlayerStatsChanged();

        yield break;
    }

    private MonsterIntent RollMonsterIntent(MonsterRuntime monster)
    {
        float roll = UnityEngine.Random.value;
        
        // 意图权重
        if (roll < 0.5f)
        {
            return new MonsterIntent { type = MonsterIntentType.attack };
        }
        else if (roll < 0.7f)
        {
            return new MonsterIntent { type = MonsterIntentType.heavy, mult = 1.5f };
        }
        else if (roll < 0.8f)
        {
            return new MonsterIntent { type = MonsterIntentType.buff, buffAmt = 0.2f };
        }
        else if (roll < 0.9f)
        {
            return new MonsterIntent { type = MonsterIntentType.heal, healAmt = Mathf.RoundToInt(monster.maxHp * 0.1f) };
        }
        else if (roll < 0.95f)
        {
            return new MonsterIntent { type = MonsterIntentType.charge };
        }
        else
        {
            return new MonsterIntent { type = MonsterIntentType.explode };
        }
    }

    // void 薄壳 — 保持对外接口稳定
    public void OnEnemyDefeated(bool fromPossess) { StartCoroutine(OnEnemyDefeatedCo(fromPossess)); }

    private System.Collections.IEnumerator OnEnemyDefeatedCo(bool fromPossess)
    {
        var player = GameManager.Instance.Player;
        var enemy = CurrentEnemy;
        if (enemy == null) { yield return EndCombatCo(true); yield break; }

        // Boss击败通知
        if (enemy.isBoss && BossAIManager.Instance != null && BossAIManager.Instance.IsActiveBoss())
        {
            BossAIManager.Instance.OnBossDefeated();
        }

        EventBus.Emit(EventTypes.MonsterKill);
        MetaProgressSystem.Instance?.OnKill();
        bool isElite = enemy.name.Contains("精英") || enemy._elite;
        if (isElite) EventBus.Emit(EventTypes.EliteKill);

        // ★ vNext 埋点: 首次击杀（跨 run 的全局首次） — 核心漏斗节点, 看有多少玩家能杀第一只怪
        if (PlayerPrefs.GetInt("pt_first_kill_done", 0) == 0)
        {
            PlayerPrefs.SetInt("pt_first_kill_done", 1);
            PlayerPrefs.Save();
            EventBus.Emit(EventTypes.FirstKill);
            Analytics.Track("first_kill", ("floor", GameManager.Instance.CurrentFloor));
        }

        // JS原版: 首次击杀 → F1保持stage 0（仅攻击），F2自动推进到stage 2
        if (_currentTutStepId == "attack") DismissTutorial("attack");
        
        if (!fromPossess)
        {
            // 首次击杀（非附身）→ 只触发 firstKill 引导，不推进 Stage
            // 附身是 S1 触发时机，OnFloorEnter(floor>=3) 才推进 S2
            CheckTutorial("firstKill");
        }
        else
        {
            DismissTutorial("possess");
            DismissSoftHint("possess");
            // 附身成功 → S0→S1（QTE 引导）
            if (TutorialStage < 1) AdvanceTutorialStage(1);
            CheckTutorial("qteSuccess");
        }

        // EP & Gold rewards — JS original: 10 + mZone*15 + random(0,8)
        int baseEpReward = 15;
        int epPerZone = 20;
        int epRandomRange = 10;
        float eliteEpMultiplier = 1.8f;
        int swarmEpBonusL2 = 5;
        int swarmEpBonusL5 = 10;
        
        if (DataConfigManager.Instance != null)
        {
            var combatConfig = DataConfigManager.Instance.GetCombatConfig();
            if (combatConfig != null)
            {
                baseEpReward = combatConfig.baseEpReward;
                epPerZone = combatConfig.epPerZone;
                epRandomRange = combatConfig.epRandomRange;
                eliteEpMultiplier = combatConfig.eliteEpMultiplier;
                swarmEpBonusL2 = combatConfig.swarmEpBonusL2;
                swarmEpBonusL5 = combatConfig.swarmEpBonusL5;
            }
        }
        
        int mZone = enemy.zone > 0 ? enemy.zone : 1;
        bool couldEvolveBefore = CanEvolve();
        int epReward = baseEpReward + mZone * epPerZone + UnityEngine.Random.Range(0, epRandomRange);
        if (isElite) epReward = Mathf.FloorToInt(epReward * eliteEpMultiplier);
        // Floor curve epMult
        var floorCurve = ModeFloorCurves.GetParams(GameManager.Instance.CurrentMode, GameManager.Instance.CurrentFloor, GameManager.Instance.CurrentStage);
        if (floorCurve.epMult != 1f) epReward = Mathf.FloorToInt(epReward * floorCurve.epMult);
        // Signature epMult
        if (FloorSignatureEpMult != 1f) epReward = Mathf.FloorToInt(epReward * FloorSignatureEpMult);
        // 遗产EP加成
        float epBonusLegacy = LegacyManager.Instance?.GetActiveLegacyEffectValue("ep_bonus") ?? 0;
        if (epBonusLegacy > 0) epReward = Mathf.RoundToInt(epReward * (1f + epBonusLegacy));
        player.evolutionPoints += epReward;

        TutorialManager.Instance?.RecordKill();
        TutorialManager.Instance?.OnEvolutionPointsGained(player.evolutionPoints);

        // 辐 死亡脉冲：90%+ 污染时，击杀回血 maxHp×10%
        int deathPulse = PollutionPassiveSystem.ApplyDeathPulse(player.pollution, player.maxHp);
        if (deathPulse > 0)
        {
            player.hp = Mathf.Min(player.maxHp, player.hp + deathPulse);
            AddCombatLog($"<color=#ff66cc>辐 死亡脉冲 +{deathPulse}HP</color>");
        }

        AddCombatLog($"{enemy.name} 被击败！");
        yield return new WaitForSeconds(0.15f);

        AddCombatLog($"<color=#4af>获得 EP +{epReward}</color>");
        yield return new WaitForSeconds(0.1f);

        if (!fromPossess)
        {
            AddCombatLog("<color=#ffd>你可以选择继续战斗或寻找新宿主</color>");
        }
        else
        {
            AddCombatLog("<color=#0f8>你已获得新形态！继续向上爬塔吧！</color>");
        }
        yield return new WaitForSeconds(0.1f);

        // Swarm evolution: bonus EP
        if (player.selectedClass == "swarm" && EvolutionLevel >= 2)
            player.evolutionPoints += EvolutionLevel >= 5 ? swarmEpBonusL5 : swarmEpBonusL2;

        // Blood evolution: kill heal
        if (player.selectedClass == "blood" && EvolutionLevel >= 3)
        {
            int killHeal = Mathf.RoundToInt(player.maxHp * 0.25f);
            player.hp = Mathf.Min(player.maxHp, player.hp + killHeal);
        }

        // 治愈温泉：击杀回复 HP
        if (ActiveSignature != null && ActiveSignature.healOnKill > 0)
        {
            int sigHeal = Mathf.RoundToInt(player.maxHp * ActiveSignature.healOnKill);
            player.hp = Mathf.Min(player.maxHp, player.hp + sigHeal);
            AddCombatLog($"♨ {CurrentFloorSignature} 回复 {sigHeal} HP");
            yield return new WaitForSeconds(0.1f);
        }

        // 猎杀令：击杀悬赏目标 +500EP
        if (ActiveSignature != null && ActiveSignature.id == "bountyHunt"
            && !string.IsNullOrEmpty(BountyTargetId) && enemy.id == BountyTargetId)
        {
            player.evolutionPoints += 500;
            AddCombatLog($"巨 猎杀令完成！+500EP");
            BountyTargetId = null;
            yield return new WaitForSeconds(0.1f);
        }

        // 审判：按顺序击杀 +50EP
        if (ActiveSignature != null && ActiveSignature.id == "judgment" && _judgmentKillOrder != null)
        {
            if (_judgmentKillIdx < _judgmentKillOrder.Count && enemy.id == _judgmentKillOrder[_judgmentKillIdx])
            {
                player.evolutionPoints += 50;
                _judgmentKillIdx++;
                AddCombatLog($" 审判正确！+50EP ({_judgmentKillIdx}/{_judgmentKillOrder.Count})");
                yield return new WaitForSeconds(0.1f);
            }
        }

        if (player.seenMonsterTypes != null && !player.seenMonsterTypes.Contains(enemy.id))
        {
            player.seenMonsterTypes.Add(enemy.id);
        }
        MetaProgressSystem.Instance?.OnMonsterEncounter(enemy.id);

        // Achievement triggers: kill
        AchievementManager.Instance?.UpdateProgress("first_kill", player.totalKillsThisRun);

        // Fragment drop — limited by floor cap
        bool fragDrop = false;
        var mode = GameManager.Instance.CurrentMode;
        var floor = GameManager.Instance.CurrentFloor;
        var cp = ModeFloorCurves.GetParams(mode, floor, GameManager.Instance.CurrentStage);
        
        int maxDropsPerFloor = mode == GameMode.Short ? (floor <= 5 ? 1 : 2) : (floor <= 10 ? 1 : 2);
        
        float fragChance = Mathf.Min(0.5f, cp.fragRate * 0.6f);
        
        if (CompleteGameSystem.FragmentsUnlocked && !enemy.isBoss && !isElite && UnityEngine.Random.value < fragChance && player.fragments < 12 && _fragDropCount < maxDropsPerFloor && CurrentFloorState != null)
        {
            fragDrop = true;
            _fragDropCount++;
            Vector2Int fragPos = FindNearbyOpenCell(CurrentFloorState.playerPos);
            CurrentFloorState.actions[fragPos] = new ExploreAction
            {
                type = ExploreActionType.Fragment,
                title = "DEF 碎片",
                description = "走过去拾取",
                consumed = false
            };
            AddCombatLog("DEF 碎片掉落在附近！走过去拾取");
            yield return new WaitForSeconds(0.1f);
        }

        string rewardText = $"+{epReward}EP" + (fragDrop ? " +DEF" : "");
        AddCombatLog(rewardText);
        yield return new WaitForSeconds(0.1f);

        if (enemy.isBoss || isElite) TryDropFragment(enemy);

        // JS original: boss defeat → full HP restore, 但加污染代价防止白嫖
        if (enemy.isBoss)
        {
            player.hp = player.maxHp;
            PollutionSystem.Instance?.GainPollution(15f); // Boss 战消耗大量生命能量
            AddCombatLog("★ Boss击败！HP完全恢复！毒+15");
            yield return new WaitForSeconds(0.15f);
        }

        StorySystem.Instance?.CheckHiddenStory("combat_win");

        if (!couldEvolveBefore && CanEvolve())
        {
            // ★ 提示减法: "可以进化了"横幅已删 — 进化红点(HUD+菜单)与战斗日志已三重覆盖, 不再叠加横幅
            AddCombatLog("<color=#ffcc00>★ 进化点已足够！打开菜单→进化 解锁新能力</color>");
        }

        // 让所有日志先渲染出来, 再切状态
        yield return null;
        yield return EndCombatCo(true);
        GameManager.Instance.NotifyPlayerStatsChanged();
    }

    private int _consecutiveDeaths = 0;

    private void OnPlayerDefeated()
    {
        AudioManager.Instance?.PlaySFX("death");
        var player = GameManager.Instance.Player;

        // death_save 遗产效果：拦截致死伤害，恢复10%HP
        if (player.deathSaveAvailable)
        {
            player.deathSaveAvailable = false;
            player.hp = Mathf.Max(1, Mathf.RoundToInt(player.maxHp * 0.1f));
            AddCombatLog("<color=#a040f0>★ 遗产发动：死亡拯救！恢复10%HP</color>");
            EventBus.Emit(EventTypes.PlayerStatsChanged);
            return;
        }

        AddCombatLog("<color=#ff006e><b>// 宿主死亡 //</b></color>");
        player.deathsThisRun++;  // 结算评级统计
        MetaProgressSystem.Instance?.OnDeath();
        EventBus.Emit(EventTypes.HostDeath);

        _consecutiveDeaths++;
        player.deathReviveCharges = Mathf.Max(0, player.deathReviveCharges);

        // 标记当前形态所在的卡槽为死亡
        MarkCurrentFormAsDead(player);

        // 检查是否还有存活的备用卡槽（非当前、非死亡）
        bool hasAliveBackup = false;
        for (int i = 0; i < player.ownedForms.Count; i++)
        {
            string formId = player.ownedForms[i];
            bool isDead = i < player.deadForms.Count && player.deadForms[i];

            if (i == player.ownedForms.IndexOf(player.currentFormId)) continue;
            if (isDead) continue;

            hasAliveBackup = true;
            break;
        }

        if (hasAliveBackup)
        {
            // 还有存活形态（包括本命），弹出切换选择
            ShowingDeathFormSelect = true;
        }
        else
        {
            // 所有卡槽全部死亡 → 弹回滚页面
            int epPenalty = Mathf.Min(2000, 500 + GameManager.Instance.CurrentFloor * 50);
            bool hasAnchor = AnchorSystem.Instance != null && AnchorSystem.Instance.HasActiveAnchor();

            DeathRollbackEpCost = epPenalty;
            DeathRollbackAnchorFloor = hasAnchor ? AnchorSystem.Instance.GetCurrentAnchorFloor() : 0;
            ShowingDeathRollback = true;
        }
    }

    void MarkCurrentFormAsDead(GameManager.PlayerData player)
    {
        int currentIndex = player.ownedForms.IndexOf(player.currentFormId);
        if (currentIndex >= 0)
        {
            while (player.deadForms.Count <= currentIndex)
            {
                player.deadForms.Add(false);
            }
            player.deadForms[currentIndex] = true;
            AddCombatLog($"<color=#ff4444>✖ {GetDisplayName(player.currentFormId)} 形态已死亡，无法再切换</color>");
            if (player.currentFormId != "human")
            {
                AddCombatLog("<color=#aaaaaa>   击败新宿主可获得替代形态</color>");
            }
        }
    }

    private void TriggerDeathReport()
    {
        GameManager.Instance?.GameOver();
        GenerateRunReport(false, "宿主崩坏");
    }

    private void OnShortModeTimeUp()
    {
        AddCombatLog("<color=#ffaa00><b>// 闯塔时间耗尽 //</b></color>");
        CurrentScreen = RunScreen.GameOver;
        GameManager.Instance.ChangeState(GameManager.GameState.GameOver);
        GenerateRunReport(false, "时间耗尽");
    }

    public void ChooseDeathRollback(bool doRollback)
    {
        ShowingDeathRollback = false;
        var player = GameManager.Instance.Player;

        // ★ vNext 埋点: 死亡回滚选择 — 追踪多少玩家会花 EP 回滚、多少放弃
        EventBus.Emit(EventTypes.DeathRollbackChosen, doRollback, DeathRollbackEpCost, player?.evolutionPoints ?? 0);

        if (doRollback)
        {
            if (player.evolutionPoints >= DeathRollbackEpCost)
            {
                player.evolutionPoints -= DeathRollbackEpCost;
                AddCombatLog($" 记忆锚点激活 -{DeathRollbackEpCost}EP");
                AnchorSystem.Instance.UseAnchor(_consecutiveDeaths);
                return;
            }
            else
            {
                AddCombatLog($"<color=#ff006e>EP不足（{player.evolutionPoints}/{DeathRollbackEpCost}），回滚失败</color>");
                AudioManager.Instance?.PlaySFX("error");
            }
        }

        AddCombatLog("意识消散...");
        CurrentScreen = RunScreen.GameOver;
        TriggerDeathReport();
    }

    public void GenerateRunReport(bool victory, string cause)
    {
        var player = GameManager.Instance.Player;
        float elapsed = Time.time - player.runStartTime;
        var mode = GameManager.Instance.CurrentMode;

        // ★ P0 埋点（原 vNext 注释实装）: run_end — 核心漏斗终点, 统计各模式胜率/时长/击杀数
        Analytics.Track("run_end",
            ("mode", mode.ToString()),
            ("won", victory),
            ("cause", cause),
            ("floor", CurrentFloorState?.floor ?? 1),
            ("duration_s", elapsed),
            ("pollution", player.pollution),
            ("kills", player.totalKillsThisRun));

        // EventBus.Emit 最多 3 参数, cause+elapsed 合成一个字符串
        string causeWithTime = $"{cause}|{elapsed:F1}s";
        EventBus.Emit(EventTypes.RunEnd, mode, victory, causeWithTime);
        if (victory)
        {
            EventBus.Emit(EventTypes.RunVictory, mode, CurrentFloorState?.floor ?? 1);
            // ★ P0 埋点（零成本顺手实装）: 到达结局 — 目前只有 Classic 有结局动画
            Analytics.Track("ending_reached", ("mode", mode.ToString()));
            EventBus.Emit(EventTypes.EndingReached, mode);
        }
        else
        {
            EventBus.Emit(EventTypes.RunDefeat, mode, cause, elapsed);
        }

        // ===== 渐进解锁检查：run 结束时统一触发 =====
        MetaProgressSystem.Instance?.OnRunComplete(mode, victory);

        if (mode == GameMode.Short)
        {
            bool wasFirstRun = PlayerPrefs.GetInt("FirstRunComplete", 0) == 0;
            if (wasFirstRun)
            {
                PlayerPrefs.SetInt("FirstRunComplete", 1);
            }

            // ═══ 一局全开：跑过 1 局（无论胜负）就解锁所有外围模块 ═══
            // 渐进阶梯解锁太苛刻，Short 通关本身难度高，新号跑完第一局就该看到完整菜单
            var unlock = ModuleUnlockSystem.Instance;
            if (unlock != null)
            {
                unlock.UnlockModules(
                    Module.Bestiary, Module.Shop,
                    Module.ClassicMode, Module.ExpeditionMode, Module.ChallengeMode,
                    Module.Achievements, Module.Archive,
                    Module.DailyReward, Module.Leaderboard, Module.EchoAltar
                );
            }
        }

        float currentDur = Time.time - player.currentFormStartTime;
        if (currentDur > player.longestFormDuration)
        {
            player.longestFormDuration = currentDur;
            player.longestFormId = player.currentFormId;
        }

        string longestName = player.longestFormId == "human" ? "基础形态" : GetDisplayName(player.longestFormId);

        // 原版模式标题
        string modeTitle, modeSubtitle;
        switch (mode)
        {
            case GameMode.Short:
                modeTitle = victory ? "暗影通关报告" : "暗影终止报告";
                modeSubtitle = "YOU · ARE · ME";
                break;
            case GameMode.Expedition:
            {
                int stage = GameManager.Instance.CurrentStage;
                int maxStage = GameManager.Instance.MaxStage;
                if (victory && stage >= maxStage)
                {
                    modeTitle = "远征全通关报告";
                    modeSubtitle = $"EXPEDITION · ALL {maxStage} STAGES CLEARED";
                }
                else
                {
                    modeTitle = victory ? "远征报告" : "远征终止报告";
                    modeSubtitle = victory ? "EXPEDITION · COMPLETE" : $"EXPEDITION · TERMINATED (STAGE {stage})";
                }
                break;
            }
            default:
                modeTitle = victory ? "宿命通关报告" : "宿命终止报告";
                modeSubtitle = victory ? "PARASITE TOWER · CLEARED" : "PARASITE TOWER · TERMINATED";
                break;
        }

        // 死因标签 — ★ 纯文字: 原来的 "攻/毒/辐" 单字图标拼进 deathCause, 报告副标题里像乱码 (用户反馈)
        string causeLabel;
        if (victory)
        {
            if (mode == GameMode.Expedition)
                causeLabel = GameManager.Instance.CurrentStage >= GameManager.Instance.MaxStage
                    ? $"远征全通关({GameManager.Instance.MaxStage}关)" : "远征完成";
            else
                causeLabel = mode == GameMode.Short ? "暗影完成" : "通关";
        }
        else
        {
            switch (cause)
            {
                case "宿主崩坏": causeLabel = "宿主崩坏"; break;
                case "污染失控": causeLabel = "污染失控"; break;
                case "时间耗尽": causeLabel = "时间耗尽"; break;
                default: causeLabel = cause; break;
            }
        }

        // ═══ 评分重构 — 进度为主轴, 全场表现为调节 (附身/击杀/Boss/死亡综合) ═══
        // 旧公式层数权重过低, 3 层靠刷杀数就能混到 A — 现在进度占 6 成且按模式归一化
        int floorReached = GameManager.Instance.CurrentFloor;
        int floorTotal = mode == GameMode.Classic ? 50 : mode == GameMode.Expedition ? 20 : 12;

        // 进度分 (0-600): 评级主轴 — 按各模式总层数归一化
        float floorRatio = Mathf.Clamp01((float)floorReached / floorTotal);
        int progressScore = Mathf.RoundToInt(floorRatio * 600f);

        // 表现分 (0-320): 击杀(上限120) / 附身(上限120) / Boss击杀(上限80) / 宿主死亡(-50/次)
        int killScore = Mathf.Min(120, player.totalKillsThisRun * 2);
        int possessScore = Mathf.Min(120, player.possessionCountThisRun * 15);
        int bossScore = Mathf.Min(80, player.bossKillsThisRun * 80);
        int performScore = Mathf.Max(0, killScore + possessScore + bossScore - player.deathsThisRun * 50);

        int score = progressScore + performScore;

        // Short 模式速通加分 (只影响残响收益, 不影响评级)
        if (mode == GameMode.Short && victory && elapsed < 300f)
            score += Mathf.RoundToInt((300f - elapsed) * 1f);

        // ═══ 评级 — 通关保底 S, 卓越表现才 SSS; 未通关按综合分 C/B/A ═══
        string rank;
        Color rankColor;
        if (victory)
        {
            if (player.deathsThisRun <= 1 && performScore >= 260) { rank = "SSS"; rankColor = new Color(1f, 0f, 0.43f); }
            else if (performScore >= 160) { rank = "SS"; rankColor = new Color(0f, 1f, 0.82f); }
            else { rank = "S"; rankColor = new Color(1f, 0.8f, 0f); }
        }
        else
        {
            if (score >= 500) { rank = "A"; rankColor = new Color(0.4f, 0.8f, 1f); }
            else if (score >= 300) { rank = "B"; rankColor = new Color(0.7f, 0.7f, 0.7f); }
            else { rank = "C"; rankColor = new Color(0.5f, 0.5f, 0.5f); }
        }

        // 残响奖励 — 评分收紧后统一用 score/2, 保持残响收益量级
        var reportConfig = DataConfigManager.Instance?.GetRunReportConfig();
        int echo;
        if (reportConfig != null)
            echo = score / 2 + (victory ? reportConfig.victoryBonus : reportConfig.defeatBonus);
        else
            echo = score / 2 + (victory ? 50 : 10);

        // 每周挑战额外奖励：通关 +100 残响
        if (mode == GameMode.Weekly && victory)
            echo += 100;

        // 章节进度（远征模式）
        string chapters = "";
        if (mode == GameMode.Expedition)
        {
            int floor = GameManager.Instance.CurrentFloor;
            chapters = (floor >= 1 ? "前厅" : "") + (floor >= 6 ? " · 裂变" : "") + (floor >= 11 ? " · 深层" : "") + (floor >= 16 ? " · 终域" : "");
        }

        var possessedForms = player.ownedForms.Where(f => f != "human").Select(f => GetDisplayName(f)).ToList();
        var legacyNames = LegacyManager.Instance?.GetActiveLegacies()?.Select(l => l.name).ToList() ?? new List<string>();
        var resonanceTriggers = _resonanceTriggersThisRun;
        string defeatAdvice = victory ? "" : GenerateDefeatAdvice(player);

        LastReport = new Report
        {
            isVictory = victory,
            modeName = modeTitle,
            deathCause = causeLabel,
            rank = rank,
            floorsReached = GameManager.Instance.CurrentFloor,
            maxFloors = GameManager.Instance.MaxFloor,
            possessions = player.possessionCountThisRun,
            kills = player.totalKillsThisRun,
            survivalSeconds = elapsed,
            longestHost = longestName,
            longestHostSeconds = player.longestFormDuration,
            maxPollution = player.maxPollutionReached,
            finalForm = player.currentFormId == "human" ? "基础形态" : GetDisplayName(player.currentFormId),
            score = score,
            echoReward = echo,
            legacyCount = LegacyManager.Instance?.GetLegacyCount() ?? 0,
            legacySummary = BuildLegacySummary(),
            pollutionTier = PollutionPassiveSystem.GetPollutionTier(player.pollution).label,
            formCount = player.ownedForms.Count,
            stagesCleared = mode == GameMode.Expedition ? GameManager.Instance.CurrentStage : 0,
            possessedForms = possessedForms,
            legacyNames = legacyNames,
            resonanceTriggers = resonanceTriggers,
            maxDamage = _maxDamageThisRun,
            maxDamageCombo = _maxDamageComboThisRun,
            defeatAdvice = defeatAdvice
        };

        // 残响奖励写入持久存储
        int currentEchoes = PlayerPrefs.GetInt("pt_meta_echoes", 0);
        PlayerPrefs.SetInt("pt_meta_echoes", currentEchoes + echo);
        PlayerPrefs.Save();

        LastMessage = $"{modeSubtitle}\n{modeTitle}";

        // Achievement triggers on run end
        if (victory)
        {
            // JS: 结局成就只在经典50层通关后解锁（triggerEnding 只在 floorCap=50 时触发）
            if (GameManager.Instance.CurrentMode == GameMode.Classic && GameManager.Instance.CurrentFloor >= 50)
            {
                string classId = player.selectedClass;
                AchievementManager.Instance?.UnlockAchievement(classId + "_end");
            }
            if (player.noDeathRun && GameManager.Instance.CurrentFloor >= 25)
                AchievementManager.Instance?.UnlockAchievement("no_death");
            if (player.pollution <= 0f && GameManager.Instance.CurrentFloor >= 25)
                AchievementManager.Instance?.UnlockAchievement("pollution0");

            if (GameManager.Instance.CurrentMode == GameMode.Expedition
                && GameManager.Instance.CurrentStage >= GameManager.Instance.MaxStage)
                MetaProgressSystem.Instance?.OnExpeditionFullClear();
        }
    }

}