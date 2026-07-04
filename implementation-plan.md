# Match3 Godot 完整游戏实现计划

## Context

match3-godot 是一款基于 Godot 4.4.1 + C# 的行李箱收集三消游戏。设计文档体系完整（16 个 GDD + 6 个 ADR + 架构文档），但代码实现仅完成约 25%——基础层（LevelConfig, ElementFactory, BoardManager, GameConstants, ItemBase）和核心层框架（GameManager 状态机）已搭建，**整个玩法层、流程层、呈现层均未实现**，游戏无法运行核心循环。

本次实现目标：按 GDD 规范完成所有未实现系统，包括动态棋盘渲染（替换硬编码 Tile 节点），使游戏达到完整可玩状态。

---

## 实现任务

### Task 1: 玩法层 — 三消检测 + 目标触发 + 重力填充 + 道具系统

创建 `scripts/gameplay/` 目录下的 4 个纯逻辑系统。这些系统无相互依赖，可并行实现。

**新建文件**:
- `scripts/gameplay/MatchDetector.cs` — 横向+纵向扫描 ≥3 连续相同普通元素，返回 `List<MatchGroup>`。仅 4 种普通元素参与检测，行李箱/道具/null 跳过。
- `scripts/gameplay/TargetTriggerSystem.cs` — 接收消除位置列表，检查 4 邻域行李箱，HashSet 去重，执行收集（移除+计数）。提供 `FindTriggeredTargets()` / `CollectTargets()` / `GetCollectedCount()` / `ResetCollectedCount()`。
- `scripts/gameplay/GravityFillSystem.cs` — 逐列从底部向上扫描空位，可移动元素下落填补，顶部空位由工厂创建随机普通元素填充。返回 `(List<MoveData>, List<NewItemData>)`。行李箱不受重力。
- `scripts/gameplay/PowerupSystem.cs` — 4 种道具效果范围计算（火箭整行/列、炸弹 3x3、螺旋炸弹 2x2 + 随机落点）。提供 `GetAffectedPositions()` / `ExecutePowerupEffect()` / `DetectPowerupGeneration()`。道具效果范围内其他道具消除但不触发（螺旋炸弹落点例外）。

**修改文件**: 无

**依赖**: BoardManager, ElementFactory, GameConstants（均已实现）

---

### Task 2: 呈现层 — BoardView 动态棋盘 + EffectSystem 特效

创建动态棋盘渲染和特效系统。

**新建文件**:
- `scripts/ui/BoardView.cs` — 数据驱动的棋盘视觉映射。根据 BoardManager 数据动态创建 Tile 背景 Sprite2D 和元素节点。提供 `GetItemNode(row, col)` 供 EffectSystem 获取节点引用。初始化时清除 game.tscn 中硬编码的 72 个 Tile 节点，改为动态生成。
- `scripts/effects/EffectSystem.cs` — 所有动画播放，返回 `Task`。核心接口：
  - `PlayEliminationAnimation(positions)` — 缩小+淡出 0.2s
  - `PlayCollectionAnimation(targets)` — 飞向顶部栏 0.35s
  - `PlayGravityAnimation(moves)` — 平滑下落 0.2s (bounceOut)
  - `PlayFillAnimation(newItems)` — 顶部外滑入 0.15s
  - `PlaySwapAnimation(posA, posB)` — 互换 0.15s
  - `PlayRollbackAnimation(posA, posB)` — 回退 0.15s
  - `PlayRocketEffect/BombEffect/SpiralBombEffect` — 道具特效 0.3s
  - 粒子未绑定时降级为 Tween 简单动画

**修改文件**:
- `scenes/game.tscn` — 移除 72 个硬编码 Tile 节点，添加 BoardView 和 EffectSystem 节点引用

**依赖**: BoardManager, ElementFactory, GameConstants, ItemBase

---

### Task 3: 流程层 — 连锁反应系统 + 交换控制器

创建核心循环编排器和玩家输入系统。

**新建文件**:
- `scripts/flow/ChainReactionSystem.cs` — 消除循环编排器。`ProcessEliminationFlow(posA?, posB?)` 返回 `Task<int>`：
  1. 如果 posA/posB 有道具 → 先执行道具效果 → 触发相邻目标
  2. 循环（最多 MAX_CHAIN_REACTION=10 次）：检测匹配 → 检测道具生成 → 收集消除位置（去重）→ await 消除动画 → 移除元素 → 放置生成道具 → 触发相邻目标 → await 收集动画 → 重力+填充 → await 重力/填充动画 → 回到检测
  3. 返回 chainCount
  - 依赖: MatchDetector, TargetTriggerSystem, PowerupSystem, GravityFillSystem, BoardManager, EffectSystem（通过 ChainDeps 注入）
- `scripts/gameplay/SwapController.cs` — 触摸输入处理。监听 `_UnhandledInput`：
  - 触摸按下记录起始位置+网格坐标
  - 触摸释放计算滑动方向和距离，≥20px 阈值触发交换
  - 合法性检查：范围内、相邻、都可移动、游戏状态 Idle
  - 道具组合检测：两个都是道具 → 不交换，在目标位置同时触发
  - 点击触发：道具上点击（<20px 滑动）→ 原位触发
  - 有效性判定：交换后调用 MatchDetector，无匹配则回退
  - 提供 `SetOnValidSwap(Action<GridPosition, GridPosition, bool>)` 回调

**依赖**: Task 1（全部玩法层系统）+ Task 2（EffectSystem）

---

### Task 4: 呈现层 — UI 系统

创建完整的 UI 管理组件。

**新建文件**:
- `scripts/ui/UIManager.cs` — UI 面板管理，显示/隐藏 WinPanel、PauseMenu。监听 GameManager 状态变化。
- `scripts/ui/TopBarUI.cs` — "X / 33" 计数器显示 + 缩放动画（1.0→1.3→1.0, 0.2s）。监听 TargetTriggerSystem 收集事件。
- `scripts/ui/FeedbackUI.cs` — "Combo xN" 浮动文字（从 2 开始显示），向上飘动+淡出，1.5s 自动消失。
- `scripts/ui/WinPanel.cs` — 胜利界面："关卡完成" 标题 + 统计 + "重新开始"/"下一关" 按钮。
- `scripts/ui/PauseMenu.cs` — 暂停遮罩 + "继续"/"重新开始" 按钮。

**修改文件**:
- `scenes/game.tscn` — 添加 UIManager、TopBarUI、FeedbackUI、WinPanel、PauseMenu 节点

**依赖**: GameManager, TargetTriggerSystem, BoardManager

---

### Task 5: GameManager 补全 + game.tscn 集成

将所有子系统连接起来，使游戏完整可运行。

**修改文件**:
- `scripts/GameManager.cs` — 补全所有 TODO：
  - `_Ready()` 中初始化全部子系统并注入依赖（MatchDetector, SwapController, TargetTriggerSystem, PowerupSystem, GravityFillSystem, ChainReactionSystem, UIManager）
  - `ResolveInitialMatches()` 调用 MatchDetector 检测并重新随机化
  - `OnValidSwap()` 调用 `ChainReactionSystem.ProcessEliminationFlow()`
  - `OnEliminationComplete()` 检查胜利条件（从 TargetTriggerSystem 获取收集数）
  - `ResetLevel()` 重置所有子系统状态
  - 状态转换时通知 UIManager
- `scenes/game.tscn` — 添加 SwapController、ChainReactionSystem 等节点引用，确保节点树完整

**依赖**: Task 1-4 全部完成

---

### Task 6: 编译验证 + 构建测试

验证项目能成功编译并在 Godot 中运行。

- 运行 `dotnet build` 确认无编译错误
- 检查所有脚本引用和节点路径正确
- 确认 game.tscn 场景结构完整

**依赖**: Task 5 完成

---

## 并行策略

```
Task 1 (玩法层4系统) ──┐
                       ├──> Task 3 (连锁反应+交换) ──┐
Task 2 (BoardView+特效) ┘                            ├──> Task 5 (集成) ──> Task 6 (验证)
Task 4 (UI系统) ─────────────────────────────────────┘
```

- **Task 1 + Task 2 + Task 4** 可并行（无相互依赖）
- **Task 3** 需等 Task 1 和 Task 2 完成
- **Task 5** 需等 Task 1-4 全部完成
- **Task 6** 最后执行

---

## 关键编码约定

1. **命名空间**: 不使用命名空间，所有类全局可见（与现有代码一致）
2. **Godot 脚本**: 继承 Node/Node2D 的类使用 `partial class`，纯逻辑类使用普通 `class`
3. **依赖注入**: 通过 `Init()` 方法注入，不使用单例或服务定位器
4. **数据类型**: 使用 `GridPosition`（已有）、`MatchGroup`（已有）、`MoveData`（已有）、`NewItemData`（已有）
5. **动画**: 全部返回 `Task`，使用 Godot `Tween` API
6. **日志**: `GD.Print("[ClassName] 消息")` 格式
7. **数据与视觉分离**: 玩法层只操作数据，不操作节点属性（Position/Scale 等）

---

## 验证策略

1. **Task 1 验证**: 编译通过 + 单元测试逻辑（MatchDetector 检测正确性）
2. **Task 2 验证**: 编译通过 + BoardView 动态生成棋盘格子
3. **Task 3 验证**: 编译通过 + 核心循环可运行（交换→消除→重力→填充→连锁）
4. **Task 4 验证**: 编译通过 + UI 面板正确显示/隐藏
5. **Task 5 验证**: 完整游戏流程可运行（初始化→交换→消除→收集→胜利/失败）
6. **Task 6 验证**: `dotnet build` 零错误，Godot 编辑器可打开场景无报错
