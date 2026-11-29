// Assets/Tests/Editor/FrontSensorMinigameTests.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-04 — Minijuego de botón sostenido y trazado por oruga del Sensor Frente.
/// El vehículo de prueba se coloca lejos de cualquier objeto de SampleScene (x = 200 m).
/// </summary>
public class FrontSensorMinigameTests
{
    private const float Tolerance = 1e-3f;
    private const float HitTolerance = 0.1f; // la hitbox tiene 5 cm de semigrosor
    private static readonly Vector3 VehiclePosition = new Vector3(200f, 0f, 0f);

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private FrontTrackDetector detector;
    private SensorScreen frontScreen;
    private FrontSensorMinigame minigame;
    private FrontSensorScreenView view;
    private readonly List<GameObject> obstacles = new List<GameObject>();
    private readonly List<float> solvedDistances = new List<float>();

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "FrontSensorTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_S3-04_Test");
        vehicleGO.transform.position = VehiclePosition;
        var body = vehicleGO.AddComponent<BoxCollider>();
        body.size = new Vector3(2.4f, 2f, 3.5f);
        body.center = new Vector3(0f, 1f, 0f);
        detector = vehicleGO.AddComponent<FrontTrackDetector>();
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        var seat = new GameObject("PlayerSeat");
        seat.transform.SetParent(vehicleGO.transform, false);
        seat.transform.localPosition = new Vector3(0f, 1f, 0f);

        SensorScreen[] screens = ProvisionalSensorScreens.Build(seat.transform, sensors);
        frontScreen = screens.First(screen => screen.SensorType == SensorType.Frente);
        minigame = frontScreen.GetComponent<FrontSensorMinigame>();
        view = frontScreen.GetComponent<FrontSensorScreenView>();
        minigame.Solved += distance => solvedDistances.Add(distance);
        solvedDistances.Clear();

        // La pantalla debe estar enfocada para mostrar contenido (S5-20).
        frontScreen.BeginFocus();

        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject obstacle in obstacles)
        {
            if (obstacle != null) Object.DestroyImmediate(obstacle);
        }

        obstacles.Clear();
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    /// <summary>Obstáculo cuya cara frontal está a <paramref name="distance"/> m del frente del vehículo.</summary>
    private GameObject AddObstacleInFront(float x, float distance, Vector3 size, float bottom = 0f)
    {
        float front = detector.GetLocalOrigin(FrontTrack.Left).z;
        return AddObstacle(new Vector3(x, bottom + size.y * 0.5f, front + distance + size.z * 0.5f), size, Quaternion.identity);
    }

    private GameObject AddObstacle(Vector3 localCenter, Vector3 size, Quaternion localRotation)
    {
        GameObject obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.name = "Obstacle_" + obstacles.Count;
        obstacle.transform.SetPositionAndRotation(vehicleGO.transform.TransformPoint(localCenter), vehicleGO.transform.rotation * localRotation);
        obstacle.transform.localScale = size;
        obstacles.Add(obstacle);
        Physics.SyncTransforms();
        return obstacle;
    }

    private static readonly Vector3 Rock = new Vector3(1f, 0.8f, 1f);

    private void HoldFor(float seconds)
    {
        minigame.Begin();
        Assert.IsTrue(minigame.PressButton());
        minigame.Tick(seconds);
    }

    // ── Escenario 1: Minijuego de botón sostenido ──────────────────────────

    [Test]
    public void HoldingTheButton_AdvancesTheDistanceContinuouslyAt38MetersPerSecond()
    {
        minigame.Begin();
        minigame.PressButton();

        minigame.Tick(0.5f);
        Assert.AreEqual(19f, minigame.CurrentDistance, Tolerance);

        for (int i = 0; i < 30; i++)
        {
            minigame.Tick(1f / 60f);
        }

        Assert.AreEqual(38f, minigame.CurrentDistance, Tolerance);
        Assert.IsTrue(minigame.IsHolding);
        Assert.IsEmpty(solvedDistances, "Mientras se sostiene no termina");
    }

    [Test]
    public void Distance_StopsAt200Meters_AndTheTraceFinishes()
    {
        HoldFor(10f);

        Assert.AreEqual(200f, minigame.CurrentDistance, Tolerance);
        Assert.IsFalse(minigame.IsHolding);
        Assert.IsFalse(minigame.IsActive);
        CollectionAssert.AreEqual(new[] { 200f }, solvedDistances);
    }

    [Test]
    public void ReleasingTheButton_SolvesWithTheDistanceReached()
    {
        HoldFor(2f);
        minigame.ReleaseButton();

        CollectionAssert.AreEqual(new[] { 76f }, solvedDistances);
        Assert.IsFalse(minigame.IsActive);
    }

    [Test]
    public void ReleaseWithoutAnyAdvance_DoesNotSolve()
    {
        minigame.Begin();
        minigame.PressButton();
        minigame.ReleaseButton();

        Assert.IsEmpty(solvedDistances);
        Assert.IsTrue(minigame.IsActive, "El intento sigue abierto");
    }

    [Test]
    public void RateAndMaximum_ComeFromTheFrontSensorConfiguration()
    {
        SensorConfig config = sensors.GetSensor(SensorType.Frente).Config;
        config.distanceIncrementRate = 10f;
        config.maxDistance = 50f;

        HoldFor(1f);
        Assert.AreEqual(10f, minigame.CurrentDistance, Tolerance);

        minigame.Tick(10f);
        CollectionAssert.AreEqual(new[] { 50f }, solvedDistances);
    }

    [Test]
    public void PressWithoutAnAttemptInProgress_IsIgnored()
    {
        minigame.Abort(); // el setup enfocó la pantalla y arrancó un intento; se descarta
        Assert.IsFalse(minigame.PressButton());
        minigame.Tick(1f);
        Assert.AreEqual(0f, minigame.CurrentDistance);
    }

    // ── Escenario 2: Trazado por oruga ─────────────────────────────────────

    [Test]
    public void BothTracks_AreTracedIndependentlyWhileHolding()
    {
        AddObstacleInFront(-0.95f, 50f, Rock);

        HoldFor(1f);
        Assert.AreEqual(TrackTraceResult.Tracing, minigame.LeftTrace.Result);
        Assert.AreEqual(TrackTraceResult.Tracing, minigame.RightTrace.Result);
        Assert.AreEqual(38f, minigame.LeftTrace.Length, Tolerance);
        Assert.AreEqual(38f, minigame.RightTrace.Length, Tolerance);

        minigame.Tick(1f);
        Assert.AreEqual(TrackTraceResult.Blocked, minigame.LeftTrace.Result);
        Assert.AreEqual(50f, minigame.LeftTrace.Length, HitTolerance);
        Assert.AreEqual(TrackTraceResult.Tracing, minigame.RightTrace.Result);
        Assert.AreEqual(76f, minigame.RightTrace.Length, Tolerance);
    }

    // ── Escenario 3: Resultado por oruga ───────────────────────────────────

    [Test]
    public void BlockedTrackGetsX_AndTheTrackThatRunsTheWholeWayGetsCheck()
    {
        AddObstacleInFront(-0.95f, 50f, Rock);

        HoldFor(2f);
        minigame.ReleaseButton();

        Assert.AreEqual(TrackTraceResult.Blocked, minigame.LeftTrace.Result);
        Assert.AreEqual(50f, minigame.LeftTrace.Length, HitTolerance);
        Assert.AreEqual(TrackTraceResult.Clear, minigame.RightTrace.Result);
        Assert.AreEqual(76f, minigame.RightTrace.Length, Tolerance);
    }

    [Test]
    public void WithoutObstacles_BothTracksGetCheck()
    {
        HoldFor(3f);
        minigame.ReleaseButton();

        Assert.AreEqual(TrackTraceResult.Clear, minigame.LeftTrace.Result);
        Assert.AreEqual(TrackTraceResult.Clear, minigame.RightTrace.Result);
    }

    [Test]
    public void Line_StopsAtTheFirstObstacle()
    {
        AddObstacleInFront(0.95f, 70f, Rock);
        AddObstacleInFront(0.95f, 30f, Rock);

        HoldFor(3f);

        Assert.AreEqual(TrackTraceResult.Blocked, minigame.RightTrace.Result);
        Assert.AreEqual(30f, minigame.RightTrace.Length, HitTolerance);
    }

    // ── Escenario 4: Límite de detección ───────────────────────────────────

    [Test]
    public void ElevatedObstacle_IsNotDetected()
    {
        // Travesaño de 1.15 m a 1.45 m sobre el suelo cruzando ambas orugas a 20 m.
        AddObstacleInFront(0f, 20f, new Vector3(4f, 0.3f, 0.3f), bottom: 1.15f);

        HoldFor(2f);
        minigame.ReleaseButton();

        Assert.AreEqual(TrackTraceResult.Clear, minigame.LeftTrace.Result);
        Assert.AreEqual(TrackTraceResult.Clear, minigame.RightTrace.Result);
    }

    [Test]
    public void GroundAndSlopes_AreNotDetected()
    {
        AddObstacle(new Vector3(0f, -0.5f, 100f), new Vector3(10f, 1f, 220f), Quaternion.identity); // suelo plano
        // Rampa de 10° que empieza a ras de suelo a ~30 m frente a ambas orugas.
        AddObstacle(new Vector3(0f, 0.652f, 1.8f + 34.96f), new Vector3(3f, 0.4f, 10f), Quaternion.Euler(-10f, 0f, 0f));

        HoldFor(2f);
        minigame.ReleaseButton();

        Assert.AreEqual(TrackTraceResult.Clear, minigame.LeftTrace.Result);
        Assert.AreEqual(TrackTraceResult.Clear, minigame.RightTrace.Result);
    }

    [Test]
    public void OnlyDetectsForward_AlignedWithEachTrack()
    {
        AddObstacle(new Vector3(0.95f, 0.4f, -10f), Rock, Quaternion.identity);      // detrás
        AddObstacle(new Vector3(5f, 0.4f, 20f), Rock, Quaternion.identity);          // a un lado
        AddObstacleInFront(0f, 20f, new Vector3(0.6f, 0.8f, 1f));                     // entre las orugas

        HoldFor(2f);
        minigame.ReleaseButton();

        Assert.AreEqual(TrackTraceResult.Clear, minigame.LeftTrace.Result);
        Assert.AreEqual(TrackTraceResult.Clear, minigame.RightTrace.Result);
    }

    [Test]
    public void Detector_IgnoresTheVehicleItself()
    {
        Assert.IsFalse(detector.TryDetectObstacle(FrontTrack.Left, 200f, out _));
        Assert.IsFalse(detector.TryDetectObstacle(FrontTrack.Right, 200f, out _));
    }

    [Test]
    public void Detector_HasOneOriginPerTrack_AtTheFrontNearTheGround()
    {
        Vector3 left = detector.GetLocalOrigin(FrontTrack.Left);
        Vector3 right = detector.GetLocalOrigin(FrontTrack.Right);

        Assert.Less(left.x, 0f);
        Assert.Greater(right.x, 0f);
        Assert.Less(left.y + detector.HitboxHalfExtents.y, 0.5f, "Hitbox cerca del suelo");
        Assert.Greater(left.z, 1.75f, "Frente del vehículo (collider de 3.5 m)");
    }

    // ── Intento, reinicio y abandono ───────────────────────────────────────

    [Test]
    public void NewAttempt_ClearsThePreviousTrace()
    {
        HoldFor(2f);
        minigame.ReleaseButton();

        minigame.Begin();

        Assert.AreEqual(0f, minigame.CurrentDistance);
        Assert.AreEqual(TrackTraceResult.None, minigame.LeftTrace.Result);
        Assert.AreEqual(TrackTraceResult.None, minigame.RightTrace.Result);
    }

    [Test]
    public void Abort_DiscardsTheTraceWithoutSolving()
    {
        HoldFor(1f);
        minigame.Abort();

        Assert.IsFalse(minigame.IsActive);
        Assert.IsFalse(minigame.IsHolding);
        Assert.AreEqual(TrackTraceResult.None, minigame.LeftTrace.Result);
        Assert.IsEmpty(solvedDistances);
    }

    // ── Conexión con la pantalla y el sensor ───────────────────────────────

    [Test]
    public void FrontScreen_UsesTheRealMinigame_OnlyTheRightKeepsTheProvisionalOne()
    {
        Assert.AreSame(minigame, frontScreen.Minigame);
        Assert.IsNull(frontScreen.GetComponent<ProvisionalSensorMinigame>());
        Assert.IsNotNull(view);
        Assert.IsNotNull(minigame.HoldButton, "El botón del minijuego necesita collider");
        Assert.AreSame(detector, minigame.Detector);

        foreach (SensorScreen screen in vehicleGO.GetComponentsInChildren<SensorScreen>())
        {
            // El Izquierdo tiene su minijuego real desde S3-06 y el Trasero desde S3-08;
            // solo la pantalla Derecha sigue con el provisional.
            if (screen.SensorType == SensorType.Derecho)
            {
                Assert.IsNotNull(screen.GetComponent<ProvisionalSensorMinigame>(), screen.name);
            }
            else
            {
                Assert.IsNull(screen.GetComponent<ProvisionalSensorMinigame>(), screen.name);
            }
        }
    }

    [Test]
    public void SolvingOnTheScreen_StartsTheFrontScanWithTheTracedDistance()
    {
        frontScreen.BeginFocus();
        Assert.IsTrue(minigame.IsActive);

        Assert.IsTrue(minigame.PressButton());
        minigame.Tick(2f);
        minigame.ReleaseButton();

        var front = (FrontSensor)sensors.GetSensor(SensorType.Frente);
        Assert.IsTrue(front.IsScanActive);
        Assert.AreEqual(76f, front.LastDistanceRequested, Tolerance);
        Assert.AreEqual(76f / 38f + 3f, front.TotalScanDuration, Tolerance);
    }

    [Test]
    public void Screen_ShowsDistance_DottedLines_AndMarks()
    {
        AddObstacleInFront(-0.95f, 50f, Rock);

        HoldFor(2f);
        view.Refresh();
        Assert.AreEqual("76.0 m", view.DistanceLabel, "el valor con su unidad habla solo: sin rótulo");
        Assert.AreEqual(4, view.VisibleDotCount(FrontTrack.Left), "Puntos cada 10 m hasta el obstáculo (~50 m)");
        Assert.AreEqual(7, view.VisibleDotCount(FrontTrack.Right), "Puntos cada 10 m hasta 76 m");
        Assert.IsTrue(view.IsBlockedMarkVisible(FrontTrack.Left));
        Assert.IsFalse(view.IsClearMarkVisible(FrontTrack.Right), "Sin palomita mientras sigue trazando");

        minigame.ReleaseButton();
        view.Refresh();
        Assert.IsTrue(view.IsBlockedMarkVisible(FrontTrack.Left));
        Assert.IsTrue(view.IsClearMarkVisible(FrontTrack.Right));
        Assert.IsFalse(view.IsBlockedMarkVisible(FrontTrack.Right));
    }

    [Test]
    public void Screen_IsEmptyBeforeHolding()
    {
        minigame.Begin();
        view.Refresh();

        Assert.AreEqual("0.0 m", view.DistanceLabel, "sin rótulo tampoco al arrancar");
        Assert.AreEqual(0, view.VisibleDotCount(FrontTrack.Left));
        Assert.AreEqual(0, view.VisibleDotCount(FrontTrack.Right));
        Assert.IsFalse(view.IsBlockedMarkVisible(FrontTrack.Left));
        Assert.IsFalse(view.IsClearMarkVisible(FrontTrack.Left));
    }

    [Test]
    public void TestSceneObstacles_AreDetectedWhereExpected()
    {
        GameObject root = ProvisionalFrontObstacles.Build(vehicleGO.transform);
        obstacles.Add(root);
        Physics.SyncTransforms();

        Assert.IsTrue(detector.TryDetectObstacle(FrontTrack.Left, 200f, out float left));
        Assert.AreEqual(ProvisionalFrontObstacles.LeftRockDistance, left, HitTolerance, "Roca izquierda (el pórtico elevado no cuenta)");

        Assert.IsTrue(detector.TryDetectObstacle(FrontTrack.Right, 200f, out float right));
        Assert.AreEqual(ProvisionalFrontObstacles.RightRockDistance, right, HitTolerance, "Roca derecha (el pórtico elevado no cuenta)");
    }

    // ── S3-05: permanencia del resultado ──

    [Test]
    public void ValidActivation_KeepsTheFinishedResultVisibleForThreeSeconds()
    {
        frontScreen.BeginFocus();    // necesario para que Solved inicie el escaneo
        HoldFor(2f);                 // 76 m
        minigame.ReleaseButton();

        var front = (FrontSensor)sensors.GetSensor(SensorType.Frente);
        Assert.IsTrue(front.IsScanActive);
        Assert.IsTrue(minigame.IsResultVisible);
        minigame.Tick(2.9f);
        Assert.IsTrue(minigame.IsResultVisible, "A los 2.9 s todavía se lee el resultado");

        minigame.Tick(0.1f);
        Assert.IsFalse(minigame.IsResultVisible);
        Assert.AreEqual(TrackTraceResult.None, minigame.LeftTrace.Result);
        Assert.AreEqual(TrackTraceResult.None, minigame.RightTrace.Result);
        Assert.AreEqual(0f, minigame.CurrentDistance);
        Assert.IsFalse(front.IsScanActive);
    }

    [Test]
    public void ResultHold_StartsWhenBothLinesFinish_NotWhenTheFirstLineStops()
    {
        AddObstacleInFront(-0.95f, 50f, Rock);

        minigame.Begin();
        Assert.IsTrue(minigame.PressButton());
        minigame.Tick(1.4f);         // la izquierda ya chocó; la derecha sigue

        Assert.AreEqual(TrackTraceResult.Blocked, minigame.LeftTrace.Result);
        Assert.AreEqual(TrackTraceResult.Tracing, minigame.RightTrace.Result);
        Assert.IsFalse(minigame.IsResultVisible, "Todavía queda recorrido por dibujar");

        minigame.Tick(0.6f);
        minigame.ReleaseButton();

        Assert.IsTrue(minigame.IsResultVisible);
    }

    [Test]
    public void ResultExpiry_ClearsTheViewAndCompletesTheScanWithoutANewScan()
    {
        frontScreen.BeginFocus();
        HoldFor(2f);
        minigame.ReleaseButton();
        view.Refresh();
        Assert.IsTrue(view.IsClearMarkVisible(FrontTrack.Left));
        Assert.IsTrue(view.IsClearMarkVisible(FrontTrack.Right));

        var front = (FrontSensor)sensors.GetSensor(SensorType.Frente);
        Assert.IsTrue(front.IsScanActive);
        int scanId = front.CurrentScanId;
        minigame.Tick(3.1f);
        view.Refresh();

        Assert.IsFalse(view.IsClearMarkVisible(FrontTrack.Left));
        Assert.IsFalse(view.IsClearMarkVisible(FrontTrack.Right));
        Assert.AreEqual(0, view.VisibleDotCount(FrontTrack.Left));
        Assert.IsFalse(front.IsScanActive);
        Assert.AreEqual(scanId, front.CurrentScanId, "No se inicia otro escaneo solo");
        CollectionAssert.AreEqual(new[] { 76f }, solvedDistances);
    }

    [Test]
    public void FrontScan_LeavesExactlyThreeSecondsAfterTheDrawing()
    {
        frontScreen.BeginFocus();
        HoldFor(2f);
        minigame.ReleaseButton();

        var front = (FrontSensor)sensors.GetSensor(SensorType.Frente);
        Assert.IsTrue(front.IsScanActive);
        Assert.AreEqual(2f, front.CurrentScanElapsedTime, Tolerance);
        Assert.AreEqual(5f, front.TotalScanDuration, Tolerance);

        sensors.TickSensors(2.9f);
        Assert.IsTrue(front.IsScanActive);

        sensors.TickSensors(0.2f);
        Assert.IsFalse(front.IsScanActive, "El escaneo termina 3 s después del dibujo");
    }

    [Test]
    public void ResultHoldDuration_ComesFromTheFrontAdditionalDuration()
    {
        SensorConfig config = sensors.GetSensor(SensorType.Frente).Config;
        config.additionalDuration = 1.5f;

        HoldFor(1f);
        minigame.ReleaseButton();

        minigame.Tick(1.4f);
        Assert.IsTrue(minigame.IsResultVisible);
        minigame.Tick(0.2f);
        Assert.IsFalse(minigame.IsResultVisible);
    }

    [Test]
    public void ResultHold_ContinuesAndExpiresWhenTheScreenIsNotFocused()
    {
        frontScreen.BeginFocus();
        HoldFor(1f);
        minigame.ReleaseButton();
        frontScreen.EndFocus();

        Assert.IsTrue(minigame.IsResultVisible);
        minigame.Tick(3.1f);
        Assert.IsFalse(minigame.IsResultVisible);
        Assert.IsFalse(((FrontSensor)sensors.GetSensor(SensorType.Frente)).IsScanActive);
    }

    // ── S3-05: el resultado no se puede cancelar con el botón ──────────────

    [Test]
    public void NewPressWhileTheResultIsVisible_IsIgnored()
    {
        frontScreen.BeginFocus();
        HoldFor(2f);
        minigame.ReleaseButton();
        var front = (FrontSensor)sensors.GetSensor(SensorType.Frente);
        Assert.IsTrue(front.IsScanActive);
        int scanId = front.CurrentScanId;

        Assert.IsFalse(minigame.PressButton(), "Mientras el resultado está visible no se puede volver a jugar");

        Assert.IsTrue(minigame.IsResultVisible, "El resultado sigue a la vista");
        Assert.IsFalse(minigame.IsActive, "No se abre un intento nuevo");
        Assert.IsFalse(minigame.IsHolding, "La pulsación no inicia el sostenido");
        Assert.AreEqual(76f, minigame.CurrentDistance, Tolerance);
        Assert.AreEqual(TrackTraceResult.Clear, minigame.LeftTrace.Result);
        Assert.AreEqual(TrackTraceResult.Clear, minigame.RightTrace.Result);
        Assert.IsTrue(front.IsScanActive, "El escaneo en curso no se cancela");
        Assert.AreEqual(scanId, front.CurrentScanId, "Pulsar no inicia otro escaneo");
        CollectionAssert.AreEqual(new[] { 76f }, solvedDistances);

        view.Refresh();
        Assert.IsTrue(view.IsClearMarkVisible(FrontTrack.Left));
        Assert.IsTrue(view.IsClearMarkVisible(FrontTrack.Right));
    }

    [Test]
    public void HoldingTheButtonThroughTheResultHold_DoesNotStartANewAttempt()
    {
        frontScreen.BeginFocus();
        HoldFor(2f);
        minigame.ReleaseButton();
        Assert.IsTrue(minigame.IsResultVisible);

        // El jugador deja el botón pulsado todo el tiempo del escaneo: no debe abrir otro intento.
        Assert.IsFalse(minigame.PressButton());
        minigame.Tick(minigame.ResultHoldDuration + 0.1f);

        Assert.IsFalse(minigame.IsResultVisible);
        Assert.IsFalse(minigame.IsActive, "El intento no se reabre mientras el jugador siga pulsando");
        Assert.IsFalse(minigame.IsHolding);
        CollectionAssert.AreEqual(new[] { 76f }, solvedDistances);
    }

    [Test]
    public void AfterTheResultHoldExpires_CanCompleteANewActivation()
    {
        frontScreen.BeginFocus();
        HoldFor(2f);
        minigame.ReleaseButton();
        Assert.IsTrue(minigame.PressButton() == false, "Pulsar durante el resultado no hace nada");

        // Termina el tiempo del escaneo: la pantalla reabre el intento y el jugador puede volver a sostener.
        minigame.Tick(minigame.ResultHoldDuration + 0.1f);
        Assert.IsFalse(minigame.IsResultVisible);
        minigame.Begin();

        Assert.IsTrue(minigame.PressButton(), "Terminado el escaneo, la pulsación vuelve a sostener");
        minigame.Tick(1f);
        minigame.ReleaseButton();

        CollectionAssert.AreEqual(new[] { 76f, 38f }, solvedDistances);
        Assert.AreEqual(2, ((FrontSensor)sensors.GetSensor(SensorType.Frente)).CurrentScanId);
    }

    [Test]
    public void OldResultTimer_CannotClearTheNewAttempt()
    {
        frontScreen.BeginFocus();
        HoldFor(2f);
        minigame.ReleaseButton();
        minigame.Tick(2.9f);       // al resultado anterior le queda 0.1 s

        // El botón ya no descarta el resultado: la pulsación se ignora y el intento no se reabre.
        Assert.IsFalse(minigame.PressButton());
        Assert.IsTrue(minigame.IsResultVisible);

        minigame.Tick(0.2f);       // el resultado anterior expira
        Assert.IsFalse(minigame.IsResultVisible);
        Assert.IsFalse(minigame.IsActive, "El intento no se reabre solo: lo reabre la pantalla al enfocar");

        minigame.Begin();
        Assert.IsTrue(minigame.PressButton(), "Tras expirar el resultado, la pulsación vuelve a sostener");
        minigame.Tick(0.5f);

        Assert.IsTrue(minigame.IsHolding);
        Assert.IsTrue(minigame.IsActive);
        Assert.AreEqual(19f, minigame.CurrentDistance, Tolerance);
        Assert.AreEqual(TrackTraceResult.Tracing, minigame.LeftTrace.Result);
        Assert.IsFalse(((FrontSensor)sensors.GetSensor(SensorType.Frente)).IsScanActive);
        CollectionAssert.AreEqual(new[] { 76f }, solvedDistances);
    }

    [Test]
    public void CancelResult_WithVisibleResult_ReturnsTrueAndLeavesANewAttempt()
    {
        frontScreen.BeginFocus();
        HoldFor(2f);
        minigame.ReleaseButton();
        Assert.IsTrue(minigame.IsResultVisible);

        Assert.IsTrue(minigame.CancelResult());

        Assert.IsFalse(minigame.IsHolding);
        Assert.IsTrue(minigame.IsActive);
        Assert.IsFalse(minigame.IsResultVisible);
    }

    [Test]
    public void CancelDuringTheTrace_ClearsTheTraceWithoutSolving()
    {
        minigame.Begin();
        minigame.PressButton();
        minigame.Tick(1f);

        Assert.IsTrue(minigame.CancelResult());

        Assert.IsFalse(minigame.IsHolding);
        Assert.IsTrue(minigame.IsActive, "Queda un intento nuevo listo");
        Assert.AreEqual(0f, minigame.CurrentDistance);
        Assert.AreEqual(TrackTraceResult.None, minigame.LeftTrace.Result);
        Assert.AreEqual(TrackTraceResult.None, minigame.RightTrace.Result);
        Assert.IsEmpty(solvedDistances);
    }

    [Test]
    public void CancelResult_WithNothingToCancel_ReturnsFalse()
    {
        minigame.Begin();

        Assert.IsFalse(minigame.CancelResult());
        Assert.IsTrue(minigame.IsActive);
        Assert.IsFalse(minigame.IsHolding);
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
    public void PressingTheButton_RaisesOneClick_AndCompletingTheScanRaisesReset()
    {
        var cues = new List<string>();
        RecordCues(cues);
        minigame.Begin();

        Assert.IsTrue(minigame.PressButton());
        CollectionAssert.AreEqual(new[] { "click" }, cues);

        minigame.Tick(0.5f);
        minigame.ReleaseButton();
        cues.Clear(); // se aísla el acierto del trazado para observar solo el reinicio
        minigame.Tick(minigame.ResultHoldDuration + 0.1f); // completa el hold del resultado

        CollectionAssert.AreEqual(new[] { "reset" }, cues);
    }

    [Test]
    public void SolvingOnce_RaisesExactlyOneSuccessCue()
    {
        var cues = new List<string>();
        RecordCues(cues);
        minigame.Begin();

        Assert.IsTrue(minigame.PressButton());
        minigame.Tick(0.5f);
        minigame.ReleaseButton();

        Assert.AreEqual(1, cues.FindAll(cue => cue == "success").Count, "Un solo acierto");
        Assert.IsFalse(cues.Contains("error"), "Sin error al resolver");
    }

    [Test]
    public void BlockedTrack_RaisesErrorNotSuccess()
    {
        AddObstacleInFront(-0.95f, 50f, Rock);

        var cues = new List<string>();
        RecordCues(cues);
        minigame.Begin();

        minigame.PressButton();
        minigame.Tick(2f);
        minigame.ReleaseButton();

        Assert.AreEqual(1, cues.FindAll(cue => cue == "error").Count, "Un error");
        Assert.IsFalse(cues.Contains("success"), "Sin acierto cuando hay bloqueo");
    }

    [Test]
    public void CancellingResult_DoesNotRaiseReset()
    {
        var cues = new List<string>();
        RecordCues(cues);
        minigame.Begin();

        minigame.PressButton();
        minigame.Tick(0.5f);
        minigame.ReleaseButton();
        cues.Clear();

        Assert.IsTrue(minigame.CancelResult());
        CollectionAssert.AreEqual(new string[0], cues); // cancelar no es reiniciar
    }

    [Test]
    public void Detector_DetectsPitInFront_AsBlocked()
    {
        // Suelo que termina a 30 m frente al vehículo (pozo). En espacio mundial (no hijo del vehículo).
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Ground_Pit";
        Vector3 origin = vehicleGO.transform.TransformPoint(new Vector3(0f, -0.5f, 1.8f + 15f));
        ground.transform.position = origin;
        ground.transform.rotation = vehicleGO.transform.rotation;
        ground.transform.localScale = new Vector3(20f, 1f, 30f);
        obstacles.Add(ground);
        Physics.SyncTransforms();

        Assert.IsTrue(detector.TryDetectObstacle(FrontTrack.Left, 200f, out float d), "El pozo frontal se detecta");
        Assert.Greater(d, 0f);
    }

    [Test]
    public void Detector_StillIgnoresGroundAndSlopes()
    {
        AddObstacle(new Vector3(0f, -0.5f, 100f), new Vector3(10f, 1f, 220f), Quaternion.identity);
        AddObstacle(new Vector3(0f, 0.652f, 1.8f + 34.96f), new Vector3(3f, 0.4f, 10f), Quaternion.Euler(-10f, 0f, 0f));
        Physics.SyncTransforms();
        Assert.IsFalse(detector.TryDetectObstacle(FrontTrack.Left, 200f, out _), "El suelo plano no es obstáculo");
    }
}
