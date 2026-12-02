using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class PilotManualDiagramTests
{
    private GameObject seat;
    private GameObject cameraGO;
    private CabinCameraLook look;
    private PilotManual manual;

    [SetUp]
    public void SetUp()
    {
        seat = new GameObject("PlayerSeat");
        seat.transform.position = new Vector3(400f, 0f, 0f);
        cameraGO = new GameObject("Main Camera");
        cameraGO.transform.SetParent(seat.transform, false);
        cameraGO.AddComponent<Camera>();
        look = cameraGO.AddComponent<CabinCameraLook>();
        manual = PilotManual.Create(seat.transform);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(seat);

    [Test]
    public void Manual_HasCoverElRoverLevel1Level2_InOrder()
    {
        Assert.AreEqual(4, manual.Pages.Length);
        Assert.AreEqual("MANUAL DEL PILOTO", manual.PageAt(0).Data.Title);
        Assert.AreEqual("EL ROVER", manual.PageAt(1).Data.Title);
        Assert.AreEqual("Nivel 1", manual.PageAt(2).Data.Title);
        Assert.AreEqual("Nivel 2", manual.PageAt(3).Data.Title);
    }

    [Test]
    public void LevelPages_HaveOnlyTitleAndDiagram_NoBodyOrLegend()
    {
        foreach (int index in new[] { 2, 3 })
        {
            PilotManualPage page = manual.PageAt(index);
            Assert.IsTrue(string.IsNullOrEmpty(page.Data.Body), "la hoja " + index + " tiene cuerpo");
            Assert.IsTrue(string.IsNullOrEmpty(page.BodyText.text), "la hoja " + index + " tiene texto de cuerpo");
            Assert.IsNotNull(page.Diagram, "la hoja " + index + " no tiene diagrama");

            string[] allowed = { "Title", "Body", "PageNumber" };
            string[] names = page.GetComponentsInChildren<TextMesh>(true).Select(t => t.name).ToArray();
            Assert.IsTrue(names.All(n => allowed.Contains(n)),
                "la hoja " + index + " tiene texto de más: " + string.Join(",", names));
        }
    }

    [Test]
    public void Diagram_KeepsAspectAndFitsInsideTheSheet()
    {
        manual.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();

        foreach (int index in new[] { 2, 3 })
        {
            PilotManualPage page = manual.PageAt(index);
            bool wasActive = page.gameObject.activeSelf;
            page.gameObject.SetActive(true);

            Texture tex = page.Diagram.sharedMaterial.mainTexture;
            Bounds diagram = page.Diagram.bounds;
            Bounds sheet = page.Paper.bounds;
            page.gameObject.SetActive(wasActive);

            Assert.GreaterOrEqual(diagram.min.x, sheet.min.x + 0.005f, "el diagrama toca el marco: " + index);
            Assert.LessOrEqual(diagram.max.x, sheet.max.x - 0.005f, "el diagrama toca el marco: " + index);
            Assert.GreaterOrEqual(diagram.min.y, sheet.min.y + 0.005f, "el diagrama toca el marco: " + index);
            Assert.LessOrEqual(diagram.max.y, sheet.max.y - 0.005f, "el diagrama toca el marco: " + index);

            float aspect = tex.width / (float)tex.height;
            Assert.AreEqual(aspect, diagram.size.x / diagram.size.y, 0.02f,
                "el diagrama se estiró en la hoja " + index);
        }
    }

    [Test]
    public void TheBoard_StaysBehindTheWholePageStack()
    {
        manual.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();

        Renderer board = manual.transform.Find("Board").GetComponent<Renderer>();
        PilotManualPage last = manual.PageAt(3);
        bool wasActive = last.gameObject.activeSelf;
        last.gameObject.SetActive(true);
        Bounds boardBounds = board.bounds;
        Bounds lastSheet = last.Paper.bounds;
        last.gameObject.SetActive(wasActive);

        Assert.Less(boardBounds.max.z, lastSheet.min.z,
            "el tablero tapa la última hoja (Nivel 2): tablero=" + boardBounds + " hoja=" + lastSheet);
    }

    [Test]
    public void Diagram_IsReadOnly_AndClickingItStillOnlyTurnsThePage()
    {
        PilotManualPage page = manual.PageAt(2);
        Assert.IsNull(page.Diagram.GetComponent<Collider>(), "el dibujo captura el clic");

        look.EnterFocus(manual);
        look.AdvanceScreenFocus(PilotManual.FocusTransition + 0.01f);
        var cam = cameraGO.GetComponent<Camera>();

        for (int i = 0; i < 2; i++)
        {
            Assert.IsTrue(manual.TurnForward());
            manual.Tick(PilotManual.TurnDuration + 0.01f);
        }

        // En batchmode la escena física no se sincroniza sola: sin esto el collider de la hoja sigue
        // en la pose que tenía al construir el manual (volteada) y el rayo no la alcanza.
        Physics.SyncTransforms();
        Vector3 center = page.Diagram.bounds.center;
        Vector3 before = page.Diagram.transform.localPosition;
        Assert.IsTrue(manual.ClickAtRay(new Ray(cam.transform.position, (center - cam.transform.position).normalized)),
            "un clic sobre el dibujo pasa la hoja");
        manual.Tick(PilotManual.TurnDuration + 0.01f);

        Assert.AreEqual(3, manual.CurrentPage, "el dibujo no inicia el nivel ni mueve el mapa");
        Assert.Less(Vector3.Distance(before, page.Diagram.transform.localPosition), 1e-6f,
            "el dibujo se movió al pasar la hoja");
    }

    [Test]
    public void PageCounter_ReflectsFourPages_AndIsNotPartOfTheArt()
    {
        Assert.AreEqual("3 / 4", manual.PageAt(2).PageNumber.text);
        Assert.AreEqual("4 / 4", manual.PageAt(3).PageNumber.text);
    }
}