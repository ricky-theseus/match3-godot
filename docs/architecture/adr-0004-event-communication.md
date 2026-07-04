# ADR-0004: 事件通信机制

## 状态
Proposed

## 日期
2026-06-30

## 引擎兼容性

| 字段 | 值 |
|------|-----|
| **引擎** | Godot 4.4.1 |
| **领域** | Core（系统通信） |
| **知识风险** | 低 |
| **参考文档** | docs/engine-reference/godot/VERSION.md |
| **版本外 API** | 无 |
| **需验证行为** | 无 |

## ADR 依赖

| 字段 | 值 |
|------|-----|
| **依赖** | ADR-0002（节点架构与依赖注入）、ADR-0003（数据层与表现层分离） |
| **解锁** | 无 |
| **阻塞** | 无 |
| **排序说明** | 依赖 ADR-0002 确定依赖注入方式后，明确系统间通信的具体手段 |

## 上下文

### 问题陈述
12 个系统之间需要通信。例如：
- 消除完成后通知 UI 更新计数器
- 连锁反应完成后通知 GameManager 检查胜利条件
- 交换控制器需要通知连锁反应开始处理

需要决定：使用全局事件总线、Godot 信号系统、还是直接回调/引用？

### 约束
- 系统间依赖已通过 ADR-0002 的 Init() 注入建立
- 数据层与视觉层已通过 ADR-0003 分离
- 项目规模是 Demo（单关卡），不需要高度解耦
- Godot 提供 `[Signal]` 信号系统，但全局事件总线会隐藏依赖关系

### 需求
- 通信路径在代码中可读、可追踪
- 不引入隐式依赖
- 对 Demo 规模不过度设计
- 支持异步通知（如动画完成后回调）

## 决策

采用 **直接回调 + 方法引用** 的通信方式，不使用事件总线。

### 通信分类

| 通信类型 | 机制 | 示例 |
|----------|------|------|
| **同步调用** | 直接方法调用 | ChainReactionSystem → matchDetector.DetectAllMatches() |
| **异步等待** | await Task | ChainReactionSystem → await effectSystem.PlayEliminationAnimation() |
| **回调通知** | Action 委托（Init 时注入） | SwapController → OnValidSwap 回调 → GameManager |
| **状态轮询** | getter 方法 | GameManager → targetTrigger.GetCollectedCount() |

### 具体通信路径

```
GameManager
  ├── ChainReactionSystem.ProcessEliminationFlow()     // 异步调用
  ├── TargetTriggerSystem.GetCollectedCount()           // 状态轮询
  ├── BoardManager.CheckWinCondition()                  // 状态查询
  └── SwapController.Enable() / Disable()               // 状态控制

SwapController
  └── OnValidSwap 回调 → GameManager                    // 回调通知

ChainReactionSystem
  ├── MatchDetector.DetectAllMatches()                  // 同步调用
  ├── TargetTriggerSystem.FindTriggeredTargets()        // 同步调用
  ├── TargetTriggerSystem.CollectTargets()              // 同步调用
  ├── PowerupSystem.ExecutePowerupEffect()              // 同步调用
  ├── GravityFillSystem.ApplyGravityAndFill()           // 同步调用
  ├── BoardManager.RemoveElement()                      // 同步调用
  ├── EffectSystem.Play*Animation()                     // 异步等待
  └── OnChainComplete 回调 → GameManager                // 回调通知

UIManager
  ├── TargetTriggerSystem.GetCollectedCount()           // 状态轮询
  ├── BoardManager.GetElement()                         // 状态查询（BoardView 用）
  └── ChainReactionSystem（监听 chainCount 更新 Combo） // 回调注册
```

### 回调注册模式

```csharp
// SwapController: 有效交换回调
swapController.SetOnValidSwap((posA, posB, hasPowerup) =>
{
    SetState(GameState.Processing);
    chainReaction.ProcessEliminationFlow(posA, posB)
        .ContinueWith(task => OnEliminationComplete(task.Result.ChainCount));
});

// ChainReactionSystem: 连锁完成通过 Task 返回值
// 这里选择 Task 返回值而非回调，因为只有一个消费者
```

### 不使用事件总线的理由

1. **依赖已显式建立**: ADR-0002 的 Init() 注入已经建立了所有系统间的引用关系，不需要额外的事件通道
2. **通信路径可追踪**: 直接调用和回调在代码中可以跳转（F12），事件总线需要全局搜索
3. **类型安全**: 回调委托有明确的 C# 类型签名，事件总线的 payload 需要类型断言
4. **Demo 规模**: 12 个系统的通信量不大，不需要解耦

### Godot 信号的使用场景

唯一使用 Godot `[Signal]` 的场景是 **触摸输入**，通过 `_UnhandledInput()` 处理：

```csharp
public partial class SwapController : Node2D
{
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventScreenTouch touch)
        {
            if (touch.Pressed) OnTouchStart(touch.Position);
            else OnTouchEnd(touch.Position);
        }
        else if (@event is InputEventScreenDrag drag)
        {
            OnTouchDrag(drag.Position);
        }
    }
}
```

不使用 Godot 信号做系统间通信。

## 备选方案

### 方案 B: 全局事件总线
- **描述**: 创建全局 EventBus，所有系统 emit/on 事件
- **优点**: 完全解耦，新增监听者无需修改发送方
- **缺点**: 依赖隐式，数据流难以追踪，payload 类型不安全
- **拒绝原因**: Demo 规模不需要，违反显式依赖原则

### 方案 C: Godot 信号跨系统通信
- **描述**: 使用引擎内置 [Signal] 做系统间事件传递
- **优点**: 无需自建机制，引擎原生支持
- **缺点**: 与方案 B 类似的隐式依赖问题，且信号需要实例传递
- **拒绝原因**: 不如直接回调清晰

### 方案 D: 信号槽（Signal/Slot）
- **描述**: 使用第三方信号库或自建轻量 Signal 类
- **优点**: 类型安全的多播回调
- **缺点**: 引入额外依赖或代码，多播能力在 Demo 中用不到
- **拒绝原因**: 过度设计，单一消费者场景用回调即可

## 后果

### 正面
- 通信路径完全可追踪，代码审查一目了然
- 类型安全，回调参数有明确的 C# 类型
- 与 ADR-0002 的依赖注入模式一致
- 调试时可以在回调处打断点，不需要搜索事件监听

### 负面
- 新增消费者时需要修改发送方代码（添加回调）
- GameManager 的回调注册代码集中在初始化阶段，略长
- 如果未来系统数量增长，回调网络可能变复杂

### 风险
- **风险**: 回调地狱（回调中嵌套回调）
- **缓解**: ChainReactionSystem 使用 async/await + Task 而非嵌套回调，保持代码扁平

## GDD 需求覆盖

| GDD 系统 | 需求 | 本 ADR 如何覆盖 |
|----------|------|----------------|
| 游戏管理器 | 主循环由交换回调驱动 | SwapController → OnValidSwap 回调 |
| 连锁反应 | 编排消除循环 | 直接调用各子系统方法 |
| UI 系统 | 更新计数器 | UIManager 转调 TargetTriggerSystem |
| 全部系统 | 系统间通信 | 直接回调 + 方法引用 |

## 性能影响
- **CPU**: 无额外开销（直接调用比事件分发更快）
- **内存**: 无额外开销（不需要维护事件监听列表）
- **加载时间**: 无影响

## 迁移计划
不适用（新项目）。如果未来系统数量增长到需要事件总线，可以在不修改现有代码的情况下引入（回调和事件可以共存）。

## 验证标准
- 不存在全局 EventBus 或单例事件中心
- 所有系统间通信可通过代码跳转追踪
- 回调函数有完整的 C# 类型定义
- 触摸输入使用 `_UnhandledInput()`，系统通信不使用信号

## 关联决策
- ADR-0002: 依赖注入决定 Init() 中传入哪些引用
- ADR-0003: 数据/视觉分离决定谁通知谁
- ADR-0006: 动画编排使用 async/await 而非回调链
