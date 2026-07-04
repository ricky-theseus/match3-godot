# ADR-0001: 项目目录结构与模块组织

## 状态
Proposed

## 日期
2026-06-30

## 引擎兼容性

| 字段 | 值 |
|------|-----|
| **引擎** | Godot 4.4.1 |
| **领域** | Core（项目结构） |
| **知识风险** | 低 |
| **参考文档** | docs/engine-reference/godot/VERSION.md |
| **版本外 API** | 无 |
| **需验证行为** | 无 |

## ADR 依赖

| 字段 | 值 |
|------|-----|
| **依赖** | 无 |
| **解锁** | ADR-0002（节点架构与依赖注入）、ADR-0005（元素类型系统） |
| **阻塞** | 无 |
| **排序说明** | 基础层决策，必须最先完成 |

## 上下文

### 问题陈述
项目需要一个清晰的代码组织方式，使 12 个系统的代码文件有明确的归属，模块边界可执行，导入规则可检查。此决策是所有编码工作的基础。

### 约束
- Godot C# 项目脚本放在 `scripts/` 目录下
- 关卡数据 JSON 放在 `assets/levels/` 下，通过 `GD.Load<JsonData>()` 加载
- 预制体场景放在 `scenes/prefabs/` 下（.tscn 文件）
- C# 模块使用 `using` 命名空间导入

### 需求
- 每个 GDD 系统对应一个明确的代码文件
- 共享类型和常量有统一位置
- 目录结构反映架构分层（基础层 → 核心层 → 玩法层 → 流程层 → 呈现层）
- 新开发者能快速定位任何系统的代码

## 决策

采用**按职责分目录**的方式组织代码。目录结构如下：

```
scenes/
  prefabs/
    NormalItem.tscn                -- 普通元素预制体（4 种类型共用）
    TargetSuitcase.tscn            -- 目标行李箱预制体
    RocketH.tscn                   -- 横向火箭道具预制体
    RocketV.tscn                   -- 纵向火箭道具预制体
    Bomb.tscn                      -- 炸弹道具预制体
    SpiralBomb.tscn                -- 螺旋炸弹道具预制体
assets/
  levels/
    level_1.json                   -- 关卡数据
scripts/
  core/
    ItemBase.cs                    -- 元素基类节点脚本
    GameConstants.cs               -- 全局常量（CELL_SIZE、ElementType 枚举、动画时长）
  config/
    LevelConfig.cs                 -- 关卡配置加载与解析
  factory/
    ElementFactory.cs              -- PackedScene → 实例创建 + 回收
  board/
    BoardManager.cs                -- 棋盘管理器（8x9 网格数据）
  gameplay/
    MatchDetector.cs               -- 三消检测器
    SwapController.cs              -- 交换控制器
    TargetTriggerSystem.cs         -- 目标触发系统
    PowerupSystem.cs               -- 道具系统
    GravityFillSystem.cs           -- 重力填充系统
  flow/
    ChainReactionSystem.cs         -- 连锁反应系统
  ui/
    UIManager.cs                   -- UI 管理器
    BoardView.cs                   -- 棋盘视图（数据 → 视觉映射）
    TopBarUI.cs                    -- 顶部收集栏
    FeedbackUI.cs                  -- 连击浮动文字
    WinPanel.cs                    -- 胜利面板
    PauseMenu.cs                   -- 暂停菜单
  effects/
    EffectSystem.cs                -- 特效系统（动画播放）
  GameManager.cs                   -- 游戏管理器（状态机 + 调度）
```

### 目录与架构层映射

| 目录 | 架构层 | 说明 |
|------|--------|------|
| `scripts/core/` | 共享 | 跨层公共类型和常量 |
| `scripts/config/` | 基础层 (Layer 0) | 关卡数据加载 |
| `scripts/factory/` | 基础层 (Layer 0) | 元素实例化 |
| `scripts/board/` | 核心层 (Layer 1) | 棋盘数据操作 |
| `scripts/gameplay/` | 玩法层 (Layer 2) | 三消/交换/触发/道具/重力 |
| `scripts/flow/` | 流程层 (Layer 3) | 消除循环编排 |
| `scripts/ui/` | 呈现层 (Layer 4) | 界面元素 |
| `scripts/effects/` | 呈现层 (Layer 4) | 动画特效 |
| `scripts/GameManager.cs` | 核心层 (Layer 1) | 全局状态机 |

### 导入规则

1. **下层不导入上层**: `core/`、`config/`、`factory/`、`board/` 不导入 `gameplay/`、`flow/`、`ui/`、`effects/`
2. **同层可互相导入**: `gameplay/` 内的文件可以互相导入（但实际通过棋盘交互，不直接依赖）
3. **上层可导入下层**: `flow/` 可导入 `gameplay/` 和 `board/`；`ui/` 可导入 `board/`
4. **`core/` 被所有层导入**: `GameConstants.cs` 和 `ItemBase.cs` 是公共依赖
5. **`GameManager.cs` 可导入所有层**: 作为调度器，它在初始化时引用所有子系统

### 文件命名规则

- 每个文件导出一个同名类（如 `BoardManager.cs` 导出 `class BoardManager`）
- 使用 PascalCase 命名
- 一个文件一个类，不合并多个类到同一文件

## 备选方案

### 方案 B: 按系统分目录
- **描述**: 每个系统一个独立文件夹，包含组件、逻辑、类型等子文件
- **优点**: 高内聚，系统边界更清晰
- **缺点**: 本项目每个系统只有一个文件，按系统分目录会产生大量只含一个文件的目录
- **拒绝原因**: 过度工程化，不适合 Demo 级别项目

### 方案 C: 扁平结构
- **描述**: 所有 .cs 文件直接放在 `scripts/` 下
- **优点**: 最简单，无导入路径复杂度
- **缺点**: 12+ 个文件平铺，无法体现架构分层，难以定位
- **拒绝原因**: 无法反映 5 层架构，不利于维护

## 后果

### 正面
- 目录结构直接反映架构分层，新开发者一目了然
- 每个文件职责单一，定位快速
- 导入规则可机械性检查（下层不导入上层）
- 扩展时只需在对应目录添加文件

### 负面
- 部分目录初期只有一个文件（如 `config/`、`factory/`）
- 需要开发者记住目录与架构层的对应关系

### 风险
- **风险**: 随着系统增加，`gameplay/` 目录可能膨胀
- **缓解**: 如果某个玩法系统需要多文件，可在 `gameplay/` 下创建子目录

## GDD 需求覆盖

| GDD 系统 | 需求 | 本 ADR 如何覆盖 |
|----------|------|----------------|
| 关卡配置 | JSON 文件路径 `assets/levels/` | 目录结构中明确 `assets/levels/` |
| 元素工厂 | 预制体引用 | 目录结构中明确 `scenes/prefabs/` |
| 全部 12 个系统 | 每个系统有对应的代码文件 | 目录结构中每个系统一个 .cs 文件 |

## 性能影响
- **CPU**: 无影响（纯组织结构）
- **内存**: 无影响
- **加载时间**: 无影响（Godot 按需加载脚本）

## 迁移计划
不适用（新项目，无现有代码需迁移）。

## 验证标准
- 所有 12 个 GDD 系统都能在目录结构中找到对应文件
- `GD.Load<JsonData>()` 能正确加载 `assets/levels/` 下的 JSON
- PackedScene 引用在编辑器中可正常绑定

## 关联决策
- 主架构文档: `docs/architecture/architecture.md`
- 后续 ADR-0002 将定义节点间依赖注入的具体模式
