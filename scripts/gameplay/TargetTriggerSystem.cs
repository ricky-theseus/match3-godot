using System.Collections.Generic;
using Godot;


/// <summary>
/// 目标触发系统。检测消除位置同行/同列的行李箱并收集。
/// 纯逻辑类，不执行重力或填充。
/// </summary>
public class TargetTriggerSystem
{
    private BoardManager _board;
    private int _collectedCount;

    /// <summary>
    /// 初始化，注入棋盘管理器。
    /// </summary>
    public void Init(BoardManager board)
    {
        _board = board;
        _collectedCount = 0;
    }

    /// <summary>
    /// 检查消除位置的上下左右四邻格，找出被触发的行李箱。
    /// 使用 HashSet 去重，同一行李箱被多个消除位置触发只计一次。
    /// </summary>
    public List<GridPosition> FindTriggeredTargets(List<GridPosition> eliminatedPositions)
    {
        var triggeredTargets = new HashSet<GridPosition>();

        var directions = new (int dr, int dc)[] { (-1, 0), (1, 0), (0, -1), (0, 1) };

        foreach (var pos in eliminatedPositions)
        {
            foreach (var (dr, dc) in directions)
            {
                int nr = pos.Row + dr;
                int nc = pos.Col + dc;
                if (!_board.IsInBounds(nr, nc))
                    continue;

                var item = _board.GetElement(nr, nc);
                if (item != null && item.ElementType == GameConstants.ElementType.Suitcase)
                {
                    triggeredTargets.Add(new GridPosition(nr, nc));
                }
            }
        }

        GD.Print($"[TargetTriggerSystem] 共触发 {triggeredTargets.Count} 个行李箱");
        return new List<GridPosition>(triggeredTargets);
    }

    /// <summary>
    /// 收集目标：从棋盘移除行李箱，计数+1。
    /// 不执行重力或填充，由调用方处理。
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
                    GD.Print($"[TargetTriggerSystem] 收集行李箱: ({pos.Row}, {pos.Col}), 已收集: {_collectedCount}");
                }
            }
        }
    }

    /// <summary>
    /// 获取已收集数量。
    /// </summary>
    public int GetCollectedCount()
    {
        return _collectedCount;
    }

    /// <summary>
    /// 重置收集计数。
    /// </summary>
    public void ResetCollectedCount()
    {
        _collectedCount = 0;
    }
}
