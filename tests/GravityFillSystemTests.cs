using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Match3Tests;

/// <summary>
/// 重力填充系统测试。
/// 验证元素下落、行李箱下落、多列独立下落等逻辑。
/// </summary>
[TestFixture]
public class GravityFillSystemTests
{
    private TestBoard _board = null!;
    private TestGravityFillSystem _gravity = null!;

    [SetUp]
    public void SetUp()
    {
        _board = new TestBoard(8, 9);
        _gravity = new TestGravityFillSystem(_board);
    }

    [Test]
    public void 空位上方元素下落()
    {
        // 第0行空，第1行有元素 → 元素下落到第1行（底部）
        // 使用小棋盘方便测试
        var smallBoard = new TestBoard(3, 1);
        var smallGravity = new TestGravityFillSystem(smallBoard);

        // 只在顶部放一个元素
        smallBoard.PlaceElement(0, 0, GameConstants.ElementType.Pudding);

        var moves = smallGravity.ApplyGravity();

        // 元素应从(0,0)下落到(2,0)
        Assert.That(moves.Count, Is.EqualTo(1));
        Assert.That(moves[0].From, Is.EqualTo(new GridPosition(0, 0)));
        Assert.That(moves[0].To, Is.EqualTo(new GridPosition(2, 0)));
        // 原位置为空
        Assert.That(smallBoard.GetElement(0, 0), Is.Null);
        // 目标位置有元素
        Assert.That(smallBoard.GetElement(2, 0), Is.Not.Null);
        Assert.That(smallBoard.GetElement(2, 0)!.ElementType, Is.EqualTo(GameConstants.ElementType.Pudding));
    }

    [Test]
    public void 行李箱也受重力下落()
    {
        var smallBoard = new TestBoard(3, 1);
        var smallGravity = new TestGravityFillSystem(smallBoard);

        // 行李箱在顶部
        smallBoard.PlaceElement(0, 0, GameConstants.ElementType.Suitcase);

        var moves = smallGravity.ApplyGravity();

        Assert.That(moves.Count, Is.EqualTo(1));
        Assert.That(moves[0].Item.ElementType, Is.EqualTo(GameConstants.ElementType.Suitcase));
        Assert.That(moves[0].To, Is.EqualTo(new GridPosition(2, 0)));
    }

    [Test]
    public void 多列独立下落()
    {
        var smallBoard = new TestBoard(3, 2);
        var smallGravity = new TestGravityFillSystem(smallBoard);

        // 第0列：元素在顶部
        smallBoard.PlaceElement(0, 0, GameConstants.ElementType.Pudding);
        // 第1列：元素在中间
        smallBoard.PlaceElement(1, 1, GameConstants.ElementType.Pillow);

        var moves = smallGravity.ApplyGravity();

        // 第0列元素从(0,0)→(2,0)
        // 第1列元素从(1,1)→(2,1)
        Assert.That(moves.Count, Is.EqualTo(2));

        var col0Move = moves.First(m => m.To.Col == 0);
        var col1Move = moves.First(m => m.To.Col == 1);
        Assert.That(col0Move.From, Is.EqualTo(new GridPosition(0, 0)));
        Assert.That(col0Move.To, Is.EqualTo(new GridPosition(2, 0)));
        Assert.That(col1Move.From, Is.EqualTo(new GridPosition(1, 1)));
        Assert.That(col1Move.To, Is.EqualTo(new GridPosition(2, 1)));
    }

    [Test]
    public void 无空位时无移动()
    {
        var smallBoard = new TestBoard(3, 1);
        var smallGravity = new TestGravityFillSystem(smallBoard);

        // 填满一列
        smallBoard.PlaceElement(0, 0, GameConstants.ElementType.Pudding);
        smallBoard.PlaceElement(1, 0, GameConstants.ElementType.Pillow);
        smallBoard.PlaceElement(2, 0, GameConstants.ElementType.Leaf);

        var moves = smallGravity.ApplyGravity();

        Assert.That(moves.Count, Is.EqualTo(0));
    }

    [Test]
    public void 全空列无移动()
    {
        var moves = _gravity.ApplyGravity();
        Assert.That(moves.Count, Is.EqualTo(0));
    }

    [Test]
    public void 多个元素连续下落保持顺序()
    {
        var smallBoard = new TestBoard(4, 1);
        var smallGravity = new TestGravityFillSystem(smallBoard);

        // 底部2格空，上面2格有元素
        smallBoard.PlaceElement(0, 0, GameConstants.ElementType.Pudding);
        smallBoard.PlaceElement(1, 0, GameConstants.ElementType.Pillow);

        var moves = smallGravity.ApplyGravity();

        // Pudding从(0,0)→(2,0)，Pillow从(1,0)→(3,0)
        Assert.That(moves.Count, Is.EqualTo(2));
        // 验证最终位置
        Assert.That(smallBoard.GetElement(2, 0)!.ElementType, Is.EqualTo(GameConstants.ElementType.Pudding));
        Assert.That(smallBoard.GetElement(3, 0)!.ElementType, Is.EqualTo(GameConstants.ElementType.Pillow));
    }

    [Test]
    public void 中间有空隙的下落()
    {
        var smallBoard = new TestBoard(4, 1);
        var smallGravity = new TestGravityFillSystem(smallBoard);

        // 底部空，中间有元素，顶部有元素
        smallBoard.PlaceElement(1, 0, GameConstants.ElementType.Lamp);
        smallBoard.PlaceElement(3, 0, GameConstants.ElementType.Leaf);

        var moves = smallGravity.ApplyGravity();

        // Lamp从(1,0)→(2,0)，Leaf已在底部(3,0)不动
        Assert.That(moves.Count, Is.EqualTo(1));
        Assert.That(moves[0].From, Is.EqualTo(new GridPosition(1, 0)));
        Assert.That(moves[0].To, Is.EqualTo(new GridPosition(2, 0)));
    }

    [Test]
    public void ApplyGravityAndFill填充新元素()
    {
        var smallBoard = new TestBoard(3, 1);
        var smallGravity = new TestGravityFillSystem(smallBoard);

        // 顶部放一个元素，下面空
        smallBoard.PlaceElement(0, 0, GameConstants.ElementType.Pudding);

        var (moves, newItems) = smallGravity.ApplyGravityAndFill(GameConstants.ElementType.Leaf);

        // 1个下落移动
        Assert.That(moves.Count, Is.EqualTo(1));
        // 2个新填充元素（位置0和1）
        Assert.That(newItems.Count, Is.EqualTo(2));
        // 全部填满
        Assert.That(smallBoard.GetElement(0, 0), Is.Not.Null);
        Assert.That(smallBoard.GetElement(1, 0), Is.Not.Null);
        Assert.That(smallBoard.GetElement(2, 0), Is.Not.Null);
    }
}
