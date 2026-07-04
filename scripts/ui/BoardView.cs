using Godot;


/// <summary>
/// 棋盘视图。负责动态生成棋盘背景 Tile，并提供元素/背景的访问接口。
/// 不持有游戏逻辑数据，仅作为视觉层桥接 BoardManager。
/// </summary>
public partial class BoardView : Node2D
{
    private BoardManager _board;
    private Texture2D _tileTexture; // 格子背景贴图
    private Sprite2D[,] _tileBackgrounds; // Tile 背景网格
    private Node _tileContainer; // 存放 Tile 背景的容器

    /// <summary>
    /// 初始化棋盘视图。注入依赖并创建背景。
    /// </summary>
    public void Init(BoardManager board, Texture2D tileTexture)
    {
        _board = board;
        _tileTexture = tileTexture;

        // 清除 BoardNode 下已有的 Tile_* 节点（场景中的硬编码背景）
        ClearExistingTiles();

        // 创建 Tile 背景容器
        _tileContainer = new Node2D { Name = "TileContainer" };
        AddChild(_tileContainer);

        CreateBoardBackgrounds();

        GD.Print("[BoardView] 初始化完成");
    }

    /// <summary>
    /// 清除 BoardNode 下所有已有的 Tile_* 硬编码节点。
    /// </summary>
    private void ClearExistingTiles()
    {
        foreach (var child in GetChildren())
        {
            if (child.Name.ToString().StartsWith("Tile_"))
            {
                child.QueueFree();
            }
        }
    }

    /// <summary>
    /// 动态生成棋盘背景 Tile。遍历 rows*cols，为每个格子创建 Sprite2D。
    /// </summary>
    public void CreateBoardBackgrounds()
    {
        int rows = _board.Rows;
        int cols = _board.Cols;
        _tileBackgrounds = new Sprite2D[rows, cols];

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                var sprite = new Sprite2D
                {
                    Name = $"Tile_{row}_{col}",
                    Texture = _tileTexture,
                    Position = GameConstants.GridToWorld(row, col)
                };
                _tileContainer.AddChild(sprite);
                _tileBackgrounds[row, col] = sprite;
            }
        }

        GD.Print($"[BoardView] 创建 {rows * cols} 个背景 Tile");
    }

    /// <summary>
    /// 获取指定位置的元素节点（供 EffectSystem 使用）。
    /// ItemBase 本身就是 Node2D，直接返回引用。
    /// </summary>
    public ItemBase GetItemNode(int row, int col)
    {
        return _board.GetElement(row, col);
    }

    /// <summary>
    /// 获取指定位置的 Tile 背景节点。
    /// </summary>
    public Sprite2D GetTileBackground(int row, int col)
    {
        if (_tileBackgrounds == null) return null;
        if (row < 0 || row >= _tileBackgrounds.GetLength(0)) return null;
        if (col < 0 || col >= _tileBackgrounds.GetLength(1)) return null;
        return _tileBackgrounds[row, col];
    }

    /// <summary>
    /// 刷新棋盘显示。遍历 BoardManager 数据，同步所有元素的视觉位置。
    /// 当贴图更新时，同步刷新所有背景 Tile 的贴图。
    /// </summary>
    public void RefreshBoard(Texture2D newTileTexture = null)
    {
        // 如果提供了新贴图，更新背景
        if (newTileTexture != null)
        {
            _tileTexture = newTileTexture;
            if (_tileBackgrounds != null)
            {
                int rows = _tileBackgrounds.GetLength(0);
                int cols = _tileBackgrounds.GetLength(1);
                for (int row = 0; row < rows; row++)
                {
                    for (int col = 0; col < cols; col++)
                    {
                        if (_tileBackgrounds[row, col] != null)
                        {
                            _tileBackgrounds[row, col].Texture = _tileTexture;
                        }
                    }
                }
            }
        }

        // 同步所有元素的视觉位置
        _board.ForEach((item, row, col) =>
        {
            item.Position = GameConstants.GridToWorld(row, col);
        });

        GD.Print("[BoardView] 棋盘刷新完成");
    }
}
