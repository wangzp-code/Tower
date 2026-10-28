using System.Collections.Generic;
using BioAssembly;

/// <summary>
/// Combo 规则数据库 —— 8 组预设生物拼装 combo
/// Bio-Assembly 的灵魂: 不同 comboTag 组合 → 特殊效果
/// </summary>
public static class ComboDatabase
{
    static readonly List<ComboRule> _rules = new List<ComboRule>();
    static bool _initialized;

    public static void EnsureInitialized() { if (!_initialized) Init(); }

    static void Init()
    {
        // 🐾 兽性套装 — 头或腿有 Animal tag → ATK+5, 暴击+20%
        _rules.Add(new ComboRule
        {
            id = "beast_set", displayName = "兽性套装", emoji = "🐾",
            description = "野性生物部件组合 — 全 ATK+5, 暴击+20%",
            requiredTags = new[] { ComboTag.Animal },
            minTagCount = 2,
            headRequiredTag = null, legRequiredTag = null,
            atkBonus = 5, critBonus = 0.20f,
        });

        // 🌿 光合共生 — 躯干是 Plant → 每回合回 2HP (由 passive 实现, combo 额外 +HP)
        _rules.Add(new ComboRule
        {
            id = "symbiosis", displayName = "光合共生", emoji = "🌿",
            description = "植物躯干 + 任意头 — 额外 HP+10, 污染吸收",
            requiredTags = new[] { ComboTag.Plant },
            minTagCount = 2,
            atkBonus = 0, hpBonus = 10,
        });

        // ⚙️ 机械混合 — 有 2+ 个 Mech → 所有技能 CD -50% (由 passive 实现)
        _rules.Add(new ComboRule
        {
            id = "mech_hybrid", displayName = "机械混合", emoji = "⚙️",
            description = "2+ 机械部件 — ATK+3, DEF+2",
            requiredTags = new[] { ComboTag.Mech },
            minTagCount = 2,
            atkBonus = 3,
        });

        // 🦠 虫群协议 — 3+ 个 Bug → 攻击时 40% 召唤小虫
        _rules.Add(new ComboRule
        {
            id = "swarm_protocol", displayName = "虫群协议", emoji = "🦠",
            description = "3+ 虫类部件 — ATK+7, 毒素+3",
            requiredTags = new[] { ComboTag.Bug },
            minTagCount = 3,
            atkBonus = 7, critBonus = 0.10f,
        });

        // 🌋 异种融合 — 2+ 种不同 comboTag
        _rules.Add(new ComboRule
        {
            id = "chaos_fusion", displayName = "异种融合", emoji = "🌋",
            description = "2+ 种不同生物类型 — ATK+4, HP+8, 被动触发额外 combo",
            requiredTags = new[] { ComboTag.Animal, ComboTag.Plant, ComboTag.Bug, ComboTag.Mech, ComboTag.Void, ComboTag.Chaos },
            minTagCount = 4,
            atkBonus = 4, hpBonus = 8,
            triggersExtraCombo = true,
        });

        // 💀 腐败共生 — 污染 > 60% 且有 Plant 躯干 (外部条件由 BioAssemblySystem 检测)
        _rules.Add(new ComboRule
        {
            id = "corrupt_symbiosis", displayName = "腐败共生", emoji = "💀",
            description = "污染 > 60% + 植物躯干 — ATK+6 但每回合 +2% 污染",
            requiredTags = new[] { ComboTag.Plant },
            minTagCount = 1,
            atkBonus = 6, hpBonus = -5, // HP 减少是腐败代价
        });

        // 🪽 冷血猎手 — Animal 头 + 2+ 敏捷部件 — 闪避+25%
        _rules.Add(new ComboRule
        {
            id = "cold_hunter", displayName = "冷血猎手", emoji = "🪽",
            description = "Animal 头 + 2+ 敏捷部件 — 闪避+25%, 反击+50%",
            requiredTags = new[] { ComboTag.Animal, ComboTag.Void },
            minTagCount = 2,
            headRequiredTag = ComboTag.Animal,
            dodgeBonus = 0.25f,
        });

        // 👁 奇点凝视 — 5 槽装满 + 至少 1 个 Boss 器官
        _rules.Add(new ComboRule
        {
            id = "singularity", displayName = "奇点凝视", emoji = "👁",
            description = "5 槽装满 + Boss 器官 — ATK+10, HP+20, 每回合随机触发 combo",
            requiredTags = new[] { ComboTag.Boss },
            minTagCount = 1,
            atkBonus = 10, hpBonus = 20, critBonus = 0.25f,
            triggersExtraCombo = true,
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
