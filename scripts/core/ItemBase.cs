using Godot;


/// <summary>
/// 元素基类。所有棋盘元素（普通元素、行李箱、道具）都继承此类。
/// 继承 Node2D，同时持有数据属性和视觉节点。
/// 纯逻辑系统只读取数据属性，不操作节点属性。
/// </summary>
public partial class ItemBase : Node2D
{
    private Sprite2D _sprite;

    /// <summary>元素类型</summary>
    public GameConstants.ElementType ElementType { get; private set; }

    /// <summary>行索引 (0=最顶行)</summary>
    public int Row { get; set; }

    /// <summary>列索引 (0=最左列)</summary>
    public int Col { get; set; }

    /// <summary>是否可被交换移动</summary>
    public bool IsMovable { get; set; }

    /// <summary>是否可被三消消除</summary>
    public bool IsEliminable { get; set; }

    public Sprite2D GetSprite()
    {
        if (_sprite == null)
            _sprite = GetNode<Sprite2D>("Sprite");
        return _sprite;
    }

    /// <summary>
    /// 初始化元素的基本属性。
    /// 由 ElementFactory 在创建实例后调用。
    /// </summary>
    public void Init(GameConstants.ElementType type, int row, int col)
    {
        ElementType = type;
        Row = row;
        Col = col;

        // 根据类型设置行为属性
        switch (type)
        {
            case GameConstants.ElementType.Suitcase:
                IsMovable = true;
                IsEliminable = true;
                break;
            case GameConstants.ElementType.Bomb:
            case GameConstants.ElementType.RocketH:
            case GameConstants.ElementType.RocketV:
            case GameConstants.ElementType.SpiralBomb:
                IsMovable = true;
                IsEliminable = false; // 道具不直接消除，通过效果触发
                break;
            default:
                IsMovable = true;
                IsEliminable = true;
                break;
        }

        // 设置节点位置
        Position = GameConstants.GridToWorld(row, col);
    }
}
