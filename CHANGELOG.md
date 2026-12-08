# 版本变更日志

所有值得记录的项目改动按版本倒序排列。

---

## v1.2 — 2026-11-02 · 文档整理 + 属性图标化

### 🗑️ 清理
- 删除 `Docs/Archive/` 15 个历史报告（BUG 修复/完成总结/工期评估等一次性产物）
- 删除 `游戏UI/` 目录 7 张 hash 命名旧截图
- 删除 `项目说明书.md`（内容合并进 README.md）

### ✨ 补充
- 根目录 **README.md** — 项目入口文档（简介 / 技术栈 / 目录结构 / 快速启动 / 架构图 / 开发指南）
- **CHANGELOG.md** — 本文件

### 🔧 属性符号化（全项目 56 个文件，266+ 处替换）
- 三属性统一 emoji 图标：
  - 攻击 `⚔` → `🗡️`
  - 生命 `HP` → `♥`
  - 防御 `◇` → `🛡️`
- 0 数值自动过滤（已有逻辑，覆盖到全部 stats 渲染路径）
- 覆盖范围：
  - 器官卡片 stats 行
  - 身体槽位已装器官展示
  - 战斗日志（遭遇 / 切换 / 附身 / 伤害链路全部节点）
  - 故事事件奖励描述（13 处）
  - 碎片技能描述（9 处）
  - 进化树节点描述（24 处）
  - 祭坛选项描述（12 处）
  - 污染变异弹窗选项
  - Combo 套装描述
  - 商店商品描述
  - Boss AI 日志
  - 共生形态日志
  - 形态链日志
  - 终极技能日志
  - 附身过场 stats
  - 锚点回滚日志
  - 最后 3 个探索/治疗/神秘祝福日志

### 🐛 字体修复
- 6 个面板从 `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")` 切换到 `ThemeUIFonts.Get()`，使 emoji 能正常渲染：
  - PossessionQTESystem.cs（4 处）
  - BossSacrificeSystem.cs
  - PollutionThresholdSystem.cs
  - FormDeckBuilder.cs
  - OriginStorySystem.cs
  - SymbioticFormSystem.cs

### 📝 渲染兼容说明
- LegacyRuntime.ttf 缺 glyph 的字符：⚔ U+2694 ✦ U+2726 ↗ U+2197
- LegacyRuntime.ttf 能稳定渲染：♥ ◆ ◇ ★ ☠ ☢ ☣ ◎ ← ↑ ↓ →
- emoji（🗡️ 🛡️ 💗 等 FE0F 变体选择器字符）需要系统字体（PingFang SC / Arial Unicode MS）

---

## v1.1 — 2026-11-01 · 战斗平衡 + 面板收敛

### ⚔️ 战斗平衡（解决 F3 碾压问题）
- **CompleteGameSystem.cs** — CreateMonsterForFloor 新增 `floorDefMult = 1f + (floor-1) * 0.18f`，每层 DEF +18%
- **ModeFloorCurves.cs** — ShortCurve / ExpeditionCurve 全线应用注释承诺的 ×1.5 atkMult / ×1.6 hpMult（之前注释写了但代码没执行）
- **GameDataImporter.cs** — FallbackDefinitions zone 1 基础值翻倍（ATK+120% / HP+40% / DEF+100%），zone 2 ATK+40%
  - 看门犬 rat: 9/80/2 → 20/112/4
  - dog: 11/120/3 → 24/168/6
  - boss1: 26/350/8 → 57/490/16
- **CompleteGameSystem.cs** — 进入新战斗入口强制 `formBroken = false` 重置（之前只在战斗结束重置，跨战斗残留导致破坏状态错误继承）
- 伤害公式回顾：`dmg = max(1, atk - def)` 纯减法，DEF ≥ ATK 会让怪物只打 1 伤害（免疫门槛）

### 🎨 视觉收敛（全项目 7 个 token + 16 处面板去紫黑）
- 统一色彩 token：
  - 全屏遮罩 `(0.07, 0.08, 0.14) + 0.55 alpha`
  - 面板底 `(0.13, 0.15, 0.24) + 0.90 alpha`
  - 按钮/卡片 `(0.17, 0.20, 0.30) + 0.92 alpha`
  - Accent 描边 `(0.10, 0.78, 0.62) + 0.15-0.22 alpha`
- PossessionCinematic StatsBg 从深紫黑改 slate 蓝灰 radial gradient
- PossessionCinematic StatsBorder accent 青
- PossessionCinematic BgOverlay 遮罩 88% → 72%
- 覆盖：PollutionThresholdSystem / GameplayOvl / Overlays / QTE / Explore / FragChoice / FormDeck / Menu 等

### 📐 器官拼装面板紧凑化
- 面板高度：82% → 72%
- 卡片字号：icon 22→18 / name 20→16 / tag 12→10 / stats 14→12 / passive 12→10
- 卡片内边距：(10,8) → (6,4)
- VLG 间距：4 → 2
- SlotArea 高度：118 → 96
- 按钮高度：44 → 38，字号 16/14 → 14/12

### ⚡ 性能优化（4 个 P0 热点）
- CanvasUIManager.SetIconSize：每帧 6 次 ForceUpdateCanvases → 缓存
- CanvasUIManager.SyncExplore：169 格每帧清空 → HashSet 脏标记
- CanvasUIManager.SyncCombat：战斗日志每帧 ForceUpdate → 只在 logCount 增加时算高度
- BioPunkPostFX：4 层 Image color setter → 脏检查跳过

---

## v1.0 — 2026-10 · 初始版本

### 核心系统已就位
- CompleteGameSystem（战斗引擎 + 探索 + 附身 + 结算）
- BioAssemblySystem（5 槽器官 + Combo + 污染联动）
- CanvasUIManager（20+ partial，覆盖所有 UI）
- PollutionSystem（4 阶段污染 + 被动 + 变异）
- FormResonanceSystem（共鸣 + 熟练度）
- LegacyManager（遗产 + 腐蚀变异）
- AnchorSystem（记忆锚点 + 死亡回滚）
- SaveSystem（JSON 存档）
- EventBus（Pub/Sub）

### 数据
- 3 种难度曲线：Short 12层 / Expedition 20层 / Classic 50层
- 18+ 敌人基础定义
- 13 层祭坛选项
- 21 种楼层签名
- StreamingAssets/Config/ 全部 JSON 配置

### 技术
- Unity 2022.3.62f2c1 LTS
- Canvas 540×960 竖屏 + CanvasScaler matchWidthOrHeight=0.5
- URP + 自研 BioPunkPostFX
- 自研 HotUpdateManager + AssetBundle

---

**格式说明**
- 使用 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/) 格式
- 版本号遵循 [Semantic Versioning](https://semver.org/lang/zh-CN/)
- 每个版本按分类：🗑️ 清理 · ✨ 补充 · 🔧 变更 · 🐛 修复 · ⚡ 性能 · 📐 布局 · 🎨 视觉
