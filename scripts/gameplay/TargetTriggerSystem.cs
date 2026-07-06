using System.Collections.Generic;
using Godot;


/// <summary>
/// 目标触发系统。检测消除位置上下左右四邻格的行李箱并收集。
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
    /// 检查消除位置上下左右四邻格，找出被触发的行李箱（GDD 触发机制 A）。
    /// 使用 HashSet 去重，同一行李箱被多个消除位置触发只计一次。
    /// </summary>
    public List<GridPosition> FindTriggeredTargets(List<GridPosition> eliminatedPositions)
    {
        var triggeredTargets = new HashSet<GridPosition>();
        int[] dr = { -1, 1, 0, 0 };
        int[] dc = { 0, 0, -1, 1 };

        foreach (var pos in eliminatedPositions)
        {
            for (int i = 0; i < 4; i++)
            {
                int nr = pos.Row + dr[i];
                int nc = pos.Col + dc[i];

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
    /// 收集目标：从棋盘移除行李箱（DetachElement — 保留节点用于动画），计数+1。
    /// 返回被移除的元素引用列表，调用方负责播放动画后清理节点。
    /// </summary>
    public List<ItemBase> CollectTargets(List<GridPosition> targets)
    {
        var items = new List<ItemBase>();
        foreach (var pos in targets)
        {
            if (_board.IsInBounds(pos.Row, pos.Col))
            {
                var item = _board.GetElement(pos.Row, pos.Col);
                if (item != null && item.ElementType == GameConstants.ElementType.Suitcase)
                {
                    _board.DetachElement(pos.Row, pos.Col);
                    items.Add(item);
                    _collectedCount++;
                    GD.Print($"[TargetTriggerSystem] 收集行李箱: ({pos.Row}, {pos.Col}), 已收集: {_collectedCount}");
                }
            }
        }
        return items;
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
