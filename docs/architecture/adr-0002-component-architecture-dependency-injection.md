# ADR-0002: 节点架构与依赖注入策略

## 状态
Proposed

## 日期
2026-06-30

## 引擎兼容性

| 字段 | 值 |
|------|-----|
| **引擎** | Godot 4.4.1 |
| **领域** | Core（节点系统） |
| **知识风险** | 低 |
| **参考文档** | docs/engine-reference/godot/VERSION.md |
| **版本外 API** | 无 |
| **需验证行为** | 无 |

## ADR 依赖

| 字段 | 值 |
|------|-----|
| **依赖** | ADR-0001（项目目录结构） |
| **解锁** | ADR-0003（数据层与表现层分离） |
| **阻塞** | 无 |
| **排序说明** | 依赖 ADR-0001 的目录结构确定文件位置后，定义节点间如何连接 |

## 上下文

### 问题陈述
12 个系统需要一种方式互相引用和通信。需要决定：使用全局单例、服务定位器、还是显式依赖注入？节点如何获取对其他节点的引用？

### 约束
- Godot 脚本通过 `GetNode<T>()` 或 `[Export]` 获取引用
- 游戏管理器是场景树中的根节点脚本，负责初始化所有子系统
- 不使用第三方依赖注入框架
- 初始化顺序必须确定且可控

### 需求
- 子系统不自创建或查找依赖
- 依赖关系在初始化时显式建立
- 测试时可替换依赖（传入 mock）
- 运行时不依赖全局状态

## 决策

采用 **GameManager 集中初始化 + Init() 方法注入** 的模式。

### 场景结构

```
场景根节点 (Node2D)
  ├── GameManager (GameManager.cs)        -- 全局调度器
  ├── LevelConfig (LevelConfig.cs)         -- 关卡配置节点
  ├── BoardNode (Node2D)
  │   ├── BoardManager (BoardManager.cs)   -- 棋盘数据
  │   ├── BoardView (BoardView.cs)         -- 棋盘视觉
  │   └── ElementContainer (Node2D)        -- 元素节点容器
  ├── SwapController (SwapController.cs)   -- 交换输入
  ├── EffectSystem (EffectSystem.cs)       -- 特效播放
  └── UINode (Control)
      ├── UIManager (UIManager.cs)         -- UI 管理
      ├── TopBarUI (TopBarUI.cs)
      ├── FeedbackUI (FeedbackUI.cs)
      ├── WinPanel (WinPanel.cs)
      └── PauseMenu (PauseMenu.cs)
```

### 初始化流程

GameManager 在 `_Ready()` 中执行以下初始化：

```csharp
// 1. 获取节点引用（通过 GetNode 或 [Export] 绑定）
var levelConfig = GetNode<LevelConfig>("LevelConfig");
var boardNode = GetNode<Node2D>("BoardNode");
var boardManager = boardNode.GetNode<BoardManager>("BoardManager");
var elementFactory = boardNode.GetNode<ElementFactory>("ElementFactory");
var effectSystem = GetNode<EffectSystem>("EffectSystem");
var swapController = GetNode<SwapController>("SwapController");

// 2. 加载关卡数据
var levelData = levelConfig.LoadLevel(levelId);

// 3. 按依赖顺序初始化各子系统
boardManager.Init(levelData, elementFactory);

// 4. 初始化纯逻辑系统（非节点，普通类）
var matchDetector = new MatchDetector();
matchDetector.Init(boardManager);

var targetTrigger = new TargetTriggerSystem();
targetTrigger.Init(boardManager);

var powerupSystem = new PowerupSystem();
powerupSystem.Init(boardManager);

var gravityFill = new GravityFillSystem();
gravityFill.Init(boardManager, elementFactory);

// 5. 初始化编排器
var chainReaction = new ChainReactionSystem();
chainReaction.Init(new ChainDeps
{
    MatchDetector = matchDetector,
    TargetTrigger = targetTrigger,
    PowerupSystem = powerupSystem,
    GravityFill = gravityFill,
    Board = boardManager,
    EffectSystem = effectSystem
});

// 6. 初始化交换控制器（需要棋盘和检测器）
swapController.Init(boardManager, matchDetector, effectSystem);
swapController.SetOnValidSwap(OnValidSwap);

// 7. 初始化 UI
var uiManager = uiNode.GetNode<UIManager>("UIManager");
uiManager.Init(boardManager, targetTrigger, chainReaction);

// 8. 初始化匹配检测 → 如需要则重新随机化
ResolveInitialMatches();

// 9. 进入空闲状态
SetState(GameState.Idle);
```

### 节点 vs 普通类

| 类型 | 实现方式 | 说明 |
|------|----------|------|
| 需要访问 Godot 节点/生命周期的 | `partial class : Node2D` 或 `: Node` | GameManager, BoardManager, BoardView, SwapController, EffectSystem, UIManager, LevelConfig, ElementFactory |
| 纯逻辑，不需要节点的 | 普通 `class` | MatchDetector, TargetTriggerSystem, PowerupSystem, GravityFillSystem, ChainReactionSystem |

### 规则

1. **不使用全局单例**: 没有 `Instance` 静态属性，所有引用通过 Init() 注入
2. **不使用服务定位器**: 不通过名称或类型全局查找节点
3. **纯逻辑系统不用 Node**: MatchDetector 等不需要 `_Process()` 或节点引用，使用普通类
4. **Init() 只调用一次**: 重置时通过 `ResetLevel()` 清空状态，不重新 Init()
5. **[Export] 用于编辑器绑定**: PackedScene 引用、UI 节点引用通过 `[Export]` 在编辑器中拖入

## 备选方案

### 方案 B: 全局单例模式
- **描述**: 每个系统提供 `static Instance` 属性
- **优点**:  anywhere 都能访问，代码简洁
- **缺点**: 隐式依赖，测试困难，初始化顺序不可控
- **拒绝原因**: 违反显式依赖原则，不利于测试和维护

### 方案 C: 事件总线
- **描述**: 所有系统通过全局事件总线通信
- **优点**: 完全解耦
- **缺点**: 数据流难以追踪，调试困难，对 Demo 规模过度设计
- **拒绝原因**: 项目规模不需要，直接回调更清晰

## 后果

### 正面
- 依赖关系显式可控，代码审查时一目了然
- 测试时可传入 mock 对象
- 初始化顺序集中管理，避免循环依赖
- 纯逻辑系统不绑定引擎生命周期，更纯粹

### 负面
- GameManager 的 `_Ready()` 方法较长（约 30 行初始化代码）
- 新增子系统需要修改 GameManager 的初始化代码

### 风险
- **风险**: GameManager 成为"上帝类"
- **缓解**: GameManager 只做初始化和状态调度，不实现业务逻辑

## GDD 需求覆盖

| GDD 系统 | 需求 | 本 ADR 如何覆盖 |
|----------|------|----------------|
| 游戏管理器 | 初始化顺序: 配置→棋盘→子系统→UI→初始匹配 | 初始化流程步骤 1-9 明确定义 |
| 游戏管理器 | 根节点脚本，挂载在场景根节点 | 场景结构中 GameManager 在根节点 |
| 全部子系统 | 需要获取棋盘引用 | 通过 Init(boardManager) 注入 |

## 性能影响
- **CPU**: 无影响（初始化只在启动时执行一次）
- **内存**: 无影响
- **加载时间**: 无影响

## 迁移计划
不适用（新项目）。

## 验证标准
- 所有子系统通过 Init() 接收依赖，无 `Instance` 调用
- 单元测试中可传入 mock BoardManager 测试 MatchDetector
- GameManager 初始化完成后，所有子系统处于 Ready 状态

## 关联决策
- ADR-0001: 目录结构决定文件位置
- ADR-0003: 数据层与表现层分离（BoardManager vs BoardView）
- ADR-0004: 事件通信机制（直接回调 vs 事件总线）
