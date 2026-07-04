# 游戏管理器

> **状态**: 设计中
> **作者**: ricky_theseusa
> **最后更新**: 2026-06-30
> **支柱对齐**: 流程控制 (串联全局游戏循环)

## 概述

游戏管理器是全局流程控制器，负责管理游戏的生命周期和状态流转。它协调各子系统的初始化顺序，驱动游戏主循环(等待输入 → 执行交换 → 消除流程 → 检查胜利/失败)，控制暂停/恢复/重置等操作。游戏管理器还负责追踪剩余步数，在每次有效交换后递减，并在步数耗尽时检查是否失败。游戏管理器不处理具体的消除逻辑或棋盘操作，而是作为调度者串联各系统。

## 玩家体验

玩家感受到的是“游戏流程顺畅、状态切换自然”。开始游戏时棋盘正确初始化、消除结束后能立即接受下一次操作、收集完所有行李箱后弹出胜利界面、步数耗尽未完成目标时弹出失败界面、暂停和恢复响应及时。这些体验由游戏管理器的状态机保证。

## 详细设计

### 核心规则

1. 游戏管理器为单例组件，挂载在场景根节点上
2. 游戏状态使用有限状态机，包含以下状态:
   - Loading: 正在加载关卡配置
   - Initializing: 正在初始化棋盘和各子系统
   - Idle: 等待玩家输入
   - Processing: 正在执行消除/重力/连锁反应流程
   - Win: 胜利状态，所有目标已收集
   - Lose: 失败状态，步数耗尽未完成目标
   - Paused: 暂停状态
3. 状态转换规则:
   - Loading → Initializing: 关卡配置加载完成
   - Initializing → Idle: 棋盘和所有子系统初始化完成
   - Idle → Processing: 玩家执行了有效交换，触发消除流程
   - Idle → Paused: 玩家点击暂停
   - Processing → Idle: 消除流程结束(无新连锁反应)，检查胜利和失败条件
   - Processing → Win: 消除流程结束后检查发现胜利条件满足
   - Processing → Lose: 消除流程结束后未胜利且步数耗尽
   - Paused → Idle: 玩家点击恢复
   - Win → Loading: 玩家选择重新开始或下一关
   - Lose → Loading: 玩家选择重新开始
4. 初始化顺序(在 Initializing 状态中执行):
   - 加载关卡配置 (调用关卡配置系统)
   - 初始化棋盘 (调用棋盘系统 init)
   - 初始化各子系统并注入依赖(MatchDetector, SwapController, TargetTriggerSystem, PowerupSystem, GravitySystem, ChainReactionSystem)
   - 初始化 UI 系统
   - 初始检测: 扫描是否有初始匹配，如有则重新随机化上半部分
5. 游戏主循环由 SwapController 的交换回调驱动:
   - SwapController 通知有效交换 → 状态切为 Processing
   - 剩余步数 -1
   - 调用 ChainReactionSystem.processEliminationFlow()
   - 流程结束后检查胜利条件
   - 未胜利则检查失败条件（步数耗尽）
   - 未胜利也未失败则状态切回 Idle
6. 提供 pause() / resume() 控制，暂停时禁止所有输入和自动流程
7. 提供 resetLevel() 控制，清空当前状态并重新加载当前关卡
8. 提供 checkWinCondition()，委托棋盘系统查询
9. 提供 checkLoseCondition()：剩余步数 <= 0 且未胜利时返回失败
10. 提供 getRemainingSteps()：返回当前剩余步数
11. 初始化时从关卡配置读取 maxSteps，设置剩余步数计数器

### 状态与转换

| 状态 | 描述 |
|------|------|
| Loading | 异步加载关卡 JSON |
| Initializing | 初始化棋盘、子系统、UI |
| Idle | 等待玩家操作，可接受交换请求 |
| Processing | 消除/重力/连锁反应流程执行中 |
| Win | 胜利，显示结算界面 |
| Lose | 失败，显示失败界面 |
| Paused | 暂停，冻结所有逻辑 |

转换:
- Loading → Initializing: 配置加载成功
- Initializing → Idle: 初始化完成
- Idle → Processing: 有效交换触发消除
- Idle → Paused: 暂停请求
- Processing → Idle: 消除完成，未胜利，步数未耗尽
- Processing → Win: 消除完成，胜利
- Processing → Lose: 消除完成，未胜利且步数耗尽
- Paused → Idle: 恢复请求
- Win → Loading: 重新开始/下一关
- Lose → Loading: 重新开始

### 与其他系统的交互

| 关联系统 | 交互方式 | 数据流向 |
|----------|----------|----------|
| 关卡配置系统 | 调用 loadLevel() 获取配置 | 游戏管理器 → 关卡配置: 请求加载; 关卡配置 → 游戏管理器: 返回 LevelConfig (含 maxSteps) |
| 棋盘系统 | 调用 init() 初始化棋盘; 调用 checkWinCondition() | 游戏管理器 → 棋盘: 初始化/查询 |
| 交换系统 | 注册交换结果回调 | 交换系统 → 游戏管理器: 通知有效/无效交换 |
| 连锁反应系统 | 调用 processEliminationFlow() | 游戏管理器 → 连锁反应: 启动消除流程 |
| UI系统 | 通知状态变化，更新显示 | 游戏管理器 → UI: 状态事件 |

## 公式

本系统无数学公式。状态机为纯逻辑控制。

## 边界情况

- **初始化时上半部分存在初始匹配**: 重新随机化上半部分普通元素，直到无初始匹配
- **Loading 状态收到暂停请求**: 忽略，加载不可中断
- **Processing 状态收到交换请求**: 忽略，当前流程未完成
- **Win 状态收到交换请求**: 忽略，游戏已结束
- **Lose 状态收到交换请求**: 忽略，游戏已结束
- **resetLevel 在任意状态调用**: 强制回到 Loading 状态，清空所有子系统数据
- **checkWinCondition 在 Processing 中间调用**: 不检查，仅在整轮消除流程结束后检查
- **关卡配置加载失败**: 输出错误日志，停留在 Loading 状态不继续
- **步数耗尽但未胜利**: 状态切换为 Lose，显示失败界面

## 依赖关系

- **上游依赖**: 关卡配置系统 (LevelConfig)
- **调度**: 棋盘系统 (初始化/查询)、交换系统 (回调注册)、连锁反应系统 (消除流程)、UI系统 (状态通知)
- 本系统是 Layer 1 (核心层)，串联所有子系统

## 可调参数

| 参数 | 类型 | 默认值 | 说明 |
|------|------|--------|------|
| initialLevelId | int | 1 | 初始关卡编号 |

通过编辑器 Inspector 面板或代码设置。

## 视觉/音频需求

本系统不直接处理视觉或音频。状态切换时通过事件通知 UI 系统和特效系统来触发对应的表现。

## UI 需求

- 游戏管理器状态变化时通知 UI 系统:
  - Idle: 显示"可以操作"状态
  - Processing: 可选显示"处理中"遮罩或禁止输入提示
  - Win: 触发胜利界面弹出
  - Lose: 触发失败界面弹出
  - Paused: 显示暂停菜单

## 验收标准

- **GIVEN** 有效的 level_1.json，**WHEN** 游戏启动，**THEN** 状态依次经过 Loading → Initializing → Idle
- **GIVEN** Idle 状态，**WHEN** 收到有效交换通知，**THEN** 状态切换为 Processing
- **GIVEN** Processing 状态，**WHEN** 消除流程结束且未胜利，**THEN** 状态切换为 Idle
- **GIVEN** Processing 状态，**WHEN** 消除流程结束且 33 个目标全部收集，**THEN** 状态切换为 Win
- **GIVEN** Processing 状态，**WHEN** 消除流程结束且未胜利且剩余步数为 0，**THEN** 状态切换为 Lose
- **GIVEN** Idle 状态，**WHEN** 收到有效交换通知，**THEN** 剩余步数 -1，状态切换为 Processing
- **GIVEN** Idle 状态，**WHEN** 调用 pause()，**THEN** 状态切换为 Paused，交换请求被忽略
- **GIVEN** Paused 状态，**WHEN** 调用 resume()，**THEN** 状态切换为 Idle
- **GIVEN** 任意状态，**WHEN** 调用 resetLevel()，**THEN** 状态切换为 Loading，棋盘和计数器重置
- **GIVEN** Initializing 状态，**WHEN** 棋盘上半部分出现初始匹配，**THEN** 重新随机化直到无匹配

## 开放问题

无当前开放问题。
