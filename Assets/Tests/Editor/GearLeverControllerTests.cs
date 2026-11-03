using NUnit.Framework;

public class GearLeverControllerTests
{
    [Test]
    public void MapsNotchesToMarchaCorrectly()
    {
        Assert.AreEqual(Marcha.Reversa, GearLeverController.GetMarchaForIndex(0));
        Assert.AreEqual(Marcha.N, GearLeverController.GetMarchaForIndex(1));
        Assert.AreEqual(Marcha.Uno, GearLeverController.GetMarchaForIndex(2));
        Assert.AreEqual(Marcha.Dos, GearLeverController.GetMarchaForIndex(3));
        Assert.AreEqual(Marcha.Tres, GearLeverController.GetMarchaForIndex(4));
    }

    [Test]
    public void OutOfRangeIndex_ReturnsNeutralSafely()
    {
        Assert.AreEqual(Marcha.N, GearLeverController.GetMarchaForIndex(-1));
        Assert.AreEqual(Marcha.N, GearLeverController.GetMarchaForIndex(-10));
        Assert.AreEqual(Marcha.N, GearLeverController.GetMarchaForIndex(5));
        Assert.AreEqual(Marcha.N, GearLeverController.GetMarchaForIndex(99));
    }
}
