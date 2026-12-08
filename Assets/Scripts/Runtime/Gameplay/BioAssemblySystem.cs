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
    /// <summary>Combo 批量触发时触发 (一次变更/一次附身只发一次, 只含新激活的 combo)</summary>
    public event Action<List<ComboResult>> OnComboBatchTriggered;
    /// <summary>批量安装期间抑制事件 (InstallFromMonster 用, 结束后统一发一次)</summary>
    bool _suppressComboEvents;
    /// <summary>当前已激活的 combo id — 只对新激活的 combo 发事件, 避免已激活套装反复弹窗</summary>
    readonly HashSet<string> _activeComboIds = new HashSet<string>();

    /// <summary>当前已激活的套装 id 集合 (供拼装面板做覆盖保护警示与进度预览)</summary>
    public IReadOnlyCollection<string> ActiveComboIds => _activeComboIds;

    /// <summary>指定套装当前是否激活 (LINQ-free 判断)</summary>
    public bool IsComboActive(string ruleId) => _activeComboIds.Contains(ruleId);

    /// <summary>
    /// 当前套装强度总分 = Σ(激活套装的 powerTier).
    /// 怪物生成按此值做动态数值补偿 (0~5+): 玩家套装越强, 怪越强 — 套装爽点与打怪压力保持平衡.
    /// </summary>
    public int ComboPowerTier()
    {
        int sum = 0;
        ComboDatabase.EnsureInitialized();
        foreach (var id in _activeComboIds)
        {
            var r = ComboDatabase.GetById(id);
            if (r.id != null) sum += r.powerTier;   // struct 默认值 id=null 表示未命中
        }
        return sum;
    }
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
    float _cachedCritPush, _cachedLSPush, _cachedDodgePush;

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

        // ★ vNext 埋点: 器官拼装完成 — 追踪 comboTag 分布, 判断什么类型器官最受欢迎
        EventBus.Emit(EventTypes.OrganAssembled, def.slot, def.comboTag, def.id);

        // ★ P0 埋点: 首次器官安装 — 漏斗 E 节点（跨 run 全局首次）
        if (PlayerPrefs.GetInt("pt_first_assemble_done", 0) == 0)
        {
            PlayerPrefs.SetInt("pt_first_assemble_done", 1);
            PlayerPrefs.Save();
            Analytics.Track("first_assemble",
                ("floor", GameManager.Instance != null ? GameManager.Instance.CurrentFloor : 1),
                ("organ_id", def.id),
                ("slot", def.slot.ToString()));
        }

        // 从 4 槽 → 5 槽 (完成身体拼装) → 触发完成特效
        if (beforeFill < 5 && FilledCount == 5)
        {
            OnBodyComplete?.Invoke();
            // ★ vNext 埋点: 身体拼装完成 (5 槽全满) — 核心漏斗节点
            EventBus.Emit(EventTypes.BodyComplete);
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
        _activeComboIds.Clear();
        foreach (PartSlot s in Enum.GetValues(typeof(PartSlot)))
        {
            SetSlot(s, null);
            OnOrganChanged?.Invoke(s, null);
        }
        ApplyStatsToPlayer();
    }

    /// <summary>新开局重置: 清槽 + 激活套装清空 + 推送缓存归零, 不触碰 PlayerData</summary>
    /// <remarks>
    /// CreateNewPlayer 必须用此方法而非 ClearAll — 新 PlayerData 加成全 0,
    /// 若走 ClearAll 的 ApplyStatsToPlayer("先减后加")会把上一局残留的缓存值从 0 上扣成负数,
    /// 导致新开局攻击/防御/暴击/吸血/闪避/MaxHp 被无声削弱。
    /// </remarks>
    public void ResetForNewRun()
    {
        _activeComboIds.Clear();
        foreach (PartSlot s in Enum.GetValues(typeof(PartSlot)))
            SetSlot(s, null);
        _cachedAtkPush = 0; _cachedDefPush = 0; _cachedMaxHpPush = 0;
        _cachedCritPush = 0f; _cachedLSPush = 0f; _cachedDodgePush = 0f;
    }

    /// <summary>捕获拼装状态供存档 — 5 槽按 PartSlot 枚举顺序, 空槽 organId=""</summary>
    public AssemblySaveData CaptureAssemblyState()
    {
        var d = new AssemblySaveData
        {
            organIds = new string[5],
            installedPollution = new float[5],
            chaosStacks = new int[5],
        };
        for (int i = 0; i < 5; i++)
        {
            var o = GetSlot((PartSlot)i);
            if (o?.def != null)
            {
                d.organIds[i] = o.def.id;
                d.installedPollution[i] = o.installedAtPollution;
                d.chaosStacks[i] = o.chaosStacks;
            }
            else
            {
                d.organIds[i] = "";
            }
        }
        return d;
    }

    /// <summary>
    /// 读档恢复拼装状态: 槽按 organId 还原 + 激活套装集合静默重建 (不弹横幅) + 推送缓存校准。
    /// ★ 关键: player 属性已从档恢复 (含上局推送分量), 缓存必须校准为"当前槽全量",
    ///   否则读档后首次 Install/Remove 的"先减后加"扣不掉快照分量 → 旧加成叠加泄漏。
    ///   不触碰 PlayerData (maxHp/hp 由存档单独恢复)。旧档 assembly=null → 槽空+缓存 0 (旧行为)。
    /// </summary>
    public void RestoreAssemblyState(AssemblySaveData d)
    {
        if (d?.organIds == null) return;
        for (int i = 0; i < 5 && i < d.organIds.Length; i++)
        {
            string id = d.organIds[i];
            if (string.IsNullOrEmpty(id)) { SetSlot((PartSlot)i, null); continue; }
            var def = OrganDatabase.GetById(id);
            if (def == null)
            {
                LogHelper.Warn($"[Assembly] 读档: 器官 {id} 不在数据库, 槽 {(PartSlot)i} 置空");
                SetSlot((PartSlot)i, null);
                continue;
            }
            SetSlot((PartSlot)i, new InstalledOrgan
            {
                def = def,
                installedAtPollution = d.installedPollution != null && i < d.installedPollution.Length ? d.installedPollution[i] : 0f,
                chaosStacks = d.chaosStacks != null && i < d.chaosStacks.Length ? d.chaosStacks[i] : 0,
                isChaos = false,   // 回合内标志, 不跨存档
            });
        }

        // 静默重建激活套装集合 — 直接 Detect, 不走 TriggerAllCombos (避免读档瞬间弹"套装共鸣"横幅)
        _activeComboIds.Clear();
        foreach (var r in DetectAllCombos())
            _activeComboIds.Add(r.ruleId);

        RecalcPushCache();
    }

    /// <summary>按当前槽重算推送缓存 (不触碰 PlayerData) — 读档校准专用</summary>
    void RecalcPushCache()
    {
        float organCrit = 0f, organLS = 0f;
        foreach (var o in AllOrgans)
        {
            if (o == null || o.def == null) continue;
            if (o.def.passiveType == PassiveEffect.CritRate) organCrit += o.def.passiveValue;
            if (o.def.passiveType == PassiveEffect.LifeSteal) organLS += o.def.passiveValue;
        }
        _cachedAtkPush   = TotalAtkBonus() + ComboAtkBonus();
        _cachedDefPush   = TotalDefBonus();
        _cachedCritPush  = organCrit + ComboCritBonus();
        _cachedLSPush    = organLS + ComboLifestealBonus();
        _cachedDodgePush = ComboDodgeBonus();
        _cachedMaxHpPush = TotalHpBonus() + ComboHpBonus();
    }

    /// <summary>从某只怪身上选器官装入 (供附身面板调用)</summary>
    /// <param name="pickedOrgans">选中的器官定义列表 (来自 OrganSelectPanel)</param>
    /// <returns>安装完成后当前触发的所有 ComboResult 列表</returns>
    public List<ComboResult> InstallFromMonster(List<OrganDefinition> pickedOrgans)
    {
        if (pickedOrgans == null) return new List<ComboResult>();
        // ★ 批量安装期间抑制 combo 事件, 结束后统一触发一次 — 避免一次附身连弹 4-5 个横幅
        _suppressComboEvents = true;
        try
        {
            foreach (var o in pickedOrgans) Install(o);
        }
        finally
        {
            _suppressComboEvents = false;
        }
        var combos = TriggerAllCombos();

        // ★ P0 埋点: 首次套装 Combo — 漏斗 F 节点（差异化玩法传达的关键观测点）
        if (combos.Count > 0 && PlayerPrefs.GetInt("pt_first_combo_done", 0) == 0)
        {
            PlayerPrefs.SetInt("pt_first_combo_done", 1);
            PlayerPrefs.Save();
            Analytics.Track("first_combo",
                ("floor", GameManager.Instance != null ? GameManager.Instance.CurrentFloor : 1),
                ("combo_count", combos.Count),
                ("combo_ids", string.Join(",", combos.ConvertAll(c => c.ruleId))));
        }

        return combos;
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

    /// <summary>单次触发所有 combo (只对新激活的 combo 发一次批量事件 + 返回全部结果)</summary>
    /// <returns>当前触发的所有 ComboResult 列表</returns>
    public List<ComboResult> TriggerAllCombos()
    {
        var results = DetectAllCombos();
        if (_suppressComboEvents) return results;   // 批量期间只算不发, 留给批量结束统一发
        var newly = new List<ComboResult>();
        var current = new HashSet<string>();
        foreach (var r in results)
        {
            current.Add(r.ruleId);
            if (_activeComboIds.Add(r.ruleId)) newly.Add(r);   // 只发新激活的
        }
        _activeComboIds.RemoveWhere(id => !current.Contains(id));   // 清掉已失效的 (失效后重新满足会再次提示)
        if (newly.Count > 0) OnComboBatchTriggered?.Invoke(newly);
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

    /// <summary>计算 combo 带来的额外吸血比例</summary>
    /// <returns>所有激活 combo 的 lifestealBonus 累加值 (float, 如 0.15 = 15%)</returns>
    public float ComboLifestealBonus()
    {
        float sum = 0;
        foreach (var r in DetectAllCombos())
        {
            var rule = ComboDatabase.GetById(r.ruleId);
            sum += rule.lifestealBonus;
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
        player.dodgeRate   -= _cachedDodgePush;
        player.maxHp       -= _cachedMaxHpPush;
        // 注意: 这里不要动 hp。hp 只在第 3 步按 (新-旧) 差值调整一次，
        //       否则会重复扣减，导致装器官反而掉血。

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
        float comboLS   = ComboLifestealBonus();
        float totalDodge = ComboDodgeBonus();
        int totalMaxHp = TotalHpBonus() + ComboHpBonus();

        // === 3. 加新值 ===
        player.attackBonus  += totalAtk;
        player.defenseBonus += totalDef;
        player.critRate     += totalCrit;
        player.lifesteal    += organLS + comboLS;   // ★ 器官被动吸血 + 套装吸血 (虫群协议 15% / 虫巢之母 25%)
        player.dodgeRate    += totalDodge;          // ★ 套装闪避推送 (修复: 聚合函数存在但从未推送到玩家)
        player.maxHp        += totalMaxHp;

        // 同步 hp: 按上限变化量增减 (拆器官时会掉到 1 但不会死亡)
        player.hp += (totalMaxHp - _cachedMaxHpPush);
        // 钳位 hp ∈ [1, maxHp]
        player.maxHp = Mathf.Max(1, player.maxHp);
        player.hp = Mathf.Clamp(player.hp, 1, player.maxHp);

        // === 4. 更新缓存 ===
        _cachedAtkPush   = totalAtk;
        _cachedDefPush   = totalDef;
        _cachedCritPush  = totalCrit;
        _cachedLSPush    = organLS + comboLS;
        _cachedDodgePush = totalDodge;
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
        sb.AppendLine($"[生] BioAssembly Stats:");
        sb.AppendLine($"  攻击+{TotalAtkBonus()} + Combo攻击+{ComboAtkBonus()} = +{TotalAtkBonus()+ComboAtkBonus()}");
        sb.AppendLine($"  防御+{TotalDefBonus()}");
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
        PollutionSystem.Instance?.SetPollutionTo(0f);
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
