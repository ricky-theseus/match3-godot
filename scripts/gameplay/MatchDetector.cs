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

        // [3] 2x2 方块检测
        var seen = new HashSet<GridPosition>();
        for (int r = 0; r < _board.Rows - 1; r++)
        {
            for (int c = 0; c < _board.Cols - 1; c++)
            {
                if (seen.Contains(new GridPosition(r, c)))
                    continue;

                var item = _board.GetElement(r, c);
                if (item == null || !GameConstants.IsMatchable(item.ElementType))
                    continue;

                var type = item.ElementType;
                var tl = _board.GetElement(r, c);
                var tr = _board.GetElement(r, c + 1);
                var bl = _board.GetElement(r + 1, c);
                var br = _board.GetElement(r + 1, c + 1);

                if (tl != null && tr != null && bl != null && br != null &&
                    tl.ElementType == type && tr.ElementType == type &&
                    bl.ElementType == type && br.ElementType == type)
                {
                    var positions = new List<GridPosition>
                    {
                        new(r, c), new(r, c + 1), new(r + 1, c), new(r + 1, c + 1)
                    };
                    matches.Add(new MatchGroup
                    {
                        Direction = MatchGroup.MatchDirection.Square,
                        ElementType = type,
                        Positions = positions
                    });
                    foreach (var pos in positions)
                        seen.Add(pos);
                    GD.Print($"[MatchDetector] 2x2方块匹配: {type} 位置({r},{c})");
                }
            }
        }

        GD.Print($"[MatchDetector] 检测完成，共 {matches.Count} 个匹配组");
        return matches;
    }

    /// <summary>
    /// 扩展匹配组，将每个匹配组的四邻域同类型元素纳入消除集合。
    /// 只做一层邻域补全（不递归），用于短尾 T / 阶形 L 的尾巴补全。
    /// </summary>
    public HashSet<GridPosition> ExpandMatches(List<MatchGroup> matches)
    {
        var expanded = new HashSet<GridPosition>();

        foreach (var match in matches)
        {
            var matchSet = new HashSet<GridPosition>(match.Positions);

            foreach (var pos in match.Positions)
            {
                var (r, c) = (pos.Row, pos.Col);

                CheckAndAddNeighbor(r - 1, c, match.ElementType, matchSet);
                CheckAndAddNeighbor(r + 1, c, match.ElementType, matchSet);
                CheckAndAddNeighbor(r, c - 1, match.ElementType, matchSet);
                CheckAndAddNeighbor(r, c + 1, match.ElementType, matchSet);
            }

            foreach (var p in matchSet)
                expanded.Add(p);
        }

        int rawCount = 0;
        foreach (var m in matches) rawCount += m.Positions.Count;
        GD.Print($"[MatchDetector] 匹配扩展: 原始 {rawCount} → 扩展后 {expanded.Count} 个位置");
        return expanded;
    }

    private void CheckAndAddNeighbor(int r, int c, GameConstants.ElementType type, HashSet<GridPosition> set)
    {
        if (!_board.IsInBounds(r, c))
            return;
        var item = _board.GetElement(r, c);
        if (item != null && item.ElementType == type)
            set.Add(new GridPosition(r, c));
    }
}
