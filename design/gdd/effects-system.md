# 特效系统

> **状态**: 设计中
> **作者**: ricky_theseusa
> **最后更新**: 2026-06-30
> **支柱对齐**: 呈现层 (视觉反馈)

## 概述

特效系统负责游戏中所有视觉效果的播放和管理：元素消除动画、行李箱收集飞行动画、道具触发特效、元素下落动画、新元素填充动画。系统采用单例模式，封装 Godot 的 Tween 和 GPUParticles2D API，为其他系统提供简洁的动画播放接口。本系统只处理视觉表现，不修改游戏数据。

## 玩家体验

每次操作都有对应的视觉反馈：交换时元素平滑移动、消除时元素缩小消失并伴随粒子、行李箱飞入顶部栏、道具触发时大范围特效、下落时元素平滑滑动。这些效果让游戏“有手感”，操作不显得生硬。

## 详细设计

### 核心规则

1. EffectSystem 为单例组件，管理所有特效的播放
2. AnimationController 负责动画时序编排(确保消除→收集→重力→填充按顺序执行)
3. 提供的动画接口:
   - playEliminationAnimation(positions: Position[]): 消除动画，元素缩小+淡出，时长 0.2s
   - playCollectionAnimation(targets: Position[]): 行李箱飞行动画，从棋盘位置飞向顶部栏，时长 0.35s
   - playGravityAnimation(moves: MoveData[]): 重力下落动画，元素从旧位置平滑移动到新位置，时长 0.2s
   - playFillAnimation(newItems: NewItemData[]): 填充动画，新元素从顶部外滑入到目标位置，时长 0.15s
   - playSwapAnimation(posA: Position, posB: Position): 交换动画，两个元素互换位置，时长 0.15s
   - playRollbackAnimation(posA: Position, posB: Position): 回退动画，同交换动画
   - playRocketEffect(positions: Position[], direction: string): 火箭特效，水平或垂直光柱扫过，时长 0.3s
   - playBombEffect(center: Position): 炸弹特效，爆炸粒子 + 3x3范围闪烁，时长 0.3s
   - playSpiralBombEffect(positions: Position[]): 螺旋炸弹一段特效，2x2旋转气流效果，时长 0.3s
   - playSpiralBombFlyAnimation(from: Position, to: Position): 螺旋炸弹二段飞行动画，螺旋图标飞向空中再落到目标位置，时长 0.35s
   - playPowerupCombinationEffect(posA: Position, posB: Position): 道具组合特效，两个道具效果叠加动画，时长 0.4s
   - playTapTriggerAnimation(position: Position): 点击触发动画，道具原位闪烁高亮，时长 0.15s
4. 所有动画方法返回 Promise，在动画完成后 resolve
5. 粒子效果使用 Godot 的 GPUParticles2D 节点
6. 消除粒子: 小型爆裂效果，颜色与元素颜色匹配(可选，Demo阶段可统一颜色)
7. 收集粒子: 拖尾效果，跟随行李箱飞行轨迹
8. 道具粒子: 各自独特效果(火箭光柱/爆炸/旋转气流/组合叠加)
9. 动画播放时通过节点引用操作元素位置/缩放/透明度
10. 不阻塞游戏逻辑: 动画播放与数据操作分离，数据先变更，动画后播放

### 状态与转换

| 状态 | 描述 |
|------|------|
| Uninitialized | 未绑定节点引用 |
| Ready | 已初始化，可播放动画 |
| Playing | 正在播放动画 |

转换:
- Uninitialized → Ready: 初始化完成
- Ready → Playing: 开始播放动画
- Playing → Ready: 所有动画完成

### 与其他系统的交互

| 关联系统 | 交互方式 | 数据流向 |
|----------|----------|----------|
| 连锁反应系统 | 接收动画播放请求 | 连锁反应 → 特效: 请求播放各类动画 |
| 交换系统 | 接收交换/回退动画请求 | 交换系统 → 特效: 请求播放交换/回退动画 |
| UI系统 (BoardView) | 读取元素节点引用 | 特效 → UI: 获取元素节点以操作动画 |
| UI系统 | 通知 UI 动画事件 | 特效 → UI: 动画完成通知(可选) |

## 公式

**消除动画**:
```
tween(node)
  .to(0.1, { scale: Vec3(1.2, 1.2, 1) })  // 先放大
  .to(0.1, { scale: Vec3(0, 0, 1), opacity: 0 })  // 再缩小消失
  .call(() => 完成)
```

**收集飞行动画**:
```
tween(node)
  .to(0.35, { position: topBarPosition }, { easing: 'backIn' })
  .call(() => 完成)
```

**火箭特效**:
```
// 横向火箭: 水平光柱从左到右扫过整行
tween(node)
  .to(0.15, { scaleX: 9 }, { easing: 'quadOut' })  // 光柱扩展
  .to(0.15, { opacity: 0 })  // 淡出
  .call(() => 完成)
// 纵向火箭: 垂直光柱从上到下扫过整列
```

**炸弹爆炸特效**:
```
// 3x3范围爆炸粒子 + 范围闪烁
tween(node)
  .to(0.1, { scale: Vec3(1.5, 1.5, 1) })  // 放大
  .to(0.2, { scale: Vec3(0, 0, 1), opacity: 0 })  // 缩小消失
  .call(() => 完成)
```

**螺旋炸弹一段特效**:
```
// 2x2范围旋转气流
tween(node)
  .to(0.15, { rotation: 360 })  // 旋转
  .to(0.15, { scale: Vec3(0, 0, 1), opacity: 0 })  // 消失
  .call(() => 一段完成)
```

**螺旋炸弹二段飞行动画**:
```
// 螺旋图标从原位置飞向空中再落到随机位置
tween(node)
  .to(0.15, { position: skyPosition, scale: Vec3(0.5, 0.5, 1) }, { easing: 'quadOut' })  // 飞向空中缩小
  .to(0.2, { position: targetPosition, scale: Vec3(1, 1, 1) }, { easing: 'quadIn' })  // 落到目标位置
  .call(() => 二段完成)
```

**道具组合特效**:
```
// 两个道具效果叠加: 先同时播放两个道具特效，再播放联合消除闪烁
tween(nodeA)
  .to(0.2, { scale: Vec3(1.5, 1.5, 1) })  // 道具A放大
  .call(() => 道具A效果触发)
tween(nodeB)
  .to(0.2, { scale: Vec3(1.5, 1.5, 1) })  // 道具B放大
  .call(() => 道具B效果触发)
```

**点击触发动画**:
```
tween(node)
  .to(0.05, { scale: Vec3(1.3, 1.3, 1) })  // 放大闪烁
  .to(0.05, { scale: Vec3(1.0, 1.0, 1) })  // 恢复
  .to(0.05, { scale: Vec3(1.3, 1.3, 1) })  // 再次闪烁
  .to(0.0, { scale: Vec3(0, 0, 1), opacity: 0 })  // 触发后消失
  .call(() => 完成)
```

**重力下落动画**:
```
tween(node)
  .to(0.2, { position: targetPosition }, { easing: 'bounceOut' })
  .call(() => 完成)
```

**填充滑入动画**:
```
// 初始位置: 棋盘顶部外 (y = boardTop + offset)
tween(node)
  .to(0.15, { position: targetPosition }, { easing: 'quadIn' })
  .call(() => 完成)
```

## 边界情况

- **元素节点已被销毁但动画仍在播放**: 动画前检查节点有效性，节点无效则跳过
- **多个动画同时请求**: 按连锁反应系统的顺序串行执行，不并行
- **动画播放中游戏被重置**: 停止所有正在播放的动画，清空动画队列
- **粒子系统未绑定**: 对应特效降级为简单缩放/淡出动画，不崩溃
- **行李箱飞行目标位置(顶部栏)未确定**: 使用默认位置(屏幕顶部中央)
- **大量元素同时消除(如火箭扫整行)**: 所有元素同时播放消除动画，不做延迟错开(Demo阶段简化)

## 依赖关系

- **上游依赖**: UI系统/BoardView (获取元素节点引用)
- **下游依赖**: 无 (特效是终端呈现)
- 本系统是 Layer 4 (呈现层)，跨层被各系统调用

## 可调参数

| 参数 | 类型 | 默认值 | 说明 |
|------|------|--------|------|
| ELIMINATION_DURATION | float | 0.2 | 消除动画时长 |
| COLLECTION_DURATION | float | 0.35 | 收集飞行动画时长 |
| GRAVITY_DURATION | float | 0.2 | 重力下落动画时长 |
| FILL_DURATION | float | 0.15 | 填充滑入动画时长 |
| SWAP_DURATION | float | 0.15 | 交换动画时长 |
| POWERUP_EFFECT_DURATION | float | 0.3 | 道具特效时长 |

## 视觉/音频需求

- 消除粒子效果: 小型爆裂，4种颜色对应4种元素
- 收集拖尾: 橙色光点拖尾
- 火箭触发: 水平/垂直光柱扫过 + 元素被吹散
- 炸弹爆炸: 3x3范围爆炸粒子 + 屏幕轻微震动
- 螺旋炸弹: 旋转气流粒子 + 飞行动画
- 道具组合: 两个道具特效叠加 + 联合消除范围闪烁
- 以上粒子效果在 Demo 阶段可使用 Godot 内置粒子系统，后续替换为定制效果

## UI 需求

本系统无直接 UI 需求。特效在棋盘区域的元素节点上播放。

## 验收标准

- **GIVEN** 3个消除位置，**WHEN** 调用 playEliminationAnimation()，**THEN** 3个元素节点播放缩小+淡出动画，0.2s 后完成
- **GIVEN** 2个行李箱位置，**WHEN** 调用 playCollectionAnimation()，**THEN** 2个行李箱节点飞向顶部栏，0.35s 后完成
- **GIVEN** 一个下位移，**WHEN** 调用 playGravityAnimation()，**THEN** 元素从旧位置平滑移动到新位置，0.2s 后完成
- **GIVEN** 一个新元素，**WHEN** 调用 playFillAnimation()，**THEN** 元素从顶部外滑入到目标位置，0.15s 后完成
- **GIVEN** 炸弹位置，**WHEN** 调用 playBombEffect()，**THEN** 播放3x3范围爆炸粒子效果
- **GIVEN** 横向火箭位置，**WHEN** 调用 playRocketEffect(positions, 'horizontal')，**THEN** 播放水平光柱扫过整行动画
- **GIVEN** 纵向火箭位置，**WHEN** 调用 playRocketEffect(positions, 'vertical')，**THEN** 播放垂直光柱扫过整列动画
- **GIVEN** 螺旋炸弹位置，**WHEN** 调用 playSpiralBombEffect()，**THEN** 播放2x2旋转气流粒子效果，0.3s 后一段完成
- **GIVEN** 螺旋炸弹一段完成，**WHEN** 调用 playSpiralBombFlyAnimation()，**THEN** 螺旋图标飞向空中再落到随机位置，0.35s 后二段完成
- **GIVEN** 两个道具组合，**WHEN** 调用 playPowerupCombinationEffect()，**THEN** 播放两个道具叠加特效，0.4s 后完成
- **GIVEN** 道具被点击触发，**WHEN** 调用 playTapTriggerAnimation()，**THEN** 道具原位闪烁高亮后触发效果
- **GIVEN** 节点已被销毁，**WHEN** 尝试播放动画，**THEN** 不崩溃，跳过该节点
- **GIVEN** 粒子系统未绑定，**WHEN** 请求播放粒子效果，**THEN** 降级为简单动画

## 开放问题

无当前开放问题。
