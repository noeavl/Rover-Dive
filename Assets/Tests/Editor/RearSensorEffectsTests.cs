// Assets/Tests/Editor/RearSensorEffectsTests.cs
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Pruebas del Sensor Trasero. S3-09: efectos del escaneo —consumo de energía (40 % durante 3 s),
/// incremento de Atracción (+5 %), incremento de Reacción (+2 %), modificación del Área de Atracción
/// (+100 % durante 10 s), ciclo de escaneo de 13 s con actualización continua a 40 fps e idempotencia
/// de efectos—. S3-07: el parpadeo de la línea del borde (el mismo efecto del Izquierdo), incluida su
/// cadencia real a 40 fps (R-S6).
/// </summary>
public class RearSensorEffectsTests
{
    private const float Tolerance = 1e-3f;
    private static readonly Vector3 VehiclePosition = new Vector3(300f, 0f, 0f);

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private RearTerrainScanner scanner;
    private SensorScreen rearScreen;
    private RearSensorMinigame minigame;
    private RearSensorScreenView view;
    private SensorEffectsManager manager;
    private FakeEnergySource energy;
    private FakeAttention attention;
    private FakeReaction reaction;
    private GameObject groundRoot;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "RearEffectsTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_RearEffects_Test");
        vehicleGO.transform.position = VehiclePosition;
        var body = vehicleGO.AddComponent<BoxCollider>();
        body.size = new Vector3(2.4f, 2f, 3.5f);
        body.center = new Vector3(0f, 1f, 0f);
        scanner = vehicleGO.AddComponent<RearTerrainScanner>();
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        // Pantalla del Trasero (S3-08): sobre ella vive la vista cuyo parpadeo del contorno (S3-07)
        // se prueba aquí, igual que la del Izquierdo en LeftSensorEffectsTests.
        var seat = new GameObject("PlayerSeat");
        seat.transform.SetParent(vehicleGO.transform, false);
        seat.transform.localPosition = new Vector3(0f, 1f, 0f);
        SensorScreen[] screens = ProvisionalSensorScreens.Build(seat.transform, sensors);
        rearScreen = screens.First(screen => screen.SensorType == SensorType.Trasero);
        minigame = rearScreen.GetComponent<RearSensorMinigame>();
        view = rearScreen.GetComponent<RearSensorScreenView>();
        minigame.SetRandomSeed(1234);

        groundRoot = new GameObject("Ground_RearEffects_Test");
        groundRoot.transform.SetPositionAndRotation(VehiclePosition, Quaternion.identity);
        Physics.SyncTransforms();

        energy = new FakeEnergySource();
        attention = new FakeAttention();
        reaction = new FakeReaction();

        manager = vehicleGO.AddComponent<SensorEffectsManager>();
        manager.LogImpacts = false;
        manager.Bind(sensors, energy, attention, reaction);
    }

    [TearDown]
    public void TearDown()
    {
        if (groundRoot != null) Object.DestroyImmediate(groundRoot);
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    [Test]
    public void RearScan_AppliesAllFourEffects_ExactlyOnce()
    {
        // Arrange: ratio base 3 u/s -> 40% x 3 = 1.2 u/s durante 3 s = 3.6 u
        energy.CurrentConsumptionRatio = 3f;
        energy.CurrentEnergy = 1000f;

        var rear = sensors.GetSensor(SensorType.Trasero);
        Assert.IsTrue(rear.NotifyMinigameCompleted());

        // Act: 40 actualizaciones de 40 fps (1 segundo) + el manager consume energia
        for (int i = 0; i < 40; i++)
        {
            rear.Tick(0.025f);
            manager.Tick(0.025f);
        }

        // Assert: efectos registrados una sola vez
        Assert.AreEqual(1, manager.AppliedScanCount);
        // Atraccion: +5 %
        Assert.AreEqual(1, attention.AttractionIncreases.Count, "Solo una llamada a IncreaseAttraction");
        Assert.AreEqual(5f, attention.AttractionIncreases[0], Tolerance);
        // Reaccion: +2 %
        Assert.AreEqual(1, reaction.ReactionIncreases.Count, "Solo una llamada a IncreaseReaction");
        Assert.AreEqual(2f, reaction.ReactionIncreases[0], Tolerance);
        // Area de Atraccion: +100 % durante 10 s
        Assert.AreEqual(1, attention.AreaModifications.Count, "Solo una modificacion de Area");
        Assert.AreEqual(100f, attention.AreaModifications[0].percentage, Tolerance);
        Assert.AreEqual(10f, attention.AreaModifications[0].duration, Tolerance);
        // Energia: 40 % x 3 u/s x 1 s consumido = 1.2 u consumidas (quedan ~998.8 u)
        Assert.AreEqual(1.2f, manager.GetLastImpact(SensorType.Trasero).EnergyConsumed, Tolerance);
        Assert.AreEqual(998.8f, energy.CurrentEnergy, 0.01f);
    }

    [Test]
    public void RearScan_EnergyConsumption_FullThreeSeconds()
    {
        energy.CurrentConsumptionRatio = 3f;
        energy.CurrentEnergy = 1000f;

        sensors.GetSensor(SensorType.Trasero).NotifyMinigameCompleted();

        // Consumir los 3 s completos
        manager.Tick(20f);

        var impact = manager.GetLastImpact(SensorType.Trasero);
        Assert.AreEqual(3.6f, impact.EnergyConsumed, Tolerance); // 40% x 3 u/s x 3 s
        Assert.AreEqual(996.4f, energy.CurrentEnergy, Tolerance);
        Assert.IsFalse(impact.IsConsuming);
    }

    [Test]
    public void RearScan_ReturnsToInactive_After13Seconds()
    {
        var rear = sensors.GetSensor(SensorType.Trasero);
        rear.NotifyMinigameCompleted();
        Assert.IsTrue(rear.IsScanActive);

        // Tick de exactamente 13 s
        rear.Tick(13f);

        Assert.IsFalse(rear.IsScanActive, "El sensor debe volver a Inactive al cumplirse 13 s");
    }

    [Test]
    public void RearScan_AttractionArea_ExpiresAfter10Seconds()
    {
        var provisionalAttention = vehicleGO.AddComponent<ProvisionalEnvironmentAttention>();
        provisionalAttention.Configure(100, 100, 20f);
        manager.Bind(sensors, energy, provisionalAttention, reaction);

        sensors.GetSensor(SensorType.Trasero).NotifyMinigameCompleted();

        // Antes de los 10 s el area esta expandida (20 m x (1 + 100/100) = 40 m)
        Assert.AreEqual(40f, provisionalAttention.CurrentAttractionRadius, Tolerance);

        provisionalAttention.Tick(10f);

        // Despues de los 10 s el area vuelve al radio base
        Assert.AreEqual(20f, provisionalAttention.CurrentAttractionRadius, Tolerance);
        Assert.AreEqual(0, provisionalAttention.ActiveAreaModifierCount);
    }

    [Test]
    public void RearScan_40FpsUpdates_DoNotReapplyEffects()
    {
        var rear = sensors.GetSensor(SensorType.Trasero);
        rear.NotifyMinigameCompleted();

        // 520 ticks de 0.025 s = 13 s nominales (520 actualizaciones de 40 fps)
        for (int i = 0; i < 520; i++)
        {
            rear.Tick(0.025f);
            manager.Tick(0.025f);
        }

        // Un tick adicional absorbe la imprecision flotante de 520 sumas y completa los 13s
        rear.Tick(0.025f);

        Assert.AreEqual(1, manager.AppliedScanCount);
        Assert.AreEqual(1, attention.AttractionIncreases.Count);
        Assert.AreEqual(1, reaction.ReactionIncreases.Count);
        Assert.AreEqual(1, attention.AreaModifications.Count);
        Assert.IsFalse(rear.IsScanActive, "El sensor volvio a Inactive al cumplirse 13 s");
    }

    // ── Helpers del barranco trasero y del minijuego ───────────────────────

    /// <summary>Sensor Trasero bajo prueba.</summary>
    private SensorBase RearSensor => sensors.GetSensor(SensorType.Trasero);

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

    /// <summary>Pulsa las casillas del 1, luego del 2 y luego del 3: resuelve el minijuego y arranca el escaneo.</summary>
    private void Solve()
    {
        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(1)));
        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(2)));
        Assert.AreEqual(CellSelectionOutcome.Solved, minigame.SelectCell(IndexOf(3)));
        Assert.IsTrue(RearSensor.IsScanActive, "Resolver el minijuego inicia el escaneo");
    }

    // ── S3-07: el parpadeo de la línea del borde (el mismo efecto del Izquierdo) ──

    [Test]
    public void RearContourBlink_FirstTrace_DoesNotBlink()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        int drawn = view.CurrentScan.ContourSegments.Count;
        Assert.Greater(drawn, 0, "Con el barranco, el Trasero dibuja la línea del borde");
        Assert.IsFalse(view.IsContourBlinking, "El primer trazado de un escaneo no parpadea");
        Assert.AreEqual(drawn, view.VisibleContourSegmentCount, "La línea aparece completa, sin parpadeo");
    }

    [Test]
    public void RearContourBlink_OnScanUpdate_TurnsTheLineOffForOneTenthAndBackOn()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        int drawn = view.CurrentScan.ContourSegments.Count;
        Assert.Greater(drawn, 0);

        // Una actualización informativa del escaneo (las de 40 fps del Doppler) enciende el parpadeo…
        sensors.TickSensors(0.05f);
        view.Refresh();
        Assert.IsTrue(view.IsContourBlinking, "Cada actualización marca el parpadeo");
        Assert.AreEqual(0, view.VisibleContourSegmentCount, "El parpadeo apaga la línea entera");

        // …y a los 0.1 s vuelve tal como estaba (sin volver a tocar el escáner: solo avanza la vista).
        view.Tick(SensorMapView.ContourBlink.Duration);
        view.Refresh();
        Assert.IsFalse(view.IsContourBlinking);
        Assert.AreEqual(drawn, view.VisibleContourSegmentCount, "La línea vuelve tal como estaba");
    }

    [Test]
    public void RearContourBlink_WithALongFrame_IsConsumedInsteadOfLeavingTheLineOff()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        int drawn = view.CurrentScan.ContourSegments.Count;

        sensors.TickSensors(0.05f);
        view.Refresh();
        Assert.IsTrue(view.IsContourBlinking);

        // Un cuadro largo (0.3 s > 0.1 s) consume el parpadeo completo, no lo deja a medias.
        view.Tick(0.3f);
        view.Refresh();
        Assert.IsFalse(view.IsContourBlinking);
        Assert.AreEqual(drawn, view.VisibleContourSegmentCount, "La línea vuelve completa tras consumir el parpadeo");
    }

    [Test]
    public void RearContourBlink_DoesNotSurviveTheEndOfTheScan()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();

        // El parpadeo arranca con una actualización…
        sensors.TickSensors(0.05f);
        view.Refresh();
        Assert.IsTrue(view.IsContourBlinking);

        // …y al terminar el escaneo no queda ningún parpadeo pendiente: la línea no se queda apagada.
        sensors.TickSensors(14f);
        view.Refresh();
        Assert.IsFalse(RearSensor.IsScanActive);
        Assert.IsFalse(view.IsContourBlinking, "El parpadeo no sobrevive al final del escaneo");
        Assert.IsFalse(view.IsMapVisible, "Y el mapa se apaga sin dejar la línea colgada");
    }

    [Test]
    public void RearContourBlink_AtFortyFps_KeepsTheLineVisibleMostOfTheTime()
    {
        // El Trasero emite una actualización informativa cada 0.025 s (40 fps). Sin un piso de
        // separación entre destellos, cada una rearmaría el parpadeo de 0.1 s antes de que termine y la
        // línea quedaría apagada durante todo el escaneo. Con el piso (R-S6) destella a un ritmo
        // perceptible y se ve el resto del tiempo. Esta prueba intercala las actualizaciones reales del
        // sensor a su cadencia (las otras avanzan el reloj a mano sin intercalarlas, y por eso no
        // detectaban el defecto).
        scanner.ConfigureCoverage(40f, 70f);
        AddRearCliff();
        rearScreen.BeginFocus();
        Solve();
        view.Refresh();
        int drawn = view.CurrentScan.ContourSegments.Count;
        Assert.Greater(drawn, 0, "Con el barranco, el Trasero dibuja la línea del borde");

        const float step = 0.025f; // un cuadro a 40 fps
        const int frames = 80;     // 2 s de escaneo
        int visibleFrames = 0;
        int flashes = 0;
        bool wasBlinking = false;
        for (int i = 0; i < frames; i++)
        {
            sensors.TickSensors(step);
            view.Tick(step);
            view.Refresh();

            bool blinking = view.IsContourBlinking;
            if (blinking)
            {
                Assert.AreEqual(0, view.VisibleContourSegmentCount, "El destello apaga la línea entera");
            }
            else
            {
                visibleFrames++;
            }

            if (blinking && !wasBlinking)
            {
                flashes++;
            }

            wasBlinking = blinking;
        }

        Assert.IsTrue(RearSensor.IsScanActive, "Los 2 s caben en el escaneo de 13 s");
        Assert.Greater(visibleFrames, frames / 2, "La línea del borde se ve la mayor parte del tiempo");
        Assert.GreaterOrEqual(flashes, 4, "Destella a un ritmo perceptible (≈2 veces por segundo)");
        Assert.LessOrEqual(flashes, 6, "Y no más rápido que el piso de separación (0.4 s)");
    }
}
