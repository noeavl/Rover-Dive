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

    [Test]
    public void DirectionLeverConfiguresPlanarMovementAndFivePositions()
    {
        var go = new UnityEngine.GameObject("TestDirectionLever");
        go.AddComponent<UnityEngine.BoxCollider>();
        var interactable = go.AddComponent<CabinInteractable>();
        var snapper = go.AddComponent<LeverSnapper>();
        var controller = go.AddComponent<DirectionLeverController>();

        controller.ConfigureDirectionLever(snapper);

        Assert.IsTrue(interactable.UsesPlanarDrag);
        Assert.AreEqual(5, snapper.PlanarNotchOffsets.Length);
        Assert.AreEqual(new UnityEngine.Vector2(0.08f, 0f), snapper.PlanarNotchOffsets[1]);
        Assert.AreEqual(new UnityEngine.Vector2(-0.08f, 0f), snapper.PlanarNotchOffsets[2]);
        Assert.AreEqual(new UnityEngine.Vector2(0f, 0.16f), snapper.PlanarNotchOffsets[3]);
        Assert.AreEqual(new UnityEngine.Vector2(0f, -0.16f), snapper.PlanarNotchOffsets[4]);

        UnityEngine.Object.DestroyImmediate(go);
    }
}
