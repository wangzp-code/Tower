using System.Collections.Generic;
using BioAssembly;

/// <summary>
/// 器官数据库 —— 每个器官都有 增益 + 代价
/// 流派分 4 方向：快攻(Animal/Chaos) · 坦克(Plant/Mech) · 吸血(Bug) · 混乱(Void)
/// 系统累加逻辑: sum += atkBonus/hpBonus/defBonus (负值自动扣减)
/// </summary>
public static class OrganDatabase
{
    // ==================== Trait → ComboTag 映射 ====================
    static readonly Dictionary<string, ComboTag> TraitTagMap = new Dictionary<string, ComboTag>
    {
        { "迅捷", ComboTag.Animal }, { "狂暴", ComboTag.Animal }, { "吸血", ComboTag.Animal },
        { "忠诚", ComboTag.Animal },
        { "再生", ComboTag.Plant }, { "再生+", ComboTag.Plant },
        { "毒素", ComboTag.Bug }, { "蛛网", ComboTag.Bug }, { "寄生强", ComboTag.Bug }, { "召唤", ComboTag.Bug },
        { "电击", ComboTag.Mech }, { "护甲", ComboTag.Mech },
        { "相位", ComboTag.Void }, { "不死", ComboTag.Void }, { "恐惧", ComboTag.Void }, { "吸取", ComboTag.Void },
        { "暴击", ComboTag.Chaos }, { "撕裂", ComboTag.Chaos }, { "多重攻", ComboTag.Chaos },
        { "爆炸", ComboTag.Chaos }, { "反击", ComboTag.Chaos }, { "掠夺", ComboTag.Chaos },
        { "污染光", ComboTag.Chaos }, { "伏击", ComboTag.Chaos },
        { "领袖", ComboTag.Boss },
    };

    public static ComboTag InferTagFromTraits(List<string> traits)
    {
        if (traits == null || traits.Count == 0) return ComboTag.None;
        var priority = new[] { ComboTag.Boss, ComboTag.Void, ComboTag.Chaos, ComboTag.Mech,
                               ComboTag.Bug, ComboTag.Plant, ComboTag.Animal };
        foreach (var p in priority)
            foreach (var t in traits)
                if (TraitTagMap.TryGetValue(t, out var tag) && tag == p) return p;
        return ComboTag.None;
    }

    static readonly Dictionary<string, List<OrganDefinition>> _db = new Dictionary<string, List<OrganDefinition>>();
    static bool _initialized;
    public static void EnsureInitialized() { if (!_initialized) Init(); }

    static void Init()
    {
        // ===== Tier 1: 普通小怪 (30-60 HP) =====
        // 方向: rat/slime = 坦克均衡 · roach/dog = 快攻有代价
        _db["rat"] = Organs("rat", "实验鼠", ComboTag.Animal, false, false, new[] {
            // [快攻] 快攻向：神经快但脑容量小
            O("rat_head",    PartSlot.Head,   "鼠脑",  "脑",  3, -3, 0, PassiveEffect.FirstStrike,   0.25f, "迅捷神经 — 25% 先攻。代价：脑容量小 HP-3"),
            // DEF 坦克向：瘦小但敏捷的身体（防御低但够灵活）
            O("rat_torso",   PartSlot.Torso,  "鼠躯",  "鼠",  0,  8, 1, PassiveEffect.None,          0f,    "瘦小敏捷 — HP+8 防御+1。适合前排消耗"),
            // 跑 闪避：10% 闪避，血量微增
            O("rat_legs",    PartSlot.Legs,   "鼠腿",  "鞋",  0,  5, 0, PassiveEffect.DodgeRate,     0.10f, "10% 闪避率 — 灵巧走位"),
        });
        _db["roach"] = Organs("roach", "辐射蟑螂", ComboTag.Plant, false, false, new[] {
            // DEF 坦克向：辐射耐受 + 减污染
            O("roach_head",  PartSlot.Head,   "蟑螂头", "蟑",  0, 10, 2, PassiveEffect.None,          0f,    "辐射耐受 — HP+10 防御+2"),
            // DEF 坦克向：硬壳 + 被攻击时减污染
            O("roach_torso", PartSlot.Torso,  "硬壳",  "壳",  0, 12, 3, PassiveEffect.PollutionDrain, 0.3f, "硬壳 — HP+12 防御+3。被攻击 30% 减污染"),
            // [快攻] 快攻向：触角能破防，但自身 HP 较低
            O("roach_arm_l", PartSlot.ArmL,   "触角",  "触",  2, -2, 0, PassiveEffect.DefReduceEnemy, 2f,   "破防 — 攻击+2 攻击时敌人 防御-2。代价 HP-2"),
        });
        _db["slime"] = Organs("slime", "失败体-α", ComboTag.Plant, false, false, new[] {
            // [吸血] 吸血向：每回合回血
            O("slime_torso", PartSlot.Torso,  "凝胶体", "胶",  0, 12, 0, PassiveEffect.RegenPerTurn, 1f, "凝胶再生 — HP+12 每回合回 1HP"),
            // [快攻] 快攻+流血：攻击时流血，代价是 DEF 减
            O("slime_arm_r", PartSlot.ArmR,   "触手",   "触",  3,  0, -1, PassiveEffect.BleedOnHit,   0.15f, "酸液触手 — 攻击+3 15% 流血。代价 防御-1"),
            // 均衡：少量 HP + 攻击
            O("slime_legs",  PartSlot.Legs,   "基底",   "基",  1,  3, 0, PassiveEffect.None,         0f,   "流动基底 — 攻击+1 HP+3"),
        });
        _db["dog"] = Organs("dog", "看门犬", ComboTag.Animal, false, false, new[] {
            // [快攻] 快攻：嗥叫流血，但狂躁伤身体
            O("dog_head",    PartSlot.Head,   "犬首",   "犬",  4, -2, 0, PassiveEffect.BleedOnHit,   0.20f, "嗥叫 — 攻击+4 20% 流血。代价 HP-2"),
            // DEF 均衡：忠诚的体格，血量够但不硬
            O("dog_torso",   PartSlot.Torso,  "犬躯",   "爪", -1, 12, 1, PassiveEffect.None,         0f,    "忠诚体格 — HP+12 防御+1。代价 攻击-1"),
            // 跑 快攻+先攻：先攻但下盘不稳
            O("dog_legs",    PartSlot.Legs,   "犬腿",   "骨",  2,  2, -1, PassiveEffect.FirstStrike,  0.20f, "敏捷步法 — 攻击+2 HP+2 20% 先攻。代价 防御-1"),
            // [快攻] 快攻：爪击攻击但闪避流
            O("dog_arm_r",   PartSlot.ArmR,   "犬爪",   "旋",  3, -1, 0, PassiveEffect.DodgeRate,    0.10f, "爪击 — 攻击+3 10% 闪避。代价 HP-1"),
        });
        _db["gecko"] = Organs("gecko", "壁虎变体", ComboTag.Animal, false, false, new[] {
            // ! 暴击向：10% 暴击，代价 HP 低
            O("gecko_head",  PartSlot.Head,   "壁虎脑", "蜥",  2, -1, 0, PassiveEffect.CritRate,    0.10f, "精准神经 — 攻击+2 10% 暴击。代价 HP-1"),
            // [混乱] 闪避向：相位躲避，代价 DEF 低
            O("gecko_arm_l", PartSlot.ArmL,   "弹性手", "手",  2,  0, -2, PassiveEffect.PhaseDodge,  0.15f, "弹射手 — 攻击+2 15% 完全躲避。代价 防御-2"),
            // 跑 均衡：闪避 + HP 微增
            O("gecko_legs",  PartSlot.Legs,   "粘性脚", "脚",  0,  5, 0, PassiveEffect.DodgeRate,   0.08f, "爬墙 — HP+5 8% 闪避"),
        });
        _db["drone"] = Organs("drone", "故障无人机", ComboTag.Mech, false, false, new[] {
            // [快攻] 快攻：扫描破防高 ATK，但血量极低
            O("drone_head",  PartSlot.Head,   "光学头", "镜",  5, -5, 0, PassiveEffect.DefReduceEnemy, 3f, "扫描 — 攻击+5 敌人 防御-3。代价 HP-5"),
            // DEF 坦克向：能量核减 CD，但装甲薄
            O("drone_torso", PartSlot.Torso,  "能量核", "闪",  2,  5, 0, PassiveEffect.OverloadCdReduction, 0.5f, "能量核 — 攻击+2 HP+5 CD-50%"),
            // [快攻] 快攻：螺旋桨高 ATK 但被反制容易受伤
            O("drone_arm_l", PartSlot.ArmL,   "螺旋桨", "旋",  4,  0, -1, PassiveEffect.BleedOnHit,  0.15f, "切割 — 攻击+4 15% 流血。代价 防御-1"),
        });

        // ===== Tier 2: 培育区 (120-180 HP) =====
        _db["wolf"] = Organs("wolf", "培育狼", ComboTag.Animal, false, false, new[] {
            // [快攻] 快攻：狂暴撕咬高 ATK 流血，但代价不小
            O("wolf_head",   PartSlot.Head,   "狼首",   "狼",  6, -3, 0, PassiveEffect.BleedOnHit,   0.25f, "狂暴撕咬 — 攻击+6 25% 流血。代价 HP-3"),
            // DEF 坦克向：狼躯稳但攻击性弱
            O("wolf_torso",  PartSlot.Torso,  "狼躯",   "月", -2, 20, 2, PassiveEffect.None,         0f,    "强壮胸肌 — HP+20 防御+2。代价 攻击-2"),
            // [快攻] 快攻：撕裂爪
            O("wolf_arms",   PartSlot.ArmL,   "狼爪",   "爪",  5, -2, 0, PassiveEffect.None,         0f,    "撕裂爪 — 攻击+5。代价 HP-2"),
            // 跑 均衡：先攻 + HP
            O("wolf_legs",   PartSlot.Legs,   "狼腿",   "跑",  2,  4, -1, PassiveEffect.FirstStrike,  0.30f, "高速 — 攻击+2 HP+4 30% 先攻。代价 防御-1"),
        });
        _db["spider"] = Organs("spider", "酸液蜘蛛", ComboTag.Bug, false, false, new[] {
            // ! 恐惧+DOT：恐惧敌人但代价 DEF 减
            O("spider_head", PartSlot.Head,   "蜘蛛脑", "蛛",  2,  0, -2, PassiveEffect.FearChance,   0.15f, "恐惧 — 15% 敌人跳过回合。代价 防御-2"),
            // [吸血] 吸血+DOT：高 DOT 但代价 HP 减
            O("spider_arm_l", PartSlot.ArmL,  "毒牙",   "针",  4, -3, 0, PassiveEffect.PoisonDot,   3f,    "致命毒 — 攻击+4 3 DOT。代价 HP-3"),
            // [混乱] 眩晕：眩晕但代价 ATK 低
            O("spider_arm_r", PartSlot.ArmR,  "蜘蛛丝", "网",  1,  0, 0, PassiveEffect.SilkWebStun, 0.30f, "网 — 攻击+1 30% 眩晕"),
            // 跑 闪避：平衡型
            O("spider_legs",  PartSlot.Legs,  "蛛腿",   "腿",  1,  4, 0, PassiveEffect.DodgeRate,    0.12f, "灵巧 — 攻击+1 HP+4 12% 闪避"),
        });
        _db["bat"] = Organs("bat", "铁爪猴", ComboTag.Animal, false, false, new[] {
            // [吸血] 吸血向：20% 吸血，代价 DEF 减
            O("bat_head",    PartSlot.Head,   "猴脑",   "猴",  3,  0, -2, PassiveEffect.LifeSteal,    0.20f, "吸血 — 攻击+3 20% 吸血。代价 防御-2"),
            // ! 暴击向：高暴击但代价 HP 减
            O("bat_arm_l",   PartSlot.ArmL,   "铁爪",   "铁",  6, -3, 0, PassiveEffect.CritRate,     0.12f, "铁爪 — 攻击+6 12% 暴击。代价 HP-3"),
            // 跑 先攻
            O("bat_legs",    PartSlot.Legs,   "蝠腿",   "蝠",  2,  3, 0, PassiveEffect.FirstStrike,  0.20f, "俯冲 — 攻击+2 HP+3 20% 先攻"),
        });
        _db["wasp"] = Organs("wasp", "变异黄蜂", ComboTag.Bug, false, false, new[] {
            // [吸血] 吸血+DOT：4 DOT 但代价大
            O("wasp_head",   PartSlot.Head,   "蜂王脑", "蜂",  3, -4, 0, PassiveEffect.PoisonDot,   4f,    "致命毒 — 攻击+3 4 DOT。代价 HP-4"),
            // DEF 坦克向：蜂躯平衡型
            O("wasp_torso",  PartSlot.Torso,  "蜂躯",   "黄",  0, 15, 1, PassiveEffect.None,         0f,    "薄甲 — HP+15 防御+1"),
            // [快攻] 快攻：毒刺
            O("wasp_arm_r",  PartSlot.ArmR,   "尾针",   "刺",  5, -2, 0, PassiveEffect.PoisonDot,   3f,    "毒刺 — 攻击+5 3 DOT。代价 HP-2"),
            // [混乱] 闪避
            O("wasp_legs",   PartSlot.Legs,   "蜂翼",   "翼",  1,  2, 0, PassiveEffect.DodgeRate,    0.15f, "飞行 — 攻击+1 HP+2 15% 闪避"),
        });
        _db["guard"] = Organs("guard", "失控警卫", ComboTag.Mech, false, false, new[] {
            // [快攻] 快攻：扫描破防
            O("guard_head",  PartSlot.Head,   "头盔",   "盔",  3,  0, -1, PassiveEffect.DefReduceEnemy, 2f, "扫描 — 攻击+3 敌人 防御-2。代价 防御-1"),
            // DEF 坦克向：重型防弹甲高 HP 但代价 ATK 减
            O("guard_torso", PartSlot.Torso,  "防弹甲", "壳", -3, 30, 5, PassiveEffect.None,         0f,    "防弹甲 — HP+30 防御+5。代价 攻击-3（太重了）"),
            // [快攻] 快攻：电击警棍多重攻击但代价 HP 减
            O("guard_arm_l", PartSlot.ArmL,   "电击警棍","闪",  6, -4, 0, PassiveEffect.MultiAttack,  0f,    "多重攻击 — 攻击+6 额外1次。代价 HP-4"),
            // 跑 均衡
            O("guard_legs",  PartSlot.Legs,   "警卫靴", "靴",  1,  4, 0, PassiveEffect.None,         0f,    "稳固 — 攻击+1 HP+4"),
        });
        _db["vine"] = Organs("vine", "绞缠藤蔓", ComboTag.Plant, false, false, new[] {
            // [混乱] AOE：AOE 但代价 ATK 低
            O("vine_head",   PartSlot.Head,   "藤蔓芽", "芽",  1,  5, 0, PassiveEffect.AoeAttack,    0f,    "藤鞭 — 攻击+1 HP+5 AOE 攻击"),
            // DEF 坦克向：再生高 HP 但代价 ATK 减
            O("vine_torso",  PartSlot.Torso,  "藤蔓身", "藤", -2, 22, 2, PassiveEffect.RegenPerTurn, 2f, "光合 — HP+22 防御+2 回 2HP/回合。代价 攻击-2"),
            // [混乱] 眩晕
            O("vine_arm_r",  PartSlot.ArmR,   "尖刺藤", "棘",  2,  0, -1, PassiveEffect.SilkWebStun,  0.25f, "尖刺 — 攻击+2 25% 眩晕。代价 防御-1"),
            // DEF 减污染
            O("vine_legs",   PartSlot.Legs,   "根须",   "叶",  0,  5, 1, PassiveEffect.PollutionDrain, 0.2f, "根系 — HP+5 防御+1 20% 减污染"),
        });
        _db["tentacle"] = Organs("tentacle", "触手体", ComboTag.Plant, false, false, new[] {
            // [吸血] 吸血：高吸血但代价 DEF 减
            O("tentacle_head",  PartSlot.Head,  "触手头", "章", 3,  0, -2, PassiveEffect.LifeSteal,   0.15f, "吸取 — 攻击+3 15% 吸血。代价 防御-2"),
            // DEF 坦克向：再生
            O("tentacle_torso", PartSlot.Torso, "触手身", "蜗", 0, 18, 1, PassiveEffect.RegenPerTurn, 1f, "再生 — HP+18 防御+1 回 1HP/回合"),
            // [快攻] 快攻：无视 DEF
            O("tentacle_arm_l", PartSlot.ArmL,  "触手A",  "触", 4, -2, 0, PassiveEffect.IgnoreDef,   0.15f, "穿透 — 攻击+4 15% 无视 DEF。代价 HP-2"),
            // [快攻] 多重攻击
            O("tentacle_arm_r", PartSlot.ArmR,  "触手B",  "触", 3,  0, -1, PassiveEffect.MultiAttack, 0f,    "额外攻击 — 攻击+3。代价 防御-1"),
        });

        // ===== Tier 2.5: Boss1/Boss2 =====
        _db["boss1"] = Organs("boss1", "实验主管", ComboTag.Boss, true, false, new[] {
            O("boss1_head",  PartSlot.Head,  "主管脑",   "眼",  7, -3, 0, PassiveEffect.CritRate,      0.15f, "领袖决策 — 攻击+7 15% 暴击。代价 HP-3"),
            O("boss1_torso", PartSlot.Torso, "实验袍",   "袍",  0, 38, 3, PassiveEffect.RegenPerTurn,  3f,    "再生袍 — HP+38 防御+3 回 3HP/回合"),
            O("boss1_arm_l", PartSlot.ArmL,  "样本管",   "管",  5,  0, -2, PassiveEffect.PoisonDot,     5f,    "生化毒物 — 攻击+5 5 DOT。代价 防御-2"),
            O("boss1_arm_r", PartSlot.ArmR,  "实验记录", "卷",  4,  0, 0, PassiveEffect.DefReduceEnemy, 4f, "知识 — 攻击+4 敌人 防御-4"),
            O("boss1_legs",  PartSlot.Legs,  "主管靴",   "鞋",  2,  5, 0, PassiveEffect.FirstStrike,   0.30f, "30% 先攻"),
        });
        _db["boss2"] = Organs("boss2", "培育主管", ComboTag.Boss, true, false, new[] {
            O("boss2_head",  PartSlot.Head,  "培育脑",   "链", 4,  0,  2, PassiveEffect.CounterChance,   0.35f, "反击 — 攻击+4 防御+2 35% 反击"),
            O("boss2_torso", PartSlot.Torso, "培育服",   "带", -2, 42, 3, PassiveEffect.RegenPerTurn,    2f,    "繁育 — HP+42 防御+3 回 2HP/回合。代价 攻击-2"),
            O("boss2_arm_l", PartSlot.ArmL,  "掠夺之手", "手", 7, -3, 0, PassiveEffect.LifeSteal,      0.25f, "掠夺 — 攻击+7 25% 吸血。代价 HP-3"),
            O("boss2_arm_r", PartSlot.ArmR,  "育种器",   "芽", 5,  0, -1, PassiveEffect.MultiAttack,    0f,    "额外攻击 — 攻击+5。代价 防御-1"),
        });

        // ===== Tier 3: 中阶 (250-400 HP) =====
        _db["larva"] = Organs("larva", "实验体-Ω", ComboTag.Plant, false, false, new[] {
            O("larva_torso", PartSlot.Torso, "Ω-身体",  "Ω", -2, 32, 3, PassiveEffect.RegenPerTurn,  3f,    "再生 — HP+32 防御+3 回 3HP/回合。代价 攻击-2"),
            O("larva_arm_l", PartSlot.ArmL,  "前肢",   "蝗", 5, -3, 0, PassiveEffect.BleedOnHit,    0.20f, "撕裂 — 攻击+5 20% 流血。代价 HP-3"),
            O("larva_legs",  PartSlot.Legs,  "尾根",   "", 1,  6, 0, PassiveEffect.DodgeRate,     0.10f, "灵巧 — 攻击+1 HP+6 10% 闪避"),
        });
        _db["mantis"] = Organs("mantis", "镰刀螳螂", ComboTag.Chaos, false, false, new[] {
            O("mantis_head", PartSlot.Head, "螳螂脑",  "蝗", 4, -2, 0, PassiveEffect.CritRate,     0.25f, "精准 — 攻击+4 25% 暴击。代价 HP-2"),
            O("mantis_arm_l", PartSlot.ArmL,"镰刀A",   "刃", 8, -3, 0, PassiveEffect.CritRate,     0.15f, "利刃 — 攻击+8 15% 暴击。代价 HP-3"),
            O("mantis_arm_r", PartSlot.ArmR,"镰刀B",   "刃", 8, -3, 0, PassiveEffect.BleedOnHit,   0.30f, "血刃 — 攻击+8 30% 流血。代价 HP-3"),
            O("mantis_legs", PartSlot.Legs, "螳螂腿",  "鞋", 3,  3, -1, PassiveEffect.FirstStrike,  0.25f, "高速 — 攻击+3 HP+3 25% 先攻。代价 防御-1"),
        });
        _db["beetle"] = Organs("beetle", "装甲甲虫", ComboTag.Mech, false, false, new[] {
            O("beetle_head", PartSlot.Head, "甲虫脑",  "甲", 2,  3, 2, PassiveEffect.None,         0f,    "简单稳定 — 攻击+2 HP+3 防御+2"),
            O("beetle_torso", PartSlot.Torso,"甲身",   "壳", -5, 45, 5, PassiveEffect.None,         0f,    "厚甲 — HP+45 防御+5。代价 攻击-5（太重了）"),
            O("beetle_arm_l", PartSlot.ArmL,"前角",   "角", 7, -3, 0, PassiveEffect.IgnoreDef,    0.20f, "破甲 — 攻击+7 20% 无视 DEF。代价 HP-3"),
            O("beetle_arm_r", PartSlot.ArmR,"鞘翅",   "★", 5,  0, -2, PassiveEffect.None,         0f,    "厚重击 — 攻击+5。代价 防御-2（反震）"),
            O("beetle_legs", PartSlot.Legs, "甲虫腿",  "腿", 2,  8, 1, PassiveEffect.None,         0f,    "稳固 — 攻击+2 HP+8 防御+1"),
        });
        _db["worm"] = Organs("worm", "寄生蠕虫", ComboTag.Bug, false, false, new[] {
            O("worm_torso", PartSlot.Torso, "蠕虫身",  "蠕", 0, 28, 1, PassiveEffect.RegenPerTurn, 1f, "再生 — HP+28 防御+1 回 1HP/回合"),
            O("worm_head",  PartSlot.Head,  "钩嘴",    "眼", 6, -4, 0, PassiveEffect.LifeSteal,    0.30f, "寄生强 — 攻击+6 30% 吸血。代价 HP-4"),
            O("worm_arm_r", PartSlot.ArmR,  "尾部",    "触", 4,  0, -2, PassiveEffect.PoisonDot,    3f,    "中毒 — 攻击+4 3 DOT。代价 防御-2"),
        });
        _db["moth"] = Organs("moth", "毒粉飞蛾", ComboTag.Bug, false, false, new[] {
            O("moth_head",  PartSlot.Head,  "蛾脑",    "蝶", 4, -3, 0, PassiveEffect.PoisonDot,    4f,    "毒粉 — 攻击+4 4 DOT。代价 HP-3"),
            O("moth_arm_l", PartSlot.ArmL,  "翅鳞",    "★", 2,  0, -1, PassiveEffect.FearChance,   0.20f, "恐惧 — 攻击+2 20% 敌人跳过回合。代价 防御-1"),
            O("moth_legs",  PartSlot.Legs,  "蛾腿",    "翼", 1,  3, 0, PassiveEffect.DodgeRate,    0.20f, "飞行 — 攻击+1 HP+3 20% 闪避"),
        });
        _db["scorpion"] = Organs("scorpion", "守卫者", ComboTag.Mech, false, false, new[] {
            O("scorpion_head", PartSlot.Head, "蝎脑",    "蝎", 4,  0, -1, PassiveEffect.CritRate,     0.12f, "致命一击 — 攻击+4 12% 暴击。代价 防御-1"),
            O("scorpion_torso", PartSlot.Torso,"蝎甲",   "壳", -3, 40, 6, PassiveEffect.None,         0f,    "重装甲 — HP+40 防御+6。代价 攻击-3"),
            O("scorpion_arm_r", PartSlot.ArmR, "毒尾",    "刺", 7, -3, 0, PassiveEffect.PoisonDot,    6f,    "致命毒 — 攻击+7 6 DOT。代价 HP-3"),
            O("scorpion_legs", PartSlot.Legs, "蝎腿",    "腿", 2,  6, 1, PassiveEffect.None,         0f,    "稳定 — 攻击+2 HP+6 防御+1"),
        });
        _db["hydra"] = Organs("hydra", "多头蛇怪", ComboTag.Chaos, false, false, new[] {
            O("hydra_head",  PartSlot.Head,  "主蛇头",  "蛇", 5, -2, 0, PassiveEffect.MultiAttack,  0f,    "多头 — 攻击+5 额外1次。代价 HP-2"),
            O("hydra_torso", PartSlot.Torso, "蛇身",    "触", -2, 32, 1, PassiveEffect.RegenPerTurn, 2f,    "再生 — HP+32 防御+1 回 2HP/回合。代价 攻击-2"),
            O("hydra_arm_l", PartSlot.ArmL,  "蛇头A",   "蛇", 4, -1, 0, PassiveEffect.CritRate,     0.15f, "撕裂 — 攻击+4 15% 暴击。代价 HP-1"),
            O("hydra_arm_r", PartSlot.ArmR,  "蛇头B",   "蛇", 4, -1, 0, PassiveEffect.BleedOnHit,   0.25f, "流血 — 攻击+4 25% 流血。代价 HP-1"),
        });
        _db["queen"] = Organs("queen", "虫后", ComboTag.Bug, false, false, new[] {
            O("queen_head",  PartSlot.Head,  "虫后脑",  "冠", 4, -2, 0, PassiveEffect.PoisonDot,    5f,    "毒后 — 攻击+4 5 DOT。代价 HP-2"),
            O("queen_torso", PartSlot.Torso, "虫后腹",  "蜂", -3, 38, 2, PassiveEffect.RegenPerTurn, 3f,    "繁殖力 — HP+38 防御+2 回 3HP/回合。代价 攻击-3"),
            O("queen_arm_r", PartSlot.ArmR,  "产卵器",  "盒", 5, -2, 0, PassiveEffect.MultiAttack,  0f,    "额外攻击 — 攻击+5。代价 HP-2"),
        });

        // ===== Tier 4: 虚空层 (550-800 HP) =====
        _db["shade"] = Organs("shade", "暗影", ComboTag.Void, false, false, new[] {
            O("shade_head",  PartSlot.Head,  "暗影核",  "影", 7, -3, 0, PassiveEffect.FearChance,   0.25f, "恐惧 — 攻击+7 25% 敌人跳过回合。代价 HP-3"),
            O("shade_arm_l", PartSlot.ArmL,  "暗影爪",  "暗", 7,  0, -3, PassiveEffect.PhaseDodge,   0.30f, "相位 — 攻击+7 30% 完全躲避。代价 防御-3"),
            O("shade_legs",  PartSlot.Legs,  "暗影尾",  "雾", 3,  3, -2, PassiveEffect.PhaseDodge,   0.15f, "闪避 — 攻击+3 HP+3 15% 相位躲避。代价 防御-2"),
        });
        _db["lurker"] = Organs("lurker", "虚空潜伏者", ComboTag.Void, false, false, new[] {
            O("lurker_head", PartSlot.Head,  "潜伏脑",  "眼", 8, -4, 0, PassiveEffect.FirstStrike,  0.35f, "伏击 — 攻击+8 35% 先攻。代价 HP-4"),
            O("lurker_torso", PartSlot.Torso,"虚空皮",  "暗", 0, 30, 0, PassiveEffect.PhaseDodge,   0.20f, "虚无 — HP+30 20% 相位躲避"),
            O("lurker_arm_r", PartSlot.ArmR, "潜伏手",  "魂", 6,  0, -2, PassiveEffect.IgnoreDef,    0.25f, "无视 DEF — 攻击+6 25%。代价 防御-2"),
        });
        _db["wraith"] = Organs("wraith", "怨灵", ComboTag.Void, false, false, new[] {
            O("wraith_head", PartSlot.Head,  "怨念",    "魂", 7, -4, 0, PassiveEffect.FearChance,   0.30f, "恐惧 — 攻击+7 30% 敌人跳过回合。代价 HP-4"),
            O("wraith_arm_l", PartSlot.ArmL, "吸取手",  "旋", 6, -2, -1, PassiveEffect.LifeSteal,    0.40f, "吸取 — 攻击+6 40% 吸血。代价 HP-2 防御-1"),
            O("wraith_legs", PartSlot.Legs,  "幽灵尾",  "雾", 3,  4, -2, PassiveEffect.PhaseDodge,   0.25f, "闪避 — 攻击+3 HP+4 25% 相位躲避。代价 防御-2"),
        });
        _db["voidbeast"] = Organs("voidbeast", "虚空兽", ComboTag.Void, false, false, new[] {
            O("voidbeast_head", PartSlot.Head, "虚空脑", "异", 9, -4, 0, PassiveEffect.PhaseDodge,   0.20f, "相位 — 攻击+9 20% 相位躲避。代价 HP-4"),
            O("voidbeast_torso", PartSlot.Torso,"虚空体","暗", -3, 48, 4, PassiveEffect.None,         0f,    "虚无材质 — HP+48 防御+4。代价 攻击-3"),
            O("voidbeast_arm_l", PartSlot.ArmL,"虚空爪","械", 8, -3, 0, PassiveEffect.BleedOnHit,   0.30f, "流血 — 攻击+8 30% 流血。代价 HP-3"),
            O("voidbeast_legs", PartSlot.Legs, "虚空腿",  "魂", 3,  5, 0, PassiveEffect.FirstStrike,  0.30f, "先攻 — 攻击+3 HP+5 30% 先攻"),
        });
        _db["nightmare"] = Organs("nightmare", "梦魇", ComboTag.Void, false, false, new[] {
            O("nightmare_head", PartSlot.Head, "梦魇核", "魔", 8, -4, 0, PassiveEffect.FearChance,   0.35f, "恐惧 — 攻击+8 35% 敌人跳过回合。代价 HP-4"),
            O("nightmare_arm_l", PartSlot.ArmL,"梦魇手",  "掌", 7, -3, -1, PassiveEffect.LifeSteal,    0.35f, "吸取 — 攻击+7 35% 吸血。代价 HP-3 防御-1"),
            O("nightmare_torso", PartSlot.Torso,"梦魇体", "夜", 0, 38, 2, PassiveEffect.None,         0f,    "噩梦凝结 — HP+38 防御+2"),
        });

        // ===== Tier 4 Elite =====
        _db["watcher"] = Organs("watcher", "深渊守望者", ComboTag.Void, false, true, new[] {
            O("watcher_head", PartSlot.Head,  "深渊之眼","眼", 9, -4, 0, PassiveEffect.DefReduceEnemy, 5f, "深渊凝视 — 攻击+9 敌人 防御-5。代价 HP-4"),
            O("watcher_torso", PartSlot.Torso,"守望甲","壳", -3, 55, 6, PassiveEffect.CounterChance, 0.40f, "反击 — HP+55 防御+6 40% 反击。代价 攻击-3"),
            O("watcher_arm_r", PartSlot.ArmR, "守望杖",  "杖", 8, -3, 0, PassiveEffect.MultiAttack, 0f,    "多重攻击 — 攻击+8 额外1次。代价 HP-3"),
        });
        _db["titan"] = Organs("titan", "腐化泰坦", ComboTag.Mech, false, true, new[] {
            O("titan_head", PartSlot.Head,    "泰坦脑",  "脑", 8, -3, 0, PassiveEffect.CritRate,     0.18f, "精准 — 攻击+8 18% 暴击。代价 HP-3"),
            O("titan_torso", PartSlot.Torso,  "泰坦甲",  "壳", -5, 75, 8, PassiveEffect.RegenPerTurn, 3f,    "重装甲 — HP+75 防御+8 回 3HP/回合。代价 攻击-5（太重）"),
            O("titan_arm_l", PartSlot.ArmL,   "泰坦拳A", "拳", 9, -4, 0, PassiveEffect.IgnoreDef,    0.25f, "破甲 — 攻击+9 25% 无视 DEF。代价 HP-4"),
            O("titan_arm_r", PartSlot.ArmR,   "泰坦拳B", "拳", 9, -4, 0, PassiveEffect.None,         0f,    "纯粹的力量 — 攻击+9。代价 HP-4"),
        });
        _db["colossus"] = Organs("colossus", "虚空巨像", ComboTag.Void, false, true, new[] {
            O("colossus_head", PartSlot.Head,  "巨像核",  "星", 10, -5, 0, PassiveEffect.PhaseDodge,   0.25f, "相位 — 攻击+10 25% 相位躲避。代价 HP-5"),
            O("colossus_torso", PartSlot.Torso,"巨像甲", "壳", -6, 90, 10, PassiveEffect.None,        0f,    "巨型装甲 — HP+90 防御+10。代价 攻击-6"),
            O("colossus_arm_r", PartSlot.ArmR, "反击手",  "机", 8, -3, 0, PassiveEffect.CounterChance, 0.45f, "反击 — 攻击+8 45% 概率反击。代价 HP-3"),
        });

        // ===== Tier 5: Boss3/4/5 =====
        _db["boss3"] = Organs("boss3", "污染核心", ComboTag.Boss, true, false, new[] {
            O("boss3_head",  PartSlot.Head,  "核心意识", "核", 12, -5, 0, PassiveEffect.PollutionDamage, 0f, "污染爆发 — 攻击+12 60%+污染时额外伤害。代价 HP-5"),
            O("boss3_torso", PartSlot.Torso, "核心躯体", "紫", -3, 55, 5, PassiveEffect.RegenPerTurn, 4f,    "核心 — HP+55 防御+5 回 4HP/回合。代价 攻击-3"),
            O("boss3_arm_l", PartSlot.ArmL,  "污染触手A","触", 7, -3, 0, PassiveEffect.MultiAttack, 0f,    "多重攻击 — 攻击+7。代价 HP-3"),
            O("boss3_arm_r", PartSlot.ArmR,  "污染触手B","触", 7, -3, 0, PassiveEffect.PoisonDot,    8f,    "致命毒 — 攻击+7 8 DOT。代价 HP-3"),
            O("boss3_legs",  PartSlot.Legs,  "核心基座", "球", 3,  8, 3, PassiveEffect.PhaseDodge,   0.15f, "稳固 — 攻击+3 HP+8 防御+3 15% 相位躲避"),
        });
        _db["boss4"] = Organs("boss4", "深渊领主", ComboTag.Boss, true, false, new[] {
            O("boss4_head",  PartSlot.Head,  "领主核心",  "冠", 12, -5, 0, PassiveEffect.PhaseDodge,   0.35f, "相位 — 攻击+12 35% 相位躲避。代价 HP-5"),
            O("boss4_torso", PartSlot.Torso, "领主甲",    "袍", -4, 85, 7, PassiveEffect.RegenPerTurn, 5f,    "领主 — HP+85 防御+7 回 5HP/回合。代价 攻击-4"),
            O("boss4_arm_l", PartSlot.ArmL,  "领主爪A",   "械", 11, -4, 0, PassiveEffect.MultiAttack,  0f,    "多重攻击 — 攻击+11。代价 HP-4"),
            O("boss4_arm_r", PartSlot.ArmR,  "领主爪B",   "械", 11, -4, 0, PassiveEffect.FearChance,   0.40f, "恐惧 — 攻击+11 40% 敌人跳过回合。代价 HP-4"),
        });
        _db["boss5"] = Organs("boss5", "真实形态", ComboTag.Boss, true, false, new[] {
            O("boss5_head",  PartSlot.Head,  "终极意识",  "宇", 16, -5, 0, PassiveEffect.MultiAttack,    0f,    "多重攻击 — 攻击+16 额外1次 (BOSS)。代价 HP-5"),
            O("boss5_torso", PartSlot.Torso, "原初躯体",  "星", -5, 140, 10, PassiveEffect.RegenPerTurn,  6f,    "原初 — HP+140 防御+10 回 6HP/回合。代价 攻击-5"),
            O("boss5_arm_l", PartSlot.ArmL,  "原初触手A", "触", 13, -4, 0, PassiveEffect.PhaseDodge,    0.30f, "相位 — 攻击+13 30% 相位躲避。代价 HP-4"),
            O("boss5_arm_r", PartSlot.ArmR,  "原初触手B", "触", 13, -4, 0, PassiveEffect.CritRate,      0.25f, "暴击 — 攻击+13 25% 暴击。代价 HP-4"),
            O("boss5_legs",  PartSlot.Legs,  "维度裂隙",  "旋",  5,  8, 3, PassiveEffect.FirstStrike,   0.40f, "先攻 — 攻击+5 HP+8 防御+3 40% 先攻"),
        });

        // ===== 剩余普通怪 =====
        _db["chaos"] = Organs("chaos", "混沌之子", ComboTag.Chaos, false, false, new[] {
            O("chaos_head",  PartSlot.Head,  "混沌核",  "旋", 9, -4, 0, PassiveEffect.MultiAttack, 0f,    "多重攻击 — 攻击+9。代价 HP-4"),
            O("chaos_torso", PartSlot.Torso, "混沌体",  "彩", -2, 42, 3, PassiveEffect.RegenPerTurn, 2f, "再生 — HP+42 防御+3 回 2HP/回合。代价 攻击-2"),
            O("chaos_arm_r", PartSlot.ArmR,  "混沌爪",  "械", 7, -3, 0, PassiveEffect.BleedOnHit,  0.25f, "流血 — 攻击+7 25% 流血。代价 HP-3"),
        });
        _db["deathknight"] = Organs("deathknight", "死亡骑士", ComboTag.Void, false, false, new[] {
            O("deathknight_head", PartSlot.Head, "头盔", "攻", 8, -3, 2, PassiveEffect.CounterChance, 0.30f, "反击 — 攻击+8 防御+2 30% 反击。代价 HP-3"),
            O("deathknight_torso", PartSlot.Torso,"重甲", "壳", -4, 65, 7, PassiveEffect.None,        0f,    "重甲 — HP+65 防御+7。代价 攻击-4（厚重）"),
            O("deathknight_arm_l", PartSlot.ArmL, "大剑","攻", 10, -4, 0, PassiveEffect.LifeSteal,   0.25f, "吸血剑 — 攻击+10 25% 吸血。代价 HP-4"),
        });
        _db["horror"] = Organs("horror", "远古恐惧", ComboTag.Void, false, false, new[] {
            O("horror_head", PartSlot.Head, "恐惧眼",  "眼", 9, -4, 0, PassiveEffect.FearChance,  0.40f, "恐惧 — 攻击+9 40% 敌人跳过回合。代价 HP-4"),
            O("horror_torso", PartSlot.Torso,"恐惧体", "", 0, 52, 3, PassiveEffect.RegenPerTurn, 1f, "再生 — HP+52 防御+3 回 1HP/回合"),
            O("horror_arm_r", PartSlot.ArmR,"吸取触","触", 8, -3, -1, PassiveEffect.LifeSteal,   0.35f, "吸取 — 攻击+8 35% 吸血。代价 HP-3 防御-1"),
        });
        _db["plague"] = Organs("plague", "瘟疫使者", ComboTag.Bug, false, false, new[] {
            O("plague_head", PartSlot.Head, "瘟疫核",  "毒", 8, -4, 0, PassiveEffect.PoisonDot,   10f,   "瘟疫 — 攻击+8 10 DOT。代价 HP-4"),
            O("plague_torso", PartSlot.Torso,"瘟疫袍", "胶", 0, 48, 3, PassiveEffect.PollutionDrain, 0.3f, "瘟疫袍 — HP+48 防御+3 30% 减污染"),
            O("plague_arm_l", PartSlot.ArmL,"炸孢",   "爆", 7, -3, 0, PassiveEffect.BleedOnHit,  0.30f, "爆炸 — 攻击+7 30% 流血。代价 HP-3"),
        });
        _db["origin"] = Organs("origin", "原初寄生体", ComboTag.Plant, false, false, new[] {
            O("origin_head",  PartSlot.Head,  "原初意识", "芽", 10, -5, 0, PassiveEffect.MultiAttack, 0f,    "多重攻击 — 攻击+10。代价 HP-5"),
            O("origin_torso", PartSlot.Torso, "原初躯",   "胶", -3, 65, 5, PassiveEffect.RegenPerTurn, 5f, "再生 — HP+65 防御+5 回 5HP/回合。代价 攻击-3"),
            O("origin_arm_l", PartSlot.ArmL,  "原初触手A", "触", 8, -3, 0, PassiveEffect.PoisonDot,   6f, "中毒 — 攻击+8 6 DOT。代价 HP-3"),
            O("origin_arm_r", PartSlot.ArmR,  "原初触手B", "触", 8, -3, 0, PassiveEffect.SilkWebStun, 0.35f, "眩晕 — 攻击+8 35% 眩晕。代价 HP-3"),
        });
        _db["voiddragon"] = Organs("voiddragon", "虚空幼龙", ComboTag.Void, false, false, new[] {
            O("voiddragon_head", PartSlot.Head,  "龙首", "龙", 11, -5, 0, PassiveEffect.MultiAttack, 0f, "多重攻击 — 攻击+11。代价 HP-5"),
            O("voiddragon_torso", PartSlot.Torso,"龙躯", "龙", -3, 75, 6, PassiveEffect.None,        0f, "龙鳞 — HP+75 防御+6。代价 攻击-3"),
            O("voiddragon_arm_l", PartSlot.ArmL, "龙爪A","翼", 9, -4, 0, PassiveEffect.CritRate,    0.20f, "暴击 — 攻击+9 20% 暴击。代价 HP-4"),
            O("voiddragon_legs", PartSlot.Legs,  "龙翼", "翼", 4,  5, 0, PassiveEffect.PhaseDodge,  0.20f, "相位 — 攻击+4 HP+5 20% 相位躲避"),
        });
        _db["zero_container"] = Organs("zero_container", "零号容器", ComboTag.Boss, true, false, new[] {
            O("zero_head",  PartSlot.Head,  "零号意识", "核", 6, -3, 0, PassiveEffect.PollutionDamage, 0f, "污染爆发 — 攻击+6。代价 HP-3"),
            O("zero_torso", PartSlot.Torso, "容器体",   "盒", -2, 75, 4, PassiveEffect.RegenPerTurn, 4f,    "再生 — HP+75 防御+4 回 4HP/回合。代价 攻击-2"),
            O("zero_arm_r", PartSlot.ArmR,  "实验管",   "管", 5, -2, 0, PassiveEffect.PoisonDot,    5f,    "生化 — 攻击+5 5 DOT。代价 HP-2"),
        });

        // human 没有器官 (不能从自身获取)
        _initialized = true;
    }

    // ===== 工厂方法 =====
    static OrganDefinition O(string id, PartSlot slot, string name, string icon,
                            int atk, int hp, int def, PassiveEffect passive, float passiveVal, string lore)
    {
        return new OrganDefinition
        {
            id = id, displayName = name, iconChar = icon, slot = slot,
            atkBonus = atk, hpBonus = hp, defBonus = def, passiveType = passive, passiveValue = passiveVal,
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

    public static List<OrganDefinition> GetByMonster(string monsterId)
    {
        EnsureInitialized();
        return _db.TryGetValue(monsterId, out var list) ? new List<OrganDefinition>(list) : new List<OrganDefinition>();
    }

    public static List<OrganDefinition> GetAll()
    {
        EnsureInitialized();
        var all = new List<OrganDefinition>();
        foreach (var kv in _db) all.AddRange(kv.Value);
        return all;
    }

    public static List<OrganDefinition> GetBySlot(PartSlot slot)
    {
        EnsureInitialized();
        var result = new List<OrganDefinition>();
        foreach (var kv in _db)
            foreach (var o in kv.Value)
                if (o.slot == slot) result.Add(o);
        return result;
    }

    public static List<OrganDefinition> GetByTag(ComboTag tag)
    {
        EnsureInitialized();
        var result = new List<OrganDefinition>();
        foreach (var kv in _db)
            foreach (var o in kv.Value)
                if (o.comboTag == tag) result.Add(o);
        return result;
    }

    public static OrganDefinition GetById(string id)
    {
        EnsureInitialized();
        foreach (var kv in _db)
            foreach (var o in kv.Value)
                if (o.id == id) return o;
        return null;
    }

    public static int MonsterCount { get { EnsureInitialized(); return _db.Count; } }
}
