# 关卡配置系统

> **状态**: 设计中
> **作者**: ricky_theseusa
> **最后更新**: 2026-06-30
> **支柱对齐**: 基础设施 (支撑全部支柱)

## 概述

关卡配置系统负责加载和解析关卡数据文件(JSON格式)，将原始数据转换为游戏各系统可直接使用的结构化配置对象。它管理的配置内容包括：棋盘尺寸、目标图案的位置和数量、普通元素的填充规则、步数限制、以及胜利条件定义。道具不是预设放置的，而是通过匹配模式在游戏过程中动态生成。该系统在游戏启动或切换关卡时运行，为棋盘系统提供初始化数据，为游戏管理器提供关卡流程控制信息。

## 玩家体验

纯基础设施层，玩家不直接感知。玩家感受到的是“关卡正确加载、元素正确摆放”，这归功于本系统提供的准确数据。

## 详细设计

### 核心规则

1. 关卡数据以 JSON 文件存储，路径为 `res://assets/levels/level_{id}.json`
2. 系统通过 Godot 的 `ResourceLoader` 或 `FileAccess` API 异步加载 JSON 文件
3. 加载完成后，将原始 JSON 解析为结构化的 `LevelConfig` 对象
4. `LevelConfig` 包含以下字段：
   - `levelId`: 关卡编号 (整数)
   - `boardSize`: { rows: 8, cols: 9 }
   - `targetCount`: 目标数量 (整数，默认约33)
   - `targetPositions`: 目标位置数组 [{row, col}, ...]，位于行4-7
   - `normalItems`: 预设普通元素数组 (可为空，空则运行时随机生成)
   - `maxSteps`: 步数限制 (整数，步数耗尽未完成目标则失败)
   - `winCondition`: { type: "collect_all_targets", targetCount: 33 }
5. 道具通过匹配模式动态生成，不在关卡配置中预设
6. 加载失败时输出错误日志，不进入游戏

### 状态与转换

| 状态 | 描述 |
|------|------|
| Idle | 等待加载请求 |
| Loading | 正在异步读取 JSON 文件 |
| Ready | 解析完成，LevelConfig 对象可用 |
| Error | 加载或解析失败 |

转换:
- Idle → Loading: 收到 loadLevel(id) 调用
- Loading → Ready: JSON 加载并解析成功
- Loading → Error: 文件不存在或 JSON 格式错误
- Error → Loading: 重试加载
- Ready → Loading: 加载新关卡

### 与其他系统的交互

| 下游系统 | 提供的数据 | 接口方式 |
|----------|----------|----------|
| 棋盘系统 | boardSize, targetPositions, normalItems | 返回 LevelConfig 对象，棋盘系统从中读取初始化数据 |
| 游戏管理器 | levelId, winCondition, maxSteps | 游戏管理器调用 loadLevel()，接收加载结果 |

数据流向: JSON 文件 → LevelConfig 对象 → 棋盘系统/游戏管理器

## 公式

本系统无数学公式。数据解析为直接映射，不涉及计算。

## 边界情况

- **JSON 文件不存在**: 输出错误日志，保持 Error 状态，不初始化棋盘
- **JSON 格式损坏**: 解析失败，输出错误日志，保持 Error 状态
- **targetPositions 为空**: 允许加载，但棋盘无目标，胜利条件永远无法满足
- **maxSteps 为 0 或负数**: 拒绝加载，输出错误日志
- **levelId 为负数或0**: 拒绝加载，输出错误日志
- **boardSize 为0**: 拒绝加载，输出错误日志
- **重复加载同一关卡**: 允许，先清空旧配置再加载新配置

## 依赖关系

- **上游依赖**: 无 (零依赖，Layer 0)
- **下游依赖**: 棋盘系统 (消费 boardSize, targetPositions, normalItems)
- **下游依赖**: 游戏管理器 (消费 levelId, winCondition, maxSteps)
- **数据源**: `res://assets/levels/` 目录下的 JSON 文件

## 可调参数

| 参数 | 类型 | 默认值 | 说明 |
|------|------|--------|------|
| levelId | int | 1 | 关卡编号 |
| boardSize.rows | int | 8 | 棋盘行数 |
| boardSize.cols | int | 9 | 棋盘列数 |
| targetCount | int | 33 | 目标数量 |
| maxSteps | int | 30 | 步数限制 |
| winCondition.type | string | "collect_all_targets" | 胜利条件类型 |

以上参数均通过 JSON 配置文件调整，无需修改代码。

## 视觉/音频需求

本系统为纯数据层，无视觉或音频需求。

## UI 需求

本系统无直接 UI 需求。关卡加载状态可由游戏管理器展示加载界面。

## 验收标准

- **GIVEN** 存在有效的 level_1.json 文件，**WHEN** 调用 loadLevel(1)，**THEN** 返回包含正确 boardSize、targetPositions、maxSteps 的 LevelConfig 对象
- **GIVEN** JSON 文件不存在，**WHEN** 调用 loadLevel(999)，**THEN** 输出错误日志，不崩溃
- **GIVEN** JSON 格式损坏，**WHEN** 调用 loadLevel(1)，**THEN** 输出错误日志，不崩溃
- **GIVEN** 已加载关卡1，**WHEN** 调用 loadLevel(1) 重新加载，**THEN** 旧配置被清除，新配置正确加载
- **GIVEN** LevelConfig 已就绪，**WHEN** 棋盘系统读取 targetPositions，**THEN** 返回目标位置坐标，均在行4-7范围内

## 开放问题

无当前开放问题。
