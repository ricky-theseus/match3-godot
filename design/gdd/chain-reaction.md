# 连锁反应系统

> **状态**: 设计中
> **作者**: ricky_theseusa
> **最后更新**: 2026-06-30
> **支柱对齐**: 核心流程 (整合所有玩法层系统的核心循环引擎)

## 概述

连锁反应系统是整个游戏消除流程的编排者。它接收“消除开始”信号后，驱动完整的消除循环：检测匹配 → 生成道具（根据匹配形状）→ 消除元素 → 触发相邻目标行李箱 → 重力下落 → 填充新元素 → 再次检测匹配 → 重复直到无新匹配。本系统不实现具体的检测、消除、触发或重力逻辑，而是按正确顺序调用各子系统的方法，管理异步动画等待，处理递归终止条件。

## 玩家体验

玩家执行一次有效交换后，看到一系列连锁反应：消除闪烁 → 道具生成 → 行李箱飞走 → 元素下落 → 新元素填入 → 可能再次消除。整个过程自动流畅执行，无需玩家额外操作。连锁次数越多，玩家获得的“连击”满足感越强。

## 详细设计

### 核心规则

1. 入口方法: processEliminationFlow()，由游戏管理器在收到有效交换通知后调用
2. 核心循环(伪代码):
   ```
   chainCount = 0
   loop (max MAX_CHAIN_REACTION 次):
     // 步骤 1: 检测匹配
     matches = matchDetector.detectAllMatches()
     if matches 为空: break (无新消除，循环结束)
     
     chainCount++
     
     // 步骤 2: 检测道具生成（根据匹配形状）
     powerupsToGenerate = []
     for each matchGroup in matches:
       generation = powerupSystem.detectPowerupGeneration(matchGroup)
       if generation 不为 null:
         powerupsToGenerate.add(generation)
     
     // 步骤 3: 收集所有消除位置(去重)
     eliminatedPositions = 从 matches 中提取所有 position (去重)
     
     // 步骤 4: 播放消除动画并等待完成
     await 播放消除动画(eliminatedPositions)
     
     // 步骤 5: 从棋盘移除消除的元素
     for each pos in eliminatedPositions:
       boardManager.removeElement(pos.row, pos.col)
     
     // 步骤 6: 生成道具（在匹配中心位置放置）
     for each generation in powerupsToGenerate:
       boardManager.placePowerup(generation.position, generation.type)
     
      // 步骤 7: 触发相邻目标行李箱（上下左右四邻格）
      triggeredTargets = targetTrigger.findTriggeredTargets(eliminatedPositions)
      if triggeredTargets 不为空:
        targetTrigger.collectTargets(triggeredTargets)
        await 播放收集动画(triggeredTargets)
     
     // 步骤 8: 重力下落 + 填充
     gravityResult = gravityFill.applyGravityAndFill()
     await 播放重力动画(gravityResult.moves)
     await 播放填充动画(gravityResult.newItems)
     
     // 回到步骤 1: 检测新匹配
   ```
3. 最大连锁次数: MAX_CHAIN_REACTION = 10，防止无限循环
4. 循环结束后通知游戏管理器: 传入 chainCount 和最终收集数量
5. 道具触发的处理: 如果有效交换涉及道具，在步骤 1 之前先执行道具效果:
   - 获取道具受影响位置
   - 移除受影响位置的普通元素
    - 触发相邻行李箱 (调用 target-trigger.findTriggeredTargets + collectTargets)
   - **螺旋炸弹特殊处理**: 螺旋炸弹一段2x2消除后，执行二段效果（飞向随机位置，消除落点元素，若落点为道具则触发连锁）
   - 然后进入标准循环
6. 道具组合触发: 如果有效交换涉及两个道具叠加:
   - 在目标位置同时触发两个道具的效果
   - 两个道具的效果范围取并集
   - 然后进入标准循环
7. 消除动画时长: ELIMINATION_DURATION = 0.2s
8. 收集动画时长: COLLECTION_DURATION = 0.35s
9. 重力动画时长: GRAVITY_DURATION = 0.2s
10. 填充动画时长: FILL_DURATION = 0.15s
11. 每轮循环总耗时约: 0.2 + 0.35(如有收集) + 0.2 + 0.15 = 0.55-0.9s

### 状态与转换

| 状态 | 描述 |
|------|------|
| Idle | 等待消除流程触发 |
| Processing | 正在执行消除循环 |

转换:
- Idle → Processing: 收到 processEliminationFlow() 调用
- Processing → Idle: 循环结束(无新匹配或达到最大次数)
- Processing → Processing: 循环内部迭代

### 与其他系统的交互

| 关联系统 | 交互方式 | 数据流向 |
|----------|----------|----------|
| 三消检测系统 | 调用 detectAllMatches() | 连锁反应 → 三消检测: 请求检测; 三消检测 → 连锁反应: 返回 MatchGroup[] |
| 棋盘系统 | 调用 removeElement() 移除元素 | 连锁反应 → 棋盘: 移除消除的元素 |
| 目标触发系统 | 调用 findTriggeredTargets() 和 collectTargets() | 连锁反应 → 目标触发: 传入消除位置，获取触发结果 |
| 重力填充系统 | 调用 applyGravityAndFill() | 连锁反应 → 重力填充: 执行重力+填充 |
| 道具系统 | 处理道具生成和效果(如有) | 连锁反应 → 道具: 检测生成/获取受影响位置 |
| 游戏管理器 | 流程结束通知 | 连锁反应 → 游戏管理器: onEliminationComplete(chainCount) |
| 特效系统 | 请求播放各类动画 | 连锁反应 → 特效: 消除/收集/重力/填充动画请求 |

## 公式

**单轮循环总时长估算**:
```
roundDuration = ELIMINATION_DURATION 
              + (hasTargetCollection ? COLLECTION_DURATION : 0)
              + GRAVITY_DURATION 
              + FILL_DURATION

最坏情况(有收集): 0.2 + 0.35 + 0.2 + 0.15 = 0.9s
最好情况(无收集): 0.2 + 0.2 + 0.15 = 0.55s
```

**最大流程总时长**:
```
maxTotalDuration = MAX_CHAIN_REACTION * 0.9 = 10 * 0.9 = 9s
```

## 边界情况

- **首次检测就无匹配(交换后未形成三消)**: 不应发生，因为交换系统已验证有效性。如果发生则直接结束，chainCount = 0
- **达到 MAX_CHAIN_REACTION 上限**: 终止循环，通知游戏管理器流程结束
- **消除过程中棋盘状态异常(如 null 引用)**: 安全检查，跳过异常位置，输出错误日志
- **道具效果和三消同时发生**: 先执行道具效果(移除范围内元素)，再进入标准三消循环
- **螺旋炸弹二段落点命中道具**: 触发该道具效果，纳入连锁反应流程（增加 chainCount）
- **点击触发道具**: 与交换触发道具的流程一致，先执行道具效果再进入标准循环
- **道具组合触发**: 两个道具叠加时，在目标位置同时触发两个效果，然后进入标准循环
- **收集动画和消除动画重叠**: 按顺序执行(先消除动画，再收集动画)，不重叠
- **连锁反应中行李箱被收集导致胜利**: 不在循环中间检查胜利，循环结束后由游戏管理器统一检查
- **processEliminationFlow 在 Processing 状态被再次调用**: 忽略，当前流程未完成

## 依赖关系

- **上游依赖**: 三消检测系统、棋盘系统、目标触发系统、重力填充系统、道具系统、特效系统
- **下游依赖**: 游戏管理器 (通知流程结束)
- 本系统是 Layer 3 (流程层)，是最复杂的协调者

## 可调参数

| 参数 | 类型 | 默认值 | 说明 |
|------|------|--------|------|
| MAX_CHAIN_REACTION | int | 10 | 最大连锁次数 |
| (动画时长由 effects-system 统一管理) | - | - | ELIMINATION_DURATION 等参数参见 effects-system |

## 视觉/音频需求

本系统不直接处理视觉。它通过调用特效系统的接口来编排动画播放顺序。

## UI 需求

- 连锁次数 >= 2 时，可选显示"连击 x N"浮动文字(由 FeedbackUI 处理)
- 流程结束后通知游戏管理器检查胜利

## 验收标准

- **GIVEN** 交换后产生一组三消，**WHEN** 调用 processEliminationFlow()，**THEN** 执行: 消除 → 触发目标 → 重力 → 填充，chainCount = 1
- **GIVEN** 消除+填充后产生新三消，**WHEN** 流程继续，**THEN** 再次消除，chainCount = 2
- **GIVEN** 连续 3 轮连锁后无新匹配，**WHEN** 流程结束，**THEN** chainCount = 3，通知游戏管理器
- **GIVEN** 达到 MAX_CHAIN_REACTION = 10，**WHEN** 仍有新匹配，**THEN** 终止循环，chainCount = 10
- **GIVEN** 交换涉及 bomb 道具，**WHEN** 调用 processEliminationFlow()，**THEN** 先执行炸弹效果(3x3范围内普通元素消除，行李箱通过相邻触发收集)，再进入标准三消循环
- **GIVEN** 交换或点击触发 spiral_bomb 道具，**WHEN** 一段2x2消除完成，**THEN** 执行二段效果（飞向随机位置，消除落点元素，若落点为道具则触发连锁）
- **GIVEN** 两个道具叠加组合，**WHEN** 调用 processEliminationFlow()，**THEN** 在目标位置同时触发两个道具效果，再进入标准循环
- **GIVEN** 消除触发行李箱收集，**WHEN** 收集动画播放中，**THEN** 不开始重力下落(等待收集动画完成)
- **GIVEN** Processing 状态，**WHEN** 再次调用 processEliminationFlow()，**THEN** 忽略

## 开放问题

无当前开放问题。
