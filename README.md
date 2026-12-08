# 血肉拼装塔 (Flesh Assembly Tower)

> 生物朋克 · Roguelike 爬塔 · 器官拼装

---

## 🎮 这是什么游戏

你是一只寄生于人体的异生体，从第 1 层开始向上爬塔。每层都有怪物等着被你**附身**——但附身不是简单的"变成它"：

你可以把怪物身上的**器官拆下来**，拼装到自己的 5 个身体槽里（头/躯干/左臂/右臂/腿），组合出各种**套装效果（Combo）**。装多了还会积累**污染值**，超过阈值会触发**混沌融合**——你变成一个扭曲的奇点。

**核心循环：**

```
探索 → 遇怪 → 附身 → 拆器官 → 拼装 → 继续爬塔
                      ↑______________|
```

**特点：**
- 5 槽器官拼装 + 8 组 Combo 套装
- 污染 4 阶段：被动 → 惩罚 → 混沌 → 奇点
- 3 种难度曲线：Short(12层) / Expedition(20层) / Classic(50层)
- 18+ 敌人、13 层祭坛抉择、21 种楼层签名
- 遗产提取 / 共鸣系统 / 锚点回滚

---

## 🛠️ 技术栈

| 项 | 值 |
|----|----|
| 引擎 | **Unity 2022.3.62f2c1** LTS |
| 脚本后端 | C# (.NET Framework 4.x) |
| 渲染 | URP + 自研 BioPunkPostFX 后处理 |
| UI | uGUI · Canvas 540×960 竖屏 · ThemeUIFonts 系统字体 |
| 存档 | JSON + PlayerPrefs (SaveSystem.cs) |
| 热更 | 自研 HotUpdateManager + AssetBundle |
| 数据驱动 | MonsterBase.json / FragmentDataConfig / ShopConfig |
| 第三方 | 无外部 NuGet 包 · 纯 Unity Modules |

**Packages：**
- `com.unity.2d.sprite` 1.0.0
- `com.unity.2d.tilemap` 1.0.0
- `com.unity.ugui` 1.0.0
- `com.unity.textmeshpro` 3.0.6

---

## 📂 目录结构

```
tower/
├── Assets/
│   ├── Scripts/
│   │   └── Runtime/                    ← ★ 全部运行时代码 (200+ .cs)
│   │       ├── Core/                   启动框架 · 单例 · 事件总线 · 存档 · 对象池
│   │       ├── Gameplay/               ★ 核心玩法引擎
│   │       │   ├── CompleteGameSystem    战斗 / 探索 / 附身 / 结算
│   │       │   ├── BioAssemblySystem     器官拼装 · Combo · 污染联动
│   │       │   ├── OrganSelectPanel      附身器官选择面板
│   │       │   ├── BioAssemblyHUD        战斗 HUD 5 槽
│   │       │   ├── FragmentSystem        碎片技能
│   │       │   └── ComboDatabase         8 组套装定义
│   │       ├── UI/                     ★ 20+ partial CanvasUIManager
│   │       │   ├── CanvasUIManager.cs     主入口
│   │       │   ├── CanvasUIManager.Combat 战斗面板
│   │       │   ├── PollutionThreshold    污染变异弹窗
│   │       │   ├── PossessionQTESystem   QTE 觉醒
│   │       │   └── ...                   其余 20 个 partial
│   │       ├── Combat/                 战斗逻辑 · 连击 · 污染被动
│   │       ├── Monster/                怪物基类 + AI
│   │       ├── Floor/                  楼层管理 + 特殊楼层
│   │       ├── Forms/                  形态管理 + 共鸣
│   │       ├── Pollution/              污染系统 + 腐化技能
│   │       ├── Data/                   JSON 加载 + 难度曲线 + 进化数据
│   │       ├── Effects/                战斗动画 + 伤害飘字 + 后处理
│   │       ├── HotUpdate/              热更新
│   │       ├── Story/                  剧情事件
│   │       ├── Legacy/                 遗产 + 腐蚀变异
│   │       ├── Anchor/                 记忆锚点回滚
│   │       ├── Traits/                 怪物特质钩子
│   │       ├── Diagnostics/            冒烟测试 + 诊断
│   │       └── Utils/                  工具：配色 · 常量 · 优化
│   ├── StreamingAssets/Config/         ← ★ 全部数据驱动 JSON
│   │   ├── MonsterBase.json             怪物基础定义
│   │   ├── ShopItems.json               商店
│   │   ├── FormResonanceConfig.json     共鸣
│   │   ├── BossPhaseConfig.json         Boss 阶段
│   │   └── ...
│   ├── Resources/                      运行时加载 (图标/ScriptableObjects)
│   ├── Shaders/                        自定义 shader (6 个)
│   ├── Art/                            美术资源
│   ├── Audio/                          音频 (BGM + SFX)
│   ├── Scenes/                         场景 (BootstrapScene / MainMenu / Game)
│   ├── Prefabs/                        预制体
│   └── ScriptableObjects/              ScriptableObject 数据
├── Docs/
│   ├── Design/                         ← ★ 全部设计文档
│   │   ├── index.md                     目录导航 (从这里开始)
│   │   ├── 00_项目总览.md               → 10_功能模块总览.md (11 篇编号文档)
│   │   └── *.md                         13 篇专题深度文档
│   └── ArtDeliveryAndQA_Workflow.md    美术交付 + QA 流程
├── Tools/HotUpdateMockServer/          热更新本地 mock server
├── Packages/manifest.json              Unity 包依赖
├── ProjectSettings/                    Unity 项目配置
├── StartLocalServer.sh                 热更 server 启动脚本
├── CHANGELOG.md                        版本变更日志
├── .gitignore
└── README.md                           ← 本文件
```

---

## 🚀 快速启动

### 1. 安装 Unity

必须使用 **Unity 2022.3.62f2c1**（LTS）。

```bash
# 方法 A: 通过 Unity Hub
# Add → 选择 tower/ 目录 → Hub 自动匹配版本 → 打开

# 方法 B: 命令行
open -a Unity /Users/wangzhipeng/tower
```

### 2. 打开后配置

首次打开会自动导入资源。然后：

```
File → Build Settings → Add Open Scenes:
  - Scenes/BootstrapScene.unity
  - Scenes/MainMenu.unity
  - Scenes/Game.unity

Player Settings:
  - Company Name: YourCompany (可改)
  - Product Name: 血肉拼装塔 (Flesh Assembly Tower)
  - Default Quality: Ultra
  - Color Space: Gamma
```

### 3. 运行

**BootstrapScene** 是入口场景，启动后自动加载 MainMenu → Game。

### 4. 热更新本地测试

```bash
# 先打包 AssetBundle (Unity Menu: Tools → Build AssetBundle)
./StartLocalServer.sh 8080

# 打开 http://localhost:8080 验证资源
```

---

## 🏗️ 系统架构

```
              ┌─────────────────────────────┐
              │        Bootstrap             │ 启动入口
              └──────────┬──────────────────┘
                         ▼
         ┌──────────────────────────────────┐
         │      CompleteGameSystem           │ ★ 核心玩法引擎
         │  ┌────────┬────────┬────────┐    │
         │  │ 战斗    │ 探索    │ 附身    │    │
         │  └───┬────┴───┬────┴───┬────┘    │
         │      │        │        │          │
         └──┬───┴───┬────┴───┬───┴───┬──────┘
            ▼       ▼        ▼       ▼
    ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌──────────┐
    │ 污染系统   │ │ 形态共鸣  │ │ BioAssem │ │ 遗产提取  │
    │ Pollution │ │ Resonanc │ │ lySystem │ │ Legacy   │
    └─────┬────┘ └────┬─────┘ └─────┬────┘ └─────┬────┘
          │            │             │            │
          └────────┬───┴────────────┴───┬───────┘
                   ▼                     ▼
         ┌────────────────┐    ┌────────────────┐
         │  ModeFloorCurve │    │ GameDataImport  │
         │ 难度曲线×3       │    │ 怪物基础定义      │
         └────────────────┘    └────────────────┘
                   ▼
         ┌────────────────┐
         │ CanvasUIManager │  UI 层 (Canvas 540×960)
         │ 20+ partial    │
         └────────────────┘
```

**关键数据流：**
- 存档：SaveSystem ↔ SaveDataClasses (JSON)
- 配置：StreamingAssets/Config/*.json → GameDataImporter
- 事件：EventBus (Pub/Sub) + GameSystemRegistry
- UI 构建：CanvasUIManager.F() → ThemeUIFonts.Get() → 系统字体

---

## 📖 设计文档导航

**从 [Docs/Design/index.md](Docs/Design/index.md) 开始。**

| 分类 | 文档 |
|------|------|
| **编号导读（按系统）** | [00_项目总览](Docs/Design/00_项目总览.md) → [01_核心框架](Docs/Design/01_核心框架.md) → [02_战斗系统](Docs/Design/02_战斗系统.md) → [03_玩家系统](Docs/Design/03_玩家系统.md) → [04_怪物系统](Docs/Design/04_怪物系统.md) → [05_地图系统](Docs/Design/05_地图系统.md) → [06_商店系统](Docs/Design/06_商店系统.md) → [07_成就系统](Docs/Design/07_成就系统.md) → [08_UI界面](Docs/Design/08_UI界面.md) → [09_数据配置](Docs/Design/09_数据配置.md) → [10_功能模块总览](Docs/Design/10_功能模块总览.md) |
| **专题深度** | [bio_assembly_system](Docs/Design/bio_assembly_system.md) · [possession_system](Docs/Design/possession_system.md) · [pollution_system](Docs/Design/pollution_system.md) · [mode_curves](Docs/Design/mode_curves.md) · [legacy_system](Docs/Design/legacy_system.md) · [anchor_system](Docs/Design/anchor_system.md) · [form_system](Docs/Design/form_system.md) · [resonance_system](Docs/Design/resonance_system.md) |
| **API 参考** | [bio_assembly_api_reference](Docs/Design/bio_assembly_api_reference.md) |
| **UI 工作流** | [ArtDeliveryAndQA_Workflow.md](Docs/ArtDeliveryAndQA_Workflow.md) |

---

## 🔧 开发指南

### 字体 & 符号

> ⚠️ **LegacyRuntime.ttf 不支持 emoji glyph！**

UI 显示符号用 **ThemeUIFonts.Get()**（优先 PingFang SC / Arial Unicode MS），支持 emoji。

属性符号（项目统一约定）：
| 属性 | 符号 |
|------|------|
| 攻击 | 🗡️ |
| 生命 | ♥ |
| 防御 | 🛡️ |

LegacyRuntime 能渲染的基础符号：♥ ♢ ◆ ◇ ◈ ★ ☠ ☢ ☣ ☢ ◎ ← ↑ ↓ →

### 颜色主题（全局唯一 accent 青）

```csharp
Color accentTeal  = new Color(0.10f, 0.78f, 0.62f);   // 全局唯一强调色
Color slateDeep   = new Color(0.07f, 0.08f, 0.14f);   // 面板深底
Color slateMid    = new Color(0.13f, 0.15f, 0.24f);   // 按钮卡片
Color slateLight  = new Color(0.17f, 0.20f, 0.30f);   // 高亮
Color warnRed     = new Color(0.85f, 0.25f, 0.35f);   // 警告
```

### 核心数据模型

```csharp
// 伤害公式（纯减法，无百分比）
int rawDmg = Mathf.Max(1, atk - def);

// 怪物强度 = 基础值 × 曲线倍率 × floorDefMult
monsterDef = baseDef.def * (1 + (floor-1) * 0.18f);
monsterAtk = baseDef.atk * curve.atkMult;
monsterHp  = baseDef.hp  * curve.hpMult;
```

### 常见坑

| 坑 | 解法 |
|----|------|
| LegacyRuntime 不渲染 emoji | 用 ThemeUIFonts.Get() 或只选 ♥◇★ 等基础符号 |
| Emoji 带 FE0F 变体选择器 (U+FE0F) | Unity TextMeshPro 可以处理，Legacy 字体不行 |
| Canvas 540×960 matchWidthOrHeight=0.5 | 竖屏自适应，anchor:y=0 底部 y=1 顶部 |
| 伤害公式是纯减法 | DEF ≥ ATK 会让怪物只打 1 伤害（免疫门槛） |
| ShortCurve 注释写 ×1.5 但原代码没执行 | 当前已全部应用，改数值时同时改三个曲线 |

---

## 📝 版本变更

详见 [CHANGELOG.md](CHANGELOG.md)。

---

## 📋 附录

**项目配置（Player Settings）：**
| 项 | 值 |
|----|----|
| Product Name | 血肉拼装塔 (Flesh Assembly Tower) |
| Bundle Identifier | com.parasitetower.game |
| Version | 1.0.0 |
| Target Frame Rate | 60 |
| Color Space | Gamma |
| Default Quality | Ultra |

**输入映射：**
| 动作 | 键 |
|------|----|
| 水平 | A/D ←/→ |
| 垂直 | W/S ↑/↓ |
| Fire1 | 左键 / LeftCtrl |
| Fire2 | 右键 / LeftAlt |
| Fire3 | 中键 / LeftShift |
| 提交 | 回车 |
| 取消 | Esc |

---

**血肉拼装塔 · 生物朋克 Roguelike · 器官拼装**
