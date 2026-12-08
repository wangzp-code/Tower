using UnityEngine;
using System;
using System.Collections.Generic;

public static class EvolutionData
{
    [Serializable]
    public class EvolutionNode
    {
        public int level;
        public string name;
        public int epCost;
        public string description;
        public Action<GameManager.PlayerData> apply;
    }

    public static readonly Dictionary<string, List<EvolutionNode>> Trees = new Dictionary<string, List<EvolutionNode>>
    {
        ["titan"] = new List<EvolutionNode>
        {
            new EvolutionNode { level = 1, name = "铁壁", epCost = 200, description = "防御+3",
                apply = p => { p.defense += 3; p.baseDefense += 3; } },
            new EvolutionNode { level = 2, name = "巨力", epCost = 500, description = "攻击+5, 生命上限+60",
                apply = p => { p.attack += 5; p.baseAttack += 5; p.maxHp += 60; p.baseMaxHp += 60; p.hp += 60; } },
            new EvolutionNode { level = 3, name = "再生", epCost = 1000, description = "每回合回复10%HP",
                apply = p => p.regenPerTurn += 0.1f },
            new EvolutionNode { level = 4, name = "不屈", epCost = 1800, description = "生命上限+100, 防御+5, 受伤-8%",
                apply = p => { p.maxHp += 100; p.baseMaxHp += 100; p.hp += 100; p.defense += 5; p.baseDefense += 5; } },
            new EvolutionNode { level = 5, name = "泰坦之躯", epCost = 3200, description = "生命上限+150, 攻击+10, 防御+8",
                apply = p => { p.maxHp += 150; p.baseMaxHp += 150; p.hp += 150; p.attack += 10; p.baseAttack += 10; p.defense += 8; p.baseDefense += 8; } }
        },
        ["ghost"] = new List<EvolutionNode>
        {
            new EvolutionNode { level = 1, name = "虚化", epCost = 200, description = "攻击+3, 附身+5%",
                apply = p => { p.attack += 3; p.baseAttack += 3; p.possessionBonus += 0.05f; } },
            new EvolutionNode { level = 2, name = "吸取", epCost = 500, description = "攻击吸血15%",
                apply = p => p.lifesteal += 0.15f },
            new EvolutionNode { level = 3, name = "相位", epCost = 1000, description = "附身成功率+12%",
                apply = p => p.possessionBonus += 0.12f },
            new EvolutionNode { level = 4, name = "暗影", epCost = 1800, description = "攻击+10, 受伤-12%",
                apply = p => { p.attack += 10; p.baseAttack += 10; } },
            new EvolutionNode { level = 5, name = "幽灵形态", epCost = 3200, description = "攻击+15, 吸血25%, 附身+15%",
                apply = p => { p.attack += 15; p.baseAttack += 15; p.possessionBonus += 0.15f; p.lifesteal += 0.25f; } }
        },
        ["swarm"] = new List<EvolutionNode>
        {
            new EvolutionNode { level = 1, name = "毒刺", epCost = 200, description = "攻击+3, 额外伤害+8%",
                apply = p => { p.attack += 3; p.baseAttack += 3; } },
            new EvolutionNode { level = 2, name = "群体", epCost = 600, description = "攻击+3, 防御+2",
                apply = p => { p.attack += 3; p.baseAttack += 3; p.defense += 2; p.baseDefense += 2; } },
            new EvolutionNode { level = 3, name = "寄生", epCost = 1200, description = "附身+10%, 污染+5变+3",
                apply = p => p.possessionBonus += 0.10f },
            new EvolutionNode { level = 4, name = "虫群", epCost = 2000, description = "攻击+10, 额外伤害15%",
                apply = p => { p.attack += 10; p.baseAttack += 10; } },
            new EvolutionNode { level = 5, name = "虫群意志", epCost = 3500, description = "攻击+12, 额外伤害20%, 击败+5EP",
                apply = p => { p.attack += 12; p.baseAttack += 12; } }
        },
        ["blood"] = new List<EvolutionNode>
        {
            new EvolutionNode { level = 1, name = "鲜血渴望", epCost = 200, description = "攻击吸血10%",
                apply = p => p.lifesteal += 0.1f },
            new EvolutionNode { level = 2, name = "血祭", epCost = 500, description = "攻击+5",
                apply = p => { p.attack += 5; p.baseAttack += 5; } },
            new EvolutionNode { level = 3, name = "血池", epCost = 1000, description = "每回合回复8%HP",
                apply = p => p.regenPerTurn += 0.08f },
            new EvolutionNode { level = 4, name = "血脉觉醒", epCost = 1800, description = "攻击+8, 吸血+15%",
                apply = p => { p.attack += 8; p.baseAttack += 8; p.lifesteal += 0.15f; } },
            new EvolutionNode { level = 5, name = "不死血王", epCost = 3200, description = "攻击+12, 吸血+20%",
                apply = p => { p.attack += 12; p.baseAttack += 12; p.lifesteal += 0.2f; } }
        },
        ["mech"] = new List<EvolutionNode>
        {
            new EvolutionNode { level = 1, name = "纳米护盾", epCost = 200, description = "防御+2",
                apply = p => { p.defense += 2; p.baseDefense += 2; } },
            new EvolutionNode { level = 2, name = "过载充能", epCost = 500, description = "攻击+4",
                apply = p => { p.attack += 4; p.baseAttack += 4; } },
            new EvolutionNode { level = 3, name = "污染转化器", epCost = 1000, description = "污染-10, 防御+3",
                apply = p => { PollutionSystem.Instance?.ReducePollution(10f); p.defense += 3; p.baseDefense += 3; } },
            new EvolutionNode { level = 4, name = "装甲强化", epCost = 1800, description = "防御+6, 生命上限+80",
                apply = p => { p.defense += 6; p.baseDefense += 6; p.maxHp += 80; p.baseMaxHp += 80; p.hp += 80; } },
            new EvolutionNode { level = 5, name = "终极兵器", epCost = 3200, description = "攻击+10, 防御+5",
                apply = p => { p.attack += 10; p.baseAttack += 10; p.defense += 5; p.baseDefense += 5; } }
        }
    };
}

public static class AltarData
{
    [Serializable]
    public class AltarPair
    {
        public int id;
        public string aggressiveName;
        public string aggressiveDesc;
        public Action<GameManager.PlayerData> applyAggressive;
        public string conservativeName;
        public string conservativeDesc;
        public Action<GameManager.PlayerData> applyConservative;
    }

    public static readonly AltarPair[] Pairs = new AltarPair[]
    {
        new AltarPair { id = 1, aggressiveName = "嗜血之力", aggressiveDesc = "攻击+50%",
            applyAggressive = p => { p.attack = Mathf.RoundToInt(p.attack * 1.5f); p.baseAttack = Mathf.RoundToInt(p.baseAttack * 1.5f); },
            conservativeName = "生命之泉", conservativeDesc = "攻击-30%, 回复30HP",
            applyConservative = p => { p.attack = Mathf.RoundToInt(p.attack * 0.7f); p.baseAttack = Mathf.RoundToInt(p.baseAttack * 0.7f); p.hp = Mathf.Min(p.maxHp, p.hp + 30); } },

        new AltarPair { id = 2, aggressiveName = "玻璃大炮", aggressiveDesc = "DEF归零, 暴击伤害+25%",
            applyAggressive = p => { p.defense = 0; p.baseDefense = 0; },
            conservativeName = "铁壁", conservativeDesc = "DEF×2",
            applyConservative = p => { p.defense *= 2; p.baseDefense *= 2; } },

        new AltarPair { id = 3, aggressiveName = "代谢加速", aggressiveDesc = "污染+50%",
            applyAggressive = p => PollutionSystem.Instance?.SetPollutionTo(Mathf.Min(100f, p.pollution * 1.5f)),
            conservativeName = "净化", conservativeDesc = "-20污染",
            applyConservative = p => PollutionSystem.Instance?.ReducePollution(20f) },

        new AltarPair { id = 4, aggressiveName = "贪婪", aggressiveDesc = "EP×2",
            applyAggressive = p => p.evolutionPoints *= 2,
            conservativeName = "节制", conservativeDesc = "EP×0.5, 防御+3",
            applyConservative = p => { p.evolutionPoints = Mathf.RoundToInt(p.evolutionPoints * 0.5f); p.defense += 3; p.baseDefense += 3; } },

        new AltarPair { id = 5, aggressiveName = "狂战士", aggressiveDesc = "攻击+80%",
            applyAggressive = p => { p.attack = Mathf.RoundToInt(p.attack * 1.8f); p.baseAttack = Mathf.RoundToInt(p.baseAttack * 1.8f); },
            conservativeName = "影行者", conservativeDesc = "攻击-40%, +1护盾",
            applyConservative = p => { p.attack = Mathf.RoundToInt(p.attack * 0.6f); p.baseAttack = Mathf.RoundToInt(p.baseAttack * 0.6f); p.collapseResistCharges += 1; } },

        new AltarPair { id = 6, aggressiveName = "寄生共鸣", aggressiveDesc = "附身+40%",
            applyAggressive = p => p.possessionBonus += 0.4f,
            conservativeName = "独立意志", conservativeDesc = "附身-20%, 防御+5",
            applyConservative = p => { p.possessionBonus -= 0.2f; p.defense += 5; p.baseDefense += 5; } },

        new AltarPair { id = 7, aggressiveName = "锋利", aggressiveDesc = "攻击+5",
            applyAggressive = p => { p.attack += 5; p.baseAttack += 5; },
            conservativeName = "坚韧", conservativeDesc = "攻击-20%, 防御+3",
            applyConservative = p => { p.attack = Mathf.RoundToInt(p.attack * 0.8f); p.baseAttack = Mathf.RoundToInt(p.baseAttack * 0.8f); p.defense += 3; p.baseDefense += 3; } },

        new AltarPair { id = 8, aggressiveName = "嗜血", aggressiveDesc = "攻击+3, +5污染",
            applyAggressive = p => { p.attack += 3; p.baseAttack += 3; PollutionSystem.Instance?.GainPollution(5f); },
            conservativeName = "净化之路", conservativeDesc = "-15污染",
            applyConservative = p => PollutionSystem.Instance?.ReducePollution(15f) },

        new AltarPair { id = 9, aggressiveName = "锋芒", aggressiveDesc = "攻击+4",
            applyAggressive = p => { p.attack += 4; p.baseAttack += 4; },
            conservativeName = "沉稳", conservativeDesc = "防御+3",
            applyConservative = p => { p.defense += 3; p.baseDefense += 3; } },

        new AltarPair { id = 10, aggressiveName = "速攻", aggressiveDesc = "DEF÷2",
            applyAggressive = p => { p.defense = Mathf.Max(0, p.defense / 2); p.baseDefense = Mathf.Max(0, p.baseDefense / 2); },
            conservativeName = "铁壁", conservativeDesc = "防御+4",
            applyConservative = p => { p.defense += 4; p.baseDefense += 4; } },

        new AltarPair { id = 11, aggressiveName = "巨人化", aggressiveDesc = "HP×2, ATK×2",
            applyAggressive = p => { p.maxHp *= 2; p.baseMaxHp *= 2; p.hp *= 2; p.attack *= 2; p.baseAttack *= 2; },
            conservativeName = "小型化", conservativeDesc = "HP÷2, ATK÷2",
            applyConservative = p => { p.maxHp = Mathf.Max(1, p.maxHp / 2); p.baseMaxHp = Mathf.Max(1, p.baseMaxHp / 2); p.hp = Mathf.Min(p.hp, p.maxHp); p.attack = Mathf.Max(1, p.attack / 2); p.baseAttack = Mathf.Max(1, p.baseAttack / 2); } },

        new AltarPair { id = 12, aggressiveName = "虹吸", aggressiveDesc = "回复30HP, +5污染",
            applyAggressive = p => { p.hp = Mathf.Min(p.maxHp, p.hp + 30); PollutionSystem.Instance?.GainPollution(5f); },
            conservativeName = "爆发", conservativeDesc = "+30EP",
            applyConservative = p => p.evolutionPoints += 30 },

        new AltarPair { id = 13, aggressiveName = "污染亲和", aggressiveDesc = "+10污染, 攻击+5",
            applyAggressive = p => { PollutionSystem.Instance?.GainPollution(10f); p.attack += 5; p.baseAttack += 5; },
            conservativeName = "净化体质", conservativeDesc = "污染归零, 攻击-25%",
            applyConservative = p => { PollutionSystem.Instance?.SetPollutionTo(0f); p.attack = Mathf.RoundToInt(p.attack * 0.75f); p.baseAttack = Mathf.RoundToInt(p.baseAttack * 0.75f); } },

        new AltarPair { id = 14, aggressiveName = "形态大师", aggressiveDesc = "攻击-15%, 防御+3",
            applyAggressive = p => { p.attack = Mathf.RoundToInt(p.attack * 0.85f); p.baseAttack = Mathf.RoundToInt(p.baseAttack * 0.85f); p.defense += 3; },
            conservativeName = "专注", conservativeDesc = "攻击+25%",
            applyConservative = p => { p.attack = Mathf.RoundToInt(p.attack * 1.25f); p.baseAttack = Mathf.RoundToInt(p.baseAttack * 1.25f); } },

        // ★ 碎片屏蔽期: 原"碎片磁铁 +2碎片"替换为攻击奖励 (碎片系统恢复时换回)
        new AltarPair { id = 15, aggressiveName = "掠夺本能", aggressiveDesc = "+8攻击",
            applyAggressive = p => p.attack += 8,
            conservativeName = "学识", conservativeDesc = "+50EP",
            applyConservative = p => p.evolutionPoints += 50 }
    };
}

public static class PollutionPassiveData
{
    [Serializable]
    public class PollutionPassive
    {
        public float threshold;
        public string name;
        public string description;
    }

    public static readonly PollutionPassive[] Passives = new PollutionPassive[]
    {
        new PollutionPassive { threshold = 50f, name = "感官剥离", description = "无视地形伤害10秒" },
        new PollutionPassive { threshold = 70f, name = "现实扭曲", description = "重置本层敌人位置" },
        new PollutionPassive { threshold = 80f, name = "预知", description = "显示下3层地图轮廓" }
    };

    public static readonly string[] CollapseOptions = new string[]
    {
        "强制附身: 尝试附身最近怪物(60%)",
        "忍耐: 保持形态, 失去70%HP",
        "净化: 花费800EP清除污染",
        "加入: 获得形态, +20污染"
    };
}
