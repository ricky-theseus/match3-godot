using NUnit.Framework;

namespace Match3Tests;

/// <summary>
/// 棋盘管理器核心逻辑测试。
/// 使用 TestBoard 验证网格数据操作的正确性。
/// </summary>
[TestFixture]
public class BoardManagerTests
{
    private TestBoard _board = null!;

    [SetUp]
    public void SetUp()
    {
        _board = new TestBoard(8, 9); // 8行9列
    }

    [Test]
    public void 初始化后行列数正确()
    {
        Assert.That(_board.Rows, Is.EqualTo(8));
        Assert.That(_board.Cols, Is.EqualTo(9));
    }

    [Test]
    public void 设置和获取元素()
    {
        var item = _board.PlaceElement(3, 4, GameConstants.ElementType.Pudding);
        var retrieved = _board.GetElement(3, 4);
        Assert.That(retrieved, Is.Not.Null);
        Assert.That(retrieved!.ElementType, Is.EqualTo(GameConstants.ElementType.Pudding));
        Assert.That(retrieved.Row, Is.EqualTo(3));
        Assert.That(retrieved.Col, Is.EqualTo(4));
    }

    [Test]
    public void 空位返回null()
    {
        var element = _board.GetElement(0, 0);
        Assert.That(element, Is.Null);
    }

    [Test]
    public void 越界位置返回null()
    {
        Assert.That(_board.GetElement(-1, 0), Is.Null);
        Assert.That(_board.GetElement(0, -1), Is.Null);
        Assert.That(_board.GetElement(8, 0), Is.Null);  // 行超出
        Assert.That(_board.GetElement(0, 9), Is.Null);  // 列超出
    }

    [Test]
    public void IsInBounds边界检查()
    {
        // 有效范围
        Assert.That(_board.IsInBounds(0, 0), Is.True);
        Assert.That(_board.IsInBounds(7, 8), Is.True);
        Assert.That(_board.IsInBounds(4, 4), Is.True);

        // 无效范围
        Assert.That(_board.IsInBounds(-1, 0), Is.False);
        Assert.That(_board.IsInBounds(0, -1), Is.False);
        Assert.That(_board.IsInBounds(8, 0), Is.False);
        Assert.That(_board.IsInBounds(0, 9), Is.False);
    }

    [Test]
    public void RemoveElement正确移除()
    {
        _board.PlaceElement(2, 3, GameConstants.ElementType.Pillow);
        Assert.That(_board.GetElement(2, 3), Is.Not.Null);

        _board.RemoveElement(2, 3);
        Assert.That(_board.GetElement(2, 3), Is.Null);
    }

    [Test]
    public void RemoveElement越界不崩溃()
    {
        Assert.DoesNotThrow(() => _board.RemoveElement(-1, 0));
        Assert.DoesNotThrow(() => _board.RemoveElement(8, 0));
    }

    [Test]
    public void IsEmpty正确判断()
    {
        Assert.That(_board.IsEmpty(0, 0), Is.True);
        _board.PlaceElement(0, 0, GameConstants.ElementType.Leaf);
        Assert.That(_board.IsEmpty(0, 0), Is.False);
    }

    [Test]
    public void SetElement更新元素坐标()
    {
        var item = new TestItem(GameConstants.ElementType.Lamp, 0, 0);
        _board.SetElement(5, 3, item);
        Assert.That(item.Row, Is.EqualTo(5));
        Assert.That(item.Col, Is.EqualTo(3));
    }

    [Test]
    public void 不同位置可放置不同类型()
    {
        _board.PlaceElement(0, 0, GameConstants.ElementType.Pudding);
        _board.PlaceElement(0, 1, GameConstants.ElementType.Pillow);
        _board.PlaceElement(0, 2, GameConstants.ElementType.Suitcase);

        Assert.That(_board.GetElement(0, 0)!.ElementType, Is.EqualTo(GameConstants.ElementType.Pudding));
        Assert.That(_board.GetElement(0, 1)!.ElementType, Is.EqualTo(GameConstants.ElementType.Pillow));
        Assert.That(_board.GetElement(0, 2)!.ElementType, Is.EqualTo(GameConstants.ElementType.Suitcase));
    }
}
