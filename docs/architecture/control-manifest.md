# Control Manifest

> **引擎**: Godot 4.4.1 + C# (.NET 9.0)
> **最后更新**: 2026-06-30
> **Manifest 版本**: 2026-06-30
> **ADR 覆盖**: ADR-0001, ADR-0002, ADR-0003, ADR-0004, ADR-0005, ADR-0006
> **状态**: Active

本清单是从已接受的 ADR、技术偏好和引擎参考文档中提取的**程序员编码规则**。每条规则标注来源 ADR，详细理由参见原文。

---

## 基础层规则 (Layer 0)

*适用: core/, config/, factory/ 目录*

### 必须做

- **按职责分目录**: core/（公共类型常量）、config/（关卡数据）、factory/（元素实例化） — source: ADR-0001
- **每个文件导出一个同名类**: `BoardManager.cs` 导出 `class BoardManager` — source: ADR-0001
- **使用 PascalCase 命名文件和类** — source: ADR-0001 + 技术偏好
- **关卡数据放 `assets/levels/`**: 通过 `GD.Load<JsonData>()` 加载 — source: ADR-0001
- **预制体场景放 `scenes/prefabs/`**: ElementFactory 通过 `res://` 路径引用 — source: ADR-0001
- **GameManager 集中初始化**: 所有子系统通过 `Init()` 方法注入依赖，按固定顺序初始化 — source: ADR-0002

### 禁止做

- **禁止下层导入上层**: core/config/factory/board 不导入 gameplay/flow/ui/effects — source: ADR-0001
- **禁止全局单例**: 不使用 `static Instance` 属性 — source: ADR-0002
- **禁止服务定位器**: 不通过名称或类型全局查找节点 — source: ADR-0002

---

## 核心层规则 (Layer 1)

*适用: board/, GameManager.cs*

### 必须做

- **BoardManager 是唯一数据源**: `ItemBase[,]` 二维数组是游戏真实状态 — source: ADR-0003
- **BoardView 是只读投影**: 不修改 BoardManager 的数据 — source: ADR-0003
- **数据先变更，动画后播放**: 消除时先从数组移除，再播放消除动画 — source: ADR-0003
- **纯逻辑系统用普通 class**: MatchDetector、TargetTriggerSystem、PowerupSystem、GravityFillSystem、ChainReactionSystem 不继承 Node — source: ADR-0002
- **Init() 只调用一次**: 重置时通过 `ResetLevel()` 清空状态，不重新 Init() — source: ADR-0002

### 禁止做

- **禁止纯逻辑系统继承 Node**: 不需要引擎生命周期的系统不用 Node — source: ADR-0002
- **禁止 BoardView 持有独立游戏状态**: 所有状态查询以 BoardManager 为准 — source: ADR-0003

---

## 玩法层规则 (Layer 2)

*适用: gameplay/（MatchDetector, SwapController, TargetTriggerSystem, PowerupSystem, GravityFillSystem）*

### 必须做

- **直接回调 + 方法引用通信**: 系统间通过直接方法调用和 Init() 注入的回调通信 — source: ADR-0004
- **统一基类 ItemBase + ElementType 枚举**: 所有元素统一为 ItemBase 类型，通过枚举值区分行为 — source: ADR-0005
- **三消检测只针对 4 种普通元素**: 使用 `MatchableTypes` HashSet 过滤 — source: ADR-0005
- **行李箱不受重力影响**: `IsAffectedByGravity()` 返回 false — source: ADR-0005

### 禁止做

- **禁止全局事件总线**: 不创建 EventBus 或使用信号做系统间通信 — source: ADR-0004
- **禁止元素继承体系**: 不创建 NormalItem/SuitcaseItem/PowerupItem 等子类 — source: ADR-0005
- **禁止信号跨系统通信**: 信号/`_UnhandledInput` 仅用于输入处理（引擎强制） — source: ADR-0004

---

## 呈现层规则 (Layer 4)

*适用: ui/, effects/*

### 必须做

- **所有动画方法返回 Task**: EffectSystem 的每个动画接口都是 async Task 方法 — source: ADR-0006
- **Tween 封装为 Task**: 使用 `TweenPropertyToValue()` 工具函数封装 Godot Tween — source: ADR-0006
- **动画时长集中在 GameConstants**: `AnimationDurations` 常量是唯一权威 — source: ADR-0006
- **async/await 编排动画顺序**: ChainReactionSystem 用 async/await 而非回调链 — source: ADR-0006
- **粒子降级不崩溃**: `PlayParticle()` 检查 GPUParticles2D 节点存在性，不存在时跳过 — source: ADR-0006
- **动画顺序严格**: 消除 → 收集 → 重力 → 填充，每步 await 完成后才进行下一步 — source: ADR-0006

### 禁止做

- **禁止回调链编排动画**: 不使用 callback 嵌套，使用 async/await — source: ADR-0006
- **禁止动画时长分散**: 不在各系统硬编码动画时长，统一从 GameConstants 读取 — source: ADR-0006

---

## 全局规则（所有层）

### 命名规范

| 元素 | 规范 | 示例 |
|------|------|------|
| 类名 | PascalCase | `class BoardManager` |
| 方法名 | PascalCase | `DetectAllMatches()` |
| 属性名 | PascalCase | `ElementType` |
| 私有字段 | 前缀 `_` + camelCase | `_boardData` |
| 参数名 | camelCase | `levelId` |
| 局部变量 | camelCase | `chainCount` |
| 常量 | PascalCase（静态只读） | `MaxChainReaction` |
| 枚举值 | PascalCase | `ElementType.Bomb` |
| 脚本文件 | PascalCase | `BoardManager.cs` |
| 测试文件 | PascalCase + `Tests.cs` | `MatchDetectorTests.cs` |
| 目录 | 全小写 | `core/`, `config/`, `gameplay/` |
| 预制体场景 | PascalCase | `Bomb.tscn` |
| 场景 | PascalCase | `Main.tscn` |
| 资源文件 | snake_case | `element_red.png` |

### 代码风格

- 缩进 4 空格，行宽 120 字符
- 使用 `var` 当右侧类型明显时
- 必须分号
- 启用 nullable reference types
- 无未使用变量、无隐式类型转换

### 性能预算

| 指标 | 目标值 |
|------|--------|
| 帧率 | 60 FPS |
| 棋盘操作耗时 | < 16ms |
| 同屏节点数 | < 200 |
| DrawCall | < 30 |
| 内存 | < 100MB |
| 首屏加载 | < 3s |

### 架构约束

- **Node vs class**: 需要引擎生命周期（_Ready/_Process/[Export]）用 Node2D/Node，纯逻辑用 class
- **[Export] 用于编辑器绑定**: PackedScene 引用、UI 节点引用通过 [Export] 在编辑器中拖入
- **数据先行**: 任何逻辑判断基于 BoardManager 数组，不参考视觉状态
- **测试可独立**: 纯逻辑系统的单元测试不创建任何 Godot Node

### 禁用 API (Godot 4.4.1)

- 无已知禁用 API。引擎版本为稳定分支，API 已定型。
- 注意: 使用 `CreateTween()` 而非旧版动画 API
- 注意: 使用 `_UnhandledInput()` 而非已废弃的输入 API

---

## 导入规则速查

```
core/        ← 被所有层导入（GameConstants, ItemBase）
config/      ← 被 board/, GameManager 导入
factory/     ← 被 board/, GameManager 导入
board/       ← 被 gameplay/, flow/, ui/, effects/, GameManager 导入
gameplay/    ← 被 flow/, GameManager 导入
flow/        ← 被 GameManager 导入
ui/          ← 被 GameManager 导入
effects/     ← 被 flow/, GameManager 导入
GameManager  ← 顶层，可导入所有层
```

**规则**: 下层不导入上层。同层可互导入。上层可导入下层。
