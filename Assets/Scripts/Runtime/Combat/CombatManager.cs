using UnityEngine;
using System;
using System.Collections.Generic;

public class CombatManager : SingletonBase<CombatManager>
{
    [Header("Combat Settings")]
    public float turnDelay = 0.25f;
    public int baseDamage = 0;
    public float critMultiplier = 1.5f;
    public float critChance = 0.1f;

    private MonsterBase currentEnemy;
    private readonly List<string> combatLog = new List<string>();
    private bool isDefending;

    public enum CombatState
    {
        Idle,
        PlayerTurn,
        EnemyTurn,
        Animating,
        Victory,
        Defeat
    }

    public CombatState State { get; private set; } = CombatState.Idle;
    public event Action<CombatState> OnStateChanged;

    protected override void Awake()
    {
        base.Awake();
    }

    public void StartCombat(MonsterBase monster)
    {
        currentEnemy = monster;
        combatLog.Clear();
        isDefending = false;
        State = CombatState.PlayerTurn;
        NotifyStateChanged();
        EventBus.Emit(EventTypes.CombatStarted);

        if (monster != null && monster.data != null)
        {
            AddCombatLog($"Encountered {monster.data.monsterName}!");
        }
    }

    public void EndCombat(bool victory)
    {
        State = victory ? CombatState.Victory : CombatState.Defeat;
        NotifyStateChanged();
        EventBus.Emit(victory ? EventTypes.CombatVictory : EventTypes.CombatDefeat);
    }

    public void Attack()
    {
        if (State != CombatState.PlayerTurn || currentEnemy == null)
        {
            return;
        }

        var player = GameManager.Instance.Player;
        State = CombatState.Animating;
        NotifyStateChanged();

        int damage = Mathf.Max(1, player.attack - currentEnemy.defense + baseDamage);
        // 暴击率/倍率读玩家实际属性与全局配置, 否则器官/职业/遗产加的暴击全是死属性
        var cfg = ConfigManager.Instance?.GetGameConfig();
        float cc = player.critRate > 0f ? player.critRate : (cfg != null ? cfg.baseCritChance : critChance);
        float cm = cfg != null ? cfg.critMultiplier : critMultiplier;
        bool isCrit = UnityEngine.Random.value < cc;
        if (isCrit)
        {
            damage = Mathf.RoundToInt(damage * cm);
        }

        currentEnemy.TakeDamage(damage);
        // ★ 富文本战斗反馈: 暴击红字加粗放大 — 套装暴击 (兽性套装+30% 等) 在伤害数值上一眼可见
        if (isCrit)
            AddCombatLog($"<color=#ff5566><b>💥 暴击！造成 {damage} 点伤害</b></color>");
        else
            AddCombatLog($"造成 {damage} 点伤害");

        // ★ 吸血生效: 套装 (虫群协议 15%/虫巢之母 25%) + 器官被动 LifeSteal — 伤害按比例转化为回血
        if (player.lifesteal > 0f && damage > 0)
        {
            int heal = Mathf.Max(1, Mathf.RoundToInt(damage * player.lifesteal));
            int before = player.hp;
            player.hp = Mathf.Min(player.maxHp, player.hp + heal);
            int actual = player.hp - before;
            if (actual > 0)
                AddCombatLog($"<color=#80ffa0><b>🩸 吸血 +{actual}</b></color>");
            EventBus.Emit(EventTypes.PlayerStatsChanged);
        }

        if (currentEnemy.IsDead)
        {
            EndCombat(true);
            return;
        }

        State = CombatState.EnemyTurn;
        NotifyStateChanged();
        ExecuteEnemyTurn();
    }

    public void Defend()
    {
        if (State != CombatState.PlayerTurn)
        {
            return;
        }

        isDefending = true;
        State = CombatState.EnemyTurn;
        NotifyStateChanged();
        AddCombatLog("你进入防御姿态");
        ExecuteEnemyTurn();
    }

    public void Flee()
    {
        if (State != CombatState.PlayerTurn)
        {
            return;
        }

        float fleeChance = CalculateFleeChance();
        bool success = UnityEngine.Random.value < fleeChance;
        if (success)
        {
            AddCombatLog("成功脱离战斗");
            EndCombat(false);
            return;
        }

        AddCombatLog("逃跑失败");
        State = CombatState.EnemyTurn;
        NotifyStateChanged();
        ExecuteEnemyTurn();
    }

    private float CalculateFleeChance()
    {
        if (currentEnemy != null && currentEnemy.data != null && currentEnemy.data.isBoss)
        {
            return 0f;
        }
        var config = ConfigManager.Instance?.GetGameConfig();
        return config?.fleeBaseChance ?? 0.3f;
    }

    private void ExecuteEnemyTurn()
    {
        if (currentEnemy == null || currentEnemy.IsDead)
        {
            return;
        }

        // ★ 闪避生效: 套装闪避 (冷血猎手 25%/暗夜行者 30%/虚空主宰 35%) — 修复: 聚合函数存在但从未参与判定
        var p = GameManager.Instance.Player;
        if (p.dodgeRate > 0f && UnityEngine.Random.value < p.dodgeRate)
        {
            AddCombatLog("<color=#7fd4ff><b>💨 闪避！完全避开攻击</b></color>");
            isDefending = false;
            State = CombatState.PlayerTurn;
            NotifyStateChanged();
            return;
        }

        // 先计算基础伤害（不防御时的伤害）
        int rawDamage = Mathf.Max(1, currentEnemy.attack - GameManager.Instance.Player.defense);
        // 防御时伤害减半（向下取整，可能为 0），而非仅翻倍防御值后仍保留最小伤害 1
        int damage = isDefending ? Mathf.FloorToInt(rawDamage * 0.5f) : rawDamage;

        GameManager.Instance.Player.hp = Mathf.Max(0, GameManager.Instance.Player.hp - damage);
        AddCombatLog($"{currentEnemy.data.monsterName} 造成 {damage} 点伤害");
        EventBus.Emit(EventTypes.PlayerDamaged, damage);
        EventBus.Emit(EventTypes.PlayerStatsChanged);

        isDefending = false;
        if (GameManager.Instance.Player.hp <= 0)
        {
            AddCombatLog("你已倒下");
            EndCombat(false);
            return;
        }

        State = CombatState.PlayerTurn;
        NotifyStateChanged();
    }

    private void AddCombatLog(string message)
    {
        combatLog.Add(message);
        EventBus.Emit(EventTypes.CombatLogUpdated, message);
    }

    private void NotifyStateChanged()
    {
        OnStateChanged?.Invoke(State);
    }

    public MonsterBase GetCurrentEnemy() => currentEnemy;
    public List<string> GetCombatLog() => combatLog;

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (this == Instance)
        {
            OnStateChanged = null;
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (this == Instance)
        {
            OnStateChanged = null;
        }
    }
}
