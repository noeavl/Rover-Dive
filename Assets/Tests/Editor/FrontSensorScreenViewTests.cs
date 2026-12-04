// Assets/Tests/Editor/FrontSensorScreenViewTests.cs
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Tarea 2 — Pantalla del Sensor Frente: la fila de seis figuras y los dos recuadros del minijuego
/// de clasificación, en su grupo propio (<c>FrontMinigame</c>) centrado en el display, lo único
/// visible mientras el intento está en curso. Al resolver, el minijuego desaparece y el escaneo
/// muestra solo el mapa topográfico del cono frontal, centrado en el display (Tarea 4). La pantalla
/// ya no dibuja el trazado de las orugas (tiras punteadas con X/✓): eso era del minijuego anterior.
/// El vehículo de prueba se coloca lejos de cualquier objeto de SampleScene (x = 300 m) y cada prueba
/// construye su propio suelo, como en <c>RearSensorScreenViewTests</c>.
/// </summary>
public class FrontSensorScreenViewTests
{
    private static readonly Vector3 VehiclePosition = new Vector3(300f, 0f, 0f);

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private VehiclePowerController power;
    private FrontTerrainScanner scanner;
    private SensorScreen frontScreen;
    private ShapeClassificationMinigame minigame;
    private FrontSensorScreenView view;
    private GameObject groundRoot;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "FrontSensorScreenTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_Tarea2_Screen_Test");
        vehicleGO.transform.position = VehiclePosition;
        var body = vehicleGO.AddComponent<BoxCollider>();
        body.size = new Vector3(2.4f, 2f, 3.5f);
        body.center = new Vector3(0f, 1f, 0f);
        scanner = vehicleGO.AddComponent<FrontTerrainScanner>();
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        // El controlador de energía se monta en el vehículo ANTES de construir las pantallas: así la
        // búsqueda por padres de SensorScreen.PowerController acierta siempre y ninguna pantalla cae al
        // barrido de escena (FindFirstObjectByType), que en la corrida completa podía enganchar el
        // controlador de otra suite y dejar de ver el estado local. Pruebas herméticas por orden.
        power = vehicleGO.AddComponent<VehiclePowerController>();

        var seat = new GameObject("PlayerSeat");
        seat.transform.SetParent(vehicleGO.transform, false);
        seat.transform.localPosition = new Vector3(0f, 1f, 0f);

        SensorScreen[] screens = ProvisionalSensorScreens.Build(seat.transform, sensors);
        frontScreen = screens.First(screen => screen.SensorType == SensorType.Frente);
        minigame = frontScreen.GetComponent<ShapeClassificationMinigame>();
        view = frontScreen.GetComponent<FrontSensorScreenView>();

        groundRoot = new GameObject("Ground_Tarea2_Screen_Test");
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

    private void AddFlatGround() => AddGround(-100f, 100f, -100f, 100f);

    /// <summary>Destruye todas las losas de suelo para dejar el terreno a la medida de la prueba.</summary>
    private void ClearGround()
    {
        for (int i = groundRoot.transform.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(groundRoot.transform.GetChild(i).gameObject);
        }

        Physics.SyncTransforms();
    }

    /// <summary>Envía las seis figuras de abajo hacia arriba por su recuadro correcto.</summary>
    private void SolveMinigame()
    {
        for (int i = 0; i < ShapeClassificationMinigame.FigureCount; i++)
        {
            minigame.PressBox(minigame.CurrentShape);
        }
    }

    /// <summary>Comprueba que el objeto quede dentro del display, en el plano X/Y de la pantalla.</summary>
    private void AssertInsideDisplay(Renderer target)
    {
        Assert.IsNotNull(target, "El objeto debe tener renderer para medir su posición");

        Transform display = frontScreen.transform.Find("Display");
        Assert.IsNotNull(display, "La pantalla necesita su display");
        Vector3 center = display.localPosition;
        float halfWidth = display.localScale.x * 0.5f;
        float halfHeight = display.localScale.y * 0.5f;

        Bounds bounds = target.bounds;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(sx, sy, sz));
                    Vector3 local = frontScreen.transform.InverseTransformPoint(corner);
                    Assert.LessOrEqual(Mathf.Abs(local.x - center.x), halfWidth + 1e-4f,
                        target.gameObject.name + " se sale del display por la izquierda o la derecha");
                    Assert.LessOrEqual(Mathf.Abs(local.y - center.y), halfHeight + 1e-4f,
                        target.gameObject.name + " se sale del display por arriba o abajo");
                }
            }
        }
    }

    /// <summary>True si el grupo cuelga por delante de la cara del display (mayor z local, hacia el jugador).</summary>
    private void AssertInFrontOfDisplay(Transform group)
    {
        Transform display = frontScreen.transform.Find("Display");
        Assert.IsNotNull(display, "La pantalla necesita su display");
        Assert.Greater(group.localPosition.z, display.localPosition.z,
            group.name + " debe quedar delante del display (mayor z local), no detrás");
    }

    /// <summary>El mapa del escaneo va centrado en el display.</summary>
    private void AssertMapCentered()
    {
        Transform map = view.MapRoot.transform;
        Assert.AreEqual(0f, map.localPosition.x, 1e-4f, "El mapa va centrado en el display (x)");
        Assert.AreEqual(0f, map.localPosition.y, 1e-4f, "El mapa va centrado en el display (y)");
    }

    /// <summary>La pantalla ya no puede llevar ningún resto del trazado de las orugas.</summary>
    private void AssertNoTraceArtifacts()
    {
        Assert.IsNull(frontScreen.transform.Find("FrontTrace"), "El panel de trazado ya no existe en el Frente");
        foreach (Transform child in frontScreen.GetComponentsInChildren<Transform>(true))
        {
            Assert.IsFalse(child.name.StartsWith("Dot_"),
                "No debe quedar ninguna tira de puntos del trazado: " + child.name);
            Assert.IsFalse(child.name.StartsWith("Mark_"),
                "No debe quedar ninguna marca X/✓ del trazado: " + child.name);
        }
    }

    // ── La pantalla del minijuego ──────────────────────────────────────────

    [Test]
    public void Screen_ShowsSixFiguresAndTwoClickableBoxes_WithoutDistanceText()
    {
        frontScreen.BeginFocus();
        view.Refresh();

        Assert.IsTrue(view.IsMinigameVisible, "El minijuego se ve mientras el intento está en curso");
        Assert.IsFalse(view.IsMapVisible, "El mapa no se ve fuera del escaneo");
        Assert.AreEqual(0f, view.MinigameRoot.transform.localPosition.x, 1e-4f, "El minijuego va centrado en el display");
        Assert.AreEqual(0f, view.MinigameRoot.transform.localPosition.y, 1e-4f);

        // Profundidad: el minijuego cuelga por delante del display, a la misma que el mapa.
        // Sin esto quedaría detrás de la cara del display y la pantalla se vería negra (regresión).
        AssertInFrontOfDisplay(view.MinigameRoot.transform);
        AssertInFrontOfDisplay(view.MapRoot.transform);
        Assert.AreEqual(view.MapRoot.transform.localPosition.z, view.MinigameRoot.transform.localPosition.z, 1e-4f,
            "El minijuego va a la misma profundidad que el mapa");
        Assert.AreEqual(ShapeClassificationMinigame.FigureCount, minigame.ShapeOrder.Count);
        Assert.AreEqual(ShapeClassificationMinigame.FigureCount, view.VisibleFigureCount);
        Assert.AreEqual(0, view.ActiveFigureSlot);

        foreach (ShapeBox box in minigame.Boxes)
        {
            Assert.IsNotNull(box.Collider, "Cada recuadro necesita collider para el clic");
            Assert.IsNotNull(box.Transform);
            Assert.IsTrue(view.IsBoxLit(box.Kind), "Los dos recuadros se iluminan mientras el intento está activo");
        }

        Assert.IsNull(frontScreen.transform.Find("FrontMinigame/Distance"), "La pantalla ya no tiene indicador de distancia");
        Assert.IsNull(frontScreen.transform.Find("FrontMinigame/HoldButton"), "La pantalla ya no tiene el botón sostenido");

        // El grupo va girado 180°, como en las pruebas de orugas: -X local queda a la izquierda del
        // jugador. «Cuadrados» se dibuja ahí, y las figuras y los dos recuadros caben en el display.
        Transform squareBox = minigame.GetBox(ShapeKind.Square).Transform;
        Transform triangleBox = minigame.GetBox(ShapeKind.Triangle).Transform;
        Assert.Less(squareBox.localPosition.x, 0f, "«Cuadrados» queda a la izquierda del jugador");
        Assert.Greater(triangleBox.localPosition.x, 0f, "«Triángulos» queda a la derecha del jugador");

        AssertInsideDisplay(squareBox.GetComponent<Renderer>());
        AssertInsideDisplay(triangleBox.GetComponent<Renderer>());
        for (int slot = 0; slot < ShapeClassificationMinigame.FigureCount; slot++)
        {
            string name = (minigame.GetShapeAt(slot) == ShapeKind.Square ? "Figure_Square_" : "Figure_Triangle_") + slot;
            Transform figure = frontScreen.transform.Find("FrontMinigame/" + name);
            Assert.IsNotNull(figure, name + " debe existir en el grupo del minijuego");
            foreach (Renderer renderer in figure.GetComponentsInChildren<Renderer>(true))
            {
                AssertInsideDisplay(renderer);
            }
        }
    }

    [Test]
    public void Screen_HasNoText_OnlyTheSensorStatusLabel()
    {
        frontScreen.BeginFocus();
        view.Refresh();

        // El único texto permitido en toda la pantalla es el estado del sensor (S5-20): los recuadros
        // se rotulan con glifos, no con palabras.
        TextMesh[] texts = frontScreen.GetComponentsInChildren<TextMesh>(true);
        Assert.AreEqual(1, texts.Length, "La pantalla solo debe llevar el texto del estado del sensor");
        Assert.AreEqual("Label", texts[0].gameObject.name, "El único texto es la etiqueta de estado");
    }

    [Test]
    public void Screen_DrawsEachSlotWithTheShapeOfTheOrder_FromTheBottomUp()
    {
        frontScreen.BeginFocus();
        view.Refresh();

        Assert.IsTrue(view.IsMinigameVisible);
        float previousY = float.NegativeInfinity;
        Transform first = null;
        Transform last = null;
        for (int slot = 0; slot < ShapeClassificationMinigame.FigureCount; slot++)
        {
            Assert.IsTrue(view.IsFigureVisible(slot), "Todas las figuras arrancan a la vista");
            Assert.AreEqual(minigame.GetShapeAt(slot), view.VisibleShapeAt(slot), "Posición " + slot);

            string name = (minigame.GetShapeAt(slot) == ShapeKind.Square ? "Figure_Square_" : "Figure_Triangle_") + slot;
            Transform figure = frontScreen.transform.Find("FrontMinigame/" + name);
            Assert.IsNotNull(figure, name + " debe existir en el grupo del minijuego");
            Assert.Greater(figure.localPosition.y, previousY, "La fila se dibuja de abajo hacia arriba");
            previousY = figure.localPosition.y;
            if (first == null) first = figure;
            last = figure;
        }

        // La fila queda centrada alrededor de y ≈ 0: la primera figura por debajo y la última por encima.
        Assert.Less(first.localPosition.y, 0f, "La primera figura queda bajo el centro");
        Assert.Greater(last.localPosition.y, 0f, "La última figura queda sobre el centro");
    }

    [Test]
    public void SendingAFigure_HidesItAndLightsTheNextOne()
    {
        frontScreen.BeginFocus();
        minigame.PressBox(minigame.CurrentShape);
        minigame.PressBox(minigame.CurrentShape);
        view.Refresh();

        Assert.IsFalse(view.IsFigureVisible(0), "La figura enviada se apaga");
        Assert.IsFalse(view.IsFigureVisible(1));
        Assert.AreEqual(4, view.VisibleFigureCount);
        Assert.AreEqual(2, view.ActiveFigureSlot);
        Assert.IsTrue(view.IsFigureVisible(2));
    }

    [Test]
    public void WrongBox_KeepsTheScreenUnsolved_AndStartsNoScan()
    {
        AddFlatGround();
        frontScreen.BeginFocus();

        ShapeKind wrong = minigame.CurrentShape == ShapeKind.Square ? ShapeKind.Triangle : ShapeKind.Square;
        Assert.AreEqual(ShapeSelectionOutcome.Failed, minigame.PressBox(wrong));
        view.Refresh();

        Assert.IsFalse(((FrontSensor)sensors.GetSensor(SensorType.Frente)).IsScanActive);
        Assert.IsTrue(view.IsMinigameVisible, "Sin escaneo se ve el minijuego");
        Assert.IsFalse(view.IsMapVisible);
    }

    [Test]
    public void Solving_StartsTheThreeSecondScanWithDistanceZero()
    {
        AddFlatGround();
        frontScreen.BeginFocus();

        SolveMinigame();

        var front = (FrontSensor)sensors.GetSensor(SensorType.Frente);
        Assert.IsTrue(front.IsScanActive);
        Assert.AreEqual(0f, front.LastDistanceRequested, 1e-3f, "El Frente ya no recibe distancia del minijuego");
        Assert.AreEqual(3f, front.TotalScanDuration, 1e-3f, "Lectura de 3 s (additionalDuration)");
    }

    [Test]
    public void ANewAttempt_AfterTheScan_RestoresTheSixFigures()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();
        Assert.IsTrue(view.IsMapVisible);

        sensors.TickSensors(3.1f);
        frontScreen.EndFocus();
        frontScreen.BeginFocus();
        view.Refresh();

        Assert.AreEqual(ShapeClassificationMinigame.FigureCount, view.VisibleFigureCount);
        Assert.IsTrue(view.IsMinigameVisible, "Vuelve el minijuego tras el escaneo");
        Assert.IsFalse(view.IsMapVisible, "El escaneo terminó: no se ve el mapa");
    }

    // ── Mapa del cono frontal (Tarea 4) ────────────────────────────────────

    [Test]
    public void Screen_ShowsOnlyTheMinigame_DuringTheAttempt()
    {
        frontScreen.BeginFocus();
        view.Refresh();

        Assert.IsTrue(view.IsMinigameVisible, "Fuera del escaneo solo se ve el minijuego");
        Assert.IsFalse(view.IsMapVisible, "El mapa se apaga entero fuera del escaneo");
        AssertNoTraceArtifacts();
    }

    [Test]
    public void Solving_HidesTheMinigame_AndShowsOnlyTheCenteredMap()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible, "Durante el escaneo se ve el mapa");
        Assert.IsFalse(view.IsMinigameVisible, "El minijuego desaparece durante el escaneo");
        Assert.AreEqual(0, view.VisibleFigureCount, "Las figuras se apagan con el minijuego");
        Assert.IsNotNull(view.CurrentScan);
        Assert.AreSame(scanner, view.Scanner);
        AssertMapCentered();
        AssertNoTraceArtifacts();
    }

    [Test]
    public void Screen_PaintsTheScanArea_ForTheFrontalWedge()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();

        Assert.IsTrue(view.IsScanAreaVisible);
        Assert.AreEqual(view.CurrentScan.SampleCount, view.CoverageAreaSampleCount);
        Assert.AreEqual(view.CurrentScan.SampleCount * 2,
            view.MapRoot.transform.Find("ScanArea").GetComponent<MeshFilter>().sharedMesh.vertexCount);
        Assert.AreEqual(50f, view.CoverageAreaMaxRadius, 0.01f, "El cono llega al alcance del Izquierdo");
        Assert.AreEqual(2.2f, view.CoverageAreaMinRadius, 0.01f);
        Assert.AreEqual(60f, view.CoverageAreaAngularSpan, 0.5f, "Solo el hueco frontal de ±30°");
    }

    [Test]
    public void Screen_DrawsFillAndSector_ForTheFrontalWedge()
    {
        // El escaneo se resuelve en terreno plano y el barranco se crea después, antes del primer
        // Refresh que sondea el mapa.
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        ClearGround();
        AddGround(-100f, 100f, -100f, 10f); // borde a 10 m delante
        view.Refresh();

        Assert.Greater(view.VisibleFillSegmentCount, 0);
        Assert.IsTrue(view.IsSectorOutlineVisible);
        Assert.AreEqual(view.CurrentScan.ContourSegments.Count, view.VisibleContourSegmentCount,
            "El borde del cono deja la línea amarilla: un tramo por par con borde en ambos extremos");
        Assert.IsFalse(view.HasBarOutsidePanel(), "Ninguna marca fuera del panel");
        for (int i = 0; i < view.CurrentScan.SampleCount; i++)
        {
            if (view.CurrentScan.IsTransitableAt(i))
            {
                Assert.AreEqual(view.CurrentScan.GetFillRadius(i), view.VisibleFillRadius(i), 0.01f);
            }
        }
    }

    [Test]
    public void Screen_OnFlatGround_FillsTheFullFiftyMetreReach()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();

        Assert.IsNotNull(view.CurrentScan);
        Assert.AreEqual(25, view.CurrentScan.SampleCount);
        Assert.AreEqual(25, view.VisibleFillSegmentCount, "Todas las muestras se rellenan");
        Assert.IsFalse(view.HasBarOutsidePanel(), "Ninguna marca fuera del panel");
        for (int i = 0; i < view.CurrentScan.SampleCount; i++)
        {
            Assert.AreEqual(50f, view.VisibleFillRadius(i), 0.01f,
                "El alcance de 50 m cabe entero en el mapa");
        }
    }

    [Test]
    public void Screen_RockInTheCone_StopsTheRayAtTheRock()
    {
        AddFlatGround();
        var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rock.name = "Rock_Front_Screen_Test";
        rock.transform.SetParent(groundRoot.transform, false);
        rock.transform.localPosition = new Vector3(0f, 0.5f, 20f);
        rock.transform.localScale = new Vector3(2f, 1f, 2f);
        rock.AddComponent<TerrainObstacle>();
        Physics.SyncTransforms();

        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();

        TerrainEdgeScan scan = view.CurrentScan;
        int front = Enumerable.Range(0, scan.SampleCount)
            .First(i => Mathf.Approximately(scan.GetAngle(i), 0f));
        Assert.IsTrue(scan.IsObstacleAt(front), "El borde lo provoca la roca");
        // La roca va de 19 a 21 m: el rayo se dibuja hasta su cara cercana y ahí se queda, en vez de
        // desaparecer (el hueco que se veía antes) o de llegar a los 50 m del área.
        Assert.AreEqual(19f, view.VisibleFillRadius(front), 0.05f,
            "El rayo se detiene en la cara cercana de la roca");
        Assert.Less(view.VisibleFillRadius(front), 50f, "No alcanza el límite del área");
        Assert.IsFalse(view.HasBarOutsidePanel(), "Ninguna marca fuera del panel");
    }

    [Test]
    public void Screen_MapHasNoText_AndMarksTheVehicle()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();

        Assert.IsNotNull(view.MapRoot.transform.Find("VehicleIcon"));
        foreach (TextMesh text in view.MapRoot.GetComponentsInChildren<TextMesh>(true))
        {
            Assert.Fail("El mapa del sensor no debe llevar texto: " + text.gameObject.name);
        }
    }

    [Test]
    public void Screen_HidesTheMap_WhenTheScanEnds()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();
        Assert.IsTrue(view.IsMapVisible);
        Assert.IsFalse(view.IsMinigameVisible);

        sensors.TickSensors(3.1f);
        view.Refresh();

        Assert.IsFalse(view.IsMapVisible);
        Assert.IsTrue(view.IsMinigameVisible, "Vuelve el minijuego al terminar el escaneo");
        Assert.AreEqual(0, view.VisibleFillSegmentCount);
        Assert.IsFalse(view.IsScanAreaVisible);
    }

    [Test]
    public void Screen_RestoresTheMap_AfterAFocusSwitch()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        ClearGround();
        AddGround(-100f, 100f, -100f, 10f); // el borde se crea tras resolver el escaneo
        view.Refresh();
        Assert.IsTrue(view.IsMapVisible);

        frontScreen.EndFocus();
        view.Refresh();
        Assert.IsFalse(view.IsMapVisible);

        frontScreen.BeginFocus();
        view.Refresh();
        Assert.IsTrue(view.IsMapVisible, "El escaneo sigue activo: el mapa se restaura");
        Assert.IsTrue(view.IsSectorOutlineVisible);
    }

    [Test]
    public void Screen_FrontSector_IsAboveTheVehicle()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();

        Assert.IsTrue(view.IsActiveSectorVisible);
        Assert.IsTrue(view.IsActiveSectorOnFrontSide());
    }

    [Test]
    public void Screen_WithoutScanner_ShowsNoFillOrIndicators()
    {
        view.Scanner = null;
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        Assert.AreEqual(0, view.VisibleFillSegmentCount);
        Assert.IsFalse(view.IsScanAreaVisible);
    }

    // ── Apagado por foco / energía ─────────────────────────────────────────

    [Test]
    public void Screen_IsOff_WhenTheScreenLosesFocus()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();
        Assert.IsTrue(view.IsMapVisible);

        frontScreen.EndFocus();
        view.Refresh();

        Assert.IsFalse(view.IsMapVisible, "Sin foco el mapa queda a oscuras");
        Assert.IsFalse(view.IsMinigameVisible);
    }

    [Test]
    public void Screen_IsOff_WhenTheVehicleHasNoPower()
    {
        AddFlatGround();
        power.ApplyState(true); // apagado por energía 0 (el controlador ya vive en el vehículo, SetUp)
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();

        Assert.IsFalse(view.IsMapVisible, "Sin energía todo queda a oscuras");
        Assert.IsFalse(view.IsMinigameVisible);

        power.ApplyState(false); // vuelve la energía
        frontScreen.BeginFocus();
        view.Refresh();
        Assert.IsTrue(view.IsMinigameVisible, "Con energía vuelve el minijuego");
    }

    // ── Triángulo blanco de la meta ───────────────────────────────────────

    /// <summary>Meta de prueba en el mundo; cada prueba la destruye al terminar.</summary>
    private static GoalBeacon AddGoal(Vector3 worldPosition)
    {
        var goalGO = new GameObject("Goal_Test_Front");
        goalGO.transform.SetPositionAndRotation(worldPosition, Quaternion.identity);
        return goalGO.AddComponent<GoalBeacon>();
    }

    [Test]
    public void GoalMarker_IsAWhiteTriangleOnTheFrontEdge_PointingAtTheGoal()
    {
        AddFlatGround();
        GoalBeacon goal = AddGoal(VehiclePosition + new Vector3(0f, 0f, 30f));
        view.Goal = goal;

        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();

        Assert.IsTrue(view.IsGoalMarkerVisible, "Con meta y mapa a la vista, el triángulo se ve");
        Transform marker = view.GoalMarker;
        Assert.IsNotNull(marker, "El marcador se construye en ejecución");
        Assert.AreSame(view.MapRoot.transform, marker.parent, "El marcador cuelga del mapa");

        // El mapa vive por delante del display: si el marcador quedara detrás, el panel lo taparía y el
        // triángulo no se vería aunque exista y esté bien colocado (le pasó a la primera versión).
        Transform display = frontScreen.transform.Find("Display");
        Assert.IsNotNull(display, "La pantalla necesita su display");
        // Se mide sobre el eje de la PANTALLA (el display es una pieza girada: su «adelante» no apunta
        // a la cabina). El mapa y el marcador deben quedar más adelante que la cara del display.
        Transform screenTransform = frontScreen.transform;
        float displayAlong = Vector3.Dot(display.position - screenTransform.position, screenTransform.forward);
        float markerAlong = Vector3.Dot(marker.position - screenTransform.position, screenTransform.forward);
        Assert.Greater(markerAlong, displayAlong,
            "El marcador va por delante del display, no detrás");
        // Y tiene que mirar a la cámara: el mapa lleva su +z hacia la pared, así que la cara
        // visible es la −z. Con el orden de triángulos directo quedaba de espaldas y se cullaba.
        Assert.Less(marker.GetComponent<MeshFilter>().sharedMesh.normals[0].z, 0f,
            "La cara del marcador mira al jugador, no a la pared");

        MeshFilter filter = marker.GetComponent<MeshFilter>();
        Assert.IsNotNull(filter);
        Assert.AreEqual(3, filter.sharedMesh.vertexCount, "Un triángulo: tres vértices");
        MeshRenderer renderer = marker.GetComponent<MeshRenderer>();
        Assert.IsNotNull(renderer);

        Color color = renderer.sharedMaterial.HasProperty("_BaseColor")
            ? renderer.sharedMaterial.GetColor("_BaseColor")
            : renderer.sharedMaterial.color;
        Assert.Greater(color.r, 0.9f, "Blanco");
        Assert.Greater(color.g, 0.9f, "Blanco");
        Assert.Greater(color.b, 0.9f, "Blanco");

        Rect bounds = view.MapBounds;
        Vector3 p = marker.localPosition;
        Assert.IsTrue(bounds.Contains(new Vector2(p.x, p.y)), "Nunca fuera del rectángulo del mapa");
        Assert.Greater(p.y, view.MapVehiclePosition.y, "El triángulo queda del lado de la meta (delante)");
        Assert.AreEqual(bounds.yMax - SensorMapView.GoalMarkerRadius, p.y, 1e-3f, "Pegado al borde frontal");

        Vector3 tip = marker.localRotation * Vector3.up;
        Assert.Greater(Vector3.Dot(tip, Vector3.up), 0.99f, "Apunta a la meta");

        Object.DestroyImmediate(goal.gameObject);
    }

    [Test]
    public void GoalMarker_IsHiddenWithoutGoalAndDuringTheMinigame()
    {
        AddFlatGround();
        view.Goal = null;
        frontScreen.BeginFocus();
        view.Refresh();
        Assert.IsFalse(view.IsGoalMarkerVisible, "Sin meta no hay triángulo");
        Assert.IsTrue(view.IsMinigameVisible);

        GoalBeacon goal = AddGoal(VehiclePosition + new Vector3(0f, 0f, 30f));
        view.Goal = goal;
        view.Refresh();
        Assert.IsFalse(view.IsGoalMarkerVisible, "Durante el minijuego tampoco se dibuja");

        SolveMinigame();
        view.Refresh();
        Assert.IsTrue(view.IsGoalMarkerVisible, "Al arrancar el escaneo aparece el mapa con el triángulo");

        frontScreen.EndFocus();
        view.Refresh();
        Assert.IsFalse(view.IsGoalMarkerVisible, "Sin foco, todo apagado");

        Object.DestroyImmediate(goal.gameObject);
    }

    // ── Punto azul del monstruo ───────────────────────────────────────────

    /// <summary>Monstruo de prueba como hijo del vehículo (posición local) y lo inyecta en la vista.</summary>
    private RearSensorMonster AddMonster(Vector3 localPosition)
    {
        var go = new GameObject("Monster_Test_Front");
        go.transform.SetParent(vehicleGO.transform, false);
        go.transform.localPosition = localPosition;
        var monster = go.AddComponent<RearSensorMonster>();
        view.Monster = monster;
        return monster;
    }

    /// <summary>El punto del monstruo es azul y mide el diámetro compartido de los tres mapas.</summary>
    private static void AssertMonsterDot(Transform marker)
    {
        Assert.IsNotNull(marker, "El punto del monstruo se construye en ejecución");
        MeshFilter filter = marker.GetComponent<MeshFilter>();
        Assert.IsNotNull(filter, "El punto necesita su malla");
        Assert.IsNotNull(filter.sharedMesh);
        Assert.AreEqual(SensorMapView.MonsterMarkerDiameter, filter.sharedMesh.bounds.size.x * marker.localScale.x, 1e-3f,
            "Punto de 2 cm de diámetro");

        MeshRenderer renderer = marker.GetComponent<MeshRenderer>();
        Assert.IsNotNull(renderer, "El punto necesita su renderer");
        Color color = renderer.sharedMaterial.HasProperty("_BaseColor")
            ? renderer.sharedMaterial.GetColor("_BaseColor")
            : renderer.sharedMaterial.color;
        Assert.Greater(color.b, 0.9f, "Azul");
        Assert.Less(color.r, 0.5f, "Azul, no blanco");
    }

    [Test]
    public void MonsterMarker_InsideTheFrontCone_SitsAtItsRealPosition()
    {
        AddFlatGround();
        AddMonster(new Vector3(0f, 0f, 30f));

        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();

        Assert.IsTrue(view.IsMonsterMarkerVisible, "Dentro del cono frontal se marca");
        Transform marker = view.MonsterMarker;
        Assert.AreSame(view.MapRoot.transform, marker.parent, "El punto cuelga del mapa");
        AssertMonsterDot(marker);

        // Posición real: 30 m delante del icono del vehículo, en la dirección del monstruo.
        Vector2 expected = SensorMapView.MapPoint(view.MapVehiclePosition, view.MapScale, new Vector2(0f, 30f));
        Assert.AreEqual(expected.x, marker.localPosition.x, 1e-4f, "x real del monstruo en el mapa");
        Assert.AreEqual(expected.y, marker.localPosition.y, 1e-4f, "y real del monstruo en el mapa");
        var delta = new Vector2(marker.localPosition.x, marker.localPosition.y) - view.MapVehiclePosition;
        Assert.AreEqual(0f, Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg, 0.01f, "Queda delante del icono");
        Assert.AreEqual(30f * view.MapScale, delta.magnitude, 1e-3f, "A 30 m de terreno del icono");

        // Nada más que el punto: el mapa del Frente no gana ningún texto.
        foreach (TextMesh text in view.MapRoot.GetComponentsInChildren<TextMesh>(true))
        {
            Assert.Fail("El mapa del sensor no debe llevar texto: " + text.gameObject.name);
        }
    }

    [Test]
    public void MonsterMarker_OutsideTheFrontCone_IsHidden()
    {
        AddFlatGround();
        AddMonster(new Vector3(0f, 0f, -30f));

        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();

        Assert.IsFalse(view.IsMonsterMarkerVisible, "Fuera del cono se oculta");
        Assert.IsFalse(view.MonsterMarker.gameObject.activeSelf, "el punto no queda pegado al borde");
    }

    [Test]
    public void MonsterMarker_IsHiddenWithoutMonsterAndWhenTheMapIsOff()
    {
        AddFlatGround();
        view.Monster = null; // la asignación vacía a propósito evita buscar un monstruo en la escena
        frontScreen.BeginFocus();
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible, "Durante el minijuego no hay mapa ni punto");

        RearSensorMonster monster = AddMonster(new Vector3(0f, 0f, 30f));
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible, "Durante el minijuego tampoco se dibuja");

        SolveMinigame();
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "Al arrancar el escaneo aparece el mapa con el punto");

        frontScreen.EndFocus();
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible, "Sin foco, todo apagado");
        Assert.IsNotNull(monster);
    }

    [Test]
    public void MonsterMarker_BeyondTheEffectiveRange_IsHidden()
    {
        AddFlatGround();
        AddMonster(new Vector3(0f, 0f, 55f));
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible, "más allá del alcance efectivo no se marca");
    }

    [Test]
    public void MonsterMarker_ReentersDuringTheSameScan()
    {
        AddFlatGround();
        RearSensorMonster monster = AddMonster(new Vector3(0f, 0f, 30f));
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible);

        monster.transform.localPosition = new Vector3(0f, 0f, -30f);
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible);

        monster.transform.localPosition = new Vector3(0f, 0f, 30f);
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "reaparece sin un nuevo escaneo");
    }

    [Test]
    public void MonsterMarker_HidesWhenTheScanEnds()
    {
        AddFlatGround();
        AddMonster(new Vector3(0f, 0f, 30f));
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible);

        sensors.TickSensors(14f);
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible);
    }

    [Test]
    public void MonsterMarker_AppearsWhenMonsterSpawnsAfterTheFirstRefresh()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible);

        var go = new GameObject("Monster_World_Test");
        go.transform.SetParent(vehicleGO.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, 30f);
        go.AddComponent<RearSensorMonster>();
        // No se asigna view.Monster: la vista debe encontrarlo en la escena.

        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "el marcador aparece al reintentar la búsqueda");
        Object.DestroyImmediate(go);
    }
}
