using NUnit.Framework;

namespace Match3Tests;

/// <summary>
/// GridPosition 记录结构测试。
/// 验证相等性、哈希码和值语义。
/// </summary>
[TestFixture]
public class GridPositionTests
{
    [Test]
    public void 相同行列号的位置相等()
    {
        var a = new GridPosition(3, 5);
        var b = new GridPosition(3, 5);
        Assert.That(a, Is.EqualTo(b));
        Assert.That(a == b, Is.True);
    }

    [Test]
    public void 不同行列号的位置不相等()
    {
        var a = new GridPosition(3, 5);
        var b = new GridPosition(3, 6);
        Assert.That(a, Is.Not.EqualTo(b));
        Assert.That(a != b, Is.True);
    }

    [Test]
    public void 相同位置哈希码相同()
    {
        var a = new GridPosition(2, 7);
        var b = new GridPosition(2, 7);
        Assert.That(a.GetHashCode(), Is.EqualTo(b.GetHashCode()));
    }

    [Test]
    public void 可用于HashSet去重()
    {
        var set = new HashSet<GridPosition>();
        set.Add(new GridPosition(1, 2));
        set.Add(new GridPosition(1, 2)); // 重复
        set.Add(new GridPosition(1, 3));
        Assert.That(set.Count, Is.EqualTo(2));
    }

    [Test]
    public void 行列属性正确()
    {
        var pos = new GridPosition(4, 8);
        Assert.That(pos.Row, Is.EqualTo(4));
        Assert.That(pos.Col, Is.EqualTo(8));
    }

    [Test]
    public void 负数位置可创建但不相等()
    {
        var a = new GridPosition(-1, 0);
        var b = new GridPosition(0, 0);
        Assert.That(a, Is.Not.EqualTo(b));
    }
}
