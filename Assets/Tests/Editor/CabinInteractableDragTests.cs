using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Pruebas unitarias para la proyección de arrastre en pantalla y el anclaje físico
/// de CabinInteractable (Task 1).
/// </summary>
public class CabinInteractableDragTests
{
    private GameObject testCameraObject;
    private Camera testCamera;
    private RenderTexture testRenderTexture;

    [SetUp]
    public void SetUp()
    {
        testCameraObject = new GameObject("TestCamera");
        testCamera = testCameraObject.AddComponent<Camera>();
        testRenderTexture = new RenderTexture(1920, 1080, 24);
        testCamera.targetTexture = testRenderTexture;
        testCamera.pixelRect = new Rect(0, 0, 1920, 1080);
        testCamera.transform.position = new Vector3(0f, 0f, -2f);
        testCamera.transform.rotation = Quaternion.identity;
        testCamera.fieldOfView = 60f;
        testCamera.nearClipPlane = 0.1f;
        testCamera.farClipPlane = 100f;
    }

    [TearDown]
    public void TearDown()
    {
        if (testCamera != null && testCamera.targetTexture != null)
        {
            testCamera.targetTexture = null;
        }

        if (testRenderTexture != null)
        {
            testRenderTexture.Release();
            Object.DestroyImmediate(testRenderTexture);
        }

        if (testCameraObject != null)
        {
            Object.DestroyImmediate(testCameraObject);
        }
    }

    [Test]
    public void CalculateDragPixels_WithParallelDelta_ReturnsMagnitude()
    {
        Vector2 screenDir = new Vector2(0f, 1f);
        Vector2 mouseDelta = new Vector2(0f, 12.5f);

        float pixels = CabinInteractable.CalculateDragPixels(mouseDelta, screenDir);

        Assert.AreEqual(12.5f, pixels, 1e-4f);
    }

    [Test]
    public void CalculateDragPixels_WithPerpendicularDelta_ReturnsZero()
    {
        Vector2 screenDir = new Vector2(0f, 1f);
        Vector2 mouseDelta = new Vector2(25f, 0f);

        float pixels = CabinInteractable.CalculateDragPixels(mouseDelta, screenDir);

        Assert.AreEqual(0f, pixels, 1e-4f);
    }

    [Test]
    public void CalculateDragPixels_WithOppositeDelta_ReturnsNegativeMagnitude()
    {
        Vector2 screenDir = new Vector2(0f, 1f);
        Vector2 mouseDelta = new Vector2(0f, -8f);

        float pixels = CabinInteractable.CalculateDragPixels(mouseDelta, screenDir);

        Assert.AreEqual(-8f, pixels, 1e-4f);
    }

    [Test]
    public void CalculateDragPixels_WithDiagonalDelta_ProjectsCorrectly()
    {
        Vector2 screenDir = new Vector2(1f, 1f).normalized;
        Vector2 mouseDelta = screenDir * 10f;

        float pixels = CabinInteractable.CalculateDragPixels(mouseDelta, screenDir);

        Assert.AreEqual(10f, pixels, 1e-4f);
    }

    [Test]
    public void ProjectWorldTrackToScreen_WithCameraFacingZ_ReturnsCorrectNormalizedDirection()
    {
        Vector3 origin = new Vector3(0f, 0f, 2f);
        Vector3 inclinedTrackDirection = new Vector3(0f, 1f, 0.5f).normalized;

        Vector2 screenVec = CabinInteractable.ProjectWorldTrackToScreen(testCamera, origin, inclinedTrackDirection, 0.1f);
        Vector2 normalizedScreenDir = screenVec.normalized;

        Assert.Greater(screenVec.sqrMagnitude, 1e-4f);
        Assert.AreEqual(0f, normalizedScreenDir.x, 1e-3f);
        Assert.AreEqual(1f, normalizedScreenDir.y, 1e-3f);
    }

    [Test]
    public void ProjectWorldTrackToScreen_WithHorizontalTrack_ReturnsHorizontalDirection()
    {
        Vector3 origin = new Vector3(0f, 0f, 2f);
        Vector3 horizontalTrackDirection = new Vector3(1f, 0f, 0.2f).normalized;

        Vector2 screenVec = CabinInteractable.ProjectWorldTrackToScreen(testCamera, origin, horizontalTrackDirection, 0.1f);
        Vector2 normalizedScreenDir = screenVec.normalized;

        Assert.Greater(screenVec.sqrMagnitude, 1e-4f);
        Assert.AreEqual(1f, normalizedScreenDir.x, 1e-3f);
        Assert.AreEqual(0f, normalizedScreenDir.y, 1e-3f);
    }

    [Test]
    public void ProjectWorldTrackToScreen_WithNullCameraOrZeroDir_ReturnsZero()
    {
        Vector3 origin = new Vector3(0f, 0f, 2f);
        Vector3 dir = Vector3.up;

        Vector2 resultNullCam = CabinInteractable.ProjectWorldTrackToScreen(null, origin, dir);
        Vector2 resultZeroDir = CabinInteractable.ProjectWorldTrackToScreen(testCamera, origin, Vector3.zero);

        Assert.AreEqual(Vector2.zero, resultNullCam);
        Assert.AreEqual(Vector2.zero, resultZeroDir);
    }

    [Test]
    public void AnchorLocalPosition_RestrictsLocalPositionStrictlyToAnchorPlusAxisOffset()
    {
        GameObject parentGo = new GameObject("TestParent");
        GameObject leverGo = new GameObject("TestLever");
        try
        {
            leverGo.transform.SetParent(parentGo.transform, false);
            leverGo.transform.localPosition = new Vector3(99f, 99f, 99f);

            CabinInteractable interactable = leverGo.AddComponent<CabinInteractable>();
            Vector3 anchor = new Vector3(0f, 0.05f, 0f);
            interactable.SetAnchorLocalPosition(anchor);
            interactable.ConfigureDrag(Vector3.forward, -0.16f, 0.16f, 0f);

            // Verificar anclaje en offset positivo
            interactable.SetOffset(0.08f);
            Vector3 expectedPos = new Vector3(anchor.x, anchor.y, anchor.z + 0.08f * 1f);
            Assert.AreEqual(expectedPos.x, leverGo.transform.localPosition.x, 1e-4f);
            Assert.AreEqual(expectedPos.y, leverGo.transform.localPosition.y, 1e-4f);
            Assert.AreEqual(expectedPos.z, leverGo.transform.localPosition.z, 1e-4f);

            // Verificar anclaje en offset negativo
            interactable.SetOffset(-0.16f);
            Vector3 expectedNegPos = new Vector3(anchor.x, anchor.y, anchor.z - 0.16f * 1f);
            Assert.AreEqual(expectedNegPos.x, leverGo.transform.localPosition.x, 1e-4f);
            Assert.AreEqual(expectedNegPos.y, leverGo.transform.localPosition.y, 1e-4f);
            Assert.AreEqual(expectedNegPos.z, leverGo.transform.localPosition.z, 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(leverGo);
            Object.DestroyImmediate(parentGo);
        }
    }

    [Test]
    public void AnchorLocalPosition_PropertyGetterAndSetter_PreservesValue()
    {
        GameObject go = new GameObject("TestInteractable");
        try
        {
            CabinInteractable interactable = go.AddComponent<CabinInteractable>();
            Vector3 expected = new Vector3(0.02f, 0.05f, -0.01f);
            interactable.AnchorLocalPosition = expected;

            Assert.AreEqual(expected, interactable.AnchorLocalPosition);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Drag_WithScreenProjectedTrack_UpdatesOffsetCorrectly()
    {
        GameObject parentGo = new GameObject("TestParent");
        GameObject leverGo = new GameObject("TestLever");
        try
        {
            leverGo.transform.SetParent(parentGo.transform, false);
            CabinInteractable interactable = leverGo.AddComponent<CabinInteractable>();
            Vector3 anchor = new Vector3(0f, 0.05f, 0f);
            interactable.SetAnchorLocalPosition(anchor);
            interactable.ConfigureDrag(Vector3.up, -0.1f, 0.1f, 0f);

            Vector2 mouseDelta = new Vector2(0f, 50f);
            interactable.Drag(mouseDelta, testCamera);

            Assert.Greater(interactable.CurrentOffset, 0f);
            Assert.AreEqual(anchor.x, leverGo.transform.localPosition.x, 1e-4f);
            Assert.AreEqual(anchor.y + interactable.CurrentOffset, leverGo.transform.localPosition.y, 1e-4f);
            Assert.AreEqual(anchor.z, leverGo.transform.localPosition.z, 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(leverGo);
            Object.DestroyImmediate(parentGo);
        }
    }

    [Test]
    public void Drag_WhenParallelToDepth_FallsBackToDepthProjection()
    {
        GameObject parentGo = new GameObject("TestParent");
        GameObject leverGo = new GameObject("TestLever");
        try
        {
            leverGo.transform.SetParent(parentGo.transform, false);
            CabinInteractable interactable = leverGo.AddComponent<CabinInteractable>();
            Vector3 anchor = new Vector3(0f, 0.05f, 0f);
            interactable.SetAnchorLocalPosition(anchor);
            interactable.ConfigureDrag(Vector3.forward, -0.1f, 0.1f, 0f);

            Vector2 mouseDelta = new Vector2(0f, 50f);
            interactable.Drag(mouseDelta, testCamera);

            Assert.Greater(interactable.CurrentOffset, 0f);
            Assert.AreEqual(anchor.x, leverGo.transform.localPosition.x, 1e-4f);
            Assert.AreEqual(anchor.y, leverGo.transform.localPosition.y, 1e-4f);
            Assert.AreEqual(anchor.z + interactable.CurrentOffset, leverGo.transform.localPosition.z, 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(leverGo);
            Object.DestroyImmediate(parentGo);
        }
    }

    [Test]
    public void CalculateDragPixels3D_WithStandardForwardConsole_MouseUp_ProducesPositiveDrag()
    {
        Quaternion consoleRotation = Quaternion.Euler(15f, 0f, 0f);
        Vector3 trackWorldDir = consoleRotation * Vector3.forward;

        Vector2 mouseUp = new Vector2(0f, 10f);
        float drag = CabinInteractable.CalculateDragPixels3D(mouseUp, testCamera, trackWorldDir);

        Assert.Greater(drag, 0f);
    }

    [Test]
    public void CalculateDragPixels3D_WithAngledConsole_MouseUpAndMouseLeft_ProducePositiveDrag()
    {
        Quaternion consoleRotation = Quaternion.Euler(15f, -45f, 0f);
        Vector3 trackWorldDir = consoleRotation * Vector3.forward;

        Vector2 mouseUp = new Vector2(0f, 10f);
        float dragUp = CabinInteractable.CalculateDragPixels3D(mouseUp, testCamera, trackWorldDir);
        Assert.Greater(dragUp, 0f);

        Vector2 mouseLeft = new Vector2(-10f, 0f);
        float dragLeft = CabinInteractable.CalculateDragPixels3D(mouseLeft, testCamera, trackWorldDir);
        Assert.Greater(dragLeft, 0f);
    }

    [Test]
    public void CalculateDragPixels3D_WithSideConsole_MouseRight_ProducesPositiveDrag()
    {
        Quaternion consoleRotation = Quaternion.Euler(0f, 90f, 0f);
        Vector3 trackWorldDir = consoleRotation * Vector3.forward;

        Vector2 mouseRight = new Vector2(10f, 0f);
        float drag = CabinInteractable.CalculateDragPixels3D(mouseRight, testCamera, trackWorldDir);

        Assert.Greater(drag, 0f);
    }

    [Test]
    public void CalculateDragPixels3D_WithOppositeDelta_ProducesNegativeDrag()
    {
        Quaternion consoleRotation = Quaternion.Euler(15f, 0f, 0f);
        Vector3 trackWorldDir = consoleRotation * Vector3.forward;

        Vector2 mouseDown = new Vector2(0f, -10f);
        float drag = CabinInteractable.CalculateDragPixels3D(mouseDown, testCamera, trackWorldDir);

        Assert.Less(drag, 0f);
    }

    [Test]
    public void CalculateDragPixels3D_WithNullCameraOrZeroTrack_ReturnsZero()
    {
        Vector2 mouseDelta = new Vector2(0f, 10f);
        float dragNullCam = CabinInteractable.CalculateDragPixels3D(mouseDelta, null, Vector3.forward);
        float dragZeroTrack = CabinInteractable.CalculateDragPixels3D(mouseDelta, testCamera, Vector3.zero);

        Assert.AreEqual(0f, dragNullCam);
        Assert.AreEqual(0f, dragZeroTrack);
    }

    [Test]
    public void LocalRotation_IsLockedToIdentity_WhenSetOffsetOrLateUpdateCalled()
    {
        GameObject parentGo = new GameObject("TestParent");
        GameObject leverGo = new GameObject("TestLever");
        try
        {
            leverGo.transform.SetParent(parentGo.transform, false);
            CabinInteractable interactable = leverGo.AddComponent<CabinInteractable>();

            // Forzar una rotación espuria
            leverGo.transform.localRotation = Quaternion.Euler(25f, 50f, 75f);
            Assert.AreNotEqual(Quaternion.identity, leverGo.transform.localRotation);

            // SetOffset debe forzar Quaternion.identity
            interactable.SetOffset(0.04f);
            Assert.AreEqual(Quaternion.identity, leverGo.transform.localRotation);

            // Volver a perturbar la rotación
            leverGo.transform.localRotation = Quaternion.Euler(10f, 20f, 30f);

            // Drag debe forzar Quaternion.identity
            interactable.Drag(new Vector2(0f, 10f), testCamera);
            Assert.AreEqual(Quaternion.identity, leverGo.transform.localRotation);

            // Perturbar y llamar LateUpdate vía Reflection
            leverGo.transform.localRotation = Quaternion.Euler(15f, 30f, 45f);
            var lateUpdateMethod = typeof(CabinInteractable).GetMethod("LateUpdate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            lateUpdateMethod.Invoke(interactable, null);
            Assert.AreEqual(Quaternion.identity, leverGo.transform.localRotation);
        }
        finally
        {
            Object.DestroyImmediate(leverGo);
            Object.DestroyImmediate(parentGo);
        }
    }

    [Test]
    public void Drag_WithRotatedConsoleParent_UpdatesOffsetPositivelyAndKeepsRotationLocked()
    {
        GameObject parentGo = new GameObject("TestParentConsole");
        GameObject leverGo = new GameObject("TestLever");
        try
        {
            parentGo.transform.rotation = Quaternion.Euler(15f, -45f, 0f);
            leverGo.transform.SetParent(parentGo.transform, false);

            CabinInteractable interactable = leverGo.AddComponent<CabinInteractable>();
            Vector3 anchor = new Vector3(0f, 0.05f, 0f);
            interactable.SetAnchorLocalPosition(anchor);
            interactable.ConfigureDrag(Vector3.forward, -0.1f, 0.1f, 0f);

            // Empujar el mouse hacia arriba (+Y)
            interactable.Drag(new Vector2(0f, 50f), testCamera);

            Assert.Greater(interactable.CurrentOffset, 0f);
            Assert.AreEqual(anchor.x, leverGo.transform.localPosition.x, 1e-4f);
            Assert.AreEqual(anchor.y, leverGo.transform.localPosition.y, 1e-4f);
            Assert.AreEqual(anchor.z + interactable.CurrentOffset, leverGo.transform.localPosition.z, 1e-4f);
            Assert.AreEqual(Quaternion.identity, leverGo.transform.localRotation);
        }
        finally
        {
            Object.DestroyImmediate(leverGo);
            Object.DestroyImmediate(parentGo);
        }
    }

    [Test]
    public void CalculateDragPixels3D_WithRearWallConsole180Deg_ProducesPositiveDragWhenFacingWall()
    {
        // Consola montada en pared posterior (rotación 180° en Yaw e inclinación 15° en Pitch)
        // con la cámara también girada hacia la pared posterior (rotación 180° en Yaw).
        GameObject rearCameraGo = new GameObject("RearCamera");
        Camera rearCamera = rearCameraGo.AddComponent<Camera>();
        rearCameraGo.transform.position = new Vector3(0f, 1f, -10f);
        rearCameraGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

        try
        {
            Quaternion consoleRot = Quaternion.Euler(15f, 180f, 0f);
            Vector3 trackDirection = consoleRot * Vector3.forward;

            // Desde la perspectiva del jugador mirando a la pared trasera, empujar el mouse hacia adelante (+Y)
            // debe empujar la palanca hacia adelante a lo largo del riel físico
            float pixels = CabinInteractable.CalculateDragPixels3D(new Vector2(0f, 10f), rearCamera, trackDirection);

            Assert.Greater(pixels, 0f);
        }
        finally
        {
            Object.DestroyImmediate(rearCameraGo);
        }
    }

    [Test]
    public void Drag_WhenPivotDragEnabled_KeepsLocalPositionStrictlyAtAnchorAndRotatesStickAccordingToMouseDelta()
    {
        GameObject parentGo = new GameObject("TestParent");
        GameObject leverGo = new GameObject("TestPivotLever");
        try
        {
            leverGo.transform.SetParent(parentGo.transform, false);
            leverGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);

            CabinInteractable interactable = leverGo.AddComponent<CabinInteractable>();
            Vector3 anchor = new Vector3(0f, 0.05f, 0f);
            interactable.SetAnchorLocalPosition(anchor);
            interactable.ConfigurePivotDrag(
                Vector3.right,
                Vector3.forward,
                new Vector2(-0.18f, -0.18f),
                new Vector2(0.18f, 0.18f));

            Assert.IsTrue(interactable.UsesPivotDrag);
            Assert.IsTrue(interactable.UsesPlanarDrag);
            Assert.AreEqual(anchor, leverGo.transform.localPosition);
            Assert.AreEqual(Quaternion.identity, leverGo.transform.localRotation);

            // Arrastre hacia adelante (+Y del mouse): inclina el joystick al frente (+X en pitch)
            interactable.Drag(new Vector2(0f, 25f), testCamera);
            Assert.AreEqual(anchor.x, leverGo.transform.localPosition.x, 1e-4f);
            Assert.AreEqual(anchor.y, leverGo.transform.localPosition.y, 1e-4f);
            Assert.AreEqual(anchor.z, leverGo.transform.localPosition.z, 1e-4f);
            Assert.Greater(leverGo.transform.localRotation.eulerAngles.x, 0f, "Debe tener pitch positivo al empujar al frente");
            Assert.Less(leverGo.transform.localRotation.eulerAngles.x, 90f);

            // Arrastre hacia atrás (-Y del mouse): inclina el joystick hacia atrás (-X en pitch)
            interactable.Drag(new Vector2(0f, -50f), testCamera);
            Assert.AreEqual(anchor.x, leverGo.transform.localPosition.x, 1e-4f);
            Assert.AreEqual(anchor.y, leverGo.transform.localPosition.y, 1e-4f);
            Assert.AreEqual(anchor.z, leverGo.transform.localPosition.z, 1e-4f);
            Assert.Greater(leverGo.transform.localRotation.eulerAngles.x, 270f, "Debe tener pitch negativo al halar atrás");

            // Arrastre hacia la derecha (+X del mouse): inclina a la derecha (-Z en roll)
            interactable.Drag(new Vector2(40f, 25f), testCamera);
            Assert.AreEqual(anchor.x, leverGo.transform.localPosition.x, 1e-4f);
            Assert.AreEqual(anchor.y, leverGo.transform.localPosition.y, 1e-4f);
            Assert.AreEqual(anchor.z, leverGo.transform.localPosition.z, 1e-4f);
            Assert.Greater(leverGo.transform.localRotation.eulerAngles.z, 270f, "Debe tener roll negativo al mover a la derecha");

            // Arrastre hacia la izquierda (-X del mouse): inclina a la izquierda (+Z en roll)
            interactable.Drag(new Vector2(-80f, 0f), testCamera);
            Assert.AreEqual(anchor.x, leverGo.transform.localPosition.x, 1e-4f);
            Assert.AreEqual(anchor.y, leverGo.transform.localPosition.y, 1e-4f);
            Assert.AreEqual(anchor.z, leverGo.transform.localPosition.z, 1e-4f);
            Assert.Greater(leverGo.transform.localRotation.eulerAngles.z, 0f, "Debe tener roll positivo al mover a la izquierda");
            Assert.Less(leverGo.transform.localRotation.eulerAngles.z, 90f);

            // Verificar que LateUpdate preserva localPosition = anchor y la rotación visual
            var lateUpdateMethod = typeof(CabinInteractable).GetMethod("LateUpdate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            lateUpdateMethod.Invoke(interactable, null);
            Assert.AreEqual(anchor.x, leverGo.transform.localPosition.x, 1e-4f);
            Assert.AreEqual(anchor.y, leverGo.transform.localPosition.y, 1e-4f);
            Assert.AreEqual(anchor.z, leverGo.transform.localPosition.z, 1e-4f);
            Assert.Less(Quaternion.Angle(interactable.VisualRotation, leverGo.transform.localRotation), 0.2f, "La rotación visual debe preservarse");
        }
        finally
        {
            Object.DestroyImmediate(leverGo);
            Object.DestroyImmediate(parentGo);
        }
    }

    [Test]
    public void Drag_WhenPivotDragEnabled_ClampsTiltAngleToLimitAngle()
    {
        GameObject parentGo = new GameObject("TestParent");
        GameObject leverGo = new GameObject("TestPivotLeverClamp");
        try
        {
            leverGo.transform.SetParent(parentGo.transform, false);
            CabinInteractable interactable = leverGo.AddComponent<CabinInteractable>();
            Vector3 anchor = new Vector3(0f, 0.05f, 0f);
            interactable.SetAnchorLocalPosition(anchor);
            interactable.ConfigurePivotDrag(
                Vector3.right,
                Vector3.forward,
                new Vector2(-0.18f, -0.18f),
                new Vector2(0.18f, 0.18f),
                Vector2.zero,
                22f);

            // Forzar un arrastre gigante al frente
            interactable.Drag(new Vector2(0f, 1000f), testCamera);
            Assert.AreEqual(anchor, leverGo.transform.localPosition, "No debe haber traslación");
            float pitch = leverGo.transform.localRotation.eulerAngles.x;
            Assert.LessOrEqual(pitch, 22.01f, "El ángulo de pitch no debe exceder el límite maxTiltAngle");

            // Forzar un arrastre gigante a la izquierda
            interactable.Drag(new Vector2(-1000f, 0f), testCamera);
            Assert.AreEqual(anchor, leverGo.transform.localPosition);
            float roll = leverGo.transform.localRotation.eulerAngles.z;
            Assert.LessOrEqual(roll, 22.01f, "El ángulo de roll no debe exceder el límite maxTiltAngle");
        }
        finally
        {
            Object.DestroyImmediate(leverGo);
            Object.DestroyImmediate(parentGo);
        }
    }
}
