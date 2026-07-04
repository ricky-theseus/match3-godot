using System;
using System.Collections.Generic;

namespace Match3Tests;

/// <summary>
/// 测试用元素数据。模拟 ItemBase 的属性，但不依赖 Godot Node2D。
/// </summary>
public class TestItem
{
    public GameConstants.ElementType ElementType { get; set; }
    public int Row { get; set; }
    public int Col { get; set; }
    public bool IsMovable { get; set; }
    public bool IsEliminable { get; set; }

    public TestItem(GameConstants.ElementType type, int row, int col)
    {
        ElementType = type;
        Row = row;
        Col = col;

        // 根据类型设置行为属性（复制 ItemBase.Init 的逻辑）
        switch (type)
        {
            case GameConstants.ElementType.Suitcase:
                IsMovable = false;
                IsEliminable = false;
                break;
            case GameConstants.ElementType.Bomb:
            case GameConstants.ElementType.RocketH:
            case GameConstants.ElementType.RocketV:
            case GameConstants.ElementType.SpiralBomb:
                IsMovable = true;
                IsEliminable = false;
                break;
            default:
                IsMovable = true;
                IsEliminable = true;
                break;
        }
    }
}

/// <summary>
/// 测试用棋盘。复制 BoardManager 的核心网格逻辑，但不依赖 Godot Node。
/// 用于在无 Godot 运行时的环境下测试匹配检测、触发等纯逻辑算法。
/// </summary>
public class TestBoard
{
    private TestItem?[,] _grid;
    private readonly int _rows;
    private readonly int _cols;

    public int Rows => _rows;
    public int Cols => _cols;

    public TestBoard(int rows, int cols)
    {
        _rows = rows;
        _cols = cols;
        _grid = new TestItem?[rows, cols];
    }

    /// <summary>获取指定位置的元素。</summary>
    public TestItem? GetElement(int row, int col)
    {
        if (!IsInBounds(row, col)) return null;
        return _grid[row, col];
    }

    /// <summary>设置指定位置的元素。</summary>
    public void SetElement(int row, int col, TestItem? item)
    {
        if (!IsInBounds(row, col)) return;
        _grid[row, col] = item;
        if (item != null)
        {
            item.Row = row;
            item.Col = col;
        }
    }

    /// <summary>移除指定位置的元素。</summary>
    public void RemoveElement(int row, int col)
    {
        if (!IsInBounds(row, col)) return;
        _grid[row, col] = null;
    }

    /// <summary>检查坐标是否在棋盘范围内。</summary>
    public bool IsInBounds(int row, int col)
    {
        return row >= 0 && row < _rows && col >= 0 && col < _cols;
    }

    /// <summary>检查某位置是否为空。</summary>
    public bool IsEmpty(int row, int col)
    {
        if (!IsInBounds(row, col)) return false;
        return _grid[row, col] == null;
    }

    /// <summary>在指定位置放置一个测试元素。</summary>
    public TestItem PlaceElement(int row, int col, GameConstants.ElementType type)
    {
        var item = new TestItem(type, row, col);
        SetElement(row, col, item);
        return item;
    }

    /// <summary>打印棋盘状态（调试用）。</summary>
    public void PrintBoard()
    {
        for (int r = 0; r < _rows; r++)
        {
            var line = new List<string>();
            for (int c = 0; c < _cols; c++)
            {
                var item = _grid[r, c];
                line.Add(item == null ? "." : item.ElementType.ToString()[..1]);
            }
            Console.WriteLine(string.Join(" ", line));
        }
    }
}
