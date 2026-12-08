using UnityEngine;
using System;
using System.Collections.Generic;

public class BossAIManager : SingletonBase<BossAIManager>
{
    private BossPhaseConfigEntry[] _phases;
    private int _currentPhaseIndex;
    private bool _isActive;
    private string _activeBossId;
    // rage trait 累积加成 —— 封顶 1.3f (最多叠加 3 次 +30% 攻击, 约等于原来 ×1.1 的 2.7 回合效果, 但稳定不爆炸)
    private float _rageMult = 1f;

    protected override void Awake()
    {
        base.Awake();
    }

    public void Initialize()
    {
        _phases = null;
        _currentPhaseIndex = 0;
        _isActive = false;
        _activeBossId = null;
        _rageMult = 1f;
    }

    public MonsterRuntime CreateZeroContainerBoss(int floor)
    {
        var phaseConfigs = DataConfigManager.Instance?.GetBossPhasesById("zero_container");
        if (phaseConfigs == null || phaseConfigs.Length == 0)
        {

            return null;
        }

        _phases = phaseConfigs;
        _currentPhaseIndex = 0;
        _isActive = true;
        _activeBossId = "zero_container";

        var phase1 = _phases[0];
        var curve = ModeFloorCurves.GetParams(GameManager.Instance.CurrentMode, floor, GameManager.Instance.CurrentStage);

        int baseHp = Mathf.RoundToInt(200 * curve.hpMult);
        int hp = Mathf.Max(100, baseHp);

        var boss = new MonsterRuntime
        {
            id = "zero_container",
            name = "零号容器",
            hp = hp,
            maxHp = hp,
            atk = phase1.atk,
            def = phase1.def,
            zone = 3,
            isBoss = true,
            traits = phase1.traits ?? new string[0],
            axes = new string[0],
            color = new Color(0.88f, 0.18f, 0.22f),
            possessBaseChance = 0.05f,
            phaseIndex = 1,
            _intent = null,
            _intentAtkBuff = 0f,
            _stunned = false,
            _netStunTurns = 0,
            _ambush = false,
            _elite = false,
            _possessWindowUsed = false,
            _breakWindowDone = false
        };

        return boss;
    }

    public bool IsActiveBoss() => _isActive;
    public string ActiveBossId => _activeBossId;
    public int CurrentPhase => _currentPhaseIndex + 1;
    public int TotalPhases => _phases?.Length ?? 0;

    public BossPhaseConfigEntry GetCurrentPhaseConfig()
    {
        if (_phases == null || _currentPhaseIndex >= _phases.Length) return null;
        return _phases[_currentPhaseIndex];
    }

    public bool CheckPhaseTransition(MonsterRuntime boss)
    {
        if (!_isActive || _phases == null || boss == null) return false;
        // ★ maxHp 除零 guard — 未初始化或异常状态下 boss.maxHp 可能为 0
        if (boss.maxHp <= 0) return false;

        int nextPhaseIdx = _currentPhaseIndex + 1;
        if (nextPhaseIdx >= _phases.Length) return false;

        var nextPhase = _phases[nextPhaseIdx];
        float hpRatio = (float)boss.hp / boss.maxHp;

        if (hpRatio <= nextPhase.hpPercent)
        {
            _currentPhaseIndex = nextPhaseIdx;
            ApplyPhaseStats(boss, nextPhase);
            return true;
        }

        return false;
    }

    void ApplyPhaseStats(MonsterRuntime boss, BossPhaseConfigEntry phase)
    {
        boss.atk = phase.atk;
        boss.def = phase.def;
        boss.traits = phase.traits ?? boss.traits;
        boss.phaseIndex = _currentPhaseIndex + 1;

        CompleteGameSystem.Instance?.AddCombatLog($"<color=#a040f0>--- 阶段 {boss.phaseIndex} ---</color>");
        if (!string.IsNullOrEmpty(phase.dialogue))
        {
            CompleteGameSystem.Instance?.AddCombatLog($"<color=#c8a0ff>「{phase.dialogue}」</color>");
        }

        EventBus.Emit(EventTypes.BossPhaseChange);
    }

    public string GetBossSkillAction(MonsterRuntime boss)
    {
        if (!_isActive || _phases == null) return "attack";

        var phase = GetCurrentPhaseConfig();
        if (phase == null || phase.skills == null || phase.skills.Length == 0) return "attack";

        int roll = UnityEngine.Random.Range(0, phase.skills.Length);
        return phase.skills[roll];
    }

    public int ExecuteBossSkill(string skillName, MonsterRuntime boss, GameManager.PlayerData player)
    {
        if (boss == null || player == null) return 0;

        switch (skillName)
        {
            case "attack":
                return -1;

            case "corrupt":
                float pollGain = 8 + _currentPhaseIndex * 4;
                PollutionSystem.Instance?.GainPollution(pollGain);
                CompleteGameSystem.Instance?.AddCombatLog($"<color=#9900ff>辐 零号容器释放腐蚀波！污染+{pollGain}</color>");
                // ★ 返回 -2 表示纯 debuff-only 技能 —— CompleteGameSystem 应跳过防御回合, 直接结算污染
                return -2;

            case "devour":
                int devourDmgRaw = Mathf.RoundToInt(boss.atk * 1.5f);
                // ★ 加上防御计算 —— devour 不是即死技能, 玩家防御/铁壁 trait/共鸣护盾应生效
                int def = player.defense;
                int devourDmg = Mathf.Max(1, devourDmgRaw - def);
                int devourHeal = Mathf.RoundToInt(devourDmg * 0.5f);
                player.hp = Mathf.Max(0, player.hp - devourDmg);
                boss.hp = Mathf.Min(boss.maxHp, boss.hp + devourHeal);
                CompleteGameSystem.Instance?.AddCombatLog($"<color=#ff006e>巨 吞噬！对你造成 {devourDmg} 伤害({devourDmgRaw} 原伤-{def}防)并恢复 {devourHeal} HP</color>");
                return devourDmg;

            case "nova":
                int novaDmgRaw = Mathf.RoundToInt(boss.atk * 2f);
                int novaDef = player.defense;
                int novaDmg = Mathf.Max(1, novaDmgRaw - novaDef);
                float novaPoll = 15;
                player.hp = Mathf.Max(0, player.hp - novaDmg);
                PollutionSystem.Instance?.GainPollution(novaPoll);
                CompleteGameSystem.Instance?.AddCombatLog($"<color=#ff3300>怒 虚空爆发！{novaDmg}伤害({novaDmgRaw} 原伤-{novaDef}防) + 污染+{novaPoll}</color>");
                return novaDmg;

            default:
                return -1;
        }
    }

    public void ApplyTraitEffects(MonsterRuntime boss)
    {
        if (boss == null || boss.traits == null) return;

        foreach (var trait in boss.traits)
        {
            switch (trait)
            {
                case "regen":
                    int regen = Mathf.RoundToInt(boss.maxHp * 0.03f);
                    boss.hp = Mathf.Min(boss.maxHp, boss.hp + regen);
                    if (regen > 0)
                        CompleteGameSystem.Instance?.AddCombatLog($"<color=#00ff88>♻ 再生 +{regen}HP</color>");
                    break;

                case "rage":
                    float hpRatio = (float)boss.hp / boss.maxHp;
                    if (hpRatio < 0.3f)
                    {
                        // ★ rage 累积加成封顶 —— 每回合 +10%, 但最多叠 3 次 (×1.3)。原逻辑 ×1.1 无上限, 10 回合后 atk ×2.6 硬锁死
                        float nextMult = Mathf.Min(_rageMult + 0.1f, 1.3f);
                        if (nextMult > _rageMult)
                        {
                            int delta = Mathf.RoundToInt(boss.atk * (nextMult / _rageMult - 1f));
                            boss.atk = Mathf.Max(1, boss.atk + delta);

                            // ★ vNext 埋点: Rage 叠层 & 封顶触发 — 看平衡 (多少 Boss 在 30% 血以下叠 rage、多少触发封顶)
                            EventBus.Emit(EventTypes.BossRageStack, _activeBossId, nextMult);
                            if (nextMult >= 1.3f)
                                EventBus.Emit(EventTypes.BossRageCap, _activeBossId, nextMult);

                            _rageMult = nextMult;
                        }
                    }
                    break;

                case "lifesteal":
                    break;
            }
        }
    }

    public void OnBossDefeated()
    {
        if (!_isActive) return;
        _isActive = false;
        EventBus.Emit(EventTypes.BossDefeat);
        var p = GameManager.Instance?.Player;
        if (p != null) p.bossKillsThisRun++;  // 结算评级统计 — Boss 击杀
        AudioManager.Instance?.StopBossBGM();  // ★ Boss 战结束切回战斗曲目

        // ★ 清理所有状态 —— 下一局如果未显式 Initialize, 残留的 _phases/_currentPhaseIndex 会导致阶段判断错乱
        Reset();
    }

    public void Reset()
    {
        _isActive = false;
        _activeBossId = null;
        _phases = null;
        _currentPhaseIndex = 0;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        _phases = null;
        _activeBossId = null;
        _isActive = false;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
    }
}
