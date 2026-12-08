using System.Collections.Generic;
using BioAssembly;

/// <summary>
/// Combo 规则数据库 —— 18 组预设生物拼装 combo
/// Bio-Assembly 的灵魂: 不同 comboTag 组合 → 特殊效果
/// powerTier: 0=条件套 1=小件(2件) 2=中件(3件) 3=大件(4件/终极) — 怪物数值按 Σtier 动态补偿
/// </summary>
public static class ComboDatabase
{
    static readonly List<ComboRule> _rules = new List<ComboRule>();
    static bool _initialized;

    public static void EnsureInitialized() { if (!_initialized) Init(); }

    static void Init()
    {
        // 爪 兽性套装 — 头或腿有 Animal tag → 攻击+5, 暴击+20%
        _rules.Add(new ComboRule
        {
            id = "beast_set", displayName = "兽性套装", emoji = "兽",
            description = "野性生物部件组合 — 全 攻击+5, 暴击+20%",
            requiredTags = new[] { ComboTag.Animal },
            minTagCount = 2,
            headRequiredTag = null, legRequiredTag = null,
            atkBonus = 5, critBonus = 0.20f,
            powerTier = 1,
        });

        // [植] 光合共生 — 躯干是 Plant → 每回合回 2HP (由 passive 实现, combo 额外 +HP)
        _rules.Add(new ComboRule
        {
            id = "symbiosis", displayName = "光合共生", emoji = "植",
            description = "植物躯干 + 任意头 — 额外 HP+10, 污染吸收",
            requiredTags = new[] { ComboTag.Plant },
            minTagCount = 2,
            atkBonus = 0, hpBonus = 10,
            powerTier = 1,
        });

        // [械] 机械混合 — 有 2+ 个 Mech → 所有技能 CD -50% (由 passive 实现)
        _rules.Add(new ComboRule
        {
            id = "mech_hybrid", displayName = "机械混合", emoji = "械",
            description = "2+ 机械部件 — 攻击+3, 防御+2",
            requiredTags = new[] { ComboTag.Mech },
            minTagCount = 2,
            atkBonus = 3,
            powerTier = 1,
        });

        // [虫] 虫群协议 — 3+ 个 Bug → 攻击时 40% 召唤小虫
        _rules.Add(new ComboRule
        {
            id = "swarm_protocol", displayName = "虫群协议", emoji = "虫",
            description = "3+ 虫类部件 — 攻击+7, 暴击+10%, 吸血 15%",
            requiredTags = new[] { ComboTag.Bug },
            minTagCount = 3,
            atkBonus = 7, critBonus = 0.10f, lifestealBonus = 0.15f,
            powerTier = 2,
        });

        // [混] 异种融合 — 2+ 种不同 comboTag
        _rules.Add(new ComboRule
        {
            id = "chaos_fusion", displayName = "异种融合", emoji = "混",
            description = "4 种不同生物类型 — 攻击+4, HP+8, 被动触发额外 combo",
            requiredTags = new[] { ComboTag.Animal, ComboTag.Plant, ComboTag.Bug, ComboTag.Mech, ComboTag.Void, ComboTag.Chaos },
            minTagCount = 4,
            atkBonus = 4, hpBonus = 8,
            triggersExtraCombo = true,
            powerTier = 2,
        });

        // [快攻] 腐败共生 — 污染 > 60% 且有 Plant 躯干 (外部条件由 BioAssemblySystem 检测)
        _rules.Add(new ComboRule
        {
            id = "corrupt_symbiosis", displayName = "腐败共生", emoji = "腐",
            description = "污染 > 60% + 植物躯干 — 攻击+6 但每回合 +2% 污染",
            requiredTags = new[] { ComboTag.Plant },
            minTagCount = 1,
            atkBonus = 6, hpBonus = -5, // HP 减少是腐败代价
            powerTier = 0,
        });

        // [虚] 冷血猎手 — Animal 头 + 2+ 敏捷部件 — 闪避+25%
        _rules.Add(new ComboRule
        {
            id = "cold_hunter", displayName = "冷血猎手", emoji = "虚",
            description = "Animal 头 + 2+ 敏捷部件 — 闪避+25%, 反击+50%",
            requiredTags = new[] { ComboTag.Animal, ComboTag.Void },
            minTagCount = 2,
            headRequiredTag = ComboTag.Animal,
            dodgeBonus = 0.25f,
            powerTier = 2,
        });

        //  奇点凝视 — 5 槽装满 + 至少 1 个 Boss 器官
        _rules.Add(new ComboRule
        {
            id = "singularity", displayName = "奇点凝视", emoji = "王",
            description = "5 槽装满 + Boss 器官 — 攻击+10, HP+20, 每回合随机触发 combo",
            requiredTags = new[] { ComboTag.Boss },
            minTagCount = 1,
            atkBonus = 10, hpBonus = 20, critBonus = 0.25f,
            triggersExtraCombo = true,
            powerTier = 3,
        });

        // ==================== ★ v6 扩充套装 (9 条新) ====================

        // [虚] 虚空脉冲 — Void ×2 — 诡诈流派入门
        _rules.Add(new ComboRule
        {
            id = "void_pulse", displayName = "虚空脉冲", emoji = "脉",
            description = "2+ 虚空部件 — 攻击+4, 闪避+12%",
            requiredTags = new[] { ComboTag.Void },
            minTagCount = 2,
            atkBonus = 4, dodgeBonus = 0.12f,
            powerTier = 1,
        });

        // [混] 混沌萌芽 — Chaos ×2 — 高风险高回报
        _rules.Add(new ComboRule
        {
            id = "chaos_seed", displayName = "混沌萌芽", emoji = "萌",
            description = "2+ 混沌部件 — 暴击+15%, HP-4 (混沌之力侵蚀躯体)",
            requiredTags = new[] { ComboTag.Chaos },
            minTagCount = 2,
            critBonus = 0.15f, hpBonus = -4,
            powerTier = 1,
        });

        // [植] 孢子网络 — Plant ×3 — 成长流派: 续航铺场
        _rules.Add(new ComboRule
        {
            id = "spore_network", displayName = "孢子网络", emoji = "孢",
            description = "3+ 植物部件 — HP+15, 攻击+3, 每回合回复提升",
            requiredTags = new[] { ComboTag.Plant },
            minTagCount = 3,
            hpBonus = 15, atkBonus = 3,
            powerTier = 2,
        });

        // [兽] 猎杀链条 — Animal ×3 + Animal 头 — 快攻流派进阶
        _rules.Add(new ComboRule
        {
            id = "predator_chain", displayName = "猎杀链条", emoji = "链",
            description = "Animal 头 + 3+ 兽性部件 — 攻击+8, 暴击+15%",
            requiredTags = new[] { ComboTag.Animal },
            minTagCount = 3,
            headRequiredTag = ComboTag.Animal,
            atkBonus = 8, critBonus = 0.15f,
            powerTier = 2,
        });

        // [虚] 暗夜行者 — Void ×3 — 混乱流派进阶
        _rules.Add(new ComboRule
        {
            id = "night_stalker", displayName = "暗夜行者", emoji = "夜",
            description = "3+ 虚空部件 — 闪避+30%, 暴击+10%",
            requiredTags = new[] { ComboTag.Void },
            minTagCount = 3,
            dodgeBonus = 0.30f, critBonus = 0.10f,
            powerTier = 2,
        });

        // [械] 泰坦之壳 — Mech ×3 — 坦克流派
        _rules.Add(new ComboRule
        {
            id = "titan_shell", displayName = "泰坦之壳", emoji = "壳",
            description = "3+ 机械部件 — HP+18, 攻击+2, 稳如磐石",
            requiredTags = new[] { ComboTag.Mech },
            minTagCount = 3,
            hpBonus = 18, atkBonus = 2,
            powerTier = 2,
        });

        // [兽虚] 顶级掠食者 — Animal+Void 合计 ×4 — 快攻+混乱双流派终极
        _rules.Add(new ComboRule
        {
            id = "apex_form", displayName = "顶级掠食者", emoji = "顶",
            description = "兽性/虚空合计 4 件 — 攻击+9, 闪避+18%, 暴击+12%",
            requiredTags = new[] { ComboTag.Animal, ComboTag.Void },
            minTagCount = 4,
            atkBonus = 9, dodgeBonus = 0.18f, critBonus = 0.12f,
            powerTier = 3,
        });

        // [械] 战争机器 — Mech ×4 — 坦克流派终极
        _rules.Add(new ComboRule
        {
            id = "war_machine", displayName = "战争机器", emoji = "战",
            description = "4+ 机械部件 — HP+25, 攻击+6, 移动堡垒",
            requiredTags = new[] { ComboTag.Mech },
            minTagCount = 4,
            hpBonus = 25, atkBonus = 6,
            powerTier = 3,
        });

        // [虚混] 虚空吞噬者 — Void/Chaos 合计 ×4 + Void 头 — 极端输出 (代价: HP-8)
        _rules.Add(new ComboRule
        {
            id = "void_devourer", displayName = "虚空吞噬者", emoji = "噬",
            description = "Void 头 + 虚空/混沌合计 4 件 — 攻击+12, HP-8, 吞噬一切",
            requiredTags = new[] { ComboTag.Void, ComboTag.Chaos },
            minTagCount = 4,
            headRequiredTag = ComboTag.Void,
            atkBonus = 12, hpBonus = -8,
            powerTier = 3,
        });

        // ==================== ★ 5 件终极套装 (5 槽全满同 tag, 每流派一条) ====================

        // [兽] 百兽之王 — Animal ×5 — 快攻终极
        _rules.Add(new ComboRule
        {
            id = "beast_apex", displayName = "百兽之王", emoji = "百",
            description = "5 槽全兽性 — 攻击+14, 暴击+30%, 荒野的统治者",
            requiredTags = new[] { ComboTag.Animal },
            minTagCount = 5,
            atkBonus = 14, critBonus = 0.30f,
            powerTier = 4,
        });

        // [植] 世界之树 — Plant ×5 — 续航终极
        _rules.Add(new ComboRule
        {
            id = "world_tree", displayName = "世界之树", emoji = "树",
            description = "5 槽全植物 — HP+40, 攻击+4, 生生不息",
            requiredTags = new[] { ComboTag.Plant },
            minTagCount = 5,
            hpBonus = 40, atkBonus = 4,
            powerTier = 4,
        });

        // [械] 机械核心 — Mech ×5 — 坦克输出双修终极
        _rules.Add(new ComboRule
        {
            id = "mech_overlord", displayName = "机械核心", emoji = "核",
            description = "5 槽全机械 — HP+30, 攻击+10, 完美造物",
            requiredTags = new[] { ComboTag.Mech },
            minTagCount = 5,
            hpBonus = 30, atkBonus = 10,
            powerTier = 4,
        });

        // [虫] 虫巢之母 — Bug ×5 — 虫群终极
        _rules.Add(new ComboRule
        {
            id = "hive_empress", displayName = "虫巢之母", emoji = "巢",
            description = "5 槽全虫类 — 攻击+12, 暴击+20%, 吸血 25%",
            requiredTags = new[] { ComboTag.Bug },
            minTagCount = 5,
            atkBonus = 12, critBonus = 0.20f, lifestealBonus = 0.25f,
            powerTier = 4,
        });

        // [虚] 虚空主宰 — Void ×5 — 诡诈终极
        _rules.Add(new ComboRule
        {
            id = "void_sovereign", displayName = "虚空主宰", emoji = "渊",
            description = "5 槽全虚空 — 闪避+35%, 攻击+8, 现实皆为幻影",
            requiredTags = new[] { ComboTag.Void },
            minTagCount = 5,
            dodgeBonus = 0.35f, atkBonus = 8,
            powerTier = 4,
        });

        // [混] 混沌化身 — Chaos ×5 — 极端代价终极
        _rules.Add(new ComboRule
        {
            id = "chaos_incarnate", displayName = "混沌化身", emoji = "魔",
            description = "5 槽全混沌 — 攻击+16, HP-10, 力量与疯狂的终极交换",
            requiredTags = new[] { ComboTag.Chaos },
            minTagCount = 5,
            atkBonus = 16, hpBonus = -10,
            powerTier = 4,
        });

        _initialized = true;
    }

    /// <summary>获取所有 Combo 规则</summary>
    /// <returns>所有预设 ComboRule 的列表拷贝</returns>
    public static List<ComboRule> GetAll()
    {
        EnsureInitialized();
        return new List<ComboRule>(_rules);
    }

    /// <summary>按 id 查找 Combo 规则</summary>
    /// <param name="id">Combo 规则的唯一 ID (如 "beast_set", "chaos_fusion")</param>
    /// <returns>匹配的 ComboRule；找不到则返回 null</returns>
    public static ComboRule GetById(string id)
    {
        EnsureInitialized();
        return _rules.Find(r => r.id == id);
    }
}
