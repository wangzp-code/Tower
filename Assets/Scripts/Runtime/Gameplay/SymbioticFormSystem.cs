using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 共生双形态系统 — 主形态 + 副形态同时在场
/// 协同攻击: 主形态攻击时, 副形态追加一次伤害 (ComboSystem 复用)
/// 形态链: 主形态 HP 低于 20% 时, 副形态自动替死 (消耗副形态)
/// 副形态死亡: 本局永久失去, 但不会 Game Over
/// </summary>
public class SymbioticFormSystem : MonoBehaviour
{
    public static SymbioticFormSystem Instance { get; private set; }

    [Header("配置")]
    public float subFormHPMult = 0.5f;      // 副形态 HP = 主形态 * 0.5
    public float subFormAtkMult = 0.7f;     // 副形态 ATK = 主形态 * 0.7
    public float synergyBonus = 1.3f;        // 协同攻击伤害加成 x1.3
    public float chainThreshold = 0.2f;      // 形态链触发阈值 20%
    public float pollCostPerTurn = 2f;       // 共生每回合污染 +2

    // 运行时状态
    bool _active;
    bool _combatStarted;
    int _subFormHp, _subFormMaxHp;
    int _subFormAtk;
    string _subFormId;
    bool _subFormAlive;

    // UI 引用
    RectTransform _subCard;
    Text _subNameTxt, _subHpTxt, _subAtkTxt;
    Image _subHpBar;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        gameObject.name = "SymbioticFormSystem";
        DontDestroyOnLoad(gameObject);
    }

    // ————————————————————————————————————————
    /// <summary>进入战斗时检查: 是否有多余卡槽可设为副形态</summary>

    /// <summary>设置副形态 — 由 FormDeckBuilder 在卡组确认后调用</summary>
    public void SetSubForm(string formId)
    {
        if (string.IsNullOrEmpty(formId)) return;
        var player = GameManager.Instance.Player;
        if (player == null) return;
        // 必须是非 human 非 dead 的 ownedForm
        if (!player.ownedForms.Contains(formId)) return;
        int idx = player.ownedForms.IndexOf(formId);
        if (idx < 0 || (idx < player.deadForms.Count && player.deadForms[idx])) return;
        _subFormId = formId;
        _active = true;
    }

    public bool TryEnterCombat()
    {
        var player = GameManager.Instance.Player;
        if (player == null) return false;
        if (player.ownedForms == null || player.ownedForms.Count < 2) return false;
        if (player.formSlots <= 1) return false;

        // 找到非当前形态、非 human 的第一个作为副形态
        foreach (var formId in player.ownedForms)
        {
            if (formId == player.currentFormId) continue;
            if (formId == "human") continue;
            _subFormId = formId;
            var displayName = CompleteGameSystem.Instance?.GetDisplayName(formId) ?? formId;

            // 简化估算: 副形态属性按当前形态比例
            _subFormMaxHp = Mathf.RoundToInt(player.maxHp * subFormHPMult);
            _subFormHp = _subFormMaxHp;
            _subFormAtk = Mathf.RoundToInt(player.attack * subFormAtkMult);

            _subFormAlive = true;
            _active = true;
            _combatStarted = true;

            CompleteGameSystem.Instance?.AddCombatLog($"[虫] 共生形态激活: {displayName} (HP:{_subFormHp} ATK:{_subFormAtk})");CanvasUIManager.Instance?.ShowFlashBanner($"[虫] {displayName} 与你共生", new Color(0.3f, 0.8f, 0.7f), 1.5f);

            // 共生每回合污染消耗
            PollutionSystem.Instance?.GainPollution(pollCostPerTurn);

            return true;
        }
        return false;
    }

    /// <summary>协同攻击 — 玩家攻击敌人后调这个, 副形态追加伤害</summary>
    public int DealSynergyDamage(CompleteGameSystem gs)
    {
        if (!_active || !_subFormAlive) return 0;
        var target = gs.CurrentEnemy;
        if (target == null || target.hp <= 0) return 0;

        int dmg = Mathf.RoundToInt(_subFormAtk * synergyBonus);
        dmg = Mathf.Max(1, dmg - target.def);
        target.hp = Mathf.Max(0, target.hp - dmg);

        var displayName = gs.GetDisplayName(_subFormId);
        gs.AddCombatLog($"<color=#00ffd0> 协同攻击 · {displayName}追加 {dmg} 伤害</color>");

        // 每回合污染递增
        PollutionSystem.Instance?.GainPollution(pollCostPerTurn);

        return dmg;
    }

    /// <summary>形态链 — 玩家即将死亡时调用, 副形态替死</summary>
    public bool TryFormChain(CompleteGameSystem gs)
    {
        if (!_active || !_subFormAlive) return false;
        var player = GameManager.Instance.Player;
        if (player == null) return false;
        float hr = player.hp / Mathf.Max(1, player.maxHp);
        if (hr > chainThreshold) return false; // 阈值以上不触发

        // 副形态消耗, 恢复玩家 HP
        _subFormAlive = false;
        _subFormHp = 0;
        int saved = Mathf.RoundToInt(player.maxHp * 0.4f);
        player.hp = saved;

        var displayName = gs.GetDisplayName(_subFormId);
        gs.AddCombatLog($"<color=#ffcc00>形态链！{displayName}替死, HP恢复到 {saved}</color>");CanvasUIManager.Instance?.ShowFlashBanner("形态链启动！", new Color(0.9f, 0.8f, 0.3f), 1.5f);

        return true;
    }

    /// <summary>玩家受击后, 副形态分担一部分伤害</summary>
    public int ShareDamage(int incomingDmg)
    {
        if (!_active || !_subFormAlive) return 0;
        int share = Mathf.Min(incomingDmg / 2, _subFormHp);
        if (share > 0)
        {
            _subFormHp -= share;
            if (_subFormHp <= 0)
            {
                _subFormAlive = false;
                var gs = CompleteGameSystem.Instance;
                gs?.AddCombatLog($"<color=#ff006e>[快攻] 共生形态阵亡...</color>");
            }
        }
        return incomingDmg - share; // 返回给玩家的实际伤害
    }

    public void EndCombat()
    {
        _active = false;
        _combatStarted = false;
        // 彻底清理 UI 面板 — 否则面板永远留着!
        if (_subCard != null)
        {
            Destroy(_subCard.gameObject);
            _subCard = null;
        }
        _subNameTxt = null;
        _subHpTxt = null;
    }

    // ————————————————————————————————————————
    public bool IsActive => _active;
    public bool IsSubAlive => _subFormAlive;
    public string SubFormId => _subFormId;
    public int SubFormHp => _subFormHp;
    public int SubFormMaxHp => _subFormMaxHp;

    // ————————————————————————————————————————
    void Update()
    {
        if (!_active || !_combatStarted) return;
        // 已禁用副形态浮动属性面板 (曾出现"看门犬 HP:xx/xx ATK:xx"遮挡界面)
        // if (_subCard == null) TryBuildUI();
    }

    void TryBuildUI()
    {
        // 挂到 CanvasUIManager 的战斗面板 — 对齐布局体系, 不会乱跑
        var combatRoot = CanvasUIManager.Instance != null ? CanvasUIManager.Instance.CombatPanelRoot : null;
        if (combatRoot == null) return;

        var go = new GameObject("SubFormCard", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(combatRoot, false);
        _subCard = go.GetComponent<RectTransform>();

        // 宿主/敌人卡区域在 anchor (0, 0.54)-(1, 0.90)
        // VS 标签在中间 (0.47, 0.45)-(0.53, 0.55)
        // 共生面板放在 VS 正下方, cards 区域中下部
        _subCard.anchorMin = new Vector2(0.44f, 0.42f);
        _subCard.anchorMax = new Vector2(0.56f, 0.48f);
        _subCard.pivot = new Vector2(0.5f, 0.5f);
        _subCard.offsetMin = new Vector2(0, 0);
        _subCard.offsetMax = new Vector2(0, 0);
        go.GetComponent<Image>().color = new Color(0.05f, 0.1f, 0.1f, 0.9f);

        var font = ThemeUIFonts.Get();

        // Name — 共生形态名 (上半)
        var nm = new GameObject("Name", typeof(RectTransform), typeof(Text));
        nm.transform.SetParent(_subCard, false);
        var nmRT = nm.GetComponent<RectTransform>();
        nmRT.anchorMin = new Vector2(0, 0.5f); nmRT.anchorMax = new Vector2(1, 1);
        nmRT.offsetMin = Vector2.zero; nmRT.offsetMax = Vector2.zero;
        _subNameTxt = nm.GetComponent<Text>();
        _subNameTxt.font = font; _subNameTxt.fontSize = 10;
        _subNameTxt.color = new Color(0.7f, 1f, 0.9f);
        _subNameTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
        _subNameTxt.verticalOverflow = VerticalWrapMode.Truncate;
        _subNameTxt.resizeTextForBestFit = true;
        _subNameTxt.resizeTextMinSize = 7; _subNameTxt.resizeTextMaxSize = 10;
        _subNameTxt.alignment = TextAnchor.MiddleCenter;

        // HP · ATK — 下半
        var hp = new GameObject("生", typeof(RectTransform), typeof(Text));
        hp.transform.SetParent(_subCard, false);
        var hpRT = hp.GetComponent<RectTransform>();
        hpRT.anchorMin = new Vector2(0, 0); hpRT.anchorMax = new Vector2(1, 0.5f);
        hpRT.offsetMin = Vector2.zero; hpRT.offsetMax = Vector2.zero;
        _subHpTxt = hp.GetComponent<Text>();
        _subHpTxt.font = font; _subHpTxt.fontSize = 9;
        _subHpTxt.color = Color.white;
        _subHpTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
        _subHpTxt.verticalOverflow = VerticalWrapMode.Truncate;
        _subHpTxt.resizeTextForBestFit = true;
        _subHpTxt.resizeTextMinSize = 7; _subHpTxt.resizeTextMaxSize = 9;
        _subHpTxt.alignment = TextAnchor.MiddleCenter;

        StartCoroutine(UpdateUI());
    }

    IEnumerator UpdateUI()
    {
        while (_active && _subCard != null)
        {
            if (_subNameTxt != null)
            {
                var gs = CompleteGameSystem.Instance;
                _subNameTxt.text = gs != null ? gs.GetDisplayName(_subFormId) : _subFormId;
            }
            if (_subHpTxt != null)
            {
                _subHpTxt.text = _subFormAlive ? $"HP {_subFormHp}/{_subFormMaxHp} · ATK {_subFormAtk}" : "[快攻] 阵亡";
                _subHpTxt.color = _subFormAlive ? Color.white : new Color(0.6f, 0.3f, 0.3f);
            }
            yield return new WaitForSeconds(0.3f);
        }
        if (_subCard != null) Destroy(_subCard.gameObject);
        _subCard = null;
    }
}
