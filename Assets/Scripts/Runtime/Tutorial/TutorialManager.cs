using UnityEngine;
using System.Collections.Generic;

public class TutorialManager : SingletonBase<TutorialManager>
{
    private List<CompleteGameSystem.TutorialStep> tutorialSteps = new List<CompleteGameSystem.TutorialStep>();
    private int currentStepIndex = 0;
    private bool isTutorialActive = false;
    private bool isTutorialCompleted = false;
    private int currentStage = 0;
    private bool isForceTutorial = true;

    private int _attackCount;
    private int _possessCount;
    private int _defendCount;
    private int _killCount;
    private int _maxComboShown;
    private bool _evolutionHintShown;
    private bool _defendHintShown;
    private bool _pollutionHintShown;
    private bool _comboHintShown;
    private readonly Dictionary<string, float> _hintCooldowns = new Dictionary<string, float>();

    public delegate void TutorialStepChanged(CompleteGameSystem.TutorialStep step);
    public event TutorialStepChanged OnTutorialStepChanged;

    public delegate void TutorialCompleted();
    public event TutorialCompleted OnTutorialCompleted;

    public delegate void TutorialStageUp(int stage);
    public event TutorialStageUp OnTutorialStageUp;

    private void Awake()
    {
        base.Awake();
        InitializeTutorialSteps();
        EventBus.Register<float>(EventTypes.PollutionChanged, OnPollutionChangedEvent);
    }

    private void OnPollutionChangedEvent(float pollution)
    {
        OnPollutionChanged(pollution);
    }

    private void InitializeTutorialSteps()
    {
        // 与 CompleteGameSystem.AllTutorialSteps 保持一致
        // S0 觉醒 — F1 移动+攻击
        AddStep("move", "探索", "点击方向键或滑动屏幕移动\n周围区域会逐渐显露",
            "移", CompleteGameSystem.TutorialType.Info, CompleteGameSystem.TutorialAction.None, 0, true, "");

        AddStep("attack", "战斗", "遭遇怪物 → 点击攻击按钮开战",
            "战", CompleteGameSystem.TutorialType.Action, CompleteGameSystem.TutorialAction.Attack, 0, true, "");

        // S1 战术基础 — F2 附身+QTE+防御+逃跑
        AddStep("possess", "附身", "击败虚弱怪物可附身\n目标 HP<50% 时出现意识裂隙",
            "附", CompleteGameSystem.TutorialType.Action, CompleteGameSystem.TutorialAction.Possess, 1, true, "");

        AddStep("qte", "神经同步", "神经连接：拖拽节点复刻神经通路\nPerfect 永久获得这只怪物的身体蓝图",
            "同", CompleteGameSystem.TutorialType.Info, CompleteGameSystem.TutorialAction.None, 1, true, "");

        AddStep("defend", "防御", "防御 = 减半伤害 + 回少量 HP\n面对强敌时善用",
            "防", CompleteGameSystem.TutorialType.Action, CompleteGameSystem.TutorialAction.Defend, 1, false, "");

        AddStep("flee", "逃跑", "打不过？逃跑保全实力\n但会额外积累污染",
            "逃", CompleteGameSystem.TutorialType.Info, CompleteGameSystem.TutorialAction.None, 1, false, "");

        // S2 拼装系统 — F3 拆组件+宿主槽+查看
        AddStep("organSelect", "拆组件", "从刚附身的怪物身上\n选择 1-2 个组件装入宿主槽",
            "拆", CompleteGameSystem.TutorialType.Info, CompleteGameSystem.TutorialAction.None, 2, true, "");

        AddStep("bodySlots", "宿主槽", "你有 5 个宿主槽：\n头 / 躯干 / 左臂 / 右臂 / 腿\n每个槽装一个组件",
            "槽", CompleteGameSystem.TutorialType.Info, CompleteGameSystem.TutorialAction.None, 2, true, "");

        AddStep("inspect", "查看", "长按地图怪物可查看属性\n血量/攻击/防御力一目了然",
            "查", CompleteGameSystem.TutorialType.Info, CompleteGameSystem.TutorialAction.None, 2, false, "");

        // S3 Combo + 污染 + 进化 — F4
        AddStep("combo", "Combo", "相同 ComboTag 组件同时装入\n触发强力 Combo！",
            "组", CompleteGameSystem.TutorialType.Info, CompleteGameSystem.TutorialAction.None, 3, true, "");

        AddStep("pollutionIntro", "污染", "附身和拼装会积累污染\n≥30%组件开始抖动\n≥90%强制融合重组",
            "污", CompleteGameSystem.TutorialType.Info, CompleteGameSystem.TutorialAction.None, 3, true, "");

        AddStep("evolution", "进化点", "菜单 → 进化 消耗 EP 强化能力",
            "进", CompleteGameSystem.TutorialType.Info, CompleteGameSystem.TutorialAction.Blessing, 3, false, "");

        // S4 高级系统 — F5+ 终极/锚定/商店/签名 (分楼层触发)
        AddStep("ultimate", "终极技能", "右下技能球：危急时使用",
            "极", CompleteGameSystem.TutorialType.Info, CompleteGameSystem.TutorialAction.None, 4, false, "");

        AddStep("anchor", "记忆锚定", "祭坛可固化记忆\n死亡回到锚定楼层",
            "锚", CompleteGameSystem.TutorialType.Info, CompleteGameSystem.TutorialAction.None, 4, false, "");

        AddStep("shop", "残雪商店", "消耗 EP 购买补给和强化",
            "店", CompleteGameSystem.TutorialType.Info, CompleteGameSystem.TutorialAction.None, 4, false, "");

        AddStep("signature", "楼层签名", "每层有特殊规则\n注意状态栏的签名提示",
            "签", CompleteGameSystem.TutorialType.Info, CompleteGameSystem.TutorialAction.None, 4, false, "");
    }

    private void AddStep(string id, string title, string desc, string icon,
        CompleteGameSystem.TutorialType type, CompleteGameSystem.TutorialAction action, int stage, bool required, string btnText)
    {
        tutorialSteps.Add(new CompleteGameSystem.TutorialStep
        {
            id = id, title = title, desc = desc, icon = icon,
            type = type, actionType = action, stage = stage,
            required = required, nextButtonText = btnText
        });
    }

    public void StartTutorial()
    {
        if (isTutorialCompleted) return;
        isTutorialActive = true;
        currentStepIndex = 0;
        currentStage = 0;
        _coreLoopDemoPlayed = false;   // ★ 新教学局允许重新演示核心循环
        ShowStepAsToast(GetCurrentStep());
    }

    private bool _coreLoopDemoPlayed;

    /// <summary>
    /// ★ 教学局核心循环演示 — 教学犬附身拼装完成时同步讲解.
    /// 补上认知断层: 附身(S1/F2)与拼装(S2/F3)、Combo 解释(S3/F4)分处三个阶段,
    /// 玩家在 F2 首次拼装并触发 Combo 时不知其所以然 — 在爽点发生的当下完成因果链讲解.
    /// 串行 ShowContextHint, 不阻塞游戏节奏.
    /// </summary>
    public void PlayCoreLoopDemo(int organCount, int newComboCount, string firstComboName)
    {
        if (_coreLoopDemoPlayed) return;
        _coreLoopDemoPlayed = true;
        StartCoroutine(CoreLoopDemoCo(organCount, newComboCount, firstComboName));
    }

    private System.Collections.IEnumerator CoreLoopDemoCo(int organCount, int newComboCount, string firstComboName)
    {
        yield return new WaitForSeconds(0.4f);
        ShowContextHint($"✦ {organCount} 个器官已装入宿主槽 — 这就是「拼装」", 2.2f);
        yield return new WaitForSeconds(2.4f);
        if (newComboCount > 0)
            ShowContextHint($"★ 相同标签组件共振 → Combo「{firstComboName}」爆发！", 2.4f);
        else
            ShowContextHint("★ 装入相同标签的组件可触发 Combo", 2.4f);
        yield return new WaitForSeconds(2.6f);
        ShowContextHint("◆ 核心循环：击杀 → 附身 → 拼装 → 变强", 2.6f);
    }

    public void NotifyTutorialShown(int stage, string stepId)
    {
        if (isTutorialCompleted) return;
        isTutorialActive = true;
        if (stage > currentStage) currentStage = stage;
        int idx = tutorialSteps.FindIndex(s => s.id == stepId);
        if (idx >= 0 && idx > currentStepIndex) currentStepIndex = idx;
    }

    public void NotifyStageAdvanced(int stage)
    {
        if (stage > currentStage)
        {
            currentStage = stage;
            if (isTutorialActive)
                OnTutorialStageUp?.Invoke(currentStage);
        }
    }

    public void NotifyTutorialDismissed()
    {
        if (!isTutorialActive && isTutorialCompleted) return;
        isTutorialActive = false;
    }

    public void NotifyTutorialCompleted()
    {
        isTutorialActive = false;
        isTutorialCompleted = true;
        OnTutorialCompleted?.Invoke();
        SaveTutorialProgress();
    }

    public void ShowTutorialToast(CompleteGameSystem.TutorialStep step)
    {
        if (step == null || isTutorialCompleted) return;
        isTutorialActive = true;
        
        string message = $"【{step.title}】{step.desc.Replace("\n", " ")}";
        ShowContextHint(message, 3f);
        
        // 显示按钮引导
        ShowButtonGuide(step);
        
        OnTutorialStepChanged?.Invoke(step);
    }
    
    private void ShowButtonGuide(CompleteGameSystem.TutorialStep step)
    {
        if (step == null) return;
        
        // 映射步骤到按钮
        string buttonId = GetButtonIdForStep(step.id);
        if (string.IsNullOrEmpty(buttonId)) return;
        
        string guideMessage = GetGuideMessageForStep(step);
        
        // 通过事件触发UI引导
        EventBus.Emit(EventTypes.ShowButtonGuide, buttonId, guideMessage);
    }
    
    private string GetButtonIdForStep(string stepId)
    {
        switch (stepId)
        {
            case "move": return "dpad";
            case "attack": return "attack";
            case "possess": return "possess";
            case "qte": return null;  // QTE 是全屏事件，不需要手势
            // BioAssembly 新步骤
            case "organSelect": return null;  // 弹窗中央
            case "bodySlots": return "bio-slot-row";
            case "combo": return "bio-combo-bar";
            case "defend": return "defend";
            case "flee": return "btn-flee-bottom";
            case "inspect": return null;
            case "anchor": return "anchor-bar";
            case "pollutionIntro": return "pol-badge";
            case "evolution": return "evolution";
            case "ultimate": return "btn-ultimate";
            // ★ 批次10: shop 映射到菜单商店入口, 不是存档按钮
            case "shop": return "btn-menu-icon";
            case "signature": return "menu";
            default: return null;
        }
    }
    
    private string GetGuideMessageForStep(CompleteGameSystem.TutorialStep step)
    {
        switch (step.id)
        {
            case "move":
                return "使用方向键移动探索";
            case "attack":
                return "点击此处进行攻击";
            case "possess":
                return "虚弱时可附身获取新身体蓝图";
            case "qte":
                return "神经连接：拖拽节点复刻通路！";
            // BioAssembly 新引导语
            case "organSelect":
                return "从怪物身上拆 1-2 个器官";
            case "bodySlots":
                return "5 个宿主槽：选好器官装进去";
            case "combo":
                return "★ Combo 触发！相同标签有加成";
            case "defend":
                return "防御可减半伤害+回HP";
            case "flee":
                return "打不过？逃跑保全实力";
            case "anchor":
                return "点击锚点栏查看记忆锚定";
            case "pollutionIntro":
                return "污染≥30%器官开始抖动";
            case "evolution":
                return "菜单中可打开进化系统";
            case "ultimate":
                return "危急时使用终极技能";
            case "shop":
                return "菜单里打开残雪商店, 用EP补给强化";
            default:
                return step.title;
        }
    }

    private void ShowStepAsToast(CompleteGameSystem.TutorialStep step)
    {
        if (step == null || isTutorialCompleted) return;
        
        string message = $"【{step.title}】{step.desc.Replace("\n", " ")}";
        ShowContextHint(message, 3f);
        ShowButtonGuide(step); // 补齐: 也触发  手势
        OnTutorialStepChanged?.Invoke(step);
    }

    public void AdvanceToNextStep()
    {
        if (!isTutorialActive) return;

        CompleteGameSystem.TutorialStep currentStep = GetCurrentStep();
        if (currentStep != null && currentStep.required)
        {
            int nextStage = currentStep.stage + 1;
            if (nextStage > currentStage)
            {
                currentStage = nextStage;
                OnTutorialStageUp?.Invoke(currentStage);
                AnnounceStageUp(currentStage);
            }
        }

        currentStepIndex++;

        if (currentStepIndex >= tutorialSteps.Count)
        {
            CompleteTutorial();
        }
        else
        {
            ShowStepAsToast(GetCurrentStep());
        }
    }

    public void AdvanceToStep(string stepId)
    {
        int idx = tutorialSteps.FindIndex(s => s.id == stepId);
        if (idx < 0) return;
        if (idx <= currentStepIndex) return;

        int targetStage = tutorialSteps[idx].stage;
        if (targetStage > currentStage)
        {
            currentStage = targetStage;
            OnTutorialStageUp?.Invoke(currentStage);
        }
        currentStepIndex = idx;
        ShowStepAsToast(GetCurrentStep());
    }

    private void AnnounceStageUp(int stage)
    {
        string[] stageMessages = {
            "",
            "✓ 觉醒完成 — 尝试附身获取新身体蓝图",
            "✓ 附身完成 — 拆器官装身体槽 + 触发 Combo",
            "✓ 拼装完成 — 警惕污染, 进化强化",
            "✓ 成长完成 — 全系统已开放"
        };
        if (stage > 0 && stage < stageMessages.Length)
            ShowContextHint(stageMessages[stage], 2.5f);
    }

    public void SkipTutorial()
    {
        CompleteTutorial();
    }

    private void CompleteTutorial()
    {
        isTutorialActive = false;
        isTutorialCompleted = true;
        OnTutorialCompleted?.Invoke();
        SaveTutorialProgress();
        ShowContextHint("✓ 新手引导完成！", 3f);
    }

    public CompleteGameSystem.TutorialStep GetCurrentStep()
    {
        if (currentStepIndex >= 0 && currentStepIndex < tutorialSteps.Count)
            return tutorialSteps[currentStepIndex];
        return null;
    }

    public void HandleAction(CompleteGameSystem.TutorialAction action)
    {
        if (!isTutorialActive) return;

        CompleteGameSystem.TutorialStep currentStep = GetCurrentStep();
        if (currentStep != null && currentStep.type == CompleteGameSystem.TutorialType.Action)
        {
            if (currentStep.actionType == action)
                AdvanceToNextStep();
        }
    }

    public void RecordAction(CompleteGameSystem.TutorialAction action)
    {
        switch (action)
        {
            case CompleteGameSystem.TutorialAction.Attack: _attackCount++; break;
            case CompleteGameSystem.TutorialAction.Possess: _possessCount++; break;
            case CompleteGameSystem.TutorialAction.Defend: _defendCount++; break;
        }

        if (isTutorialActive || isTutorialCompleted)
            CheckActionHint(action);
    }

    public void RecordKill()
    {
        _killCount++;
    }

    public void RecordCombo(int combo)
    {
        if (combo > _maxComboShown && combo >= 3)
        {
            _maxComboShown = combo;
            if (isTutorialActive || isTutorialCompleted)
                ShowContextHint($"连击 {combo}！继续保持！", 1.5f);
        }
    }

    public void OnFloorEnter(int floor)
    {
        if (isTutorialCompleted) return;

        // 渐进式：只在"本层首次进入"时触发特定引导
        // Stage 推进统一由 CompleteGameSystem.OnFloorEnter 负责
        // 这里只做具体引导步骤的触发

        // F4 首次 Combo/污染 — 污染引导已在 OnPollutionChanged 处理
        // F5 全系统解锁引导 — 由 CompleteGameSystem.OnFloorEnter 统一触发

        if (floor >= 4 && !_comboHintShown)
        {
            _comboHintShown = true;
            // Combo 引导由首次触发时自动弹出
        }
    }

    public void OnEvolutionPointsGained(int totalEp)
    {
        if (!_evolutionHintShown && totalEp >= 20)
        {
            _evolutionHintShown = true;
            if (isTutorialActive && currentStage < 3)
            {
                AdvanceToStep("evolution");
            }
        }
    }

    public void OnPollutionChanged(float pollution)
    {
        // 首次污染 ≥30% — 触发污染核心引导 + 升级到 stage 3
        if (!_pollutionHintShown && pollution >= 30f)
        {
            _pollutionHintShown = true;
            if (isTutorialActive && currentStage < 3)
            {
                currentStage = 3;
                OnTutorialStageUp?.Invoke(currentStage);
            }
            // 通过 CompleteGameSystem 教程系统触发 BioAssembly 污染引导
            CompleteGameSystem.Instance?.CheckTutorial("firstPollution30");
            ShowContextHint("污染 30%！器官开始抖动\n注意控制污染以免失控", 3f);
        }
        else if (!_pollutionHintShown && pollution >= 50f)
        {
            // 旧 hint（保留给非教程场景）
            ShowContextHint("污染警告！注意控制腐蚀值", 3f);
        }
    }

    public void ShowContextHint(string message, float duration = 2f)
    {
        if (string.IsNullOrEmpty(message)) return;
        if (_hintCooldowns.TryGetValue(message, out float lastTime) && Time.time < lastTime)
            return;
        _hintCooldowns[message] = Time.time + 10f;
        EventBus.Emit(EventTypes.ShowHint, message);
    }

    private void CheckActionHint(CompleteGameSystem.TutorialAction action)
    {
        switch (action)
        {
            case CompleteGameSystem.TutorialAction.Defend:
                ShowContextHint("防御成功！善用防御可减半伤害", 2f);
                break;
        }
    }

    public float GetStageProgress(int stage)
    {
        int stageSteps = 0;
        int completedInStage = 0;
        for (int i = 0; i < tutorialSteps.Count; i++)
        {
            if (tutorialSteps[i].stage == stage)
            {
                stageSteps++;
                if (i < currentStepIndex) completedInStage++;
            }
        }
        return stageSteps > 0 ? (float)completedInStage / stageSteps : 0f;
    }

    public int GetTotalSteps => tutorialSteps.Count;
    public int GetCurrentStepIndex => currentStepIndex;

    public void CheckAndShowTutorial(CompleteGameSystem.TutorialAction triggerAction)
    {
        if (!isTutorialActive || isTutorialCompleted) return;

        for (int i = currentStepIndex; i < tutorialSteps.Count; i++)
        {
            CompleteGameSystem.TutorialStep step = tutorialSteps[i];
            if (step.stage > currentStage) continue;
            if (step.type == CompleteGameSystem.TutorialType.Action && step.actionType == triggerAction)
            {
                currentStepIndex = i;
                ShowStepAsToast(step);
                return;
            }
        }
    }

    public bool IsTutorialActive() => isTutorialActive;
    public bool IsTutorialCompleted() => isTutorialCompleted;
    public int GetCurrentStage() => currentStage;
    public bool IsForceTutorial() => isForceTutorial;

    public void SetForceTutorial(bool value) => isForceTutorial = value;

    public void LoadTutorialProgress()
    {
        isTutorialCompleted = SaveSystem.Instance.LoadTutorialCompleted();
    }

    private void SaveTutorialProgress()
    {
        SaveSystem.Instance.SaveTutorialCompleted(true);
    }

    public void ResetTutorialProgress()
    {
        isTutorialCompleted = false;
        isTutorialActive = false;
        currentStepIndex = 0;
        currentStage = 0;
        _attackCount = 0;
        _possessCount = 0;
        _defendCount = 0;
        _killCount = 0;
        _maxComboShown = 0;
        _evolutionHintShown = false;
        _defendHintShown = false;
        _pollutionHintShown = false;
        _comboHintShown = false;
        _hintCooldowns.Clear();
        SaveSystem.Instance.SaveTutorialCompleted(false);
    }

    protected override void CleanupEvents()
    {
        OnTutorialStepChanged = null;
        OnTutorialCompleted = null;
        OnTutorialStageUp = null;
    }

    protected override void OnDestroy()
    {
        EventBus.Unregister<float>(EventTypes.PollutionChanged, OnPollutionChangedEvent);
        base.OnDestroy();
    }
}
