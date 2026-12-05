// Assets/Tests/Editor/RearSensorScreenViewTests.cs
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-08 — Pantalla del Sensor Trasero: la fila de tres casillas numeradas vive en su grupo propio,
/// centrado en el display, y es lo único visible durante el intento; al resolverse y arrancar el
/// escaneo las casillas se apagan enteras y aparece el mapa, centrado, con el relleno del terreno
/// transitable y (si cae dentro) el marcador del monstruo. Sin texto salvo la etiqueta de estado.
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

    /// <summary>True si el grupo cuelga por delante de la cara del display (mayor z local, hacia el jugador).</summary>
    private void AssertInFrontOfDisplay(Transform group)
    {
        Transform display = rearScreen.transform.Find("Display");
        Assert.IsNotNull(display, "La pantalla necesita su display");
        Assert.Greater(group.localPosition.z, display.localPosition.z,
            group.name + " debe quedar delante del display (mayor z local), no detrás");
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

        // Las tres casillas van centradas en el display y por delante de su cara, a la misma
        // profundidad que el mapa (si no, quedarían detrás y la pantalla se vería negra).
        Assert.AreEqual(0f, view.CellsRoot.transform.localPosition.x, 1e-4f, "El grupo de casillas va centrado");
        Assert.AreEqual(0f, view.CellsRoot.transform.localPosition.y, 1e-4f);
        AssertInFrontOfDisplay(view.CellsRoot.transform);
        AssertInFrontOfDisplay(view.MapRoot.transform);
        Assert.AreEqual(view.MapRoot.transform.localPosition.z, view.CellsRoot.transform.localPosition.z, 1e-4f,
            "Las casillas van a la misma profundidad que el mapa");
        foreach (RearSensorCell cell in cells)
        {
            Assert.AreEqual(0f, cell.transform.localPosition.y, 1e-4f, "Cada casilla va centrada en vertical");
        }
    }

    [Test]
    public void Solving_HidesTheCells_AndShowsOnlyTheCenteredMap()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsFalse(view.IsCellsVisible, "Durante el escaneo las casillas se apagan enteras");
        Assert.AreEqual(0, view.VisibleCellCount);
        Assert.IsTrue(view.IsMapVisible, "Durante el escaneo solo se ve el mapa");
        Assert.AreEqual(0f, view.MapRoot.transform.localPosition.x, 1e-4f, "El mapa va centrado en el display");
        Assert.AreEqual(0f, view.MapRoot.transform.localPosition.y, 1e-4f);
        Assert.AreEqual(0f, view.MapVehiclePosition.x, 1e-4f, "El vehículo va en el centro del mapa");
        Assert.AreEqual(0f, view.MapVehiclePosition.y, 1e-4f);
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

    // ── Mapa: relleno del terreno firme, icono y monstruo ──────────────────

    [Test]
    public void Solving_ShowsTheMapAndHidesTheCells()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsFalse(view.IsCellsVisible);
        Assert.IsTrue(view.IsMapVisible);
        AssertNoMapCaption(view);
        // El Trasero dibuja la línea amarilla del borde que tocó cada rayo: un tramo por par de muestras
        // vecinas con borde en ambos extremos (aquí, el borde a 10 m detrás del vehículo).
        TerrainEdgeScan scan = view.CurrentScan;
        Assert.AreEqual(scan.ContourSegments.Count, view.VisibleContourSegmentCount,
            "El abanico trasero deja su línea amarilla en el borde");
        Assert.Greater(scan.SampleCount, 0);
        for (int i = 0; i < scan.SampleCount; i++)
        {
            if (!scan.IsTransitableAt(i))
            {
                continue;
            }

            Assert.AreEqual(scan.GetFillRadius(i), view.VisibleFillRadius(i), 0.01f,
                "El rayo se queda en el borde detectado");
        }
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
        Assert.AreEqual(0, view.VisibleContourSegmentCount, "Sin cobertura no se sondea: sin borde, sin línea");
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
        Assert.AreEqual(0, view.VisibleContourSegmentCount, "En terreno plano el rayo llega al alcance: sin amarillo");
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
        Assert.AreEqual(0, view.VisibleContourSegmentCount, "Apagado el mapa, la línea también se apaga");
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
        // La curva compartida 50/16 (la que usa el Izquierdo): 16 m justo atrás y ≈35 m en el borde
        // del abanico; con el mapa centrado en el display, el abanico completo cabe y deja sus puntos
        // de cobertura a la vista.
        scanner.ConfigureCoverage(50f, 16f, 70f);
        AddFlatGround();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        Assert.Greater(view.VisibleCoverageDotCount, 0);
        AssertNoMapCaption(view);
    }

    [Test]
    public void Screen_RearMap_MarksTheVehicleAndWritesNoText()
    {
        scanner.ConfigureCoverage(62.5f, 45f);
        AddFlatGround();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        // La única marca del mapa es el icono del vehículo: ni rótulos ni flechas de por medio.
        Assert.IsNotNull(view.MapRoot.transform.Find("VehicleIcon"), "El mapa marca el vehículo con su icono");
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

        Assert.IsTrue(view.IsMonsterMarkerVisible, "Dentro del área escaneada se marca");
        Transform marker = view.MonsterMarker;
        Assert.AreSame(view.MapRoot.transform, marker.parent, "El punto cuelga del mapa");
        AssertMonsterDot(marker);
        AssertMonsterDotSize(marker);

        // Posición real: el punto cae donde el monstruo está, 25 m detrás del icono del vehículo.
        Vector2 expected = SensorMapView.MapPoint(view.MapVehiclePosition, view.MapScale, new Vector2(0f, -25f));
        Assert.AreEqual(expected.x, marker.localPosition.x, 1e-4f, "x real del monstruo en el mapa");
        Assert.AreEqual(expected.y, marker.localPosition.y, 1e-4f, "y real del monstruo en el mapa");
        var delta = new Vector2(marker.localPosition.x, marker.localPosition.y) - view.MapVehiclePosition;
        Assert.AreEqual(180f, Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg, 0.01f, "Queda detrás del icono");
        Assert.AreEqual(25f * view.MapScale, delta.magnitude, 1e-3f, "A 25 m de terreno del icono");
    }

    [Test]
    public void Screen_HidesTheMonsterMarker_WhenOutsideTheRearFan()
    {
        scanner.ConfigureCoverage(62.5f, 45f);
        AddFlatGround();
        AddMonster(new Vector3(0f, 0f, 25f)); // delante del vehículo: fuera del abanico trasero

        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsFalse(view.IsMonsterMarkerVisible, "Fuera de la cobertura se oculta");
    }

    [Test]
    public void Screen_HidesTheMonsterMarker_WithoutMonsterAndWhenTheMapIsOff()
    {
        scanner.ConfigureCoverage(62.5f, 45f);
        AddFlatGround();
        view.Monster = null; // la asignación vacía a propósito evita buscar un monstruo en la escena
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsMapVisible);
        Assert.IsFalse(view.IsMonsterMarkerVisible, "Sin monstruo no hay punto");

        RearSensorMonster monster = AddMonster(new Vector3(0f, 0f, -25f));
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "Con monstruo y mapa a la vista, el punto se ve");

        rearScreen.EndFocus();
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible, "Sin foco el mapa se apaga y el punto también");

        rearScreen.BeginFocus();
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "Al volver el foco, el mapa y el punto regresan");
        Assert.IsNotNull(monster);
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

    /// <summary>
    /// Con la curva 50/16 y el abanico de 70° el mapa cabe entero en el panel: el área escaneable
    /// llega a la curva real (≈35,13 m en el borde) y ninguna marca se sale del recorte.
    /// </summary>
    [Test]
    public void Screen_RearMap_WithTheLeftCurve_StaysInsideThePanel()
    {
        scanner.ConfigureCoverage(50f, 16f, 70f);
        AddFlatGround();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsTrue(view.IsScanAreaVisible);
        Assert.AreEqual(35.13f, view.CoverageAreaMaxRadius, 0.3f);
        Assert.AreEqual(140f, view.CoverageAreaAngularSpan, 0.5f);
        Assert.IsFalse(view.HasBarOutsidePanel(), "Ninguna marca fuera del panel");
        Assert.IsTrue(view.IsActiveSectorOnRearSide());
    }

    /// <summary>
    /// Dos pozos desconectados dentro del abanico nuevo (x[-20,-8] y x[8,20], z[-16,-6]): la costa
    /// se lee en el relleno de cada rayo y el terreno tiene dos cadenas de contorno.
    /// </summary>
    [Test]
    public void Screen_WithTwoDisconnectedDrops_DrawsBothShoreChains()
    {
        // Dos pozos desconectados dentro del abanico nuevo (x[-20,-8] y x[8,20], z[-16,-6]).
        scanner.ConfigureCoverage(50f, 16f, 70f);
        AddGround(-100f, 100f, -6f, 100f);
        AddGround(-100f, 100f, -100f, -16f);
        AddGround(-100f, -20f, -16f, -6f);
        AddGround(-8f, 8f, -16f, -6f);
        AddGround(20f, 100f, -16f, -6f);
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.AreEqual(2, view.CurrentScan.ContourChainCount, "El terreno tiene dos caídas separadas");
        Assert.Greater(view.VisibleFillSegmentCount, 0);
        for (int i = 0; i < view.CurrentScan.SampleCount; i++)
        {
            if (view.CurrentScan.IsTransitableAt(i))
            {
                Assert.AreEqual(view.CurrentScan.GetFillRadius(i), view.VisibleFillRadius(i), 0.01f);
            }
        }
    }

    [Test]
    public void RearScreen_UsesTheRealMinigame_AndTheRightUsesTheMemoryGame()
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
        Assert.IsNotNull(right.GetComponent<RightSensorMinigame>(), "La pantalla Derecha usa el minijuego de memoria");
        Assert.IsNotNull(right.GetComponent<RightSensorScreenView>(), "La pantalla Derecha usa su vista de mapa");
        Assert.IsNull(right.GetComponent<ProvisionalSensorMinigame>());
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
    public void Screen_DrawsFill_ForTransitableGround_AndSectorOutline()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        Assert.Greater(view.VisibleFillSegmentCount, 0, "El terreno transitable se rellena");
        Assert.IsTrue(view.IsSectorOutlineVisible, "El sector escaneado lleva contorno");
    }

    [Test]
    public void Screen_RearMap_PaintsTheScanAreaForTheWholeFan()
    {
        scanner.ConfigureCoverage(50f, 16f, 70f);
        AddFlatGround(); // sin borde: el área pintada llega a la curva real en el borde del abanico
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsTrue(view.IsScanAreaVisible, "El área que se puede escanear va pintada en el mapa");
        Assert.AreEqual(view.CurrentScan.SampleCount, view.CoverageAreaSampleCount, "El área cubre todas las muestras");
        MeshFilter area = view.MapRoot.transform.Find("ScanArea").GetComponent<MeshFilter>();
        Assert.IsNotNull(area, "La malla del área cuelga del mapa");
        Assert.AreEqual(view.CurrentScan.SampleCount * 2, area.sharedMesh.vertexCount,
            "Dos vértices por muestra: borde interior y borde exterior");
        // Tinte translúcido: no debe volver a ser un bloque verde opaco sobre la pantalla.
        Assert.Less(area.GetComponent<Renderer>().sharedMaterial.GetColor("_BaseColor").a, 1f,
            "El área del escaneo va translúcida");
        Assert.AreEqual(35.13f, view.CoverageAreaMaxRadius, 0.3f,
            "El área llega a la curva real en el borde del abanico trasero");
        Assert.AreEqual(scanner.InnerRadius, view.CoverageAreaMinRadius, 0.01f,
            "El área arranca en la carrocería, no en el centro del vehículo");
        Assert.AreEqual(2f * scanner.CoverageHalfAngle, view.CoverageAreaAngularSpan, 0.5f,
            "El área cubre el abanico trasero completo");
    }

    [Test]
    public void Screen_HidesFillAndIndicators_WhenScanEnds()
    {
        scanner.ConfigureCoverage(50f, 16f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsSectorOutlineVisible);
        Assert.IsTrue(view.IsScanAreaVisible);

        sensors.TickSensors(14f);
        view.Refresh();
        Assert.IsFalse(view.IsMapVisible);
        Assert.AreEqual(0, view.VisibleFillSegmentCount);
        Assert.IsFalse(view.IsSectorOutlineVisible);
        Assert.IsFalse(view.IsScanAreaVisible);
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
        Assert.IsFalse(view.IsScanAreaVisible, "Sin escáner no hay área que pintar");
    }

    [Test]
    public void SectorOutline_StaysVisibleAcrossTheScan()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsSectorOutlineVisible);

        // Las actualizaciones de 40 fps no re-sondean el terreno, pero el contorno sigue.
        sensors.TickSensors(0.03f);
        view.Refresh();
        Assert.IsTrue(view.IsSectorOutlineVisible);
    }

    [Test]
    public void SectorOutline_RestoredAfterMidScanFocusSwitch()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsSectorOutlineVisible);
        int drawn = view.CurrentScan.ContourSegments.Count;
        Assert.Greater(drawn, 0);
        Assert.AreEqual(drawn, view.VisibleContourSegmentCount, "La línea del borde se ve al empezar el escaneo");

        // Salir y volver a enfocar mientras el escaneo sigue activo (cambio de sensor).
        rearScreen.EndFocus();
        view.Refresh();
        Assert.IsFalse(view.IsMapVisible, "Sin foco el mapa se apaga");
        // Perder el foco limpia el parpadeo: la línea no puede quedar colgada apagada al volver.
        Assert.IsFalse(view.IsContourBlinking, "Sin foco no queda ningún parpadeo pendiente");
        rearScreen.BeginFocus();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible, "El mapa se restaura al volver al sensor");
        Assert.IsTrue(view.IsSectorOutlineVisible, "El contorno de sector se restaura");
        Assert.Greater(view.VisibleFillSegmentCount, 0, "El relleno se restaura");
        Assert.AreEqual(view.CurrentScan.ContourSegments.Count, view.VisibleContourSegmentCount,
            "La línea del borde vuelve encendida, sin parpadeo colgado");
    }

    [Test]
    public void Screen_RearSensor_DrawsTheYellowContourAtTheEdge()
    {
        scanner.ConfigureCoverage(50f, 16f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        // El Trasero dibuja el relleno y la línea amarilla del borde que tocó cada rayo.
        Assert.AreEqual(view.CurrentScan.ContourSegments.Count, view.VisibleContourSegmentCount,
            "El abanico trasero deja su línea amarilla");
        Assert.Greater(view.VisibleFillSegmentCount, 0, "El terreno transitable se rellena");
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
    public void Screen_RearSensor_ShowsTheRearSector()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsActiveSectorVisible, "El sector trasero se resalta");
        // El sector activo está detrás del vehículo (z<0 en el mapa).
        Assert.IsTrue(view.IsActiveSectorOnRearSide(), "El sector trasero queda detrás");
    }

    [Test]
    public void RearSensorMarker_FollowsTheMonsterEachFrame_AndHidesAfterTheScan()
    {
        // Contrato nuevo del punto azul: sigue al monstruo cada cuadro sin volver a sondear el terreno
        // y, cuando el monstruo sale del abanico, se queda pegado al borde en su dirección en vez de
        // desaparecer. Al terminar el escaneo se oculta.
        scanner.ConfigureCoverage(62.5f, 45f);
        AddFlatGround();
        RearSensorMonster monster = AddMonster(new Vector3(0f, 0f, -25f));
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        int scans = view.TerrainScanCount;
        Assert.IsTrue(view.IsMonsterMarkerVisible, "Dentro del abanico trasero se ve");

        monster.transform.localPosition = new Vector3(0f, 0f, 25f);
        view.Refresh();
        Assert.AreEqual(scans, view.TerrainScanCount, "El punto sigue al monstruo sin volver a sondear");
        Assert.IsFalse(view.IsMonsterMarkerVisible, "Fuera del abanico se oculta");

        monster.transform.localPosition = new Vector3(0f, 0f, -25f);
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "al volver al abanico reaparece");

        sensors.TickSensors(14f);
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible, "Al terminar el escaneo se oculta");
    }

    [Test]
    public void MonsterMarker_BeyondTheEffectiveRange_IsHidden()
    {
        scanner.ConfigureCoverage(62.5f, 45f);
        AddFlatGround();
        AddMonster(new Vector3(0f, 0f, -70f));
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible, "más allá del alcance efectivo no se marca");
    }

    [Test]
    public void MonsterMarker_ReentersDuringTheSameScan()
    {
        scanner.ConfigureCoverage(62.5f, 45f);
        AddFlatGround();
        RearSensorMonster monster = AddMonster(new Vector3(0f, 0f, -25f));
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible);

        monster.transform.localPosition = new Vector3(0f, 0f, 25f);
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible);

        monster.transform.localPosition = new Vector3(0f, 0f, -25f);
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "reaparece sin un nuevo escaneo");
    }

    [Test]
    public void MonsterMarker_FollowsTheRoverRotation()
    {
        scanner.ConfigureCoverage(62.5f, 45f);
        AddFlatGround();
        var go = new GameObject("Monster_World_Test");
        go.transform.position = vehicleGO.transform.position - vehicleGO.transform.forward * 25f;
        var monster = go.AddComponent<RearSensorMonster>();
        view.Monster = monster;
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "el monstruo está detrás del rover");

        vehicleGO.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        Physics.SyncTransforms();
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible, "el monstruo queda delante, fuera del abanico");

        vehicleGO.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "al girar de vuelta reaparece");
        Object.DestroyImmediate(go);
    }

    [Test]
    public void LeavingTheScreenDoesNotExtendTheScan()
    {
        scanner.ConfigureCoverage(62.5f, 45f);
        AddFlatGround();
        AddMonster(new Vector3(0f, 0f, -25f));
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible);
        float total = sensors.RearSensor.TotalScanDuration;

        rearScreen.EndFocus();
        sensors.TickSensors(5f);
        Assert.AreEqual(total, sensors.RearSensor.TotalScanDuration, "alejarse no cambia la duración");
        Assert.IsTrue(sensors.RearSensor.IsScanActive);

        rearScreen.BeginFocus();
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "al volver refleja la detección vigente");
    }

    [Test]
    public void MonsterMarker_AppearsWhenMonsterSpawnsAfterTheFirstRefresh()
    {
        AddFlatGround();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible);

        var go = new GameObject("Monster_World_Test");
        go.transform.SetParent(vehicleGO.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, -25f);
        go.AddComponent<RearSensorMonster>();
        // No se asigna view.Monster: la vista debe encontrarlo en la escena.

        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "el marcador aparece al reintentar la búsqueda");
        Object.DestroyImmediate(go);
    }

    /// <summary>El punto del monstruo es azul, como el que ya dibujaba el Trasero.</summary>
    private static void AssertMonsterDot(Transform marker)
    {
        MeshRenderer renderer = marker.GetComponent<MeshRenderer>();
        Assert.IsNotNull(renderer, "El punto del monstruo necesita su renderer");
        Color color = renderer.sharedMaterial.HasProperty("_BaseColor")
            ? renderer.sharedMaterial.GetColor("_BaseColor")
            : renderer.sharedMaterial.color;
        Assert.Greater(color.b, 0.9f, "Azul");
        Assert.Less(color.r, 0.5f, "Azul, no blanco");
        Assert.Greater(color.b, color.g, "El azul domina al verde");
    }

    /// <summary>
    /// El punto mide <see cref="SensorMapView.MonsterMarkerDiameter"/> en pantalla: la malla del disco por
    /// su escala local. Vale igual para el disco construido en ejecución y para el que trae el Trasero.
    /// </summary>
    private static void AssertMonsterDotSize(Transform marker)
    {
        MeshFilter filter = marker.GetComponent<MeshFilter>();
        Assert.IsNotNull(filter, "El punto del monstruo necesita su malla");
        Assert.IsNotNull(filter.sharedMesh);
        Vector3 size = filter.sharedMesh.bounds.size;
        Vector3 scale = marker.localScale;
        Assert.AreEqual(SensorMapView.MonsterMarkerDiameter, size.x * scale.x, 1e-3f, "Punto de 2 cm de diámetro");
        Assert.AreEqual(SensorMapView.MonsterMarkerDiameter, size.y * scale.y, 1e-3f);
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

    // ── Triángulo blanco de la meta ───────────────────────────────────────

    /// <summary>Meta de prueba en el mundo; cada prueba la destruye al terminar.</summary>
    private static GoalBeacon AddGoal(Vector3 worldPosition)
    {
        var goalGO = new GameObject("Goal_Test_Rear");
        goalGO.transform.SetPositionAndRotation(worldPosition, Quaternion.identity);
        return goalGO.AddComponent<GoalBeacon>();
    }

    [Test]
    public void GoalMarker_IsAWhiteTriangleOnTheRearEdge_PointingAtTheGoal()
    {
        scanner.ConfigureCoverage(50f, 50f, 70f);
        AddFlatGround();
        GoalBeacon goal = AddGoal(VehiclePosition + new Vector3(0f, 0f, -30f));
        view.Goal = goal;

        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        Assert.IsTrue(view.IsGoalMarkerVisible, "Con meta y mapa a la vista, el triángulo se ve");
        Transform marker = view.GoalMarker;
        Assert.IsNotNull(marker, "El marcador se construye en ejecución");
        Assert.AreSame(view.MapRoot.transform, marker.parent, "El marcador cuelga del mapa");

        // El mapa vive por delante del display: si el marcador quedara detrás, el panel lo taparía.
        Transform display = rearScreen.transform.Find("Display");
        Assert.IsNotNull(display, "La pantalla necesita su display");
        // Se mide sobre el eje de la PANTALLA (el display es una pieza girada: su «adelante» no apunta
        // a la cabina). El mapa y el marcador deben quedar más adelante que la cara del display.
        Transform screenTransform = rearScreen.transform;
        float displayAlong = Vector3.Dot(display.position - screenTransform.position, screenTransform.forward);
        float markerAlong = Vector3.Dot(marker.position - screenTransform.position, screenTransform.forward);
        Assert.Greater(markerAlong, displayAlong,
            "El marcador va por delante del display, no detrás");
        // Y tiene que mirar a la cámara: el mapa lleva su +z hacia la pared, así que la cara
        // visible es la −z. Con el orden de triángulos directo quedaba de espaldas y se cullaba.
        Assert.Less(marker.GetComponent<MeshFilter>().sharedMesh.normals[0].z, 0f,
            "La cara del marcador mira al jugador, no a la pared");

        // Malla de tres vértices y material blanco copiado de las barras del mapa.
        MeshFilter filter = marker.GetComponent<MeshFilter>();
        Assert.IsNotNull(filter, "El marcador necesita su malla");
        Assert.IsNotNull(filter.sharedMesh);
        Assert.AreEqual(3, filter.sharedMesh.vertexCount, "Un triángulo: tres vértices");
        MeshRenderer renderer = marker.GetComponent<MeshRenderer>();
        Assert.IsNotNull(renderer, "El marcador necesita su renderer");
        Color color = renderer.sharedMaterial.HasProperty("_BaseColor")
            ? renderer.sharedMaterial.GetColor("_BaseColor")
            : renderer.sharedMaterial.color;
        Assert.Greater(color.r, 0.9f, "Blanco");
        Assert.Greater(color.g, 0.9f, "Blanco");
        Assert.Greater(color.b, 0.9f, "Blanco");

        // Dentro del panel, del lado de la meta (detrás del vehículo) y pegado al borde.
        Rect bounds = view.MapBounds;
        Vector3 p = marker.localPosition;
        Assert.IsTrue(bounds.Contains(new Vector2(p.x, p.y)), "Nunca fuera del rectángulo del mapa");
        Assert.Less(p.y, view.MapVehiclePosition.y, "El triángulo queda del lado de la meta (atrás)");
        Assert.AreEqual(bounds.yMin + SensorMapView.GoalMarkerRadius, p.y, 1e-3f, "Pegado al borde trasero");

        // Girado para apuntar hacia la meta: su punta (+Y local) mira hacia atrás.
        Vector3 tip = marker.localRotation * Vector3.up;
        Assert.Greater(Vector3.Dot(tip, Vector3.down), 0.99f, "Apunta a la meta");

        Object.DestroyImmediate(goal.gameObject);
    }

    [Test]
    public void GoalMarker_IsHiddenWithoutGoalAndDuringTheMinigame()
    {
        scanner.ConfigureCoverage(50f, 50f, 70f);
        AddFlatGround();

        // Sin meta no se dibuja (la asignación vacía evita buscar la de la escena).
        view.Goal = null;
        rearScreen.BeginFocus();
        view.Refresh();
        Assert.IsFalse(view.IsGoalMarkerVisible, "Sin meta no hay triángulo");
        Assert.IsTrue(view.IsCellsVisible, "El intento sigue en su pantalla de casillas");

        GoalBeacon goal = AddGoal(VehiclePosition + new Vector3(0f, 0f, -30f));
        view.Goal = goal;
        view.Refresh();
        Assert.IsFalse(view.IsGoalMarkerVisible, "Durante el minijuego tampoco se dibuja");

        Solve();
        view.Refresh();
        Assert.IsTrue(view.IsGoalMarkerVisible, "Al arrancar el escaneo aparece el mapa con el triángulo");

        rearScreen.EndFocus();
        view.Refresh();
        Assert.IsFalse(view.IsGoalMarkerVisible, "Sin foco, todo apagado");

        Object.DestroyImmediate(goal.gameObject);
    }
}