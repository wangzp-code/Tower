# 游戏设计概述

## 1. 游戏核心概念

### 1.1 游戏名称
- 中文：血肉拼装塔
- 英文：Flesh Assembly Tower

### 1.2 游戏类型
- Roguelike · 生物朋克 · 器官拼装

### 1.3 核心玩法
你是一只寄生于人体的异生体，从第 1 层开始向上爬塔。每层都有怪物等着被你**附身**——但附身不是简单的"变成它"：

你可以把怪物身上的**器官拆下来**，拼装到自己的 **5 个身体槽**（头/躯干/左臂/右臂/腿）里，组合出 **Combo 套装效果**。装得越多，**污染值**累积越快——超过阈值会触发 4 阶段变异（被动增益 → 污染惩罚 → 混沌融合 → 奇点），最终你可能变成一个不属于任何身体的扭曲存在。

**核心循环：**
```
探索 → 遇怪 → 战斗/附身(QTE) → 拆器官 → 拼装5槽 → Combo触发 → 继续爬塔
                    ↑__________________________|
                           污染累积 → 混沌 → 奇点
```

**核心差异化（和其他 Roguelike 不同在哪）：**

| 其他 Roguelike | 血肉拼装塔 |
|---------------|-----------|
| 杀戮尖塔：收集**卡牌** | 你收集**身体** |
| 死亡细胞：收集**武器** | 你收集**器官** |
| 以撒的结合：收集**道具** | 你收集**怪物本身** |
| 升级 = 线性变强 | 装器官 = 双刃剑（污染越重越强也越容易崩） |
| 结局是"英雄通关" | 结局是"你不再是任何身体的自我" |

### 1.4 目标用户
- Roguelike 爱好者（有局内构筑决策经验）
- 生物朋克 / 暗黑美学爱好者
- 喜欢"取、舍、平衡"决策的策略玩家

---

## 2. 核心系统架构

```
                    ┌─────────────────────────────────┐
                    │          Bootstrap               │ 启动入口
                    └──────────┬──────────────────────┘
                               ▼
           ┌───────────────────────────────────────────┐
           │        CompleteGameSystem                 │ ★ 核心玩法引擎
           │  ┌────────┬────────┬────────┬────────┐    │
           │  │ 回合战斗 │ 地图探索 │ 附身QTE │ 楼层结算 │    │
           │  └───┬────┴───┬────┴───┬────┴───┬────┘    │
           │      │        │        │        │          │
           └──┬───┴───┬────┴───┬────┴───┬────┴───┬─────┘
              ▼       ▼        ▼       ▼        ▼
       ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌──────────┐
       │ BioAssem │ │ Pollution │ │  Form     │ │  Legacy   │ │  Anchor   │
       │ 拼装系统  │ │  污染系统  │ │ 共鸣系统  │ │  遗产提取  │ │  记忆锚点  │
       │ Combo×8  │ │ 4阶段变异  │ │ 熟练度     │ │ 腐蚀变异   │ │ 死亡回滚   │
       └─────┬────┘ └─────┬────┘ └─────┬────┘ └──────────┘ └──────────┘
             │             │           │
             └────────┬────┴───────────┘
                      ▼
            ┌────────────────┐    ┌────────────────┐
            │ ModeFloorCurve │    │ GameDataImport  │
            │ 难度曲线 ×3     │    │ 怪物基础定义      │
            │ Short/Exp/Classic│    │ Zone1/Zone2     │
            └────────────────┘    └────────────────┘
                      ▼
            ┌────────────────┐
            │ CanvasUIManager │  UI 层 (540×960 竖屏)
            │ 20+ partial    │  Canvas 分 4 层: 主UI/HUD/QTE/OrganSelect
            └────────────────┘
```

### 2.1 系统模块清单

| 模块 | 状态 | 主要功能 | 关键文件 |
|------|------|---------|---------|
| **拼装系统 ★** | ✅ 已实现 | 5 槽器官拼装 · 8 组 Combo 套装 · 器官面板 | BioAssemblySystem.cs, ComboDatabase.cs, OrganSelectPanel.cs, BioAssemblyHUD.cs |
| **战斗系统** | ✅ 已实现 | 回合制战斗 · 攻击/防御/附身/QTE觉醒 · 伤害飘字 · 战斗日志 | CompleteGameSystem.cs (战斗段), PossessionQTESystem.cs |
| **污染系统 ★** | ✅ 已实现 | 污染值累积 · 4 阶段变异 · 混沌融合 · 奇点结局 | PollutionSystem.cs, PollutionThresholdSystem.cs, PossessionCinematic.cs |
| **附身系统** | ✅ 已实现 | 附身成功率 · QTE 判定 · 器官拆解 | CompleteGameSystem.cs (附身段) |
| **形态共鸣** | ✅ 已实现 | 怪物形态 · 熟练度 · 技能槽 | FormResonanceSystem.cs |
| **遗产提取** | ✅ 已实现 | 局间遗产 · 腐蚀变异加成 | LegacyManager.cs |
| **锚点回滚** | ✅ 已实现 | 死亡前记忆锚点 · 回滚上一锚点 | AnchorSystem.cs |
| **地图探索** | ✅ 已实现 | 15×15 网格地图 · 事件触发 · 楼层签名 | CompleteGameSystem.cs (探索段) |
| **碎片技能** | ✅ 已实现 | 被动技能碎片 · 楼层奖励 | FragmentSystem.cs, FragmentDataConfig.cs |
| **商店** | ✅ 已实现 | 残响(EP)商店 · 楼层间可购买 | CanvasUIManager.Shop.cs |
| **祭坛** | ✅ 已实现 | 每层祭坛选项 · 永久增益/牺牲 | ProgressionData.cs |
| **难度曲线** | ✅ 已实现 | 3 种模式：Short(12层)/Expedition(20层)/Classic(50层) | ModeFloorCurves.cs |
| **进化树** | ✅ 已实现 | 永久解锁节点 · EP 消耗 | EvolutionSystem.cs |

---

## 3. 游戏流程

```
主菜单
  ├── 新游戏 → CharacterSelect 选职业 → ModeSelect 选难度曲线 → 进入 F1
  ├── 继续游戏 → 从存档楼层恢复
  └── 个人信息/成就/设置

楼层内循环：
  探索地图 → 踩格子触发事件（战斗 / 商店 / 祭坛 / 碎片奖励 / Boss）
           → 战斗：回合制 → 攻击/防御/附身/QTE → 胜/败/附身
           → 附身成功 → OrganSelectPanel 选择器官 → 拼装5槽
           → 拼装 → Combo 触发 → 污染累积检查
           → 污染≥阈值 → 变异弹窗（接受/抵抗）
           → 踩 Boss 格子 → Boss 战 → 通关该层
           → 楼层结算 → 进入下一层（难度曲线自动调怪物强度）

结局：
  ├── 通关最终层 → 正常通关
  ├── 污染 100% → 奇点融合结局（你不再是任何身体）
  ├── 血量归零 → 死亡 → 锚点回滚 / 回到主菜单
```

### 3.1 核心资源

| 资源 | 符号 | 用途 | 获取方式 |
|------|------|------|---------|
| **HP** | ♥ | 生命值，归零死亡 | 战斗回血 / 器官加成 |
| **ATK** | 🗡️ | 攻击 | 器官加成 / 临时 buff |
| **DEF** | 🛡️ | 防御（纯减法：dmg = max(1, atk - def)） | 器官加成 |
| **EP（演化能级）** | ★ | 商店购买 / 进化树消耗 | 战斗奖励 / 楼层事件 |
| **污染值** | ☢ | 触发变异（双刃剑） | 器官拼装累积 / 事件奖励 |
| **碎片** | ◇ | 永久技能解锁 | 战斗掉落 / 事件奖励 |
| **锚点** | ◎ | 死亡回滚标记 | 每层自动生成 |

### 3.2 核心数据公式

```csharp
// 伤害（纯减法，DEF 高到一定程度让怪物只打 1 伤害）
int rawDmg = Mathf.Max(1, finalAtk - effectiveDef);

// 怪物强度 = 基础值 × 难度曲线 × 楼层缩放
monsterHp  = baseDef.hp  * curve.hpMult  * randomMult(0.8~1.2);
monsterAtk = baseDef.atk * curve.atkMult * randomMult(0.8~1.2);
monsterDef = baseDef.def * (1 + (floor-1) * 0.18f);  // 每层 DEF +18%

// 污染阈值触发：30% / 60% / 90% 各一次变异抉择
```

---

## 4. 关键设计原则

1. **双刃剑成长**
   - 装更多器官 = 属性更强 + 污染更重
   - 污染 30% 开始有惩罚效果，90% 触发混沌融合
   - 玩家在"要不要装这个器官"上做取舍决策

2. **拼装 > 单一强化**
   - 5 槽器官 + 8 组 Combo（如"同时装头+躯干触发套装效果"）
   - 附身获取全部器官，但必须拆掉不需要的来凑 Combo
   - 这是和其他 Roguelike 最核心的差异点

3. **身份消解叙事**
   - 你装了越来越多怪物的器官 → 你逐渐不再是"最初的自己"
   - 奇点结局是最终反套路：你赢了但你不再是任何身体

4. **难度渐进但可控**
   - Short 模式 12 层适合快速体验拼装核心
   - Classic 50 层给硬核玩家长线挑战
   - 锚点系统防止一次死亡全部重来的挫败感

---

## 5. 文件结构

```
Assets/Scripts/Runtime/
├── Core/              # 核心框架：EventBus / SaveSystem / Bootstrap / 对象池
├── Gameplay/          # ★ 核心玩法引擎
│   ├── CompleteGameSystem.cs    战斗 + 探索 + 附身 + 结算
│   ├── BioAssemblySystem.cs     器官拼装 + Combo + 污染联动
│   ├── OrganSelectPanel.cs      附身器官选择面板 (sortingOrder 3000)
│   ├── BioAssemblyHUD.cs        战斗 HUD 5 槽
│   ├── FragmentSystem.cs        碎片技能
│   └── ComboDatabase.cs         8 组套装定义
├── UI/                # CanvasUIManager (20+ partial) + 独立面板
│   ├── CanvasUIManager.cs       主入口 + 战斗日志
│   ├── CanvasUIManager.Combat  战斗面板
│   ├── CanvasUIManager.Menu     主菜单
│   ├── PollutionThreshold.cs    污染变异弹窗
│   ├── PossessionQTESystem.cs   QTE 觉醒 (sortingOrder 2000)
│   └── ...                      其余 20 个 partial
├── Combat/            战斗逻辑（CompleteGameSystem 细分 + 连击 + 污染被动）
├── Floor/             楼层管理 + 特殊楼层
├── Forms/             形态共鸣系统
├── Pollution/          污染系统 + 腐化技能
├── Legacy/            遗产系统 + 腐蚀变异
├── Anchor/            记忆锚点 + 死亡回滚
├── Data/              JSON 加载 + 难度曲线 + 进化数据
├── Effects/           后处理 + 战斗动画 + 伤害飘字 + 附身过场
├── HotUpdate/         热更新
├── Monster/           怪物 AI + 基类
├── Shop/              商店系统
├── Story/             剧情事件
├── Traits/            怪物特质钩子
├── Diagnostics/       冒烟测试 + 诊断
├── Poster/            海报分享系统
└── Utils/             工具：配色 token / 常量 / 优化 / ThemeUIFonts

Assets/StreamingAssets/Config/    # ★ 全部数据驱动 JSON
├── MonsterBase.json              怪物基础定义
├── ShopItems.json                商店
├── FormResonanceConfig.json      共鸣
├── BossPhaseConfig.json          Boss 阶段
└── ...

Assets/Resources/      运行时加载（图标 / ScriptableObjects）
Assets/Scenes/         BootstrapScene / MainMenu / Game
Assets/Prefabs/        预制体
Assets/Shaders/        自定义 shader（6 个）
Assets/ScriptableObjects/  SO 数据资产
```

---

## 6. 渲染 & UI 约束

### Canvas
- 分辨率：540×960 竖屏
- CanvasScaler：matchWidthOrHeight = 0.5
- 层级（sortingOrder）：
  - 主 UI：200
  - HUD：1000
  - QTE 觉醒：2000
  - OrganSelectPanel：3000

### 字体
- **LegacyRuntime.ttf 不支持 emoji glyph！**
- UI 文字统一用 `ThemeUIFonts.Get()`（优先 PingFang SC / Arial Unicode MS）
- 基础符号（♥ ◆ ◇ ★ ☠ ☢ ☣ ◎）LegacyRuntime 能渲染
- Emoji（🗡️ 🛡️ 💗）FE0F 变体选择器字符必须用系统字体

### 属性符号（全项目统一）

| 属性 | 符号 |
|------|------|
| 攻击 | 🗡️ |
| 生命 | ♥ |
| 防御 | 🛡️ |

### 配色

```csharp
Color accentTeal  = new Color(0.10f, 0.78f, 0.62f);   // 全局唯一强调色
Color slateDeep   = new Color(0.07f, 0.08f, 0.14f);   // 面板深底
Color slateMid    = new Color(0.13f, 0.15f, 0.24f);   // 按钮/卡片
Color slateLight  = new Color(0.17f, 0.20f, 0.30f);   // 高亮
Color warnRed     = new Color(0.85f, 0.25f, 0.35f);   // 警告
```

---

## 7. 版本记录

| 版本 | 日期 | 更新内容 |
|------|------|---------|
| v1.2 | 2026-11 | 重写玩法概述：拼装身体 + 污染系统 + 奇点结局 · 全项目改名为「血肉拼装塔」 |
| v1.1 | 2026-11 | 战斗平衡（ShortCurve ×1.5 atkMult / zone 1 基础值翻倍） · 属性符号化 🗡️♥🛡️ |
| v1.0 | 2026-10 | 拼装系统完整实现 · 污染 4 阶段 · 8 组 Combo · 三难度曲线 |
