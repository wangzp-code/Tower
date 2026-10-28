# 生物拼装系统（Bio-Assembly System）

> 本文档描述寄生爬塔游戏的 **Bio-Assembly 核心玩法系统** —— 附身怪物 → 拆器官装身体槽 → 触发 Combo 构筑。
> 与现有 `SymbioticFormSystem`（形态系统）共存，不破坏任何已有功能。

---

## 一、设计目标

| 目标 | 说明 |
|------|------|
| **构筑深度** | 5 槽 × 7 种生物标签 × 8 组 Combo → 数百种构筑可能性 |
| **风险收益** | 污染累积 → 器官失控（30%抖动 / 60%概率跳过回合 / 90%强制融合） |
| **与现有系统共存** | SymbioticFormSystem 保留，BioAssembly 是**并行的构筑维度** |
| **数据驱动** | 41 种怪 → 147 器官全部硬编码在 `OrganDatabase`（后续可改 JSON） |

---

## 二、模块清单

所有文件位于 `Assets/Scripts/Runtime/Gameplay/`：

| 文件 | 行数 | 职责 | namespace |
|------|------|------|-----------|
| [BioAssemblyTypes.cs](file:///Users/wangzhipeng/tower/Assets/Scripts/Runtime/Gameplay/BioAssemblyTypes.cs) | 123 | 数据类型：`PartSlot` / `ComboTag` / `PassiveEffect` / `OrganDefinition` / `InstalledOrgan` / `ComboRule`(struct) / `ComboResult`(struct) | `BioAssembly` |
| [OrganDatabase.cs](file:///Users/wangzhipeng/tower/Assets/Scripts/Runtime/Gameplay/OrganDatabase.cs) | 382 | 41 种怪 → 147 器官硬编码数据库 + `TraitTagMap`（trait→ComboTag 映射） | global |
| [ComboDatabase.cs](file:///Users/wangzhipeng/tower/Assets/Scripts/Runtime/Gameplay/ComboDatabase.cs) | 114 | 8 组预设 Combo 规则 | global |
| [BioAssemblySystem.cs](file:///Users/wangzhipeng/tower/Assets/Scripts/Runtime/Gameplay/BioAssemblySystem.cs) | ~463 | **拼装核心**：5 槽管理 + 装/拆/替换 + `DetectAllCombos()` + 属性统计 + `ApplyStatsToPlayer()` + 污染联动 | global (MonoBehaviour Singleton) |
| [BioAssemblyHelper.cs](file:///Users/wangzhipeng/tower/Assets/Scripts/Runtime/Gameplay/BioAssemblyHelper.cs) | 100 | **静态辅助类**：CompleteGameSystem 唯一调用入口，集中查询器官 passive + combo 加成 | global (static class) |
| [OrganSelectPanel.cs](file:///Users/wangzhipeng/tower/Assets/Scripts/Runtime/Gameplay/OrganSelectPanel.cs) | 585 | **附身弹窗**：QTE 成功后弹出 → 2 列器官卡片网格 + 5 槽状态预览 + 确认/跳过 | global (MonoBehaviour Singleton) |
| [BioAssemblyHUD.cs](file:///Users/wangzhipeng/tower/Assets/Scripts/Runtime/Gameplay/BioAssemblyHUD.cs) | ~469 | **战斗 HUD**：左下角 5 槽横排 + 上方 Combo Bar + 污染视觉联动（30%抖动/60%紫色警告/失控标记） | global (MonoBehaviour Singleton) |

---

## 三、数据流架构

```
附身流程
═══════════════════════════════════════════════
玩家击杀/附身怪物
    │
    ▼
OrganSelectPanel.Show(monsterId)   ← 从 OrganDatabase.GetByMonster() 取器官
    │
    ▼
玩家选 1-2 个器官
    │
    ▼
BioAssemblySystem.InstallFromMonster(picked)
    │
    ├── 逐器官 Install() → SetSlot() → OnOrganChanged 事件
    ├── ApplyStatsToPlayer()        ← 先减旧缓存 → 重算 → 加新值
    └── TriggerAllCombos()          ← DetectAllCombos() → OnComboTriggered 事件
            │
            ▼
BioAssemblyHUD 监听事件 → 刷新 HUD
CanvasUIManager.ShowFlashBanner     ← Combo 触发动画


战斗流程 Hooks（CompleteGameSystem）
═══════════════════════════════════════════════
PlayerAttack()
    ├── DEF 计算前: BioAssemblyHelper.DefReduceFlat() / IgnoreDefRatio()
    ├── 暴击/共鸣后: BleedChance() / PoisonDotFlat() / MultiAttack()
    │               / FearChance() / SilkStunChance() / HasAoe()
    │               / PollutionBurstDamage()
    │
EnemyAttack → Player
    ├── PhaseDodgeChance() / DodgeRate()
    ├── CounterChance()
    └── PollutionDrainChance()

回合结束（2 处调用）
    ├── BioAssemblySystem.OnTurnEnd()  ← 污染 3 档检查
    └── BioAssemblySystem.GetFlatRegenPerTurn()

EnemyTurn()
    └── if (_enemyStunTurns > 0) skip  ← 恐惧/眩晕
```

---

## 四、核心数据结构

### 4.1 身体槽位（PartSlot enum）

| 值 | 部位 | 核心职责 |
|----|------|---------|
| Head | 头 | 主动技能 + 暴击/先攻/恐惧 |
| Torso | 躯干 | HP/自愈/防御/污染吸收 |
| ArmL | 左臂 | 攻击分支 A（流血/毒/多攻） |
| ArmR | 右臂 | 攻击分支 B（流血/毒/多攻） |
| Legs | 腿 | 闪避/先攻/相位 |

### 4.2 生物标签（ComboTag enum）

Combo 匹配依据。映射自 `MonsterBase.json` 中怪物 trait 关键词：

| Tag | 来源 trait | 颜色 |
|-----|-----------|------|
| Animal | 迅捷/狂暴/吸血/忠诚 | 🐾 金黄 |
| Plant | 再生/再生+ | 🌿 翠绿 |
| Bug | 毒素/蛛网/寄生强/召唤 | 🦠 橙红 |
| Mech | 电击/护甲 | ⚙️ 蓝钢 |
| Void | 相位/不死/恐惧/吸取 | 🌑 紫 |
| Chaos | 暴击/撕裂/多重攻/爆炸/反击/掠夺 | 🌋 粉红 |
| Boss | 领袖 | 👑 金 |
| None | human 默认 | — |

### 4.3 被动效果（PassiveEffect enum）

| 类型 | 触发时机 | 数值含义 |
|------|---------|---------|
| RegenPerTurn | 回合结束 | flat HP（1.0 = 1 HP/回合） |
| BleedOnHit | 攻击命中 | 概率（0.20 = 20%） |
| BleedDot | 触发流血后 | DOT 数值 |
| FirstStrike | 第一回合 | 先攻概率 |
| CritRate | 攻击判定 | 暴击率（已推属性层） |
| DodgeRate | 被攻击时 | 闪避率 |
| DefReduceEnemy | 攻击时 | 降低敌人 DEF 固定值 |
| AoeAttack | 攻击时 | bool，额外 AOE |
| IgnoreDef | 攻击时 | 无视 DEF 比例 |
| MultiAttack | 暴击/共鸣后 | bool，额外一次攻击 |
| PoisonDot | 攻击附带 | DOT 数值 |
| SilkWebStun | 攻击命中 | 眩晕敌人 1 回合概率 |
| PhaseDodge | 被攻击时 | 完全躲避概率 |
| LifeSteal | 攻击命中 | 吸血比例（已推属性层） |
| FearChance | 攻击命中 | 恐惧敌人（跳过回合）概率 |
| CounterChance | 被攻击时 | 反击概率 |
| OverloadCdReduction | 技能系统 | CD 减免比例 |
| PollutionDrain | 被攻击时 | 减少污染概率 |
| PollutionDamage | 污染≥60% | 污染爆发开关 |

### 4.4 OrganDefinition（器官定义 — class）

```csharp
id                    // 唯一 ID: "{monsterId}_{slot}" 如 "dog_head"
sourceMonsterId       // 来源怪物 ID
sourceMonsterName     // 来源怪物名
slot                  // PartSlot — 属于哪个槽
displayName           // 显示名 如 "犬首"
iconChar              // emoji / 汉字 图标
comboTag              // Combo 匹配标签
isBossOrgan           // 是否 Boss 专属
isEliteOrgan          // 是否精英专属
atkBonus / hpBonus / defBonus / critBonus  // 属性加成
passiveType           // PassiveEffect
passiveValue          // 被动数值
lore                  // UI 描述
```

### 4.5 InstalledOrgan（已安装器官实例 — class）

```csharp
def                    // OrganDefinition 引用
isChaos                // 失控状态标记（回合内临时）
chaosStacks            // 失控叠层（累积，越高越危险）
installedAtPollution   // 安装时污染值（判定失控起点）
```

### 4.6 ComboRule / ComboResult（struct，不可为 null）

```csharp
// ComboRule — 规则定义
id                     // "beast_set"
displayName / emoji / description
requiredTags[]         // 匹配的 ComboTag 数组
minTagCount            // 至少需要多少个器官满足
headRequiredTag?       // 头部位硬性要求（nullable）
legRequiredTag?        // 腿部位硬性要求
atkBonus / hpBonus / critBonus / dodgeBonus  // 加成
triggersExtraCombo     // 触发额外 combo 连锁

// ComboResult — 检测结果
ruleId / displayName / emoji / description
atkBonusApplied / hpBonusApplied / critBonusApplied / dodgeBonusApplied
triggeredExtraCombo
```

---

## 五、Combo 规则表（8 组）

| ID | 名称 | 条件 | 加成 | 特殊 |
|----|------|------|------|------|
| beast_set 🐾 | 兽性套装 | 2+ Animal | ATK+5 / Crit+20% | — |
| symbiosis 🌿 | 光合共生 | 2+ Plant | HP+10 | — |
| mech_hybrid ⚙️ | 机械混合 | 2+ Mech | ATK+3 | — |
| swarm_protocol 🦠 | 虫群协议 | 3+ Bug | ATK+7 / Crit+10% | — |
| chaos_fusion 🌋 | 异种融合 | 4+ **不同** tag | ATK+4 / HP+8 | 触发额外 combo |
| corrupt_symbiosis 💀 | 腐败共生 | 60%污染 + Plant躯干 | ATK+6 / **HP-5** | 代价型 |
| cold_hunter 🪽 | 冷血猎手 | Animal头 + 2+ 敏捷tag | Dodge+25% | — |
| singularity 👁 | 奇点凝视 | **5槽满** + Boss器官 | ATK+10 / HP+20 / Crit+25% | 触发额外 combo |

> **特殊检测**：`chaos_fusion` 用 `HashSet<ComboTag>.Count`（不同类型数），其他用累计匹配数。  
> **条件型 Combo**：`corrupt_symbiosis` 需 `pollution ≥ 60%` + 躯干 Plant；`singularity` 需 5 槽全满。

---

## 六、污染联动三档机制

污染值来自 `GameManager.Player.pollution`，系统内部配置阈值（UI 层 HUD 有镜像字段但以系统为准）：

| 档位 | 污染范围 | 系统行为 | HUD 视觉 |
|------|---------|---------|---------|
| 安全 | 0 ~ 30% | 器官正常工作 | 正常颜色轮廓 |
| 警告 | 30% ~ 60% | 已失控器官继续失控；新器官进入"警告"（isChaos 不触发但视觉抖动） | 器官轻微抖动（0.5s 周期 ±3px）；轮廓变紫 |
| 失控 | 60% ~ 90% | 每回合 30% 概率每个器官 **失控**（`chaosStacks++`，isChaos=true） | 激烈抖动（0.15s 周期 ±5px）；轮廓红紫警告色；⚠ 标记红色闪烁 |
| 融合 | ≥ 90% | **强制融合**：清空所有槽 → 污染归零 → 血量减半（`Mathf.CeilToInt(hp * 0.5f)`） | 全槽紫色闪烁动画 2s + FlashBanner |

### OnTurnEnd 流程

```
每回合结算后 → BioAssemblySystem.OnTurnEnd()
    │
    ├─ pollution ≥ 90%? → ForceChaosFusion() + 发 OnChaosFusion 事件 → return
    │
    ├─ pollution ≥ 60%? → 遍历所有器官, 30% 概率标记 isChaos=true + chaosStacks++ + 发 OnOrganChaos
    │
    └─ 30-60%: 已失控器官继续失控状态（不触发新失控）
    
回合结束后重置所有 isChaos 标记（chaosStacks 保留累积）
```

---

## 七、属性推送机制

### ApplyStatsToPlayer 策略：先减后加

```csharp
// 1. 先减上次推的值（支持遗产/共鸣等其他系统同时加成）
player.attackBonus -= _cachedAtkPush;
player.maxHp       -= _cachedMaxHpPush;
// ...

// 2. 重算（当前拼装状态的真实加成）
int organAtk = TotalAtkBonus();          // 器官基础 ATK
int comboAtk = ComboAtkBonus();          // Combo ATK
float organCrit = 器官 CritRate passive;
float comboCrit = ComboCritBonus();
// ...

// 3. 加新值
player.attackBonus += organAtk + comboAtk;
player.maxHp       += organHp + comboHp;

// 4. 同步 hp：装器官回血（只加增量），拆器官不扣
if (totalMaxHp > _cachedMaxHpPush)
    player.hp += (totalMaxHp - _cachedMaxHpPush);
player.hp = Mathf.Clamp(player.hp, 1, player.maxHp);
```

### 推送映射表

| BioAssembly 加成 | → PlayerData 字段 |
|---|---|
| `TotalAtkBonus() + ComboAtkBonus()` | `attackBonus` |
| `TotalDefBonus()` | `defenseBonus` |
| 器官 CritRate passive + `ComboCritBonus()` | `critRate` |
| 器官 LifeSteal passive | `lifesteal` |
| `TotalHpBonus() + ComboHpBonus()` | `maxHp` + 同步加 `hp`（只加增量） |

---

## 八、器官数据源

41 种怪物 → 147 器官，全部硬编码在 `OrganDatabase.cs`，按楼层 Tier 组织：

| Tier | 楼层 | 怪数量 | 器官数量 |
|------|------|--------|---------|
| 1 小怪 | F1-F2 | 6 (rat/roach/slime/dog/gecko/drone) | 20 |
| 2 培育区 | F3-F5 | 7 (wolf/spider/bat/wasp/guard/vine/tentacle) | 27 |
| 2.5 Boss | Boss1/2 | 2 (boss1/boss2) | 9 |
| 3 中阶 | F6-F10 | 8 (larva/mantis/beetle/worm/moth/scorpion/hydra/queen) | 24 |
| 4 虚空层 | F11-F15 | 5 (shade/lurker/wraith/voidbeast/nightmare) | 15 |
| 4.5 精英 | | 3 (watcher/titan/colossus) | 10 |
| 5 Boss | Boss3/4/5 | 3 (boss3/boss4/boss5) | 13 |
| 剩余 | | 7 (chaos/deathknight/horror/plague/origin/voiddragon/zero_container) | 18 |

### trait → ComboTag 自动映射

`OrganDatabase.InferTagFromTraits(List<string> traits)` 支持从 `MonsterBase.json` 真实 trait 自动推断生物标签，优先级：Boss > Void > Chaos > Mech > Bug > Plant > Animal。

---

## 九、事件总线

| 事件 | 触发时机 | 订阅者 |
|------|---------|--------|
| `OnOrganChanged(PartSlot, InstalledOrgan)` | Install/Remove 后 | BioAssemblyHUD（刷新槽位 + Combo Bar） |
| `OnComboTriggered(ComboResult)` | TriggerAllCombos 检测到新 Combo | BioAssemblyHUD（FlashBanner 动画 + Combo Bar 刷新） |
| `OnOrganChaos(PartSlot)` | OnTurnEnd 失控检测 | BioAssemblyHUD（⚠ 标记激活） |
| `OnChaosFusion` | 强制融合触发 | BioAssemblyHUD（ChaosFusionAnim 动画 + FlashBanner） |

---

## 十、关键设计决策

| 决策 | 原因 |
|------|------|
| `ComboRule` / `ComboResult` 用 **struct** | 避免 nullable 访问麻烦，默认值安全（`rule.id` 访问不会 NRE） |
| `BioAssemblyHelper` 静态类隔离 | CompleteGameSystem 只调 Helper，不直接访问 System 内部；后续加新被动只改 Helper |
| `ApplyStatsToPlayer` 先减后加 | 保证遗产/共鸣/轴线协同等其他构筑系统能同时加成，不互相覆盖 |
| 装器官回血只加增量，拆器官不扣 | 玩家体验保护 — 不会因拆器官被自己杀死 |
| 污染阈值配置在 System 而非 UI | HUD 有镜像字段但以 System 为准，保证数据一致 |
| Combo 检测分 `DetectAllCombos`（只读）和 `TriggerAllCombos`（发事件） | UI 可以轮询当前状态而不触发副作用 |
| `chaos_fusion` 用 HashSet 去重 | "异种融合" 关注的是**不同种类**数，而非 tag 出现次数 |

---

## 十一、与现有系统的关系

| 系统 | 关系 |
|------|------|
| **SymbioticFormSystem** | 共存。BioAssembly 是**附加构筑层**，附身怪物时既可获得形态也可选择器官 |
| **PollutionSystem** | 读取污染值触发三档机制；ForceChaosFusion 会调用 `PollutionThresholdSystem.ResetTriggers()` |
| **FormResonanceSystem** | 共存。共鸣加成与拼装加成独立计算，不互相覆盖 |
| **LegacyManager** | 共存。遗产加成独立，`ApplyStatsToPlayer` 先减后加保证兼容 |
| **CompleteGameSystem** | 战斗流程 11 处插 hook（攻击前/攻击后/防御/回合结束），全部经 `BioAssemblyHelper` 调用 |
| **GameManager.CreateNewPlayer** | 自动调 `BioAssemblySystem.Instance?.ClearAll()` + `PollutionThresholdSystem.Instance?.ResetTriggers()` |

---

## 十二、实现状态

### ✅ 已实现（代码层）
- [x] 5 槽数据结构 + 装/拆/替换
- [x] 147 器官硬编码数据库（基于 MonsterBase.json 真实 traits）
- [x] 8 组 Combo 规则 + 检测 + 条件型 Combo（腐败共生/奇点凝视）
- [x] 属性推送（ATK/HP/DEF/Crit/LifeSteal）+ 先减后加缓存策略
- [x] 污染 3 档联动 + 强制融合
- [x] 附身选择面板（2 列卡片 + 5 槽预览）
- [x] 战斗 HUD（5 槽横排 + Combo Bar + 污染视觉）
- [x] CompleteGameSystem 战斗流程 hooks（11 处插点）
- [x] Bootstrap 注册 + GameManager CreateNewPlayer 清空

### 🟡 待验证（Unity 编辑器）
- [ ] Combo 触发日志是否正确（OnComboTriggered → FlashBanner）
- [ ] 污染 90% 强制融合：清空所有槽 + 污染归零 + 血量减半
- [ ] 新 run 自动清空拼装（CreateNewPlayer → ClearAll）
- [ ] HUD Combo Bar 三态切换（空槽 → 已装无 Combo → 激活 Combo）
- [ ] OnTurnEnd 污染 30%/60% 视觉抖动是否生效
- [ ] cold_hunter Combo 的 ComboDodgeBonus() 真实生效
- [ ] singularity Combo 触发条件（5 槽满 + Boss 器官）

---

**文档版本**: v1.0  
**最后更新**: 2026-06-27  
**代码对应**: Assets/Scripts/Runtime/Gameplay/BioAssembly*.cs (7 文件)
