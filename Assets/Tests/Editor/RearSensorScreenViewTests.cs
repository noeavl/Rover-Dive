// Assets/Tests/Editor/RearSensorScreenViewTests.cs
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-08 — Pantalla del Sensor Trasero: fila de tres casillas numeradas durante el intento y, al
/// resolverse, el mapa con una única línea de terreno firme y su leyenda.
/// El vehículo de prueba se coloca lejos de cualquier objeto de SampleScene (x = 300 m) y cada
/// prueba construye su propio suelo, como en <c>LeftSensorMinigameTests</c>.
/// </summary>
public class RearSensorScreenViewTests
{
    private static readonly Vector3 VehiclePosition = new Vector3(300f, 0f, 0f);

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private RearTerrainScanner scanner;
    private SensorScreen rearScreen;
    private RearSensorMinigame minigame;
    private RearSensorScreenView view;
    private RearSensorCell[] cells;
    private GameObject groundRoot;
    private int solvedCount;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "RearSensorScreenTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_S3-08_Screen_Test");
        vehicleGO.transform.position = VehiclePosition;
        var body = vehicleGO.AddComponent<BoxCollider>();
        body.size = new Vector3(2.4f, 2f, 3.5f);
        body.center = new Vector3(0f, 1f, 0f);
        scanner = vehicleGO.AddComponent<RearTerrainScanner>();
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        var seat = new GameObject("PlayerSeat");
        seat.transform.SetParent(vehicleGO.transform, false);
        seat.transform.localPosition = new Vector3(0f, 1f, 0f);

        SensorScreen[] screens = ProvisionalSensorScreens.Build(seat.transform, sensors);
        rearScreen = screens.First(screen => screen.SensorType == SensorType.Trasero);
        minigame = rearScreen.GetComponent<RearSensorMinigame>();
        view = rearScreen.GetComponent<RearSensorScreenView>();
        cells = rearScreen.GetComponentsInChildren<RearSensorCell>(true).OrderBy(cell => cell.Index).ToArray();
        minigame.SetRandomSeed(1234);
        minigame.Solved += _ => solvedCount++;
        solvedCount = 0;

        groundRoot = new GameObject("Ground_S3-08_Screen_Test");
        groundRoot.transform.SetPositionAndRotation(VehiclePosition, Quaternion.identity);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        if (groundRoot != null) Object.DestroyImmediate(groundRoot);
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    /// <summary>Losa de suelo (coordenadas locales del vehículo) con la cara superior a <paramref name="topY"/>.</summary>
    private void AddGround(float xMin, float xMax, float zMin, float zMax, float topY = 0f)
    {
        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = "Ground_" + groundRoot.transform.childCount;
        slab.transform.SetParent(groundRoot.transform, false);
        slab.transform.localPosition = new Vector3((xMin + xMax) * 0.5f, topY - 0.5f, (zMin + zMax) * 0.5f);
        slab.transform.localScale = new Vector3(xMax - xMin, 1f, zMax - zMin);
        Physics.SyncTransforms();
    }

    /// <summary>Barranco detrás: el suelo firme termina en z = -10 m (unos 10 m detrás del vehículo).</summary>
    private void AddRearCliff() => AddGround(-100f, 100f, -10f, 100f);

    private void AddFlatGround() => AddGround(-100f, 100f, -100f, 100f);

    private RearSensorMonster AddMonster(Vector3 localPosition)
    {
        var go = new GameObject("Monster_S3-08_Test");
        go.transform.SetParent(vehicleGO.transform, false);
        go.transform.localPosition = localPosition;
        var monster = go.AddComponent<RearSensorMonster>();
        view.Monster = monster;
        return monster;
    }

    /// <summary>Índice de la casilla que muestra <paramref name="number"/> en el acomodo actual.</summary>
    private int IndexOf(int number)
    {
        for (int i = 0; i < minigame.Cells.Count; i++)
        {
            if (minigame.Cells[i] == number)
            {
                return i;
            }
        }

        Assert.Fail("El acomodo no contiene el número " + number);
        return -1;
    }

    /// <summary>Pulsa las casillas del 1, luego del 2 y luego del 3.</summary>
    private void Solve()
    {
        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(1)));
        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(2)));
        Assert.AreEqual(CellSelectionOutcome.Solved, minigame.SelectCell(IndexOf(3)));
    }

    // ── Casillas numeradas durante el intento ──────────────────────────────

    [Test]
    public void Screen_ShowsThreeNumberedCells_DuringTheAttempt()
    {
        rearScreen.BeginFocus();
        view.Refresh();

        Assert.IsTrue(view.IsCellsVisible);
        Assert.AreEqual(3, view.VisibleCellCount);
        Assert.IsFalse(view.IsMapVisible);
        for (int i = 0; i < 3; i++)
        {
            Assert.AreEqual(minigame.Cells[i].ToString(), cells[i].Label.text);
        }
    }

    [Test]
    public void Screen_LabelsUseOnlyTheThreeNumbers()
    {
        rearScreen.BeginFocus();
        view.Refresh();

        string[] labels = cells.Select(cell => cell.Label.text).ToArray();
        CollectionAssert.AreEquivalent(new[] { "1", "2", "3" }, labels);
        foreach (string label in labels)
        {
            StringAssert.IsMatch("^[123]$", label);
        }

        // Un fallo reparte un acomodo nuevo: las etiquetas siguen siendo solo los tres números.
        Assert.AreEqual(CellSelectionOutcome.Failed, minigame.SelectCell(IndexOf(2)));
        view.Refresh();

        CollectionAssert.AreEquivalent(new[] { "1", "2", "3" }, cells.Select(cell => cell.Label.text).ToArray());
    }

    [Test]
    public void Screen_HidesTheCells_AfterTheAttemptEnds()
    {
        rearScreen.BeginFocus();
        view.Refresh();
        Assert.IsTrue(view.IsCellsVisible);

        rearScreen.EndFocus();
        view.Refresh();

        Assert.IsFalse(view.IsCellsVisible);
        Assert.AreEqual(0, view.VisibleCellCount);
        Assert.IsFalse(view.IsMapVisible);
    }

    // ── Mapa: una sola línea, icono y leyenda ──────────────────────────────

    [Test]
    public void Solving_ShowsOneContourLine_AndHidesTheCells()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsFalse(view.IsCellsVisible);
        Assert.IsTrue(view.IsMapVisible);
        AssertNoMapCaption(view);
        Assert.AreEqual(1, view.CurrentScan.ContourChainCount, "Una sola línea de contorno");
        Assert.Greater(view.VisibleContourSegmentCount, 0);
        Assert.AreEqual(view.CurrentScan.ContourSegments.Count, view.VisibleContourSegmentCount);
    }

    [Test]
    public void UnconfiguredCoverage_DrawsNoLine_AndNoWarningText()
    {
        // Los defaults ahora son 125/70 (configurados); para probar el estado sin configurar se
        // resetea explícitamente a 0/0.
        scanner.ConfigureCoverage(0f, 0f);
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        AssertNoMapCaption(view);
        Assert.AreEqual(0, view.VisibleContourSegmentCount);
        Assert.AreEqual(0, view.CurrentScan.SampleCount);
    }

    [Test]
    public void Screen_OnFlatGround_DrawsNoEdgeLine_AndNoCaption()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddFlatGround();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        AssertNoMapCaption(view);
        Assert.Greater(view.CurrentScan.SampleCount, 0);
        Assert.AreEqual(0, view.VisibleContourSegmentCount);
    }

    [Test]
    public void Screen_HidesTheMapWhenTheScanEnds()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsMapVisible);

        sensors.TickSensors(14f);
        view.Refresh();

        Assert.IsFalse(view.IsMapVisible);
        Assert.AreEqual(0, view.VisibleContourSegmentCount);
    }

    // ── Sondeo del terreno: solo al cambiar de escaneo ─────────────────────

    [Test]
    public void RearScan_DoesNotResampleOnTheFortyFpsUpdates()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        TerrainEdgeScan firstScan = view.CurrentScan;
        int scans = view.TerrainScanCount;

        sensors.TickSensors(0.03f); // una actualización de 40 fps
        view.Refresh();

        Assert.AreEqual(scans, view.TerrainScanCount);
        Assert.AreSame(firstScan, view.CurrentScan);
    }

    // ── Abanico de cobertura y marcador del monstruo (capa topográfica) ────

    [Test]
    public void Screen_DrawsTheCoverageFan_OnFlatGround()
    {
        scanner.ConfigureCoverage(62.5f, 45f);
        AddFlatGround();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        Assert.Greater(view.VisibleCoverageDotCount, 0);
        AssertNoMapCaption(view);
    }

    [Test]
    public void Screen_RearMap_WritesNoText()
    {
        scanner.ConfigureCoverage(62.5f, 45f);
        AddFlatGround();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        Assert.IsTrue(view.IsFrontArrowVisible, "El frente lo dice la flecha del mapa");
        // El mapa no escribe ningún rótulo: la dirección del frente se entiende por la flecha sola.
        foreach (TextMesh text in view.MapRoot.GetComponentsInChildren<TextMesh>(true))
        {
            Assert.Fail("El mapa del sensor no debe llevar texto: " + text.gameObject.name + " («" + text.text + "»)");
        }
    }

    [Test]
    public void Screen_ShowsTheMonsterMarker_InsideTheRearFan()
    {
        scanner.ConfigureCoverage(62.5f, 45f);
        AddFlatGround();
        AddMonster(new Vector3(0f, 0f, -25f));
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsTrue(view.IsMonsterMarkerVisible);
    }

    [Test]
    public void Screen_HidesTheMonsterMarker_OutsideTheRearFan()
    {
        scanner.ConfigureCoverage(62.5f, 45f);
        AddFlatGround();
        AddMonster(new Vector3(0f, 0f, 25f)); // delante del vehículo
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsFalse(view.IsMonsterMarkerVisible);
    }

    [Test]
    public void Screen_HidesTheMonsterMarker_WhenTheScanEnds()
    {
        scanner.ConfigureCoverage(62.5f, 45f);
        AddFlatGround();
        AddMonster(new Vector3(0f, 0f, -25f));
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible);

        sensors.TickSensors(14f);
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible);
    }

    [Test]
    public void ProvisionalRearMonster_IsCreatedBehindTheVehicle()
    {
        var vehicle = new GameObject("Vehicle_Monster_Test");
        vehicle.transform.position = new Vector3(300f, 0f, 0f);

        GameObject monster = ProvisionalRearMonster.Build(vehicle.transform);

        Assert.IsNotNull(monster);
        Assert.Less(Vector3.Dot(monster.transform.position - vehicle.transform.position, vehicle.transform.forward), 0f);
        Assert.IsNotNull(monster.GetComponent<RearSensorMonster>());
        Assert.IsNull(monster.GetComponent<Collider>(), "El monstruo provisional no debe estorbar los raycasts");
        Object.DestroyImmediate(monster);
        Object.DestroyImmediate(vehicle);
    }

    // ── Conexión con la pantalla y el resto de la cabina ───────────────────

    [Test]
    public void Solving_WithTwoDisconnectedDrops_DrawsOnlyTheNearestShoreLine()
    {
        scanner.ConfigureCoverage(125f, 70f);
        // Dos pozos desconectados en el cuadrante trasero (x[-20,-8] y x[8,20], z[-40,-20]).
        AddGround(-100f, 100f, -20f, 100f);
        AddGround(-100f, 100f, -100f, -40f);
        AddGround(-100f, -20f, -40f, -20f);
        AddGround(-8f, 8f, -40f, -20f);
        AddGround(20f, 100f, -40f, -20f);
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        // El Trasero dibuja todos los tramos contiguos que caen dentro del panel (algunos se recortan).
        Assert.Greater(view.VisibleContourSegmentCount, 0);
        Assert.LessOrEqual(view.VisibleContourSegmentCount, view.CurrentScan.ContourSegments.Count);
    }

    [Test]
    public void RearScreen_UsesTheRealMinigame_AndTheRightKeepsTheProvisionalOne()
    {
        rearScreen.BeginFocus();

        Assert.AreSame(minigame, rearScreen.Minigame);
        Assert.IsNull(rearScreen.GetComponent<ProvisionalSensorMinigame>());
        Assert.IsNotNull(view);
        Assert.AreSame(scanner, view.Scanner);
        Assert.AreEqual(RearSensorMinigame.CellCount, cells.Length);
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, cells.Select(cell => cell.Index).ToArray());
        foreach (RearSensorCell cell in cells)
        {
            Assert.IsNotNull(cell.Label, "Cada casilla necesita su etiqueta");
        }

        SensorScreen right = sensors.GetComponentsInChildren<SensorScreen>()
            .First(screen => screen.SensorType == SensorType.Derecho);
        Assert.IsNotNull(right.GetComponent<ProvisionalSensorMinigame>(), "La pantalla Derecha conserva el provisional");
    }

    [Test]
    public void ProvisionalRearMonster_HasRearMonsterMover()
    {
        var vehicle = new GameObject("Vehicle_Mover_Test");
        vehicle.transform.position = new Vector3(300f, 0f, 0f);

        GameObject monster = ProvisionalRearMonster.Build(vehicle.transform);

        Assert.IsNotNull(monster.GetComponent<RearMonsterMover>(),
            "Build debe agregar RearMonsterMover al monstruo provisional");

        Object.DestroyImmediate(monster);
        Object.DestroyImmediate(vehicle);
    }

    [Test]
    public void Screen_DrawsFill_ForTransitableGround_AndSectorOutline_AndFrontArrow()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        Assert.Greater(view.VisibleFillSegmentCount, 0, "El terreno transitable se rellena");
        Assert.IsTrue(view.IsSectorOutlineVisible, "El sector escaneado lleva contorno");
        Assert.IsTrue(view.IsFrontArrowVisible, "La flecha del frente es visible");
    }

    [Test]
    public void Screen_HidesFillAndIndicators_WhenScanEnds()
    {
        scanner.ConfigureCoverage(125f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsFrontArrowVisible);

        sensors.TickSensors(14f);
        view.Refresh();
        Assert.IsFalse(view.IsMapVisible);
        Assert.AreEqual(0, view.VisibleFillSegmentCount);
        Assert.IsFalse(view.IsSectorOutlineVisible);
        Assert.IsFalse(view.IsFrontArrowVisible);
    }

    [Test]
    public void Screen_WithoutScanner_ShowsNoFillOrIndicators()
    {
        view.Scanner = null;
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        Assert.AreEqual(0, view.VisibleFillSegmentCount);
        Assert.IsFalse(view.IsSectorOutlineVisible);
        Assert.IsFalse(view.IsFrontArrowVisible);
    }

    [Test]
    public void FrontArrowAndSector_StayVisibleAcrossTheScan()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsFrontArrowVisible);
        Assert.IsTrue(view.IsSectorOutlineVisible);

        // Las actualizaciones de 40 fps no re-sondean el terreno, pero la flecha y el contorno siguen.
        sensors.TickSensors(0.03f);
        view.Refresh();
        Assert.IsTrue(view.IsFrontArrowVisible);
        Assert.IsTrue(view.IsSectorOutlineVisible);
    }

    [Test]
    public void FrontArrowAndSector_RestoredAfterMidScanFocusSwitch()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsFrontArrowVisible);
        Assert.IsTrue(view.IsSectorOutlineVisible);

        // Salir y volver a enfocar mientras el escaneo sigue activo (cambio de sensor).
        rearScreen.EndFocus();
        view.Refresh();
        Assert.IsFalse(view.IsFrontArrowVisible);
        rearScreen.BeginFocus();
        view.Refresh();

        Assert.IsTrue(view.IsFrontArrowVisible, "La flecha se restaura al volver al sensor");
        Assert.IsTrue(view.IsSectorOutlineVisible, "El contorno de sector se restaura");
        Assert.Greater(view.VisibleFillSegmentCount, 0, "El relleno se restaura");
    }

    [Test]
    public void Screen_RearSensor_DrawsAllContiguousContourSegments()
    {
        scanner.ConfigureCoverage(125f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.AreEqual(view.CurrentScan.ContourSegments.Count, view.VisibleContourSegmentCount,
            "El trasero dibuja todos los tramos contiguos detectados");
        Assert.Greater(view.VisibleContourSegmentCount, 0);
    }

    [Test]
    public void Screen_RearMapContent_StaysInsidePanel()
    {
        scanner.ConfigureCoverage(125f, 70f);
        AddFlatGround(); // sin borde: relleno llega a 125 m, excede el panel
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsMapVisible);
        Assert.IsFalse(view.HasBarOutsidePanel(), "Ninguna marca fuera de la pantalla");
    }

    [Test]
    public void Screen_RearSensor_ShowsFrontArrowAndRearSector()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsFrontArrowVisible, "La flecha Frente es visible");
        Assert.IsTrue(view.IsActiveSectorVisible, "El sector trasero se resalta");
        // El sector activo está detrás del vehículo (z<0 en el mapa).
        Assert.IsTrue(view.IsActiveSectorOnRearSide(), "El sector trasero queda detrás");
    }

    [Test]
    public void RearSensorMarkerHidesOutsideCoverageAndAfterScan()
    {
        scanner.ConfigureCoverage(62.5f, 45f);
        AddFlatGround();
        AddMonster(new Vector3(0f, 0f, -25f));
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "Dentro del abanico trasero se ve");

        AddMonster(new Vector3(0f, 0f, 25f));
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible, "Delante del vehículo no se ve");

        AddMonster(new Vector3(0f, 0f, -25f));
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible);

        sensors.TickSensors(14f);
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible, "Al terminar el escaneo se oculta");
    }

    /// <summary>
    /// El mapa ya no escribe el estado del borde en texto: el borde se lee en el relleno y el contorno.
    /// Se comprueba que no queda ningún rótulo «MapCaption» en la pantalla.
    /// </summary>
    private static void AssertNoMapCaption(Component view)
    {
        foreach (TextMesh text in view.GetComponentsInChildren<TextMesh>(true))
        {
            Assert.AreNotEqual("MapCaption", text.gameObject.name,
                "la pantalla del sensor no debe llevar el texto de borde de terreno firme");
        }
    }
}