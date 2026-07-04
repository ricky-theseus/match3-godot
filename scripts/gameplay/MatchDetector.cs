using System.Collections.Generic;
using Godot;


/// <summary>
/// 三消检测系统。纯逻辑类，负责扫描棋盘找出所有匹配组。
/// 只检测不消除，返回数据供调用方处理。
/// </summary>
public class MatchDetector
{
    private BoardManager _board;

    /// <summary>
    /// 初始化，注入棋盘管理器。
    /// </summary>
    public void Init(BoardManager board)
    {
        _board = board;
    }

    /// <summary>
    /// 检测棋盘上所有匹配组（横向和纵向）。
    /// 同一元素可同时属于横向和纵向匹配组，两组分别记录不合并。
    /// </summary>
    public List<MatchGroup> DetectAllMatches()
    {
        var matches = new List<MatchGroup>();

        // 横向检测：逐行扫描
        for (int row = 0; row < _board.Rows; row++)
        {
            int col = 0;
            while (col < _board.Cols)
            {
                var item = _board.GetElement(row, col);
                if (item == null || !GameConstants.IsMatchable(item.ElementType))
                {
                    col++;
                    continue;
                }

                var elementType = item.ElementType;
                var positions = new List<GridPosition>();
                int startCol = col;

                // 找出连续相同类型的最大段
                while (col < _board.Cols)
                {
                    var current = _board.GetElement(row, col);
                    if (current != null && current.ElementType == elementType)
                    {
                        positions.Add(new GridPosition(row, col));
                        col++;
                    }
                    else
                    {
                        break;
                    }
                }

                // 段长度 >= 3 记录为横向匹配组
                if (positions.Count >= 3)
                {
                    matches.Add(new MatchGroup
                    {
                        Direction = MatchGroup.MatchDirection.Horizontal,
                        ElementType = elementType,
                        Positions = positions
                    });
                    GD.Print($"[MatchDetector] 横向匹配: {elementType} 行{row} 列{startCol}-{col - 1} ({positions.Count}连)");
                }
            }
        }

        // 纵向检测：逐列扫描
        for (int col = 0; col < _board.Cols; col++)
        {
            int row = 0;
            while (row < _board.Rows)
            {
                var item = _board.GetElement(row, col);
                if (item == null || !GameConstants.IsMatchable(item.ElementType))
                {
                    row++;
                    continue;
                }

                var elementType = item.ElementType;
                var positions = new List<GridPosition>();
                int startRow = row;

                // 找出连续相同类型的最大段
                while (row < _board.Rows)
                {
                    var current = _board.GetElement(row, col);
                    if (current != null && current.ElementType == elementType)
                    {
                        positions.Add(new GridPosition(row, col));
                        row++;
                    }
                    else
                    {
                        break;
                    }
                }

                // 段长度 >= 3 记录为纵向匹配组
                if (positions.Count >= 3)
                {
                    matches.Add(new MatchGroup
                    {
                        Direction = MatchGroup.MatchDirection.Vertical,
                        ElementType = elementType,
                        Positions = positions
                    });
                    GD.Print($"[MatchDetector] 纵向匹配: {elementType} 列{col} 行{startRow}-{row - 1} ({positions.Count}连)");
                }
            }
        }

        GD.Print($"[MatchDetector] 检测完成，共 {matches.Count} 个匹配组");
        return matches;
    }
}
