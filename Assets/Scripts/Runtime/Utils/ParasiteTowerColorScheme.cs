using UnityEngine;

/// <summary>
/// 生物朋克克制配色方案 v4 — 最终润色
///
/// 核心基调: 冷石板蓝底 + 生物青作主强调 + 警示红作致命
/// 只有 2 个饱和强调色(青/红), 其他用石板蓝灰的明暗变化
///
/// v4 改动 (相对 v3):
///   1. NearBlack 蓝通道 +0.03 (0.13→0.16), 冷石板蓝基调更明确
///   2. DarkGray / MidGray / White 稍微提亮, 面板对比度更强
///   3. 面板/按钮 alpha 阶梯拉开 (0.50/0.55/0.62/0.72 → hover/base 差 0.10)
///   4. GlowBorder alpha 0.22→0.26, 边框不再太淡看不出
///   5. CombatPanelBg alpha 0.62→0.65, 战斗面板不发飘
///   6. TextPrimary 0.93→0.96, 主文字更锐利
///   7. 职业色 BloodPrimary 从 CriticalRed 改成更深的血红 (0.72,0.12,0.18), 避免和警示红撞
///
/// 设计原则:
///   - 强调色饱和度 ≥ 70%, 灰度饱和度 ≤ 20%, 主/次/辅文字对比度比 ≥ 2:1
///   - 面板 hover → base 亮度差 ≥ 0.08, 保证悬停一眼可辨
///   - 发光边框 alpha 0.26 (GlowBorder) 刚好在 NearBlack 上有存在感, 在 UiCardBg 上不突兀
/// </summary>
public static class ParasiteTowerColorScheme
{
    // ────────────────────────────────────────────────────────
    // 基础灰度 — ★ v5 提亮! MidGray/DarkGray 在 NearBlack 上对比度不够
    // MidGray: #8A94A8→#B0BAC8 (0.54→0.69), WCAG AA 4.5:1 达标
    // DarkGray: #383D57→#5A6178 (0.22→0.35), 面板底不再和背景糊
    // LightGray: #CCD3E2→#DCE3F0 (0.80→0.87), 辅助文字更清楚
    // ────────────────────────────────────────────────────────
    public static readonly Color Black        = new Color(0f, 0f, 0f);
    public static readonly Color NearBlack    = new Color(0.06f, 0.05f, 0.09f);   // #0F0D16 深黑紫 (不变)
    public static readonly Color DarkGray     = new Color(0.35f, 0.37f, 0.47f);   // ★v5 #5A6178 面板底提亮
    public static readonly Color MidGray      = new Color(0.69f, 0.72f, 0.78f);   // ★v5 #B0BAC8 次级文字提亮
    public static readonly Color LightGray    = new Color(0.87f, 0.89f, 0.94f);   // ★v5 #DCE3F0 辅助文字提亮
    public static readonly Color White        = new Color(0.96f, 0.97f, 0.99f);   // #F5F7FC 主文字 (不变)

    // ────────────────────────────────────────────────────────
    // ★ v4.5: 对齐用户方案 — 强调色调亮到荧光青绿 #56F0D2
    // ────────────────────────────────────────────────────────
    public static readonly Color HealthGreen      = new Color(0.34f, 0.94f, 0.82f);  // #56F0D2 荧光青绿
    public static readonly Color CriticalRed      = new Color(0.78f, 0.29f, 0.35f);  // #C64A5A 暗血红
    public static readonly Color WarningYellow    = new Color(0.78f, 0.70f, 0.38f);  // #C7B361 警告金
    public static readonly Color DangerOrange     = new Color(0.88f, 0.42f, 0.26f);  // #E06B42 橙红
    public static readonly Color InfoBlue         = new Color(0.42f, 0.62f, 0.92f);  // #6B9EEB 信息蓝

    // 污染渐变 — 青(安全)→金→橙红→红(致命), 四阶平滑过渡
    public static readonly Color PollutionSafe     = HealthGreen;
    public static readonly Color PollutionWarning  = new Color(0.44f, 0.74f, 0.50f);
    public static readonly Color PollutionDanger   = new Color(0.83f, 0.40f, 0.24f);
    public static readonly Color PollutionCritical = CriticalRed;

    // ────────────────────────────────────────────────────────
    // UI 面板/卡片/按钮 — alpha 阶梯拉开, hover→base 差 ≥ 0.10
    // overlay(0.45) < panel(0.50) < card(0.55) < btn(0.62) < btnHover(0.72)
    // ────────────────────────────────────────────────────────
    public static readonly Color UiOverlayBg       = new Color(NearBlack.r, NearBlack.g, NearBlack.b, 0.45f);     // 遮罩
    public static readonly Color UiOverlayBgDense  = new Color(NearBlack.r, NearBlack.g, NearBlack.b, 0.60f);
    public static readonly Color UiPanelBg         = new Color(DarkGray.r, DarkGray.g, DarkGray.b, 0.50f);        // 面板容器
    public static readonly Color UiCardBg          = new Color(0.26f, 0.28f, 0.41f, 0.55f);                        // 卡片底 (比面板亮一级)
    public static readonly Color UiCardBgHover     = new Color(0.34f, 0.36f, 0.52f, 0.68f);                        // 卡片悬停 (+0.13 alpha)
    public static readonly Color UiBtnBg           = new Color(0.28f, 0.30f, 0.45f, 0.62f);                        // 按钮底
    public static readonly Color UiBtnBgHover      = new Color(0.38f, 0.40f, 0.58f, 0.72f);                        // 按钮悬停 (+0.10 alpha)

    // ────────────────────────────────────────────────────────
    // 发光/边框 — 三级制: 0.14(dim) / 0.26(normal) / 0.38(intense)
    // v4: GlowBorder 0.22→0.26, 让边框在 NearBlack 上也能看清
    // ────────────────────────────────────────────────────────
    public static readonly Color GlowAccent        = new Color(HealthGreen.r, HealthGreen.g, HealthGreen.b, 0.28f);    // accent 青主发光
    public static readonly Color GlowAccentDim     = new Color(HealthGreen.r, HealthGreen.g, HealthGreen.b, 0.14f);    // 弱发光
    public static readonly Color GlowDanger        = new Color(CriticalRed.r, CriticalRed.g, CriticalRed.b, 0.28f);     // 红发光
    public static readonly Color GlowBorder        = new Color(HealthGreen.r, HealthGreen.g, HealthGreen.b, 0.26f);    // ★边框主色 v4 提亮
    public static readonly Color GlowBorderDim     = new Color(InfoBlue.r, InfoBlue.g, InfoBlue.b, 0.18f);              // 次级边框
    public static readonly Color GlowSeparator     = new Color(HealthGreen.r, HealthGreen.g, HealthGreen.b, 0.20f);    // 分隔线

    // ────────────────────────────────────────────────────────
    // 文本 — v4 TextPrimary 0.93→0.96, 主文字在 NearBlack 上对比度比 ≥ 12:1
    // ────────────────────────────────────────────────────────
    public static readonly Color TextPrimary       = White;
    public static readonly Color TextSecondary     = LightGray;
    public static readonly Color TextMuted         = MidGray;

    // 文本发光 — HP数字/伤害飘字/暴击强调
    public static readonly Color TextBrightGlow    = new Color(HealthGreen.r, HealthGreen.g, HealthGreen.b, 0.30f);     // HP 数字发光
    public static readonly Color TextCriticalGlow  = new Color(CriticalRed.r, CriticalRed.g, CriticalRed.b, 0.32f);    // 暴击/敌人 HP
    public static readonly Color TextCritGoldGlow  = new Color(WarningYellow.r, WarningYellow.g, WarningYellow.b, 0.38f); // 暴击伤害飘字
    public static readonly Color TextDimGlow       = new Color(HealthGreen.r, HealthGreen.g, HealthGreen.b, 0.18f);     // 弱发光

    // ────────────────────────────────────────────────────────
    // HP 进度条 — 青→金→红三段 (保持不变, 经过验证好看)
    // ────────────────────────────────────────────────────────
    public static readonly Color HpFillBaseHigh    = HealthGreen;
    public static readonly Color HpFillBaseMid     = WarningYellow;
    public static readonly Color HpFillBaseLow    = CriticalRed;

    // ────────────────────────────────────────────────────────
    // 战斗面板 — v4 alpha 0.62→0.65, 不发飘也不压背景
    // ────────────────────────────────────────────────────────
    public static readonly Color CombatPanelBg     = new Color(0.11f, 0.12f, 0.20f, 0.65f);
    public static readonly Color CombatBtnText     = TextPrimary;
    public static readonly Color CombatBtnBorder   = GlowBorderDim;
    public static readonly Color CombatTraitText   = TextSecondary;
    public static readonly Color CombatInfoText    = InfoBlue;

    // ────────────────────────────────────────────────────────
    // UI 语义别名（兼容老引用）
    // ────────────────────────────────────────────────────────
    public static readonly Color SlateMid          = NearBlack;
    public static readonly Color AbyssPurple       = new Color(0.47f, 0.52f, 0.60f);
    public static readonly Color AccentGold        = WarningYellow;
    public static readonly Color UiBorder          = GlowBorder;
    public static readonly Color UiSlateText       = TextSecondary;
    public static readonly Color UiSteelBlue       = InfoBlue;
    public static readonly Color UiMutedPurple     = new Color(0.40f, 0.44f, 0.52f);
    public static readonly Color UiDarkStat        = new Color(0.34f, 0.38f, 0.48f);
    public static readonly Color UiSoftRed         = new Color(0.82f, 0.32f, 0.36f);
    public static readonly Color UiBrightRed       = CriticalRed;
    public static readonly Color UiSuccessGreen    = HealthGreen;
    public static readonly Color UiIconFrameBg     = DarkGray;
    public static readonly Color UiIconFrameBorder = GlowBorderDim;

    // 发光兼容别名
    public static readonly Color BioBorder         = GlowBorder;
    public static readonly Color BioBorderDim      = GlowBorderDim;
    public static readonly Color BioHighlight      = GlowAccentDim;
    public static readonly Color Membrane          = UiCardBg;
    public static readonly Color BioBgPanel        = UiPanelBg;
    public static readonly Color BioBgCard         = UiCardBg;
    public static readonly Color BioBgDeep         = NearBlack;
    public static readonly Color BioGlowCyan       = GlowAccent;
    public static readonly Color BioGlowMagenta    = GlowDanger;
    public static readonly Color BioGlowPurple     = GlowAccent;

    // 图鉴/档案卡片状态色
    public static readonly Color CardUnlockedBg    = new Color(0.06f, 0.16f, 0.14f);       // 青调暗: 已解锁
    public static readonly Color CardCanUnlockBg   = new Color(0.16f, 0.13f, 0.08f);       // 金调暗: 可解锁
    public static readonly Color CardSolidBg       = new Color(NearBlack.r + 0.05f, NearBlack.g + 0.06f, NearBlack.b + 0.10f, 0.92f); // 图鉴已发现卡 — 实色不透明
    public static readonly Color CardLockedSolidBg = NearBlack;                             // 图鉴未发现卡 — 更深更暗

    public static readonly Color GlowOrange        = new Color(DangerOrange.r, DangerOrange.g, DangerOrange.b, 0.32f);
    public static readonly Color GlowGreenIntense  = new Color(HealthGreen.r, HealthGreen.g, HealthGreen.b, 0.35f);
    public static readonly Color GlowPurpleIntense = GlowAccent;
    public static readonly Color GlowRedIntense    = GlowDanger;
    public static readonly Color GlowGold          = new Color(WarningYellow.r, WarningYellow.g, WarningYellow.b, 0.30f);
    public static readonly Color TextGlowCyan      = TextDimGlow;
    public static readonly Color TextGlowOrange    = new Color(DangerOrange.r, DangerOrange.g, DangerOrange.b, 0.22f);
    public static readonly Color ColorLife         = HealthGreen;
    public static readonly Color ColorAttack       = DangerOrange;
    public static readonly Color ColorParasite     = AbyssPurple;
    public static readonly Color ColorResource     = WarningYellow;
    public static readonly Color ColorInfo         = InfoBlue;

    // ────────────────────────────────────────────────────────
    // 职业颜色
    // v4: BloodPrimary 从 CriticalRed(0.88,0.18,0.22) 改成更深血红(0.72,0.12,0.18),
    //     避免和 CriticalRed 撞色 (CriticalRed 是警示, Blood 是职业主色, 应该区分)
    // ────────────────────────────────────────────────────────
    public static readonly Color TitanPrimary  = new Color(0.28f, 0.58f, 0.95f);
    public static readonly Color TitanDark     = new Color(0.08f, 0.14f, 0.24f);
    public static readonly Color GhostPrimary  = new Color(0.35f, 0.72f, 0.88f);
    public static readonly Color GhostDark     = new Color(0.08f, 0.18f, 0.28f);
    public static readonly Color SwarmPrimary  = HealthGreen;
    public static readonly Color SwarmDark     = new Color(0.06f, 0.22f, 0.18f);
    public static readonly Color BloodPrimary  = new Color(0.72f, 0.12f, 0.18f);   // ★v4: 更深血红, 和警示红区分
    public static readonly Color BloodDark     = new Color(0.28f, 0.05f, 0.08f);
    public static readonly Color MechPrimary   = WarningYellow;
    public static readonly Color MechDark      = new Color(0.24f, 0.18f, 0.08f);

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
