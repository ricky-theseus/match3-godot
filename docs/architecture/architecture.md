# 行李箱收集三消游戏 — 主架构文档

## 文档状态
- **版本**: 2.0
- **最后更新**: 2026-06-30
- **作者**: ricky_theseusa
- **引擎**: Godot 4.4.1 + C# (.NET 9.0)
- **覆盖 GDD**: 12 个系统 GDD（关卡配置、元素工厂、棋盘、游戏管理器、三消检测、交换、目标触发、道具、重力填充、连锁反应、UI、特效）
- **引用 ADR**: ADR-0001 ~ ADR-0006（全部已完成）

---

## 引擎知识差距总结

引擎: Godot 4.4.1。LLM 训练数据完整覆盖 4.x 稳定分支。版本外风险: **低**。本项目使用的所有 API（Node2D、Control、Tween、ResourceLoader、Input、Label、GPUParticles2D）均为稳定分支。无高/中风险领域。

---

## 技术需求基线

提取自 12 个 GDD | 共 37 条需求

| 需求编号 | GDD | 需求描述 | 领域 |
|----------|-----|----------|------|
| TR-LC-001 | 关卡配置 | 通过 `GD.Load<JsonData>()` 加载 JSON | 资源 |
| TR-LC-002 | 关卡配置 | LevelData 数据结构（棋盘尺寸、目标位置、道具配置等） | 数据 |
| TR-LC-003 | 关卡配置 | 状态机: 空闲 → 加载中 → 就绪 → 错误 | 核心 |
| TR-EF-001 | 元素工厂 | 类型到预制体的映射表（9 种类型） | 资源 |
| TR-EF-002 | 元素工厂 | `CreateItem(type, row, col, parent)` → ItemBase | 核心 |
| TR-EF-003 | 元素工厂 | `ReturnItemToPool(item)` → 销毁节点 | 核心 |
| TR-BS-001 | 棋盘系统 | 8x9 `ItemBase[,]` 二维数组 | 数据 |
| TR-BS-002 | 棋盘系统 | 增删改查: GetElement/SetElement/SwapElements/RemoveElement | 核心 |
| TR-BS-003 | 棋盘系统 | 处理中状态拒绝外部交换请求 | 核心 |
| TR-BS-004 | 棋盘系统 | 胜利条件判定委托给目标触发系统 | 核心 |
| TR-GM-001 | 游戏管理器 | 有限状态机: 加载中/初始化/空闲/处理中/胜利/暂停 | 核心 |
| TR-GM-002 | 游戏管理器 | 初始化顺序: 配置 → 棋盘 → 子系统 → UI → 初始匹配检测 | 核心 |
| TR-GM-003 | 游戏管理器 | 主循环由交换系统的回调驱动 | 核心 |
| TR-MD-001 | 三消检测 | 横向 + 纵向扫描连续 ≥3 个相同类型元素 | 逻辑 |
| TR-MD-002 | 三消检测 | 仅 4 种普通元素参与检测；行李箱/道具不参与 | 逻辑 |
| TR-MD-003 | 三消检测 | 返回 MatchGroup[]（只检测不消除） | 逻辑 |
| TR-SW-001 | 交换系统 | 触摸输入（InputEventScreenTouch）+ 20px 滑动阈值 | 输入 |
| TR-SW-002 | 交换系统 | 屏幕坐标转网格坐标 | 输入 |
| TR-SW-003 | 交换系统 | 有效性判定: 产生三消或触发道具 | 逻辑 |
| TR-SW-004 | 交换系统 | 无效交换严格回退（Rule A） | 逻辑 |
| TR-TT-001 | 目标触发 | 相邻触发（Rule A）: 检查消除位置的 4 个相邻格 | 逻辑 |
| TR-TT-002 | 目标触发 | 连锁触发（Rule C）: 连锁反应中同样适用相邻触发 | 逻辑 |
| TR-TT-003 | 目标触发 | 使用 HashSet 去重防止同时触发重复计数 | 逻辑 |
| TR-PU-001 | 道具系统 | 匹配生成4种道具: 横向火箭/纵向火箭/炸弹(3x3)/螺旋炸弹(2x2) | 逻辑 |
| TR-PU-002 | 道具系统 | 不直接消除行李箱；通过相邻触发机制收集 | 逻辑 |
| TR-PU-003 | 道具系统 | 范围内的其他道具被消除但不触发（防止连锁爆炸） | 逻辑 |
| TR-GF-001 | 重力填充 | 逐列重力下落；行李箱不受重力影响 | 逻辑 |
| TR-GF-002 | 重力填充 | 填充仅生成随机普通元素（不生成道具） | 逻辑 |
| TR-GF-003 | 重力填充 | 返回位移数据 + 新元素数据供动画使用 | 数据 |
| TR-CR-001 | 连锁反应 | 核心循环: 检测 → 消除 → 触发 → 重力 → 填充 → 重复 | 核心 |
| TR-CR-002 | 连锁反应 | 最大连锁次数 MAX_CHAIN_REACTION = 10 | 核心 |
| TR-CR-003 | 连锁反应 | 道具效果在标准循环之前先执行 | 核心 |
| TR-UI-001 | UI 系统 | 顶部栏: "X / 36" 计数器 + 缩放动画 | UI |
| TR-UI-002 | UI 系统 | 反馈UI: "Combo xN" 浮动文字（从 2 开始显示） | UI |
| TR-UI-003 | UI 系统 | 胜利面板 + 暂停菜单 | UI |
| TR-UI-004 | UI 系统 | 棋盘视图: 数据 → 视觉节点映射 | UI |
| TR-FX-001 | 特效系统 | 9 个动画接口，全部返回 Task | 动画 |
| TR-FX-002 | 特效系统 | 动画时长为唯一权威数据源 | 动画 |
| TR-FX-003 | 特效系统 | 粒子系统未绑定时降级为简单动画 | 动画 |

---

## 系统分层图

```
┌──────────────────────────────────────────────────────────┐
│  呈现层 (Layer 4)                                        │
│  ┌──────────────────┐  ┌──────────────────┐             │
│  │  UI 系统           │  │  特效系统          │             │
│  │  (棋盘视图,        │  │  (动画编排,        │             │
│  │   顶部栏,          │  │   Tween/粒子)      │             │
│  │   连击反馈,        │  │                   │             │
│  │   胜利面板)        │  │                   │             │
│  └──────────────────┘  └──────────────────┘             │
├──────────────────────────────────────────────────────────┤
│  流程层 (Layer 3)                                        │
│  ┌──────────────────────────────────────────────┐       │
│  │  连锁反应系统                                  │       │
│  │  (消除流程编排核心循环)                         │       │
│  └──────────────────────────────────────────────┘       │
├──────────────────────────────────────────────────────────┤
│  玩法层 (Layer 2)                                        │
│  ┌───────────┐ ┌───────────┐ ┌───────────┐             │
│  │ 三消检测   │ │ 交换系统   │ │ 目标触发   │             │
│  └───────────┘ └───────────┘ └───────────┘             │
│  ┌───────────┐ ┌───────────┐                            │
│  │ 道具系统   │ │ 重力填充   │                            │
│  └───────────┘ └───────────┘                            │
├──────────────────────────────────────────────────────────┤
│  核心层 (Layer 1)                                        │
│  ┌─────────────────────┐  ┌─────────────────────┐       │
│  │  棋盘系统             │  │  游戏管理器           │       │
│  │  (8x9 网格数据)       │  │  (状态机, 调度器)     │       │
│  └─────────────────────┘  └─────────────────────┘       │
├──────────────────────────────────────────────────────────┤
│  基础层 (Layer 0)                                        │
│  ┌─────────────────────┐  ┌─────────────────────┐       │
│  │  关卡配置             │  │  元素工厂             │       │
│  │  (JSON → 数据)        │  │  (PackedScene → 实例) │       │
│  └─────────────────────┘  └─────────────────────┘       │
├──────────────────────────────────────────────────────────┤
│  平台层: Godot 4.4.1                                     │
│  (Node2D, Control, Tween, ResourceLoader, Input, Label)  │
└──────────────────────────────────────────────────────────┘
```

**分层规则:**
- 下层永远不导入上层
- 玩法层系统之间不直接通信，通过流程层（连锁反应）或核心层（棋盘）交互
- 呈现层为只读；监听状态变化但不修改游戏数据
- 特效系统可跨层调用，但自身不持有任何游戏状态

---

## 模块所有权

| 模块 | 独占数据 | 对外暴露 | 消费数据 | 引擎 API |
|------|----------|----------|----------|----------|
| 关卡配置 | JSON 数据、LevelData 对象 | `LoadLevel()`、`GetConfig()` | 文件系统 | `GD.Load<JsonData>()` |
| 元素工厂 | PackedScene 映射表 | `CreateItem()`、`ReturnItemToPool()` | PackedScene 资源 | `PackedScene.Instantiate<Node2D>()`、`AddChild()` |
| 棋盘管理器 | 二维数组 `ItemBase[,]` | `GetElement/SetElement/Swap/Remove/ForEach/IsInBounds/CheckWinCondition` | 关卡配置数据、元素工厂 | 无（纯数据层） |
| 游戏管理器 | 游戏状态机、子系统生命周期 | `Pause/Resume/ResetLevel` | 关卡配置、棋盘、全部子系统 | `GetTree()` |
| 三消检测器 | 无（纯逻辑） | `DetectAllMatches()` → MatchGroup[] | 棋盘管理器 | 无 |
| 交换控制器 | 触摸状态、交换状态机 | `OnValidSwap` 回调 | 棋盘管理器、三消检测器 | `_UnhandledInput()` |
| 目标触发系统 | 已收集计数、去重 HashSet | `FindTriggeredTargets()`、`CollectTargets()`、`GetCollectedCount()` | 棋盘管理器 | 无 |
| 道具系统 | 效果范围计算逻辑 | `GetAffectedPositions()`、`ExecutePowerupEffect()` | 棋盘管理器 | 无 |
| 重力填充系统 | 无（纯逻辑） | `ApplyGravityAndFill()` → (moves, newItems) | 棋盘管理器、元素工厂 | 无 |
| 连锁反应系统 | 循环状态、连锁计数 | `ProcessEliminationFlow()` → Task | 全部玩法层、特效系统 | 无 |
| UI 管理器 + 棋盘视图 | UI 节点引用、视觉映射 | `UpdateCounter()`、`ShowWinPanel()`、节点引用 | 游戏管理器、目标触发、连锁反应 | `Label`、`Control` |
| 特效系统 | 动画时长（唯一权威） | 9 个 `Play*Animation()` → Task | 棋盘视图（节点引用） | `CreateTween()`、`GPUParticles2D` |

---

## 数据流

### 游戏初始化
```
游戏管理器 (加载中)
  → 关卡配置.LoadLevel(id) → LevelData
  → 棋盘管理器.Init(levelData, factory)
    → 元素工厂.CreateItem() × 72 (行 0-4: 普通元素, 行 5-7: 行李箱)
    → 放置关卡预设的道具
  → 子系统初始化: 三消检测器、交换控制器、目标触发、道具、重力填充、连锁反应
  → UI 系统.Init(boardView)
  → 初始匹配扫描 → 如有匹配: 重新随机化行 0-3
  → 游戏管理器 → 空闲
```

### 核心游戏循环（有效交换后）
```
交换控制器 → OnValidSwap(posA, posB) 回调
  → 游戏管理器: 空闲 → 处理中
  → 连锁反应.ProcessEliminationFlow(posA, posB):
    [0] 如果 posA/posB 有道具 → 执行道具效果 → 触发相邻目标
    [1] matches = 三消检测器.DetectAllMatches()
    [2] 如果为空 → 跳出循环
    [3] eliminatedPositions = 去重所有匹配位置
    [4] await 特效系统.PlayEliminationAnimation(eliminatedPositions)
    [5] 棋盘管理器.RemoveElement() 移除每个位置
    [6] triggered = 目标触发.FindTriggeredTargets(eliminatedPositions)
    [7] 如果有触发:
          目标触发.CollectTargets(triggered)
          await 特效系统.PlayCollectionAnimation(triggered)
    [8] result = 重力填充.ApplyGravityAndFill()
    [9] await 特效系统.PlayGravityAnimation(result.moves)
    [10] await 特效系统.PlayFillAnimation(result.newItems)
    → 回到 [1]
  → 连锁反应 → 游戏管理器: OnEliminationComplete(chainCount)
  → 游戏管理器.CheckWinCondition()
    → 胜利: 处理中 → 胜利
    → 未胜利: 处理中 → 空闲
```

### 无效交换
```
交换控制器: 无三消 + 无道具触发
  → 棋盘管理器.SwapElements()（数据交换回原位）
  → await 特效系统.PlayRollbackAnimation()
  → 交换控制器 → 等待中（不通知游戏管理器）
```

### 暂停 / 恢复 / 重置
```
暂停:   游戏管理器 空闲 → 暂停, 交换控制器禁用, 所有输入忽略
恢复:   游戏管理器 暂停 → 空闲, 交换控制器重新启用
重置:   任意状态 → 加载中, 清空全部子系统状态, 重新加载关卡
```

---

## API 边界

### 目录结构
```
scripts/
  core/
    ItemBase.cs              -- 元素基类（类型、位置、可移动、可消除）
    GameConstants.cs         -- 格子尺寸、元素类型枚举、动画时长常量
  config/
    LevelConfig.cs           -- JSON 加载 + LevelData 解析
  factory/
    ElementFactory.cs        -- PackedScene → 实例创建 + 回收
  board/
    BoardManager.cs          -- 8x9 网格数据操作（纯数据层）
  gameplay/
    MatchDetector.cs         -- 横纵 ≥3 检测（纯逻辑）
    SwapController.cs        -- 触摸输入、交换验证、回退
    TargetTriggerSystem.cs   -- 相邻触发 + 收集计数
    PowerupSystem.cs         -- 道具效果范围计算(火箭/炸弹/螺旋炸弹)
    GravityFillSystem.cs     -- 逐列重力 + 顶部填充（纯逻辑）
  flow/
    ChainReactionSystem.cs   -- 消除循环编排器
  ui/
    UIManager.cs             -- UI 面板显示/隐藏管理
    BoardView.cs             -- 棋盘数据 → 视觉节点映射
    TopBarUI.cs              -- "X / 36" 计数器显示
    FeedbackUI.cs            -- "Combo xN" 浮动文字
    WinPanel.cs              -- 胜利界面 + 重新开始/下一关按钮
    PauseMenu.cs             -- 暂停遮罩 + 继续/重新开始
  effects/
    EffectSystem.cs          -- 全部动画播放（Tween + 粒子）
  GameManager.cs             -- 状态机 + 初始化 + 调度
```

### 关键接口定义

```csharp
// --- 共享类型 (GameConstants.cs) ---
public record struct Position(int Row, int Col);

public enum ElementType
{
    Pudding, Pillow, Leaf, Lamp,      // 普通元素（参与三消）
    Suitcase,                          // 行李箱（目标）
    RocketH, RocketV, Bomb, SpiralBomb // 道具
}

public class MatchGroup
{
    public enum Direction { Horizontal, Vertical }
    public Direction MatchDirection;
    public ElementType ElementType;
    public List<Position> Positions;
}

public record MoveData(Position From, Position To, ItemBase Item);
public record NewItemData(Position Position, ItemBase Item);

public class LevelData
{
    public int LevelId;
    public (int Rows, int Cols) BoardSize;
    public int TargetCount;
    public List<Position> TargetPositions;
    public List<(int Row, int Col, ElementType Type)> NormalItems;
    public List<(int Row, int Col, string Type, string? Direction)> Powerups;
    public (string Type, int TargetCount) WinCondition;
}

// --- 元素基类 (ItemBase.cs) ---
public partial class ItemBase : Node2D
{
    public ElementType ElementType { get; set; }
    public int Row { get; set; }
    public int Col { get; set; }
    public bool IsMovable { get; set; }
    public bool IsEliminable { get; set; }

    public void Init(ElementType type, int row, int col) { /* ... */ }
}

// --- 关卡配置 (LevelConfig.cs) ---
public partial class LevelConfig : Node
{
    public LevelData LoadLevel(int id);   // 加载关卡数据
    public LevelData GetConfig();          // 获取当前配置
}

// --- 元素工厂 (ElementFactory.cs) ---
public partial class ElementFactory : Node
{
    public ItemBase? CreateItem(ElementType type, int row, int col, Node parent);
    public void ReturnItemToPool(ItemBase item);
}

// --- 棋盘管理器 (BoardManager.cs) ---
public partial class BoardManager : Node
{
    public void Init(LevelData config, ElementFactory factory);
    public ItemBase? GetElement(int row, int col);
    public void SetElement(int row, int col, ItemBase item);
    public bool SwapElements(Position a, Position b);
    public void RemoveElement(int row, int col);
    public void ForEach(Action<ItemBase, int, int> callback);
    public bool IsEmpty(int row, int col);
    public bool IsInBounds(int row, int col);
    public bool CheckWinCondition(int targetCount);
}

// --- 三消检测器 (MatchDetector.cs) ---
public class MatchDetector
{
    public void Init(BoardManager board);
    public List<MatchGroup> DetectAllMatches();
}

// --- 交换控制器 (SwapController.cs) ---
public partial class SwapController : Node2D
{
    public void Init(BoardManager board, MatchDetector matchDetector, EffectSystem effectSystem);
    public void SetOnValidSwap(Action<Position, Position, bool> callback);
    public void Enable();
    public void Disable();
}

// --- 目标触发系统 (TargetTriggerSystem.cs) ---
public class TargetTriggerSystem
{
    public void Init(BoardManager board);
    public List<Position> FindTriggeredTargets(List<Position> eliminatedPositions);
    public void CollectTargets(List<Position> targets);
    public int GetCollectedCount();
    public void ResetCollectedCount();
}

// --- 道具系统 (PowerupSystem.cs) ---
public class PowerupSystem
{
    public void Init(BoardManager board);
    public List<Position> GetAffectedPositions(string type, Position pos, string? direction);
    public List<Position> ExecutePowerupEffect(string type, Position pos, string? direction);
}

// --- 重力填充系统 (GravityFillSystem.cs) ---
public class GravityFillSystem
{
    public void Init(BoardManager board, ElementFactory factory);
    public (List<MoveData> Moves, List<NewItemData> NewItems) ApplyGravityAndFill();
}

// --- 连锁反应系统 (ChainReactionSystem.cs) ---
public class ChainReactionSystem
{
    public void Init(ChainDeps deps);
    public async Task<(int ChainCount)> ProcessEliminationFlow(
        Position? swapPosA = null,
        Position? swapPosB = null);
}

public class ChainDeps
{
    public MatchDetector MatchDetector;
    public TargetTriggerSystem TargetTrigger;
    public PowerupSystem PowerupSystem;
    public GravityFillSystem GravityFill;
    public BoardManager Board;
    public EffectSystem EffectSystem;
}

// --- 特效系统 (EffectSystem.cs) ---
public partial class EffectSystem : Node
{
    public async Task PlayEliminationAnimation(List<Position> positions);
    public async Task PlayCollectionAnimation(List<Position> targets);
    public async Task PlayGravityAnimation(List<MoveData> moves);
    public async Task PlayFillAnimation(List<NewItemData> newItems);
    public async Task PlaySwapAnimation(Position posA, Position posB);
    public async Task PlayRollbackAnimation(Position posA, Position posB);
    public async Task PlayRocketEffect(List<Position> positions, string direction);
    public async Task PlayBombEffect(Position center);
    public async Task PlaySpiralBombEffect(List<Position> positions);
}

// --- 游戏管理器 (GameManager.cs) ---
public partial class GameManager : Node2D
{
    // 状态机: 加载中 → 初始化 → 空闲 ⇄ 处理中 → 胜利
    //                          空闲 ⇄ 暂停
    public void Pause();
    public void Resume();
    public void ResetLevel();
}
```

### 依赖注入模式

所有子系统通过游戏管理器在 `_Ready()` 阶段调用 `Init()` 方法接收依赖。不使用服务定位器，不使用全局单例。Godot 脚本使用 `[Export]` 绑定编辑器可配置引用（PackedScene、UI 节点）。

```
GameManager (_Ready 阶段):
  levelConfig = GetNode<LevelConfig>("LevelConfig")
  board = boardNode.GetNode<BoardManager>("BoardManager")
  factory = boardNode.GetNode<ElementFactory>("ElementFactory")

  board.Init(levelData, factory)
  matchDetector.Init(board)
  swapController.Init(board, matchDetector, effectSystem)
  targetTrigger.Init(board)
  powerupSystem.Init(board)
  gravityFill.Init(board, factory)
  chainReaction.Init(new ChainDeps { MatchDetector, TargetTrigger, PowerupSystem, GravityFill, Board, EffectSystem })
  uiManager.Init(board, targetTrigger, chainReaction)
```

---

## ADR 审计

全部 6 个 ADR 已完成。

| ADR 编号 | 标题 | 状态 |
|----------|------|------|
| ADR-0001 | 项目目录结构与模块组织 | Proposed |
| ADR-0002 | 节点架构与依赖注入策略 | Proposed |
| ADR-0003 | 数据层与表现层分离模式 | Proposed |
| ADR-0004 | 事件通信机制 | Proposed |
| ADR-0005 | 元素类型系统与 ItemBase 继承结构 | Proposed |
| ADR-0006 | 动画编排与异步时序 | Proposed |

---

## 架构原则

1. **数据与视觉分离**: 所有游戏逻辑操作纯数据（棋盘管理器的二维数组）。视觉表现（棋盘视图）是只读投影。数据先变更，动画后播放。
2. **单一职责**: 每个系统只负责一件事。三消检测器只检测不消除，目标触发只触发不管重力，连锁反应编排但不实现具体逻辑。
3. **依赖向下流动**: 依赖只从上层流向下层。玩法层系统之间不直接调用，通过棋盘管理器（共享数据）或连锁反应（编排）通信。
4. **动画即 Task**: 所有视觉效果返回 Task。编排者（连锁反应/交换控制器）await 完成后再继续，确保数据与视觉同步。
5. **配置驱动**: 棋盘尺寸、目标位置、道具放置、胜利条件全部来自 JSON。代码中除了引擎级常量（CELL_SIZE）外无魔法数字。

---

## 开放问题

| 编号 | 描述 | 优先级 | 解决路径 |
|------|------|--------|----------|
| QQ-01 | 元素使用对象池还是直接创建/销毁 | 低 | ADR-0005（元素类型系统） |
| QQ-02 | 是否使用 Godot 信号系统进行跨系统通信 | 中 | ADR-0004（事件通信机制） |
| QQ-03 | 初始匹配重新随机化的重试策略（多少次后输出警告） | 低 | 实现细节 |
