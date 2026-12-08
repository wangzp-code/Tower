using System;
using System.Collections.Generic;

namespace BioAssembly
{
    /// <summary>身体 5 个部位槽。序列化友好（int 映射）。</summary>
    public enum PartSlot
    {
        /// <summary>头 — 决定主动技能 + 暴击/先攻/恐惧</summary>
        Head = 0,
        /// <summary>躯干 — 核心 HP/自愈/防御</summary>
        Torso = 1,
        /// <summary>左臂 — 攻击分支 A（流血/毒/多攻）</summary>
        ArmL = 2,
        /// <summary>右臂 — 攻击分支 B（流血/毒/多攻）</summary>
        ArmR = 3,
        /// <summary>腿 — 速度/闪避/相位</summary>
        Legs = 4
    }

    /// <summary>器官的生物分类标签 —— Combo 匹配依据。映射自 MonsterBase.json 的 trait 关键词。</summary>
    public enum ComboTag
    {
        /// <summary>无标签 (human 默认, 不参与任何 Combo)</summary>
        None,
        /// <summary>动物: 迅捷/狂暴/吸血/忠诚</summary>
        Animal,
        /// <summary>植物: 再生/光合</summary>
        Plant,
        /// <summary>虫类: 毒素/蛛网/寄生强/召唤</summary>
        Bug,
        /// <summary>机械: 电击/护甲</summary>
        Mech,
        /// <summary>虚空: 相位/不死/恐惧/吸取</summary>
        Void,
        /// <summary>混沌: 暴击/撕裂/多重攻/爆炸</summary>
        Chaos,
        /// <summary>Boss 专属 (只在 Boss 战获得, 奇点凝视 Combo 条件)</summary>
        Boss
    }

    /// <summary>器官被动效果类型。共 20 种，分布在攻击/防御/回合结算/污染四个阶段。</summary>
    public enum PassiveEffect
    {
        /// <summary>无被动</summary>
        None,
        /// <summary>每回合固定 HP 恢复（flat，非比例）</summary>
        RegenPerTurn,
        /// <summary>攻击命中有概率触发流血 DOT</summary>
        BleedOnHit,
        /// <summary>流血 DOT 每回合伤害数值</summary>
        BleedDot,
        /// <summary>第一回合先攻概率</summary>
        FirstStrike,
        /// <summary>暴击率加成（已推 PlayerData 属性层）</summary>
        CritRate,
        /// <summary>闪避率（被攻击时判定）</summary>
        DodgeRate,
        /// <summary>攻击时降低敌人 DEF 固定值（flat）</summary>
        DefReduceEnemy,
        /// <summary>攻击附带 AOE 伤害</summary>
        AoeAttack,
        /// <summary>攻击时按比例无视敌人 DEF</summary>
        IgnoreDef,
        /// <summary>暴击/共鸣后额外一次攻击</summary>
        MultiAttack,
        /// <summary>攻击中毒 DOT 每回合伤害</summary>
        PoisonDot,
        /// <summary>蛛网眩晕 — 敌人跳过 1 回合的概率</summary>
        SilkWebStun,
        /// <summary>相位闪避 — 完全躲避所有伤害的概率</summary>
        PhaseDodge,
        /// <summary>吸血 — 攻击命中回复比例伤害（已推 PlayerData 属性层）</summary>
        LifeSteal,
        /// <summary>恐惧 — 敌人跳过 1 回合的概率</summary>
        FearChance,
        /// <summary>被攻击时反击的概率</summary>
        CounterChance,
        /// <summary>Overload 技能 CD 减免比例</summary>
        OverloadCdReduction,
        /// <summary>被攻击时减少自身污染值的概率</summary>
        PollutionDrain,
        /// <summary>污染爆发开关 — 污染≥60% 时额外伤害</summary>
        PollutionDamage
    }

    /// <summary>
    /// 器官定义 —— 某个怪身上某个部位的可获取器官。
    /// 全部硬编码在 OrganDatabase（41 怪 → 147 器官），基于 MonsterBase.json 真实 traits。
    /// </summary>
    [Serializable]
    public class OrganDefinition
    {
        /// <summary>唯一 ID: "{monsterId}_{slot}", 如 "dog_head"</summary>
        public string id;
        /// <summary>来源怪物 ID, 如 "dog"</summary>
        public string sourceMonsterId;
        /// <summary>来源怪物显示名, 如 "看门犬"</summary>
        public string sourceMonsterName;
        /// <summary>属于哪个身体部位槽</summary>
        public PartSlot slot;
        /// <summary>UI 显示名, 如 "犬首"</summary>
        public string displayName;
        /// <summary>emoji 或汉字图标, 如 ""</summary>
        public string iconChar;
        /// <summary>生物标签 —— Combo 匹配依据</summary>
        public ComboTag comboTag;
        /// <summary>是否 Boss 专属器官（奇点凝视 Combo 条件）</summary>
        public bool isBossOrgan;
        /// <summary>是否精英专属器官</summary>
        public bool isEliteOrgan;

        /// <summary>基础 ATK 加成（整数）</summary>
        public int atkBonus;
        /// <summary>基础 HP 加成（整数）</summary>
        public int hpBonus;
        /// <summary>基础 DEF 加成（整数）</summary>
        public int defBonus;
        /// <summary>基础暴击加成（整数百分点）</summary>
        public int critBonus;

        /// <summary>被动效果类型</summary>
        public PassiveEffect passiveType;
        /// <summary>被动效果数值。概率型用 0-1 比例（0.2 = 20%），flat 数值型用整数值（1.0 = 1 HP/回合）</summary>
        public float passiveValue;

        /// <summary>UI 描述文案（器官 lore）</summary>
        public string lore;
    }

    /// <summary>
    /// 当前身体槽上已安装的器官实例。
    /// 引用 OrganDefinition + 运行时失控状态（回合内）与叠层（累积）。
    /// </summary>
    [Serializable]
    public class InstalledOrgan
    {
        /// <summary>器官定义引用（不可为 null，除非槽空）</summary>
        public OrganDefinition def;
        /// <summary>本回合失控标记 —— 回合结束后重置为 false（chaosStacks 保留累积）</summary>
        public bool isChaos = false;
        /// <summary>失控叠层 —— 累积值，越高越危险但被动越强</summary>
        public int chaosStacks = 0;
        /// <summary>安装时的污染值 —— 用于判断何时开始失控</summary>
        public float installedAtPollution;
    }

    /// <summary>
    /// Combo 规则定义。
    /// 使用 struct 的原因：避免 nullable 访问，默认值安全（rule.id 访问不会 NRE）。
    /// </summary>
    public struct ComboRule
    {
        /// <summary>唯一 ID, 如 "beast_set"</summary>
        public string id;
        /// <summary>显示名, 如 "兽性套装"</summary>
        public string displayName;
        /// <summary>emoji 图标, 如 "爪"</summary>
        public string emoji;
        /// <summary>Combo 描述（UI Tooltip 用）</summary>
        public string description;
        /// <summary>需要的 ComboTag 数组 —— 数组中任一 tag 出现即算命中</summary>
        public ComboTag[] requiredTags;
        /// <summary>至少需要多少个器官命中 requiredTags</summary>
        public int minTagCount;
        /// <summary>头部位硬性 ComboTag 要求（null=不限）</summary>
        public ComboTag? headRequiredTag;
        /// <summary>腿部位硬性 ComboTag 要求（null=不限）</summary>
        public ComboTag? legRequiredTag;
        /// <summary>ATK 加成（可为负）</summary>
        public int atkBonus;
        /// <summary>HP 加成（可为负，如腐败共生 HP-5 代价型 Combo）</summary>
        public int hpBonus;
        /// <summary>暴击率加成（float，0.2 = 20%）</summary>
        public float critBonus;
        /// <summary>闪避率加成（float，0.25 = 25%）</summary>
        public float dodgeBonus;
        /// <summary>吸血比例加成（float，0.15 = 造成伤害的 15% 转化为回血）</summary>
        public float lifestealBonus;
        /// <summary>触发时是否还触发额外 combo 连锁（异种融合、奇点凝视）</summary>
        public bool triggersExtraCombo;
        /// <summary>强度分档 (0=无/条件套, 1=小件 2件, 2=中件 3件, 3=大件 4件/终极) — 怪物数值补偿的权重</summary>
        public int powerTier;
    }

    /// <summary>
    /// Combo 检测结果。由 BioAssemblySystem.DetectAllCombos() 返回。
    /// 同样使用 struct，不可为 null — 未命中时返回空值 struct（ruleId=""）。
    /// 检测成功判断: !string.IsNullOrEmpty(result.ruleId)
    /// </summary>
    public struct ComboResult
    {
        /// <summary>命中的 ComboRule.id</summary>
        public string ruleId;
        /// <summary>规则显示名</summary>
        public string displayName;
        /// <summary>规则 emoji</summary>
        public string emoji;
        /// <summary>规则描述</summary>
        public string description;
        /// <summary>本回合是否应用了 ATK 加成（调试/UI 用）</summary>
        public bool atkBonusApplied;
        /// <summary>本回合是否应用了 HP 加成</summary>
        public bool hpBonusApplied;
        /// <summary>本回合是否应用了暴击加成</summary>
        public bool critBonusApplied;
        /// <summary>本回合是否应用了闪避加成</summary>
        public bool dodgeBonusApplied;
        /// <summary>是否触发了额外 combo 连锁</summary>
        public bool triggeredExtraCombo;
    }
}
