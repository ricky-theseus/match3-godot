# Cross-GDD Review Report

**Date**: 2026-06-30
**GDDs Reviewed**: 12 system GDDs + game-concept.md + systems-index.md
**Systems Covered**: 关卡配置、元素工厂、棋盘、游戏管理器、三消检测、交换、目标触发、道具、重力填充、连锁反应、UI、特效

---

### Consistency Issues

#### Blocking (must resolve before architecture begins)

**C-01: effects-system 错误引用 board-system 的节点引用**
- effects-system.md 依赖关系: `上游依赖: 棋盘系统 (获取元素节点引用)`
- board-system.md 核心规则 #14: `棋盘不负责元素的视觉表现`，视觉/音频需求: `本系统为纯数据层`
- 矛盾: board-system 不持有节点引用。effects-system 应从 ui-system (BoardView) 获取节点引用
- 修复: effects-system 上游依赖改为 ui-system

**C-02: 动画时长参数被多个 GDD 重复声明**
- COLLECTION_DURATION (0.35s): effects-system + target-trigger 都声明拥有
- ELIMINATION_DURATION (0.2s): effects-system + chain-reaction 都声明拥有
- GRAVITY_DURATION (0.2s): effects-system + gravity-fill 都声明拥有
- FILL_DURATION (0.15s): effects-system + gravity-fill 都声明拥有
- 修复: effects-system 为唯一 owner，其他 GDD 改为"参见 effects-system"

**C-03: chain-reaction 验收标准 "5x5消除" 措辞误导**
- chain-reaction.md 验收标准: `先执行炸弹效果(5x5消除)`
- powerup-system.md 核心规则 #8: `道具效果范围内的目标行李箱: 不直接消除行李箱`
- 修复: 验收标准改为 `先执行炸弹效果(3x3范围内普通元素消除，行李箱通过相邻触发收集)`

#### Warnings (should resolve, but won't block)

**C-04: game-manager 依赖方向概念混淆**
- game-manager 的"下游依赖"实际含义是"我调度/调用它们"，而非"它们依赖我"
- board-system/swap-system/chain-reaction 的上游依赖中未列出 game-manager
- 建议: game-manager 依赖节改为"调度: 棋盘系统、交换系统、连锁反应系统、UI系统"

**C-05: systems-index.md 依赖图不准确**
- 依赖图显示 "交换 → 连锁反应" 直接箭头，但实际流程是 交换 → 游戏管理器 → 连锁反应
- game-manager 的依赖范围被严重低估
- 建议: 修正依赖图

**C-06: 重叠处理规则措辞不一致**
- board-system: `道具位置与目标位置重叠: 以道具为准`
- level-config: `powerups 位置与 targetPositions 重叠: 以最后写入的为准`
- 建议: 统一为 "以道具为准"

**C-07: rows/cols 参数双重声明**
- board-system 和 level-config 都声明拥有 rows/cols 参数
- 建议: level-config 为唯一 owner，board-system 为 consumer

---

### Game Design Issues

#### Blocking

**D-01: 道具触发流程未明确包含公文包收集步骤**
- chain-reaction.md 核心循环步骤 5: 触发相邻目标公文包 -- 这一步在三消消除后执行
- 但步骤 5 之前的道具触发(在循环开始前)未明确包含公文包收集
- powerup-system 规则 #8 说公文包通过相邻触发收集，但 chain-reaction 的道具处理流程未调用 target-trigger
- 修复: chain-reaction 道具触发部分增加 `触发相邻公文包` 步骤

**D-02: 胜利条件数据源不明确**
- board-system: `checkWinCondition()` 维护 collectedTargets 计数
- target-trigger: `getCollectedCount()` 也维护收集计数
- 两个系统都维护收集计数，谁是权威数据源？
- 修复: target-trigger 为收集计数的唯一 owner，board-system.checkWinCondition() 委托给 target-trigger.getCollectedCount()

#### Warnings

**D-03: 无死局检测机制**
- 公文包位置固定不下落，消除后可能产生无法通过交换产生消除的局面
- 设计规格已标注 "Demo阶段: 暂不实现"，但风险未在所有 GDD 中统一说明
- 建议: 在 game-manager 边界情况中明确记录此设计决策

**D-04: 认知负载评估**
- 核心循环中玩家主动关注: 交换系统 (1个)
- 自动运行: 三消检测、目标触发、道具、重力填充、连锁反应、特效 (6个)
- 风险: 低。玩家只需做交换决策，其余自动执行

**D-05: 道具平衡性评估**
- 炸弹 3x3 = 9 格，火箭整行/列 8-9 格，螺旋炸弹 2x2 = 4 格 + 飞行落点
- 建议: 关卡配置时控制各道具生成频率，确保四种道具各有使用场景

---

### Cross-System Scenario Issues

Scenarios walked: 4

**Scenario 1: 玩家执行有效交换产生三消**
- 流程: 交换系统 → 游戏管理器(Processing) → 连锁反应(检测→消除→触发目标→重力→填充→循环) → 游戏管理器(Idle)
- 结果: PASS。数据流清晰，时序正确。

**Scenario 2: 玩家交换触发道具**
- 流程: 交换系统 → 游戏管理器 → 连锁反应(道具效果→触发相邻公文包→进入标准循环)
- 问题: D-01 已标记 -- 道具触发后的公文包收集步骤在 chain-reaction 中未明确

**Scenario 3: 连锁反应多次级联**
- 流程: 循环执行，每次: 检测→消除→触发→重力→填充→检测
- 终止条件: 无新匹配或达到 MAX_CHAIN_REACTION=10
- 结果: PASS。循环逻辑完整。

**Scenario 4: 最后一个公文包被收集(胜利)**
- 流程: 消除触发公文包 → target-trigger 收集 → 计数达 36 → 连锁反应循环结束 → 游戏管理器检查胜利 → Win 状态
- 问题: D-02 已标记 -- 计数数据源需明确

---

### GDDs Flagged for Revision

| GDD | Reason | Type | Priority |
|-----|--------|------|----------|
| effects-system.md | C-01: 错误引用 board-system 节点引用 | Consistency | Blocking |
| effects-system.md | C-02: 动画参数唯一 owner | Consistency | Blocking |
| chain-reaction.md | C-02/C-03: 参数重复 + 验收标准误导 | Consistency | Blocking |
| target-trigger.md | C-02/D-02: 参数重复 + 收集计数权威 | Consistency | Blocking |
| gravity-fill.md | C-02: 参数重复 | Consistency | Blocking |
| chain-reaction.md | D-01: 道具触发缺少公文包收集步骤 | Design | Blocking |
| board-system.md | D-02: checkWinCondition 数据源 | Design | Blocking |
| game-manager.md | C-04: 依赖方向概念混淆 | Consistency | Warning |
| systems-index.md | C-05: 依赖图不准确 | Consistency | Warning |
| board-system.md | C-06: 重叠规则措辞 | Consistency | Warning |
| level-config.md | C-07: rows/cols 参数双重声明 | Consistency | Warning |

---

### Verdict: PASS (已修复)

原有 7 个 Blocking 和 5 个 Warning 已全部修复。修复提交: 00e2da9。

---

### 规则修正记录 (2026-06-30)

根据第一轮测试反馈，以下规则已更新：

| 项目 | 旧规则 | 新规则 |
|------|--------|--------|
| 道具系统 | 预设3种(bomb/fan/drill) | 匹配生成4种(rocket_h/rocket_v/bomb/spiral_bomb) |
| 炸弹范围 | 5x5 | 3x3 |
| 目标数量 | 36个公文包，行4-7 | 约33个行李箱，行5-7 |
| 失败条件 | 无 | 步数耗尽(按关卡配置) |
| 道具组合 | 无 | 两个道具叠加同时触发(Color Bomb) |
