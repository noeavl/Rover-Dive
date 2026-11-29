// Assets/Tests/Editor/PilotManualTurningTests.cs
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// HU «El manual del piloto» — Task 3: hojear. La hoja gira sobre su lomo con una animación corta; un
/// clic en el papel avanza, uno en la flecha ◀ vuelve. No se salta una hoja a medio girar ni se puede
/// pasar de la última, y un clic que no da en el papel (la barra de salida) no hace nada.
/// </summary>
public class PilotManualTurningTests
{
    private GameObject seat;
    private GameObject cameraGO;
    private PilotManual manual;

    [SetUp]
    public void SetUp()
    {
        seat = new GameObject("PlayerSeat");
        seat.transform.position = new Vector3(400f, 0f, 0f);
        cameraGO = new GameObject("Main Camera");
        cameraGO.transform.SetParent(seat.transform, false);
        cameraGO.AddComponent<Camera>().enabled = true;
        cameraGO.AddComponent<CabinCameraLook>();
        manual = PilotManual.Create(seat.transform);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(seat);
    }

    private void Turn(int times)
    {
        for (int i = 0; i < times; i++)
        {
            Assert.IsTrue(manual.TurnForward());
            manual.Tick(PilotManual.TurnDuration + 0.01f);
        }
    }

    [Test]
    public void StartsOnTheCover_AndTheArrowOpensTheLastSheet()
    {
        Assert.AreEqual(0, manual.CurrentPage);
        Assert.IsTrue(manual.CanTurnBackward);
        Assert.IsTrue(manual.TurnBackward());

        manual.Tick(PilotManual.TurnDuration + 0.01f);
        Assert.AreEqual(PilotManual.PageCount - 1, manual.CurrentPage, "el ciclo también cierra por delante");
        Assert.IsTrue(manual.PageAt(PilotManual.PageCount - 1).gameObject.activeSelf);
        Assert.AreEqual(0f, manual.PageAt(PilotManual.PageCount - 1).Angle, 1e-3f);
    }

    [Test]
    public void TurnForward_AnimatesTheSheet_AndOnlyThenAdvances()
    {
        Assert.IsTrue(manual.TurnForward());
        Assert.IsTrue(manual.IsTurning);
        manual.Tick(PilotManual.TurnDuration * 0.5f);

        Assert.AreEqual(0, manual.CurrentPage, "la hoja sigue siendo la 0 a medio girar");
        Assert.AreEqual(90f, manual.PageAt(0).Angle, 5f, "a mitad de giro la hoja está de canto");

        manual.Tick(PilotManual.TurnDuration);
        Assert.IsFalse(manual.IsTurning);
        Assert.AreEqual(1, manual.CurrentPage);
        Assert.IsFalse(manual.PageAt(0).gameObject.activeSelf, "la hoja girada queda detrás de la pila");
        Assert.IsTrue(manual.PageAt(1).gameObject.activeSelf);
    }

    [Test]
    public void ASecondClickWhileTurning_IsIgnored()
    {
        manual.TurnForward();
        manual.Tick(PilotManual.TurnDuration * 0.4f);

        Assert.IsFalse(manual.TurnForward(), "no se salta una hoja a medio girar");
        manual.Tick(PilotManual.TurnDuration);
        Assert.AreEqual(1, manual.CurrentPage);
    }

    [Test]
    public void TurnBackward_ReturnsTheSheetToTheFront()
    {
        Turn(2);
        Assert.IsTrue(manual.TurnBackward());
        manual.Tick(PilotManual.TurnDuration + 0.01f);

        Assert.AreEqual(1, manual.CurrentPage);
        Assert.IsTrue(manual.PageAt(1).gameObject.activeSelf);
        Assert.AreEqual(0f, manual.PageAt(1).Angle, 1e-3f);
    }

    [Test]
    public void TheLastSheet_TurnsBackToTheCover_AndCanBeLeafedAgain()
    {
        Turn(PilotManual.PageCount - 1);
        Assert.AreEqual(PilotManual.PageCount - 1, manual.CurrentPage);

        Assert.IsTrue(manual.CanTurnForward);
        Assert.IsTrue(manual.TurnForward(), "en la última hoja, el clic vuelve a la portada");
        manual.Tick(PilotManual.TurnDuration + 0.01f);

        Assert.AreEqual(0, manual.CurrentPage);
        Assert.IsTrue(manual.PageAt(0).gameObject.activeSelf);
        Assert.AreEqual(0f, manual.PageAt(0).Angle, 1e-3f);
        Assert.IsFalse(manual.PageAt(PilotManual.PageCount - 1).gameObject.activeSelf);

        // Y se sigue hojeando desde el principio, sin quedarse atorado.
        Assert.IsTrue(manual.TurnForward());
        manual.Tick(PilotManual.TurnDuration + 0.01f);
        Assert.AreEqual(1, manual.CurrentPage);
    }

    [Test]
    public void ClickingTheSheet_Advances_ClickingTheArrow_GoesBack()
    {
        var look = cameraGO.GetComponent<CabinCameraLook>();
        var cam = cameraGO.GetComponent<Camera>();
        look.EnterFocus(manual);
        look.AdvanceScreenFocus(PilotManual.FocusTransition + 0.01f);

        Vector3 pageCenter = manual.CurrentPageView.Paper.bounds.center;
        Assert.IsTrue(
            manual.ClickAtRay(new Ray(cam.transform.position, (pageCenter - cam.transform.position).normalized)),
            "clic sobre la hoja");
        manual.Tick(PilotManual.TurnDuration + 0.01f);
        Assert.AreEqual(1, manual.CurrentPage);

        Vector3 arrow = manual.CurrentPageView.BackArrowCollider.bounds.center;
        Assert.IsTrue(
            manual.ClickAtRay(new Ray(cam.transform.position, (arrow - cam.transform.position).normalized)),
            "clic sobre la flecha");
        manual.Tick(PilotManual.TurnDuration + 0.01f);
        Assert.AreEqual(0, manual.CurrentPage);
    }

    [Test]
    public void ARayThatMissesTheSheet_DoesNotTurnIt()
    {
        var look = cameraGO.GetComponent<CabinCameraLook>();
        var cam = cameraGO.GetComponent<Camera>();
        look.EnterFocus(manual);
        look.AdvanceScreenFocus(PilotManual.FocusTransition + 0.01f);

        Vector3 below = manual.transform.position + Vector3.down * 0.35f;
        Assert.IsFalse(manual.ClickAtRay(new Ray(cam.transform.position, (below - cam.transform.position).normalized)));
        Assert.AreEqual(0, manual.CurrentPage);

        look.ExitScreenFocus();
        Assert.IsFalse(
            manual.ClickAtRay(new Ray(cam.transform.position, (manual.transform.position - cam.transform.position).normalized)),
            "con el manual cerrado ningún clic pasa hoja");
    }
}