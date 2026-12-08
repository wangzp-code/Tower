using UnityEngine;
using System;

public static class ModeFloorCurves
{
    [Serializable]
    public struct FloorParams
    {
        public float hpMult;
        public float atkMult;
        public int monsterCount;
        public float eliteRate;
        public float epMult;
        public float fragRate;
        public float pollutionPerFloor;
        public float possessPollMult;
    }

    // SHORT — 全线 hpMult×1.6, atkMult×1.5 (平衡玩家进化 + 器官拼装加成)
    public static readonly FloorParams[] ShortCurve = new FloorParams[]
    {
        new FloorParams{hpMult=1.41f,atkMult=0.78f,monsterCount=4, eliteRate=0f,   epMult=2.0f,fragRate=0.80f,pollutionPerFloor=0f, possessPollMult=0.3f},
        new FloorParams{hpMult=1.79f,atkMult=1.13f,monsterCount=5, eliteRate=0.05f,epMult=1.8f,fragRate=0.80f,pollutionPerFloor=2f, possessPollMult=0.4f},
        new FloorParams{hpMult=2.18f,atkMult=1.35f,monsterCount=5, eliteRate=0.10f,epMult=1.6f,fragRate=0.70f,pollutionPerFloor=3f, possessPollMult=0.6f},
        new FloorParams{hpMult=2.69f,atkMult=1.80f,monsterCount=6, eliteRate=0.15f,epMult=1.3f,fragRate=0.65f,pollutionPerFloor=4f, possessPollMult=1.0f},
        new FloorParams{hpMult=3.20f,atkMult=2.15f,monsterCount=7, eliteRate=0.22f,epMult=1.1f,fragRate=0.65f,pollutionPerFloor=2f, possessPollMult=1.0f},
        new FloorParams{hpMult=3.71f,atkMult=2.37f,monsterCount=8, eliteRate=0.25f,epMult=1.2f,fragRate=0.70f,pollutionPerFloor=3f, possessPollMult=1.2f},
        new FloorParams{hpMult=4.22f,atkMult=2.60f,monsterCount=8, eliteRate=0.30f,epMult=1.3f,fragRate=0.72f,pollutionPerFloor=4f, possessPollMult=1.3f},
        new FloorParams{hpMult=5.12f,atkMult=2.93f,monsterCount=7, eliteRate=0.25f,epMult=0.9f,fragRate=0.50f,pollutionPerFloor=5f, possessPollMult=1.2f},
        new FloorParams{hpMult=5.89f,atkMult=3.27f,monsterCount=9, eliteRate=0.35f,epMult=1.4f,fragRate=0.75f,pollutionPerFloor=5f, possessPollMult=1.6f},
        new FloorParams{hpMult=6.66f,atkMult=3.60f,monsterCount=10,eliteRate=0.40f,epMult=1.5f,fragRate=0.80f,pollutionPerFloor=6f, possessPollMult=1.8f},
        new FloorParams{hpMult=7.42f,atkMult=3.95f,monsterCount=10,eliteRate=0.45f,epMult=1.8f,fragRate=0.90f,pollutionPerFloor=7f, possessPollMult=2.2f},
        new FloorParams{hpMult=8.96f,atkMult=4.50f,monsterCount=7, eliteRate=0.55f,epMult=2.0f,fragRate=1.00f,pollutionPerFloor=10f,possessPollMult=2.5f}
    };

    // EXPEDITION — 全线 hpMult×1.6, atkMult×1.5
    public static readonly FloorParams[] ExpeditionCurve = new FloorParams[]
    {
        // 章一：前厅与污染边缘 (F1-5)
        new FloorParams{hpMult=2.18f,atkMult=1.80f,monsterCount=4,eliteRate=0f,   epMult=1.5f,fragRate=0.75f,pollutionPerFloor=0f,possessPollMult=0.6f},
        new FloorParams{hpMult=2.30f,atkMult=1.92f,monsterCount=5,eliteRate=0f,   epMult=1.4f,fragRate=0.75f,pollutionPerFloor=0f,possessPollMult=0.6f},
        new FloorParams{hpMult=2.43f,atkMult=2.03f,monsterCount=5,eliteRate=0.08f,epMult=1.4f,fragRate=0.70f,pollutionPerFloor=0f,possessPollMult=0.7f},
        new FloorParams{hpMult=2.56f,atkMult=2.15f,monsterCount=6,eliteRate=0.10f,epMult=1.3f,fragRate=0.70f,pollutionPerFloor=0f,possessPollMult=0.8f},
        new FloorParams{hpMult=2.69f,atkMult=2.25f,monsterCount=4,eliteRate=0.12f,epMult=1.3f,fragRate=0.70f,pollutionPerFloor=0f,possessPollMult=0.8f},
        // 章二：裂变层区 (F6-10)
        new FloorParams{hpMult=2.82f,atkMult=2.37f,monsterCount=6,eliteRate=0.15f,epMult=1.3f,fragRate=0.70f,pollutionPerFloor=1f,possessPollMult=0.9f},
        new FloorParams{hpMult=2.94f,atkMult=2.43f,monsterCount=7,eliteRate=0.18f,epMult=1.2f,fragRate=0.65f,pollutionPerFloor=1f,possessPollMult=1.0f},
        new FloorParams{hpMult=3.02f,atkMult=2.48f,monsterCount=5,eliteRate=0.15f,epMult=1.0f,fragRate=0.60f,pollutionPerFloor=1f,possessPollMult=1.0f},
        new FloorParams{hpMult=3.12f,atkMult=2.55f,monsterCount=7,eliteRate=0.20f,epMult=1.3f,fragRate=0.70f,pollutionPerFloor=1f,possessPollMult=1.0f},
        new FloorParams{hpMult=3.28f,atkMult=2.66f,monsterCount=4,eliteRate=0.22f,epMult=1.2f,fragRate=0.70f,pollutionPerFloor=1f,possessPollMult=1.1f},
        // 章三：深层脉络 (F11-15)
        new FloorParams{hpMult=3.38f,atkMult=2.70f,monsterCount=7,eliteRate=0.22f,epMult=1.3f,fragRate=0.70f,pollutionPerFloor=2f,possessPollMult=1.1f},
        new FloorParams{hpMult=3.49f,atkMult=2.78f,monsterCount=8,eliteRate=0.25f,epMult=1.2f,fragRate=0.65f,pollutionPerFloor=2f,possessPollMult=1.2f},
        new FloorParams{hpMult=3.58f,atkMult=2.82f,monsterCount=8,eliteRate=0.28f,epMult=1.5f,fragRate=0.75f,pollutionPerFloor=2f,possessPollMult=1.2f},
        new FloorParams{hpMult=3.68f,atkMult=2.88f,monsterCount=8,eliteRate=0.28f,epMult=1.3f,fragRate=0.70f,pollutionPerFloor=3f,possessPollMult=1.3f},
        new FloorParams{hpMult=3.79f,atkMult=2.93f,monsterCount=5,eliteRate=0.30f,epMult=1.3f,fragRate=0.70f,pollutionPerFloor=3f,possessPollMult=1.3f},
        // 终章：终域回响 (F16-20)
        new FloorParams{hpMult=3.89f,atkMult=3.00f,monsterCount=8,eliteRate=0.30f,epMult=1.4f,fragRate=0.75f,pollutionPerFloor=3f,possessPollMult=1.4f},
        new FloorParams{hpMult=4.00f,atkMult=3.05f,monsterCount=9,eliteRate=0.32f,epMult=1.4f,fragRate=0.75f,pollutionPerFloor=3f,possessPollMult=1.5f},
        new FloorParams{hpMult=4.05f,atkMult=3.05f,monsterCount=5,eliteRate=0.25f,epMult=1.2f,fragRate=0.70f,pollutionPerFloor=3f,possessPollMult=1.5f},
        new FloorParams{hpMult=4.14f,atkMult=3.11f,monsterCount=9,eliteRate=0.35f,epMult=1.5f,fragRate=0.80f,pollutionPerFloor=4f,possessPollMult=1.6f},
        new FloorParams{hpMult=4.35f,atkMult=3.20f,monsterCount=5,eliteRate=0.38f,epMult=1.8f,fragRate=0.90f,pollutionPerFloor=4f,possessPollMult=1.8f}
    };

    // CLASSIC 50层 — 全线 hpMult×1.6, atkMult×1.5
    public static readonly FloorParams[] ClassicCurve = new FloorParams[]
    {
        // S1 适应期 (F1-F8)
        new FloorParams{hpMult=1.60f,atkMult=1.50f,monsterCount=5, eliteRate=0f,   epMult=1.3f,fragRate=0.70f,pollutionPerFloor=0f,possessPollMult=0.7f},
        new FloorParams{hpMult=1.60f,atkMult=1.50f,monsterCount=5, eliteRate=0f,   epMult=1.3f,fragRate=0.70f,pollutionPerFloor=0f,possessPollMult=0.7f},
        new FloorParams{hpMult=1.60f,atkMult=1.50f,monsterCount=5, eliteRate=0.05f,epMult=1.2f,fragRate=0.65f,pollutionPerFloor=0f,possessPollMult=0.7f},
        new FloorParams{hpMult=1.60f,atkMult=1.50f,monsterCount=5, eliteRate=0.05f,epMult=1.2f,fragRate=0.65f,pollutionPerFloor=0f,possessPollMult=0.8f},
        new FloorParams{hpMult=1.60f,atkMult=1.50f,monsterCount=6, eliteRate=0.10f,epMult=1.2f,fragRate=0.65f,pollutionPerFloor=0f,possessPollMult=0.8f},
        new FloorParams{hpMult=1.63f,atkMult=1.52f,monsterCount=6, eliteRate=0.10f,epMult=1.1f,fragRate=0.65f,pollutionPerFloor=0f,possessPollMult=0.8f},
        new FloorParams{hpMult=1.66f,atkMult=1.53f,monsterCount=6, eliteRate=0.12f,epMult=1.1f,fragRate=0.60f,pollutionPerFloor=0f,possessPollMult=0.9f},
        new FloorParams{hpMult=1.70f,atkMult=1.55f,monsterCount=6, eliteRate=0.12f,epMult=1.1f,fragRate=0.60f,pollutionPerFloor=0f,possessPollMult=0.9f},
        // F9-F10
        new FloorParams{hpMult=1.73f,atkMult=1.56f,monsterCount=7, eliteRate=0.15f,epMult=1.1f,fragRate=0.60f,pollutionPerFloor=0f,possessPollMult=0.9f},
        new FloorParams{hpMult=1.76f,atkMult=1.58f,monsterCount=5, eliteRate=0.15f,epMult=1.0f,fragRate=0.60f,pollutionPerFloor=0f,possessPollMult=1.0f},
        // S2 稳定成长 (F11-F16)
        new FloorParams{hpMult=1.79f,atkMult=1.59f,monsterCount=7, eliteRate=0.18f,epMult=1.0f,fragRate=0.60f,pollutionPerFloor=1f,possessPollMult=1.0f},
        new FloorParams{hpMult=1.82f,atkMult=1.61f,monsterCount=7, eliteRate=0.18f,epMult=1.0f,fragRate=0.60f,pollutionPerFloor=1f,possessPollMult=1.0f},
        new FloorParams{hpMult=1.86f,atkMult=1.62f,monsterCount=7, eliteRate=0.20f,epMult=1.0f,fragRate=0.60f,pollutionPerFloor=1f,possessPollMult=1.0f},
        new FloorParams{hpMult=1.90f,atkMult=1.64f,monsterCount=7, eliteRate=0.20f,epMult=1.1f,fragRate=0.60f,pollutionPerFloor=1f,possessPollMult=1.0f},
        new FloorParams{hpMult=1.92f,atkMult=1.65f,monsterCount=8, eliteRate=0.22f,epMult=1.1f,fragRate=0.60f,pollutionPerFloor=1f,possessPollMult=1.0f},
        new FloorParams{hpMult=1.95f,atkMult=1.67f,monsterCount=8, eliteRate=0.22f,epMult=1.1f,fragRate=0.60f,pollutionPerFloor=1f,possessPollMult=1.0f},
        // S3 污染成为主角 (F17-F24)
        new FloorParams{hpMult=1.98f,atkMult=1.68f,monsterCount=8, eliteRate=0.22f,epMult=1.0f,fragRate=0.55f,pollutionPerFloor=2f,possessPollMult=1.1f},
        new FloorParams{hpMult=2.02f,atkMult=1.70f,monsterCount=8, eliteRate=0.24f,epMult=1.0f,fragRate=0.55f,pollutionPerFloor=2f,possessPollMult=1.1f},
        new FloorParams{hpMult=2.05f,atkMult=1.71f,monsterCount=9, eliteRate=0.24f,epMult=1.0f,fragRate=0.55f,pollutionPerFloor=2f,possessPollMult=1.2f},
        new FloorParams{hpMult=2.08f,atkMult=1.73f,monsterCount=5, eliteRate=0.24f,epMult=1.0f,fragRate=0.55f,pollutionPerFloor=2f,possessPollMult=1.2f},
        new FloorParams{hpMult=2.11f,atkMult=1.74f,monsterCount=9, eliteRate=0.25f,epMult=1.1f,fragRate=0.55f,pollutionPerFloor=2f,possessPollMult=1.2f},
        new FloorParams{hpMult=2.14f,atkMult=1.76f,monsterCount=9, eliteRate=0.25f,epMult=1.1f,fragRate=0.55f,pollutionPerFloor=3f,possessPollMult=1.2f},
        new FloorParams{hpMult=2.18f,atkMult=1.77f,monsterCount=9, eliteRate=0.28f,epMult=1.2f,fragRate=0.60f,pollutionPerFloor=3f,possessPollMult=1.3f},
        new FloorParams{hpMult=2.21f,atkMult=1.79f,monsterCount=9, eliteRate=0.28f,epMult=1.2f,fragRate=0.60f,pollutionPerFloor=3f,possessPollMult=1.3f},
        // S4 系统反转 (F25-F32)
        new FloorParams{hpMult=2.24f,atkMult=1.80f,monsterCount=10,eliteRate=0.28f,epMult=1.2f,fragRate=0.60f,pollutionPerFloor=3f,possessPollMult=1.3f},
        new FloorParams{hpMult=2.27f,atkMult=1.82f,monsterCount=10,eliteRate=0.30f,epMult=1.2f,fragRate=0.60f,pollutionPerFloor=3f,possessPollMult=1.3f},
        new FloorParams{hpMult=2.30f,atkMult=1.83f,monsterCount=10,eliteRate=0.30f,epMult=1.3f,fragRate=0.65f,pollutionPerFloor=3f,possessPollMult=1.4f},
        new FloorParams{hpMult=2.34f,atkMult=1.85f,monsterCount=10,eliteRate=0.30f,epMult=1.3f,fragRate=0.65f,pollutionPerFloor=4f,possessPollMult=1.4f},
        new FloorParams{hpMult=2.37f,atkMult=1.86f,monsterCount=11,eliteRate=0.32f,epMult=1.3f,fragRate=0.65f,pollutionPerFloor=4f,possessPollMult=1.4f},
        new FloorParams{hpMult=2.40f,atkMult=1.88f,monsterCount=5, eliteRate=0.32f,epMult=1.2f,fragRate=0.65f,pollutionPerFloor=4f,possessPollMult=1.5f},
        // S5 高压验证 (F31-F40)
        new FloorParams{hpMult=2.43f,atkMult=1.89f,monsterCount=11,eliteRate=0.32f,epMult=1.3f,fragRate=0.65f,pollutionPerFloor=4f,possessPollMult=1.5f},
        new FloorParams{hpMult=2.46f,atkMult=1.91f,monsterCount=11,eliteRate=0.34f,epMult=1.3f,fragRate=0.65f,pollutionPerFloor=4f,possessPollMult=1.5f},
        new FloorParams{hpMult=2.50f,atkMult=1.92f,monsterCount=11,eliteRate=0.34f,epMult=1.4f,fragRate=0.70f,pollutionPerFloor=4f,possessPollMult=1.5f},
        new FloorParams{hpMult=2.53f,atkMult=1.94f,monsterCount=11,eliteRate=0.34f,epMult=1.4f,fragRate=0.70f,pollutionPerFloor=4f,possessPollMult=1.6f},
        new FloorParams{hpMult=2.56f,atkMult=1.95f,monsterCount=12,eliteRate=0.36f,epMult=1.4f,fragRate=0.70f,pollutionPerFloor=5f,possessPollMult=1.6f},
        new FloorParams{hpMult=2.59f,atkMult=1.97f,monsterCount=12,eliteRate=0.36f,epMult=1.4f,fragRate=0.70f,pollutionPerFloor=5f,possessPollMult=1.6f},
        new FloorParams{hpMult=2.62f,atkMult=1.98f,monsterCount=12,eliteRate=0.38f,epMult=1.5f,fragRate=0.75f,pollutionPerFloor=5f,possessPollMult=1.7f},
        new FloorParams{hpMult=2.66f,atkMult=2.00f,monsterCount=12,eliteRate=0.38f,epMult=1.5f,fragRate=0.75f,pollutionPerFloor=5f,possessPollMult=1.7f},
        new FloorParams{hpMult=2.69f,atkMult=2.01f,monsterCount=13,eliteRate=0.40f,epMult=1.5f,fragRate=0.75f,pollutionPerFloor=5f,possessPollMult=1.8f},
        new FloorParams{hpMult=2.72f,atkMult=2.03f,monsterCount=5, eliteRate=0.40f,epMult=1.4f,fragRate=0.75f,pollutionPerFloor=5f,possessPollMult=1.8f},
        // S6 持续高潮 (F41-F50)
        new FloorParams{hpMult=2.75f,atkMult=2.04f,monsterCount=13,eliteRate=0.40f,epMult=1.5f,fragRate=0.75f,pollutionPerFloor=6f,possessPollMult=1.8f},
        new FloorParams{hpMult=2.78f,atkMult=2.06f,monsterCount=13,eliteRate=0.42f,epMult=1.6f,fragRate=0.80f,pollutionPerFloor=6f,possessPollMult=1.9f},
        new FloorParams{hpMult=2.82f,atkMult=2.07f,monsterCount=13,eliteRate=0.42f,epMult=1.6f,fragRate=0.80f,pollutionPerFloor=6f,possessPollMult=1.9f},
        new FloorParams{hpMult=2.85f,atkMult=2.09f,monsterCount=14,eliteRate=0.44f,epMult=1.7f,fragRate=0.80f,pollutionPerFloor=7f,possessPollMult=2.0f},
        new FloorParams{hpMult=2.88f,atkMult=2.10f,monsterCount=14,eliteRate=0.44f,epMult=1.7f,fragRate=0.85f,pollutionPerFloor=7f,possessPollMult=2.0f},
        new FloorParams{hpMult=2.91f,atkMult=2.12f,monsterCount=14,eliteRate=0.46f,epMult=1.8f,fragRate=0.85f,pollutionPerFloor=7f,possessPollMult=2.0f},
        new FloorParams{hpMult=2.94f,atkMult=2.13f,monsterCount=14,eliteRate=0.46f,epMult=1.8f,fragRate=0.90f,pollutionPerFloor=8f,possessPollMult=2.0f},
        new FloorParams{hpMult=2.98f,atkMult=2.15f,monsterCount=15,eliteRate=0.48f,epMult=2.0f,fragRate=0.90f,pollutionPerFloor=8f,possessPollMult=2.0f},
        new FloorParams{hpMult=3.01f,atkMult=2.16f,monsterCount=15,eliteRate=0.50f,epMult=2.0f,fragRate=1.00f,pollutionPerFloor=8f,possessPollMult=2.0f},
        new FloorParams{hpMult=3.04f,atkMult=2.18f,monsterCount=5, eliteRate=0.50f,epMult=2.0f,fragRate=1.00f,pollutionPerFloor=8f,possessPollMult=2.0f}
    };

    public static FloorParams GetParams(GameMode mode, int floor, int stage = 1)
    {
        FloorParams[] curve;
        switch (mode)
        {
            case GameMode.Short:
                curve = ShortCurve;
                break;
            case GameMode.Expedition:
                curve = ExpeditionCurve;
                break;
            default:
                curve = ClassicCurve;
                break;
        }

        int index = Mathf.Clamp(floor - 1, 0, curve.Length - 1);
        var p = curve[index];

        if (mode == GameMode.Expedition && stage > 1)
        {
            float stageMult = 1f + (stage - 1) * 0.12f;
            p.hpMult *= stageMult;
            p.atkMult *= stageMult;
            p.eliteRate = Mathf.Min(p.eliteRate + (stage - 1) * 0.03f, 0.6f);
            p.pollutionPerFloor += (stage - 1) * 0.5f;
        }

        if (mode == GameMode.Daily || mode == GameMode.Weekly)
        {
            var mod = CompleteGameSystem.Instance?.ActiveChallengeModifier;
            if (mod != null)
            {
                if (mod.monsterHpMult > 0f) p.hpMult *= mod.monsterHpMult;
                if (mod.monsterAtkMult > 0f) p.atkMult *= mod.monsterAtkMult;
                if (mod.epMult > 0f) p.epMult *= mod.epMult;
                if (mod.eliteRateAdd > 0f) p.eliteRate = Mathf.Min(p.eliteRate + mod.eliteRateAdd, 0.8f);
                if (mod.pollutionMult > 0f) p.pollutionPerFloor *= mod.pollutionMult;
            }
        }

        return p;
    }

    public static string GetWaveTransitionText(GameMode mode, int floor)
    {
        if (mode == GameMode.Short)
        {
            switch (floor)
            {
                case 1: return "教学热身 — 熟悉操作";
                case 2: return "探索阶段 — 收集资源";
                case 3: return "首个选择点 — 宿主抉择";
                case 4: return "难度爬升 — 精英出现";
                case 5: return "挑战加剧 — 组合威胁";
                case 6: return "中场休息 — 补给与遗产";
                case 7: return "核心挑战 — 环境效果";
                case 8: return "压力测试 — 组合怪群";
                case 9: return "抉择点 — 高风险高回报";
                case 10: return "Boss前奏 — 资源紧张";
                case 11: return "难度峰值 — 最后准备";
                case 12: return "零号容器 — 最终Boss";
            }
        }
        else if (mode == GameMode.Expedition)
        {
            switch (floor)
            {
                case 1: return "章一: 前厅与污染边缘";
                case 6: return "章二: 裂变层区";
                case 11: return "章三: 深层脉络";
                case 16: return "终章: 终域回响";
            }
        }
        else
        {
            if (floor == 1) return "S1 适应期";
            if (floor == 11) return "S2 稳定成长 — 首次污染";
            if (floor == 17) return "S3 污染成为主角";
            if (floor == 25) return "S4 系统反转 — 净化祭坛";
            if (floor == 33) return "S5 高压验证";
            if (floor == 41) return "S6 持续高潮 — 崩坏冲顶";
            if (floor == 49) return "终章 审判与结局";
        }
        return null;
    }

    // Zone mapping by mode
    public static int GetZone(GameMode mode, int floor)
    {
        switch (mode)
        {
            case GameMode.Short:
                if (floor <= 3) return 1;
                if (floor <= 6) return 2;
                if (floor <= 9) return 3;
                if (floor <= 11) return 4;
                return 5;
            case GameMode.Expedition:
                return Mathf.Clamp((floor - 1) / 5 + 1, 1, 4);
            default:
                return Mathf.Clamp((floor - 1) / 10 + 1, 1, 5);
        }
    }

    // Boss floor check by mode
    public static bool IsBossFloor(GameMode mode, int floor, int maxFloor)
    {
        switch (mode)
        {
            case GameMode.Short:
                return floor >= maxFloor;
            case GameMode.Expedition:
                return floor % 5 == 0;
            default:
                return floor % 10 == 0;
        }
    }

    public enum FloorType { Normal, Event, Elite, Rest, Boss }

    public static FloorType GetShortModeFloorType(int floor)
    {
        switch (floor)
        {
            case 1: return FloorType.Normal;
            case 2: return FloorType.Normal;
            case 3: return FloorType.Event;
            case 4: return FloorType.Elite;
            case 5: return FloorType.Elite;
            case 6: return FloorType.Rest;
            case 7: return FloorType.Normal;
            case 8: return FloorType.Normal;
            case 9: return FloorType.Event;
            case 10: return FloorType.Elite;
            case 11: return FloorType.Elite;
            case 12: return FloorType.Boss;
            default: return FloorType.Normal;
        }
    }
}
