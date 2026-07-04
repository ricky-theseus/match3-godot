# ADR-0005: 元素类型系统与 ItemBase 继承结构

## 状态
Proposed

## 日期
2026-06-30

## 引擎兼容性

| 字段 | 值 |
|------|-----|
| **引擎** | Godot 4.4.1 |
| **领域** | Core（类型系统） |
| **知识风险** | 低 |
| **参考文档** | docs/engine-reference/godot/VERSION.md |
| **版本外 API** | 无 |
| **需验证行为** | 无 |

## ADR 依赖

| 字段 | 值 |
|------|-----|
| **依赖** | ADR-0001（目录结构）、ADR-0002（节点架构） |
| **解锁** | 无 |
| **阻塞** | 无 |
| **排序说明** | 依赖 ADR-0001/0002 确定代码组织后，定义元素类型系统的继承结构 |

## 上下文

### 问题陈述
游戏有 9 种元素类型（4 种普通元素 + 行李箱 + 4 种道具），它们有不同的行为规则：
- 普通元素（布丁、枕头、叶子、灯）: 参与三消检测，可移动
- 行李箱: 不参与检测，不受重力影响，被相邻触发时收集
- 横向火箭/纵向火箭/炸弹/螺旋炸弹: 不参与检测，有各自的效果范围

需要决定：使用继承体系（每种类型一个子类）、还是统一基类 + 类型枚举？

### 约束
- ItemBase 继承 Godot 的 Node2D
- 元素需要被棋盘管理器存储为统一类型 `ItemBase[,]`
- 元素工厂需要根据类型创建对应的 PackedScene 实例
- 三消检测只针对 4 种普通元素
- 行李箱不受重力影响，其他元素受重力影响

### 需求
- 覆盖 TR-EF-001（类型到预制体映射）、TR-EF-002（创建接口）、TR-EF-003（回收接口）
- 棋盘管理器可以统一存储所有元素类型
- 各系统可以根据类型执行不同逻辑

## 决策

采用 **统一基类 + 类型枚举** 的扁平结构，不使用继承体系。

### 类型枚举

```csharp
public enum ElementType
{
    // 普通元素（参与三消检测）
    Pudding,      // 布丁
    Pillow,       // 枕头
    Leaf,         // 叶子
    Lamp,         // 灯

    // 目标元素（被收集）
    Suitcase,     // 行李箱

    // 道具元素
    RocketH,      // 横向火箭
    RocketV,      // 纵向火箭
    Bomb,         // 炸弹
    SpiralBomb    // 螺旋炸弹
}
```

### 统一基类

```csharp
public partial class ItemBase : Node2D
{
    public ElementType ElementType { get; private set; }
    public int Row { get; set; }
    public int Col { get; set; }
    public bool IsMovable { get; set; }
    public bool IsEliminable { get; set; }

    public void Init(ElementType type, int row, int col)
    {
        ElementType = type;
        Row = row;
        Col = col;

        // 根据类型设置行为属性
        switch (type)
        {
            case ElementType.Suitcase:
                IsMovable = false;
                IsEliminable = false;
                break;
            case ElementType.Bomb:
            case ElementType.RocketH:
            case ElementType.RocketV:
            case ElementType.SpiralBomb:
                IsMovable = true;
                IsEliminable = false;  // 道具不直接消除，通过效果触发
                break;
            default:
                IsMovable = true;
                IsEliminable = true;
                break;
        }
    }
}
```

### 类型行为查询

各系统通过枚举值判断行为，不通过多态：

```csharp
// MatchDetector: 只检测普通元素
private static readonly HashSet<ElementType> MatchableTypes = new()
{
    ElementType.Pudding, ElementType.Pillow,
    ElementType.Leaf, ElementType.Lamp
};

public static bool IsMatchable(ItemBase item)
    => MatchableTypes.Contains(item.ElementType);

// GravityFillSystem: 行李箱不受重力
public static bool IsAffectedByGravity(ItemBase item)
    => item.ElementType != ElementType.Suitcase;

// PowerupSystem: 道具效果范围查询
public static List<Position> GetPowerupRange(ElementType type, Position pos)
{
    return type switch
    {
        ElementType.Bomb => GetBombRange(pos, 1),        // 3x3
        ElementType.RocketH => GetRocketHRange(pos),     // 整行
        ElementType.RocketV => GetRocketVRange(pos),     // 整列
        ElementType.SpiralBomb => GetSpiralBombRange(pos), // 2x2
        _ => new List<Position>()
    };
}
```

### 预制体映射

```csharp
// ElementFactory 中的映射表
private static readonly Dictionary<ElementType, string> PrefabMap = new()
{
    [ElementType.Pudding] = "res://scenes/prefabs/NormalItem.tscn",
    [ElementType.Pillow] = "res://scenes/prefabs/NormalItem.tscn",
    [ElementType.Leaf] = "res://scenes/prefabs/NormalItem.tscn",
    [ElementType.Lamp] = "res://scenes/prefabs/NormalItem.tscn",
    [ElementType.Suitcase] = "res://scenes/prefabs/TargetSuitcase.tscn",
    [ElementType.RocketH] = "res://scenes/prefabs/RocketH.tscn",
    [ElementType.RocketV] = "res://scenes/prefabs/RocketV.tscn",
    [ElementType.Bomb] = "res://scenes/prefabs/Bomb.tscn",
    [ElementType.SpiralBomb] = "res://scenes/prefabs/SpiralBomb.tscn",
};
```

## 备选方案

### 方案 B: 继承体系
- **描述**: ItemBase → NormalItem / SuitcaseItem / PowerupItem → RocketHItem / RocketVItem / BombItem / SpiralBombItem
- **优点**: 多态，各类型自带行为逻辑
- **缺点**: 类数量膨胀（至少 9 个子类），棋盘数组需要统一类型，多态行为在 Demo 中用不到
- **拒绝原因**: 过度设计。元素之间的差异只是数据属性（IsMovable、IsEliminable）和行为查询（switch），不需要多态

### 方案 C: 组件组合（ECS 风格）
- **描述**: ItemBase 只有基础属性，通过挂载不同组件获得行为（MatchableComponent、GravityComponent 等）
- **优点**: 最灵活，可自由组合行为
- **缺点**: 组件数量多，初始化复杂，Demo 规模完全不需要
- **拒绝原因**: 严重过度设计

## 后果

### 正面
- 所有元素统一为 ItemBase 类型，棋盘数组简单
- 新增元素类型只需：添加枚举值 + 在 Init() 中添加属性 + 在工厂映射中添加 PackedScene
- 行为逻辑集中在查询函数中，便于审查和修改
- 与 GDD 中的类型描述直接对应

### 负面
- switch 语句分散在多个系统中，新增类型时需要逐一检查
- 如果某种道具需要复杂的状态逻辑，扁平结构可能不够

### 风险
- **风险**: 新增元素类型时遗漏某个系统的处理逻辑
- **缓解**: 使用 `HashSet` 做类型查询（如 MatchableTypes），新增类型时只需在 Set 中添加或删除

## GDD 需求覆盖

| GDD 系统 | 需求 | 本 ADR 如何覆盖 |
|----------|------|----------------|
| 元素工厂 | TR-EF-001 类型到预制体映射 | PrefabMap 枚举→路径映射 |
| 元素工厂 | TR-EF-002 CreateItem 接口 | ElementFactory.CreateItem(type, row, col, parent) |
| 元素工厂 | TR-EF-003 ReturnItemToPool 接口 | ElementFactory.ReturnItemToPool(item) |
| 三消检测 | TR-MD-002 仅 4 种普通元素参与检测 | MatchableTypes HashSet 过滤 |
| 重力填充 | TR-GF-001 行李箱不受重力 | IsAffectedByGravity() 查询 |
| 道具系统 | TR-PU-001 四种道具有各自范围 | GetPowerupRange() switch 分发 |

## 性能影响
- **CPU**: switch 语句 O(1)，HashSet 查询 O(1)，无性能问题
- **内存**: 每个 ItemBase 实例只增加一个枚举字段，72 个元素可忽略
- **加载时间**: 预制体映射表在编译时确定

## 迁移计划
不适用（新项目）。如果未来道具需要复杂状态逻辑，可以将单个道具的逻辑抽取为独立类，不影响 ItemBase 结构。

## 验证标准
- 9 种 ElementType 枚举值全部定义
- ItemBase.Init() 根据类型正确设置 IsMovable 和 IsEliminable
- ElementFactory 的 PrefabMap 覆盖全部 9 种类型
- MatchDetector 只检测 MatchableTypes 中的元素
- GravityFillSystem 跳过 Suitcase

## 关联决策
- ADR-0001: 目录结构中 ItemBase.cs 在 core/ 目录
- ADR-0002: ItemBase 继承 Node2D，由 ElementFactory 创建
- ADR-0003: 纯逻辑系统只读取 ItemBase 的数据属性，不操作节点
