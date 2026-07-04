using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Match3Tests;

/// <summary>
/// 目标触发系统测试。
/// 验证行李箱被消除位置同行/同列触发的逻辑。
/// </summary>
[TestFixture]
public class TargetTriggerSystemTests
{
    private TestBoard _board = null!;
    private TestTargetTriggerSystem _trigger = null!;

    [SetUp]
    public void SetUp()
    {
        _board = new TestBoard(8, 9);
        _trigger = new TestTargetTriggerSystem(_board);
    }

    [Test]
    public void 同行行李箱被触发()
    {
        // 在第3行放置行李箱
        _board.PlaceElement(3, 5, GameConstants.ElementType.Suitcase);
        // 消除位置也在第3行
        var eliminated = new List<GridPosition> { new GridPosition(3, 0) };

        var triggered = _trigger.FindTriggeredTargets(eliminated);

        Assert.That(triggered.Count, Is.EqualTo(1));
        Assert.That(triggered[0], Is.EqualTo(new GridPosition(3, 5)));
    }

    [Test]
    public void 同列行李箱被触发()
    {
        // 在第4列放置行李箱
        _board.PlaceElement(2, 4, GameConstants.ElementType.Suitcase);
        // 消除位置也在第4列
        var eliminated = new List<GridPosition> { new GridPosition(0, 4) };

        var triggered = _trigger.FindTriggeredTargets(eliminated);

        Assert.That(triggered.Count, Is.EqualTo(1));
        Assert.That(triggered[0], Is.EqualTo(new GridPosition(2, 4)));
    }

    [Test]
    public void 不在同行列的行李箱不被触发()
    {
        // 行李箱在(5, 7)
        _board.PlaceElement(5, 7, GameConstants.ElementType.Suitcase);
        // 消除位置在(0, 0)
        var eliminated = new List<GridPosition> { new GridPosition(0, 0) };

        var triggered = _trigger.FindTriggeredTargets(eliminated);

        Assert.That(triggered.Count, Is.EqualTo(0));
    }

    [Test]
    public void 多个消除位置去重()
    {
        // 行李箱在(3, 5)
        _board.PlaceElement(3, 5, GameConstants.ElementType.Suitcase);
        // 两个消除位置都在第3行，应只触发一次
        var eliminated = new List<GridPosition>
        {
            new GridPosition(3, 0),
            new GridPosition(3, 2)
        };

        var triggered = _trigger.FindTriggeredTargets(eliminated);

        Assert.That(triggered.Count, Is.EqualTo(1));
        Assert.That(triggered[0], Is.EqualTo(new GridPosition(3, 5)));
    }

    [Test]
    public void 多个行李箱同时触发()
    {
        // 同行两个行李箱
        _board.PlaceElement(2, 3, GameConstants.ElementType.Suitcase);
        _board.PlaceElement(2, 7, GameConstants.ElementType.Suitcase);
        // 消除位置在第2行
        var eliminated = new List<GridPosition> { new GridPosition(2, 0) };

        var triggered = _trigger.FindTriggeredTargets(eliminated);

        Assert.That(triggered.Count, Is.EqualTo(2));
        Assert.That(triggered, Does.Contain(new GridPosition(2, 3)));
        Assert.That(triggered, Does.Contain(new GridPosition(2, 7)));
    }

    [Test]
    public void CollectTargets正确移除并计数()
    {
        _board.PlaceElement(3, 5, GameConstants.ElementType.Suitcase);
        _board.PlaceElement(4, 5, GameConstants.ElementType.Suitcase);

        var targets = new List<GridPosition>
        {
            new GridPosition(3, 5),
            new GridPosition(4, 5)
        };

        _trigger.CollectTargets(targets);

        // 行李箱已从棋盘移除
        Assert.That(_board.GetElement(3, 5), Is.Null);
        Assert.That(_board.GetElement(4, 5), Is.Null);
        // 计数为2
        Assert.That(_trigger.GetCollectedCount(), Is.EqualTo(2));
    }

    [Test]
    public void CollectTargets非行李箱不收集()
    {
        _board.PlaceElement(3, 5, GameConstants.ElementType.Pudding);

        var targets = new List<GridPosition> { new GridPosition(3, 5) };
        _trigger.CollectTargets(targets);

        // 布丁不被收集
        Assert.That(_board.GetElement(3, 5), Is.Not.Null);
        Assert.That(_trigger.GetCollectedCount(), Is.EqualTo(0));
    }

    [Test]
    public void ResetCollectedCount重置计数()
    {
        _board.PlaceElement(3, 5, GameConstants.ElementType.Suitcase);
        _trigger.CollectTargets(new List<GridPosition> { new GridPosition(3, 5) });
        Assert.That(_trigger.GetCollectedCount(), Is.EqualTo(1));

        _trigger.ResetCollectedCount();
        Assert.That(_trigger.GetCollectedCount(), Is.EqualTo(0));
    }

    [Test]
    public void 消除位置在行李箱所在行和列的交叉触发()
    {
        // 行李箱在(3, 5)
        _board.PlaceElement(3, 5, GameConstants.ElementType.Suitcase);
        // 消除位置：一个同行，一个同列
        var eliminated = new List<GridPosition>
        {
            new GridPosition(3, 0),  // 同行
            new GridPosition(0, 5)   // 同列
        };

        var triggered = _trigger.FindTriggeredTargets(eliminated);

        // 只触发一次（HashSet去重）
        Assert.That(triggered.Count, Is.EqualTo(1));
    }
}
