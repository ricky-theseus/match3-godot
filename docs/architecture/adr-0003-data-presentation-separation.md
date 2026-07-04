# ADR-0003: 数据层与表现层分离模式

## 状态
Proposed

## 日期
2026-06-30

## 引擎兼容性

| 字段 | 值 |
|------|-----|
| **引擎** | Godot 4.4.1 |
| **领域** | Core（架构模式） |
| **知识风险** | 低 |
| **参考文档** | docs/engine-reference/godot/VERSION.md |
| **版本外 API** | 无 |
| **需验证行为** | 无 |

## ADR 依赖

| 字段 | 值 |
|------|-----|
| **依赖** | ADR-0002（节点架构与依赖注入） |
| **解锁** | 无 |
| **阻塞** | 无 |
| **排序说明** | 依赖 ADR-0002 确定节点间连接方式后，定义数据与视觉的分离规则 |

## 上下文

### 问题陈述
三消游戏的核心循环中，数据变更（消除、重力、填充）和视觉表现（动画、特效）紧密耦合是常见的混乱来源。需要明确：谁持有真实数据？视觉层如何获取数据？动画在何时播放？数据与视觉如何保持同步？

### 约束
- BoardManager 持有 `ItemBase[,]` 二维数组，是唯一数据源
- BoardView 负责将数据映射为视觉节点，但不修改数据
- 所有动画返回 Task，编排者等待完成后才进行下一步
- ItemBase 继承 Godot 的 Node2D，同时持有数据属性和视觉节点

### 需求
- 数据变更必须先于动画执行
- 视觉层是数据的只读投影
- 动画期间数据已经处于最终状态
- 测试纯逻辑系统时不需要创建任何视觉节点

## 决策

采用 **数据先行、视觉跟随** 的分离模式。

### 核心规则

1. **BoardManager 是唯一数据源**: 二维数组 `ItemBase[,]` 是游戏的真实状态。任何逻辑判断（能否消除、是否胜利、道具范围）都基于此数组，不参考视觉状态。

2. **BoardView 是只读投影**: BoardView 监听数据变化，将数据状态映射为视觉节点。BoardView 不持有独立的游戏状态，不修改 BoardManager 的数据。

3. **数据立即变更，动画异步播放**: 消除时先从数组中移除元素，再播放消除动画。重力时先更新数组位置，再播放下落动画。动画是"追赶"数据状态的视觉表现。

### 分离边界

| 层 | 组件 | 职责 | 持有状态 |
|----|------|------|----------|
| 纯数据 | BoardManager | 二维数组增删改查 | `ItemBase[,]` |
| 纯数据 | MatchDetector | 扫描数组检测匹配 | 无 |
| 纯数据 | TargetTriggerSystem | 检查相邻格触发 | 已收集计数 |
| 纯数据 | PowerupSystem | 计算效果范围 | 无 |
| 纯数据 | GravityFillSystem | 计算重力和填充 | 无 |
| 纯数据 | ChainReactionSystem | 编排消除循环 | 循环状态 |
| 视觉 | BoardView | 数据→节点映射 | 节点引用映射 |
| 视觉 | TopBarUI | 显示计数器 | UI 节点引用 |
| 视觉 | FeedbackUI | 显示连击文字 | UI 节点引用 |
| 视觉 | EffectSystem | 播放动画 | 无（引用 BoardView 节点） |
| 混合 | SwapController | 触摸输入（读取数据 → 驱动视觉） | 触摸状态 |
| 混合 | GameManager | 状态机（读取数据 → 驱动 UI） | 游戏状态 |

### 数据流向

```
核心循环中的典型一帧:

[数据阶段] ChainReactionSystem
  → board.RemoveElement()            // 数组立即变更
  → targetTrigger.CollectTargets()   // 计数立即更新
  → gravityFill.ApplyGravityAndFill() // 数组立即重排

[视觉阶段] EffectSystem
  → await PlayEliminationAnimation()  // 播放消除动画
  → await PlayCollectionAnimation()   // 播放收集飞行
  → await PlayGravityAnimation()      // 播放下落动画
  → await PlayFillAnimation()         // 播放填充滑入

数据已经到达终态 → 动画追赶到视觉终态 → 进入下一帧
```

### ItemBase 的双重角色

ItemBase 继承 `Node2D`，同时包含：
- **数据属性**: `ElementType`、`Row`、`Col`、`IsMovable`、`IsEliminable`
- **视觉引用**: `this`（Node2D 本身就是场景树中的节点）

这不违反分离原则。ItemBase 是"数据实体碰巧有视觉表现"。纯逻辑系统只读取 ItemBase 的数据属性，不操作节点属性（Position、Scale 等）。只有 EffectSystem 和 BoardView 操作节点属性。

### 测试验证

```csharp
// 测试 MatchDetector 时不需要任何视觉组件
var board = new MockBoardManager();
board.SetElement(0, 0, CreateMockItem(ElementType.Pudding));
board.SetElement(0, 1, CreateMockItem(ElementType.Pudding));
board.SetElement(0, 2, CreateMockItem(ElementType.Pudding));

var detector = new MatchDetector();
detector.Init(board);
var matches = detector.DetectAllMatches();
// 验证 matches 包含正确的 MatchGroup，无需创建任何 Node
```

## 备选方案

### 方案 B: 事件驱动同步
- **描述**: 数据变更时发出事件，视觉层监听事件自动同步
- **优点**: 完全自动化，数据与视觉始终一致
- **缺点**: 无法控制动画时序，多变更同时发生时动画冲突
- **拒绝原因**: 三消游戏需要精确的动画编排顺序，自动同步无法满足

### 方案 C: ECS 架构
- **描述**: 使用 Godot 的节点系统做完整 ECS 分离
- **优点**: 理论上最纯粹的分离
- **缺点**: Demo 规模过度设计，ECS 的学习曲线和样板代码量大
- **拒绝原因**: 项目规模不需要，简单的数据/视觉两层分离已足够

## 后果

### 正面
- 纯逻辑系统可独立单元测试，不依赖引擎
- 动画时序由编排者显式控制，不会出现竞态
- 数据状态可断言、可回放
- 视觉层可整体替换（换皮）不影响逻辑

### 负面
- 数据变更后视觉状态短暂"落后"，需要确保动画追赶到正确终态
- SwapController 和 GameManager 作为"混合"层需要同时处理数据和视觉
- 调试时需要在数据日志和视觉表现之间建立对应关系

### 风险
- **风险**: BoardView 的节点映射与实际数据不同步
- **缓解**: BoardView 提供 `SyncWithBoard()` 方法，在动画完成后强制同步一次

## GDD 需求覆盖

| GDD 系统 | 需求 | 本 ADR 如何覆盖 |
|----------|------|----------------|
| 棋盘系统 | 8x9 二维数组为唯一数据源 | BoardManager 独占数组，BoardView 只做投影 |
| 特效系统 | 9 个动画接口返回 Task | 动画在数据变更后异步播放 |
| 连锁反应 | 核心循环编排 | 数据阶段→视觉阶段 的交替执行 |
| 游戏管理器 | 状态机驱动 | 读取数据状态决定转换 |

## 性能影响
- **CPU**: 无额外开销（分离是逻辑组织，不是运行时开销）
- **内存**: BoardView 持有节点映射表，约 72 个条目，可忽略
- **加载时间**: 无影响

## 迁移计划
不适用（新项目）。

## 验证标准
- MatchDetector、TargetTriggerSystem、PowerupSystem、GravityFillSystem 的单元测试不创建任何 Godot Node
- EffectSystem 的所有动画方法返回 Task
- BoardView 不包含任何修改 BoardManager 数据的代码
- 消除→收集→重力→填充 的动画顺序严格遵守

## 关联决策
- ADR-0002: 依赖注入决定谁持有谁的引用
- ADR-0004: 事件通信机制（数据层如何通知视觉层）
- ADR-0006: 动画编排与异步时序（Task 链的具体模式）
