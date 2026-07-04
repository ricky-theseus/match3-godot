using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Match3Tests;

/// <summary>
/// 道具系统测试。
/// 验证道具生成检测和效果范围计算。
/// </summary>
[TestFixture]
public class PowerupSystemTests
{
    private TestBoard _board = null!;
    private TestPowerupSystem _powerup = null!;

    [SetUp]
    public void SetUp()
    {
        _board = new TestBoard(8, 9);
        _powerup = new TestPowerupSystem(_board);
    }

    // --- 道具生成检测 ---

    [Test]
    public void FourInRowGeneratesRocketH()
    {
        var matchGroup = new MatchGroup
        {
            Direction = MatchGroup.MatchDirection.Horizontal,
            ElementType = GameConstants.ElementType.Pudding,
            Positions = new List<GridPosition>
            {
                new(0, 0), new(0, 1), new(0, 2), new(0, 3)
            }
        };

        var result = _powerup.DetectPowerupGeneration(matchGroup);

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.Value.PowerupType, Is.EqualTo(GameConstants.ElementType.RocketH));
        Assert.That(result.Value.Position, Is.EqualTo(new GridPosition(0, 1))); // 索引1
    }

    [Test]
    public void FourInColGeneratesRocketV()
    {
        var matchGroup = new MatchGroup
        {
            Direction = MatchGroup.MatchDirection.Vertical,
            ElementType = GameConstants.ElementType.Pillow,
            Positions = new List<GridPosition>
            {
                new(0, 2), new(1, 2), new(2, 2), new(3, 2)
            }
        };

        var result = _powerup.DetectPowerupGeneration(matchGroup);

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.Value.PowerupType, Is.EqualTo(GameConstants.ElementType.RocketV));
    }

    [Test]
    public void ThreeInRowNoPowerup()
    {
        var matchGroup = new MatchGroup
        {
            Direction = MatchGroup.MatchDirection.Horizontal,
            ElementType = GameConstants.ElementType.Pudding,
            Positions = new List<GridPosition>
            {
                new(0, 0), new(0, 1), new(0, 2)
            }
        };

        var result = _powerup.DetectPowerupGeneration(matchGroup);
        Assert.That(result, Is.Null);
    }

    [Test]
    public void FiveInRowNoPowerup()
    {
        var matchGroup = new MatchGroup
        {
            Direction = MatchGroup.MatchDirection.Horizontal,
            ElementType = GameConstants.ElementType.Leaf,
            Positions = new List<GridPosition>
            {
                new(0, 0), new(0, 1), new(0, 2), new(0, 3), new(0, 4)
            }
        };

        var result = _powerup.DetectPowerupGeneration(matchGroup);
        Assert.That(result, Is.Null);
    }

    [Test]
    public void TL型检测生成炸弹()
    {
        // 横向3连和纵向3连在(2,1)交叉
        var allMatches = new List<MatchGroup>
        {
            new MatchGroup
            {
                Direction = MatchGroup.MatchDirection.Horizontal,
                ElementType = GameConstants.ElementType.Pudding,
                Positions = new List<GridPosition>
                {
                    new(2, 0), new(2, 1), new(2, 2)
                }
            },
            new MatchGroup
            {
                Direction = MatchGroup.MatchDirection.Vertical,
                ElementType = GameConstants.ElementType.Pudding,
                Positions = new List<GridPosition>
                {
                    new(0, 1), new(1, 1), new(2, 1)
                }
            }
        };

        var result = _powerup.DetectTLMatch(allMatches);

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.Value.PowerupType, Is.EqualTo(GameConstants.ElementType.Bomb));
        Assert.That(result.Value.Position, Is.EqualTo(new GridPosition(2, 1)));
    }

    [Test]
    public void 不同类型不形成TL型()
    {
        var allMatches = new List<MatchGroup>
        {
            new MatchGroup
            {
                Direction = MatchGroup.MatchDirection.Horizontal,
                ElementType = GameConstants.ElementType.Pudding,
                Positions = new List<GridPosition>
                {
                    new(2, 0), new(2, 1), new(2, 2)
                }
            },
            new MatchGroup
            {
                Direction = MatchGroup.MatchDirection.Vertical,
                ElementType = GameConstants.ElementType.Pillow, // 不同类型
                Positions = new List<GridPosition>
                {
                    new(0, 1), new(1, 1), new(2, 1)
                }
            }
        };

        var result = _powerup.DetectTLMatch(allMatches);
        Assert.That(result, Is.Null);
    }

    [Test]
    public void TwoByTwoGeneratesSpiralBomb()
    {
        // 两个相邻横向匹配，类型相同，恰好2列重叠
        var allMatches = new List<MatchGroup>
        {
            new MatchGroup
            {
                Direction = MatchGroup.MatchDirection.Horizontal,
                ElementType = GameConstants.ElementType.Lamp,
                Positions = new List<GridPosition>
                {
                    new(0, 2), new(0, 3), new(0, 4)
                }
            },
            new MatchGroup
            {
                Direction = MatchGroup.MatchDirection.Horizontal,
                ElementType = GameConstants.ElementType.Lamp,
                Positions = new List<GridPosition>
                {
                    new(1, 3), new(1, 4), new(1, 5)
                }
            }
        };

        var result = _powerup.Detect2x2Match(allMatches);

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.Value.PowerupType, Is.EqualTo(GameConstants.ElementType.SpiralBomb));
        // 位置为2x2左上角（行0，列3）
        Assert.That(result.Value.Position, Is.EqualTo(new GridPosition(0, 3)));
    }

    [Test]
    public void 非相邻行不形成2x2()
    {
        var allMatches = new List<MatchGroup>
        {
            new MatchGroup
            {
                Direction = MatchGroup.MatchDirection.Horizontal,
                ElementType = GameConstants.ElementType.Lamp,
                Positions = new List<GridPosition>
                {
                    new(0, 2), new(0, 3), new(0, 4)
                }
            },
            new MatchGroup
            {
                Direction = MatchGroup.MatchDirection.Horizontal,
                ElementType = GameConstants.ElementType.Lamp,
                Positions = new List<GridPosition>
                {
                    new(2, 2), new(2, 3), new(2, 4) // 不相邻行
                }
            }
        };

        var result = _powerup.Detect2x2Match(allMatches);
        Assert.That(result, Is.Null);
    }

    // --- 道具效果范围 ---

    [Test]
    public void 横向火箭影响整行()
    {
        var pos = new GridPosition(3, 4);
        var affected = _powerup.GetAffectedPositions(GameConstants.ElementType.RocketH, pos);

        Assert.That(affected.Count, Is.EqualTo(9)); // 9列
        Assert.That(affected.All(p => p.Row == 3), Is.True); // 全部在第3行
    }

    [Test]
    public void 纵向火箭影响整列()
    {
        var pos = new GridPosition(3, 4);
        var affected = _powerup.GetAffectedPositions(GameConstants.ElementType.RocketV, pos);

        Assert.That(affected.Count, Is.EqualTo(8)); // 8行
        Assert.That(affected.All(p => p.Col == 4), Is.True); // 全部在第4列
    }

    [Test]
    public void 炸弹影响3x3范围()
    {
        var pos = new GridPosition(3, 4);
        var affected = _powerup.GetAffectedPositions(GameConstants.ElementType.Bomb, pos);

        Assert.That(affected.Count, Is.EqualTo(9)); // 3x3 = 9
        // 验证范围
        Assert.That(affected.Min(p => p.Row), Is.EqualTo(2));
        Assert.That(affected.Max(p => p.Row), Is.EqualTo(4));
        Assert.That(affected.Min(p => p.Col), Is.EqualTo(3));
        Assert.That(affected.Max(p => p.Col), Is.EqualTo(5));
    }

    [Test]
    public void 炸弹在角落边界裁剪()
    {
        var pos = new GridPosition(0, 0);
        var affected = _powerup.GetAffectedPositions(GameConstants.ElementType.Bomb, pos);

        // 角上只有4个有效位置 (0,0)(0,1)(1,0)(1,1)
        Assert.That(affected.Count, Is.EqualTo(4));
    }

    [Test]
    public void 螺旋炸弹影响2x2范围()
    {
        var pos = new GridPosition(3, 4);
        var affected = _powerup.GetAffectedPositions(GameConstants.ElementType.SpiralBomb, pos);

        Assert.That(affected.Count, Is.EqualTo(4));
        Assert.That(affected, Does.Contain(new GridPosition(3, 4)));
        Assert.That(affected, Does.Contain(new GridPosition(3, 5)));
        Assert.That(affected, Does.Contain(new GridPosition(4, 4)));
        Assert.That(affected, Does.Contain(new GridPosition(4, 5)));
    }

    [Test]
    public void 螺旋炸弹在右下角边界裁剪()
    {
        var pos = new GridPosition(7, 8); // 右下角 (8行9列)
        var affected = _powerup.GetAffectedPositions(GameConstants.ElementType.SpiralBomb, pos);

        // 只有(7,8)在范围内，(7,9)(8,8)(8,9)都越界
        Assert.That(affected.Count, Is.EqualTo(1));
        Assert.That(affected[0], Is.EqualTo(new GridPosition(7, 8)));
    }

    [Test]
    public void 横向火箭在边缘行仍影响整行()
    {
        var pos = new GridPosition(0, 0);
        var affected = _powerup.GetAffectedPositions(GameConstants.ElementType.RocketH, pos);

        Assert.That(affected.Count, Is.EqualTo(9));
        Assert.That(affected.All(p => p.Row == 0), Is.True);
    }
}
