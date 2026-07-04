# 跨 GDD 审核报告

日期: 2026-07-02
审核范围: match3-godot 全部 GDD + 架构文档
审核重点: 技术栈兼容性(Godot 4.4.1 + C#)、跨文档一致性、游戏设计整体性

---

## 一致性检查

### 阻断级 (必须修复)

**[B-01] 架构文档仍为 Cocos Creator 模式，未适配 Godot C#**

所有 6 个 ADR + architecture.md + control-manifest.md 仅做了引擎名称字符串替换，实际的代码模式、API 引用、架构决策全部是 Cocos Creator 特有的。以下 API 映射需要全面更新:

| Cocos Creator (当前文档) | Godot 4.4.1 C# (应改为) |
|---|---|
| `@property` | `[Export]` |
| `getComponent<T>()` | `GetNode<T>()` / `GetComponent<T>()` |
| `resources.load()` | `GD.Load<T>()` / `ResourceLoader` |
| `onLoad()` | `_Ready()` |
| `update(delta)` | `_Process(double delta)` |
| `this.node` | 当前节点引用(Node 本身就是节点) |
| `tween()` / `cc.tween` | `CreateTween()` |
| `Component` 基类 | `Node` 基类 |
| `this.node.on(Input.EventType.TOUCH_START)` | `_Input(InputEvent)` 或信号连接 |
| `assets/resources/` 路径 | `res://` 路径 |
| `ParticleSystem` | `GpuParticles2D` / `CpuParticles2D` |
| `EventTarget` | Godot 信号系统(Signals) |

涉及文件:
- `docs/architecture/adr-0001-project-directory-structure.md`
- `docs/architecture/adr-0002-component-architecture-dependency-injection.md`
- `docs/architecture/adr-0003-data-presentation-separation.md`
- `docs/architecture/adr-0004-event-communication.md`
- `docs/architecture/adr-0005-element-type-system.md`
- `docs/architecture/adr-0006-animation-orchestration.md`
- `docs/architecture/architecture.md`
- `docs/architecture/control-manifest.md`
- `docs/architecture/traceability-index.md`

**建议**: 这些 ADR 需要针对 Godot C# 完全重写，而非字符串替换。或者标记为"待重写"，在实现阶段用 godogen 的 scaffold 流程重新生成 Godot 原生架构。

---

**[B-02] GDD 中残留 Cocos 生命周期引用**

- `design/gdd/element-factory.md` 第 42 行: `onLoad() 中完成预制体注册` -- 应改为 `_Ready()`
- `design/gdd/level-config.md` 第 78 行: `assets/resources/levels/` -- 应改为 `res://assets/levels/`

---

### 警告级

**[W-01] UX 和无障碍文档已修复**

以下文件在本次审核中发现残留并已修复:
- `design/ux/interaction-patterns.md` -- 引擎引用已更新
- `design/accessibility-requirements.md` -- 引擎引用 + vibrator API 已更新

---

## 游戏设计整体性检查

### 核心循环评估

**通过** -- 游戏有清晰的单一核心循环:
交换 -> 检测 -> 消除 -> 触发目标 -> 重力 -> 填充 -> 连锁

没有竞争性的进度循环，玩家目标明确(收集行李箱)。

### 注意力预算

**通过** -- 三消游戏的核心交互是单步决策(选择交换哪两个元素)，玩家的认知负荷合理。道具系统增加了策略深度但不会造成认知过载。

### 主导策略检测

**通过** -- 标准三消机制，道具生成由匹配模式决定，不存在风险无限制的选项。

### 经济循环

**通过** -- 资源模型简单: 步数(消耗型资源) + 行李箱(收集目标)。没有无限积累的资源，没有正反馈循环风险。

### 设计支柱对齐

**通过** -- 所有系统服务于 4 个设计支柱:
1. 经典三消核心(棋盘 + 三消检测 + 交换 + 重力填充 + 连锁反应)
2. 目标驱动(目标触发 + 关卡配置)
3. 道具策略(道具系统)
4. 步数挑战(游戏管理器)

### 跨系统场景走查

**场景 1: 玩家交换产生 4 连匹配 -> 生成火箭 -> 火箭触发清除整行 -> 行中有行李箱**

- 交换系统通知道具系统在匹配位置生成火箭 [swap-system.md]
- 连锁反应系统接收消除信号，调用道具效果 [chain-reaction.md]
- 火箭效果清除整行，包含行李箱位置 [powerup-system.md]
- 目标触发系统检测同行/同列行李箱并收集 [target-trigger.md]
- 数据流正确，无竞态条件

**结果**: 通过

**场景 2: 两个道具叠加(Color Bomb)**

- 交换系统将道具A移动到道具B位置 [swap-system.md]
- 在B位置同时触发两个道具效果 [powerup-system.md]
- 连锁反应系统处理两个效果的叠加 [chain-reaction.md]
- 规则定义清晰，无歧义

**结果**: 通过

---

## GDD 内部一致性

### 依赖双向性

**通过** -- systems-index.md 中的依赖关系与各系统 GDD 的描述一致。

### 规则一致性

**通过** -- 关键规则在所有 GDD 中保持一致:
- 棋盘 9x8 (board-system.md, game-concept.md, level-config.md)
- 4 种普通元素 (game-concept.md, element-factory.md, board-system.md)
- 道具生成规则 (powerup-system.md, swap-system.md, chain-reaction.md)
- 步数限制 (game-concept.md, game-manager.md, level-config.md)

### 验收标准交叉检查

**通过** -- 各 GDD 的验收标准之间无矛盾。

---

## 被标记需修改的文档

| 文档 | 原因 | 类型 | 优先级 |
|---|---|---|---|
| docs/architecture/adr-0001~0006 | 架构模式为 Cocos Creator，需针对 Godot C# 重写 | 一致性 | 阻断 |
| docs/architecture/architecture.md | 代码示例和 API 引用为 Cocos Creator | 一致性 | 阻断 |
| docs/architecture/control-manifest.md | 编码规则基于 Cocos Creator 组件模型 | 一致性 | 阻断 |
| design/gdd/element-factory.md | onLoad() 生命周期引用 | 一致性 | 阻断 |
| design/gdd/level-config.md | assets/resources/ 路径引用 | 一致性 | 阻断 |

---

## 判定: CONCERNS

**说明**: GDD 层面的设计内容(游戏规则、系统交互、道具机制)是一致且完整的。阻断级问题集中在两个方面:

1. **架构文档**(docs/architecture/): 全部 ADR 和架构文档仍为 Cocos Creator 模式，需要针对 Godot 4.4.1 + C# 完全重写。这些文档不直接影响 GDD 的正确性，但会误导后续实现。

2. **GDD 中的少量引擎特定引用**: element-factory.md 和 level-config.md 各有 1 处 Cocos 生命周期/路径引用，修复成本很低(30 秒编辑)。

**建议**: 
- 架构文档标记为"待重写"，在实现阶段使用 godogen 的 scaffold 流程生成 Godot 原生架构
- GDD 中的 2 处引用立即修复

---

## 工具使用说明

本次审核使用了以下 skill:
- `/review-all-gdds` -- 跨 GDD 一致性 + 游戏设计整体性审核

未使用的 skill(与本次审核无关):
- `/design-review` -- 单个 GDD 内部完整性审核(本次不需要，GDD 内容本身是完整的)
- `/architecture-review` -- 架构与 GDD 对齐验证(需等架构文档重写后再跑)
- `/consistency-check` -- 实体注册表扫描(注册表尚未创建)
