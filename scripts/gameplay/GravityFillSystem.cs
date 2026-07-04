using System.Collections.Generic;
using Godot;


/// <summary>
/// 重力填充系统。处理元素下落和顶部新元素填充。
/// 纯逻辑类，不执行动画。
/// </summary>
public class GravityFillSystem
{
    private BoardManager _board;
    private ElementFactory _factory;

    /// <summary>
    /// 初始化，注入棋盘管理器和元素工厂。
    /// </summary>
    public void Init(BoardManager board, ElementFactory factory)
    {
        _board = board;
        _factory = factory;
    }

    /// <summary>
    /// 应用重力和填充。
    /// 返回位移列表和新元素列表，供调用方执行动画。
    /// </summary>
    public (List<MoveData> Moves, List<NewItemData> NewItems) ApplyGravityAndFill()
    {
        var moves = new List<MoveData>();
        var newItems = new List<NewItemData>();

        for (int col = 0; col < _board.Cols; col++)
        {
            int writeRow = _board.Rows - 1; // 从底部开始写

            // 从底部向上扫描，所有元素（含行李箱）都参与重力下落
            for (int readRow = _board.Rows - 1; readRow >= 0; readRow--)
            {
                var item = _board.GetElement(readRow, col);

                if (item != null)
                {
                    if (readRow != writeRow)
                    {
                        // 将元素从 readRow 移到 writeRow
                        _board.SetElement(readRow, col, null);
                        _board.SetElement(writeRow, col, item);

                        // 记录位移
                        var from = new GridPosition(readRow, col);
                        var to = new GridPosition(writeRow, col);
                        moves.Add(new MoveData(from, to, item));

                        GD.Print($"[GravityFillSystem] 元素下落: ({readRow},{col}) -> ({writeRow},{col})");
                    }
                    writeRow--;
                }
            }

            // writeRow 以上的都是空位，需要填充
            for (int fillRow = writeRow; fillRow >= 0; fillRow--)
            {
                var type = _board.GetRandomNormalTypeAvoidingMatch(fillRow, col);
                var item = _factory.CreateItem(type, fillRow, col, _board.ElementContainer);
                _board.SetElement(fillRow, col, item);

                var pos = new GridPosition(fillRow, col);
                newItems.Add(new NewItemData(pos, item));

                GD.Print($"[GravityFillSystem] 填充新元素: ({fillRow},{col}) = {type}");
            }
        }

        GD.Print($"[GravityFillSystem] 重力填充完成: {moves.Count} 个位移, {newItems.Count} 个新元素");
        return (moves, newItems);
    }
}
