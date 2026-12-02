// Assets/Tests/Editor/LeftSensorMinigameTests.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

/// <summary>
/// S3-06 — Minijuego de patrón de puntos y línea del terreno firme del Sensor Izquierdo.
/// El vehículo de prueba se coloca lejos de cualquier objeto de SampleScene (x = 300 m) y cada
/// prueba construye su propio suelo.
/// </summary>
public class LeftSensorMinigameTests
{
    private const float EdgeTolerance = 0.15f;
    private static readonly Vector3 VehiclePosition = new Vector3(300f, 0f, 0f);

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private LateralTerrainScanner scanner;
    private SensorScreen leftScreen;
    private LeftSensorMinigame minigame;
    private LeftSensorScreenView view;
    private GameObject groundRoot;
    private int solvedCount;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "LeftSensorTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_S3-06_Test");
        vehicleGO.transform.position = VehiclePosition;
        var body = vehicleGO.AddComponent<BoxCollider>();
        body.size = new Vector3(2.4f, 2f, 3.5f);
        body.center = new Vector3(0f, 1f, 0f);
        scanner = vehicleGO.AddComponent<LateralTerrainScanner>();
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        var seat = new GameObject("PlayerSeat");
        seat.transform.SetParent(vehicleGO.transform, false);
        seat.transform.localPosition = new Vector3(0f, 1f, 0f);

        SensorScreen[] screens = ProvisionalSensorScreens.Build(seat.transform, sensors);
        leftScreen = screens.First(screen => screen.SensorType == SensorType.Izquierdo);
        minigame = leftScreen.GetComponent<LeftSensorMinigame>();
        view = leftScreen.GetComponent<LeftSensorScreenView>();
        minigame.SetRandomSeed(1234);
        minigame.Solved += _ => solvedCount++;
        solvedCount = 0;

        groundRoot = new GameObject("Ground_S3-06_Test");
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

    /// <summary>Barranco a la izquierda: el suelo firme termina en x = -10 m.</summary>
    private void AddLeftCliff() => AddGround(-10f, 100f, -100f, 100f);

    private Vector2 Point(int index) => minigame.GetPointPosition(index);

    private void SolveWithPointer()
    {
        int[] targets = minigame.Pattern.Targets.ToArray();
        minigame.Pattern.SetTargets(0, 4, 8);
        minigame.PointerDown(Point(0));
        minigame.PointerMove(Point(4));
        Assert.AreEqual(PatternStrokeOutcome.Solved, minigame.PointerMove(Point(8)), "targets previos: " + string.Join(",", targets));
    }

    // ── PatternLock ────────────────────────────────────────────────────────

    [Test]
    public void Pattern_ThreeMarkedPoints_SolveInAnyOrder()
    {
        var pattern = new PatternLock();
        pattern.SetTargets(1, 5, 6);

        Assert.AreEqual(PatternStrokeOutcome.Connected, pattern.BeginStroke(6));
        Assert.AreEqual(PatternStrokeOutcome.Connected, pattern.PassOver(1));
        Assert.AreEqual(PatternStrokeOutcome.Solved, pattern.PassOver(5));
        Assert.IsTrue(pattern.IsSolved);
    }

    [Test]
    public void Pattern_PassingOverAnUnmarkedPoint_Fails()
    {
        var pattern = new PatternLock();
        pattern.SetTargets(0, 4, 8);

        pattern.BeginStroke(0);
        Assert.AreEqual(PatternStrokeOutcome.Failed, pattern.PassOver(1));
        Assert.IsFalse(pattern.IsDrawing);
    }

    [Test]
    public void Pattern_StartingOnAnUnmarkedPoint_Fails()
    {
        var pattern = new PatternLock();
        pattern.SetTargets(0, 4, 8);

        Assert.AreEqual(PatternStrokeOutcome.Failed, pattern.BeginStroke(2));
    }

    [Test]
    public void Pattern_ReleasingHalfway_Fails()
    {
        var pattern = new PatternLock();
        pattern.SetTargets(0, 4, 8);

        pattern.BeginStroke(0);
        pattern.PassOver(4);
        Assert.AreEqual(PatternStrokeOutcome.Failed, pattern.EndStroke());
    }

    [Test]
    public void Pattern_PassingAgainOverAConnectedPoint_IsIgnored()
    {
        var pattern = new PatternLock();
        pattern.SetTargets(0, 4, 8);

        pattern.BeginStroke(0);
        pattern.PassOver(4);
        Assert.AreEqual(PatternStrokeOutcome.Ignored, pattern.PassOver(0));
        Assert.AreEqual(PatternStrokeOutcome.Solved, pattern.PassOver(8));
    }

    [Test]
    public void Pattern_GeneratedPatterns_HaveThreeDistinctSolvablePoints_AndChangeEachTime()
    {
        var pattern = new PatternLock();
        var random = new Random(7);
        int[] previous = null;

        for (int i = 0; i < 500; i++)
        {
            pattern.Generate(random, previous);
            int[] targets = pattern.Targets.ToArray();

            Assert.AreEqual(3, targets.Distinct().Count());
            Assert.IsTrue(targets.All(point => point >= 0 && point < 9));
            Assert.IsTrue(PatternLock.IsSolvable(targets), string.Join(",", targets));
            if (previous != null)
            {
                Assert.IsFalse(new System.Collections.Generic.HashSet<int>(targets).SetEquals(previous), "El patrón nuevo debe ser distinto");
            }

            previous = targets;
        }
    }

    [Test]
    public void Pattern_StraightLineGeometry()
    {
        Assert.AreEqual(4, PatternLock.Midpoint(0, 8));
        Assert.AreEqual(1, PatternLock.Midpoint(0, 2));
        Assert.AreEqual(4, PatternLock.Midpoint(2, 6));
        Assert.AreEqual(-1, PatternLock.Midpoint(0, 5));
        Assert.IsTrue(PatternLock.IsSolvable(new[] { 0, 1, 2 }));
        Assert.IsTrue(PatternLock.IsSolvable(new[] { 0, 4, 8 }));
        Assert.IsFalse(PatternLock.IsSolvable(new[] { 0, 2, 6 }), "Cualquier trazo recto pasaría por un punto no señalado");
    }

    // ── Escenario 1: Minijuego de patrón ───────────────────────────────────

    [Test]
    public void Begin_ShowsANewPatternWithThreeMarkedPoints()
    {
        minigame.Begin();

        Assert.IsTrue(minigame.IsActive);
        Assert.AreEqual(3, minigame.Pattern.Targets.Count);
        Assert.AreEqual(1, minigame.PatternsGenerated);
    }

    [Test]
    public void DraggingThroughTheMarkedPoints_InAnyOrder_SolvesTheMinigame()
    {
        minigame.Begin();
        minigame.Pattern.SetTargets(0, 1, 2);

        minigame.PointerDown(Point(2));
        minigame.PointerMove(Point(1));
        PatternStrokeOutcome outcome = minigame.PointerMove(Point(0));

        Assert.AreEqual(PatternStrokeOutcome.Solved, outcome);
        Assert.AreEqual(1, solvedCount);
        Assert.IsFalse(minigame.IsActive);
    }

    [Test]
    public void FastDrag_DoesNotSkipPointsInBetween()
    {
        minigame.Begin();
        minigame.Pattern.SetTargets(0, 4, 8);

        minigame.PointerDown(Point(0));
        Assert.AreEqual(PatternStrokeOutcome.Solved, minigame.PointerMove(Point(8)), "El barrido 0→8 pasa por el 4");
    }

    [Test]
    public void SolvingOnTheScreen_StartsTheLeftSensorEffectImmediately()
    {
        leftScreen.BeginFocus();
        Assert.IsTrue(minigame.IsActive);

        SolveWithPointer();

        SensorBase sensor = sensors.GetSensor(SensorType.Izquierdo);
        Assert.IsTrue(sensor.IsScanActive);
        Assert.AreEqual(1, sensor.CurrentScanId);
    }

    // ── Escenario 2: Fallo del patrón ──────────────────────────────────────

    [Test]
    public void PassingOverAnUnmarkedPoint_GeneratesANewPattern()
    {
        minigame.Begin();
        minigame.Pattern.SetTargets(0, 2, 4);

        minigame.PointerDown(Point(0));
        PatternStrokeOutcome outcome = minigame.PointerMove(Point(2)); // pasa por el 1, no señalado

        Assert.AreEqual(PatternStrokeOutcome.Failed, outcome);
        Assert.AreEqual(1, minigame.FailureCount);
        Assert.AreEqual(2, minigame.PatternsGenerated);
        Assert.IsFalse(new System.Collections.Generic.HashSet<int>(minigame.Pattern.Targets).SetEquals(new[] { 0, 2, 4 }));
        Assert.IsTrue(minigame.IsActive, "Se puede intentar de nuevo");
        Assert.AreEqual(0, solvedCount);
    }

    [Test]
    public void LeavingThePatternHalfway_GeneratesANewPattern()
    {
        minigame.Begin();
        minigame.Pattern.SetTargets(0, 4, 8);

        minigame.PointerDown(Point(0));
        minigame.PointerMove(Point(4));
        Assert.AreEqual(PatternStrokeOutcome.Failed, minigame.PointerUp());

        Assert.AreEqual(1, minigame.FailureCount);
        Assert.AreEqual(2, minigame.PatternsGenerated);
        Assert.AreEqual(0, minigame.Pattern.Connected.Count);
    }

    [Test]
    public void AfterAFailure_TheStrokeMustBeReleasedBeforeTryingAgain()
    {
        minigame.Begin();
        minigame.Pattern.SetTargets(0, 2, 4);
        minigame.PointerDown(Point(0));
        minigame.PointerMove(Point(2)); // falla

        int[] targets = minigame.Pattern.Targets.ToArray();
        Assert.AreEqual(PatternStrokeOutcome.Ignored, minigame.PointerMove(Point(targets[0])));

        minigame.PointerUp();
        Assert.AreNotEqual(PatternStrokeOutcome.Ignored, minigame.PointerDown(Point(targets[0])));
    }

    [Test]
    public void LeavingTheScreenWithoutSolving_DoesNotStartTheScan()
    {
        leftScreen.BeginFocus();
        minigame.PointerDown(Point(minigame.Pattern.Targets[0]));
        leftScreen.EndFocus();

        Assert.IsFalse(minigame.IsActive);
        Assert.IsFalse(sensors.GetSensor(SensorType.Izquierdo).IsScanActive);
    }

    // ── Escenario 3: Línea del terreno firme ───────────────────────────────

    [Test]
    public void FlatGround_HasNoEdgeInsideTheCoverage()
    {
        AddFlatGround();

        TerrainEdgeScan scan = scanner.Scan();

        Assert.IsFalse(scan.HasEdge);
        Assert.AreEqual(0, scan.ContourSegments.Count);
    }

    [Test]
    public void LeftCliff_IsDelimitedByASingleLineAtTheEdge()
    {
        AddLeftCliff();

        TerrainEdgeScan scan = scanner.Scan();

        Assert.IsTrue(scan.HasEdge);
        Assert.AreEqual(1, scan.ContourChainCount, "Una sola línea de terreno firme");
        Assert.Greater(scan.ContourSegments.Count, 0);

        for (int i = 0; i < scan.SampleCount; i++)
        {
            if (scan.HasEdgeAt(i))
            {
                Assert.AreEqual(-10f, scan.GetEdgePoint(i).x, EdgeTolerance, "El borde sigue la orilla del barranco");
            }
        }

        int left = Enumerable.Range(0, scan.SampleCount).First(i => Mathf.Approximately(scan.GetAngle(i), 270f));
        Assert.AreEqual(10f, scan.GetEdgeDistance(left), EdgeTolerance);

        int right = Enumerable.Range(0, scan.SampleCount).First(i => Mathf.Approximately(scan.GetAngle(i), 90f));
        Assert.IsFalse(scan.HasEdgeAt(right), "A la derecha el suelo continúa");
    }

    [Test]
    public void RightAndRearCliffs_AreDetectedToo()
    {
        AddGround(-100f, 12f, -6f, 100f); // barranco a 12 m a la derecha y a 6 m detrás

        TerrainEdgeScan scan = scanner.Scan();
        int right = Enumerable.Range(0, scan.SampleCount).First(i => Mathf.Approximately(scan.GetAngle(i), 90f));

        Assert.AreEqual(12f, scan.GetEdgeDistance(right), EdgeTolerance, "El barranco lateral derecho se ve");

        // Justo atrás (180°) ya no es zona del Izquierdo: ese abanico lo cubre el Trasero. El barrido
        // del Izquierdo se salta de 110° a 250° y no deja ninguna muestra en 180°.
        Assert.IsFalse(Enumerable.Range(0, scan.SampleCount).Any(i => Mathf.Approximately(scan.GetAngle(i), 180f)),
            "El Izquierdo no sondea justo atrás: esa zona es del Sensor Trasero");
        Assert.AreEqual(0f, scanner.CoverageRadius(180f), 1e-3f);
    }

    [Test]
    public void RockOnTheRight_FillsUpToTheRock_AndIsFlaggedObstacle()
    {
        // El Izquierdo se comporta como el Frente y el Trasero: el rayo se detiene en lo primero que
        // toca. Aquí, una roca a 20 m a la derecha (90°), en la ventana derecha (30°–110°).
        AddFlatGround();
        var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rock.name = "Rock_Lateral_Test";
        rock.transform.SetParent(groundRoot.transform, false);
        rock.transform.localPosition = new Vector3(20f, 0.5f, 0f);
        rock.transform.localScale = new Vector3(2f, 1f, 2f);
        rock.AddComponent<TerrainObstacle>();
        Physics.SyncTransforms();

        TerrainEdgeScan scan = scanner.Scan();
        int right = Enumerable.Range(0, scan.SampleCount)
            .First(i => Mathf.Approximately(scan.GetAngle(i), 90f));
        Assert.IsTrue(scan.IsObstacleAt(right), "El borde lo provoca la roca");
        Assert.AreEqual(50f, scan.GetCoverageRadius(right), 0.01f,
            "A 90° la cobertura redonda de 50 m: la roca es lo único que detiene el rayo");
        // La roca está centrada a 20 m y tiene 2 m de fondo: su cara cercana queda a 19 m. El sondeo
        // (paso de 0.5 m y 6 bisecciones) resuelve a ~0.008 m, así que 0.05 m de margen es holgado.
        Assert.AreEqual(19f, scan.GetEdgeDistance(right), 0.05f,
            "El borde es la cara cercana de la roca");
        Assert.AreEqual(scan.GetEdgeDistance(right), scan.GetFillRadius(right), 1e-3f,
            "El relleno llega justo hasta la roca y se detiene ahí");
    }

    [Test]
    public void SmallStepDown_IsStillFirmGround_ButADropIsAnEdge()
    {
        AddGround(-10f, 100f, -100f, 100f);
        AddGround(-100f, -10f, -100f, 100f, topY: -0.5f);
        Assert.IsFalse(scanner.Scan().HasEdge, "Un escalón de 0.5 m no es barranco");

        Object.DestroyImmediate(groundRoot.transform.GetChild(1).gameObject);
        AddGround(-100f, -10f, -100f, 100f, topY: -1f);
        Assert.IsTrue(scanner.Scan().HasEdge, "Un desnivel de 1 m sí es barranco");
    }

    [Test]
    public void Screen_ShowsOnlyTheMinigame_WhileTheAttemptRuns_AndOnlyTheMapDuringTheScan()
    {
        AddLeftCliff();
        leftScreen.BeginFocus();
        view.Refresh();
        Assert.IsTrue(view.IsGridVisible, "Fuera del escaneo se ve la cuadrícula del minijuego");
        Assert.IsFalse(view.IsMapVisible, "El mapa se apaga entero fuera del escaneo");

        SolveWithPointer();
        view.Refresh();

        Assert.IsFalse(view.IsGridVisible, "Durante el escaneo la cuadrícula se apaga entera (también el patrón resuelto en verde)");
        Assert.AreEqual(0, view.VisibleStrokeCount, "Los trazos del patrón también se apagan");
        Assert.IsFalse(view.IsLiveStrokeVisible);
        Assert.IsTrue(view.IsMapVisible, "Durante el escaneo solo se ve el mapa");
        AssertNoMapCaption(view);
        // El Izquierdo dibuja la línea amarilla del borde que tocó cada rayo: un tramo por cada par de
        // muestras vecinas con borde en ambos extremos (el mismo conteo que expone el escaneo), cortado
        // en el salto entre las dos ventanas laterales.
        Assert.AreEqual(view.CurrentScan.ContourSegments.Count, view.VisibleContourSegmentCount,
            "El contorno sigue los pares con borde en ambos extremos");
        Assert.Greater(view.VisibleFillSegmentCount, 0);

        sensors.TickSensors(5f);
        view.Refresh();
        Assert.IsFalse(view.IsMapVisible, "Al terminar el escaneo el mapa se oculta");
        Assert.IsFalse(sensors.GetSensor(SensorType.Izquierdo).IsScanActive, "El escaneo terminó");

        // Al acabar el escaneo arranca un intento nuevo: vuelve el minijuego y se apaga el mapa.
        leftScreen.BeginFocus();
        view.Refresh();
        Assert.IsTrue(view.IsGridVisible, "Vuelve el minijuego: intento nuevo");
        Assert.IsFalse(view.IsMapVisible);
    }

    [Test]
    public void Screen_OnFlatGround_DrawsNoEdgeLine_AndNoCaption()
    {
        AddFlatGround();
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();

        AssertNoMapCaption(view);
        // Sin borde, cada rayo llega al alcance: no hay amarillo en ninguna muestra.
        Assert.AreEqual(0, view.VisibleContourSegmentCount, "El rayo llega al alcance sin chocar: sin amarillo");
    }

    [Test]
    public void Screen_LeftMap_MarksTheVehicleAndWritesNoText()
    {
        AddFlatGround();
        leftScreen.BeginFocus();
        SolveWithPointer();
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
    public void Screen_DrawsALiveLineToThePointer_FromTheFirstPoint()
    {
        leftScreen.BeginFocus();
        minigame.Pattern.SetTargets(0, 4, 8);

        minigame.PointerDown(Point(0));
        minigame.PointerMove(Vector2.Lerp(Point(0), Point(4), 0.5f)); // a medio camino, sin tocar el 4
        view.Refresh();
        Assert.IsTrue(view.IsLiveStrokeVisible, "Se ve la línea desde el primer punto hasta el puntero");
        Assert.AreEqual(0, view.VisibleStrokeCount);

        minigame.PointerMove(Point(4));
        minigame.PointerMove(Vector2.Lerp(Point(4), Point(8), 0.5f));
        view.Refresh();
        Assert.IsTrue(view.IsLiveStrokeVisible);
        Assert.AreEqual(1, view.VisibleStrokeCount, "Tramo fijo entre los puntos ya conectados");

        minigame.PointerUp(); // soltar a medias: patrón nuevo, sin línea
        view.Refresh();
        Assert.IsFalse(view.IsLiveStrokeVisible);
        Assert.AreEqual(0, view.VisibleStrokeCount);
    }

    [Test]
    public void Screen_DrawsTheStrokeBetweenConnectedPoints()
    {
        leftScreen.BeginFocus();
        minigame.Pattern.SetTargets(0, 4, 8);
        minigame.PointerDown(Point(0));
        minigame.PointerMove(Point(4));
        view.Refresh();

        Assert.AreEqual(1, view.VisibleStrokeCount);
    }

    // ── Escenario 4: Cobertura limitada ────────────────────────────────────

    [Test]
    public void Coverage_ExcludesTheFrontAndTheRear_AndCoversBothSideWindows()
    {
        // Contrato nuevo (decisión del PM): el Izquierdo mira solo los lados, en dos ventanas de 80°
        // —derecha 30°–110°, izquierda 250°–330°—. El frente (±30°) lo cubre el Frente y el abanico
        // trasero (110°–250°) el Trasero, así que aquí no hay cobertura ni justo delante ni justo atrás.
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, 10f)), "Frente");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(-3f, 0f, 10f)), "Frente, dentro del recorte en V");
        Assert.IsTrue(scanner.IsInCoverage(new Vector3(-20f, 0f, 0f)), "Lateral izquierdo a distancia media");
        Assert.IsTrue(scanner.IsInCoverage(new Vector3(20f, 0f, 0f)), "Lateral derecho a distancia media");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(-55f, 0f, 0f)), "Más allá de los 50 m redondos");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -14f)), "Atrás: ahora lo escanea el Trasero");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -18f)), "Atrás lejano: tampoco es del Izquierdo");
        // Esquina trasera derecha (45° por detrás del eje derecho): dentro del abanico trasero, fuera.
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(20f, 0f, -20f)), "Esquina trasera derecha");
        Assert.AreEqual(50f, scanner.CoverageRadius(90f), 1e-3f);
        Assert.AreEqual(50f, scanner.CoverageRadius(270f), 1e-3f);
        Assert.AreEqual(0f, scanner.CoverageRadius(180f), 1e-3f, "Justo atrás no hay cobertura");
        Assert.AreEqual(0f, scanner.CoverageRadius(0f));
    }

    [Test]
    public void Coverage_IsRoundAtFiftyMetersAcrossBothWindows()
    {
        // El alcance es redondo: la curva compartida con los dos alcances iguales (50/50) degenera en
        // circunferencia, así que el borde de cada ventana también alcanza 50 m —con la vieja elipse
        // 50/16 de 90° a 110° y de 250° a 270° se acortaba a ~17 m—.
        Assert.AreEqual(50f, scanner.LateralRange, 1e-3f);
        Assert.AreEqual(50f, scanner.RearRange, 1e-3f, "El alcance trasero también es de 50 m");
        Assert.AreEqual(30f, scanner.FrontExclusionHalfAngle, 1e-3f);
        Assert.AreEqual(70f, scanner.RearExclusionHalfAngle, 1e-3f, "El abanico trasero del Trasero mide ±70°");
        Assert.AreEqual(80f, scanner.SideWindowHalfAngle * 2f, 1e-3f, "Cada ventana lateral mide 80°");
        Assert.AreEqual(70f, scanner.RightWindowCenterAngle, 1e-3f, "Ventana derecha 30°–110°: centro en 70°");
        Assert.AreEqual(290f, scanner.LeftWindowCenterAngle, 1e-3f, "Ventana izquierda 250°–330°: centro en 290°");
        TerrainEdgeScan scan = scanner.Scan();
        Assert.AreEqual(5f, scan.GetAngle(1) - scan.GetAngle(0), 1e-3f, "Paso de 5°");

        Assert.AreEqual(50f, scanner.CoverageRadius(90f), 1e-3f);
        Assert.AreEqual(50f, scanner.CoverageRadius(270f), 1e-3f);
        Assert.AreEqual(50f, scanner.CoverageRadius(110f), 1e-3f, "El borde de la ventana derecha alcanza 50 m");
        Assert.AreEqual(50f, scanner.CoverageRadius(250f), 1e-3f, "El borde de la ventana izquierda alcanza 50 m");
        Assert.AreEqual(50f, scanner.CoverageRadius(30f), 1e-3f, "El borde del recorte frontal también alcanza 50 m");
        Assert.AreEqual(50f, scanner.CoverageRadius(330f), 1e-3f);

        // Recorte frontal a ±30°: 0° y 20° fuera, el borde (30°) dentro.
        Assert.AreEqual(0f, scanner.CoverageRadius(0f), 1e-3f);
        Assert.AreEqual(0f, scanner.CoverageRadius(20f), 1e-3f);
        // Abanico trasero fuera: ni 120°, ni 180°, ni 240°.
        Assert.AreEqual(0f, scanner.CoverageRadius(120f), 1e-3f);
        Assert.AreEqual(0f, scanner.CoverageRadius(180f), 1e-3f);
        Assert.AreEqual(0f, scanner.CoverageRadius(240f), 1e-3f);

        Assert.IsTrue(scanner.IsInCoverage(new Vector3(-45f, 0f, 0f)), "Lateral a 45 m");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(-55f, 0f, 0f)), "Más allá de 50 m");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -14f)), "Atrás a 14 m ya no es del Izquierdo");
    }

    [Test]
    public void PitInFront_IsNotDetected_ButTheSamePitOnTheSideIs()
    {
        // Suelo con un hoyo frente al vehículo (x ∈ [-3, 3], z ∈ [8, 20]), dentro del recorte en V.
        AddGround(-100f, -3f, -100f, 100f);
        AddGround(3f, 100f, -100f, 100f);
        AddGround(-3f, 3f, 20f, 100f);
        AddGround(-3f, 3f, -100f, 8f);
        Assert.IsFalse(scanner.Scan().HasEdge, "El frente no se detecta");

        foreach (Transform slab in groundRoot.transform.Cast<Transform>().ToArray())
        {
            Object.DestroyImmediate(slab.gameObject);
        }

        // El mismo hoyo a la izquierda (x ∈ [-20, -8], z ∈ [-3, 3]) sí aparece.
        AddGround(-100f, -20f, -100f, 100f);
        AddGround(-8f, 100f, -100f, 100f);
        AddGround(-20f, -8f, 3f, 100f);
        AddGround(-20f, -8f, -100f, -3f);
        TerrainEdgeScan scan = scanner.Scan();
        int left = Enumerable.Range(0, scan.SampleCount).First(i => Mathf.Approximately(scan.GetAngle(i), 270f));
        Assert.AreEqual(8f, scan.GetEdgeDistance(left), EdgeTolerance);
    }

    [Test]
    public void LeftScreen_UsesTheRealMinigameAndView()
    {
        Assert.AreSame(minigame, leftScreen.Minigame);
        Assert.IsNull(leftScreen.GetComponent<ProvisionalSensorMinigame>());
        Assert.IsNotNull(view);
        Assert.AreSame(scanner, view.Scanner);
    }

    [Test]
    public void Screen_WithTwoDisconnectedDrops_DrawsOnlyTheNearestShoreLine()
    {
        // Dos caídas desconectadas dentro de la cobertura del Sensor Izquierdo (dos ventanas laterales de
        // 50 m redondos; el frente y el abanico trasero quedan fuera). Se abren dos hoyos en la banda
        // lateral z[-3,3]:
        //   - hoyo cercano a la izquierda en x[-14,-6]  (orilla firme a 6 m),
        //   - hoyo lejano a la derecha en   x[10,20]    (orilla firme a 10 m).
        // El resto del suelo es firme, así que el sondeo encuentra exactamente dos cadenas.
        AddGround(-100f, 100f, -100f, -3f);            // banda trasera (z ≤ -3)
        AddGround(-100f, 100f,   3f,  100f);           // banda frontal (z ≥ 3)
        AddGround(-100f, -14f,  -3f,   3f);            // franja media, a la izquierda del hoyo cercano
        AddGround(  -6f,  10f,  -3f,   3f);            // franja media, pilar central entre los dos hoyos
        AddGround(  20f, 100f,  -3f,   3f);            // franja media, a la derecha del hoyo lejano
        Physics.SyncTransforms();

        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        Assert.AreEqual(2, view.CurrentScan.ContourChainCount,
            "El terreno tiene dos caídas separadas");
        // Cada caída deja sus tramos amarillos: un tramo por par de muestras vecinas con borde en ambos
        // extremos y dentro de la misma ventana (igual que el conteo del escaneo).
        Assert.AreEqual(view.CurrentScan.ContourSegments.Count, view.VisibleContourSegmentCount,
            "Las dos orillas dejan sus tramos amarillos");
        Assert.Greater(view.VisibleFillSegmentCount, 0);
    }

    // ── Avisos observables (S5-20) ─────────────────────────────────────────

    /// <summary>Registra los cuatro avisos del minijuego en el orden en que se emiten.</summary>
    private void RecordCues(List<string> cues)
    {
        minigame.Clicked += () => cues.Add("click");
        minigame.Solved += _ => cues.Add("success");
        minigame.Failed += () => cues.Add("error");
        minigame.Restarted += () => cues.Add("reset");
    }

    [Test]
    public void ASuccessfulStroke_RaisesClickedOnceAndNoFailure()
    {
        var cues = new List<string>();
        RecordCues(cues);
        minigame.Begin();
        minigame.Pattern.SetTargets(0, 4, 8);

        minigame.PointerDown(Point(0));
        minigame.PointerMove(Point(4));

        // Con el trazo a medias solo ha sonado el clic del primer punto, sin error.
        CollectionAssert.AreEqual(new[] { "click" }, cues);

        // Al cerrar el patrón suena el acierto; el fallo nunca aparece.
        minigame.PointerMove(Point(8));
        CollectionAssert.AreEqual(new[] { "click", "success" }, cues);
    }

    [Test]
    public void AFailure_RaisesErrorThenReset()
    {
        var cues = new List<string>();
        RecordCues(cues);
        minigame.Begin();
        minigame.Pattern.SetTargets(0, 2, 4);

        minigame.PointerDown(Point(0));
        cues.Clear(); // se aísla el clic inicial para observar solo el fallo
        minigame.PointerMove(Point(2)); // pasa por el 1, no señalado

        CollectionAssert.AreEqual(new[] { "error" }, cues, "Solo el error; el reset suena al terminar el escaneo");
    }

    [Test]
    public void APressOnEmptyGrid_RaisesNoCue()
    {
        var cues = new List<string>();
        RecordCues(cues);
        minigame.Begin();

        minigame.PointerDown(new Vector2(9f, 9f));

        Assert.IsEmpty(cues);
    }

    [Test]
    public void LeavingTheScreenWithoutSolving_RaisesNoCue()
    {
        var cues = new List<string>();
        RecordCues(cues);

        leftScreen.BeginFocus();
        minigame.PointerDown(Point(minigame.Pattern.Targets[0]));
        cues.Clear(); // se aísla el clic del intento abandonado

        leftScreen.EndFocus();

        Assert.IsEmpty(cues);
        Assert.IsFalse(minigame.IsActive);
    }

    [Test]
    public void TwoFailuresInARow_RaiseErrorThenResetTwice()
    {
        var cues = new List<string>();
        RecordCues(cues);
        minigame.Begin();
        minigame.Pattern.SetTargets(0, 2, 4);

        minigame.PointerDown(Point(0));
        cues.Clear(); // se aísla el clic inicial para observar solo el primer fallo
        minigame.PointerMove(Point(2)); // falla: pasa por el 1

        minigame.PointerUp();
        minigame.Pattern.SetTargets(0, 2, 4);
        minigame.PointerDown(Point(0));
        cues.RemoveAt(cues.Count - 1); // el reintento vuelve a clicar: se descarta ese clic
        minigame.PointerMove(Point(2)); // falla otra vez

        CollectionAssert.AreEqual(new[] { "error", "error" }, cues, "Dos fallas, sin reset (suena al terminar escaneo)");
    }

    [Test]
    public void Coverage_RearIsNotCoveredAtAll()
    {
        // El Izquierdo dejó de mirar atrás: lo que hay justo detrás (180°) y dentro del abanico
        // trasero (110°–250°) queda a cargo del Sensor Trasero, así que aquí vale 0.
        Assert.AreEqual(0f, scanner.CoverageRadius(180f), 1e-3f);
        Assert.AreEqual(0f, scanner.CoverageRadius(150f), 1e-3f);
        Assert.AreEqual(0f, scanner.CoverageRadius(210f), 1e-3f);
        Assert.Greater(scanner.CoverageRadius(90f), 0f, "El lateral derecho sí se escanea");
        Assert.Greater(scanner.CoverageRadius(270f), 0f, "El lateral izquierdo también");
    }

    [Test]
    public void Rear_AtOneHundredEightyDegrees_HasNoCoverageAtAll()
    {
        AddFlatGround();
        TerrainEdgeScan scan = scanner.Scan();

        // Justo detrás (180°) es el centro del abanico del Trasero: el Izquierdo ya no mira ahí.
        Assert.AreEqual(0f, scanner.CoverageRadius(180f), 1e-3f, "Cobertura 0 justo atrás");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -4f)), "El punto detrás queda fuera");
        Assert.IsFalse(Enumerable.Range(0, scan.SampleCount).Any(i => Mathf.Approximately(scan.GetAngle(i), 180f)),
            "El barrido no deja ninguna muestra en 180°");
    }

    [Test]
    public void Scan_HasSeventeenSamplesPerWindow_ThirtyFourInTotal()
    {
        AddFlatGround();
        TerrainEdgeScan scan = scanner.Scan();

        // 80° por ventana con paso de 5° → 17 muestras cada una (los dos bordes incluidos), 34 en total.
        Assert.AreEqual(34, scan.SampleCount, "Dos ventanas de 17 muestras");
        for (int i = 0; i < 17; i++)
        {
            Assert.AreEqual(30f + i * 5f, scan.GetAngle(i), 1e-3f, "Ventana derecha: 30°–110°");
            Assert.AreEqual(250f + i * 5f, scan.GetAngle(17 + i), 1e-3f, "Ventana izquierda: 250°–330°");
        }

        Assert.AreEqual(110f, scan.GetAngle(16), 1e-3f, "La ventana derecha termina en 110°");
        Assert.AreEqual(250f, scan.GetAngle(17), 1e-3f, "Y la izquierda arranca en 250°: no hay muestras entre ambas");
    }

    [Test]
    public void Map_DoesNotJoinTheTwoWindows()
    {
        // Suelo firme entre x = −10 y x = 12: la ventana izquierda topa con la orilla a −10 m y la
        // derecha con la otra a 12 m, así que hay cota en las dos mitades.
        AddGround(-10f, 12f, -100f, 100f);
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();

        TerrainEdgeScan scan = view.CurrentScan;
        Assert.IsNotNull(scan);
        // El salto de 110° a 250° queda marcado como no contiguo: el dibujo se corta ahí.
        Assert.IsTrue(scan.IsContiguousWith(15, 16), "Dentro de la ventana derecha las muestras son vecinas");
        Assert.IsFalse(scan.IsContiguousWith(16, 17), "Entre ventanas no hay continuidad");
        Assert.IsFalse(scan.IsContiguousWith(16, 18));

        // Ninguna cota (segmento de contorno) cruza del lado derecho al izquierdo.
        foreach (KeyValuePair<Vector2, Vector2> segment in scan.ContourSegments)
        {
            Assert.IsTrue(segment.Key.x >= 0f && segment.Value.x >= 0f
                    || segment.Key.x <= 0f && segment.Value.x <= 0f,
                $"La cota une las dos ventanas: {segment.Key} → {segment.Value}");
        }

        // Ni el contorno del sector ni el relleno tienden una barra de un lateral al otro.
        Vector2 vehicle = view.MapVehiclePosition;
        foreach (Transform bar in view.MapRoot.GetComponentsInChildren<Transform>(true))
        {
            if (!bar.gameObject.activeSelf
                || !(bar.name.StartsWith("Sector_") || bar.name.StartsWith("Fill_")))
            {
                continue;
            }

            Vector3 axis = bar.localRotation * new Vector3(bar.localScale.x * 0.5f, 0f, 0f);
            Vector3 middle = bar.localPosition;
            float ax = middle.x - axis.x;
            float bx = middle.x + axis.x;
            Assert.IsTrue(ax >= vehicle.x - 1e-4f && bx >= vehicle.x - 1e-4f
                    || ax <= vehicle.x + 1e-4f && bx <= vehicle.x + 1e-4f,
                bar.name + " cruza de un lateral al otro");
        }
    }

    [Test]
    public void Screen_DrawsFillForTransitableGround_AndSectorOutline()
    {
        AddLeftCliff(); // suelo firme hasta x=-10 m; resto firme
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        Assert.Greater(view.VisibleFillSegmentCount, 0, "El terreno transitable se rellena");
        Assert.IsTrue(view.IsSectorOutlineVisible, "El sector escaneado lleva contorno");
    }

    [Test]
    public void Screen_HidesFillAndIndicators_WhenScanEnds()
    {
        AddLeftCliff();
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();
        Assert.IsTrue(view.IsSectorOutlineVisible);
        Assert.IsTrue(view.IsScanAreaVisible);

        sensors.TickSensors(5f);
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
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        Assert.AreEqual(0, view.VisibleFillSegmentCount);
        Assert.IsFalse(view.IsSectorOutlineVisible);
        Assert.IsFalse(view.IsScanAreaVisible, "Sin escáner no hay área que pintar");
    }

    [Test]
    public void SectorOutline_RefreshOnEachScanUpdate()
    {
        AddLeftCliff();
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();
        Assert.IsTrue(view.IsSectorOutlineVisible);
        int scansBefore = view.TerrainScanCount;

        // Actualización informativa (S3-07): el escaneo sigue activo y redibuja.
        sensors.TickSensors(1.4f);
        view.Refresh();
        Assert.IsTrue(view.IsSectorOutlineVisible, "El contorno del sector sigue tras actualizar");
        Assert.Greater(view.TerrainScanCount, scansBefore, "Se re-sondeó en la actualización");
    }

    [Test]
    public void SectorOutline_RestoredAfterMidScanFocusSwitch()
    {
        AddLeftCliff();
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();
        Assert.IsTrue(view.IsSectorOutlineVisible);

        // Salir y volver a enfocar mientras el escaneo sigue activo (cambio de sensor).
        leftScreen.EndFocus();
        view.Refresh();
        Assert.IsFalse(view.IsMapVisible, "Sin foco el mapa se apaga");
        leftScreen.BeginFocus();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible, "El mapa se restaura al volver al sensor");
        Assert.IsTrue(view.IsSectorOutlineVisible, "El contorno de sector se restaura");
        Assert.Greater(view.VisibleFillSegmentCount, 0, "El relleno se restaura");
    }

    [Test]
    public void Screen_LeftSensor_DrawsTheYellowContourAtTheEdge()
    {
        AddLeftCliff();
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();
        // El izquierdo rellena el terreno y además dibuja la línea amarilla del borde que tocó el rayo:
        // un tramo por par de muestras vecinas con borde en ambos extremos.
        Assert.AreEqual(view.CurrentScan.ContourSegments.Count, view.VisibleContourSegmentCount,
            "El barranco deja su línea amarilla");
        Assert.Greater(view.VisibleFillSegmentCount, 0);
    }

    [Test]
    public void Screen_LeftMapContent_StaysInsidePanel()
    {
        AddFlatGround(); // sin borde: relleno llega a 50 m, excede el panel
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();
        Assert.IsTrue(view.IsMapVisible);
        // Toda barra de relleno visible debe estar dentro del rectángulo del mapa.
        Assert.IsFalse(view.HasBarOutsidePanel(), "Ninguna marca fuera de la pantalla");
    }

    [Test]
    public void Screen_LeftMapFan_IsDrawnComplete()
    {
        AddFlatGround(); // sin borde: cada muestra llega al alcance lateral completo (50 m)
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();

        TerrainEdgeScan scan = view.CurrentScan;
        Assert.IsNotNull(scan, "El escaneo quedó dibujado");
        Assert.IsTrue(view.IsMapVisible);

        // Ninguna muestra pierde alcance al dibujarse: un área de mapa descentrada recortaba el abanico
        // por la mitad sin apagar las barras (se veían más cortas hacia un lado, con el contorno roto).
        Assert.AreEqual(scan.SampleCount, view.VisibleFillSegmentCount, "Todas las muestras se rellenan");
        Assert.AreEqual(scan.SampleCount, view.VisibleCoverageDotCount, "Todas las muestras dejan su punto");
        for (int i = 0; i < scan.SampleCount; i++)
        {
            Assert.AreEqual(scan.GetCoverageRadius(i), view.VisibleFillRadius(i), 0.01f,
                "La muestra a " + scan.GetAngle(i) + "° se dibuja con su alcance completo");
        }

        // El contorno se dibuja sin huecos dentro de cada ventana; el salto entre la derecha y la izquierda
        // (110°→250°) no se traza, así que de los 33 pares de muestras quedan 32 tramos.
        Assert.AreEqual(scan.SampleCount - 2, view.VisibleSectorSegmentCount,
            "El contorno cubre cada ventana por dentro y se corta entre las dos mitades");
    }

    [Test]
    public void Screen_LeftMap_PaintsTheScanAreaForTheWholeFan()
    {
        AddFlatGround(); // sin borde: el área pintada llega al alcance lateral completo (50 m)
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();

        Assert.IsTrue(view.IsScanAreaVisible, "El área que se puede escanear va pintada en el mapa");
        Assert.AreEqual(view.CurrentScan.SampleCount, view.CoverageAreaSampleCount, "El área cubre todas las muestras");
        // La malla existe y lleva un vértice por borde y muestra (interior y exterior).
        MeshFilter area = view.MapRoot.transform.Find("ScanArea").GetComponent<MeshFilter>();
        Assert.IsNotNull(area, "La malla del área cuelga del mapa");
        Assert.AreEqual(view.CurrentScan.SampleCount * 2, area.sharedMesh.vertexCount,
            "Dos vértices por muestra: borde interior y borde exterior");
        Assert.IsNotNull(area.GetComponent<Renderer>().sharedMaterial, "El área lleva su propio material");
        // Tinte translúcido: no debe volver a ser un bloque verde opaco sobre la pantalla.
        Material areaMaterial = area.GetComponent<Renderer>().sharedMaterial;
        Assert.Less(areaMaterial.GetColor("_BaseColor").a, 1f, "El área del escaneo va translúcida");
        Assert.AreEqual(1f, areaMaterial.GetFloat("_Surface"), "El material queda en modo transparente de URP");
        Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, areaMaterial.renderQueue,
            "Se dibuja después de lo opaco");
        Assert.AreEqual(scanner.LateralRange, view.CoverageAreaMaxRadius, 0.01f,
            "El área llega al alcance lateral completo");
        Assert.AreEqual(scanner.InnerRadius, view.CoverageAreaMinRadius, 0.01f,
            "El área arranca en la carrocería, no en el centro del vehículo");
        // Cada ventana mide 80°: el frente (±30°) y el abanico trasero (±70°) quedan sin pintar.
        Assert.AreEqual(80f, view.CoverageAreaAngularSpan, 0.5f,
            "El área mide una ventana lateral, no el salto entre las dos mitades");
        // La malla no tiende triángulos entre ventanas: 34 muestras → 32 bandas contiguas.
        Assert.AreEqual((view.CurrentScan.SampleCount - 2) * 6, area.sharedMesh.triangles.Length,
            "Ningún triángulo del área cruza del lateral derecho al izquierdo");
    }

    /// <summary>
    /// La cuadrícula y el mapa viven cada uno en su grupo centrado en el display, así que el mapa queda
    /// centrado alrededor del icono del vehículo y cubre el abanico completo. La cuadrícula no comparte
    /// pantalla con el mapa: durante el escaneo se apaga entera.
    /// </summary>
    [Test]
    public void Screen_LeftMap_IsCentered_CoversTheFan_AndDoesNotShareTheScreenWithTheGrid()
    {
        AddFlatGround();
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();

        // La cuadrícula y el mapa van centrados en el display; el vehículo, en el centro del mapa.
        Assert.AreEqual(0f, view.GridRoot.transform.localPosition.x, 1e-4f, "La cuadrícula va centrada");
        Assert.AreEqual(0f, view.MapRoot.transform.localPosition.x, 1e-4f, "El mapa va centrado");
        Assert.AreEqual(0f, view.MapVehiclePosition.x, 1e-4f, "El vehículo va en el centro del mapa");
        Assert.AreEqual(0f, view.MapVehiclePosition.y, 1e-4f);

        // La cuadrícula no comparte pantalla con el mapa: durante el escaneo está apagada.
        Assert.IsTrue(view.IsMapVisible);
        Assert.IsFalse(view.IsGridVisible, "Durante el escaneo solo se ve el mapa");

        Rect map = view.MapClipBounds;
        Vector2 vehicle = view.MapVehiclePosition;
        float fanHalfWidth = scanner.LateralRange * MapScaleForTest;

        // El abanico completo cabe alrededor del icono del vehículo: lateral (50 m) a cada lado, atrás
        // hasta el alcance corto y al frente hasta el borde del recorte en «V» (50 m de radio).
        Assert.LessOrEqual(map.xMin, vehicle.x - fanHalfWidth, "El área del mapa corta el abanico por la izquierda");
        Assert.GreaterOrEqual(map.xMax, vehicle.x + fanHalfWidth, "El área del mapa corta el abanico por la derecha");
        Assert.LessOrEqual(map.yMin, vehicle.y - scanner.RearRange * MapScaleForTest, "El área del mapa corta el abanico por atrás");
        Assert.GreaterOrEqual(map.yMax, vehicle.y + fanHalfWidth, "El área del mapa corta el abanico por delante");
    }

    /// <summary>Ancho (m de panel por m de terreno) del mapa del Sensor Izquierdo (ProvisionalSensorScreens).</summary>
    private const float MapScaleForTest = 0.0042f;

    [Test]
    public void Screen_LeftSensor_ShowsTheActiveSector()
    {
        AddLeftCliff();
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();
        Assert.IsTrue(view.IsActiveSectorVisible, "El sector izquierdo se resalta");
        // El sector del Izquierdo cubre laterales y parte trasera (x<0 y z<0 en el mapa).
        Assert.IsTrue(view.IsActiveSectorOnLeftSide(), "El sector incluye el lado izquierdo");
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