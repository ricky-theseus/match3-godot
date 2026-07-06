using System.Collections.Generic;
using Godot;


/// <summary>
/// 全局常量和共享类型定义。
/// 被所有层导入的公共依赖。
/// </summary>
public static class GameConstants
{
    // --- 棋盘常量 ---
    public const int BoardRows = 8;
    public const int BoardCols = 9;
    public const float CellSize = 50f; // 每格像素（9列x50=450宽）

    // --- 连锁反应 ---
    public const int MaxChainReaction = 10;

    // --- 交换 ---
    public const float SwapThreshold = 20f; // 滑动阈值（像素）

    // --- 元素类型枚举 ---
    public enum ElementType
    {
        // 普通元素（参与三消检测）
        Pudding,
        Pillow,
        Leaf,
        Lamp,

        // 目标元素（被收集）
        Suitcase,

        // 道具元素
        RocketH,
        RocketV,
        Bomb,
        SpiralBomb
    }

    // --- 游戏状态 ---
    public enum GameState
    {
        Loading,
        Initializing,
        Idle,
        Processing,
        Win,
        Lose,
        Paused
    }

    // --- 动画时长（唯一权威） ---
    public static class AnimationDurations
    {
        public const double Elimination = 0.45;      // 消除要明显可见
        public const double Collection = 0.5;        // 行李箱飞行稍慢
        public const double Gravity = 0.4;           // 下落要能看清
        public const double Fill = 0.35;             // 新元素滑入稍慢
        public const double Swap = 0.25;             // 交换要能看清
        public const double Rollback = 0.25;         // 同交换
        public const double RocketEffect = 0.6;      // 火箭特效更慢更明显
        public const double BombEffect = 0.6;        // 炸弹特效更慢更明显
        public const double SpiralBombEffect = 0.6;  // 螺旋炸弹更慢更明显
    }

    // --- 工具方法 ---

    /// <summary>
    /// 将网格坐标转换为世界坐标。
    /// 行0=最顶行，列0=最左列。Godot Y轴向下递增，无需翻转。
    /// </summary>
    public static Vector2 GridToWorld(int row, int col)
    {
        float x = col * CellSize + CellSize * 0.5f;
        float y = row * CellSize + CellSize * 0.5f;
        return new Vector2(x, y);
    }

    /// <summary>
    /// 将世界坐标转换为网格坐标。
    /// </summary>
    public static (int Row, int Col) WorldToGrid(Vector2 worldPos)
    {
        int col = Mathf.FloorToInt(worldPos.X / CellSize);
        int row = Mathf.FloorToInt(worldPos.Y / CellSize);
        return (row, col);
    }

    /// <summary>
    /// 判断元素类型是否为普通可匹配元素。
    /// </summary>
    public static bool IsMatchable(ElementType type)
    {
        return type is ElementType.Pudding or ElementType.Pillow
            or ElementType.Leaf or ElementType.Lamp;
    }

    /// <summary>
    /// 判断元素是否受重力影响。
    /// 所有元素（包括行李箱）都受重力影响。
    /// </summary>
    public static bool IsAffectedByGravity(ElementType type)
    {
        return true;
    }

    private static readonly System.Random _rng = new();

    /// <summary>共享随机数生成器，供外部需要随机化的逻辑使用。</summary>
    public static System.Random SharedRng => _rng;

    /// <summary>
    /// 所有普通可匹配元素类型列表。
    /// </summary>
    public static readonly ElementType[] NormalElementTypes = new[]
    {
        ElementType.Pudding, ElementType.Pillow, ElementType.Leaf, ElementType.Lamp
    };

    /// <summary>
    /// 获取随机普通元素类型。
    /// </summary>
    public static ElementType GetRandomNormalType()
    {
        return NormalElementTypes[_rng.Next(NormalElementTypes.Length)];
    }
}

/// <summary>
/// 网格位置记录。
/// </summary>
public record struct GridPosition(int Row, int Col);

/// <summary>
/// 匹配组数据。
/// </summary>
public class MatchGroup
{
    public enum MatchDirection { Horizontal, Vertical, Square }
    public MatchDirection Direction { get; set; }
    public GameConstants.ElementType ElementType { get; set; }
    public List<GridPosition> Positions { get; set; } = new();
}

/// <summary>
/// 重力位移数据。
/// </summary>
public record MoveData(GridPosition From, GridPosition To, ItemBase Item);

/// <summary>
/// 填充新元素数据。
/// </summary>
public record NewItemData(GridPosition Position, ItemBase Item);

/// <summary>
/// 关卡数据结构。
/// </summary>
public class LevelData
{
    public int LevelId { get; set; }
    public int Rows { get; set; }
    public int Cols { get; set; }
    public int TargetCount { get; set; }
    public List<GridPosition> TargetPositions { get; set; } = new();
    public int MaxSteps { get; set; }
    public string WinConditionType { get; set; } = "collect_all_targets";
}
