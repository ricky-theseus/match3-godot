using System.Collections.Generic;
using Godot;


/// <summary>
/// 棋盘管理器。维护 8x9 二维网格数据，是整个游戏的核心数据层。
/// 纯数据操作，不涉及视觉表现。
/// </summary>
public partial class BoardManager : Node
{
	private ItemBase[,] _grid;
	private int _rows;
	private int _cols;
	private ElementFactory _factory;
	private Node _elementContainer;

	/// <summary>
	/// 初始化棋盘。根据关卡配置创建元素并放置到网格中。
	/// </summary>
	public void Init(LevelData levelData, ElementFactory factory)
	{
		_rows = levelData.Rows;
		_cols = levelData.Cols;
		_factory = factory;

		// 获取元素容器节点（用于挂载创建的元素）
		_elementContainer = GetNodeOrNull("ElementContainer");
		if (_elementContainer == null)
		{
			_elementContainer = new Node2D { Name = "ElementContainer" };
			AddChild(_elementContainer);
		}
		else
		{
			// 清空已有元素
			foreach (var child in _elementContainer.GetChildren())
			{
				child.QueueFree();
			}
		}

		// 创建空网格
		_grid = new ItemBase[_rows, _cols];

		// 构建目标位置集合用于快速查询
		var targetSet = new HashSet<GridPosition>();
		foreach (var pos in levelData.TargetPositions)
		{
			targetSet.Add(pos);
		}

		// 行 0 到 (rows - targetRows - 1): 随机普通元素
		// 行 (rows - targetRows) 到 (rows - 1): 行李箱目标
		for (int row = 0; row < _rows; row++)
		{
			for (int col = 0; col < _cols; col++)
			{
				if (targetSet.Contains(new GridPosition(row, col)))
				{
					// 目标位置：放置行李箱
					var item = _factory.CreateItem(
						GameConstants.ElementType.Suitcase, row, col, _elementContainer);
					_grid[row, col] = item;
				}
				else
				{
					// 普通位置：随机放置普通元素（避免初始匹配）
					var type = GetRandomNormalTypeAvoidingMatch(row, col);
					var item = _factory.CreateItem(type, row, col, _elementContainer);
					_grid[row, col] = item;
				}
			}
		}

		GD.Print($"[BoardManager] 棋盘初始化完成 ({_rows}x{_cols}, 元素数: {_rows * _cols})");
	}

	/// <summary>获取指定位置的元素，null 表示空位。</summary>
	public ItemBase GetElement(int row, int col)
	{
		if (!IsInBounds(row, col)) return null;
		return _grid[row, col];
	}

	/// <summary>设置指定位置的元素引用。</summary>
	public void SetElement(int row, int col, ItemBase item)
	{
		if (!IsInBounds(row, col)) return;
		_grid[row, col] = item;
		if (item != null)
		{
			item.Row = row;
			item.Col = col;
		}
	}

	/// <summary>交换两个位置的元素引用（仅数据操作，不涉及动画）。</summary>
	public bool SwapElements(GridPosition a, GridPosition b)
	{
		if (!IsInBounds(a.Row, a.Col) || !IsInBounds(b.Row, b.Col))
			return false;

		var temp = _grid[a.Row, a.Col];
		_grid[a.Row, a.Col] = _grid[b.Row, b.Col];
		_grid[b.Row, b.Col] = temp;

		// 更新元素的网格坐标
		if (_grid[a.Row, a.Col] != null)
		{
			_grid[a.Row, a.Col].Row = a.Row;
			_grid[a.Row, a.Col].Col = a.Col;
		}
		if (_grid[b.Row, b.Col] != null)
		{
			_grid[b.Row, b.Col].Row = b.Row;
			_grid[b.Row, b.Col].Col = b.Col;
		}

		return true;
	}

	/// <summary>移除指定位置的元素，该位置变为 null。</summary>
	public void RemoveElement(int row, int col)
	{
		if (!IsInBounds(row, col)) return;

		var item = _grid[row, col];
		if (item != null)
		{
			_factory.ReturnItemToPool(item);
			_grid[row, col] = null;
		}
	}

	/// <summary>
	/// 从棋盘移除元素但不销毁节点（保留节点引用用于后续动画）。
	/// 返回被移除的 ItemBase 引用，调用方负责最终清理（ReturnItemToPool）。
	/// </summary>
	public ItemBase DetachElement(int row, int col)
	{
		if (!IsInBounds(row, col)) return null;

		var item = _grid[row, col];
		if (item != null)
		{
			_grid[row, col] = null;
		}
		return item;
	}

	/// <summary>遍历所有非空元素。</summary>
	public void ForEach(System.Action<ItemBase, int, int> callback)
	{
		for (int row = 0; row < _rows; row++)
		{
			for (int col = 0; col < _cols; col++)
			{
				if (_grid[row, col] != null)
				{
					callback(_grid[row, col], row, col);
				}
			}
		}
	}

	/// <summary>检查某位置是否为空。</summary>
	public bool IsEmpty(int row, int col)
	{
		if (!IsInBounds(row, col)) return false;
		return _grid[row, col] == null;
	}

	/// <summary>检查坐标是否在棋盘范围内。</summary>
	public bool IsInBounds(int row, int col)
	{
		return row >= 0 && row < _rows && col >= 0 && col < _cols;
	}

	/// <summary>检查胜利条件：已收集全部目标。</summary>
	public bool CheckWinCondition(int collectedCount, int targetCount)
	{
		return collectedCount >= targetCount;
	}

	/// <summary>获取行数。</summary>
	public int Rows => _rows;

	/// <summary>获取列数。</summary>
	public int Cols => _cols;

	/// <summary>获取元素容器节点。</summary>
	public Node ElementContainer => _elementContainer;

	/// <summary>
	/// 获取随机普通元素类型，避免在指定位置产生三消匹配。
	/// 检查左侧和上下方连续相同类型，排除会导致立即匹配的类型。
	/// 适用于初始化（从上到下填充）和重力填充（从下到上填充）两种场景。
	/// </summary>
	public GameConstants.ElementType GetRandomNormalTypeAvoidingMatch(int row, int col)
	{
		var excludedTypes = new HashSet<GameConstants.ElementType>();

		// 检查左侧：如果左边2个都是同类型，排除该类型
		if (col >= 2)
		{
			var left1 = GetElement(row, col - 1);
			var left2 = GetElement(row, col - 2);
			if (left1 != null && left2 != null && left1.ElementType == left2.ElementType)
			{
				excludedTypes.Add(left1.ElementType);
			}
		}

		// 检查上方：如果上面2个都是同类型，排除该类型
		if (row >= 2)
		{
			var up1 = GetElement(row - 1, col);
			var up2 = GetElement(row - 2, col);
			if (up1 != null && up2 != null && up1.ElementType == up2.ElementType)
			{
				excludedTypes.Add(up1.ElementType);
			}
		}

		// 检查下方：如果下面2个都是同类型，排除该类型（重力填充时下方已有元素）
		if (row + 2 < _rows)
		{
			var down1 = GetElement(row + 1, col);
			var down2 = GetElement(row + 2, col);
			if (down1 != null && down2 != null && down1.ElementType == down2.ElementType)
			{
				excludedTypes.Add(down1.ElementType);
			}
		}

		// 从非排除类型中随机选取
		var availableTypes = new List<GameConstants.ElementType>();
		foreach (var t in GameConstants.NormalElementTypes)
		{
			if (!excludedTypes.Contains(t))
				availableTypes.Add(t);
		}

		if (availableTypes.Count == 0)
			return GameConstants.GetRandomNormalType(); // fallback

		return availableTypes[GameConstants.SharedRng.Next(availableTypes.Count)];
	}
}
