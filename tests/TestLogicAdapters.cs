using System;
using System.Collections.Generic;

namespace Match3Tests;

/// <summary>
/// 测试用匹配检测器。复制 MatchDetector.DetectAllMatches() 的核心算法，
/// 使用 TestBoard 代替 BoardManager，去除 GD.Print 日志调用。
/// </summary>
public class TestMatchDetector
{
    private readonly TestBoard _board;

    public TestMatchDetector(TestBoard board)
    {
        _board = board;
    }

    /// <summary>
    /// 检测棋盘上所有匹配组（横向和纵向）。
    /// 复制自 MatchDetector.DetectAllMatches()。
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

                if (positions.Count >= 3)
                {
                    matches.Add(new MatchGroup
                    {
                        Direction = MatchGroup.MatchDirection.Horizontal,
                        ElementType = elementType,
                        Positions = positions
                    });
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

                if (positions.Count >= 3)
                {
                    matches.Add(new MatchGroup
                    {
                        Direction = MatchGroup.MatchDirection.Vertical,
                        ElementType = elementType,
                        Positions = positions
                    });
                }
            }
        }

        return matches;
    }
}

/// <summary>
/// 测试用目标触发系统。复制 TargetTriggerSystem 的核心算法。
/// </summary>
public class TestTargetTriggerSystem
{
    private readonly TestBoard _board;
    private int _collectedCount;

    public TestTargetTriggerSystem(TestBoard board)
    {
        _board = board;
        _collectedCount = 0;
    }

    /// <summary>
    /// 检查消除位置所在行和列，找出被触发的行李箱。
    /// 复制自 TargetTriggerSystem.FindTriggeredTargets()。
    /// </summary>
    public List<GridPosition> FindTriggeredTargets(List<GridPosition> eliminatedPositions)
    {
        var triggeredTargets = new HashSet<GridPosition>();

        var affectedRows = new HashSet<int>();
        var affectedCols = new HashSet<int>();
        foreach (var pos in eliminatedPositions)
        {
            affectedRows.Add(pos.Row);
            affectedCols.Add(pos.Col);
        }

        foreach (int row in affectedRows)
        {
            for (int col = 0; col < _board.Cols; col++)
            {
                var item = _board.GetElement(row, col);
                if (item != null && item.ElementType == GameConstants.ElementType.Suitcase)
                {
                    triggeredTargets.Add(new GridPosition(row, col));
                }
            }
        }

        foreach (int col in affectedCols)
        {
            for (int row = 0; row < _board.Rows; row++)
            {
                var item = _board.GetElement(row, col);
                if (item != null && item.ElementType == GameConstants.ElementType.Suitcase)
                {
                    triggeredTargets.Add(new GridPosition(row, col));
                }
            }
        }

        return new List<GridPosition>(triggeredTargets);
    }

    /// <summary>
    /// 收集目标：从棋盘移除行李箱，计数+1。
    /// </summary>
    public void CollectTargets(List<GridPosition> targets)
    {
        foreach (var pos in targets)
        {
            if (_board.IsInBounds(pos.Row, pos.Col))
            {
                var item = _board.GetElement(pos.Row, pos.Col);
                if (item != null && item.ElementType == GameConstants.ElementType.Suitcase)
                {
                    _board.RemoveElement(pos.Row, pos.Col);
                    _collectedCount++;
                }
            }
        }
    }

    public int GetCollectedCount() => _collectedCount;
    public void ResetCollectedCount() => _collectedCount = 0;
}

/// <summary>
/// 测试用重力填充系统。复制 GravityFillSystem 的核心算法。
/// </summary>
public class TestGravityFillSystem
{
    private readonly TestBoard _board;
    private readonly Random _rng = new(42); // 固定种子，便于测试

    public TestGravityFillSystem(TestBoard board)
    {
        _board = board;
    }

    /// <summary>
    /// 应用重力。返回位移列表。
    /// 复制自 GravityFillSystem.ApplyGravityAndFill()，但不填充新元素（由测试自行控制）。
    /// </summary>
    public List<(GridPosition From, GridPosition To, TestItem Item)> ApplyGravity()
    {
        var moves = new List<(GridPosition, GridPosition, TestItem)>();

        for (int col = 0; col < _board.Cols; col++)
        {
            int writeRow = _board.Rows - 1;

            for (int readRow = _board.Rows - 1; readRow >= 0; readRow--)
            {
                var item = _board.GetElement(readRow, col);
                if (item != null)
                {
                    if (readRow != writeRow)
                    {
                        _board.SetElement(readRow, col, null);
                        _board.SetElement(writeRow, col, item);
                        moves.Add((
                            new GridPosition(readRow, col),
                            new GridPosition(writeRow, col),
                            item));
                    }
                    writeRow--;
                }
            }
        }

        return moves;
    }

    /// <summary>
    /// 应用重力并填充新元素（使用指定类型或随机类型）。
    /// </summary>
    public (List<(GridPosition From, GridPosition To, TestItem Item)> Moves,
            List<(GridPosition Pos, TestItem Item)> NewItems)
        ApplyGravityAndFill(GameConstants.ElementType? fillType = null)
    {
        var moves = ApplyGravity();
        var newItems = new List<(GridPosition, TestItem)>();

        for (int col = 0; col < _board.Cols; col++)
        {
            for (int fillRow = 0; fillRow < _board.Rows; fillRow++)
            {
                if (_board.IsEmpty(fillRow, col))
                {
                    var type = fillType ?? GameConstants.ElementType.Pudding;
                    var item = _board.PlaceElement(fillRow, col, type);
                    newItems.Add((new GridPosition(fillRow, col), item));
                }
            }
        }

        return (moves, newItems);
    }
}

/// <summary>
/// 测试用道具系统。复制 PowerupSystem 的核心算法。
/// </summary>
public class TestPowerupSystem
{
    private readonly TestBoard _board;

    public TestPowerupSystem(TestBoard board)
    {
        _board = board;
    }

    /// <summary>
    /// 获取道具效果影响的位置列表。
    /// 复制自 PowerupSystem.GetAffectedPositions()。
    /// </summary>
    public List<GridPosition> GetAffectedPositions(GameConstants.ElementType powerupType, GridPosition pos)
    {
        var positions = new List<GridPosition>();

        switch (powerupType)
        {
            case GameConstants.ElementType.RocketH:
                for (int c = 0; c < _board.Cols; c++)
                    positions.Add(new GridPosition(pos.Row, c));
                break;

            case GameConstants.ElementType.RocketV:
                for (int r = 0; r < _board.Rows; r++)
                    positions.Add(new GridPosition(r, pos.Col));
                break;

            case GameConstants.ElementType.Bomb:
                for (int dr = -1; dr <= 1; dr++)
                    for (int dc = -1; dc <= 1; dc++)
                    {
                        int r = pos.Row + dr;
                        int c = pos.Col + dc;
                        if (_board.IsInBounds(r, c))
                            positions.Add(new GridPosition(r, c));
                    }
                break;

            case GameConstants.ElementType.SpiralBomb:
                var offsets = new (int dr, int dc)[] { (0, 0), (0, 1), (1, 0), (1, 1) };
                foreach (var (dr, dc) in offsets)
                {
                    int r = pos.Row + dr;
                    int c = pos.Col + dc;
                    if (_board.IsInBounds(r, c))
                        positions.Add(new GridPosition(r, c));
                }
                break;
        }

        return positions;
    }

    /// <summary>
    /// 检测道具生成（4连 → 火箭）。
    /// 复制自 PowerupSystem.DetectPowerupGeneration()。
    /// </summary>
    public (GameConstants.ElementType? PowerupType, GridPosition Position)? DetectPowerupGeneration(MatchGroup matchGroup)
    {
        if (matchGroup == null || matchGroup.Positions.Count < 3)
            return null;

        int count = matchGroup.Positions.Count;

        if (count >= 5)
            return null;

        if (count == 4)
        {
            var powerupType = matchGroup.Direction == MatchGroup.MatchDirection.Horizontal
                ? GameConstants.ElementType.RocketH
                : GameConstants.ElementType.RocketV;
            var centerPos = matchGroup.Positions[1];
            return (powerupType, centerPos);
        }

        return null;
    }

    /// <summary>
    /// 检测 T/L 型匹配。
    /// 复制自 PowerupSystem.DetectTLMatch()。
    /// </summary>
    public (GameConstants.ElementType? PowerupType, GridPosition Position)? DetectTLMatch(List<MatchGroup> allMatches)
    {
        var horizontalMatches = new List<MatchGroup>();
        var verticalMatches = new List<MatchGroup>();

        foreach (var match in allMatches)
        {
            if (match.Direction == MatchGroup.MatchDirection.Horizontal)
                horizontalMatches.Add(match);
            else
                verticalMatches.Add(match);
        }

        foreach (var hMatch in horizontalMatches)
        {
            foreach (var vMatch in verticalMatches)
            {
                if (hMatch.ElementType != vMatch.ElementType)
                    continue;

                var hSet = new HashSet<GridPosition>(hMatch.Positions);
                foreach (var vPos in vMatch.Positions)
                {
                    if (hSet.Contains(vPos))
                    {
                        return (GameConstants.ElementType.Bomb, vPos);
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 检测 2x2 田字格匹配。
    /// 复制自 PowerupSystem.Detect2x2Match()。
    /// </summary>
    public (GameConstants.ElementType? PowerupType, GridPosition Position)? Detect2x2Match(List<MatchGroup> allMatches)
    {
        var horizontalMatches = new List<MatchGroup>();
        foreach (var match in allMatches)
        {
            if (match.Direction == MatchGroup.MatchDirection.Horizontal)
                horizontalMatches.Add(match);
        }

        for (int i = 0; i < horizontalMatches.Count; i++)
        {
            for (int j = i + 1; j < horizontalMatches.Count; j++)
            {
                var h1 = horizontalMatches[i];
                var h2 = horizontalMatches[j];

                if (h1.ElementType != h2.ElementType)
                    continue;

                if (Math.Abs(h1.Positions[0].Row - h2.Positions[0].Row) != 1)
                    continue;

                var h1Cols = new HashSet<int>();
                foreach (var pos in h1.Positions)
                    h1Cols.Add(pos.Col);

                var commonCols = new List<int>();
                foreach (var pos in h2.Positions)
                {
                    if (h1Cols.Contains(pos.Col))
                        commonCols.Add(pos.Col);
                }

                if (commonCols.Count == 2)
                {
                    commonCols.Sort();
                    if (commonCols[1] - commonCols[0] == 1)
                    {
                        int topRow = Math.Min(h1.Positions[0].Row, h2.Positions[0].Row);
                        var spiralPos = new GridPosition(topRow, commonCols[0]);
                        return (GameConstants.ElementType.SpiralBomb, spiralPos);
                    }
                }
            }
        }

        return null;
    }
}
