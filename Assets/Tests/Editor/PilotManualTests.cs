// Assets/Tests/Editor/PilotManualTests.cs
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// HU «El manual del piloto» — Task 2: el manual cuelga de la pared derecha, debajo de la pantalla del
/// Sensor Derecho, dentro del alcance de la retícula, y se abre a distancia de lectura con la barra
/// inferior de salida. El papel se lee con la cabina apagada. Siete hojas con texto que cabe en la hoja.
/// </summary>
public class PilotManualTests
{
    private GameObject seat;
    private GameObject cameraGO;
    private CabinCameraLook look;
    private PilotManual manual;

    [SetUp]
    public void SetUp()
    {
        seat = new GameObject("PlayerSeat");
        seat.transform.position = new Vector3(400f, 0f, 0f); // lejos de SampleScene
        cameraGO = new GameObject("Main Camera");
        cameraGO.transform.SetParent(seat.transform, false);
        cameraGO.AddComponent<Camera>();
        look = cameraGO.AddComponent<CabinCameraLook>();
        manual = PilotManual.Create(seat.transform);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(seat);
    }

    private static float Dot(Vector3 a, Vector3 b) => Vector3.Dot(a.normalized, b.normalized);

    [Test]
    public void Manual_HangsBelowTheRightScreen_FacingTheSeat_WithinReticleReach()
    {
        Assert.AreSame(seat.transform, manual.transform.parent, "cuelga de la cabina y viaja con ella");
        Vector3 local = seat.transform.InverseTransformPoint(manual.transform.position);
        Assert.AreEqual(2.72f, local.x, 1e-3f);
        Assert.AreEqual(-0.28f, local.y, 1e-3f);
        Assert.AreEqual(0f, local.z, 1e-3f);
        Assert.LessOrEqual(local.magnitude, 3f, "la retícula alcanza 3 m");
        Assert.Greater(Dot(manual.transform.forward, -seat.transform.right), 0.98f, "la hoja mira al asiento");
        Assert.AreEqual(PilotManual.TiltDegrees, Vector3.Angle(Vector3.up, manual.transform.up), 0.01f);
    }

    [Test]
    public void Reticle_FindsTheManualAsAnInstrument()
    {
        var ray = new Ray(cameraGO.transform.position, (manual.transform.position - cameraGO.transform.position).normalized);
        RaycastHit[] hits = Physics.RaycastAll(ray, 4f);
        Collider hit = hits.Select(h => h.collider)
            .FirstOrDefault(c => c.GetComponentInParent<PilotManual>() != null);

        Assert.IsNotNull(hit, "la hoja tiene collider y la retícula la alcanza");
        CabinCameraLook.ResolvePointerTarget(hit, false, out CabinInteractable interactable, out ICabinFocusTarget target);
        Assert.IsNull(interactable);
        Assert.AreSame(manual, target);
    }

    [Test]
    public void OpeningTheManual_StopsAtReadingDistance_AndReleasesTheCursor()
    {
        Assert.IsTrue(look.EnterFocus(manual));
        look.AdvanceScreenFocus(PilotManual.FocusTransition + 0.01f);

        Assert.AreEqual(ScreenFocusPhase.Focused, look.FocusPhase);
        Assert.AreSame(manual, look.FocusedTarget);
        Assert.IsTrue(look.IsCursorReleased);
        Assert.IsTrue(look.IsExitButtonVisible);
        Assert.AreEqual(PilotManual.FocusDistance,
            Vector3.Distance(manual.transform.position, cameraGO.transform.position), 1e-3f);
        Vector3 toSheet = (manual.transform.position - cameraGO.transform.position).normalized;
        Assert.Greater(Dot(cameraGO.transform.forward, toSheet), 0.99f, "mira la hoja de frente");
    }

    [Test]
    public void BodyText_IsTurnedToBeReadFromTheSeat()
    {
        Vector3 toSeat = (cameraGO.transform.position - manual.transform.position).normalized;
        foreach (PilotManualPage page in manual.Pages)
        {
            // Las hojas cerradas están giradas 180°; se ponen al frente un momento para medir el texto.
            float angle = page.Angle;
            bool wasActive = page.gameObject.activeSelf;
            page.SetVisible(true);
            page.SetAngle(0f);

            Assert.Less(
                Vector3.Dot(page.BodyText.transform.forward, toSeat),
                -0.99f,
                "la hoja " + page.Index + " quedaría espejada: el texto se lee desde su -Z");

            page.SetAngle(angle);
            page.SetVisible(wasActive);
        }
    }

    [Test]
    public void ClosingReturnsToTheWall()
    {
        look.EnterFocus(manual);
        look.AdvanceScreenFocus(0.3f);
        Assert.IsTrue(look.ExitScreenFocus());
        look.AdvanceScreenFocus(0.3f);

        Assert.AreEqual(ScreenFocusPhase.None, look.FocusPhase);
        Assert.IsFalse(look.IsCursorReleased);
        Assert.Less(Vector3.Distance(Vector3.zero, cameraGO.transform.localPosition), 1e-4f);
        Assert.IsFalse(manual.IsFocused);
    }

    [Test]
    public void Manual_StaysOpenWhenTheVehicleShutsDown()
    {
        look.ManualActionsOnly = true;
        Assert.IsTrue(look.EnterFocus(manual), "el papel se lee sin energía");
        look.AdvanceScreenFocus(0.3f);

        look.CancelUnpoweredInteraction();

        Assert.AreEqual(ScreenFocusPhase.Focused, look.FocusPhase, "apagar la cabina no cierra el manual");
    }

    [Test]
    public void ThePaper_IsDrawnWithoutDependingOnTheCabinLight()
    {
        Material paper = manual.PageAt(0).Paper.sharedMaterial;
        Assert.AreEqual("Universal Render Pipeline/Unlit", paper.shader.name,
            "con el shader Lit la hoja se veía como una mancha negra en la cabina a oscuras");
        Assert.IsNotNull(paper.GetTexture("_BaseMap"), "el papel lleva su textura de hoja vieja");
    }

    [Test]
    public void TheInstructionSheet_HasABloodyHandprintInTheCorner_WithoutTouchingTheText()
    {
        var stained = manual.PageAt(PilotManualContent.HandprintPageIndex).Paper.sharedMaterial
            .GetTexture("_BaseMap") as Texture2D;
        var clean = manual.PageAt(0).Paper.sharedMaterial.GetTexture("_BaseMap") as Texture2D;

        Assert.IsNotNull(stained);
        Assert.IsNotNull(clean);
        Assert.IsTrue(HasBlood(stained, 180, ManualPaper.TextureWidth - 1, 0, 60),
            "falta la mancha de sangre en la esquina inferior derecha");
        Assert.IsFalse(HasBlood(stained, 0, ManualPaper.TextureWidth - 1, 64, ManualPaper.TextureHeight - 1),
            "la mancha no puede meterse en la zona del texto");
        Assert.IsFalse(HasBlood(clean, 0, ManualPaper.TextureWidth - 1, 0, ManualPaper.TextureHeight - 1),
            "la portada va limpia");
    }

    private static bool HasBlood(Texture2D texture, int minX, int maxX, int minY, int maxY)
    {
        for (int x = minX; x <= maxX; x += 2)
        {
            for (int y = minY; y <= maxY; y += 2)
            {
                Color pixel = texture.GetPixel(x, y);
                if (pixel.r > 0.25f && pixel.r > pixel.g * 1.8f && pixel.r > pixel.b * 1.8f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    [Test]
    public void EveryPage_HasTitleAndBody_AndFitsInsideTheSheet()
    {
        Assert.AreEqual(PilotManual.PageCount, manual.Pages.Length);
        Assert.AreEqual(PilotManual.PageCount, PilotManualContent.Pages.Length);
        Assert.IsTrue(PilotManualContent.Pages[0].IsCover);

        // Se mira el manual de frente y sin inclinación para que el ancho sea X del mundo y el alto Y.
        manual.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();

        foreach (PilotManualPage page in manual.Pages)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(page.Data.Title), "página " + page.Index + " sin título");
            Assert.IsFalse(string.IsNullOrWhiteSpace(page.Data.Body), "página " + page.Index + " sin cuerpo");

            // Solo la hoja abierta se dibuja; se enciende un momento para medir su texto.
            bool wasActive = page.gameObject.activeSelf;
            page.gameObject.SetActive(true);

            Bounds text = page.BodyText.GetComponent<MeshRenderer>().bounds;
            Bounds sheet = page.Paper.bounds;

            page.gameObject.SetActive(wasActive);

            Assert.GreaterOrEqual(text.min.y, sheet.min.y + 0.008f, "el texto se sale por abajo: " + page.Index);
            Assert.LessOrEqual(text.max.y, sheet.max.y - 0.008f, "el texto se sale por arriba: " + page.Index);
            Assert.GreaterOrEqual(text.min.x, sheet.min.x + 0.008f, "el texto se sale a la izquierda: " + page.Index);
            Assert.LessOrEqual(text.max.x, sheet.max.x - 0.008f, "el texto se sale a la derecha: " + page.Index);
            Assert.GreaterOrEqual(page.GlyphHeight, PilotManual.MinGlyphHeight, "letra ilegible en la página " + page.Index);
        }
    }

    [Test]
    public void Wrapping_RespectsTheLineWidth_AndNeverBreaksWords()
    {
        string body = PilotManualContent.Pages[1].Body;
        string[] lines = ManualText.Wrap(body, PilotManual.MaxCharsPerLine);

        Assert.LessOrEqual(lines.Length, PilotManual.MaxLinesPerPage);
        Assert.IsTrue(lines.All(line => line.Length <= PilotManual.MaxCharsPerLine));

        string reflowed = string.Join(" ", lines);
        Assert.AreEqual(body.Replace("\n", " ").Trim(), reflowed.Trim(), "no se pierde ni se corta ninguna palabra");
        Assert.LessOrEqual(ManualText.LongestWord(body), PilotManual.MaxCharsPerLine);
    }

    [Test]
    public void PaperTexture_IsAgedPaper()
    {
        Texture2D texture = ManualPaper.CreateTexture(1977);
        Color center = texture.GetPixel(ManualPaper.TextureWidth / 2, ManualPaper.TextureHeight / 2);
        Color corner = texture.GetPixel(2, 2);

        Assert.AreEqual(0.80f, center.r, 0.10f);
        Assert.AreEqual(0.75f, center.g, 0.10f);
        Assert.AreEqual(0.60f, center.b, 0.10f);
        Assert.Less(corner.grayscale, center.grayscale, "el borde está más oscurecido que el centro");
    }
}