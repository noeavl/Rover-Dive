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
}
