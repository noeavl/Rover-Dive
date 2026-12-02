// Assets/Tests/Editor/PilotManualTurningTests.cs
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// HU «El manual del piloto» — Task 3: hojear. La hoja gira sobre su lomo con una animación corta; un
/// clic sobre el papel la pasa. En la última, la tapa cae sobre la pila y el manual vuelve a la portada,
/// así que se puede leer una y otra vez sin quedarse atorado. Cada pase lleva su crujido de papel.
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
    public void OnlyTheOpenSheet_IsDrawn()
    {
        for (int i = 0; i < PilotManual.PageCount; i++)
        {
            Assert.AreEqual(i == 0, manual.PageAt(i).gameObject.activeSelf,
                "la hoja " + i + " se dibuja de más: los textos se encimarían");
        }

        manual.TurnForward();
        manual.Tick(PilotManual.TurnDuration + 0.01f);

        for (int i = 0; i < PilotManual.PageCount; i++)
        {
            Assert.AreEqual(i == 1, manual.PageAt(i).gameObject.activeSelf,
                "tras pasar hoja solo se dibuja la 1 y no la " + i);
        }
    }

    [Test]
    public void StartsOnTheCover_AndTheFirstClickPassesTheSheet()
    {
        Assert.AreEqual(0, manual.CurrentPage);
        Assert.AreEqual(0f, manual.PageAt(0).Angle, 1e-3f);

        Assert.IsTrue(manual.TurnForward());
        manual.Tick(PilotManual.TurnDuration + 0.01f);
        Assert.AreEqual(1, manual.CurrentPage);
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
    public void CanLeafFromElRoverThroughNivel1ToNivel2_AndLoopsToCover()
    {
        Turn(1);
        Assert.AreEqual(1, manual.CurrentPage);
        Turn(1);
        Assert.AreEqual(2, manual.CurrentPage);
        Turn(1);
        Assert.AreEqual(3, manual.CurrentPage);

        Assert.IsTrue(manual.TurnForward(), "en Nivel 2 el clic cierra el manual");
        manual.Tick(PilotManual.TurnDuration + 0.01f);
        Assert.AreEqual(0, manual.CurrentPage);
    }

    [Test]
    public void Nivel2IsLast_DoesNotAdvanceToAnEmptyPage()
    {
        Assert.AreEqual(4, manual.Pages.Length);
        Turn(PilotManual.PageCount - 1);
        Assert.AreEqual(3, manual.CurrentPage);
        Assert.IsTrue(manual.CanTurnForward);
    }

    [Test]
    public void ClickingTheSheet_Advances()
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
        Assert.AreEqual(1, manual.PageTurnCount, "el pase suena");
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
        Assert.AreEqual(0, manual.PageTurnCount, "un clic que no pasa hoja no suena");

        look.ExitScreenFocus();
        Assert.IsFalse(
            manual.ClickAtRay(new Ray(cam.transform.position, (manual.transform.position - cam.transform.position).normalized)),
            "con el manual cerrado ningún clic pasa hoja");
        Assert.AreEqual(0, manual.PageTurnCount);
    }

    [Test]
    public void EveryTurnPlaysAPageTurnSound_AndTheClipsRotate()
    {
        var played = new List<AudioClip>();
        for (int i = 0; i < PilotManual.PageCount; i++)
        {
            Assert.IsTrue(manual.TurnForward());
            manual.Tick(PilotManual.TurnDuration + 0.01f);

            Assert.AreEqual(i + 1, manual.PageTurnCount, "un crujido por hoja pasada");
            Assert.IsNotNull(manual.LastPageTurnClip, "sin clip no hay sonido de papel");
            played.Add(manual.LastPageTurnClip);
        }

        Assert.AreEqual(Mathf.Min(3, PilotManual.PageCount), played.Distinct().Count(),
            "los crujidos se rotan: dos hojas seguidas no suenan iguales");
        Assert.IsFalse(manual.PageTurnSource.loop, "es un golpe, no una cama");
    }

    [Test]
    public void ThePageTurnSource_SitsOnTheSfxMixerGroup()
    {
        Assert.IsNotNull(manual.PageTurnSource, "sin voz no hay sonido");
        Assert.IsNotNull(
            manual.PageTurnSource.outputAudioMixerGroup,
            "una fuente sin grupo se salta el mezclador y el volumen maestro no la controla");
        Assert.AreEqual("SFX", manual.PageTurnSource.outputAudioMixerGroup.name);
    }
}