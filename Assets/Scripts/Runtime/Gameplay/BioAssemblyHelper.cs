using System.Collections.Generic;
using UnityEngine;
using BioAssembly;

/// <summary>
/// 器官被动效果辅助 —— 从 BioAssemblySystem 查询器官 passive
/// 集中处理, CompleteGameSystem 只需要调这里
/// </summary>
public static class BioAssemblyHelper
{
    static BioAssemblySystem Bas => BioAssemblySystem.Instance;

    // ===== 查询某 passiveType 相关的所有器官 passiveValue 累加 =====
    static float SumPassive(PassiveEffect pe)
    {
        if (Bas == null) return 0f;
        float sum = 0f;
        foreach (var o in Bas.AllOrgans)
            if (o != null && o.def != null && o.def.passiveType == pe)
                sum += o.def.passiveValue;
        return sum;
    }

    static bool HasPassive(PassiveEffect pe) => SumPassive(pe) > 0f;

    // ============ 攻击阶段 ============

    /// <summary>器官先攻概率 (第一回合先手)</summary>
    /// <returns>float: 先攻概率 (0-1)</returns>
    public static float FirstStrikeChance() => SumPassive(PassiveEffect.FirstStrike);

    /// <summary>器官暴击率加成 (属性层已推, 这里给战斗流程独立查)</summary>
    /// <returns>float: 暴击率加成 (0-1)</returns>
    public static float CritRate() => SumPassive(PassiveEffect.CritRate);

    /// <summary>器官吸血加成</summary>
    /// <returns>float: 吸血比例 (0-1, 如 0.20 = 20%)</returns>
    public static float LifeStealRate() => SumPassive(PassiveEffect.LifeSteal);

    /// <summary>器官暴击后额外攻击次数 (MultiAttack)</summary>
    /// <returns>int: 额外攻击次数</returns>
    public static int ExtraAttackCount() => Mathf.RoundToInt(SumPassive(PassiveEffect.MultiAttack));

    /// <summary>是否有 AOE 攻击器官</summary>
    /// <returns>bool: true 表示至少有一个器官具备 AOE 攻击被动</returns>
    public static bool HasAoe() => HasPassive(PassiveEffect.AoeAttack);

    /// <summary>忽略 DEF 比例 (0.2 = 20%)</summary>
    /// <returns>float: 忽略 DEF 的比例 (0-1)</returns>
    public static float IgnoreDefRatio() => SumPassive(PassiveEffect.IgnoreDef);

    /// <summary>降低敌人 DEF 固定值</summary>
    /// <returns>int: 降低敌人 DEF 的固定值</returns>
    public static int DefReduceFlat() => Mathf.RoundToInt(SumPassive(PassiveEffect.DefReduceEnemy));

    /// <summary>流血触发概率</summary>
    /// <returns>float: 流血触发概率 (0-1)</returns>
    public static float BleedChance() => SumPassive(PassiveEffect.BleedOnHit);

    /// <summary>流血 DOT 每回合伤害</summary>
    /// <returns>int: 每回合流血造成的固定伤害</returns>
    public static int BleedDot() => Mathf.RoundToInt(SumPassive(PassiveEffect.BleedDot));

    /// <summary>中毒 DOT 每回合伤害</summary>
    /// <returns>int: 每回合中毒造成的固定伤害</returns>
    public static int PoisonDotFlat() => Mathf.RoundToInt(SumPassive(PassiveEffect.PoisonDot));

    /// <summary>恐惧敌人概率 (跳过回合)</summary>
    /// <returns>float: 恐惧触发概率 (0-1)</returns>
    public static float FearChance() => SumPassive(PassiveEffect.FearChance);

    /// <summary>蛛网眩晕概率 (跳过回合)</summary>
    /// <returns>float: 眩晕触发概率 (0-1)</returns>
    public static float SilkStunChance() => SumPassive(PassiveEffect.SilkWebStun);

    /// <summary>反击概率 (被打时反击)</summary>
    /// <returns>float: 反击触发概率 (0-1)</returns>
    public static float CounterChance() => SumPassive(PassiveEffect.CounterChance);

    // ============ 防御阶段 ============

    /// <summary>闪避率 (器官被动 + combo)</summary>
    /// <returns>float: 总闪避率 (0-1)</returns>
    public static float DodgeRate()
    {
        float organ = SumPassive(PassiveEffect.DodgeRate);
        return organ + (BioAssemblySystem.Instance?.ComboDodgeBonus() ?? 0f);
    }

    /// <summary>相位闪避率 (完全躲避所有伤害)</summary>
    /// <returns>float: 相位闪避概率 (0-1)</returns>
    public static float PhaseDodgeChance() => SumPassive(PassiveEffect.PhaseDodge);

    // ============ 污染联动 ============

    /// <summary>被攻击时减少污染概率</summary>
    /// <returns>float: 污染减少触发概率 (0-1)</returns>
    public static float PollutionDrainChance() => SumPassive(PassiveEffect.PollutionDrain);

    /// <summary>污染爆发 (60%+ 污染时额外伤害)</summary>
    /// <returns>bool: true 表示至少有一个器官具备污染爆发被动</returns>
    public static bool HasPollutionDamage() => HasPassive(PassiveEffect.PollutionDamage);

    // ============ 特殊 ============

    /// <summary>技能 CD 减免比例 (0.5 = -50%)</summary>
    /// <returns>float: CD 减免比例 (0-1)</returns>
    public static float CdReduction() => SumPassive(PassiveEffect.OverloadCdReduction);

    /// <summary>污染爆发额外伤害 (基于污染值)</summary>
    /// <param name="currentPollution">玩家当前污染值 (0-100)</param>
    /// <returns>int: 额外污染爆发伤害；污染 < 60 或无被动则返回 0</returns>
    public static int PollutionBurstDamage(float currentPollution)
    {
        if (!HasPollutionDamage()) return 0;
        if (currentPollution < 60f) return 0;
        float ratio = Mathf.Clamp01((currentPollution - 60f) / 40f);
        return Mathf.RoundToInt(5f + ratio * 15f); // 污染60%时+5, 100%时+20
    }

    /// <summary>被动效果类型 → 显示文案 (供日志/UI 展示)</summary>
    public static string PassiveDisplayName(PassiveEffect pe, float val)
    {
        string fmt = val >= 1 ? $"{val:0}" : $"{val*100:0}%";
        switch (pe)
        {
            case PassiveEffect.None: return "—";
            case PassiveEffect.RegenPerTurn: return $"💚 每回合回 {fmt} HP";
            case PassiveEffect.BleedOnHit: return $"🩸 {fmt} 概率流血";
            case PassiveEffect.FirstStrike: return $"⚡ {fmt} 先攻概率";
            case PassiveEffect.CritRate: return $"💥 {fmt} 暴击率";
            case PassiveEffect.DodgeRate: return $"👟 {fmt} 闪避率";
            case PassiveEffect.DefReduceEnemy: return $"🛠 降低敌人 DEF {(int)val}";
            case PassiveEffect.AoeAttack: return "🌊 AOE 攻击";
            case PassiveEffect.IgnoreDef: return $"🔧 {fmt} 无视 DEF";
            case PassiveEffect.MultiAttack: return "⚔ 额外一次攻击";
            case PassiveEffect.PoisonDot: return $"☠ {fmt} DOT";
            case PassiveEffect.SilkWebStun: return $"🕸 {fmt} 概率眩晕";
            case PassiveEffect.PhaseDodge: return $"🌫 {fmt} 相位躲避";
            case PassiveEffect.LifeSteal: return $"🩸 吸血 {fmt}";
            case PassiveEffect.FearChance: return $"😱 {fmt} 恐惧";
            case PassiveEffect.CounterChance: return $"🛡 {fmt} 反击概率";
            case PassiveEffect.OverloadCdReduction: return $"🔄 CD -{fmt}";
            case PassiveEffect.PollutionDrain: return $"💠 {fmt} 减少污染";
            case PassiveEffect.PollutionDamage: return "🔮 污染爆发";
            default: return pe.ToString();
        }
    }
}
