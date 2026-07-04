# 重力填充系统

> **状态**: 设计中
> **作者**: ricky_theseusa
> **最后更新**: 2026-06-30
> **支柱对齐**: 核心玩法 (棋盘自我补充能力)

## 概述

重力填充系统负责两件事：(1) 消除后让空位上方的元素下落填补空位(重力)；(2) 下落后顶部产生的空位由新元素从上方填充(填充)。这两个操作通常在一次消除流程中连续执行，因此合并为一个系统。系统不处理动画(动画由特效系统负责)，只处理数据层面的位置变更。

## 玩家体验

玩家看到消除后上方元素平滑下落、新元素从顶部滑入。下落和填充的速度适中(不过快也不过慢)，给玩家清晰的视觉反馈"棋盘在自我调整"。

## 详细设计

### 核心规则

1. 重力规则: 逐列处理，从每列底部向上扫描，遇到空位则找到该空位上方最近的一个非空可移动元素，将其移动到空位
2. 目标行李箱(TARGET_SUITCASE)受重力影响，会随重力下落填充空位
3. 特殊道具(rocket_h/rocket_v/bomb/spiral_bomb)受重力影响，可以下落
4. 普通元素(pudding/pillow/leaf/lamp)受重力影响，可以下落
5. 重力执行顺序: 从底部向顶部扫描，确保每个空位都被正确填补
6. 重力可能产生连锁移动: 一个元素下落后，它原来的位置变为空位，可能还需要被上方的元素填补。但通过"从下往上扫描+找最低空位"的方式，一次遍历即可完成
7. 填充规则: 重力执行完毕后，每列顶部的空位由新元素填充
8. 填充的元素类型: 从 4 种普通元素中随机选择(均匀分布)
9. 填充不生成道具(道具仅通过匹配模式动态生成)
10. 填充的元素从棋盘上方"外部"位置开始下落(视觉上从顶部外滑入)
11. applyGravityAndFill() 方法: 执行完整的重力+填充流程，返回所有发生位移的元素信息(用于动画)
12. 返回值包含: { from: Position, to: Position, item: ItemBase }[] 和 newItems: { position: Position, item: ItemBase }[]
13. 重力执行完毕后，调用方(连锁反应系统)负责重新检测三消

### 状态与转换

| 状态 | 描述 |
|------|------|
| Uninitialized | 未绑定棋盘和工厂 |
| Ready | 已绑定，等待重力/填充请求 |
| Processing | 正在执行重力+填充 |

转换:
- Uninitialized → Ready: 调用 init(boardManager, elementFactory)
- Ready → Processing: 收到 applyGravityAndFill() 调用
- Processing → Ready: 重力+填充完成

### 与其他系统的交互

| 关联系统 | 交互方式 | 数据流向 |
|----------|----------|----------|
| 棋盘系统 | 读取和修改棋盘数据 | 重力填充 → 棋盘: getElement(), setElement(), removeElement() |
| 元素工厂系统 | 创建填充用的新元素 | 重力填充 → 工厂: createItem() |
| 连锁反应系统 | 返回位移数据供动画使用 | 重力填充 → 连锁反应: 返回位移列表和新元素列表 |

## 公式

**重力下落算法** (伪代码):
```
对每一列 col (0 到 cols-1):
  writeRow = rows - 1  // 从底部开始写
  for readRow = rows - 1 到 0 (从下往上读):
    if board[readRow][col] 不为 null 且 元素可移动:
      if readRow != writeRow:
        // 将元素从 readRow 移到 writeRow
        board[writeRow][col] = board[readRow][col]
        board[readRow][col] = null
        记录位移: { from: (readRow, col), to: (writeRow, col) }
      writeRow--
  // writeRow 以上的都是空位，需要填充
  for fillRow = writeRow 到 0:
    newItem = factory.createItem(随机普通元素, fillRow, col)
    board[fillRow][col] = newItem
    记录新元素: { position: (fillRow, col), item: newItem }
```

## 边界情况

- **整列都是空位**: 该列全部由新元素填充(从顶到底)
- **整列都没有空位**: 该列无重力移动，无填充
- **目标行李箱上方有空位**: 行李箱受重力影响会下落，与可移动元素行为一致
- **行李箱下方的元素消除后**: 行李箱受重力影响会下落填充下方空位
- **道具在空位上方**: 道具受重力影响下落
- **多列同时处理**: 各列独立处理，互不影响
- **fillRow 为负数或越界**: 不会发生，因为循环范围已限定
- **工厂返回 null(预制体未绑定)**: 输出错误日志，该位置保持 null

## 依赖关系

- **上游依赖**: 棋盘系统 (数据操作)、元素工厂系统 (创建新元素)
- **下游依赖**: 连锁反应系统 (消费位移数据，触发后续检测)
- 本系统是 Layer 2 (玩法层)

## 可调参数

| 参数 | 类型 | 默认值 | 说明 |
|------|------|--------|------|
| (动画时长由 effects-system 统一管理) | - | - | GRAVITY_DURATION = 0.2s, FILL_DURATION = 0.15s，参见 effects-system |

## 视觉/音频需求

本系统为纯数据层。下落动画(元素从旧位置平滑移动到新位置)和填充动画(新元素从顶部外滑入)由特效系统负责。本系统提供位移数据。

## UI 需求

本系统无直接 UI 需求。

## 验收标准

- **GIVEN** 列 0 中 (2,0) 有元素，(3,0) 为空，**WHEN** 调用 applyGravityAndFill()，**THEN** 元素从 (2,0) 移动到 (3,0)，返回位移记录
- **GIVEN** 列 0 中 (4,0) 是行李箱，(3,0) 为空且 (5,0) 也为空，**WHEN** 调用 applyGravityAndFill()，**THEN** 行李箱从 (4,0) 下落到 (5,0)
- **GIVEN** 列 0 顶部 2 行空位，**WHEN** 调用 applyGravityAndFill()，**THEN** 创建 2 个新普通元素填充 (0,0) 和 (1,0)
- **GIVEN** 多列都有空位，**WHEN** 调用 applyGravityAndFill()，**THEN** 各列独立处理，返回所有列的位移和新元素
- **GIVEN** 整列无空位，**WHEN** 调用 applyGravityAndFill()，**THEN** 返回空位移列表和空新元素列表
- **GIVEN** 空位上方有多个可移动元素堆叠，**WHEN** 调用 applyGravityAndFill()，**THEN** 所有元素正确下落，无重叠

## 开放问题

无当前开放问题。
