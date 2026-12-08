using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using BioAssembly;

public partial class CompleteGameSystem
{
    public void OnResonanceTriggered(string resonanceName)
    {
        if (!_resonanceTriggersThisRun.Contains(resonanceName))
            _resonanceTriggersThisRun.Add(resonanceName);
    }

    string GenerateDefeatAdvice(GameManager.PlayerData player)
    {
        var legacyManager = LegacyManager.Instance;
        var legacies = legacyManager?.GetActiveLegacies() ?? new List<LegacyAbility>();
        float pollution = player.pollution;
        int ownedForms = player.ownedForms.Count;

        if (pollution >= 80f && !legacies.Any(l => l.effectType == "regen" || l.effectType == "lifesteal"))
            return "你在高污染状态下缺少生存遗产，试试携带吸血或恢复类遗产";

        if (pollution >= 60f && !legacies.Any(l => l.effectType == "DefenseBonus" || l.effectType == "DamageReduction"))
            return "高污染会降低防御，建议携带防御类遗产抵消负面效果";

        if (_resonanceTriggersThisRun.Count == 0 && ownedForms >= 3)
            return "你拥有多个形态但未触发共鸣，战斗中尝试切换形态获得增益";

        if (player.possessionCountThisRun == 0 && GameManager.Instance.CurrentFloor >= 5)
            return "尽快附身敌人获取更强形态，不要一直使用本命战斗";

        if (legacies.Count == 0 && GameManager.Instance.CurrentFloor >= 5)
            return "获取遗产能大幅提升战力，记得在附身后选择遗产";

        if (pollution < 30f && ownedForms >= 2)
            return "适度提升污染可增强攻击力，不必完全保持低污染";

        var offensiveLegacies = legacies.Count(l => l.effectType == "AttackBonus" || l.effectType == "crit_rate");
        var defensiveLegacies = legacies.Count(l => l.effectType == "DefenseBonus" || l.effectType == "DamageReduction" || l.effectType == "Evasion");
        
        if (offensiveLegacies >= 2 && defensiveLegacies == 0)
            return "你的构筑偏重攻击缺少生存，建议搭配防御类遗产";

        if (defensiveLegacies >= 2 && offensiveLegacies == 0)
            return "你的构筑偏重防御缺少输出，建议搭配攻击类遗产";

        return "";
    }

    string GetFormBaseType(string formId)
    {
        // 去掉形态ID的编号后缀（如 dog_1234 → dog）
        if (string.IsNullOrEmpty(formId)) return formId;
        int underscoreIndex = formId.LastIndexOf('_');
        if (underscoreIndex > 0)
        {
            string suffix = formId.Substring(underscoreIndex + 1);
            if (int.TryParse(suffix, out _))
            {
                return formId.Substring(0, underscoreIndex);
            }
        }
        return formId;
    }

    string BuildLegacySummary()
    {
        var legs = LegacyManager.Instance?.GetEquippedLegacies();
        if (legs == null || legs.Count == 0) return "无";
        return string.Join(" ", legs.Select(l => $"{l.icon}{l.name}"));
    }

    public bool IsOnlyBaseFormAlive()
    {
        var player = GameManager.Instance.Player;

        if (player.ownedForms.Count <= 1)
        {
            return false;
        }

        bool hasAliveNonBase = false;
        for (int i = 0; i < player.ownedForms.Count; i++)
        {
            string formId = player.ownedForms[i];
            if (formId == "human") continue;

            bool isDead = i < player.deadForms.Count && player.deadForms[i];
            if (!isDead)
            {
                hasAliveNonBase = true;
                break;
            }
        }

        if (hasAliveNonBase)
        {
            return false;
        }

        return true;
    }

    public bool CanAcceptNewForm()
    {
        var player = GameManager.Instance.Player;

        // 只剩本命英雄存活时不能附身
        if (IsOnlyBaseFormAlive()) return false;

        // 有空位可以直接添加
        int deadCount = 0;
        for (int i = 0; i < player.ownedForms.Count && i < player.deadForms.Count; i++)
            if (player.deadForms[i]) deadCount++;
        int aliveCount = player.ownedForms.Count - deadCount;
        if (aliveCount < player.formSlots - deadCount)
            return true;

        // 卡槽满了，但有非human的活形态可替换
        for (int i = 0; i < player.ownedForms.Count; i++)
        {
            bool isDead = i < player.deadForms.Count && player.deadForms[i];
            if (isDead) continue;
            if (player.ownedForms[i] == "human") continue;
            return true;
        }

        return false;
    }

    public void OnFormReplaceSelected(int originalIndex)
    {
        ShowingFormReplace = false;
        FormReplaceFromPossess = false;
        var player = GameManager.Instance.Player;

        if (originalIndex >= 0 && originalIndex < player.ownedForms.Count && _pendingPossessFormId != null)
        {
            string replacedOldFormId = player.ownedForms[originalIndex];
            player.ownedForms[originalIndex] = _pendingPossessFormId;
            if (!string.IsNullOrEmpty(replacedOldFormId) && replacedOldFormId != "human")
                EventBus.Emit(EventTypes.FormReplaced, replacedOldFormId);
        }

        if (_pendingPossessCallback != null)
        {
            _pendingPossessCallback.Invoke();
            _pendingPossessCallback = null;
            _pendingPossessFormId = null;
        }
    }

    public void CancelFormReplace()
    {
        ShowingFormReplace = false;
        _pendingPossessCallback = null;
        _pendingPossessFormId = null;
        // ★ 合并弹窗后区分来源: 仅附身流程取消才结束战斗, 获得新形态的取消只关弹窗
        if (FormReplaceFromPossess)
        {
            AddCombatLog("放弃附身");
            EndCombat(true);
        }
        FormReplaceFromPossess = false;
    }

    public bool FormReplaceFromPossess { get; private set; }

    /// <summary>通用形态替换请求 (获得新形态时槽满) — 复用附身的 ShowingFormReplace 大弹窗.
    /// 原 FormSlotFull 事件小弹窗已废弃, 两场景统一一套 UI.</summary>
    public void RequestFormReplace(string newFormId)
    {
        var player = GameManager.Instance.Player;
        var options = new List<(int index, string formId)>();
        for (int i = 0; i < player.ownedForms.Count; i++)
        {
            bool isDead = i < player.deadForms.Count && player.deadForms[i];
            if (isDead) continue;
            if (player.ownedForms[i] == "human") continue;
            options.Add((i, player.ownedForms[i]));
        }

        if (options.Count == 0) return;

        FormReplaceOptions = options;
        _pendingPossessFormId = newFormId;
        _pendingPossessCallback = null;  // 非附身场景: 替换后无需续流程, OnFormReplaceSelected 直接生效
        FormReplaceFromPossess = false;
        ShowingFormReplace = true;
    }

    System.Collections.IEnumerator ContinuePossessAfterSelectionCo(string newFormId, MonsterRuntime target, GameManager.PlayerData player, string oldFormId, bool fullHpInherit, int extraPollution)
    {
        int oldMaxHp = player.maxHp; // LoadForm 前保存, 威压满血继承保底用

        // 使用LoadForm计算属性（与PlayerSwitchForm保持一致）
        LoadForm(newFormId);
        ApplyResonanceBonuses(newFormId);

        // 等一帧让 UI 刷新形态切换
        yield return null;

        // 继承怪物技能
        player.traits.Clear();
        if (target.traits != null)
            player.traits.AddRange(target.traits);
        if (player.traits.Count > 0)
            AudioManager.Instance?.PlaySFX("trait");

        // 污染变异检查
        if (player.traits.Count > 0 && PollutionPassiveSystem.ShouldMutateTrait(player.pollution))
        {
            int mutIdx = UnityEngine.Random.Range(0, player.traits.Count);
            string oldTrait = player.traits[mutIdx];
            string newTrait = PollutionPassiveSystem.MutateTrait(oldTrait);
            player.traits[mutIdx] = newTrait;
            AddCombatLog($"<color=#ff6600>怒 污染变异: {oldTrait} → {newTrait}</color>");
            yield return new WaitForSeconds(0.15f);
        }

        player.baseMaxHp = player.maxHp;
        player.baseAttack = player.attack;
        player.baseDefense = player.defense;

        // [生] 卡槽满路径也需要重新推器官加成 — 器官在 InstallOrgansFromMonster 里已装好
        var bas = BioAssemblySystem.Instance;
        if (bas != null)
        {
            bas.ApplyStatsToPlayer();
            var hud = BioAssemblyHUD.Instance;
            if (hud != null) hud.ForceRefresh();
        }

        // [吸血] 最终血量继承（必须在 ApplyStatsToPlayer 之后!）
        if (fullHpInherit)
        {
            player.maxHp = Mathf.Max(player.maxHp, oldMaxHp);
            player.hp = player.maxHp;
            AddCombatLog($"∿ 威压成功: 满血继承 {player.hp}/{player.maxHp}");
        }
        else
        {
            int minHp = Mathf.Max(1, Mathf.RoundToInt(player.maxHp * 0.10f));
            float hpRatio = target.maxHp > 0 ? target.hp / (float)target.maxHp : 1f;
            int targetInherited = Mathf.Max(1, Mathf.Min(player.maxHp, Mathf.RoundToInt(player.maxHp * Mathf.Clamp01(hpRatio))));
            player.hp = Mathf.Max(minHp, targetInherited);
            AddCombatLog($"∿ 意识融合: 继承目标血量 → 附身 {player.hp}/{player.maxHp}");
        }
        yield return new WaitForSeconds(0.2f);

        // 保存到formHpMap (最终值)
        player.formHpMap[newFormId] = player.hp;
        player.formMaxHpMap[newFormId] = player.maxHp;

        float basePol = 10f;
        float extraPol = extraPollution;
        var curveP2 = ModeFloorCurves.GetParams(GameManager.Instance.CurrentMode, GameManager.Instance.CurrentFloor, GameManager.Instance.CurrentStage);
        float bScaled = Mathf.Round(basePol * curveP2.possessPollMult);
        float eScaled = Mathf.Round(extraPol * curveP2.possessPollMult);
        float polAddCo = bScaled + eScaled;

        // Ghost Lv5 豁免
        if (player.selectedClass == "ghost" && EvolutionLevel >= 5) polAddCo = 0;

        // 保底
        if (polAddCo <= 0 && !(player.selectedClass == "ghost" && EvolutionLevel >= 5))
            polAddCo = Mathf.Max(1f, bScaled * 0.3f);

        AddCombatLog($"附身污染 +{Mathf.Max(0, polAddCo):F0}");
        PollutionSystem.Instance.GainPollution(Mathf.Max(0, polAddCo));
        yield return null; // 让污染条刷新

        player.possessionCountThisRun++;

        AddCombatLog($"附身→{GetDisplayName(newFormId)} HP:{player.hp}/{player.maxHp} ATK:{player.attack} DEF:{player.defense}");
        yield return new WaitForSeconds(0.3f);

        GameManager.Instance.NotifyPlayerStatsChanged();
        CanvasUIManager.Instance?.SyncCombat(this, player);

        yield return EndCombatCo(true);
        yield break;
    }

    public void TryPossess(string type)
    {
        if (CurrentEnemy == null || CurrentScreen != RunScreen.Combat) return;
        if (_isCombatActionBusy) return; // 防重入: 不能在攻击/防御/终极技过程中附身

        var player = GameManager.Instance.Player;
        var target = CurrentEnemy;

        // ===== BioAssembly 体系: 附身检查升级 =====
        // 过去被卡: IsOnlyBaseFormAlive() + CanAcceptNewForm() (旧形态卡槽体系)
        // 现在: 拼装是 BioAssembly 5 槽独立管理, 旧形态卡槽只 Warn 不 Block
        bool oldFormBlock = IsOnlyBaseFormAlive() || !CanAcceptNewForm();
        if (oldFormBlock)
        {
            // 旧卡槽满了 → 器官拼装照样能装 (BioAssembly 自己管 5 槽)
            // 但形态切换可能失败, 给个提示让玩家知道是"器官拿到了但形态槽满"
            AddCombatLog("形态卡槽有限, 但器官拼装不受限制 (可继续附身)");
        }

        // 加入：100%成功，跳过概率判定 — 但仍然走 QTE + 拼装流程
        if (type == "join")
        {
            AddCombatLog($"巨 [join] 强行附身成功！(100%)");
            AudioManager.Instance?.PlaySFX("possess");

            // 寄生乐园：附身成功 +20 污染
            if (ActiveSignature != null && ActiveSignature.id == "parasiteParadise")
                PollutionSystem.Instance.GainPollution(20);

            // 走完整 QTE + 拼装流程 (和其他成功路径一致)
            StartCoroutine(PossessWithQTECoroutine(type, false, 15));

            // 强制附身成功 → S0→S1
            // S2 由 OnFloorEnter(floor>=3) 推进
            if (TutorialStage < 1) AdvanceTutorialStage(1);
            return;
        }

        // 基础成功率（改: baseRate 0.4→0.55 + defResist 0.005→0.003, 让附身更容易触发）
        float hpRatio = target.maxHp > 0 ? (float)target.hp / target.maxHp : 0.5f;
        float hpFactor = Mathf.Max(0f, 1f - hpRatio * 0.6f);
        float defResist = Mathf.Min(0.10f, target.def * 0.003f);
        float baseRate = 0.55f * hpFactor - defResist + player.possessionBonus;

        // 策略修正
        float finalRate = baseRate;
        bool fullHpInherit = false;
        bool affinityBonus = false;
        int extraPollution = 0;

        switch (type)
        {
            case "intimidate":
                finalRate = baseRate - 0.2f;
                fullHpInherit = true;
                extraPollution = 0;
                break;
            case "trade":
                finalRate = baseRate + 0.2f;
                extraPollution = 10;
                break;
            case "resonance":
                finalRate = baseRate + 0.1f;
                affinityBonus = true;
                extraPollution = -5;
                break;
        }

        // 怪物心理倾向匹配 +15%
        string bias = GetMonsterBias(target.id);
        if (bias == type)
        {
            finalRate += 0.15f;
            AddCombatLog("★ 意识松动！倾向匹配+15%");
        }

        // F1 看门犬 — 只有威压 100% 成功 (新手引导)
        // 其他方式 (交易/共鸣/加入) 按正常成功率
        bool isTutorialDog = target.id == "dog" && GameManager.Instance.CurrentFloor == 1 && type == "intimidate";
        
        // 首局第一次附身必成 (保留)
        bool isFirstPossession = _firstPossession && PlayerPrefs.GetInt("FirstRunComplete", 0) == 0;
        if (isTutorialDog || isFirstPossession) finalRate = 1f;

        finalRate = Mathf.Clamp(finalRate, 0.01f, 0.95f);
        if (isTutorialDog || isFirstPossession) finalRate = 1f;

        int ratePercent = Mathf.RoundToInt(finalRate * 100);

        if (UnityEngine.Random.value < finalRate)
        {
            // === 成功 ===
            if (affinityBonus)
            {
                int bond = player.formBondCounts.ContainsKey(target.id) ? player.formBondCounts[target.id] : 0;
                player.formBondCounts[target.id] = bond + 1;
                AddCombatLog($"ATK 共鸣羁绊+1 (当前{bond + 1}次)");
            }
            if (type == "intimidate")
            {
                player.evolutionPoints += 50;
                AddCombatLog("† 威压成功！额外+50EP");
            }

            AddCombatLog($"巨 [{type}] 附身成功！({ratePercent}%)");
            AudioManager.Instance?.PlaySFX("possess");

            // 跨局羁绊统计 + 可视化通知
            MetaProgressSystem.Instance?.OnFormBondIncrease(target.id, 1);
            int bondNow = player.formBondCounts.ContainsKey(target.id) ? player.formBondCounts[target.id] : 0;
            int bondLv = Mathf.Clamp(bondNow / 3, 0, 5);
            if (bondNow > 0 && bondNow % 3 == 0)
                CanvasUIManager.Instance?.ShowFlashBanner($"ATK {target.name} 羁绊 Lv.{bondLv}！ATK/DEF +{bondLv * 5}%", new Color(0.65f, 0.25f, 0.95f), 2f);

            // 寄生乐园：附身成功 +20 污染
            if (ActiveSignature != null && ActiveSignature.id == "parasiteParadise")
            {
                PollutionSystem.Instance.GainPollution(20);
                AddCombatLog("★ 寄生乐园 — 污染+20");
            }

            // === 先觉醒 QTE (阻塞) — 过了才真正附身 ===
            StartCoroutine(PossessWithQTECoroutine(type, fullHpInherit, extraPollution));
            // 注意：S2(拼装系统) 由 OnFloorEnter(floor>=3) 统一推进 — 这里不单独推
        }
        else
        {
            // === 失败 — 按策略分层后果 ===
            // 污染惩罚已对齐预览面板 CalcPollutionPreview（基础 10 + 策略修正）
            // 威压/共鸣/交易 各自已有战斗惩罚（扣血/扣防/敌人狂暴），污染不应叠加翻倍
            AudioManager.Instance?.PlaySFX("possessFail");
            ScreenEffectsManager.Instance?.FlashPossessFail();
            int failPol = 5;
            if (type == "intimidate")
            {
                int bkDmg = Mathf.FloorToInt(player.maxHp * 0.3f);
                player.hp = Mathf.Max(1, player.hp - bkDmg);
                target.atk = Mathf.FloorToInt(target.atk * 1.5f);
                failPol = 10;  // 对齐预览面板 CalcPollutionPreview(10, 0) = 10
                AddCombatLog($"<color=#ff006e>◆◆◆ 反噬！</color> <color=#ff6b35>HP-{bkDmg}</color> <color=#ffcc00>{target.name}狂暴ATK×1.5</color> <color=#ff006e>污染+{failPol}</color>");
            }
            else if (type == "resonance")
            {
                int defLoss = Mathf.Max(1, Mathf.FloorToInt(player.defense * 0.3f));
                player.defense = Mathf.Max(0, player.defense - defLoss);
                int mHeal = Mathf.FloorToInt(target.maxHp * 0.3f);
                target.hp = Mathf.Min(target.maxHp, target.hp + mHeal);
                failPol = 5;  // 共鸣本身污染低 (10-5=5)，失败也不该惩罚过重
                AddCombatLog($"<color=#ff006e>◆◆◆ 意识割裂！</color> <color=#00c8ff>防御-{defLoss}</color> <color=#00ffd0>{target.name}回复{mHeal}HP</color> <color=#ff006e>污染+{failPol}</color>");
            }
            else
            {
                target.atk = Mathf.FloorToInt(target.atk * 1.5f);
                failPol = 5;
                AddCombatLog($"<color=#ff006e>◆◆◆ 交易被识破！</color> <color=#ffcc00>{target.name}狂暴ATK×1.5</color> <color=#ff006e>污染+{failPol}</color>");
            }

            PollutionSystem.Instance.GainPollution(failPol);
            GameManager.Instance.NotifyPlayerStatsChanged();

            // 附身失败后，当前形态破裂，本战斗内无法再次寄生
            player.formBroken = true;

            // 失败后不结束战斗，敌人回合
            EnemyTurn(false);
        }
    }


    // ————————————————————————————————————————
    /// <summary>附身协程：先觉醒 QTE，过了才真正附身</summary>
    System.Collections.IEnumerator PossessWithQTECoroutine(string type, bool fullHpInherit, int extraPollution)
    {
        var player = GameManager.Instance.Player;
        var target = CurrentEnemy;

        // 附身流程开启 → 清共生面板 (避免遮挡器官选择面板)
        SymbioticFormSystem.Instance?.EndCombat();

        // 先跑 QTE (阻塞) — 这是附身的"意识连接"关卡，玩家必须交互
        var qte = PossessionQTESystem.Instance;
        QTEResult status = QTEResult.Fail;
        if (qte != null)
        {
            // ★ QTE 界面本身就是"意识连接"演出 — 不再额外弹 Banner (用户反馈提示过多)
            bool firstTutorial = TutorialStage < 1;
            yield return qte.RunQTEAndWait(target.name, target.id, firstTutorial);
            status = qte.LastStatus;
        }

        switch (status)
        {
            case QTEResult.Perfect:
                // ★ QTE 完美 → 用更华丽的 possession_success 3段 chord+sweep
                AudioManager.Instance?.PlaySFX("possession_success");
                AddCombatLog("<color=#00ffd0>★ 神经连接完美！觉醒成功！</color>");
                PollutionSystem.Instance?.ReducePollution(5f);
                player.evolutionPoints += 50;
                CanvasUIManager.Instance?.ShowFlashBanner("★ 神经觉醒！+50EP 污染-5%", new Color(0.3f, 1f, 0.7f), 2f);
                MetaProgressSystem.Instance?.OnFormBondIncrease(target.id, 1);
                extraPollution = Mathf.Max(extraPollution - 5, -10);
                // ★ 血量继承严格按策略: 威压=满血, 交易/共鸣=按怪物当前血量比例
                //   QTE Perfect 不再额外满血 (Perfect 奖励已足够: +50EP 污染-5 羁绊+1)

                // Step 2: 弹器官选择面板
                LogHelper.Debug($"[PossessWithQTE] QTE Perfect! monsterId={target.id}, 准备 InstallOrgansFromMonster");
                yield return InstallOrgansFromMonster(target.id);

                yield return ExecutePossessSuccess(fullHpInherit, extraPollution);
                break;

            case QTEResult.Fail:
                // ★ QTE 有错但连完 → 基础附身音
                AudioManager.Instance?.PlaySFX("possess");
                AddCombatLog("<color=#ffaa00>⚠ 意识连接有噪点... 附身成功, 但觉醒缺失</color>");
                PollutionSystem.Instance?.GainPollution(5f);

                // Step 2: 弹器官选择面板 (有器官但少奖励)
                yield return InstallOrgansFromMonster(target.id);

                yield return ExecutePossessSuccess(fullHpInherit, extraPollution + 5);
                break;

            case QTEResult.Timeout:
                // ★ QTE 超时 = 连接断裂 → 失败音 (策略层已成功, 但 QTE 层失败)
                AudioManager.Instance?.PlaySFX("possessFail");
                AddCombatLog("<color=#ff006e>爆 连接断裂！意识被敌人反噬！附身失败！</color>");
                PollutionSystem.Instance?.GainPollution(15f);  // 连接断裂比普通失败更重 (Timeout → 15, Fail → 5)
                CanvasUIManager.Instance?.ShowFlashBanner("爆 连接断裂 附身失败", new Color(1f, 0.3f, 0.3f), 1.8f);
                // ★ 连接断裂 = 附身失败 → 本战斗内无法再寄生 (和策略失败一致)
                player.formBroken = true;
                // 附身窗口关闭 — 防止玩家还能点附身按钮
                target._possessWindowUsed = true;
                // 敌人趁机反击一次
                yield return new WaitForSeconds(0.25f);
                EnemyTurn(false);
                break;
        }
    }

    /// <summary>
    /// Step 2: 从目标怪身上选器官 → 装入 BioAssemblySystem → 触发 combo
    /// 阻塞协程: 弹出 OrganSelectPanel, 等玩家确认后安装
    /// </summary>
    System.Collections.IEnumerator InstallOrgansFromMonster(string monsterId)
    {
        LogHelper.Debug($"[InstallOrgansFromMonster] 开始! monsterId={monsterId}");
        var osp = OrganSelectPanel.Instance;
        var bas = BioAssemblySystem.Instance;
        if (osp == null || bas == null)
        {
            UnityEngine.Debug.LogError($"[InstallOrgansFromMonster] osp={osp != null}, bas={bas != null} — 协程提前退出!");
            yield break;
        }

        // 首次弹出器官选择面板 → 如果 S2 已开则触发"拆器官"引导
        // 注意：S2 由 OnFloorEnter(floor>=3) 推进 — F2 附身时面板仍弹出但不触发拼装引导
        CheckTutorial("firstOrganPanel");

        bool done = false;
        osp.Show(monsterId, pickedOrgans =>
        {
            if (pickedOrgans != null && pickedOrgans.Count > 0)
            {
                // 先记住安装前的 Combo 列表, 后面对比哪些是新触发的
                var oldCombos = new HashSet<string>();
                foreach (var c in bas.DetectAllCombos()) oldCombos.Add(c.ruleId);

                var combos = bas.InstallFromMonster(pickedOrgans);

                // — 详细拼装日志: 压缩为单行流 (用户反馈: 每器官多行刷屏太杂) —
                var organParts = new List<string>();
                foreach (var organ in pickedOrgans)
                {
                    var attrs = new List<string>();
                    if (organ.atkBonus != 0) attrs.Add($"ATK{(organ.atkBonus > 0 ? "+" : "")}{organ.atkBonus}");
                    if (organ.hpBonus != 0)  attrs.Add($"HP{(organ.hpBonus > 0 ? "+" : "")}{organ.hpBonus}");
                    if (organ.defBonus != 0) attrs.Add($"DEF{(organ.defBonus > 0 ? "+" : "")}{organ.defBonus}");
                    var part = $"{organ.iconChar}{organ.displayName}";
                    if (attrs.Count > 0) part += "(" + string.Join(" ", attrs) + ")";
                    if (organ.passiveType != BioAssembly.PassiveEffect.None)
                        part += $"[{BioAssemblyHelper.PassiveDisplayName(organ.passiveType, organ.passiveValue)}]";
                    organParts.Add(part);
                }
                AddCombatLog($"[生] 拼装×{pickedOrgans.Count}: {string.Join(" · ", organParts)}");

                // — 首次安装器官 → "宿主槽"引导 —
                CheckTutorial("firstOrganInstall");

                // — 新触发的 Combo —
                var newCombos = combos.Where(c => !oldCombos.Contains(c.ruleId)).ToList();
                if (newCombos.Count > 0)
                {
                    AddCombatLog($"★ <b>新 Combo 激活!</b>");
                    foreach (var c in newCombos)
                        AddCombatLog($"  {c.emoji} {c.displayName}");

                    // — 首次 Combo 触发 —
                    CheckTutorial("firstCombo");
                }

                // ★ 教学局核心循环演示: 教学犬拼装完成时同步讲解「击杀→附身→拼装→Combo」
                //   (教学犬仅在教学局 F1 出现, dog 是教学局的精确标志)
                if (monsterId == "dog")
                {
                    TutorialManager.Instance?.PlayCoreLoopDemo(
                        pickedOrgans.Count, newCombos.Count,
                        newCombos.Count > 0 ? newCombos[0].displayName : "");
                }
                else if (combos.Count > 0)
                {
                    // 没有新触发, 但已有 Combo 仍在 — 只提示已装器官
                }
            }
            done = true;
        });

        // 阻塞等玩家确认 — 但加场景 guard: 切状态自动 ForceClose, 不卡死协程
        float timeout = 90f;
        float elapsed = 0f;
        while (!done && osp.IsShowing)
        {
            // 场景切走 (非 Combat) → 自动关闭, 协程安全退出
            if (GameManager.Instance == null
                || GameManager.Instance.CurrentState != GameManager.GameState.Combat)
            {
                osp.ForceClose();
                break;
            }
            // 安全兜底: 90 秒超时自动关闭
            elapsed += Time.deltaTime;
            osp.UpdateCountdown(Mathf.Max(0f, timeout - elapsed));
            if (elapsed > timeout) { osp.ForceClose(); break; }
            yield return null;
        }
        yield return new WaitForSeconds(0.1f);
    }

    System.Collections.IEnumerator ExecutePossessSuccess(bool fullHpInherit, int extraPollution)
    {
        var player = GameManager.Instance.Player;
        var target = CurrentEnemy;
        if (target == null) yield break;

        TutorialManager.Instance?.RecordAction(TutorialAction.Possess);

        // 保存旧形态HP和maxHp
        player.formHpMap[player.currentFormId] = player.hp;
        player.formMaxHpMap[player.currentFormId] = player.maxHp;
        int oldMaxHp = player.maxHp; // 威压满血继承保底用

        EventBus.Emit(EventTypes.PossessStart);

        string oldFormId = player.currentFormId;

        // 保存旧形态到槽
        if (!player.ownedForms.Contains(oldFormId))
            player.ownedForms.Add(oldFormId);

        // 添加新形态到槽
        string newFormId = target.id;
        
        // 检查是否已有同种形态（直接覆盖）
        bool hasSameType = false;
        for (int i = 0; i < player.ownedForms.Count; i++)
        {
            // 同种形态直接覆盖（去掉编号后缀比较）
            string existingForm = player.ownedForms[i];
            if (GetFormBaseType(existingForm) == GetFormBaseType(newFormId))
            {
                player.ownedForms[i] = newFormId;
                hasSameType = true;
                EventBus.Emit(EventTypes.FormReplaced, existingForm);
                break;
            }
        }
        
        // 如果没有同种形态，需要检查槽位
        if (!hasSameType)
        {
            // 计算活卡槽数和死亡卡槽数
            int deadCount = 0;
            for (int i = 0; i < player.ownedForms.Count && i < player.deadForms.Count; i++)
                if (player.deadForms[i]) deadCount++;
            int aliveCount = player.ownedForms.Count - deadCount;
            // 剩余卡槽 = formSlots 总槽 - 已占用的 ownedForms (活的+死的都占槽)
            int availableSlots = Mathf.Max(0, player.formSlots - player.ownedForms.Count);

            if (availableSlots > 0 && aliveCount < player.formSlots - deadCount)
            {
                player.ownedForms.Add(newFormId);
                while (player.deadForms.Count < player.ownedForms.Count)
                    player.deadForms.Add(false);
            }
            else
            {
                // 卡槽满了，弹出选择面板让玩家选替换哪个
                var options = new List<(int index, string formId)>();
                for (int i = 0; i < player.ownedForms.Count; i++)
                {
                    bool isDead = i < player.deadForms.Count && player.deadForms[i];
                    if (isDead) continue;
                    if (player.ownedForms[i] == "human") continue;
                    options.Add((i, player.ownedForms[i]));
                }

                if (options.Count > 1)
                {
                    FormReplaceOptions = options;
                    _pendingPossessFormId = newFormId;
                    _pendingPossessCallback = () => StartCoroutine(ContinuePossessAfterSelectionCo(newFormId, target, player, oldFormId, fullHpInherit, extraPollution));
                    ShowingFormReplace = true;
                    FormReplaceFromPossess = true;
                    yield break;
                }

                // 只有1个可替换，直接替换
                if (options.Count == 1)
                {
                    string replacedFormId = options[0].formId;
                    player.ownedForms[options[0].index] = newFormId;
                    EventBus.Emit(EventTypes.FormReplaced, replacedFormId);
                }
                else
                {
                    int currentIdx = player.ownedForms.IndexOf(oldFormId);
                    if (currentIdx >= 0 && oldFormId != "human")
                    {
                        player.ownedForms[currentIdx] = newFormId;
                        EventBus.Emit(EventTypes.FormReplaced, oldFormId);
                    }
                }
            }
        }

        // 使用LoadForm计算属性（与PlayerSwitchForm保持一致）
        LoadForm(newFormId);
        ApplyResonanceBonuses(newFormId);

        // 等一帧让 UI 刷新形态切换 + 器官安装后的属性变化
        yield return null;

        // 保存玩家原始特性（用于污染减免计算，必须在特性替换之前）
        var originalTraits = new List<string>();
        if (player.traits != null)
            originalTraits.AddRange(player.traits);

        // 继承怪物技能
        player.traits.Clear();
        if (target.traits != null)
            player.traits.AddRange(target.traits);
        if (player.traits.Count > 0)
            AudioManager.Instance?.PlaySFX("trait");

        // 污染变异检查
        if (player.traits.Count > 0 && PollutionPassiveSystem.ShouldMutateTrait(player.pollution))
        {
            int mutIdx = UnityEngine.Random.Range(0, player.traits.Count);
            string oldTrait = player.traits[mutIdx];
            string newTrait = PollutionPassiveSystem.MutateTrait(oldTrait);
            player.traits[mutIdx] = newTrait;
            AddCombatLog($"<color=#ff6600>怒 污染变异: {oldTrait} → {newTrait}</color>");
        }

        // 更新基础值（防止形态切换时丢失）
        player.baseMaxHp = player.maxHp;
        player.baseAttack = player.attack;
        player.baseDefense = player.defense;

        // 污染计算（原版逻辑：基础10 + 额外 + 楼层乘数 + 特性减免）
        // ⚠ 基础污染 10 是附身的"核心代价"，extraPollution 只能增减额外部分
        // 不能让 extraPollution 把基础污染完全吃掉变成 0（如共鸣+Perfect）
        float basePollution = 10f;
        float extra = extraPollution;
        var curveP = ModeFloorCurves.GetParams(GameManager.Instance.CurrentMode, GameManager.Instance.CurrentFloor, GameManager.Instance.CurrentStage);
        float baseScaled = Mathf.Round(basePollution * curveP.possessPollMult);
        float extraScaled = Mathf.Round(extra * curveP.possessPollMult);
        float polAdd = baseScaled + extraScaled;

        // 特性减免（使用原始特性）— 只减免额外部分, 不碰基础
        float polResist = 0f;
        foreach (var trait in originalTraits)
        {
            if (trait == "净化") polResist += 0.5f;
            else if (trait == "寄生强化") polResist += 0.15f;
        }
        if (polResist > 0 && extraScaled > 0)
        {
            float reducedExtra = Mathf.FloorToInt(extraScaled * (1 - polResist));
            polAdd = baseScaled + reducedExtra;
            AddCombatLog($"<color=#00ffd0>DEF 污染抵抗: 减少{Mathf.RoundToInt(polResist * 100)}%</color>");
        }
        
        // Ghost Lv5: 附身免污染 — 只有真·幽灵精通才清零
        if (player.selectedClass == "ghost" && EvolutionLevel >= 5)
        {
            polAdd = 0;
            AddCombatLog("<color=#aaddff>DEF 幽灵精通: 附身免污染</color>");
        }

        // 保底: 基础污染不会被完全抵消 — 至少有 1 点代价
        if (polAdd <= 0 && !(player.selectedClass == "ghost" && EvolutionLevel >= 5))
        {
            polAdd = Mathf.Max(1f, baseScaled * 0.3f);
            AddCombatLog($"<color=#aaddff>DEF 意识连接稳定, 污染极低 +{polAdd:F0}</color>");
        }

        // ★ 污染数值并入下方附身汇总行 (用户反馈: 独立行提示过多)
        PollutionSystem.Instance.GainPollution(Mathf.Max(0, polAdd));

        // 让污染条 + UI 先刷新一帧
        yield return null;

        player.possessionCountThisRun++;
        MetaProgressSystem.Instance?.OnPossession();
        AchievementManager.Instance?.UpdateProgress("first_possess", 1);
        AchievementManager.Instance?.UpdateProgress("possess5", player.seenMonsterTypes.Count);
        AchievementManager.Instance?.UpdateProgress("possess10", player.seenMonsterTypes.Count);
        EventBus.Emit(EventTypes.PossessEnd);

        int oldHp = player.formHpMap.ContainsKey(oldFormId) ? player.formHpMap[oldFormId] : player.maxHp;
        int oldAtk = player.baseAttack;
        int oldDef = player.baseDefense;

        if (_firstPossession)
        {
            AddCombatLog($"<color=#ffd700>【首次附身】</color>");
            yield return new WaitForSeconds(0.15f);
            AddCombatLog($"<color=#00ff88>你成功夺取了 {GetDisplayName(newFormId)} 的身体！</color>");
            yield return new WaitForSeconds(0.15f);
            AddCombatLog($"<color=#00ff88>HP: {oldHp} → {player.hp}</color>");
            yield return new WaitForSeconds(0.15f);
            AddCombatLog($"<color=#ff6666>ATK: {oldAtk} → {player.attack}</color>");
            yield return new WaitForSeconds(0.15f);
            AddCombatLog($"<color=#6666ff>DEF: {oldDef} → {player.defense}</color>");
            yield return new WaitForSeconds(0.3f);
            _firstPossession = false;
            _firstPossessionSuccess = true;

            Analytics.Track("first_run_first_possession", 
                ("form_id", newFormId), 
                ("form_name", GetDisplayName(newFormId)),
                ("hp_gain", player.hp - oldHp),
                ("atk_gain", player.attack - oldAtk),
                ("def_gain", player.defense - oldDef),
                ("floor", GameManager.Instance.CurrentFloor));

            // 首次附身成功 → S0→S1（附身+QTE阶段）
            // S2(拼装系统) 由 OnFloorEnter 在 floor>=3 自动推进
            if (TutorialStage < 1) AdvanceTutorialStage(1);
        }
        else
        {
            // ★ 汇总信息挪到血量继承后合并为一条 (用户反馈: 提示过多)
        }

        StorySystem.Instance?.CheckHiddenStory("possess_success");

        // [生] 附身成功后显式刷新拼装系统 — LoadForm 重置了玩家基础属性,
        // ApplyStatsToPlayer 需要把器官加成重新推到 PlayerData 上!
        var bas = BioAssemblySystem.Instance;
        if (bas != null)
        {
            bas.ApplyStatsToPlayer();
            var hud = BioAssemblyHUD.Instance;
            if (hud != null) hud.ForceRefresh();
        }

        // [吸血] 最终血量继承（必须在 ApplyStatsToPlayer 之后!）
        // ApplyStatsToPlayer 会先减旧 cache 再加新器官加成, 可能拉低 maxHp
        if (fullHpInherit)
        {
            player.maxHp = Mathf.Max(player.maxHp, oldMaxHp);
            player.hp = player.maxHp;
            if (!_firstPossession)
                AddCombatLog($"巨 附身→{GetDisplayName(newFormId)} · 满血继承 {player.hp}/{player.maxHp} · ATK {player.attack} · DEF {player.defense} · 污染+{polAdd:F0}");
        }
        else
        {
            int minHp = Mathf.Max(1, Mathf.RoundToInt(player.maxHp * 0.10f));
            player.hp = Mathf.Max(1, Mathf.Min(player.maxHp, Mathf.RoundToInt(Mathf.Max(minHp, target.hp))));
            if (!_firstPossession)
                AddCombatLog($"巨 附身→{GetDisplayName(newFormId)} · 血量继承 {player.hp}/{player.maxHp} · ATK {player.attack} · DEF {player.defense} · 污染+{polAdd:F0}");
        }

        // 保存到formHpMap (最终值)
        player.formHpMap[newFormId] = player.hp;
        player.formMaxHpMap[newFormId] = player.maxHp;

        string[] newTraits = target.traits?.ToArray() ?? new string[0];

        // 等 0.3s 让玩家看清血量继承, 再进附身动画
        yield return new WaitForSeconds(0.3f);

        // 播附身动画, callback 置 null — 协程用 WaitUntil 等动画播完再继续
        PossessionCinematic.Instance?.Play(oldFormId, newFormId, GetDisplayName(newFormId), player.maxHp, player.attack, player.defense, oldHp, oldAtk, oldDef, newTraits, null);

        // 关键: 等附身动画完全播完再进入下一阶段 (OnEnemyDefeated 会切状态)
        yield return new WaitUntil(() => PossessionCinematic.Instance == null || !PossessionCinematic.Instance.IsPlaying);

        // 动画结束后, 顺序进入游戏状态流转 — 不再由 callback 异步触发
        yield return OnEnemyDefeatedCo(true);
        GameManager.Instance.NotifyPlayerStatsChanged();

        if (_firstPossessionSuccess)
        {
            CanvasUIManager.Instance?.ShowFlashBanner("这就是附身的力量！", new Color(0.3f, 0.8f, 1f), 3f);
        }
        // ★ 非首次的"变成更强"横幅已删 — 附身动画刚展示完新形态+属性, 每次再弹纯属刷屏

        yield break;
    }

    string GetMonsterBias(string monsterId)
    {
        // 原版怪物心理倾向
        switch (monsterId)
        {
            case "rat": case "slime": case "dog": case "bat": case "vine": case "worm": case "moth":
            case "shade": case "lurker": case "wraith": case "nightmare": case "horror": case "origin":
            case "boss4": case "boss5":
                return "resonance";
            case "roach": case "wolf": case "wasp": case "larva": case "mantis": case "scorpion": case "hydra":
            case "voidbeast": case "titan": case "chaos": case "voiddragon":
            case "boss1": case "boss2":
                return "intimidate";
            case "gecko": case "drone": case "spider": case "guard": case "beetle": case "watcher":
            case "deathknight": case "colossus": case "plague":
            case "boss3":
                return "trade";
            default: return "";
        }
    }

    // void 薄壳 — 同步入口 (给非协程调用方)
    public void EndCombat(bool victory) { EndCombatBody(victory); }

    // 协程版 — 给 OnEnemyDefeatedCo / ExecutePossessSuccess 等协程内部用
    private System.Collections.IEnumerator EndCombatCo(bool victory)
    {
        // 等一帧让前面的日志/飘字先渲染完, 再切场景
        yield return null;
        EndCombatBody(victory);
    }

    private void EndCombatBody(bool victory)
    {
        if (victory && CurrentEnemy != null)
        {
            GameManager.Instance.Player.totalKillsThisRun++;
        }

        EventBus.Emit(EventTypes.CombatEnd);
        if (victory)
            EventBus.Emit(EventTypes.CombatVictory);
        else
            EventBus.Emit(EventTypes.CombatDefeat);
        CorruptionSkillManager.Instance?.OnCombatEnd();
        SymbioticFormSystem.Instance?.EndCombat();

        PossessionCinematic.Instance?.ForceComplete();
        if (PossessionCinematic.Instance != null)
        {
            var go = PossessionCinematic.Instance.gameObject;
            Canvas canvas = go.GetComponentInChildren<Canvas>();
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        if (victory && InWaveDefense)
        {
            OnWaveMonsterDefeated();
            return;
        }

        GameManager.Instance.Player.formBroken = false;
        
        CurrentScreen = RunScreen.Exploration;
        AudioManager.Instance?.RestoreBGM(0.3f);
        CurrentEnemy = null;
        DismissSoftHint();
        DismissTutorial(null, true);
        GameManager.Instance.ChangeState(GameManager.GameState.Playing);
        GameManager.Instance.NotifyPlayerStatsChanged();
    }

    public void Rest()
    {
        if (CurrentScreen != RunScreen.Exploration) return;
        AudioManager.Instance?.PlaySFX("heal");
        var player = GameManager.Instance.Player;
        int heal = Mathf.RoundToInt(player.maxHp * 0.2f);
        if (ActiveChallengeModifier != null && ActiveChallengeModifier.healMult > 0f)
            heal = Mathf.RoundToInt(heal * ActiveChallengeModifier.healMult);
        player.hp = Mathf.Min(player.maxHp, player.hp + heal);
        if (!IsSoftHintShown("hint_rest"))
        {
            MarkSoftHintShown("hint_rest");
            AddCombatLog("<color=#88ff88>DEF 休息可恢复HP，合理利用休息站管理血量</color>");
        }
        LastMessage = $"休息恢复 {heal} HP。";
        GameManager.Instance.NotifyPlayerStatsChanged();
    }

}