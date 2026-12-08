# Report Plan

## Meta
- **Type**: 游戏上线前数据分析与竞品综合评测报告
- **Topic**: 《血肉拼装塔》(Parasite Tower) 上线后数据指标体系 + 埋点方案 + 竞品全覆盖对比
- **Audience**: 独立开发者 / 发行决策者
- **Language**: 中文

## Design System

### Palette（暗黑生物朋克——贴合游戏主题，对比度均 ≥4.5:1）
- **Background** (`--bg`): `#0d1017`
- **Surface** (`--bg2`): `#161b26`
- **Text** (`--ink`): `#e9ebf1`
- **Text muted** (`--muted`): `#98a1b3`
- **Border** (`--rule`): `#2a3244`
- **Accent** (`--accent`): `#45d4c8`（生物青）
- **Accent 2** (`--accent2`): `#c069e8`（寄生紫）

### Typography
- **Heading font**: Tektur — 科技感几何无衬线，契合暗黑游戏气质（用于大标题/章节数字）
- **Body font**: Outfit + 系统中文栈（PingFang SC / Microsoft YaHei）— 中性现代
- **Mono font**: JetBrains Mono — 指标名/事件代码/埋点表
- **Heading style**: Tektur 大写字距 + 章节大号编号
- **Body size**: 15.5px / line-height 1.75

### Layout
- **Max width**: 1080px 居中单列，顶部粘性 TOC
- **Section spacing**: 3.2rem
- **Header style**: 深色 hero + 标题 + 关键结论徽章行

### Components
- h2: 左侧 accent 竖条 + Tektur 编号
- h3: accent2 色文字
- Callout: 左边框 4px accent + bg2 底
- Cards: bg2 + 1px rule 边框 + radius
- Metric display: 大数字 accent + 小标签 muted
- Tables: header 行 bg2 强调 + 行分隔 rule；包 .table-wrap
- SWOT: 2×2 网格卡片

### Visual personality
"暗黑生物朋克数据终端"——深墨背景 + 青紫双色强调 + 等宽代码点缀，像游戏内 UI 的外延。

## Structure
1. 执行摘要 — 三大核心结论
2. 产品现状盘点 — 系统构成 / 模式矩阵 / Meta 指标 / Analytics 现状
3. 北极星与指标体系 — 北极星 + 三层指标（获取/质量/平衡）
4. 新手转化漏斗 — Mermaid 漏斗 + 阶段指标定义
5. 留存基准与目标 — ECharts 行业基准 vs 目标线
6. 埋点落地方案 — 事件字典 P0/P1/P2 + 上报通道 + 看板分层
7. 竞品对比 — 品类标杆数据卡 + 雷达对比 + 题材空位分析
8. 商业化模式 — 三模式对比 + ARPDAU 基准 + 变现结构建议
9. SWOT 与上线建议 — 四象限 + P0 行动清单
10. Sources

## Visuals
| Visual | Type | Tool | Purpose |
|--------|------|------|---------|
| 新手漏斗 | Flowchart LR | Mermaid | S0-S4 阶段 → 首杀→首附身→首拼装→首Combo→完成 |
| 留存基准对照 | Grouped Bar | ECharts | 行业基准 vs 本作目标（D1/D7/D30） |
| 竞品雷达 | Radar | ECharts | 5 维对比：元气骑士/不思议迷宫/山海吞噬进化/本作 |
| ARPDAU 区间 | Horizontal Bar | ECharts | 品类 ARPDAU 基准区间 vs 本作预估 |

## Key Arguments
1. 品类容量已被验证（元气骑士 2 亿用户/收入 2 亿+），但"附身+器官拼装+污染"深度 roguelike 为市场空白位
2. 最大短板是数据基础：仅 2 处实装埋点（本地日志），上线前必须补齐 P0 漏斗，否则上线即盲飞
3. 商业化建议 rewarded 广告为主的混合变现 + TapTap 冷启动，ARPDAU 对标 $0.10-0.30 中度休闲区间
