using NUnit.Framework;

public class DirectionLeverControllerTests
{
    [Test]
    public void MapsNotchesToDireccionPalancaCorrectly()
    {
        Assert.AreEqual(DireccionPalanca.Ninguna, DirectionLeverController.GetDireccionForIndex(0));
        Assert.AreEqual(DireccionPalanca.Derecha, DirectionLeverController.GetDireccionForIndex(1));
        Assert.AreEqual(DireccionPalanca.Izquierda, DirectionLeverController.GetDireccionForIndex(2));
        Assert.AreEqual(DireccionPalanca.Frente, DirectionLeverController.GetDireccionForIndex(3));
        Assert.AreEqual(DireccionPalanca.Detras, DirectionLeverController.GetDireccionForIndex(4));
    }

    [Test]
    public void ClampsNegativeIndexToNinguna()
    {
        Assert.AreEqual(DireccionPalanca.Ninguna, DirectionLeverController.GetDireccionForIndex(-1));
        Assert.AreEqual(DireccionPalanca.Ninguna, DirectionLeverController.GetDireccionForIndex(-10));
    }

    [Test]
    public void ClampsHighIndexToDetras()
    {
        Assert.AreEqual(DireccionPalanca.Detras, DirectionLeverController.GetDireccionForIndex(5));
        Assert.AreEqual(DireccionPalanca.Detras, DirectionLeverController.GetDireccionForIndex(99));
    }

    [Test]
    public void SetDirectionFiresEventWhenChanged()
    {
        var go = new UnityEngine.GameObject("TestDirectionLever");
        var controller = go.AddComponent<DirectionLeverController>();
        DireccionPalanca reported = DireccionPalanca.Ninguna;
        controller.OnDirectionChanged += d => reported = d;

        controller.SetDirection(DireccionPalanca.Frente);

        Assert.AreEqual(DireccionPalanca.Frente, reported);
        Assert.AreEqual(DireccionPalanca.Frente, controller.CurrentDirection);

        UnityEngine.Object.DestroyImmediate(go);
    }
}
