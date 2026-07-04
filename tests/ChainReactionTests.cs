using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Match3Tests;

/// <summary>
/// 连锁反应集成测试。
/// 验证行李箱消除不连锁触发其他行李箱的规则。
/// </summary>
[TestFixture]
public class ChainReactionTests
{
    [Test]
    public void 普通元素消除触发行李箱后行李箱消除位置不触发其他行李箱()
    {
        // 场景：
        // 第3行：[P][P][P][S][X][X][X][X][X]  (P=布丁, S=行李箱, X=其他)
        // 第4行：[X][X][X][S][X][X][X][X][X]  (S=行李箱)
        // 第5行：[X][X][X][X][X][X][X][X][S]  (S=行李箱)
        //
        // 消除第3行的3个布丁 → 触发(3,3)的行李箱
        // 行李箱(3,3)被收集后，不应连锁触发(4,3)和(5,8)的行李箱

        var board = new TestBoard(8, 9);

        // 放置第3行：3个布丁 + 行李箱
        board.PlaceElement(3, 0, GameConstants.ElementType.Pudding);
        board.PlaceElement(3, 1, GameConstants.ElementType.Pudding);
        board.PlaceElement(3, 2, GameConstants.ElementType.Pudding);
        board.PlaceElement(3, 3, GameConstants.ElementType.Suitcase);

        // 放置其他行李箱
        board.PlaceElement(4, 3, GameConstants.ElementType.Suitcase);
        board.PlaceElement(5, 8, GameConstants.ElementType.Suitcase);

        // 步骤1：检测匹配
        var detector = new TestMatchDetector(board);
        var matches = detector.DetectAllMatches();

        // 应有1个横向匹配（3个布丁）
        var hMatches = matches.Where(m => m.Direction == MatchGroup.MatchDirection.Horizontal).ToList();
        Assert.That(hMatches.Count, Is.EqualTo(1));
        Assert.That(hMatches[0].Positions.Count, Is.EqualTo(3));

        // 步骤2：获取消除位置
        var eliminatedPositions = hMatches[0].Positions;

        // 步骤3：查找被触发的行李箱
        var trigger = new TestTargetTriggerSystem(board);
        var triggeredTargets = trigger.FindTriggeredTargets(eliminatedPositions);

        // 消除位置在第3行，列0,1,2
        // 第3行有行李箱(3,3) → 被触发
        // 列0,1,2无行李箱
        Assert.That(triggeredTargets.Count, Is.EqualTo(1));
        Assert.That(triggeredTargets[0], Is.EqualTo(new GridPosition(3, 3)));

        // 步骤4：收集行李箱
        trigger.CollectTargets(triggeredTargets);
        Assert.That(board.GetElement(3, 3), Is.Null);
        Assert.That(trigger.GetCollectedCount(), Is.EqualTo(1));

        // 步骤5：验证其他行李箱未被触发
        // (4,3)的行李箱仍在
        Assert.That(board.GetElement(4, 3), Is.Not.Null);
        Assert.That(board.GetElement(4, 3)!.ElementType, Is.EqualTo(GameConstants.ElementType.Suitcase));
        // (5,8)的行李箱仍在
        Assert.That(board.GetElement(5, 8), Is.Not.Null);
        Assert.That(board.GetElement(5, 8)!.ElementType, Is.EqualTo(GameConstants.ElementType.Suitcase));
    }

    [Test]
    public void 消除位置同行列有多个行李箱全部触发()
    {
        var board = new TestBoard(8, 9);

        // 第2行放3个布丁
        board.PlaceElement(2, 0, GameConstants.ElementType.Pudding);
        board.PlaceElement(2, 1, GameConstants.ElementType.Pudding);
        board.PlaceElement(2, 2, GameConstants.ElementType.Pudding);
        // 第2行两个行李箱
        board.PlaceElement(2, 5, GameConstants.ElementType.Suitcase);
        board.PlaceElement(2, 7, GameConstants.ElementType.Suitcase);

        var detector = new TestMatchDetector(board);
        var matches = detector.DetectAllMatches();
        var eliminatedPositions = matches[0].Positions;

        var trigger = new TestTargetTriggerSystem(board);
        var triggered = trigger.FindTriggeredTargets(eliminatedPositions);

        // 两个行李箱都在第2行，都被触发
        Assert.That(triggered.Count, Is.EqualTo(2));
        Assert.That(triggered, Does.Contain(new GridPosition(2, 5)));
        Assert.That(triggered, Does.Contain(new GridPosition(2, 7)));
    }

    [Test]
    public void 重力下落后行李箱位置变化()
    {
        var board = new TestBoard(5, 1);

        // 单列：布丁在0，空在1，行李箱在2，布丁在3，布丁在4
        board.PlaceElement(0, 0, GameConstants.ElementType.Pudding);
        board.PlaceElement(2, 0, GameConstants.ElementType.Suitcase);
        board.PlaceElement(3, 0, GameConstants.ElementType.Pillow);
        board.PlaceElement(4, 0, GameConstants.ElementType.Leaf);

        var gravity = new TestGravityFillSystem(board);
        var moves = gravity.ApplyGravity();

        // 位置1为空，上面元素下落
        // (0,0)布丁→(1,0)，(2,0)行李箱不动（下面有元素），(3,0)和(4,0)不动
        // 实际上：从底部扫描
        // readRow=4: Leaf在(4,0)，writeRow=4，不动，writeRow→3
        // readRow=3: Pillow在(3,0)，writeRow=3，不动，writeRow→2
        // readRow=2: Suitcase在(2,0)，writeRow=2，不动，writeRow→1
        // readRow=1: null，跳过
        // readRow=0: Pudding在(0,0)，writeRow=1，移动(0,0)→(1,0)
        Assert.That(moves.Count, Is.EqualTo(1));
        Assert.That(moves[0].From, Is.EqualTo(new GridPosition(0, 0)));
        Assert.That(moves[0].To, Is.EqualTo(new GridPosition(1, 0)));

        // 验证最终状态
        Assert.That(board.GetElement(0, 0), Is.Null);
        Assert.That(board.GetElement(1, 0)!.ElementType, Is.EqualTo(GameConstants.ElementType.Pudding));
        Assert.That(board.GetElement(2, 0)!.ElementType, Is.EqualTo(GameConstants.ElementType.Suitcase));
    }

    [Test]
    public void 完整消除流程_匹配触发收集重力()
    {
        // 模拟一个完整的消除流程
        var board = new TestBoard(5, 3);

        // 设置棋盘：
        // 行0: P P P
        // 行1: X X X
        // 行2: X S X  (S=行李箱)
        // 行3: X X X
        // 行4: X X X
        board.PlaceElement(0, 0, GameConstants.ElementType.Pudding);
        board.PlaceElement(0, 1, GameConstants.ElementType.Pudding);
        board.PlaceElement(0, 2, GameConstants.ElementType.Pudding);
        board.PlaceElement(2, 1, GameConstants.ElementType.Suitcase);

        // 1. 检测匹配
        var detector = new TestMatchDetector(board);
        var matches = detector.DetectAllMatches();
        Assert.That(matches.Count, Is.GreaterThanOrEqualTo(1));

        // 2. 获取消除位置
        var eliminated = matches[0].Positions;

        // 3. 触发行李箱
        var trigger = new TestTargetTriggerSystem(board);
        var triggered = trigger.FindTriggeredTargets(eliminated);
        // 消除位置在行0，列0,1,2
        // 行李箱在(2,1)，列1被消除位置涉及 → 触发
        Assert.That(triggered.Count, Is.EqualTo(1));
        Assert.That(triggered[0], Is.EqualTo(new GridPosition(2, 1)));

        // 4. 收集行李箱
        trigger.CollectTargets(triggered);
        Assert.That(board.GetElement(2, 1), Is.Null);
        Assert.That(trigger.GetCollectedCount(), Is.EqualTo(1));

        // 5. 移除已消除的普通元素
        foreach (var pos in eliminated)
        {
            board.RemoveElement(pos.Row, pos.Col);
        }

        // 6. 应用重力
        var gravity = new TestGravityFillSystem(board);
        var moves = gravity.ApplyGravity();
        // 行0全空，行1全空，行2的(2,1)也空
        // 没有元素需要下落（行1和行2本来就没元素）
        // 只有行0的元素需要下落
        // 列0: (0,0)空→无元素下落
        // 列1: (0,1)空→无元素下落
        // 列2: (0,2)空→无元素下落
        Assert.That(moves.Count, Is.EqualTo(0));
    }
}
