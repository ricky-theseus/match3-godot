using System.Linq;
using NUnit.Framework;

namespace Match3Tests;

/// <summary>
/// 匹配检测系统测试。
/// 验证横向、纵向、4连、T/L型、2x2等各种匹配模式的检测正确性。
/// </summary>
[TestFixture]
public class MatchDetectorTests
{
    private TestBoard _board = null!;
    private TestMatchDetector _detector = null!;

    [SetUp]
    public void SetUp()
    {
        _board = new TestBoard(8, 9);
        _detector = new TestMatchDetector(_board);
    }

    [Test]
    public void 横向3连匹配检测()
    {
        // 在第3行放置3个连续布丁
        _board.PlaceElement(3, 0, GameConstants.ElementType.Pudding);
        _board.PlaceElement(3, 1, GameConstants.ElementType.Pudding);
        _board.PlaceElement(3, 2, GameConstants.ElementType.Pudding);
        // 打断连续
        _board.PlaceElement(3, 3, GameConstants.ElementType.Pillow);

        var matches = _detector.DetectAllMatches();

        var horizontal = matches.Where(m => m.Direction == MatchGroup.MatchDirection.Horizontal).ToList();
        Assert.That(horizontal.Count, Is.GreaterThanOrEqualTo(1));
        Assert.That(horizontal[0].ElementType, Is.EqualTo(GameConstants.ElementType.Pudding));
        Assert.That(horizontal[0].Positions.Count, Is.EqualTo(3));
    }

    [Test]
    public void 纵向3连匹配检测()
    {
        // 在第2列放置3个连续枕头
        _board.PlaceElement(0, 2, GameConstants.ElementType.Pillow);
        _board.PlaceElement(1, 2, GameConstants.ElementType.Pillow);
        _board.PlaceElement(2, 2, GameConstants.ElementType.Pillow);
        // 打断连续
        _board.PlaceElement(3, 2, GameConstants.ElementType.Leaf);

        var matches = _detector.DetectAllMatches();

        var vertical = matches.Where(m => m.Direction == MatchGroup.MatchDirection.Vertical).ToList();
        Assert.That(vertical.Count, Is.GreaterThanOrEqualTo(1));
        Assert.That(vertical[0].ElementType, Is.EqualTo(GameConstants.ElementType.Pillow));
        Assert.That(vertical[0].Positions.Count, Is.EqualTo(3));
    }

    [Test]
    public void FourInRowMatch()
    {
        // 第0行4连灯
        _board.PlaceElement(0, 0, GameConstants.ElementType.Lamp);
        _board.PlaceElement(0, 1, GameConstants.ElementType.Lamp);
        _board.PlaceElement(0, 2, GameConstants.ElementType.Lamp);
        _board.PlaceElement(0, 3, GameConstants.ElementType.Lamp);

        var matches = _detector.DetectAllMatches();

        var horizontal = matches.Where(m => m.Direction == MatchGroup.MatchDirection.Horizontal).ToList();
        Assert.That(horizontal.Count, Is.EqualTo(1));
        Assert.That(horizontal[0].Positions.Count, Is.EqualTo(4));
    }

    [Test]
    public void 无匹配时返回空()
    {
        // 交错放置不同类型，不形成3连
        _board.PlaceElement(0, 0, GameConstants.ElementType.Pudding);
        _board.PlaceElement(0, 1, GameConstants.ElementType.Pillow);
        _board.PlaceElement(0, 2, GameConstants.ElementType.Pudding);
        _board.PlaceElement(1, 0, GameConstants.ElementType.Leaf);
        _board.PlaceElement(1, 1, GameConstants.ElementType.Pudding);
        _board.PlaceElement(1, 2, GameConstants.ElementType.Lamp);

        var matches = _detector.DetectAllMatches();
        Assert.That(matches.Count, Is.EqualTo(0));
    }

    [Test]
    public void 空棋盘无匹配()
    {
        var matches = _detector.DetectAllMatches();
        Assert.That(matches.Count, Is.EqualTo(0));
    }

    [Test]
    public void TwoInRowNoMatch()
    {
        _board.PlaceElement(0, 0, GameConstants.ElementType.Pudding);
        _board.PlaceElement(0, 1, GameConstants.ElementType.Pudding);
        _board.PlaceElement(0, 2, GameConstants.ElementType.Pillow); // 打断

        var matches = _detector.DetectAllMatches();
        Assert.That(matches.Count, Is.EqualTo(0));
    }

    [Test]
    public void FiveInRowMatch()
    {
        _board.PlaceElement(0, 0, GameConstants.ElementType.Leaf);
        _board.PlaceElement(0, 1, GameConstants.ElementType.Leaf);
        _board.PlaceElement(0, 2, GameConstants.ElementType.Leaf);
        _board.PlaceElement(0, 3, GameConstants.ElementType.Leaf);
        _board.PlaceElement(0, 4, GameConstants.ElementType.Leaf);

        var matches = _detector.DetectAllMatches();
        var horizontal = matches.Where(m => m.Direction == MatchGroup.MatchDirection.Horizontal).ToList();
        Assert.That(horizontal.Count, Is.EqualTo(1));
        Assert.That(horizontal[0].Positions.Count, Is.EqualTo(5));
    }

    [Test]
    public void T型匹配检测_横纵交叉()
    {
        // 横向3连在第2行
        _board.PlaceElement(2, 0, GameConstants.ElementType.Pudding);
        _board.PlaceElement(2, 1, GameConstants.ElementType.Pudding);
        _board.PlaceElement(2, 2, GameConstants.ElementType.Pudding);
        // 纵向3连在第1列，与横向交叉于(2,1)
        _board.PlaceElement(0, 1, GameConstants.ElementType.Pudding);
        _board.PlaceElement(1, 1, GameConstants.ElementType.Pudding);
        // (2,1)已放置
        _board.PlaceElement(3, 1, GameConstants.ElementType.Pudding);

        var matches = _detector.DetectAllMatches();

        // 应有横向和纵向匹配
        var horizontal = matches.Where(m => m.Direction == MatchGroup.MatchDirection.Horizontal).ToList();
        var vertical = matches.Where(m => m.Direction == MatchGroup.MatchDirection.Vertical).ToList();
        Assert.That(horizontal.Count, Is.GreaterThanOrEqualTo(1));
        Assert.That(vertical.Count, Is.GreaterThanOrEqualTo(1));

        // 验证交叉点 (2,1) 同时存在于横纵匹配中
        var hPositions = horizontal[0].Positions;
        var vPositions = vertical[0].Positions;
        Assert.That(hPositions, Does.Contain(new GridPosition(2, 1)));
        Assert.That(vPositions, Does.Contain(new GridPosition(2, 1)));
    }

    [Test]
    public void L型匹配检测()
    {
        // L型：纵向3连 + 横向延伸
        _board.PlaceElement(0, 0, GameConstants.ElementType.Lamp);
        _board.PlaceElement(1, 0, GameConstants.ElementType.Lamp);
        _board.PlaceElement(2, 0, GameConstants.ElementType.Lamp);
        _board.PlaceElement(2, 1, GameConstants.ElementType.Lamp);
        _board.PlaceElement(2, 2, GameConstants.ElementType.Lamp);

        var matches = _detector.DetectAllMatches();
        Assert.That(matches.Count, Is.GreaterThanOrEqualTo(2)); // 至少一个横向+一个纵向
    }

    [Test]
    public void TwoByTwoMatch()
    {
        // 纯 2x2 方块（每行只有2个）不会触发三消匹配
        // 2x2 道具生成是通过 PowerupSystem.Detect2x2Match 在已有匹配基础上检测的
        _board.PlaceElement(0, 0, GameConstants.ElementType.Pudding);
        _board.PlaceElement(0, 1, GameConstants.ElementType.Pudding);
        _board.PlaceElement(1, 0, GameConstants.ElementType.Pudding);
        _board.PlaceElement(1, 1, GameConstants.ElementType.Pudding);

        var matches = _detector.DetectAllMatches();

        // 纯 2x2 不构成三消，应无匹配
        Assert.That(matches.Count, Is.EqualTo(0));
    }

    [Test]
    public void 行李箱不参与匹配()
    {
        // 行李箱即使同行也不匹配
        _board.PlaceElement(0, 0, GameConstants.ElementType.Suitcase);
        _board.PlaceElement(0, 1, GameConstants.ElementType.Suitcase);
        _board.PlaceElement(0, 2, GameConstants.ElementType.Suitcase);

        var matches = _detector.DetectAllMatches();
        Assert.That(matches.Count, Is.EqualTo(0));
    }

    [Test]
    public void 多行多列同时匹配()
    {
        // 行0横向3连
        _board.PlaceElement(0, 0, GameConstants.ElementType.Pudding);
        _board.PlaceElement(0, 1, GameConstants.ElementType.Pudding);
        _board.PlaceElement(0, 2, GameConstants.ElementType.Pudding);
        // 行1横向3连
        _board.PlaceElement(1, 0, GameConstants.ElementType.Pillow);
        _board.PlaceElement(1, 1, GameConstants.ElementType.Pillow);
        _board.PlaceElement(1, 2, GameConstants.ElementType.Pillow);

        var matches = _detector.DetectAllMatches();
        var horizontal = matches.Where(m => m.Direction == MatchGroup.MatchDirection.Horizontal).ToList();
        Assert.That(horizontal.Count, Is.EqualTo(2));
    }
}
