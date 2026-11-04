using NUnit.Framework;
using UnityEngine;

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
        var go = new GameObject("TestDirectionLever");
        var controller = go.AddComponent<DirectionLeverController>();
        DireccionPalanca reported = DireccionPalanca.Ninguna;
        controller.OnDirectionChanged += d => reported = d;

        controller.SetDirection(DireccionPalanca.Frente);

        Assert.AreEqual(DireccionPalanca.Frente, reported);
        Assert.AreEqual(DireccionPalanca.Frente, controller.CurrentDirection);

        Object.DestroyImmediate(go);
    }

    [Test]
    public void DirectionLeverConfiguresPlanarMovementAndFivePositions()
    {
        var go = new GameObject("TestDirectionLever");
        go.AddComponent<BoxCollider>();
        var interactable = go.AddComponent<CabinInteractable>();
        var snapper = go.AddComponent<LeverSnapper>();
        var controller = go.AddComponent<DirectionLeverController>();

        controller.ConfigureDirectionLever(snapper);

        Assert.IsTrue(interactable.UsesPlanarDrag);
        Assert.AreEqual(5, snapper.PlanarNotchOffsets.Length);
        Assert.AreEqual(new Vector2(0f, 0f), snapper.PlanarNotchOffsets[0]);
        Assert.AreEqual(new Vector2(0.08f, 0f), snapper.PlanarNotchOffsets[1]);
        Assert.AreEqual(new Vector2(-0.08f, 0f), snapper.PlanarNotchOffsets[2]);
        Assert.AreEqual(new Vector2(0f, 0.08f), snapper.PlanarNotchOffsets[3]);
        Assert.AreEqual(new Vector2(0f, -0.08f), snapper.PlanarNotchOffsets[4]);

        Object.DestroyImmediate(go);
    }

    [Test]
    public void GetTargetOffsetForDirection_ReturnsCorrectPlanarOffset()
    {
        var go = new GameObject("TestOffsetLever");
        var controller = go.AddComponent<DirectionLeverController>();

        Assert.AreEqual(Vector2.zero, controller.GetTargetOffsetForDirection(DireccionPalanca.Ninguna));
        Assert.AreEqual(new Vector2(0.08f, 0f), controller.GetTargetOffsetForDirection(DireccionPalanca.Derecha));
        Assert.AreEqual(new Vector2(-0.08f, 0f), controller.GetTargetOffsetForDirection(DireccionPalanca.Izquierda));
        Assert.AreEqual(new Vector2(0f, 0.08f), controller.GetTargetOffsetForDirection(DireccionPalanca.Frente));
        Assert.AreEqual(new Vector2(0f, -0.08f), controller.GetTargetOffsetForDirection(DireccionPalanca.Detras));

        Object.DestroyImmediate(go);
    }

    [Test]
    public void GetTargetTiltForDirection_ReturnsCorrectAngularTilts()
    {
        var go = new GameObject("TestTiltLever");
        var controller = go.AddComponent<DirectionLeverController>();

        Assert.AreEqual(Quaternion.identity, controller.GetTargetTiltForDirection(DireccionPalanca.Ninguna));
        Assert.AreEqual(Quaternion.Euler(20f, 0f, 0f), controller.GetTargetTiltForDirection(DireccionPalanca.Frente));
        Assert.AreEqual(Quaternion.Euler(-20f, 0f, 0f), controller.GetTargetTiltForDirection(DireccionPalanca.Detras));
        Assert.AreEqual(Quaternion.Euler(0f, 0f, -20f), controller.GetTargetTiltForDirection(DireccionPalanca.Derecha));
        Assert.AreEqual(Quaternion.Euler(0f, 0f, 20f), controller.GetTargetTiltForDirection(DireccionPalanca.Izquierda));

        Object.DestroyImmediate(go);
    }

    private static void AssertQuaternionsEqual(Quaternion expected, Quaternion actual, string message = "")
    {
        float angle = Quaternion.Angle(expected, actual);
        Assert.Less(angle, 0.2f, $"Quaternions differ by {angle} degrees. Expected: {expected.eulerAngles}, Actual: {actual.eulerAngles}. {message}");
    }

    [Test]
    public void ApplyVisualTilt_RotatesTransformAndUpdatesCabinInteractable()
    {
        var go = new GameObject("TestVisualTiltLever");
        var interactable = go.AddComponent<CabinInteractable>();
        var controller = go.AddComponent<DirectionLeverController>();

        controller.ApplyVisualTilt(DireccionPalanca.Frente);
        AssertQuaternionsEqual(Quaternion.Euler(20f, 0f, 0f), go.transform.localRotation);
        AssertQuaternionsEqual(Quaternion.Euler(20f, 0f, 0f), interactable.VisualRotation);

        controller.ApplyVisualTilt(DireccionPalanca.Derecha);
        AssertQuaternionsEqual(Quaternion.Euler(0f, 0f, -20f), go.transform.localRotation);
        AssertQuaternionsEqual(Quaternion.Euler(0f, 0f, -20f), interactable.VisualRotation);

        controller.ApplyVisualTilt(DireccionPalanca.Ninguna);
        AssertQuaternionsEqual(Quaternion.identity, go.transform.localRotation);
        AssertQuaternionsEqual(Quaternion.identity, interactable.VisualRotation);

        Object.DestroyImmediate(go);
    }

    [Test]
    public void SetDirection_AppliesVisualTiltAndUpdatesPlanarOffset()
    {
        var go = new GameObject("TestSetDirection");
        var interactable = go.AddComponent<CabinInteractable>();
        var snapper = go.AddComponent<LeverSnapper>();
        var controller = go.AddComponent<DirectionLeverController>();

        controller.ConfigureDirectionLever(snapper);

        controller.SetDirection(DireccionPalanca.Frente);
        Assert.AreEqual(DireccionPalanca.Frente, controller.CurrentDirection);
        AssertQuaternionsEqual(Quaternion.Euler(20f, 0f, 0f), go.transform.localRotation);
        Assert.AreEqual(new Vector2(0f, 0.08f), interactable.CurrentPlanarOffset);

        controller.SetDirection(DireccionPalanca.Izquierda);
        Assert.AreEqual(DireccionPalanca.Izquierda, controller.CurrentDirection);
        AssertQuaternionsEqual(Quaternion.Euler(0f, 0f, 20f), go.transform.localRotation);
        Assert.AreEqual(new Vector2(-0.08f, 0f), interactable.CurrentPlanarOffset);

        Object.DestroyImmediate(go);
    }

    [Test]
    public void SnappingRetainsSelectedDirectionAndVisualTilt()
    {
        var go = new GameObject("TestSnapRetain");
        var interactable = go.AddComponent<CabinInteractable>();
        var snapper = go.AddComponent<LeverSnapper>();
        var controller = go.AddComponent<DirectionLeverController>();

        controller.ConfigureDirectionLever(snapper);

        // Simular arrastre hacia adelante (Frente)
        interactable.SetPlanarOffset(new Vector2(0f, 0.07f));
        snapper.SnapOnRelease();

        Assert.AreEqual(DireccionPalanca.Frente, controller.CurrentDirection);
        Assert.AreEqual(new Vector2(0f, 0.08f), interactable.CurrentPlanarOffset);
        AssertQuaternionsEqual(Quaternion.Euler(20f, 0f, 0f), go.transform.localRotation);
        Assert.AreEqual(interactable.AnchorLocalPosition, go.transform.localPosition);

        // Simular arrastre hacia la derecha (Derecha)
        interactable.SetPlanarOffset(new Vector2(0.06f, 0.01f));
        snapper.SnapOnRelease();

        Assert.AreEqual(DireccionPalanca.Derecha, controller.CurrentDirection);
        Assert.AreEqual(new Vector2(0.08f, 0f), interactable.CurrentPlanarOffset);
        AssertQuaternionsEqual(Quaternion.Euler(0f, 0f, -20f), go.transform.localRotation);
        Assert.AreEqual(interactable.AnchorLocalPosition, go.transform.localPosition);

        // Simular arrastre hacia atrás (Detrás)
        interactable.SetPlanarOffset(new Vector2(0f, -0.07f));
        snapper.SnapOnRelease();

        Assert.AreEqual(DireccionPalanca.Detras, controller.CurrentDirection);
        Assert.AreEqual(new Vector2(0f, -0.08f), interactable.CurrentPlanarOffset);
        AssertQuaternionsEqual(Quaternion.Euler(-20f, 0f, 0f), go.transform.localRotation);
        Assert.AreEqual(interactable.AnchorLocalPosition, go.transform.localPosition);

        // Simular arrastre hacia la izquierda (Izquierda)
        interactable.SetPlanarOffset(new Vector2(-0.07f, 0f));
        snapper.SnapOnRelease();

        Assert.AreEqual(DireccionPalanca.Izquierda, controller.CurrentDirection);
        Assert.AreEqual(new Vector2(-0.08f, 0f), interactable.CurrentPlanarOffset);
        AssertQuaternionsEqual(Quaternion.Euler(0f, 0f, 20f), go.transform.localRotation);
        Assert.AreEqual(interactable.AnchorLocalPosition, go.transform.localPosition);

        // Simular arrastre al centro (Ninguna)
        interactable.SetPlanarOffset(new Vector2(0.01f, 0.01f));
        snapper.SnapOnRelease();

        Assert.AreEqual(DireccionPalanca.Ninguna, controller.CurrentDirection);
        Assert.AreEqual(Vector2.zero, interactable.CurrentPlanarOffset);
        AssertQuaternionsEqual(Quaternion.identity, go.transform.localRotation);
        Assert.AreEqual(interactable.AnchorLocalPosition, go.transform.localPosition);

        // Verificar que LateUpdate preserva la inclinación y posición
        var lateUpdate = typeof(CabinInteractable).GetMethod("LateUpdate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        lateUpdate.Invoke(interactable, null);
        AssertQuaternionsEqual(Quaternion.identity, go.transform.localRotation);
        Assert.AreEqual(interactable.AnchorLocalPosition, go.transform.localPosition);

        Object.DestroyImmediate(go);
    }

    [Test]
    public void DirectionLever_AllCardinalPositions_KeepLocalPositionLockedToAnchorWithoutTranslation()
    {
        var go = new GameObject("TestCardinalAnchor");
        var interactable = go.AddComponent<CabinInteractable>();
        var snapper = go.AddComponent<LeverSnapper>();
        var controller = go.AddComponent<DirectionLeverController>();

        Vector3 expectedAnchor = new Vector3(0f, 0.05f, 0f);
        interactable.AnchorLocalPosition = expectedAnchor;
        controller.ConfigureDirectionLever(snapper);

        // Reposo (0)
        controller.SetDirection(DireccionPalanca.Ninguna);
        Assert.AreEqual(expectedAnchor, go.transform.localPosition);
        AssertQuaternionsEqual(Quaternion.identity, go.transform.localRotation);

        // Frente (3): Pitch +20° en X
        controller.SetDirection(DireccionPalanca.Frente);
        Assert.AreEqual(expectedAnchor, go.transform.localPosition);
        AssertQuaternionsEqual(Quaternion.Euler(20f, 0f, 0f), go.transform.localRotation);

        // Detrás (4): Pitch -20° en X
        controller.SetDirection(DireccionPalanca.Detras);
        Assert.AreEqual(expectedAnchor, go.transform.localPosition);
        AssertQuaternionsEqual(Quaternion.Euler(-20f, 0f, 0f), go.transform.localRotation);

        // Derecha (1): Roll -20° en Z
        controller.SetDirection(DireccionPalanca.Derecha);
        Assert.AreEqual(expectedAnchor, go.transform.localPosition);
        AssertQuaternionsEqual(Quaternion.Euler(0f, 0f, -20f), go.transform.localRotation);

        // Izquierda (2): Roll +20° en Z
        controller.SetDirection(DireccionPalanca.Izquierda);
        Assert.AreEqual(expectedAnchor, go.transform.localPosition);
        AssertQuaternionsEqual(Quaternion.Euler(0f, 0f, 20f), go.transform.localRotation);

        // Volver a Reposo (0): Identidad y anclaje preservado
        controller.SetDirection(DireccionPalanca.Ninguna);
        Assert.AreEqual(expectedAnchor, go.transform.localPosition);
        AssertQuaternionsEqual(Quaternion.identity, go.transform.localRotation);

        // Preservación en LateUpdate
        var lateUpdate = typeof(CabinInteractable).GetMethod("LateUpdate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        lateUpdate.Invoke(interactable, null);
        Assert.AreEqual(expectedAnchor, go.transform.localPosition);
        AssertQuaternionsEqual(Quaternion.identity, go.transform.localRotation);

        Object.DestroyImmediate(go);
    }
}
