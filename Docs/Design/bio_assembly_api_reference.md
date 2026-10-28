# Bio-Assembly API 参考

> 本文档列出 Bio-Assembly 系统所有公开 API 的方法签名、参数、返回值与用途说明。  
> 所有代码位于 `Assets/Scripts/Runtime/Gameplay/`。

---

## 一、数据类型（BioAssemblyTypes.cs）

namespace: **`BioAssembly`** — 纯数据定义，无逻辑。

### PartSlot（enum）

```csharp
public enum PartSlot { Head=0, Torso=1, ArmL=2, ArmR=3, Legs=4 }
```

5 部位槽。序列化友好（int 映射）。

### ComboTag（enum）

```csharp
public enum ComboTag { None, Animal, Plant, Bug, Mech, Void, Chaos, Boss }
```

生物标签，Combo 匹配依据。None 表示 human 默认（不参与任何 Combo）。

### PassiveEffect（enum）

```csharp
public enum PassiveEffect
{
    None, RegenPerTurn, BleedOnHit, BleedDot, FirstStrike, CritRate,
    DodgeRate, DefReduceEnemy, AoeAttack, IgnoreDef, MultiAttack,
    PoisonDot, SilkWebStun, PhaseDodge, LifeSteal, FearChance,
    CounterChance, OverloadCdReduction, PollutionDrain, PollutionDamage
}
```

器官被动效果类型。共 20 种。

### OrganDefinition（class, [Serializable]）

器官定义。**一个器官 = 某个怪的某个部位**。

| 字段 | 类型 | 说明 |
|------|------|------|
| id | string | 唯一 ID，如 `"dog_head"` |
| sourceMonsterId | string | 来源怪物 ID，如 `"dog"` |
| sourceMonsterName | string | 来源怪物名，如 `"看门犬"` |
| slot | PartSlot | 属于哪个身体槽 |
| displayName | string | UI 显示名，如 `"犬首"` |
| iconChar | string | emoji/汉字图标，如 `"🐕"` |
| comboTag | ComboTag | 生物标签 — Combo 匹配依据 |
| isBossOrgan | bool | Boss 专属（奇点凝视 Combo 条件） |
| isEliteOrgan | bool | 精英专属 |
| atkBonus | int | 基础 ATK 加成 |
| hpBonus | int | 基础 HP 加成 |
| defBonus | int | 基础 DEF 加成 |
| critBonus | int | 基础暴击加成（整数百分点） |
| passiveType | PassiveEffect | 被动效果类型 |
| passiveValue | float | 被动数值（概率用 0-1 比例，flat 数值用整数值） |
| lore | string | UI 描述文案 |

### InstalledOrgan（class, [Serializable]）

**当前已安装器官实例**，引用 `OrganDefinition` + 运行时状态。

| 字段 | 类型 | 说明 |
|------|------|------|
| def | OrganDefinition | 器官定义引用 |
| isChaos | bool | 本回合失控标记（回合结束后重置） |
| chaosStacks | int | 失控叠层（累积保留） |
| installedAtPollution | float | 安装时污染值（判定失控起点） |

### ComboRule（struct）

Combo 规则。**使用 struct 的原因**：避免 nullable 访问，默认值安全。

| 字段 | 类型 | 说明 |
|------|------|------|
| id | string | 唯一 ID，如 `"beast_set"` |
| displayName | string | 显示名，如 `"兽性套装"` |
| emoji | string | emoji 图标 |
| description | string | Combo 描述 |
| requiredTags | ComboTag[] | 需要的标签数组（任一匹配算命中） |
| minTagCount | int | 至少命中数量 |
| headRequiredTag | ComboTag? | 头部位硬性要求（null=不限） |
| legRequiredTag | ComboTag? | 腿部位硬性要求（null=不限） |
| atkBonus | int | ATK 加成 |
| hpBonus | int | HP 加成（可为负值如腐败共生 HP-5） |
| critBonus | float | 暴击率加成（0.2 = 20%） |
| dodgeBonus | float | 闪避率加成 |
| triggersExtraCombo | bool | 是否触发额外 combo 连锁 |

### ComboResult（struct）

Combo 检测结果。**不可为 null** — 检测失败返回空值 struct（默认 id=""）。

| 字段 | 类型 | 说明 |
|------|------|------|
| ruleId | string | 匹配到的 ComboRule.id |
| displayName / emoji / description | string | 规则的显示信息 |
| atkBonusApplied / hpBonusApplied / critBonusApplied / dodgeBonusApplied | bool | 哪些加成实际应用（调试/UI 用） |
| triggeredExtraCombo | bool | 是否触发额外 combo 连锁 |

**HasValue 检测**：`!string.IsNullOrEmpty(result.ruleId)` 或直接用 `result.ruleId != null`。

---

## 二、OrganDatabase.cs

static class。硬编码 41 怪 → 147 器官数据库。

### 生命周期

```csharp
OrganDatabase.EnsureInitialized()  // 首次访问自动 Init()
OrganDatabase.MonsterCount         // int, 已注册怪物数量
```

### Trait → ComboTag 映射

```csharp
/// <summary>从怪物 traits 自动推断 ComboTag</summary>
public static ComboTag InferTagFromTraits(List<string> traits);
```

优先级：Boss > Void > Chaos > Mech > Bug > Plant > Animal > None。

### 查询 API

```csharp
/// <summary>获取某只怪身上所有可获得器官 (空 List if not found)</summary>
public static List<OrganDefinition> GetByMonster(string monsterId);

/// <summary>获取全部器官 (图鉴用)</summary>
public static List<OrganDefinition> GetAll();

/// <summary>按部位槽过滤</summary>
public static List<OrganDefinition> GetBySlot(PartSlot slot);

/// <summary>按生物标签过滤</summary>
public static List<OrganDefinition> GetByTag(ComboTag tag);

/// <summary>按 id 查找 (null if not found)</summary>
public static OrganDefinition GetById(string id);
```

---

## 三、ComboDatabase.cs

static class。8 组预设 Combo 规则。

### 生命周期

```csharp
ComboDatabase.EnsureInitialized()  // 首次访问自动 Init()
```

### 查询 API

```csharp
/// <summary>获取全部 ComboRule (浅拷贝)</summary>
public static List<ComboRule> GetAll();

/// <summary>按 id 查找 ComboRule (默认值 struct if not found)</summary>
public static ComboRule GetById(string id);
```

**注意**：`GetById` 返回 struct（不可为 null）。用 `string.IsNullOrEmpty(rule.id)` 判断是否找到。

---

## 四、BioAssemblySystem.cs

MonoBehaviour **Singleton**。拼装核心逻辑。注册在 `Bootstrap.cs:193-195`。

### 单例访问

```csharp
public static BioAssemblySystem Instance { get; private set; }
```

### 5 槽属性

```csharp
public InstalledOrgan Head  { get; private set; }
public InstalledOrgan Torso { get; private set; }
public InstalledOrgan ArmL  { get; private set; }
public InstalledOrgan ArmR  { get; private set; }
public InstalledOrgan Legs  { get; private set; }

/// <summary>只读 List of 所有槽 (5 elements, 含 null)</summary>
public IReadOnlyList<InstalledOrgan> AllOrgans { get; }

/// <summary>0-5</summary>
public int FilledCount { get; }

/// <summary>是否有任何 combo 激活</summary>
public bool HasAnyCombo { get; }

/// <summary>激活 combo 数量</summary>
public int ActiveComboCount { get; }
```

### 配置字段

```csharp
[Header("失控阈值配置")]
public float chaosStartPollution   = 30f;   // 30% 开始警告抖动
public float chaosActivePollution  = 60f;   // 60% 概率失控
public float chaosFusionPollution  = 90f;   // 90% 强制融合

[Header("概率")]
public float chaosTriggerChance    = 0.30f; // 失控触发概率
```

### 事件

```csharp
/// <summary>器官安装/替换/拆除时触发。参数: (槽位, 新器官=null表示拆除)</summary>
public event Action<PartSlot, InstalledOrgan> OnOrganChanged;

/// <summary>Combo 触发时触发 (用于 UI FlashBanner)</summary>
public event Action<ComboResult> OnComboTriggered;

/// <summary>单器官失控时触发</summary>
public event Action<PartSlot> OnOrganChaos;

/// <summary>强制融合时触发 (游戏结束型事件)</summary>
public event Action OnChaosFusion;
```

### 器官管理

```csharp
/// <summary>在指定槽安装器官 (替换旧的)。返回被替换的旧器官 (可能为 null)</summary>
public InstalledOrgan Install(OrganDefinition def);

/// <summary>拆除指定槽器官。返回被拆的器官实例</summary>
public InstalledOrgan Remove(PartSlot slot);

/// <summary>把所有槽清空 (新 run 或 Reset 用)。自动触发 ApplyStatsToPlayer</summary>
public void ClearAll();

/// <summary>从某只怪身上批量装器官 (附身面板调用)。返回新触发的 combo 列表</summary>
public List<ComboResult> InstallFromMonster(List<OrganDefinition> pickedOrgans);

/// <summary>公开访问槽位 (给 Helper/HUD 用)</summary>
public InstalledOrgan GetSlotPublic(PartSlot slot);
```

### Combo 检测

```csharp
/// <summary>当前所有已触发 combo (无副作用, 只检测)</summary>
public List<ComboResult> DetectAllCombos();

/// <summary>检测 + 发 OnComboTriggered 事件 (有副作用)</summary>
public List<ComboResult> TriggerAllCombos();
```

### 属性统计（战斗流程用）

```csharp
public int TotalAtkBonus();        // 器官基础 ATK (不含 combo)
public int TotalHpBonus();         // 器官基础 HP (不含 combo)
public int TotalDefBonus();        // 器官基础 DEF
public int ComboAtkBonus();        // combo ATK 加成
public int ComboHpBonus();         // combo HP 加成（可为负）
public float ComboCritBonus();     // combo 暴击加成（float）
public float ComboDodgeBonus();    // combo 闪避加成（float）
```

### 属性推送

```csharp
/// <summary>把所有器官 + combo 加成推送到 PlayerData。先减旧缓存 → 重算 → 加新值</summary>
public void ApplyStatsToPlayer();

/// <summary>计算 flat regen (每回合直接 HP 数)。供 CompleteGameSystem 回合结束调用</summary>
public int GetFlatRegenPerTurn();
```

### 污染联动

```csharp
/// <summary>每回合结算后调用 —— 检查失控/融合</summary>
public void OnTurnEnd();

/// <summary>90%+ 污染触发: 清槽 + 污染归零 + 血量减半</summary>
public void ForceChaosFusion();
```

### 调试

```csharp
/// <summary>打印拼装总加成 + 激活 combo 到 string</summary>
public string DebugStats();
```

---

## 五、BioAssemblyHelper.cs

**static class**。CompleteGameSystem 唯一调用入口。**禁止 CompleteGameSystem 直接访问 BioAssemblySystem 内部**。

### 攻击阶段查询

```csharp
/// <summary>器官先攻概率 (第一回合先手)</summary>
public static float FirstStrikeChance();

/// <summary>器官暴击率加成 (属性层已推, 这里给战斗流程独立查)</summary>
public static float CritRate();

/// <summary>器官吸血加成</summary>
public static float LifeStealRate();

/// <summary>器官暴击后额外攻击次数 (MultiAttack) — 通常 0 或 1</summary>
public static int ExtraAttackCount();

/// <summary>是否有 AOE 攻击器官</summary>
public static bool HasAoe();

/// <summary>忽略 DEF 比例 (0.2 = 20%)</summary>
public static float IgnoreDefRatio();

/// <summary>降低敌人 DEF 固定值 (flat)</summary>
public static int DefReduceFlat();

/// <summary>流血触发概率</summary>
public static float BleedChance();

/// <summary>流血 DOT 每回合伤害 (flat)</summary>
public static int BleedDot();

/// <summary>中毒 DOT 每回合伤害 (flat)</summary>
public static int PoisonDotFlat();

/// <summary>恐惧敌人概率 (敌人 30% 跳过回合)</summary>
public static float FearChance();

/// <summary>蛛网眩晕概率 (敌人 1 回合跳过)</summary>
public static float SilkStunChance();
```

### 防御阶段查询

```csharp
/// <summary>闪避率 (器官 passive + combo 加成) — 冷血猎手 Combo 的 25% 在这里合并</summary>
public static float DodgeRate();

/// <summary>相位闪避率 (完全躲避所有伤害)</summary>
public static float PhaseDodgeChance();

/// <summary>反击概率 (被打时反击)</summary>
public static float CounterChance();
```

### 污染联动查询

```csharp
/// <summary>被攻击时减少污染概率</summary>
public static float PollutionDrainChance();

/// <summary>是否有污染爆发器官 (PassiveEffect.PollutionDamage)</summary>
public static bool HasPollutionDamage();

/// <summary>污染爆发额外伤害 (基于污染值): 污染60%时+5, 100%时+20</summary>
public static int PollutionBurstDamage(float currentPollution);
```

### 其他

```csharp
/// <summary>技能 CD 减免比例 (0.5 = -50%)</summary>
public static float CdReduction();
```

---

## 六、OrganSelectPanel.cs

MonoBehaviour **Singleton**。附身弹窗。复用 `FormDeckBuilder` 的 UI 构建模式。

### 单例访问

```csharp
public static OrganSelectPanel Instance { get; private set; }
```

### 公开状态

```csharp
/// <summary>面板是否正在显示 (阻塞协程用)</summary>
public bool IsShowing { get; }

/// <summary>玩家是否已确认选择</summary>
public bool Confirmed { get; private set; }

/// <summary>最终选中的器官 (供调用方安装)</summary>
public List<OrganDefinition> ResultOrgans { get; private set; }
```

### 配置

```csharp
public int pickCountMin = 1;
public int pickCountMax = 2;
public Color panelBg = new Color(0.05f, 0.03f, 0.08f, 0.94f);
public Color accentGreen / accentCyan / accentPurple / accentRed;
```

### API

```csharp
/// <summary>显示面板。onConfirm 回调接收玩家选中的器官列表 (可能为空=跳过)</summary>
public void Show(string monsterId, System.Action<List<OrganDefinition>> onConfirm);

/// <summary>外部强制关闭 (用于取消附身流程)</summary>
public void ForceClose();
```

### 使用示例（CompleteGameSystem 调用）

```csharp
// 附身成功后弹出
OrganSelectPanel.Instance.Show(monsterId, (organs) =>
{
    if (organs != null && organs.Count > 0)
        BioAssemblySystem.Instance.InstallFromMonster(organs);
    // 继续附身流程...
});
```

---

## 七、BioAssemblyHUD.cs

MonoBehaviour **Singleton**。战斗界面左下角 HUD。

### 单例访问

```csharp
public static BioAssemblyHUD Instance { get; private set; }
```

### 配置

```csharp
[Header("位置")]
public float anchoredX = 50f;      // 左下锚点 X
public float anchoredY = 50f;      // 左下锚点 Y
public float slotWidth = 100f;     // 单槽宽度
public float slotHeight = 100f;    // 单槽高度
public float slotGap = 12f;        // 槽间距

[Header("污染阈值 (和 BioAssemblySystem 一致)")]
public float chaosStartPollution = 30f;
public float chaosActivePollution = 60f;
```

### 运行时行为

| 事件 | 响应 |
|------|------|
| `OnOrganChanged` | 刷新对应槽位图标 + Combo Bar |
| `OnComboTriggered` | CanvasUIManager.ShowFlashBanner（绿色 2.5s）+ Combo Bar 刷新 |
| `OnOrganChaos` | 对应槽位 ⚠ 标记激活 + 进入抖动循环 |
| `OnChaosFusion` | ChaosFusionAnim：全槽淡出 → 紫色 FlashBanner 2.5s → 刷新 |

### Combo Bar 三态

| 状态 | 文字 | 颜色 |
|------|------|------|
| 激活 Combo | `✨ 🐾兽性套装  🌿光合共生` | 绿色 (0.5,1,0.7) |
| 已装器官无 Combo | `🧬 已装 3/5 器官 — 继续拼装触发 Combo` | 灰色 (0.7,0.7,0.8) |
| 空槽 | `🧬 附身怪物获取器官` | 暗灰 (0.5,0.5,0.6) |

---

## 八、Bootstrap / GameManager 接入点

### Bootstrap.cs:193-195（注册）

```csharp
var baGo = new GameObject("BioAssemblySystem");
baGo.AddComponent<BioAssemblySystem>();
baGo.AddComponent<OrganSelectPanel>();
baGo.AddComponent<BioAssemblyHUD>();
DontDestroyOnLoad(baGo);
```

### GameManager.cs:485-487（新 run 清空）

```csharp
BioAssemblySystem.Instance?.ClearAll();
PollutionThresholdSystem.Instance?.ResetTriggers();
```

### CanvasUIManager.cs:23（字体暴露）

```csharp
// internal → public
public static Font F() => Instance != null ? Instance.defaultFont : null;
```

---

## 九、CompleteGameSystem 战斗流程 Hooks 位置

BioAssembly 被动在战斗中的插入点（全部经 `BioAssemblyHelper` 调用）：

| 阶段 | Hook | Helper 方法 | 效果 |
|------|------|------------|------|
| 攻击 DEF 计算前 | PlayerAttack() | `DefReduceFlat()`, `IgnoreDefRatio()` | 降低敌人 DEF |
| 暴击/共鸣后 | PlayerAttack() | `BleedChance()`, `BleedDot()`, `PoisonDotFlat()` | 流血/中毒 DOT |
| 暴击/共鸣后 | PlayerAttack() | `MultiAttack()` (ExtraAttackCount) | 额外一次攻击 |
| 暴击/共鸣后 | PlayerAttack() | `FearChance()`, `SilkStunChance()` | 恐惧/眩晕 |
| 攻击命中后 | PlayerAttack() | `HasAoe()` | AOE 伤害 |
| 攻击命中后 | PlayerAttack() | `PollutionBurstDamage(player.pollution)` | 污染爆发伤害 |
| 先攻判定 | PlayerAttack 入口 | `FirstStrikeChance()` | `_enemyStunTurns=1` 跳过敌人首回合 |
| 敌人攻 player 时 | EnemyAttack 入口 | `PhaseDodgeChance()`, `DodgeRate()` | 相位/普通闪避 |
| 敌人攻 player 时 | EnemyAttack 入口 | `CounterChance()` | 反击 |
| 敌人攻 player 时 | EnemyAttack 入口 | `PollutionDrainChance()` | 被打减污染 |
| 回合结束（2 处） | TurnEnd | `BioAssemblySystem.OnTurnEnd()`, `BioAssemblySystem.GetFlatRegenPerTurn()` | 失控/融合检查 + flat 回血 |
| 敌人 skip | EnemyTurn() 开头 | `_enemyStunTurns > 0` → return | 恐惧/眩晕真实生效 |

---

## 版本

**文档版本**: v1.0  
**最后更新**: 2026-06-27  
**代码对应**: Assets/Scripts/Runtime/Gameplay/BioAssembly*.cs (7 文件)
