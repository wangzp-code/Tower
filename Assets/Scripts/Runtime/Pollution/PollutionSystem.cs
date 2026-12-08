using UnityEngine;

public class PollutionSystem : SingletonBase<PollutionSystem>
{
    private bool isBurstMode;
    private string _lastTierLabel = "";

    protected override void Awake()
    {
        base.Awake();
    }

    public void ResetState()
    {
        isBurstMode = false;
        _lastTierLabel = "";
    }

    public void GainPollution(float amount)
    {
        var player = GameManager.Instance.Player;
        string oldTier = PollutionPassiveSystem.GetPollutionTier(player.pollution).label;

        player.pollution = Mathf.Clamp(player.pollution + amount, 0f, GetMaxPollution());

        if (player.pollution > player.maxPollutionReached)
            player.maxPollutionReached = player.pollution;

        EventBus.Emit(EventTypes.PollutionChanged, player.pollution);
        EventBus.Emit(EventTypes.PlayerStatsChanged);
        MetaProgressSystem.Instance?.OnPollution(Mathf.RoundToInt(player.pollution));
        CheckBurstMode();
        CheckTierTransition(oldTier, player.pollution);

        if (player.pollution >= GetMaxPollution())
        {
            OnPollutionMaxed();
        }
    }

    public void ReducePollution(float amount)
    {
        var player = GameManager.Instance.Player;
        string oldTier = PollutionPassiveSystem.GetPollutionTier(player.pollution).label;

        player.pollution = Mathf.Clamp(player.pollution - amount, 0f, GetMaxPollution());
        EventBus.Emit(EventTypes.PollutionChanged, player.pollution);
        EventBus.Emit(EventTypes.PlayerStatsChanged);
        CheckTierTransition(oldTier, player.pollution);

        // ★ 退出爆发用 config.pollutionThreshold - 10 的滞后值, 避免阈值附近抖动
        float exitThreshold = (ConfigManager.Instance?.GetGameConfig()?.pollutionThreshold ?? 70f) - 10f;
        if (isBurstMode && player.pollution < exitThreshold)
        {
            ExitBurstMode();
        }
    }

    /// <summary>直接设污染到目标值 (祭坛抉择/终极技清零等) — 统一入口, 触发所有副作用</summary>
    public void SetPollutionTo(float target)
    {
        var player = GameManager.Instance.Player;
        string oldTier = PollutionPassiveSystem.GetPollutionTier(player.pollution).label;
        player.pollution = Mathf.Clamp(target, 0f, GetMaxPollution());
        EventBus.Emit(EventTypes.PollutionChanged, player.pollution);
        EventBus.Emit(EventTypes.PlayerStatsChanged);
        CheckTierTransition(oldTier, player.pollution);
        CheckBurstMode();

        // ★ 退出爆发用 config.pollutionThreshold - 10 的滞后值
        float exitThreshold = (ConfigManager.Instance?.GetGameConfig()?.pollutionThreshold ?? 70f) - 10f;
        if (isBurstMode && player.pollution < exitThreshold)
        {
            ExitBurstMode();
        }
    }

    void CheckTierTransition(string oldTier, float newPollution)
    {
        var newInfo = PollutionPassiveSystem.GetPollutionTier(newPollution);
        if (oldTier != newInfo.label)
        {
            string powerMsg = "";
            if (newInfo.atkMult > 1f)
                powerMsg += $"攻击提升 {Mathf.RoundToInt((newInfo.atkMult - 1f) * 100)}%";
            if (newInfo.defMult < 1f)
                powerMsg += (powerMsg.Length > 0 ? " | " : "") + $"防御降低 {Mathf.RoundToInt((1f - newInfo.defMult) * 100)}%";

            string msg = $"<color=#{ColorUtility.ToHtmlStringRGB(newInfo.color)}>{newInfo.icon} 污染阶段: {newInfo.label}</color>";
            
            if (newInfo.label == "侵蚀")
                msg += " <color=#ffaa00>污染正在侵蚀你，也在强化你...</color>";
            else if (newInfo.label == "临界")
                msg += " <color=#ff6666>力量正在失控边缘爆发！</color>";
            else if (newInfo.label == "爆发")
                msg += " <color=#ff006e>你离失控更近了一步，但力量也更接近极限！</color>";

            if (powerMsg.Length > 0)
                msg += $" <color=#ffffff>[{powerMsg}]</color>";

            CompleteGameSystem.Instance?.AddCombatLog(msg);
            CanvasUIManager.Instance?.ShowFlashBanner($"{newInfo.icon} {newInfo.label} — {powerMsg}", newInfo.color, 2f);

            if (System.Array.IndexOf(new[] { "侵蚀", "临界", "爆发" }, newInfo.label) >=
                System.Array.IndexOf(new[] { "侵蚀", "临界", "爆发" }, oldTier))
                EventBus.Emit(EventTypes.PollutionTierUp);
            else
                EventBus.Emit(EventTypes.PollutionTierDown);
        }

        ShowPollutionRiskReward(newPollution);
    }

    void ShowPollutionRiskReward(float pollution)
    {
        bool isFirstRun = PlayerPrefs.GetInt("FirstRunComplete", 0) == 0;
        if (!isFirstRun) return;

        float[] thresholds = { 30f, 50f, 70f, 85f };
        string[] messages = {
            "污染30%: 小幅伤害加成开始显现",
            "污染50%: 伤害+15% | 防御-5%",
            "污染70%: 伤害+25% | 防御-10% | 即将进入爆发模式",
            "污染85%: 伤害+40% | 防御-20% | 极度危险！"
        };

        for (int i = 0; i < thresholds.Length; i++)
        {
            if (pollution >= thresholds[i] && pollution < thresholds[i] + 5)
            {
                bool shown = PlayerPrefs.GetInt($"PollutionHint_{i}", 0) == 1;
                if (!shown)
                {
                    PlayerPrefs.SetInt($"PollutionHint_{i}", 1);
                    PlayerPrefs.Save();
                    
                    Color hintColor = i < 2 ? new Color(0.5f, 0.9f, 0.5f) : 
                                      i < 3 ? new Color(0.9f, 0.8f, 0.3f) : 
                                      new Color(0.9f, 0.3f, 0.3f);
                    
                    CompleteGameSystem.Instance?.AddCombatLog($"<color=#{ColorUtility.ToHtmlStringRGB(hintColor)}>◆ 污染提示: {messages[i]}</color>");
                    // ★ 提示减法: 首局教学横幅已删 — 与常驻污染 tier 横幅(同档位触发)信息重复, 战斗日志保留
                }
            }
        }
    }

    float GetMaxPollution()
    {
        int evoLevel = CompleteGameSystem.Instance?.EvolutionLevel ?? 0;
        var player = GameManager.Instance?.Player;
        string evoClass = player?.selectedClass ?? "";
        if (evoClass == "titan" && evoLevel >= 4)
            return 110f;
        return 100f;
    }

    private void CheckBurstMode()
    {
        var player = GameManager.Instance.Player;
        // ★ ConfigManager 空引用 guard — 没初始化时直接跳过
        var config = ConfigManager.Instance?.GetGameConfig();
        if (config == null) return;

        if (!isBurstMode && player.pollution >= config.pollutionThreshold)
        {
            EnterBurstMode();
        }
    }

    private void EnterBurstMode()
    {
        isBurstMode = true;
        // ★ vNext 埋点: 爆发模式触发 — 看有多少玩家会进入高风险状态
        EventBus.Emit(EventTypes.PollutionBurst);
    }

    private void ExitBurstMode()
    {
        if (isBurstMode)
        {
            // ★ vNext 埋点: 爆发模式退出 — 追踪玩家是否靠污染减伤/祭坛清零逃出
            EventBus.Emit(EventTypes.PollutionExitBurst);
        }
        isBurstMode = false;
    }

    private void OnPollutionMaxed()
    {
        var player = GameManager.Instance.Player;

        // ★ vNext 埋点: 污染满格 — 核心漏斗节点 (有多少玩家是被污染搞死的)
        EventBus.Emit(EventTypes.PollutionMax, player.pollution);

        string oldTier = PollutionPassiveSystem.GetPollutionTier(player.pollution).label;

        if (player.collapseResistCharges > 0)
        {
            player.collapseResistCharges--;
            player.pollution = 70f;
        }
        else
        {
            player.hp = Mathf.Max(1, Mathf.RoundToInt(player.maxHp * 0.3f));
            player.pollution = 70f;
        }

        EventBus.Emit(EventTypes.PollutionChanged, player.pollution);
        EventBus.Emit(EventTypes.PlayerStatsChanged);

        // ★ 污染从满格被打到 70% —— 应触发阶段标签刷新 + 退出爆发状态
        CheckTierTransition(oldTier, player.pollution);
        ExitBurstMode();
    }

    public bool IsBurstModeActive()
    {
        return isBurstMode;
    }

    public void AddPollution(float amount)
    {
        GainPollution(amount);
    }

    public void RemovePollution(float amount)
    {
        ReducePollution(amount);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
    }
}
