# 棋盘系统

> **状态**: 设计中
> **作者**: ricky_theseusa
> **最后更新**: 2026-06-30
> **支柱对齐**: 核心载体 (全部玩法在棋盘上发生)

## 概述

棋盘系统是整个游戏的核心载体，负责维护一个 9列 x 8行 的二维网格数据结构。它管理棋盘上每个格子中的元素引用，提供元素的放置、移除、交换、查询等基础操作。所有玩法系统(三消检测、交换、目标触发、道具、重力填充)都通过棋盘系统与棋盘数据交互。

## 玩家体验

玩家直接看到的棋盘区域就是本系统的数据可视化呈现。棋盘保证：元素始终在正确的格子上、交换操作数据一致、消除后空位正确标记。玩家感受到的是"元素位置变化流畅、数据不出错"。

## 详细设计

### 核心规则

1. 棋盘为 8行 x 9列 的二维网格，总计 72 个格子
2. 内部使用 `(ItemBase | null)[][]` 二维数组存储每个格子的元素引用，`null` 表示空位
3. 行索引范围: 0-7 (0为最顶行，7为最底行)；列索引范围: 0-8 (0为最左列，8为最右列)
4. 初始化流程:
   - 从关卡配置系统获取 LevelConfig
   - 创建 8x9 的空数组，全部填充 null
   - 行 0-3 (上半部分4行): 通过元素工厂创建随机普通元素并放置
   - 行 4-7 (底部4行): 通过元素工厂创建目标行李箱并放置 (约33个)
5. 提供 `getElement(row, col)` 查询，返回该位置的 ItemBase 或 null
6. 提供 `setElement(row, col, item)` 设置，将元素引用写入指定位置
7. 提供 `swapElements(posA, posB)` 交换两个位置的元素引用(仅交换数据引用，不涉及动画)
8. 提供 `removeElement(row, col)` 移除指定位置的元素，该位置变为 null
9. 提供 `forEach(callback)` 遍历所有非空元素
10. 提供 `isEmpty(row, col)` 检查某位置是否为空
11. 提供 `isInBounds(row, col)` 检查坐标是否在棋盘范围内
12. 提供 `getCollectedTargets()` 返回已收集目标数量 (委托给 target-trigger.getCollectedCount())
13. 提供 `checkWinCondition()` 判断是否已收集全部目标 (委托给 target-trigger.getCollectedCount() == targetCount)
14. 棋盘不负责元素的视觉表现(节点位置、动画)，这由 UI/特效系统处理

### 状态与转换

| 状态 | 描述 |
|------|------|
| Uninitialized | 二维数组未创建 |
| Initializing | 正在根据关卡配置填充元素 |
| Ready | 棋盘初始化完成，可接受操作 |
| Processing | 正在执行批量操作(消除、重力等)，期间拒绝外部交换请求 |

转换:
- Uninitialized → Initializing: 收到 init(levelConfig) 调用
- Initializing → Ready: 所有元素放置完成
- Ready → Processing: 收到消除/重力等批量操作开始
- Processing → Ready: 批量操作完成
- Ready → Initializing: 收到 resetLevel() 调用，清空并重新初始化
- Ready → Ready: 正常交换、查询操作不改变状态

### 与其他系统的交互

| 关联系统 | 交互方式 | 数据流向 |
|----------|----------|----------|
| 关卡配置系统 | 初始化时读取 LevelConfig | 关卡配置 → 棋盘: 提供 boardSize, targetPositions |
| 元素工厂系统 | 调用 createItem() 创建元素实例 | 棋盘 → 工厂: 请求创建; 工厂 → 棋盘: 返回 ItemBase |
| 三消检测系统 | 检测时读取棋盘数据 | 三消检测 → 棋盘: getElement() 查询元素类型 |
| 交换系统 | 调用 swapElements() 交换元素 | 交换系统 → 棋盘: 执行交换 |
| 目标触发系统 | 读取和移除目标元素 | 目标触发 → 棋盘: getElement(), removeElement() |
| 道具系统 | 读取和移除受影响的元素 | 道具 → 棋盘: getElement(), removeElement() |
| 重力填充系统 | 移动元素位置、填充新元素 | 重力填充 → 棋盘: getElement(), setElement(), removeElement() |
| 连锁反应系统 | 协调整个消除流程 | 连锁反应 → 棋盘: 调用各操作 |
| 游戏管理器 | 查询胜利条件 | 游戏管理器 → 棋盘: checkWinCondition() |

## 公式

**坐标转世界位置** (供 UI 系统使用):
```
worldX = (col - (cols - 1) / 2) * CELL_SIZE
worldY = ((rows - 1) / 2 - row) * CELL_SIZE
```
其中 CELL_SIZE = 60 (像素)，棋盘锚点为中心。

**总格子数**:
```
totalCells = rows * cols = 8 * 9 = 72
```

## 边界情况

- **getElement 越界访问**: row 或 col 超出范围时返回 null，不抛异常
- **setElement 越界写入**: row 或 col 超出范围时输出错误日志，不写入
- **swapElements 包含越界坐标**: 返回 false，不执行交换
- **swapElements 其中一个位置为空**: 允许交换(空位与元素互换)，由调用方判断合理性
- **swapElements 两个位置都为空**: 允许，实际无变化
- **removeElement 已经是 null 的位置**: 不做任何操作，不报错
- **Processing 状态下收到 swapElements 请求**: 拒绝交换，返回 false
- **checkWinCondition 在 Initializing 状态调用**: 返回 false

## 依赖关系

- **上游依赖**: 元素工厂系统 (createItem), 关卡配置系统 (LevelConfig)
- **下游依赖**: 三消检测系统、交换系统、目标触发系统、道具系统、重力填充系统、连锁反应系统、游戏管理器、UI系统
- 本系统是 Layer 1 (核心层)，是 6 个系统的直接依赖

## 可调参数

| 参数 | 类型 | 默认值 | 说明 |
|------|------|--------|------|
| CELL_SIZE | int | 60 | 格子尺寸(像素) |
| (rows/cols 由 level-config 统一管理) | - | - | 参见 level-config.boardSize |

## 视觉/音频需求

本系统为纯数据层，不直接处理视觉表现。棋盘的视觉渲染由 UI 系统(BoardView)负责。

## UI 需求

本系统无直接 UI 需求。棋盘数据通过 BoardView 组件映射为视觉节点。

## 验收标准

- **GIVEN** 有效的 LevelConfig，**WHEN** 调用 init(levelConfig)，**THEN** 棋盘 8x9 数组正确初始化，行 0-3 为普通元素，行 4-7 为目标行李箱
- **GIVEN** 棋盘已初始化，**WHEN** 调用 getElement(0, 0)，**THEN** 返回一个 elementType 为普通元素之一的 ItemBase
- **GIVEN** 棋盘已初始化，**WHEN** 调用 getElement(4, 0)，**THEN** 返回一个 elementType 为 TARGET_SUITCASE 的 ItemBase
- **GIVEN** 棋盘已初始化，**WHEN** 调用 swapElements({0,0}, {0,1})，**THEN** 两个位置的元素引用互换
- **GIVEN** 棋盘已初始化，**WHEN** 调用 removeElement(2, 3)，**THEN** 位置 (2,3) 变为 null
- **GIVEN** 约33个目标全部被 removeElement，**WHEN** 调用 checkWinCondition()，**THEN** 返回 true
- **GIVEN** Processing 状态，**WHEN** 调用 swapElements()，**THEN** 返回 false
- **GIVEN** 越界坐标，**WHEN** 调用 getElement(-1, 0)，**THEN** 返回 null

## 开放问题

无当前开放问题。
