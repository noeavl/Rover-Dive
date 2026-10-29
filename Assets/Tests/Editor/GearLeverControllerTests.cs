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
    public void ClampsNegativeIndexToReversa()
    {
        Assert.AreEqual(Marcha.Reversa, GearLeverController.GetMarchaForIndex(-1));
        Assert.AreEqual(Marcha.Reversa, GearLeverController.GetMarchaForIndex(-10));
    }

    [Test]
    public void ClampsHighIndexToTres()
    {
        Assert.AreEqual(Marcha.Tres, GearLeverController.GetMarchaForIndex(5));
        Assert.AreEqual(Marcha.Tres, GearLeverController.GetMarchaForIndex(99));
    }
}
