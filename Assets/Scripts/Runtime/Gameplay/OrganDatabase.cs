using System.Collections.Generic;
using BioAssembly;

/// <summary>
/// 器官数据库 —— 从每个怪物体上可获得的器官清单
/// 基于 MonsterBase.json 真实 trait 数据生成
/// </summary>
public static class OrganDatabase
{
    // ==================== Trait → ComboTag 映射 ====================
    static readonly Dictionary<string, ComboTag> TraitTagMap = new Dictionary<string, ComboTag>
    {
        // Animal
        { "迅捷", ComboTag.Animal }, { "狂暴", ComboTag.Animal }, { "吸血", ComboTag.Animal },
        { "忠诚", ComboTag.Animal },
        // Plant
        { "再生", ComboTag.Plant }, { "再生+", ComboTag.Plant },
        // Bug
        { "毒素", ComboTag.Bug }, { "蛛网", ComboTag.Bug }, { "寄生强", ComboTag.Bug },
        { "召唤", ComboTag.Bug },
        // Mech
        { "电击", ComboTag.Mech }, { "护甲", ComboTag.Mech },
        // Void
        { "相位", ComboTag.Void }, { "不死", ComboTag.Void }, { "恐惧", ComboTag.Void },
        { "吸取", ComboTag.Void },
        // Chaos
        { "暴击", ComboTag.Chaos }, { "撕裂", ComboTag.Chaos }, { "多重攻", ComboTag.Chaos },
        { "爆炸", ComboTag.Chaos }, { "反击", ComboTag.Chaos }, { "掠夺", ComboTag.Chaos },
        { "污染光", ComboTag.Chaos }, { "伏击", ComboTag.Chaos },
        // Boss
        { "领袖", ComboTag.Boss },
    };

    /// <summary>从 trait 推断 ComboTag</summary>
    /// <param name="traits">怪物的 trait 字符串列表</param>
    /// <returns>推断出的 ComboTag；如果无法匹配则返回 ComboTag.None</returns>
    public static ComboTag InferTagFromTraits(List<string> traits)
    {
        if (traits == null || traits.Count == 0) return ComboTag.None;
        // 优先 Boss > Void > Chaos > Mech > Bug > Plant > Animal
        var priority = new[] { ComboTag.Boss, ComboTag.Void, ComboTag.Chaos, ComboTag.Mech,
                               ComboTag.Bug, ComboTag.Plant, ComboTag.Animal };
        foreach (var p in priority)
        {
            foreach (var t in traits)
                if (TraitTagMap.TryGetValue(t, out var tag) && tag == p) return p;
        }
        return ComboTag.None;
    }

    static readonly Dictionary<string, List<OrganDefinition>> _db = new Dictionary<string, List<OrganDefinition>>();
    static bool _initialized;

    public static void EnsureInitialized() { if (!_initialized) Init(); }

    static void Init()
    {
        // ===== Tier 1: 普通小怪 (tier 1, 30-60 HP) =====
        _db["rat"] = Organs("rat", "实验鼠", ComboTag.Animal, false, false, new[] {
            O("rat_head",    PartSlot.Head,   "鼠脑",  "🧠",  1,  3, PassiveEffect.FirstStrike,   0.25f, "迅捷神经反应 — 25% 先攻"),
            O("rat_torso",   PartSlot.Torso,  "鼠躯",  "🐀",  0, 10, PassiveEffect.None,          0f,    "瘦小但敏捷的身体"),
            O("rat_legs",    PartSlot.Legs,   "鼠腿",  "👟",  0,  5, PassiveEffect.DodgeRate,     0.10f, "10% 闪避率"),
        });
        _db["roach"] = Organs("roach", "辐射蟑螂", ComboTag.Plant, false, false, new[] {
            O("roach_head",  PartSlot.Head,   "蟑螂头", "🪳",  1,  4, PassiveEffect.None,          0f,    "能承受辐射的神经节"),
            O("roach_torso", PartSlot.Torso,  "硬壳",  "🛡",  0, 15, PassiveEffect.PollutionDrain, 0.3f,  "被攻击时 30% 减少 1% 污染"),
            O("roach_arm_l", PartSlot.ArmL,   "触角",  "📡",  2,  0, PassiveEffect.DefReduceEnemy, 2f,   "攻击时降低敌人 DEF 2"),
        });
        _db["slime"] = Organs("slime", "失败体-α", ComboTag.Plant, false, false, new[] {
            O("slime_torso", PartSlot.Torso,  "凝胶体", "🟢",  0, 12, PassiveEffect.RegenPerTurn, 1f, "每回合回 1HP"),
            O("slime_arm_r", PartSlot.ArmR,   "触手",   "〰",  2,  0, PassiveEffect.BleedOnHit,   0.15f, "15% 概率流血"),
            O("slime_legs",  PartSlot.Legs,   "基底",   "🟩",  0,  3, PassiveEffect.None,         0f,   "无定形基底"),
        });
        _db["dog"] = Organs("dog", "看门犬", ComboTag.Animal, false, false, new[] {
            O("dog_head",    PartSlot.Head,   "犬首",   "🐕",  3,  0, PassiveEffect.BleedOnHit,   0.20f, "嗥叫 — 20% 概率流血"),
            O("dog_torso",   PartSlot.Torso,  "犬躯",   "🐾",  0, 15, PassiveEffect.None,         0f,    "忠诚的伴侣体格"),
            O("dog_legs",    PartSlot.Legs,   "犬腿",   "🦴",  1,  5, PassiveEffect.FirstStrike,  0.20f, "20% 先攻"),
            O("dog_arm_r",   PartSlot.ArmR,   "犬尾",   "🌀",  2,  0, PassiveEffect.DodgeRate,    0.10f, "平衡 — 10% 闪避"),
        });
        _db["gecko"] = Organs("gecko", "壁虎变体", ComboTag.Animal, false, false, new[] {
            O("gecko_head",  PartSlot.Head,   "壁虎脑", "🦎",  2,  0, PassiveEffect.CritRate,    0.10f, "10% 暴击率"),
            O("gecko_arm_l", PartSlot.ArmL,   "弹性手", "🤚",  2,  0, PassiveEffect.PhaseDodge,  0.15f, "15% 概率完全躲避"),
            O("gecko_legs",  PartSlot.Legs,   "粘性脚", "🦶",  0,  4, PassiveEffect.DodgeRate,   0.08f, "8% 闪避"),
        });
        _db["drone"] = Organs("drone", "故障无人机", ComboTag.Mech, false, false, new[] {
            O("drone_head",  PartSlot.Head,   "光学头", "📷",  4,  0, PassiveEffect.DefReduceEnemy, 3f, "扫描 — 降低敌人 DEF 3"),
            O("drone_torso", PartSlot.Torso,  "能量核", "⚡",  2,  5, PassiveEffect.OverloadCdReduction, 0.5f, "技能 CD -50%"),
            O("drone_arm_l", PartSlot.ArmL,   "螺旋桨", "🌀",  3,  0, PassiveEffect.BleedOnHit,  0.15f, "切割 — 15% 流血"),
        });

        // ===== Tier 2: 培育区 (120-180 HP) =====
        _db["wolf"] = Organs("wolf", "培育狼", ComboTag.Animal, false, false, new[] {
            O("wolf_head",   PartSlot.Head,   "狼首",   "🐺",  5,  0, PassiveEffect.BleedOnHit,   0.25f, "狂暴撕咬 — 25% 流血"),
            O("wolf_torso",  PartSlot.Torso,  "狼躯",   "🌕",  0, 20, PassiveEffect.None,         0f,    "强壮的胸肌"),
            O("wolf_arms",   PartSlot.ArmL,   "狼爪",   "🐾",  4,  0, PassiveEffect.None,         0f,    "撕裂力 +4 ATK"),
            O("wolf_legs",   PartSlot.Legs,   "狼腿",   "🏃",  1,  6, PassiveEffect.FirstStrike,  0.30f, "30% 先攻"),
        });
        _db["spider"] = Organs("spider", "酸液蜘蛛", ComboTag.Bug, false, false, new[] {
            O("spider_head", PartSlot.Head,   "蜘蛛脑", "🕷",  3,  0, PassiveEffect.FearChance,   0.15f, "恐惧 — 15% 敌人跳过回合"),
            O("spider_arm_l", PartSlot.ArmL,  "毒牙",   "💉",  4,  0, PassiveEffect.PoisonDot,   3f,    "攻击附带 3 DOT 中毒"),
            O("spider_arm_r", PartSlot.ArmR,  "蜘蛛丝", "🕸",  2,  0, PassiveEffect.SilkWebStun, 0.30f, "30% 概率眩晕敌人 1 回合"),
            O("spider_legs",  PartSlot.Legs,  "蛛腿",   "🦵",  1,  4, PassiveEffect.DodgeRate,    0.12f, "12% 闪避"),
        });
        _db["bat"] = Organs("bat", "铁爪猴", ComboTag.Animal, false, false, new[] {
            O("bat_head",    PartSlot.Head,   "猴脑",   "🐒",  4,  0, PassiveEffect.LifeSteal,    0.20f, "吸血 — 攻击回复 20% 伤害"),
            O("bat_arm_l",   PartSlot.ArmL,   "铁爪",   "⚔",  5,  0, PassiveEffect.CritRate,     0.12f, "12% 暴击率"),
            O("bat_legs",    PartSlot.Legs,   "蝠腿",   "🦇",  1,  3, PassiveEffect.FirstStrike,  0.20f, "20% 先攻"),
        });
        _db["wasp"] = Organs("wasp", "变异黄蜂", ComboTag.Bug, false, false, new[] {
            O("wasp_head",   PartSlot.Head,   "蜂王脑", "🐝",  3,  0, PassiveEffect.PoisonDot,   4f,    "毒液 — 4 DOT"),
            O("wasp_torso",  PartSlot.Torso,  "蜂躯",   "🟡",  0, 18, PassiveEffect.None,         0f,    "薄而锋利的外骨骼"),
            O("wasp_arm_r",  PartSlot.ArmR,   "尾针",   "📌",  4,  0, PassiveEffect.PoisonDot,   3f,    "毒刺 — 3 DOT"),
            O("wasp_legs",   PartSlot.Legs,   "蜂翼",   "🪽",  1,  2, PassiveEffect.DodgeRate,    0.15f, "15% 闪避"),
        });
        _db["guard"] = Organs("guard", "失控警卫", ComboTag.Mech, false, false, new[] {
            O("guard_head",  PartSlot.Head,   "头盔",   "⛑",  3,  0, PassiveEffect.DefReduceEnemy, 2f, "扫描 — DEF -2"),
            O("guard_torso", PartSlot.Torso,  "防弹甲", "🛡",  0, 30, PassiveEffect.None,         0f,    "重型防弹甲 +30 HP"),
            O("guard_arm_l", PartSlot.ArmL,   "电击警棍","⚡",  5,  0, PassiveEffect.MultiAttack,  0f,    "多重攻击 (额外 1 次)"),
            O("guard_legs",  PartSlot.Legs,   "警卫靴", "👢",  1,  4, PassiveEffect.None,         0f,    "稳固的步伐"),
        });
        _db["vine"] = Organs("vine", "绞缠藤蔓", ComboTag.Plant, false, false, new[] {
            O("vine_head",   PartSlot.Head,   "藤蔓芽", "🌱",  3,  0, PassiveEffect.AoeAttack,    0f,    "藤鞭 — AOE 攻击"),
            O("vine_torso",  PartSlot.Torso,  "藤蔓身", "🌿",  0, 25, PassiveEffect.RegenPerTurn, 2f,    "光合 — 每回合回 2HP"),
            O("vine_arm_r",  PartSlot.ArmR,   "尖刺藤", "🌵",  2,  0, PassiveEffect.SilkWebStun,  0.25f, "25% 概率眩晕"),
            O("vine_legs",   PartSlot.Legs,   "根须",   "🍃",  0,  5, PassiveEffect.PollutionDrain, 0.2f, "20% 减少污染"),
        });
        _db["tentacle"] = Organs("tentacle", "触手体", ComboTag.Plant, false, false, new[] {
            O("tentacle_head",  PartSlot.Head,  "触手头", "🐙", 3,  0, PassiveEffect.LifeSteal,   0.15f, "吸取 — 15% 吸血"),
            O("tentacle_torso", PartSlot.Torso, "触手身", "🐌", 0, 20, PassiveEffect.RegenPerTurn, 1f, "每回合回 1HP"),
            O("tentacle_arm_l", PartSlot.ArmL,  "触手A",  "〰", 3,  0, PassiveEffect.IgnoreDef,   0.15f, "15% 无视 DEF"),
            O("tentacle_arm_r", PartSlot.ArmR,  "触手B",  "〰", 3,  0, PassiveEffect.MultiAttack, 0f,    "额外一次触手攻击"),
        });

        // ===== Tier 2.5: Boss1/Boss2 =====
        _db["boss1"] = Organs("boss1", "实验主管", ComboTag.Boss, true, false, new[] {
            O("boss1_head",  PartSlot.Head,  "主管脑",   "👁",  6,  0, PassiveEffect.CritRate,      0.15f, "领袖决策 — 15% 暴击"),
            O("boss1_torso", PartSlot.Torso, "实验袍",   "👔",  0, 40, PassiveEffect.RegenPerTurn,  3f,    "再生袍 — 每回合回 3HP"),
            O("boss1_arm_l", PartSlot.ArmL,  "样本管",   "🧪",  5,  0, PassiveEffect.PoisonDot,     5f,    "生化毒物 — 5 DOT"),
            O("boss1_arm_r", PartSlot.ArmR,  "实验记录", "📜",  4,  0, PassiveEffect.DefReduceEnemy, 4f, "知识 — DEF -4"),
            O("boss1_legs",  PartSlot.Legs,  "主管靴",   "👞",  2,  6, PassiveEffect.FirstStrike,   0.30f, "30% 先攻"),
        });
        _db["boss2"] = Organs("boss2", "培育主管", ComboTag.Boss, true, false, new[] {
            O("boss2_head",  PartSlot.Head,  "培育脑",   "🧬", 5,  0, PassiveEffect.CounterChance,   0.35f, "反击 — 35% 概率反击"),
            O("boss2_torso", PartSlot.Torso, "培育服",   "🎀", 0, 45, PassiveEffect.RegenPerTurn,    2f,    "2 HP/回合"),
            O("boss2_arm_l", PartSlot.ArmL,  "掠夺之手", "🤲", 6,  0, PassiveEffect.LifeSteal,      0.25f, "掠夺 — 25% 吸血"),
            O("boss2_arm_r", PartSlot.ArmR,  "育种器",   "🌱", 4,  0, PassiveEffect.MultiAttack,    0f,    "额外一次攻击"),
        });

        // ===== Tier 3: 中阶 (250-400 HP) =====
        _db["larva"] = Organs("larva", "实验体-Ω", ComboTag.Plant, false, false, new[] {
            O("larva_torso", PartSlot.Torso, "Ω-身体",  "🟠", 0, 35, PassiveEffect.RegenPerTurn,  3f,    "再生 — 每回合回 3HP"),
            O("larva_arm_l", PartSlot.ArmL,  "前肢",   "🦗", 4,  0, PassiveEffect.BleedOnHit,    0.20f, "20% 流血"),
            O("larva_legs",  PartSlot.Legs,  "尾根",   "🐛", 1,  8, PassiveEffect.DodgeRate,     0.10f, "10% 闪避"),
        });
        _db["mantis"] = Organs("mantis", "镰刀螳螂", ComboTag.Chaos, false, false, new[] {
            O("mantis_head", PartSlot.Head, "螳螂脑",  "🦗", 4,  0, PassiveEffect.CritRate,     0.25f, "25% 暴击 (镰刀精准)"),
            O("mantis_arm_l", PartSlot.ArmL,"镰刀A",   "🗡", 7,  0, PassiveEffect.CritRate,     0.15f, "15% 暴击"),
            O("mantis_arm_r", PartSlot.ArmR,"镰刀B",   "🗡", 7,  0, PassiveEffect.BleedOnHit,   0.30f, "30% 流血"),
            O("mantis_legs", PartSlot.Legs, "螳螂腿",  "👟", 2,  5, PassiveEffect.FirstStrike,  0.25f, "25% 先攻"),
        });
        _db["beetle"] = Organs("beetle", "装甲甲虫", ComboTag.Mech, false, false, new[] {
            O("beetle_head", PartSlot.Head, "甲虫脑",  "🪲", 3,  0, PassiveEffect.None,         0f,    "简单但稳定的神经系统"),
            O("beetle_torso", PartSlot.Torso,"甲身",   "🛡", 0, 50, PassiveEffect.None,         0f,    "厚甲壳 — 50 HP"),
            O("beetle_arm_l", PartSlot.ArmL,"前角",   "🦏", 6,  0, PassiveEffect.IgnoreDef,    0.20f, "20% 无视 DEF"),
            O("beetle_arm_r", PartSlot.ArmR,"鞘翅",   "✨", 4,  0, PassiveEffect.None,         0f,    "厚重的攻击"),
            O("beetle_legs", PartSlot.Legs, "甲虫腿",  "🦵", 1, 10, PassiveEffect.None,         0f,    "稳固的支撑"),
        });
        _db["worm"] = Organs("worm", "寄生蠕虫", ComboTag.Bug, false, false, new[] {
            O("worm_torso", PartSlot.Torso, "蠕虫身",  "🪱", 0, 30, PassiveEffect.RegenPerTurn, 1f,    "再生 — 1 HP/回合"),
            O("worm_head",  PartSlot.Head,  "钩嘴",    "👁", 5,  0, PassiveEffect.LifeSteal,    0.30f, "寄生强 — 30% 吸血"),
            O("worm_arm_r", PartSlot.ArmR,  "尾部",    "〰", 4,  0, PassiveEffect.PoisonDot,    3f,    "中毒 — 3 DOT"),
        });
        _db["moth"] = Organs("moth", "毒粉飞蛾", ComboTag.Bug, false, false, new[] {
            O("moth_head",  PartSlot.Head,  "蛾脑",    "🦋", 3,  0, PassiveEffect.PoisonDot,    4f,    "毒粉 — 4 DOT"),
            O("moth_arm_l", PartSlot.ArmL,  "翅鳞",    "✨", 2,  0, PassiveEffect.FearChance,   0.20f, "20% 恐惧"),
            O("moth_legs",  PartSlot.Legs,  "蛾腿",    "🪽", 1,  3, PassiveEffect.DodgeRate,    0.20f, "20% 闪避 (飞行)"),
        });
        _db["scorpion"] = Organs("scorpion", "守卫者", ComboTag.Mech, false, false, new[] {
            O("scorpion_head", PartSlot.Head, "蝎脑",    "🦂", 4,  0, PassiveEffect.CritRate,     0.12f, "12% 暴击"),
            O("scorpion_torso", PartSlot.Torso,"蝎甲",   "🛡", 0, 45, PassiveEffect.None,         0f,    "装甲 — 45 HP"),
            O("scorpion_arm_r", PartSlot.ArmR, "毒尾",    "📌", 6,  0, PassiveEffect.PoisonDot,    6f,    "致命毒 — 6 DOT"),
            O("scorpion_legs", PartSlot.Legs, "蝎腿",    "🦵", 2,  8, PassiveEffect.None,         0f,    "稳定的下盘"),
        });
        _db["hydra"] = Organs("hydra", "多头蛇怪", ComboTag.Chaos, false, false, new[] {
            O("hydra_head",  PartSlot.Head,  "主蛇头",  "🐍", 5,  0, PassiveEffect.MultiAttack,  0f,    "额外一次攻击 (多头)"),
            O("hydra_torso", PartSlot.Torso, "蛇身",    "〰",  0, 35, PassiveEffect.RegenPerTurn, 2f,    "再生 — 2 HP/回合"),
            O("hydra_arm_l", PartSlot.ArmL,  "蛇头A",   "🐍", 3,  0, PassiveEffect.CritRate,     0.15f, "撕裂 — 15% 暴击"),
            O("hydra_arm_r", PartSlot.ArmR,  "蛇头B",   "🐍", 3,  0, PassiveEffect.BleedOnHit,   0.25f, "25% 流血"),
        });
        _db["queen"] = Organs("queen", "虫后", ComboTag.Bug, false, false, new[] {
            O("queen_head",  PartSlot.Head,  "虫后脑",  "👑", 4,  0, PassiveEffect.PoisonDot,    5f,    "毒后 — 5 DOT"),
            O("queen_torso", PartSlot.Torso, "虫后腹",  "🐝",  0, 40, PassiveEffect.RegenPerTurn, 3f,    "繁殖力 — 3 HP/回合"),
            O("queen_arm_r", PartSlot.ArmR,  "产卵器",  "📦", 4,  0, PassiveEffect.MultiAttack,  0f,    "召唤小虫 — 额外一次攻击"),
        });

        // ===== Tier 4: 虚空层 (550-800 HP) =====
        _db["shade"] = Organs("shade", "暗影", ComboTag.Void, false, false, new[] {
            O("shade_head",  PartSlot.Head,  "暗影核",  "👤", 6,  0, PassiveEffect.FearChance,   0.25f, "恐惧 — 25% 敌人跳过回合"),
            O("shade_arm_l", PartSlot.ArmL,  "暗影爪",  "🌑", 6,  0, PassiveEffect.PhaseDodge,   0.30f, "相位 — 30% 完全躲避"),
            O("shade_legs",  PartSlot.Legs,  "暗影尾",  "🌫", 2,  5, PassiveEffect.PhaseDodge,   0.15f, "15% 相位闪避"),
        });
        _db["lurker"] = Organs("lurker", "虚空潜伏者", ComboTag.Void, false, false, new[] {
            O("lurker_head", PartSlot.Head,  "潜伏脑",  "👁", 7,  0, PassiveEffect.FirstStrike,  0.35f, "伏击 — 35% 先攻"),
            O("lurker_torso", PartSlot.Torso,"虚空皮",  "🌑", 0, 35, PassiveEffect.PhaseDodge,   0.20f, "20% 相位躲避"),
            O("lurker_arm_r", PartSlot.ArmR, "潜伏手",  "👻", 5,  0, PassiveEffect.IgnoreDef,    0.25f, "25% 无视 DEF"),
        });
        _db["wraith"] = Organs("wraith", "怨灵", ComboTag.Void, false, false, new[] {
            O("wraith_head", PartSlot.Head,  "怨念",    "👻", 6,  0, PassiveEffect.FearChance,   0.30f, "恐惧 — 30%"),
            O("wraith_arm_l", PartSlot.ArmL, "吸取手",  "🌀", 5,  0, PassiveEffect.LifeSteal,    0.40f, "吸取 — 40% 吸血"),
            O("wraith_legs", PartSlot.Legs,  "幽灵尾",  "🌫", 1,  4, PassiveEffect.PhaseDodge,   0.25f, "25% 相位闪避"),
        });
        _db["voidbeast"] = Organs("voidbeast", "虚空兽", ComboTag.Void, false, false, new[] {
            O("voidbeast_head", PartSlot.Head, "虚空脑", "👾", 8,  0, PassiveEffect.PhaseDodge,   0.20f, "20% 相位躲避"),
            O("voidbeast_torso", PartSlot.Torso,"虚空体","🌑", 0, 50, PassiveEffect.None,         0f,    "虚无材质 — 50 HP"),
            O("voidbeast_arm_l", PartSlot.ArmL,"虚空爪","🦾", 7,  0, PassiveEffect.BleedOnHit,   0.30f, "30% 流血"),
            O("voidbeast_legs", PartSlot.Legs, "虚空腿",  "👻", 2,  6, PassiveEffect.FirstStrike,  0.30f, "30% 先攻"),
        });
        _db["nightmare"] = Organs("nightmare", "梦魇", ComboTag.Void, false, false, new[] {
            O("nightmare_head", PartSlot.Head, "梦魇核", "😈", 7,  0, PassiveEffect.FearChance,   0.35f, "恐惧 — 35%"),
            O("nightmare_arm_l", PartSlot.ArmL,"梦魇手",  "🖐", 6,  0, PassiveEffect.LifeSteal,    0.35f, "吸取 — 35% 吸血"),
            O("nightmare_torso", PartSlot.Torso,"梦魇体", "🌙", 0, 40, PassiveEffect.None,         0f,    "噩梦凝结的物质"),
        });

        // ===== Tier 4 Elite =====
        _db["watcher"] = Organs("watcher", "深渊守望者", ComboTag.Void, false, true, new[] {
            O("watcher_head", PartSlot.Head,  "深渊之眼","👁", 8,  0, PassiveEffect.DefReduceEnemy, 5f, "深渊凝视 — DEF -5"),
            O("watcher_torso", PartSlot.Torso,"守望甲","🛡", 0, 60, PassiveEffect.CounterChance, 0.40f, "反击 — 40% 概率"),
            O("watcher_arm_r", PartSlot.ArmR, "守望杖",  "🪄", 7,  0, PassiveEffect.MultiAttack, 0f,    "额外一次攻击"),
        });
        _db["titan"] = Organs("titan", "腐化泰坦", ComboTag.Mech, false, true, new[] {
            O("titan_head", PartSlot.Head,    "泰坦脑",  "🧠", 7,  0, PassiveEffect.CritRate,     0.18f, "18% 暴击"),
            O("titan_torso", PartSlot.Torso,  "泰坦甲",  "🛡",  0, 80, PassiveEffect.RegenPerTurn, 3f,    "3 HP/回合"),
            O("titan_arm_l", PartSlot.ArmL,   "泰坦拳A", "👊", 8,  0, PassiveEffect.IgnoreDef,    0.25f, "25% 无视 DEF"),
            O("titan_arm_r", PartSlot.ArmR,   "泰坦拳B", "👊", 8,  0, PassiveEffect.None,         0f,    "纯粹的力量"),
        });
        _db["colossus"] = Organs("colossus", "虚空巨像", ComboTag.Void, false, true, new[] {
            O("colossus_head", PartSlot.Head,  "巨像核",  "⭐", 9,  0, PassiveEffect.PhaseDodge,   0.25f, "25% 相位躲避"),
            O("colossus_torso", PartSlot.Torso,"巨像甲", "🛡",  0, 100, PassiveEffect.None,        0f,    "巨型装甲 — 100 HP"),
            O("colossus_arm_r", PartSlot.ArmR, "反击手",  "🤖", 7,  0, PassiveEffect.CounterChance, 0.45f, "45% 反击"),
        });

        // ===== Tier 5: Boss3/4/5 =====
        _db["boss3"] = Organs("boss3", "污染核心", ComboTag.Boss, true, false, new[] {
            O("boss3_head",  PartSlot.Head,  "核心意识", "💠", 10,  0, PassiveEffect.PollutionDamage, 0f, "污染爆发 — 60%+ 污染时额外伤害"),
            O("boss3_torso", PartSlot.Torso, "核心躯体", "🟣",  0, 60, PassiveEffect.RegenPerTurn, 4f,    "4 HP/回合"),
            O("boss3_arm_l", PartSlot.ArmL,  "污染触手A","〰", 6,  0, PassiveEffect.MultiAttack, 0f,    "多重攻击"),
            O("boss3_arm_r", PartSlot.ArmR,  "污染触手B","〰", 6,  0, PassiveEffect.PoisonDot,    8f,    "致命毒 — 8 DOT"),
            O("boss3_legs",  PartSlot.Legs,  "核心基座", "🔮", 3, 10, PassiveEffect.PhaseDodge,   0.15f, "15% 相位"),
        });
        _db["boss4"] = Organs("boss4", "深渊领主", ComboTag.Boss, true, false, new[] {
            O("boss4_head",  PartSlot.Head,  "领主核心",  "👑", 11, 0, PassiveEffect.PhaseDodge,   0.35f, "35% 相位"),
            O("boss4_torso", PartSlot.Torso, "领主甲",    "👘",  0, 90, PassiveEffect.RegenPerTurn, 5f,    "5 HP/回合"),
            O("boss4_arm_l", PartSlot.ArmL,  "领主爪A",   "🦾", 10, 0, PassiveEffect.MultiAttack,  0f,    "多重攻击"),
            O("boss4_arm_r", PartSlot.ArmR,  "领主爪B",   "🦾", 10, 0, PassiveEffect.FearChance,   0.40f, "40% 恐惧"),
        });
        _db["boss5"] = Organs("boss5", "真实形态", ComboTag.Boss, true, false, new[] {
            O("boss5_head",  PartSlot.Head,  "终极意识",  "🌌", 15,  0, PassiveEffect.MultiAttack,    0f,    "多重攻击 (BOSS 专属)"),
            O("boss5_torso", PartSlot.Torso, "原初躯体",  "⭐",  0, 150, PassiveEffect.RegenPerTurn,  6f,    "6 HP/回合"),
            O("boss5_arm_l", PartSlot.ArmL,  "原初触手A", "〰", 12,  0, PassiveEffect.PhaseDodge,    0.30f, "30% 相位"),
            O("boss5_arm_r", PartSlot.ArmR,  "原初触手B", "〰", 12,  0, PassiveEffect.CritRate,      0.25f, "25% 暴击"),
            O("boss5_legs",  PartSlot.Legs,  "维度裂隙",  "🌀",  4, 10, PassiveEffect.FirstStrike,   0.40f, "40% 先攻"),
        });

        // ===== 剩余普通怪 =====
        _db["chaos"] = Organs("chaos", "混沌之子", ComboTag.Chaos, false, false, new[] {
            O("chaos_head",  PartSlot.Head,  "混沌核",  "🌀", 8,  0, PassiveEffect.MultiAttack, 0f,    "多重攻击"),
            O("chaos_torso", PartSlot.Torso, "混沌体",  "🌈", 0, 45, PassiveEffect.RegenPerTurn, 2f, "2 HP/回合"),
            O("chaos_arm_r", PartSlot.ArmR,  "混沌爪",  "🦾", 6,  0, PassiveEffect.BleedOnHit,  0.25f, "25% 流血"),
        });
        _db["deathknight"] = Organs("deathknight", "死亡骑士", ComboTag.Void, false, false, new[] {
            O("deathknight_head", PartSlot.Head, "头盔", "⚔", 7,  0, PassiveEffect.CounterChance, 0.30f, "30% 反击"),
            O("deathknight_torso", PartSlot.Torso,"重甲", "🛡", 0, 70, PassiveEffect.None,        0f,    "不死的沉重 — 70 HP"),
            O("deathknight_arm_l", PartSlot.ArmL, "大剑","⚔", 9,  0, PassiveEffect.LifeSteal,   0.25f, "吸血剑 — 25% 吸血"),
        });
        _db["horror"] = Organs("horror", "远古恐惧", ComboTag.Void, false, false, new[] {
            O("horror_head", PartSlot.Head, "恐惧眼",  "👁", 8,  0, PassiveEffect.FearChance,  0.40f, "40% 恐惧"),
            O("horror_torso", PartSlot.Torso,"恐惧体", "🌒", 0, 55, PassiveEffect.RegenPerTurn, 1f, "再生"),
            O("horror_arm_r", PartSlot.ArmR,"吸取触","〰", 7,  0, PassiveEffect.LifeSteal,   0.35f, "35% 吸血"),
        });
        _db["plague"] = Organs("plague", "瘟疫使者", ComboTag.Bug, false, false, new[] {
            O("plague_head", PartSlot.Head, "瘟疫核",  "☠", 7,  0, PassiveEffect.PoisonDot,   10f,   "瘟疫 — 10 DOT"),
            O("plague_torso", PartSlot.Torso,"瘟疫袍", "🟢", 0, 50, PassiveEffect.PollutionDrain, 0.3f, "30% 减少污染"),
            O("plague_arm_l", PartSlot.ArmL,"炸孢",   "💥", 6,  0, PassiveEffect.BleedOnHit,  0.30f, "爆炸 — 30% 流血"),
        });
        _db["origin"] = Organs("origin", "原初寄生体", ComboTag.Plant, false, false, new[] {
            O("origin_head",  PartSlot.Head,  "原初意识", "🌱", 9,  0, PassiveEffect.MultiAttack, 0f,    "多重攻击"),
            O("origin_torso", PartSlot.Torso, "原初躯",   "🟢", 0, 70, PassiveEffect.RegenPerTurn, 5f, "5 HP/回合"),
            O("origin_arm_l", PartSlot.ArmL,  "原初触手A", "〰", 7, 0, PassiveEffect.PoisonDot,   6f, "中毒 — 6 DOT"),
            O("origin_arm_r", PartSlot.ArmR,  "原初触手B", "〰", 7, 0, PassiveEffect.SilkWebStun, 0.35f, "35% 眩晕"),
        });
        _db["voiddragon"] = Organs("voiddragon", "虚空幼龙", ComboTag.Void, false, false, new[] {
            O("voiddragon_head", PartSlot.Head,  "龙首", "🐉", 10, 0, PassiveEffect.MultiAttack, 0f, "多重攻击"),
            O("voiddragon_torso", PartSlot.Torso,"龙躯", "🐲", 0, 80, PassiveEffect.None,        0f, "龙鳞 — 80 HP"),
            O("voiddragon_arm_l", PartSlot.ArmL, "龙爪A","🦅", 8,  0, PassiveEffect.CritRate,    0.20f, "20% 暴击"),
            O("voiddragon_legs", PartSlot.Legs,  "龙翼", "🪽", 3,  6, PassiveEffect.PhaseDodge,  0.20f, "20% 相位躲避"),
        });
        _db["zero_container"] = Organs("zero_container", "零号容器", ComboTag.Boss, true, false, new[] {
            O("zero_head",  PartSlot.Head,  "零号意识", "💠", 5,  0, PassiveEffect.PollutionDamage, 0f, "污染爆发"),
            O("zero_torso", PartSlot.Torso, "容器体",   "📦",  0, 80, PassiveEffect.RegenPerTurn, 4f,    "4 HP/回合"),
            O("zero_arm_r", PartSlot.ArmR,  "实验管",   "🧪", 4,  0, PassiveEffect.PoisonDot,    5f,    "生化 — 5 DOT"),
        });

        // human 没有器官 (不能从自身获取)
        _initialized = true;
    }

    // ===== 工厂方法 =====
    static OrganDefinition O(string id, PartSlot slot, string name, string icon,
                            int atk, int hp, PassiveEffect passive, float passiveVal, string lore)
    {
        return new OrganDefinition
        {
            id = id, displayName = name, iconChar = icon, slot = slot,
            atkBonus = atk, hpBonus = hp, passiveType = passive, passiveValue = passiveVal,
            lore = lore,
        };
    }

    static List<OrganDefinition> Organs(string monsterId, string monsterName, ComboTag tag, bool isBoss, bool isElite, params OrganDefinition[] defs)
    {
        var list = new List<OrganDefinition>(defs);
        foreach (var o in list)
        {
            o.sourceMonsterId = monsterId;
            o.sourceMonsterName = monsterName;
            o.comboTag = tag;
            o.isBossOrgan = isBoss;
            o.isEliteOrgan = isElite;
        }
        return list;
    }

    // ===== 公共 API =====

    /// <summary>获取某只怪身上所有可获得器官</summary>
    /// <param name="monsterId">怪物的唯一 ID (如 "rat", "boss1")</param>
    /// <returns>该怪物身上所有器官的拷贝；如果怪物不存在则返回空列表</returns>
    public static List<OrganDefinition> GetByMonster(string monsterId)
    {
        EnsureInitialized();
        return _db.TryGetValue(monsterId, out var list) ? new List<OrganDefinition>(list) : new List<OrganDefinition>();
    }

    /// <summary>获取所有器官 (图鉴用)</summary>
    /// <returns>数据库中所有器官定义的扁平列表拷贝</returns>
    public static List<OrganDefinition> GetAll()
    {
        EnsureInitialized();
        var all = new List<OrganDefinition>();
        foreach (var kv in _db) all.AddRange(kv.Value);
        return all;
    }

    /// <summary>按部位槽过滤</summary>
    /// <param name="slot">目标部位槽</param>
    /// <returns>所有匹配该槽位的器官定义列表</returns>
    public static List<OrganDefinition> GetBySlot(PartSlot slot)
    {
        EnsureInitialized();
        var result = new List<OrganDefinition>();
        foreach (var kv in _db)
            foreach (var o in kv.Value)
                if (o.slot == slot) result.Add(o);
        return result;
    }

    /// <summary>按 comboTag 过滤</summary>
    /// <param name="tag">目标 ComboTag</param>
    /// <returns>所有匹配该 tag 的器官定义列表</returns>
    public static List<OrganDefinition> GetByTag(ComboTag tag)
    {
        EnsureInitialized();
        var result = new List<OrganDefinition>();
        foreach (var kv in _db)
            foreach (var o in kv.Value)
                if (o.comboTag == tag) result.Add(o);
        return result;
    }

    /// <summary>按 id 查找</summary>
    /// <param name="id">器官的唯一 ID</param>
    /// <returns>匹配的器官定义；找不到则返回 null</returns>
    public static OrganDefinition GetById(string id)
    {
        EnsureInitialized();
        foreach (var kv in _db)
            foreach (var o in kv.Value)
                if (o.id == id) return o;
        return null;
    }

    /// <summary>总怪物数</summary>
    public static int MonsterCount { get { EnsureInitialized(); return _db.Count; } }
}
