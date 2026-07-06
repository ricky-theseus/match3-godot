# Match3Godot — 行李箱收集三消游戏

Godot 4.4.1 + C#（.NET 8.0）开发的手机/网页三消游戏。玩家通过交换相邻元素达成三消，收集棋盘上的行李箱目标，在有限步数内通关。

## 快速开始

```bash
# 用 Godot 4.4.1 mono 版打开项目根目录
D:\QuestProj\godot441\Godot_v4.4.1-stable_mono_win64.exe --path .
# 按 F5 运行
```

## 架构概览

项目采用 **5 层架构**，层与层之间严格单向依赖——下层绝不引用上层：

```
┌─────────────────────────────────────────┐
│  Layer 4: 呈现层                        │
│  BoardView · UIManager · EffectSystem   │
│  TopBarUI · FeedbackUI · Win/LosePanel  │
├─────────────────────────────────────────┤
│  Layer 3: 流程层                        │
│  ChainReactionSystem                    │
├─────────────────────────────────────────┤
│  Layer 2: 玩法层                        │
│  MatchDetector · PowerupSystem          │
│  GravityFillSystem · TargetTriggerSystem│
│  SwapController                         │
├─────────────────────────────────────────┤
│  Layer 1: 核心层                        │
│  BoardManager(8×9网格) · GameManager    │
│  (有限状态机) · ItemBase                │
├─────────────────────────────────────────┤
│  Layer 0: 基础层                        │
│  LevelConfig · ElementFactory           │
│  GameConstants                          │
└─────────────────────────────────────────┘
```

### Layer 0 — 基础层

- **GameConstants** — 棋盘尺寸、格子大小、动画时长、ElementType 枚举、GridPosition 等全局定义
- **LevelConfig** — 从 `assets/levels/level_N.json` 加载关卡数据
- **ElementFactory** — 贴图预加载 + 元素实例创建。维护 `TextureMap` 和 `MohuTextureMap`，新元素通过 `CreateItem()` 工厂方法生成

### Layer 1 — 核心层

- **BoardManager** — 纯数据层，8×9 网格（`ItemBase?[,]`），提供 CRUD、范围查询、边界检查。不继承 Node，可脱离 Godot 测试
- **GameManager** — 全局有限状态机（Loading → Initializing → Idle → Processing → Win/Lose），协调所有子系统初始化顺序，驱动游戏主循环
- **ItemBase** — 元素基类，继承 Node2D。每个元素持有类型、行列坐标、可移动/可消除属性，以及一个 Sprite 子节点用于显示

### Layer 2 — 玩法层

- **SwapController** — 处理触摸/鼠标输入，检测滑动方向，验证交换合法性。区分"道具点击触发"（短触）和"滑动交换"（长滑）
- **MatchDetector** — 纯逻辑匹配检测。支持横向/纵向 3-5 连、T/L 型、2×2 方块匹配，可跳过行李箱
- **PowerupSystem** — 纯逻辑道具系统。处理 4 种道具的生成条件（4 连→火箭、T/L→炸弹、2×2→螺旋桨）和效果范围（火箭整行/列、炸弹 3×3、螺旋桨十字+飞落）
- **GravityFillSystem** — 纯逻辑重力填充。元素下落后从顶部生成新随机元素，支持多列独立下落
- **TargetTriggerSystem** — 纯逻辑目标触发。消除元素时检测相邻行李箱并收集计数

### Layer 3 — 流程层

- **ChainReactionSystem** — 核心消除循环编排器。标准循环：检测匹配 → 生成道具 → 播放消除动画 → 删除数据 → 放置道具 → 触发相邻行李箱 → 重力填充 → 重复（最多 10 次连锁）。道具分支：计算范围 → 定位行李箱 → 播放特效 → 收集 → 执行效果 → 重力填充 → 进入标准循环

### Layer 4 — 呈现层

- **BoardView** — 数据到视觉的投影层。遍历 BoardManager 网格，为每个元素创建/更新 Sprite 节点
- **EffectSystem** — 动画编排。所有动画通过 Godot Tween + C# Task 实现（交换动画 0.15s、消除 0.2s、下落 0.2s、飞入 0.15s 等）
- **UIManager** — 面板管理（胜利/失败/暂停）
- **TopBarUI** — 顶部目标计数和步数显示

## 设计模式

### 依赖注入（不含容器）

所有子系统通过 `Init()` 方法接收依赖。`GameManager._Ready()` 中按顺序创建和注入：

```csharp
_boardManager = boardNode.GetNode<BoardManager>("BoardManager");
_elementFactory = boardNode.GetNode<ElementFactory>("ElementFactory");
_matchDetector = new MatchDetector();
_matchDetector.Init(_boardManager);
_swapController.Init(_boardManager, _matchDetector, _effectSystem, _powerupSystem, _elementFactory);
```

无全局单例，无 Service Locator，依赖关系在单一入口点显式管理。

### 数据/视觉分离

- **BoardManager**（纯数据）不继承 Node，只操作 `ItemBase?[,]` 网格
- **BoardView**（纯视觉）遍历 BoardManager 数据，在场景树中创建/更新 Sprite 节点
- **ItemBase** 同时持有数据和 Sprite 子节点，但逻辑层只读数据属性

### 异步动画编排

所有动画通过 `async Task` + Godot Tween 实现连续播放：

```csharp
await _effectSystem.PlaySwapAnimation(itemA, itemB, posA, posB);
// 动画完成后继续执行后续逻辑
var matches = _matchDetector.DetectAllMatches();
```

无回调地狱，无复杂的信号链。每种动画时长在 `GameConstants.AnimationDurations` 中统一管理。

### 纯逻辑系统可测试

MatchDetector、PowerupSystem、GravityFillSystem、TargetTriggerSystem、ChainReactionSystem 不继承 Godot.Node，配合 TestBoard（模拟网格）和 TestItem（模拟元素），可在标准 .NET 测试项目中运行：

```
tests/
  TestBoard.cs          — 模拟 8×9 网格
  TestLogicAdapters.cs  — 所有玩法系统的测试适配器
  *Tests.cs             — 7 个测试文件，共 64+ 个用例
```

运行测试：

```bash
dotnet test tests/Match3Tests.csproj
```

### 配置驱动

所有关卡数据存储在 JSON 文件中，无需硬编码：

```json
{
  "rows": 8, "cols": 9,
  "targetCount": 33, "maxSteps": 30,
  "board": [ ... ],
  "suitcases": [ ... ]
}
```

## 游戏规则

- **棋盘**：8 行 × 9 列，格子 50px，总尺寸 400×450
- **元素**：4 种普通元素（布丁/枕头/叶子/灯）、1 种目标（行李箱）、4 种道具
- **操作**：滑动交换相邻元素，点击触发道具
- **三消**：3 个及以上相同元素横/纵相连即消除，4 连/T/L/2×2 生成道具
- **道具**：
  - RocketH — 消除整行（Sprite 旋转 90°，贴图共用）
  - RocketV — 消除整列
  - Bomb — 3×3 范围爆炸
  - SpiralBomb — 十字消除 + 飞落至随机目标位置二次爆炸
- **胜利**：收集全部行李箱，消耗步数最少者评价最高
- **失败**：步数耗尽未收完全部行李箱

## 项目结构

```
match3-godot/
  scripts/
    GameManager.cs          全局状态机
    Main.cs                 入口
    board/BoardManager.cs   网格数据
    config/LevelConfig.cs   关卡配置
    core/GameConstants.cs   常量定义
    core/ItemBase.cs        元素基类
    effects/EffectSystem.cs 动画系统
    factory/ElementFactory.cs 工厂
    flow/ChainReactionSystem.cs 消除循环
    gameplay/MatchDetector.cs 匹配检测
    gameplay/PowerupSystem.cs 道具系统
    gameplay/GravityFillSystem.cs 重力填充
    gameplay/SwapController.cs 交换控制
    gameplay/TargetTriggerSystem.cs 目标触发
    ui/BoardView.cs         棋盘渲染
    ui/UIManager.cs         UI 管理
  assets/
    levels/level_N.json     关卡数据
    textures/               贴图资源
  tests/                    64+ 个单元测试
  scenes/game.tscn          主场景
```

## 技术约束

- 目标帧率：60 FPS
- 单次棋盘操作：<16ms
- 场景树节点：<200
- 单帧绘制调用：<30
- 内存：<100MB
- 加载时间：<3s

## 如何实现一个三消游戏

### 第一步：棋盘数据结构

创建 `ItemBase` 元素基类和 `BoardManager` 网格容器。网格是一个二维数组，每格存储一个元素引用。核心操作：获取、设置、交换、删除、越界检查。

### 第二步：匹配检测

实现 `MatchDetector` 扫描整个网格，找出横向和纵向连续 3 个及以上同类型元素的组合。支持 T/L 型和 2×2 方块检测。返回 `MatchGroup` 列表。

### 第三步：消除与填充

`ChainReactionSystem` 编排循环：检测匹配 → 确认消除位置 → 从网格删除 → 触发重力（元素下落）→ 顶部补充新元素 → 再次检测，直到无匹配。

### 第四步：道具系统

定义 4 种道具类型，每种有自己的生成条件（匹配长度/形状）和效果范围。4 连→火箭，T/L 消除→炸弹，2×2→螺旋桨。道具效果在消除流程中作为特殊路径处理。

### 第五步：交互控制

`SwapController` 处理触摸输入。短触（<20px 位移）判断为道具点击，长滑判断为交换。交换需要先检测是否合法（产生匹配或涉及道具），合法才执行后续消除流程。

### 第六步：呈现与动画

`BoardView` 将网格数据渲染到场景树。`EffectSystem` 驱动所有动画（交换、消除、下落、道具特效），使用 Godot Tween + async/await 串联。

### 第七步：关卡与 UI

JSON 定义关卡布局。`UIManager` 管理胜利/失败面板。`TopBarUI` 显示进度。目标追踪、步数计数、连锁反馈构成完整 UI 系统。
