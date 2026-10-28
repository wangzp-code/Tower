using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using BioAssembly;

/// <summary>
/// 生物拼装系统 —— 5 部位槽器官管理 + Combo 检测 + 污染联动
/// Step 1 版本: 数据层 + 核心逻辑, 不改战斗流程 (Step 3 接入)
/// </summary>
public class BioAssemblySystem : MonoBehaviour
{
    public static BioAssemblySystem Instance { get; private set; }

    // ===== 5 个部位槽 =====
    public InstalledOrgan Head  { get; private set; }
    public InstalledOrgan Torso { get; private set; }
    public InstalledOrgan ArmL  { get; private set; }
    public InstalledOrgan ArmR  { get; private set; }
    public InstalledOrgan Legs  { get; private set; }

    /// <summary>所有已安装器官 (只读)</summary>
    public IReadOnlyList<InstalledOrgan> AllOrgans => new List<InstalledOrgan> { Head, Torso, ArmL, ArmR, Legs };

    // ===== 配置 =====
    [Header("失控阈值配置")]
    public float chaosStartPollution = 30f;    // 30% 污染开始有器官轻微失控抖动
    public float chaosActivePollution = 60f;   // 60% 污染器官每回合可能失控
    public float chaosFusionPollution = 90f;   // 90% 强制融合

    [Header("概率")]
    public float chaosTriggerChance = 0.30f;   // 失控触发概率 30%

    // ===== 事件 =====
    /// <summary>器官安装/替换/拆除时触发</summary>
    public event Action<PartSlot, InstalledOrgan> OnOrganChanged;
    /// <summary>Combo 触发时触发 (UI 用)</summary>
    public event Action<ComboResult> OnComboTriggered;
    /// <summary>器官失控时触发</summary>
    public event Action<PartSlot> OnOrganChaos;
    /// <summary>强制融合时触发 (游戏结束型事件)</summary>
    public event Action OnChaosFusion;
    /// <summary>5 槽全部装满瞬间触发 — 拼装完成特效</summary>
    public event Action OnBodyComplete;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        gameObject.name = "BioAssemblySystem";
    }

    // ===== 缓存上次推到 PlayerData 的值 (用于先减后加) =====
    int _cachedAtkPush, _cachedDefPush, _cachedMaxHpPush;
    float _cachedCritPush, _cachedLSPush;

    // ==================== 器官管理 ====================

    /// <summary>在指定槽安装器官 (替换旧的)。返回被替换的旧器官 (可能为 null)</summary>
    /// <param name="def">要安装的器官定义 (不可 null)</param>
    /// <returns>被替换的旧器官, 如果槽之前为空则返回 null</returns>
    public InstalledOrgan Install(OrganDefinition def)
    {
        if (def == null) return null;
        int beforeFill = FilledCount;
        InstalledOrgan old = GetSlot(def.slot);
        var inst = new InstalledOrgan
        {
            def = def,
            installedAtPollution = GetCurrentPollution(),
        };
        SetSlot(def.slot, inst);
        OnOrganChanged?.Invoke(def.slot, inst);
        ApplyStatsToPlayer();
        TriggerAllCombos();

        // 从 4 槽 → 5 槽 (完成身体拼装) → 触发完成特效
        if (beforeFill < 5 && FilledCount == 5)
        {
            OnBodyComplete?.Invoke();
        }
        return old;
    }

    /// <summary>拆除指定槽器官</summary>
    /// <param name="slot">要拆除的部位槽</param>
    /// <returns>被拆除的器官, 如果槽原本为空则返回 null</returns>
    public InstalledOrgan Remove(PartSlot slot)
    {
        var old = GetSlot(slot);
        SetSlot(slot, null);
        OnOrganChanged?.Invoke(slot, null);
        ApplyStatsToPlayer();
        TriggerAllCombos();
        return old;
    }

    /// <summary>把所有槽清空 (新 run 或 Reset 用)</summary>
    public void ClearAll()
    {
        foreach (PartSlot s in Enum.GetValues(typeof(PartSlot)))
        {
            SetSlot(s, null);
            OnOrganChanged?.Invoke(s, null);
        }
        ApplyStatsToPlayer();
    }

    /// <summary>从某只怪身上选器官装入 (供附身面板调用)</summary>
    /// <param name="pickedOrgans">选中的器官定义列表 (来自 OrganSelectPanel)</param>
    /// <returns>安装完成后当前触发的所有 ComboResult 列表</returns>
    public List<ComboResult> InstallFromMonster(List<OrganDefinition> pickedOrgans)
    {
        if (pickedOrgans == null) return new List<ComboResult>();
        var results = new List<ComboResult>();
        foreach (var o in pickedOrgans) Install(o);
        // Install 里已经 ApplyStats + TriggerAllCombos 了, 这里直接返回结果即可
        results.AddRange(DetectAllCombos());
        return results;
    }

    /// <summary>查询指定槽的已安装器官 (公共包装)</summary>
    /// <param name="slot">要查询的部位槽</param>
    /// <returns>该槽的已安装器官；如果槽为空则返回 null</returns>
    public InstalledOrgan GetSlotPublic(PartSlot slot) => GetSlot(slot);

    InstalledOrgan GetSlot(PartSlot slot)
    {
        switch (slot)
        {
            case PartSlot.Head: return Head;
            case PartSlot.Torso: return Torso;
            case PartSlot.ArmL: return ArmL;
            case PartSlot.ArmR: return ArmR;
            case PartSlot.Legs: return Legs;
            default: return null;
        }
    }

    void SetSlot(PartSlot slot, InstalledOrgan value)
    {
        switch (slot)
        {
            case PartSlot.Head: Head = value; break;
            case PartSlot.Torso: Torso = value; break;
            case PartSlot.ArmL: ArmL = value; break;
            case PartSlot.ArmR: ArmR = value; break;
            case PartSlot.Legs: Legs = value; break;
        }
    }

    // ==================== Combo 检测 ====================

    /// <summary>当前所有已触发 combo (无副作用, 只检测)</summary>
    /// <returns>当前满足条件的 ComboResult 列表</returns>
    public List<ComboResult> DetectAllCombos()
    {
        ComboDatabase.EnsureInitialized();
        var results = new List<ComboResult>();
        foreach (var rule in ComboDatabase.GetAll())
        {
            var r = CheckComboRule(rule);
            if (r.HasValue) results.Add(r.Value);
        }
        return results;
    }

    /// <summary>单次触发所有 combo (发事件 + 返回结果)</summary>
    /// <returns>本次触发的所有 ComboResult 列表</returns>
    public List<ComboResult> TriggerAllCombos()
    {
        var results = DetectAllCombos();
        foreach (var r in results) OnComboTriggered?.Invoke(r);
        return results;
    }

    ComboResult? CheckComboRule(ComboRule rule)
    {
        var organs = new List<InstalledOrgan> { Head, Torso, ArmL, ArmR, Legs };
        int tagCount = 0;
        var seenTags = new HashSet<ComboTag>();
        bool hasBossOrgan = false;

        foreach (var org in organs)
        {
            if (org == null || org.def == null) continue;
            var t = org.def.comboTag;
            if (t == ComboTag.None) continue;

            // 检查是否匹配 requiredTags
            foreach (var req in rule.requiredTags)
            {
                if (t == req) { tagCount++; seenTags.Add(t); break; }
            }
            if (org.def.isBossOrgan) hasBossOrgan = true;
        }

        // 特殊条件
        if (rule.headRequiredTag.HasValue)
        {
            if (Head == null || Head.def == null || Head.def.comboTag != rule.headRequiredTag.Value)
                return null;
        }
        if (rule.legRequiredTag.HasValue)
        {
            if (Legs == null || Legs.def == null || Legs.def.comboTag != rule.legRequiredTag.Value)
                return null;
        }

        if (rule.id == "singularity")
        {
            // 奇点凝视: 5 槽都装满 + 至少 1 个 Boss 器官
            int filledCount = organs.FindAll(o => o != null).Count;
            if (filledCount < 5 || !hasBossOrgan) return null;
        }

        if (rule.id == "corrupt_symbiosis")
        {
            // 腐败共生: 污染 > 60% + 有 Plant 躯干
            float p = GetCurrentPollution();
            bool hasPlantTorso = Torso != null && Torso.def.comboTag == ComboTag.Plant;
            if (p < chaosActivePollution || !hasPlantTorso) return null;
        }

        // 满足数量要求
        // 注意: "异种融合" 用 different tag count 而非 total matches
        if (rule.id == "chaos_fusion")
        {
            int diffTypes = seenTags.Count;
            if (diffTypes < 4) return null;
        }
        else
        {
            // 兽性套装/光合共生等: requiredTags 数组里的任意 tag 出现 minTagCount 次以上
            if (tagCount < rule.minTagCount) return null;
        }

        return new ComboResult
        {
            ruleId = rule.id,
            displayName = rule.displayName,
            emoji = rule.emoji,
            description = rule.description,
            atkBonusApplied = rule.atkBonus > 0,
            hpBonusApplied = rule.hpBonus != 0,
            critBonusApplied = rule.critBonus != 0,
            dodgeBonusApplied = rule.dodgeBonus != 0,
            triggeredExtraCombo = rule.triggersExtraCombo,
        };
    }

    // ==================== 属性统计 (战斗流程用) ====================

    /// <summary>计算拼装后的总 ATK 加成 (不含 combo)</summary>
    /// <returns>所有已装器官的 atkBonus 累加值</returns>
    public int TotalAtkBonus()
    {
        int sum = 0;
        foreach (var o in AllOrgans) if (o != null && o.def != null) sum += o.def.atkBonus;
        return sum;
    }

    /// <summary>计算拼装后的总 HP 加成 (不含 combo)</summary>
    /// <returns>所有已装器官的 hpBonus 累加值</returns>
    public int TotalHpBonus()
    {
        int sum = 0;
        foreach (var o in AllOrgans) if (o != null && o.def != null) sum += o.def.hpBonus;
        return sum;
    }

    /// <summary>计算拼装后的总 DEF 加成</summary>
    /// <returns>所有已装器官的 defBonus 累加值</returns>
    public int TotalDefBonus()
    {
        int sum = 0;
        foreach (var o in AllOrgans) if (o != null && o.def != null) sum += o.def.defBonus;
        return sum;
    }

    /// <summary>计算 combo 带来的总 ATK</summary>
    /// <returns>所有激活 combo 的 atkBonus 累加值</returns>
    public int ComboAtkBonus()
    {
        int sum = 0;
        foreach (var r in DetectAllCombos())
        {
            var rule = ComboDatabase.GetById(r.ruleId);
            sum += rule.atkBonus;
        }
        return sum;
    }

    /// <summary>计算 combo 带来的总 HP</summary>
    /// <returns>所有激活 combo 的 hpBonus 累加值</returns>
    public int ComboHpBonus()
    {
        int sum = 0;
        foreach (var r in DetectAllCombos())
        {
            var rule = ComboDatabase.GetById(r.ruleId);
            sum += rule.hpBonus;
        }
        return sum;
    }

    /// <summary>计算 combo 带来的额外暴击率</summary>
    /// <returns>所有激活 combo 的 critBonus 累加值 (float, 如 0.20 = 20%)</returns>
    public float ComboCritBonus()
    {
        float sum = 0;
        foreach (var r in DetectAllCombos())
        {
            var rule = ComboDatabase.GetById(r.ruleId);
            sum += rule.critBonus;
        }
        return sum;
    }

    /// <summary>计算 combo 带来的额外闪避率</summary>
    /// <returns>所有激活 combo 的 dodgeBonus 累加值 (float, 如 0.25 = 25%)</returns>
    public float ComboDodgeBonus()
    {
        float sum = 0;
        foreach (var r in DetectAllCombos())
        {
            var rule = ComboDatabase.GetById(r.ruleId);
            sum += rule.dodgeBonus;
        }
        return sum;
    }

    // ==================== Step 3: 推属性到 PlayerData ====================

    /// <summary>
    /// 把当前所有器官加成 + combo 加成推送到 PlayerData
    /// 策略: 先减旧缓存 → 重算 → 加新值 (支持遗产/共鸣等系统同时加成)
    /// </summary>
    public void ApplyStatsToPlayer()
    {
        var player = GameManager.Instance?.Player;
        if (player == null) return;
        // === 1. 先减上次推的值 ===
        player.attackBonus -= _cachedAtkPush;
        player.defenseBonus -= _cachedDefPush;
        player.critRate    -= _cachedCritPush;
        player.lifesteal   -= _cachedLSPush;
        player.maxHp       -= _cachedMaxHpPush;
        player.hp          -= _cachedMaxHpPush;

        // === 2. 重算 ===
        int organAtk = TotalAtkBonus();
        int organDef = TotalDefBonus();
        float organCrit = 0f;
        float organLS = 0f;

        foreach (var o in AllOrgans)
        {
            if (o == null || o.def == null) continue;
            if (o.def.passiveType == PassiveEffect.CritRate) organCrit += o.def.passiveValue;
            if (o.def.passiveType == PassiveEffect.LifeSteal) organLS += o.def.passiveValue;
        }

        int totalAtk  = organAtk  + ComboAtkBonus();
        int totalDef  = organDef;
        float totalCrit = organCrit + ComboCritBonus();
        int totalMaxHp = TotalHpBonus() + ComboHpBonus();

        // === 3. 加新值 ===
        player.attackBonus  += totalAtk;
        player.defenseBonus += totalDef;
        player.critRate     += totalCrit;
        player.lifesteal    += organLS;
        player.maxHp        += totalMaxHp;

        // 同步 hp: 装器官时回血, 拆器官时不损失 hp
        if (totalMaxHp > _cachedMaxHpPush)
            player.hp += (totalMaxHp - _cachedMaxHpPush);
        // 钳位 hp ∈ [1, maxHp]
        player.maxHp = Mathf.Max(1, player.maxHp);
        player.hp = Mathf.Clamp(player.hp, 1, player.maxHp);

        // === 4. 更新缓存 ===
        _cachedAtkPush   = totalAtk;
        _cachedDefPush   = totalDef;
        _cachedCritPush  = totalCrit;
        _cachedLSPush    = organLS;
        _cachedMaxHpPush = totalMaxHp;
    }

    /// <summary>计算当前 flat regen (每回合直接 HP 数, 由 CompleteGameSystem 回合结束调用)</summary>
    /// <returns>每回合由器官被动效果提供的固定回血 HP 数</returns>
    public int GetFlatRegenPerTurn()
    {
        int sum = 0;
        foreach (var o in AllOrgans)
            if (o != null && o.def != null && o.def.passiveType == PassiveEffect.RegenPerTurn)
                sum += Mathf.RoundToInt(o.def.passiveValue);
        return sum;
    }

    /// <summary>调试用: 打印当前拼装总加成</summary>
    /// <returns>格式化的拼装统计字符串</returns>
    public string DebugStats()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"🧬 BioAssembly Stats:");
        sb.AppendLine($"  ATK+{TotalAtkBonus()} + ComboATK+{ComboAtkBonus()} = +{TotalAtkBonus()+ComboAtkBonus()}");
        sb.AppendLine($"  DEF+{TotalDefBonus()}");
        sb.AppendLine($"  HP+{TotalHpBonus()} + ComboHP+{ComboHpBonus()} = +{TotalHpBonus()+ComboHpBonus()}");
        sb.AppendLine($"  ComboCrit+{ComboCritBonus():0.0%}");
        sb.AppendLine($"  ActiveCombos: {string.Join(", ", DetectAllCombos().ConvertAll(c => c.displayName))}");
        return sb.ToString();
    }

    // ==================== 污染联动 ====================

    /// <summary>每回合结算后调用 —— 检查失控/融合</summary>
    public void OnTurnEnd()
    {
        float p = GetCurrentPollution();
        if (p >= chaosFusionPollution)
        {
            OnChaosFusion?.Invoke();
            ForceChaosFusion();
            return;
        }

        if (p >= chaosActivePollution)
        {
            var organs = AllOrgans;
            for (int i = 0; i < organs.Count; i++)
            {
                var o = organs[i];
                if (o == null) continue;
                if (UnityEngine.Random.value < chaosTriggerChance)
                {
                    PartSlot slot = (PartSlot)i;
                    o.isChaos = true;
                    o.chaosStacks++;
                    OnOrganChaos?.Invoke(slot);
                }
            }
        }
        else if (p >= chaosStartPollution)
        {
            // 30-60%: 已失控的器官继续失控, 新器官进入 "警告" 状态 (isChaos = false 但视觉上抖动)
        }

        // 回合结束后重置 isChaos 标记 (叠层保留)
        foreach (var o in AllOrgans) if (o != null) o.isChaos = false;
    }

    /// <summary>90%+ 污染触发: 所有器官失控飞出, 清空槽, 污染归零, 玩家血量减半</summary>
    public void ForceChaosFusion()
    {
        var player = GameManager.Instance?.Player;
        if (player == null) { ClearAll(); return; }

        // 清空槽 (自动触发 ApplyStatsToPlayer, 属性全减)
        ClearAll();

        // 污染归零 + 血量减半 (融合代价)
        player.pollution = 0f;
        int hpLoss = Mathf.CeilToInt(player.hp * 0.5f);
        player.hp = Mathf.Max(1, player.hp - hpLoss);

        PollutionThresholdSystem.Instance?.ResetTriggers();
    }

    // ==================== 帮助方法 ====================

    /// <summary>已安装器官数量 (0-5)</summary>
    public int FilledCount
    {
        get { int c = 0; foreach (var o in AllOrgans) if (o != null) c++; return c; }
    }

    /// <summary>当前有没有任何 combo 激活</summary>
    public bool HasAnyCombo => DetectAllCombos().Count > 0;

    /// <summary>当前激活的 combo 数量</summary>
    public int ActiveComboCount => DetectAllCombos().Count;

    float GetCurrentPollution()
    {
        if (GameManager.Instance == null || GameManager.Instance.Player == null) return 0f;
        return GameManager.Instance.Player.pollution;
    }
}
