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
/// muestra solo lo escaneado como pareja centrada: el trazado resuelto (dos orugas contra el alcance
/// calibrado de 50 m) a la izquierda del centro y el mapa del cono frontal a la derecha (Tarea 4).
/// El vehículo de prueba se coloca lejos de cualquier objeto de SampleScene (x = 300 m) y cada prueba
/// construye su propio suelo, como en <c>RearSensorScreenViewTests</c>.
/// </summary>
public class FrontSensorScreenViewTests
{
    private const float HitTolerance = 0.1f; // la hitbox de la oruga tiene 5 cm de semigrosor
    private static readonly Vector3 VehiclePosition = new Vector3(300f, 0f, 0f);
    private static readonly Vector3 Rock = new Vector3(1f, 0.8f, 1f);

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private FrontTerrainScanner scanner;
    private FrontTrackDetector detector;
    private SensorScreen frontScreen;
    private ShapeClassificationMinigame minigame;
    private FrontSensorScreenView view;
    private GameObject groundRoot;
    private GameObject obstaclesRoot;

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
        detector = vehicleGO.AddComponent<FrontTrackDetector>();
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        var seat = new GameObject("PlayerSeat");
        seat.transform.SetParent(vehicleGO.transform, false);
        seat.transform.localPosition = new Vector3(0f, 1f, 0f);

        SensorScreen[] screens = ProvisionalSensorScreens.Build(seat.transform, sensors);
        frontScreen = screens.First(screen => screen.SensorType == SensorType.Frente);
        minigame = frontScreen.GetComponent<ShapeClassificationMinigame>();
        view = frontScreen.GetComponent<FrontSensorScreenView>();

        groundRoot = new GameObject("Ground_Tarea2_Screen_Test");
        groundRoot.transform.SetPositionAndRotation(VehiclePosition, Quaternion.identity);
        obstaclesRoot = new GameObject("Obstacles_Tarea2_Screen_Test");
        obstaclesRoot.transform.SetPositionAndRotation(VehiclePosition, Quaternion.identity);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        if (obstaclesRoot != null) Object.DestroyImmediate(obstaclesRoot);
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

    /// <summary>Obstáculo cuya cara frontal está a <paramref name="distance"/> m del frente del vehículo.</summary>
    private void AddObstacleInFront(float x, float distance, Vector3 size)
    {
        float front = detector.GetLocalOrigin(FrontTrack.Left).z;
        GameObject obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.name = "Obstacle_" + obstaclesRoot.transform.childCount;
        obstacle.transform.SetParent(obstaclesRoot.transform, false);
        obstacle.transform.localPosition = new Vector3(x, size.y * 0.5f, front + distance + size.z * 0.5f);
        obstacle.transform.localScale = size;
        Physics.SyncTransforms();
    }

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

    /// <summary>Comprueba que el trazado y el mapa formen una pareja centrada alrededor de x = 0.</summary>
    private void AssertScannedPairCentered()
    {
        Transform trace = view.TraceRoot.transform;
        Transform map = view.MapRoot.transform;
        Assert.Less(trace.localPosition.x, 0f, "El trazado queda a la izquierda del centro");
        Assert.Greater(map.localPosition.x, 0f, "El mapa queda a la derecha del centro");
        Assert.AreEqual(0f, trace.localPosition.x + map.localPosition.x, 1e-4f,
            "Trazado y mapa están repartidos por igual alrededor del centro");
        Assert.AreEqual(0f, trace.localPosition.y, 1e-4f, "El trazado va centrado en vertical");
        Assert.AreEqual(0f, map.localPosition.y, 1e-4f, "El mapa va centrado en vertical");
    }

    /// <summary>True si el grupo cuelga por delante de la cara del display (mayor z local, hacia el jugador).</summary>
    private void AssertInFrontOfDisplay(Transform group)
    {
        Transform display = frontScreen.transform.Find("Display");
        Assert.IsNotNull(display, "La pantalla necesita su display");
        Assert.Greater(group.localPosition.z, display.localPosition.z,
            group.name + " debe quedar delante del display (mayor z local), no detrás");
    }

    // ── La pantalla del minijuego ──────────────────────────────────────────

    [Test]
    public void Screen_ShowsSixFiguresAndTwoClickableBoxes_WithoutDistanceText()
    {
        frontScreen.BeginFocus();
        view.Refresh();

        Assert.IsTrue(view.IsMinigameVisible, "El minijuego se ve mientras el intento está en curso");
        Assert.IsFalse(view.IsTraceVisible, "El trazado no se ve fuera del escaneo");
        Assert.IsFalse(view.IsMapVisible, "El mapa no se ve fuera del escaneo");
        Assert.AreEqual(0f, view.MinigameRoot.transform.localPosition.x, 1e-4f, "El minijuego va centrado en el display");
        Assert.AreEqual(0f, view.MinigameRoot.transform.localPosition.y, 1e-4f);

        // Profundidad: el minijuego cuelga por delante del display, a la misma que el trazado y el mapa.
        // Sin esto quedaría detrás de la cara del display y la pantalla se vería negra (regresión).
        AssertInFrontOfDisplay(view.MinigameRoot.transform);
        AssertInFrontOfDisplay(view.TraceRoot.transform);
        AssertInFrontOfDisplay(view.MapRoot.transform);
        Assert.AreEqual(view.TraceRoot.transform.localPosition.z, view.MinigameRoot.transform.localPosition.z, 1e-4f,
            "El minijuego va a la misma profundidad que el trazado");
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

    // ── Trazado resuelto a 50 m ────────────────────────────────────────────

    [Test]
    public void Solving_ResolvesBothTracksAtTheCalibratedFiftyMetres_WithChecks()
    {
        AddFlatGround();
        frontScreen.BeginFocus();

        SolveMinigame();
        view.Refresh();

        Assert.AreEqual(50f, scanner.LateralRange, 1e-3f, "Alcance calibrado del Frente");
        Assert.IsTrue(view.IsTraceResolved);
        foreach (FrontTrack track in new[] { FrontTrack.Left, FrontTrack.Right })
        {
            TrackTrace trace = track == FrontTrack.Left ? view.LeftTrace : view.RightTrace;
            Assert.AreEqual(TrackTraceResult.Clear, trace.Result);
            Assert.AreEqual(50f, trace.Length, 1e-3f, "Sin obstáculos la línea llega al alcance completo");
            Assert.AreEqual(20, view.VisibleDotCount(track), "La línea se dibuja entera");
            Assert.IsTrue(view.IsClearMarkVisible(track), "Palomita al alcance completo");
            Assert.IsFalse(view.IsBlockedMarkVisible(track));
        }
    }

    [Test]
    public void Solving_MarksTheCrossAtTheObstacle_AndTheCheckOnTheClearTrack()
    {
        AddFlatGround();
        AddObstacleInFront(-0.95f, 30f, Rock);
        frontScreen.BeginFocus();

        SolveMinigame();
        view.Refresh();

        Assert.AreEqual(TrackTraceResult.Blocked, view.LeftTrace.Result);
        Assert.AreEqual(30f, view.LeftTrace.Length, HitTolerance, "La X se coloca en el primer obstáculo");
        Assert.IsTrue(view.IsBlockedMarkVisible(FrontTrack.Left));
        Assert.IsFalse(view.IsClearMarkVisible(FrontTrack.Left));

        Assert.AreEqual(TrackTraceResult.Clear, view.RightTrace.Result);
        Assert.AreEqual(50f, view.RightTrace.Length, 1e-3f);
        Assert.IsTrue(view.IsClearMarkVisible(FrontTrack.Right));
    }

    [Test]
    public void Solving_QueriesTheDetectorOnlyWithTheCalibratedRange()
    {
        AddFlatGround();
        AddObstacleInFront(-0.95f, 70f, Rock); // más allá del alcance: no se marca
        frontScreen.BeginFocus();

        SolveMinigame();
        view.Refresh();

        Assert.AreEqual(TrackTraceResult.Clear, view.LeftTrace.Result, "El alcance calibrado es 50 m, no 200 m");
        Assert.AreEqual(50f, view.LeftTrace.Length, 1e-3f);
    }

    [Test]
    public void WrongBox_KeepsTheScreenUnsolved_AndStartsNoScan()
    {
        AddFlatGround();
        frontScreen.BeginFocus();

        ShapeKind wrong = minigame.CurrentShape == ShapeKind.Square ? ShapeKind.Triangle : ShapeKind.Square;
        Assert.AreEqual(ShapeSelectionOutcome.Failed, minigame.PressBox(wrong));
        view.Refresh();

        Assert.IsFalse(view.IsTraceResolved);
        Assert.IsFalse(((FrontSensor)sensors.GetSensor(SensorType.Frente)).IsScanActive);
        Assert.AreEqual(0, view.VisibleDotCount(FrontTrack.Left));
        Assert.IsTrue(view.IsMinigameVisible, "Sin escaneo se ve el minijuego");
        Assert.IsFalse(view.IsTraceVisible);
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
    public void ANewAttempt_ClearsTheResolvedTrace_AndRestoresTheSixFigures()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();
        Assert.IsTrue(view.IsTraceResolved);

        sensors.TickSensors(3.1f);
        frontScreen.EndFocus();
        frontScreen.BeginFocus();
        view.Refresh();

        Assert.IsFalse(view.IsTraceResolved);
        Assert.AreEqual(TrackTraceResult.None, view.LeftTrace.Result);
        Assert.AreEqual(TrackTraceResult.None, view.RightTrace.Result);
        Assert.AreEqual(0, view.VisibleDotCount(FrontTrack.Left));
        Assert.IsFalse(view.IsClearMarkVisible(FrontTrack.Left));
        Assert.AreEqual(ShapeClassificationMinigame.FigureCount, view.VisibleFigureCount);
        Assert.IsTrue(view.IsMinigameVisible, "Vuelve el minijuego tras el escaneo");
        Assert.IsFalse(view.IsTraceVisible, "El trazado ya no está resuelto: no se ve");
    }

    // ── Mapa del cono frontal (Tarea 4) ────────────────────────────────────

    [Test]
    public void Screen_ShowsOnlyTheMinigame_DuringTheAttempt()
    {
        frontScreen.BeginFocus();
        view.Refresh();

        Assert.IsTrue(view.IsMinigameVisible, "Fuera del escaneo solo se ve el minijuego");
        Assert.IsFalse(view.IsTraceVisible, "El trazado se apaga entero fuera del escaneo");
        Assert.IsFalse(view.IsMapVisible, "El mapa se apaga entero fuera del escaneo");
        Assert.AreEqual(0, view.VisibleDotCount(FrontTrack.Left));
        Assert.AreEqual(0, view.VisibleDotCount(FrontTrack.Right));
    }

    [Test]
    public void Solving_HidesTheMinigame_AndCentersTheScannedPair()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        view.Refresh();

        Assert.IsTrue(view.IsTraceVisible, "Durante el escaneo se ve el trazado");
        Assert.IsTrue(view.IsMapVisible, "Durante el escaneo se ve el mapa");
        Assert.IsFalse(view.IsMinigameVisible, "El minijuego desaparece durante el escaneo");
        Assert.AreEqual(0, view.VisibleFigureCount, "Las figuras se apagan con el minijuego");
        Assert.IsTrue(view.IsClearMarkVisible(FrontTrack.Left), "La palomita del resultado sigue a la vista");
        Assert.IsTrue(view.IsClearMarkVisible(FrontTrack.Right));
        Assert.IsNotNull(view.CurrentScan);
        Assert.AreSame(scanner, view.Scanner);
        AssertScannedPairCentered();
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
        // El trazado se resuelve en terreno plano y el barranco se crea después, antes del primer
        // Refresh que sondea el mapa.
        AddFlatGround();
        frontScreen.BeginFocus();
        SolveMinigame();
        ClearGround();
        AddGround(-100f, 100f, -100f, 10f); // borde a 10 m delante
        view.Refresh();

        Assert.Greater(view.VisibleFillSegmentCount, 0);
        Assert.IsTrue(view.IsSectorOutlineVisible);
        Assert.AreEqual(0, view.VisibleContourSegmentCount, "Sin contorno amarillo, como el Izquierdo");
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
        Assert.IsTrue(view.IsTraceVisible);
        Assert.IsFalse(view.IsMinigameVisible);

        sensors.TickSensors(3.1f);
        view.Refresh();

        Assert.IsFalse(view.IsMapVisible);
        Assert.IsFalse(view.IsTraceVisible, "El trazado también se apaga al terminar el escaneo");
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
        AddGround(-100f, 100f, -100f, 10f); // el borde se crea tras resolver el trazado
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
}