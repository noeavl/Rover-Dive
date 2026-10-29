using NUnit.Framework;

public class LeverSnapperTests
{
    private static readonly float[] FiveNotches = { -0.2f, -0.1f, 0f, 0.1f, 0.2f };

    [Test]
    public void PicksLowestOnExactMiddle()
    {
        Assert.AreEqual(1, LeverSnapper.FindNearestNotch(-0.05f, FiveNotches));
    }

    [Test]
    public void PicksNearestAbove()
    {
        Assert.AreEqual(3, LeverSnapper.FindNearestNotch(0.09f, FiveNotches));
    }

    [Test]
    public void PicksNearestBelow()
    {
        Assert.AreEqual(0, LeverSnapper.FindNearestNotch(-0.19f, FiveNotches));
    }

    [Test]
    public void PicksExactMatch()
    {
        Assert.AreEqual(2, LeverSnapper.FindNearestNotch(0f, FiveNotches));
    }

    [Test]
    public void ReturnsZeroOnNullOrEmpty()
    {
        Assert.AreEqual(0, LeverSnapper.FindNearestNotch(0.5f, null));
        Assert.AreEqual(0, LeverSnapper.FindNearestNotch(0.5f, new float[0]));
    }
}
