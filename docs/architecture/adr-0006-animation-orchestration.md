# ADR-0006: 动画编排与异步时序

## 状态
Proposed

## 日期
2026-06-30

## 引擎兼容性

| 字段 | 值 |
|------|-----|
| **引擎** | Godot 4.4.1 |
| **领域** | Animation（动画编排） |
| **知识风险** | 低 |
| **参考文档** | docs/engine-reference/godot/VERSION.md |
| **版本外 API** | CreateTween()、GPUParticles2D |
| **需验证行为** | Tween 的 Task 化封装 |

## ADR 依赖

| 字段 | 值 |
|------|-----|
| **依赖** | ADR-0003（数据层与表现层分离）、ADR-0004（事件通信机制） |
| **解锁** | 无 |
| **阻塞** | 无 |
| **排序说明** | 依赖 ADR-0003 确定数据先行模式后，定义动画如何与数据同步 |

## 上下文

### 问题陈述
三消游戏的核心循环中，动画必须按严格顺序播放：消除 → 收集 → 重力 → 填充。每个动画必须在下一个开始前完成。同时，动画时长是特效系统的独占数据（TR-FX-002），其他系统不持有时间常量。

需要决定：如何编排异步动画？如何处理动画失败或超时？如何确保数据与视觉同步？

### 约束
- Godot 的 `CreateTween()` API 基于信号通知完成，不直接返回 Task
- 需要封装为 Task 以支持 async/await
- 动画时长常量由 EffectSystem 独占管理
- 连锁反应系统（ChainReactionSystem）是动画的主要编排者
- 粒子系统可能未绑定（降级场景）

### 需求
- 覆盖 TR-FX-001（9 个动画接口返回 Task）
- 覆盖 TR-FX-002（动画时长唯一权威）
- 覆盖 TR-FX-003（粒子未绑定时降级）
- 动画顺序严格：消除 → 收集 → 重力 → 填充
- 交换动画和回退动画独立于核心循环

## 决策

采用 **Task 链式编排 + Tween Task 封装** 的模式。

### Tween Task 封装

Godot 的 `CreateTween()` 使用 `Finished` 信号通知完成。封装为 Task：

```csharp
private Task TweenPropertyToValue(Node node, string property, Variant finalValue, double duration)
{
    var tcs = new TaskCompletionSource();
    var tween = CreateTween();
    tween.TweenProperty(node, property, finalValue, duration)
         .SetTrans(Tween.TransitionType.Quad)
         .SetEasing(Tween.EaseType.Out);
    tween.Finished += () => tcs.SetResult();
    return tcs.Task;
}
```

### 动画时长常量

```csharp
// GameConstants.cs — 动画时长（唯一权威）
public static class AnimationDurations
{
    public const double Elimination = 0.2;      // 消除缩放+淡出
    public const double Collection = 0.35;       // 行李箱飞行到计数器
    public const double Gravity = 0.2;           // 重力下落
    public const double Fill = 0.15;             // 填充滑入
    public const double Swap = 0.15;             // 交换
    public const double Rollback = 0.15;         // 无效交换回退
    public const double RocketEffect = 0.3;      // 火箭光柱
    public const double BombEffect = 0.3;        // 炸弹爆炸(3x3)
    public const double SpiralBombEffect = 0.3;  // 螺旋炸弹旋转
}
```

### EffectSystem 接口实现

```csharp
public partial class EffectSystem : Node
{
    // 消除动画：缩放至 0 + 淡出
    public async Task PlayEliminationAnimation(List<Position> positions)
    {
        var nodes = GetNodesForPositions(positions);
        var tasks = nodes.Select(node =>
            TweenPropertyToValue(node, "scale", new Vector2(0, 0), AnimationDurations.Elimination)
        );
        await Task.WhenAll(tasks);
    }

    // 收集飞行：行李箱节点飞向顶部计数器
    public async Task PlayCollectionAnimation(List<Position> targets)
    {
        var counterNode = GetCounterNode();
        var tasks = targets.Select(target =>
        {
            var node = GetNodeAtPosition(target);
            return TweenPropertyToValue(node, "position", counterNode.GlobalPosition, AnimationDurations.Collection);
        });
        await Task.WhenAll(tasks);
    }

    // 重力下落：节点移动到新的 y 坐标
    public async Task PlayGravityAnimation(List<MoveData> moves)
    {
        var tasks = moves.Select(move =>
        {
            var node = move.Item;
            var targetY = RowToY(move.To.Row);
            return TweenPropertyToValue(node, "position:y", targetY, AnimationDurations.Gravity);
        });
        await Task.WhenAll(tasks);
    }

    // 填充滑入：新元素从顶部滑入目标位置
    public async Task PlayFillAnimation(List<NewItemData> newItems)
    {
        var tasks = newItems.Select(item =>
        {
            var node = item.Item;
            var targetY = RowToY(item.Position.Row);
            // 初始位置在棋盘上方
            node.Position = new Vector2(ColToX(item.Position.Col), GetTopY());
            return TweenPropertyToValue(node, "position:y", targetY, AnimationDurations.Fill);
        });
        await Task.WhenAll(tasks);
    }

    // 交换动画
    public async Task PlaySwapAnimation(Position posA, Position posB)
    {
        var nodeA = GetNodeAtPosition(posA);
        var nodeB = GetNodeAtPosition(posB);
        await Task.WhenAll(
            TweenPropertyToValue(nodeA, "position", PosToVec(posB), AnimationDurations.Swap),
            TweenPropertyToValue(nodeB, "position", PosToVec(posA), AnimationDurations.Swap)
        );
    }

    // 回退动画
    public async Task PlayRollbackAnimation(Position posA, Position posB)
    {
        await PlaySwapAnimation(posB, posA);
    }

    // 道具特效
    public async Task PlayRocketEffect(List<Position> positions, string direction)
    {
        var nodes = GetNodesForPositions(positions);
        var tasks = nodes.Select(node =>
            TweenPropertyToValue(node, "modulate:a", 0f, AnimationDurations.RocketEffect)
        );
        await Task.WhenAll(tasks);
    }

    public async Task PlayBombEffect(Position center)
    {
        var node = GetNodeAtPosition(center);
        PlayParticle(node, "bomb-particle");
        await TweenPropertyToValue(node, "scale", new Vector2(2, 2), AnimationDurations.BombEffect);
    }

    public async Task PlaySpiralBombEffect(List<Position> positions)
    {
        var nodes = GetNodesForPositions(positions);
        var tasks = nodes.Select(node =>
            TweenPropertyToValue(node, "rotation", Mathf.Tau, AnimationDurations.SpiralBombEffect)
        );
        await Task.WhenAll(tasks);
    }
}
```

### 粒子降级策略

```csharp
private void PlayParticle(Node node, string particleName)
{
    var particle = node.GetNodeOrNull<GPUParticles2D>("Particle");
    if (particle != null)
    {
        particle.Restart();
    }
    // 无粒子时不做额外处理，Tween 动画本身提供视觉效果
}
```

### 编排模式（ChainReactionSystem 视角）

```csharp
public async Task<(int ChainCount)> ProcessEliminationFlow(
    Position? swapPosA = null, Position? swapPosB = null)
{
    int chainCount = 0;

    // 处理交换位置的道具效果（如果有）
    if (swapPosA.HasValue || swapPosB.HasValue)
    {
        await ExecuteSwapPowerups(swapPosA, swapPosB);
    }

    while (chainCount < GameConstants.MaxChainReaction)
    {
        var matches = _matchDetector.DetectAllMatches();
        if (matches.Count == 0) break;

        chainCount++;
        var positions = DeduplicatePositions(matches);

        // 1. 数据变更
        foreach (var pos in positions)
            _board.RemoveElement(pos.Row, pos.Col);

        var triggered = _targetTrigger.FindTriggeredTargets(positions);
        if (triggered.Count > 0)
            _targetTrigger.CollectTargets(triggered);

        var gravityResult = _gravityFill.ApplyGravityAndFill();

        // 2. 视觉追赶（严格按顺序）
        await _effectSystem.PlayEliminationAnimation(positions);
        if (triggered.Count > 0)
            await _effectSystem.PlayCollectionAnimation(triggered);
        await _effectSystem.PlayGravityAnimation(gravityResult.Moves);
        await _effectSystem.PlayFillAnimation(gravityResult.NewItems);

        // 3. 通知 UI 更新
        OnChainUpdate?.Invoke(chainCount);
    }

    return (chainCount);
}
```

### 错误处理

```csharp
// 动画超时保护
public static async Task<T> WithTimeout<T>(Task<T> task, int milliseconds, T fallback)
{
    var delayTask = Task.Delay(milliseconds);
    var completed = await Task.WhenAny(task, delayTask);
    if (completed == delayTask) return fallback;
    return await task;
}

// 使用示例（可选，Demo 阶段可暂不实现）
await WithTimeout(
    _effectSystem.PlayEliminationAnimation(positions),
    2000, // 2秒超时
    Task.CompletedTask
);
```

## 备选方案

### 方案 B: 回调链
- **描述**: 每个动画完成后通过回调触发下一个动画
- **优点**: 不需要 Task 封装
- **缺点**: 回调地狱，难以维护，错误处理困难
- **拒绝原因**: async/await 比回调链更清晰

### 方案 C: 时间轴（AnimationPlayer）
- **描述**: 使用 Godot 的 AnimationPlayer 创建时间轴动画
- **优点**: 可视化编辑，适合复杂动画
- **缺点**: 动画内容由代码动态决定（位置、目标节点），时间轴无法预设
- **拒绝原因**: 三消游戏的动画目标位置每帧不同，必须代码驱动

## 后果

### 正面
- 动画编排代码扁平、可读（async/await）
- 动画时长集中在 EffectSystem，修改全局节奏只需改一处
- 每个动画独立可测试（传入 mock 节点）
- 粒子降级不影响流程

### 负面
- Tween Task 封装需要额外代码（约 15 行工具函数）
- 同时播放多个动画时 Task.WhenAll 的内存开销（72 个节点的 Tween 同时运行）
- 动画时长硬编码在常量中，不支持运行时动态调整

### 风险
- **风险**: Tween 被意外中断（节点销毁）导致 Task 永不完成
- **缓解**: 在节点销毁时手动 SetResult 所有待处理的 TaskCompletionSource，或添加超时保护

## GDD 需求覆盖

| GDD 系统 | 需求 | 本 ADR 如何覆盖 |
|----------|------|----------------|
| 特效系统 | TR-FX-001 9 个动画接口返回 Task | EffectSystem 9 个 async Task 方法 |
| 特效系统 | TR-FX-002 动画时长唯一权威 | AnimationDurations 常量在 EffectSystem 中 |
| 特效系统 | TR-FX-003 粒子降级 | PlayParticle() 检查 GPUParticles2D 存在性 |
| 连锁反应 | TR-CR-001 核心循环编排 | ProcessEliminationFlow() async/await 链 |
| 交换系统 | TR-SW-004 无效交换回退 | PlayRollbackAnimation() |

## 性能影响
- **CPU**: Tween 引擎内部处理，72 个节点同时 Tween 无压力
- **内存**: 每个 Tween 对象约 200 字节，72 个 = 14KB，可忽略
- **加载时间**: 无影响（动画在运行时按需创建）

## 迁移计划
不适用（新项目）。

## 验证标准
- EffectSystem 的 9 个动画方法全部返回 Task
- AnimationDurations 常量只在 EffectSystem / GameConstants 中定义
- ChainReactionSystem 的 ProcessEliminationFlow() 使用 async/await 而非回调
- 消除→收集→重力→填充 的动画顺序严格遵循
- 粒子系统未绑定时不抛出错误

## 关联决策
- ADR-0003: 数据先行模式决定动画在数据变更后播放
- ADR-0004: 动画完成通过 Task 通知编排者，不使用事件
- ADR-0005: ItemBase 的 Node2D 属性是动画操作的目标
