using System.Collections.Generic;
using Godot;


/// <summary>
/// 道具系统。处理道具效果范围计算、执行和道具生成检测。
/// 纯逻辑类，不执行动画。
/// </summary>
public class PowerupSystem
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
    /// 获取道具效果影响的位置列表。
    /// </summary>
    public List<GridPosition> GetAffectedPositions(GameConstants.ElementType powerupType, GridPosition pos)
    {
        var positions = new List<GridPosition>();

        switch (powerupType)
        {
            case GameConstants.ElementType.RocketH:
                // 整行所有列
                for (int c = 0; c < _board.Cols; c++)
                {
                    positions.Add(new GridPosition(pos.Row, c));
                }
                break;

            case GameConstants.ElementType.RocketV:
                // 整列所有行
                for (int r = 0; r < _board.Rows; r++)
                {
                    positions.Add(new GridPosition(r, pos.Col));
                }
                break;

            case GameConstants.ElementType.Bomb:
                // 3x3 范围，边界裁剪
                for (int dr = -1; dr <= 1; dr++)
                {
                    for (int dc = -1; dc <= 1; dc++)
                    {
                        int r = pos.Row + dr;
                        int c = pos.Col + dc;
                        if (_board.IsInBounds(r, c))
                        {
                            positions.Add(new GridPosition(r, c));
                        }
                    }
                }
                break;

            case GameConstants.ElementType.SpiralBomb:
            {
                // 十字一格：炸弹自身位置上下左右（先执行）
                int[] dr = { -1, 1, 0, 0 };
                int[] dc = { 0, 0, -1, 1 };
                for (int i = 0; i < 4; i++)
                {
                    int cr = pos.Row + dr[i];
                    int cc = pos.Col + dc[i];
                    if (_board.IsInBounds(cr, cc))
                        positions.Add(new GridPosition(cr, cc));
                }
                // 飞落目标：随机选择一个非空格（在列表最后）
                var candidates = new List<GridPosition>();
                for (int r = 0; r < _board.Rows; r++)
                {
                    for (int c = 0; c < _board.Cols; c++)
                    {
                        if (_board.GetElement(r, c) != null && !(r == pos.Row && c == pos.Col))
                            candidates.Add(new GridPosition(r, c));
                    }
                }
                if (candidates.Count > 0)
                {
                    int targetIdx = (pos.Row * 7 + pos.Col * 13) % candidates.Count;
                    positions.Add(candidates[targetIdx]);
                }
                break;
            }

            default:
                GD.PrintErr($"[PowerupSystem] 未知道具类型: {powerupType}");
                break;
        }

        return positions;
    }

    /// <summary>
    /// 执行道具效果：移除范围内可消除元素。
    /// 范围内其他道具被消除但不触发（螺旋炸弹落点例外）。
    /// 返回被移除的位置列表。
    /// </summary>
    public List<GridPosition> ExecutePowerupEffect(GameConstants.ElementType powerupType, GridPosition pos, int depth = 0)
    {
        if (depth > 10)
        {
            GD.PrintErr("[PowerupSystem] 道具链式触发深度超过 10，终止");
            return new List<GridPosition>();
        }

        var affected = GetAffectedPositions(powerupType, pos);
        var removed = new List<GridPosition>();

        foreach (var targetPos in affected)
        {
            var item = _board.GetElement(targetPos.Row, targetPos.Col);
            if (item == null)
                continue;

            // 可消除元素直接移除
            if (item.IsEliminable)
            {
                _board.RemoveElement(targetPos.Row, targetPos.Col);
                removed.Add(targetPos);
                GD.Print($"[PowerupSystem] 移除元素: ({targetPos.Row},{targetPos.Col}) = {item.ElementType}");
            }
            // 道具被消除 → 自动触发被消除道具的效果（链式触发）
            else if (IsPowerupType(item.ElementType) && targetPos != pos)
            {
                _board.RemoveElement(targetPos.Row, targetPos.Col);
                removed.Add(targetPos);
                GD.Print($"[PowerupSystem] 道具效果触发连锁道具: ({targetPos.Row},{targetPos.Col}) = {item.ElementType}");
                var chainRemoved = ExecutePowerupEffect(item.ElementType, targetPos, depth + 1);
                removed.AddRange(chainRemoved);
            }
        }

        // 移除道具本身
        _board.RemoveElement(pos.Row, pos.Col);
        removed.Add(pos);
        GD.Print($"[PowerupSystem] 道具效果执行完毕: {powerupType} 位置({pos.Row},{pos.Col}), 移除 {removed.Count} 个元素");

        return removed;
    }

    /// <summary>
    /// 检测道具生成。根据匹配组的形状判断是否生成道具。
    /// 优先级：T/L型 > 4连 > 2x2
    /// </summary>
    public (GameConstants.ElementType? PowerupType, GridPosition Position)? DetectPowerupGeneration(MatchGroup matchGroup)
    {
        if (matchGroup == null || matchGroup.Positions.Count < 3)
            return null;

        // Square（2x2）不应生成火箭，由 Detect2x2Match 处理为 SpiralBomb
        if (matchGroup.Direction == MatchGroup.MatchDirection.Square)
            return null;

        int count = matchGroup.Positions.Count;

        // 4连及以上直线：生成火箭道具（横向变 RocketH，纵向变 RocketV）
        if (count >= 4)
        {
            var powerupType = matchGroup.Direction == MatchGroup.MatchDirection.Horizontal
                ? GameConstants.ElementType.RocketH
                : GameConstants.ElementType.RocketV;

            var centerPos = count == 4 ? matchGroup.Positions[1] : matchGroup.Positions[count / 2];

            GD.Print($"[PowerupSystem] {count}连生成道具: {powerupType} 位置({centerPos.Row},{centerPos.Col})");
            return (powerupType, centerPos);
        }

        return null;
    }

    /// <summary>
    /// 检测 T/L 型匹配（横纵交叉形成 T 或 L 形）。
    /// 需要传入所有匹配组，检测横纵交叉点。
    /// </summary>
    public (GameConstants.ElementType? PowerupType, GridPosition Position)? DetectTLMatch(List<MatchGroup> allMatches)
    {
        // 收集所有横向和纵向匹配组
        var horizontalMatches = new List<MatchGroup>();
        var verticalMatches = new List<MatchGroup>();

        foreach (var match in allMatches)
        {
            if (match.Direction == MatchGroup.MatchDirection.Horizontal)
                horizontalMatches.Add(match);
            else
                verticalMatches.Add(match);
        }

        // 检测横纵交叉点
        foreach (var hMatch in horizontalMatches)
        {
            foreach (var vMatch in verticalMatches)
            {
                // 类型必须相同
                if (hMatch.ElementType != vMatch.ElementType)
                    continue;

                // 查找交叉点
                var hSet = new HashSet<GridPosition>(hMatch.Positions);
                foreach (var vPos in vMatch.Positions)
                {
                    if (hSet.Contains(vPos))
                    {
                        // 找到交叉点，形成 T 或 L 型
                        var crossPos = vPos;
                        GD.Print($"[PowerupSystem] T/L型匹配检测到，交叉点: ({crossPos.Row},{crossPos.Col})");
                        return (GameConstants.ElementType.Bomb, crossPos);
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 检测 2x2 田字格匹配。
    /// 需要传入所有横向匹配组，检测两个相邻横向匹配是否形成 2x2。
    /// </summary>
    public (GameConstants.ElementType? PowerupType, GridPosition Position)? Detect2x2Match(List<MatchGroup> allMatches)
    {
        // 优先检查 MatchDirection.Square 类型（由 MatchDetector 直接识别的 2x2）
        foreach (var match in allMatches)
        {
            if (match.Direction == MatchGroup.MatchDirection.Square && match.Positions.Count >= 4)
            {
                var spiralPos = match.Positions[0]; // 左上角
                GD.Print($"[PowerupSystem] Square 2x2方块道具生成: SpiralBomb 位置({spiralPos.Row},{spiralPos.Col})");
                return (GameConstants.ElementType.SpiralBomb, spiralPos);
            }
        }

        var horizontalMatches = new List<MatchGroup>();

        foreach (var match in allMatches)
        {
            if (match.Direction == MatchGroup.MatchDirection.Horizontal)
                horizontalMatches.Add(match);
        }

        // 检测两个相邻横向匹配是否形成 2x2
        for (int i = 0; i < horizontalMatches.Count; i++)
        {
            for (int j = i + 1; j < horizontalMatches.Count; j++)
            {
                var h1 = horizontalMatches[i];
                var h2 = horizontalMatches[j];

                // 类型必须相同
                if (h1.ElementType != h2.ElementType)
                    continue;

                // 必须是相邻行
                if (System.Math.Abs(h1.Positions[0].Row - h2.Positions[0].Row) != 1)
                    continue;

                // 检查是否有 2 列重叠
                var h1Cols = new HashSet<int>();
                foreach (var pos in h1.Positions)
                    h1Cols.Add(pos.Col);

                var commonCols = new List<int>();
                foreach (var pos in h2.Positions)
                {
                    if (h1Cols.Contains(pos.Col))
                        commonCols.Add(pos.Col);
                }

                // 恰好 2 列重叠且连续，形成 2x2
                if (commonCols.Count == 2)
                {
                    commonCols.Sort();
                    if (commonCols[1] - commonCols[0] == 1)
                    {
                        // 位置为 2x2 左上角
                        int topRow = System.Math.Min(h1.Positions[0].Row, h2.Positions[0].Row);
                        var spiralPos = new GridPosition(topRow, commonCols[0]);

                        GD.Print($"[PowerupSystem] 2x2田字格检测到，位置: ({spiralPos.Row},{spiralPos.Col})");
                        return (GameConstants.ElementType.SpiralBomb, spiralPos);
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 判断是否为道具类型。
    /// </summary>
    private bool IsPowerupType(GameConstants.ElementType type)
    {
        return type is GameConstants.ElementType.RocketH
            or GameConstants.ElementType.RocketV
            or GameConstants.ElementType.Bomb
            or GameConstants.ElementType.SpiralBomb;
    }
}
