using NUnit.Framework;

public class GearLeverControllerTests
{
    // Con dragAxis=back y NotchLabels={"3","2","1","N","R"}:
    // Índice 0 → z=-0.16 → Marcha.Tres
    // Índice 1 → z=-0.08 → Marcha.Dos
    // Índice 2 → z= 0.00 → Marcha.Uno
    // Índice 3 → z=+0.08 → Marcha.N
    // Índice 4 → z=+0.16 → Marcha.Reversa

    [Test]
    public void MapsNotchesToMarchaCorrectly()
    {
        Assert.AreEqual(Marcha.Tres,    GearLeverController.GetMarchaForIndex(0));
        Assert.AreEqual(Marcha.Dos,     GearLeverController.GetMarchaForIndex(1));
        Assert.AreEqual(Marcha.Uno,     GearLeverController.GetMarchaForIndex(2));
        Assert.AreEqual(Marcha.N,       GearLeverController.GetMarchaForIndex(3));
        Assert.AreEqual(Marcha.Reversa, GearLeverController.GetMarchaForIndex(4));
    }

    [Test]
    public void ClampsNegativeIndexToTres()
    {
        Assert.AreEqual(Marcha.Tres, GearLeverController.GetMarchaForIndex(-1));
        Assert.AreEqual(Marcha.Tres, GearLeverController.GetMarchaForIndex(-10));
    }

    [Test]
    public void ClampsHighIndexToReversa()
    {
        Assert.AreEqual(Marcha.Reversa, GearLeverController.GetMarchaForIndex(5));
        Assert.AreEqual(Marcha.Reversa, GearLeverController.GetMarchaForIndex(99));
    }
}
