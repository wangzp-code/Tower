using UnityEngine;

/// <summary>
/// 高级暗黑配色方案
/// 核心基调：极暗紫黑底 + 低饱和冷灰蓝 + 唯一高饱和深红作点缀
/// 原则：发光极弱(alpha≤0.12)、面板半透(alpha≈0.78)、强调色单一化
/// </summary>
public static class ParasiteTowerColorScheme
{
    // ────────────────────────────────────────────────────────
    // 基础灰度（纯参考，UI 用的都是语义别名）
    // ────────────────────────────────────────────────────────
    public static readonly Color Black = new Color(0f, 0f, 0f);
    public static readonly Color NearBlack = new Color(0.012f, 0.008f, 0.031f);   // #030208  最深底
    public static readonly Color DarkGray = new Color(0.06f, 0.05f, 0.10f);       // #0f0d1a  面板底
    public static readonly Color MidGray = new Color(0.32f, 0.35f, 0.44f);        // #525970  次级文字
    public static readonly Color LightGray = new Color(0.58f, 0.62f, 0.72f);      // #949e98  辅助文字
    public static readonly Color White = new Color(0.78f, 0.82f, 0.90f);          // #c7d1e6  主文字（冷灰白）

    // ────────────────────────────────────────────────────────
    // 语义颜色（全部去饱和、压暗）
    // 唯一高饱和：DangerRed / CriticalRed
    // ────────────────────────────────────────────────────────
    public static readonly Color HealthGreen      = new Color(0.22f, 0.36f, 0.42f);  // #385c6b  冷灰青（原Cyan去饱和）
    public static readonly Color WarningYellow    = new Color(0.42f, 0.36f, 0.22f);  // #6b5c38  暗金灰（原Gold去饱和）
    public static readonly Color DangerOrange     = new Color(0.42f, 0.20f, 0.18f);  // #6b332e  暗橙灰
    public static readonly Color CriticalRed      = new Color(0.75f, 0.10f, 0.15f);  // #bf1a26  深红（唯一高饱和）
    public static readonly Color InfoBlue         = new Color(0.28f, 0.36f, 0.48f);  // #475c7a  冷灰蓝

    // 污染渐变（同语义色体系）
    public static readonly Color PollutionSafe       = HealthGreen;
    public static readonly Color PollutionWarning    = WarningYellow;
    public static readonly Color PollutionDanger     = DangerOrange;
    public static readonly Color PollutionCritical   = CriticalRed;

    // ────────────────────────────────────────────────────────
    // UI面板/卡片/按钮
    // 全部半透 + 低 alpha，让背景美术透出
    // ────────────────────────────────────────────────────────
    public static readonly Color UiOverlayBg       = new Color(0.02f, 0.015f, 0.045f, 0.82f);  // 极暗紫黑
    public static readonly Color UiOverlayBgDense  = new Color(0.02f, 0.015f, 0.045f, 0.88f);
    public static readonly Color UiPanelBg         = new Color(0.05f, 0.04f, 0.09f, 0.78f);
    public static readonly Color UiCardBg          = new Color(0.07f, 0.055f, 0.11f, 0.82f);
    public static readonly Color UiCardBgHover     = new Color(0.10f, 0.08f, 0.15f, 0.90f);
    public static readonly Color UiBtnBg           = new Color(0.09f, 0.07f, 0.14f, 0.88f);
    public static readonly Color UiBtnBgHover      = new Color(0.13f, 0.10f, 0.20f, 0.92f);

    // ────────────────────────────────────────────────────────
    // 发光效果（全部极淡 alpha ≤ 0.12）
    // "有呼吸感但不抢眼"
    // ────────────────────────────────────────────────────────
    public static readonly Color GlowAccent        = new Color(0.28f, 0.36f, 0.48f, 0.12f);  // 冷灰蓝 弱发光
    public static readonly Color GlowAccentDim     = new Color(0.28f, 0.36f, 0.48f, 0.06f);
    public static readonly Color GlowDanger        = new Color(0.75f, 0.10f, 0.15f, 0.12f);  // 深红 弱发光
    public static readonly Color GlowBorder        = new Color(0.28f, 0.36f, 0.48f, 0.22f);  // 描边稍亮
    public static readonly Color GlowBorderDim     = new Color(0.28f, 0.36f, 0.48f, 0.10f);
    public static readonly Color GlowSeparator     = new Color(0.28f, 0.36f, 0.48f, 0.10f);  // 分隔线极淡

    // 文本相关（标题保持冷灰白，辅以极淡发光）
    public static readonly Color TextPrimary       = new Color(0.78f, 0.82f, 0.90f);           // 冷灰白 主文字
    public static readonly Color TextSecondary     = new Color(0.48f, 0.52f, 0.62f);           // 冷灰 次级
    public static readonly Color TextMuted         = new Color(0.32f, 0.35f, 0.44f);           // 暗灰 辅助

    // HP 进度条填充（冷灰白→冷灰→暗紫灰，替代原来用强调色的硬填充）
    public static readonly Color HpFillBaseHigh   = new Color(0.72f, 0.78f, 0.86f);   // 满血
    public static readonly Color HpFillBaseMid    = new Color(0.50f, 0.54f, 0.64f);   // 中血
    public static readonly Color HpFillBaseLow    = new Color(0.30f, 0.24f, 0.28f);   // 低血

    // 战斗面板专用色（替代 Cyan 泛滥）
    public static readonly Color CombatPanelBg    = new Color(0.035f, 0.025f, 0.06f, 0.92f);
    public static readonly Color CombatBtnText    = TextPrimary;
    public static readonly Color CombatBtnBorder  = GlowBorderDim;
    public static readonly Color CombatTraitText  = TextSecondary;
    public static readonly Color CombatInfoText   = InfoBlue;
    public static readonly Color TextDimGlow       = new Color(0.28f, 0.36f, 0.48f, 0.08f);   // 标题极淡发光

    // ────────────────────────────────────────────────────────
    // UI 语义别名（兼容老引用）
    // ────────────────────────────────────────────────────────
    public static readonly Color AbyssPurple       = new Color(0.38f, 0.28f, 0.48f);          // 冷紫灰
    public static readonly Color AccentGold        = new Color(0.45f, 0.38f, 0.22f);          // 暗金灰
    public static readonly Color UiBorder          = GlowBorder;
    public static readonly Color UiSlateText       = TextSecondary;
    public static readonly Color UiSteelBlue       = InfoBlue;
    public static readonly Color UiMutedPurple     = new Color(0.36f, 0.30f, 0.42f);
    public static readonly Color UiDarkStat        = new Color(0.28f, 0.30f, 0.38f);
    public static readonly Color UiSoftRed         = new Color(0.65f, 0.22f, 0.25f);          // 暗软红
    public static readonly Color UiBrightRed        = CriticalRed;
    public static readonly Color UiSuccessGreen    = new Color(0.22f, 0.36f, 0.42f);          // 冷灰青（统一基调）
    public static readonly Color UiIconFrameBg     = DarkGray;
    public static readonly Color UiIconFrameBorder = GlowBorderDim;

    // 发光效果兼容别名（老名 → 新值）
    public static readonly Color BioBorder         = GlowBorder;
    public static readonly Color BioBorderDim     = GlowBorderDim;
    public static readonly Color BioHighlight      = GlowAccentDim;
    public static readonly Color Membrane          = new Color(0.12f, 0.08f, 0.18f, 0.30f);
    public static readonly Color BioBgPanel        = UiPanelBg;
    public static readonly Color BioBgCard         = UiCardBg;
    public static readonly Color BioBgDeep         = NearBlack;
    public static readonly Color BioGlowCyan      = GlowAccent;
    public static readonly Color BioGlowMagenta   = GlowDanger;
    public static readonly Color BioGlowPurple    = GlowAccent;
    public static readonly Color GlowOrange       = GlowDanger;
    public static readonly Color GlowGreenIntense = GlowAccent;
    public static readonly Color GlowPurpleIntense = GlowAccent;
    public static readonly Color GlowRedIntense   = GlowDanger;
    public static readonly Color GlowGold         = new Color(0.45f, 0.38f, 0.22f, 0.12f);
    public static readonly Color TextGlowCyan     = TextDimGlow;
    public static readonly Color TextGlowOrange   = GlowDanger;
    public static readonly Color ColorLife        = HealthGreen;
    public static readonly Color ColorAttack      = DangerOrange;
    public static readonly Color ColorParasite    = new Color(0.40f, 0.30f, 0.50f);
    public static readonly Color ColorResource    = WarningYellow;
    public static readonly Color ColorInfo        = InfoBlue;

    // 职业颜色（全部去饱和）
    public static readonly Color TitanPrimary  = new Color(0.26f, 0.38f, 0.52f);
    public static readonly Color TitanDark     = new Color(0.10f, 0.16f, 0.22f);
    public static readonly Color GhostPrimary  = new Color(0.42f, 0.28f, 0.48f);
    public static readonly Color GhostDark     = new Color(0.18f, 0.10f, 0.22f);
    public static readonly Color SwarmPrimary  = new Color(0.22f, 0.40f, 0.34f);
    public static readonly Color SwarmDark     = new Color(0.08f, 0.16f, 0.14f);
    public static readonly Color BloodPrimary  = CriticalRed;
    public static readonly Color BloodDark     = new Color(0.20f, 0.05f, 0.08f);
    public static readonly Color MechPrimary   = new Color(0.48f, 0.34f, 0.18f);
    public static readonly Color MechDark      = new Color(0.18f, 0.12f, 0.06f);

    // 获取职业颜色
    public static Color GetClassPrimaryColor(string classId)
    {
        switch (classId.ToLower())
        {
            case "titan": return TitanPrimary;
            case "ghost": return GhostPrimary;
            case "swarm": return SwarmPrimary;
            case "blood": return BloodPrimary;
            case "mech":  return MechPrimary;
            default:      return TextSecondary;
        }
    }

    public static Color GetClassDarkColor(string classId)
    {
        switch (classId.ToLower())
        {
            case "titan": return TitanDark;
            case "ghost": return GhostDark;
            case "swarm": return SwarmDark;
            case "blood": return BloodDark;
            case "mech":  return MechDark;
            default:      return DarkGray;
        }
    }

    // 根据污染值获取颜色
    public static Color GetPollutionColor(float pollution)
    {
        if (pollution < 25f) return PollutionSafe;
        if (pollution < 50f) return PollutionWarning;
        if (pollution < 75f) return PollutionDanger;
        return PollutionCritical;
    }

    public static Color Lerp(Color from, Color to, float t)
    {
        return Color.Lerp(from, to, Mathf.Clamp01(t));
    }
}
