// Assets/Tests/Editor/LeftSensorEffectsTests.cs
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-07 — Actualizaciones de la línea del terreno durante el escaneo del Sensor Izquierdo y efectos
/// sobre energía, Atracción, Reacción y Área de Atracción. Cada escaneo arranca desde el minijuego de
/// patrón real (S3-06). El vehículo de prueba se coloca lejos de cualquier objeto de SampleScene
/// (x = 400 m) y cada prueba construye su propio suelo y sus propios Interesados.
/// </summary>
public class LeftSensorEffectsTests
{
    private const float Tolerance = 1e-3f;
    private const float BaseAreaRadius = 20f;
    private static readonly Vector3 VehiclePosition = new Vector3(400f, 0f, 0f);

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private SensorScreen leftScreen;
    private LeftSensorMinigame minigame;
    private LeftSensorScreenView view;
    private SensorEffectsManager manager;
    private FakeEnergySource energy;
    private ProvisionalEnvironmentAttention attention;
    private ProvisionalEnemyReaction reaction;
    private GameObject groundRoot;
    private GameObject interestedRoot;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "LeftSensorEffectsTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_S3-07_Test");
        vehicleGO.transform.position = VehiclePosition;
        var body = vehicleGO.AddComponent<BoxCollider>();
        body.size = new Vector3(2.4f, 2f, 3.5f);
        body.center = new Vector3(0f, 1f, 0f);
        vehicleGO.AddComponent<LateralTerrainScanner>();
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

        energy = new FakeEnergySource();
        attention = vehicleGO.AddComponent<ProvisionalEnvironmentAttention>();
        attention.Configure(100, 100, BaseAreaRadius);
        reaction = vehicleGO.AddComponent<ProvisionalEnemyReaction>();

        manager = vehicleGO.AddComponent<SensorEffectsManager>();
        manager.LogImpacts = false;
        manager.Bind(sensors, energy, attention, reaction);

        // Suelo firme plano: el escaneo encuentra cobertura sin bordes salvo que la prueba añada un barranco.
        groundRoot = new GameObject("Ground_S3-07_Test");
        groundRoot.transform.SetPositionAndRotation(VehiclePosition, Quaternion.identity);
        AddGround(-100f, 100f, -100f, 100f);

        interestedRoot = new GameObject("Interested_S3-07_Test");
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        if (interestedRoot != null) Object.DestroyImmediate(interestedRoot);
        if (groundRoot != null) Object.DestroyImmediate(groundRoot);
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    private SensorBase LeftSensor => sensors.GetSensor(SensorType.Izquierdo);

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

    /// <summary>Interesado a <paramref name="lateralDistance"/> metros a la izquierda del vehículo.</summary>
    private ProvisionalInterested AddInterested(float lateralDistance, int initialReaction)
    {
        var go = new GameObject("Interested_" + lateralDistance);
        go.transform.SetParent(interestedRoot.transform, false);
        go.transform.position = VehiclePosition - Vector3.right * lateralDistance;

        ProvisionalInterested interested = go.AddComponent<ProvisionalInterested>();
        interested.Configure(initialReaction);
        return interested;
    }

    private Vector2 Point(int index) => minigame.GetPointPosition(index);

    /// <summary>Enfoca la pantalla y resuelve el patrón, con lo que arranca el escaneo del sensor.</summary>
    private void StartScan()
    {
        leftScreen.BeginFocus();
        minigame.Pattern.SetTargets(0, 4, 8);
        minigame.PointerDown(Point(0));
        minigame.PointerMove(Point(4));
        Assert.AreEqual(PatternStrokeOutcome.Solved, minigame.PointerMove(Point(8)), "El patrón debe resolverse");
        Assert.IsTrue(LeftSensor.IsScanActive, "Resolver el patrón inicia el escaneo");
        view.Refresh();
    }

    /// <summary>Avanza el escaneo y la vista en pasos de <paramref name="step"/> segundos.</summary>
    private void Advance(float seconds, float step = 1f / 60f)
    {
        for (float elapsed = 0f; elapsed < seconds; elapsed += step)
        {
            sensors.TickSensors(step);
            manager.Tick(step);
            attention.Tick(step);
            view.Tick(step);
            view.Refresh();
        }
    }

    // ── Escenario 1: Actualizaciones durante el escaneo ─────────────────────

    [Test]
    public void LeftScan_ResamplesTheTerrainOnceAtEachOfTheThreeUpdates()
    {
        StartScan();
        Assert.AreEqual(1, view.TerrainScanCount, "El escaneo arranca con un sondeo del terreno");

        Advance(1.05f);
        Assert.AreEqual(1, LeftSensor.UpdateCountInCurrentScan);
        Assert.AreEqual(2, view.TerrainScanCount, "La actualización de 1 s re-sondea el terreno");

        Advance(1f);
        Assert.AreEqual(2, LeftSensor.UpdateCountInCurrentScan);
        Assert.AreEqual(3, view.TerrainScanCount);

        Advance(1f);
        Assert.AreEqual(3, LeftSensor.UpdateCountInCurrentScan);
        Assert.AreEqual(4, view.TerrainScanCount, "Sondeo inicial + 3 actualizaciones");
    }

    [Test]
    public void LeftScan_ReturnsToTheInitialStateAfterFourSeconds()
    {
        StartScan();
        Advance(3.5f);
        Assert.IsTrue(LeftSensor.IsScanActive);
        Assert.AreEqual(3, LeftSensor.UpdateCountInCurrentScan, "Las 3 actualizaciones caben en los 4 s");

        Advance(1f);
        Assert.IsFalse(LeftSensor.IsScanActive, "A los 4 s el sensor vuelve al estado inicial");
        Assert.AreEqual(SensorStage.Inactive, LeftSensor.CurrentStage);
        Assert.IsFalse(view.IsMapVisible, "Y el mapa se apaga");
        Assert.AreEqual(4, view.TerrainScanCount, "El final del escaneo no re-sondea");
    }

    [Test]
    public void ContourBlink_TurnsTheLineOffForOneTenthAndBackOn()
    {
        AddLeftCliffAndRestart();

        // Con el barranco, la línea amarilla del borde está encendida: un tramo por par de muestras
        // vecinas con borde en ambos extremos.
        int drawn = view.CurrentScan.ContourSegments.Count;
        Assert.AreEqual(drawn, view.VisibleContourSegmentCount, "El izquierdo dibuja el borde que tocó el rayo");
        Assert.IsFalse(view.IsContourBlinking);

        // El parpadeo (S3-07) apaga la línea entera un instante en cada actualización…
        Advance(1.05f);
        Assert.IsTrue(view.IsContourBlinking, "Cada actualización marca el parpadeo");
        Assert.AreEqual(0, view.VisibleContourSegmentCount, "El parpadeo apaga la línea entera");

        Advance(0.2f);
        Assert.IsFalse(view.IsContourBlinking);
        Assert.AreEqual(drawn, view.VisibleContourSegmentCount, "Y la vuelve a encender tal como estaba");
    }

    [Test]
    public void Blink_DoesNotSurviveTheEndOfTheScan()
    {
        AddLeftCliffAndRestart();

        // Un paso largo cae justo después de la tercera actualización: el parpadeo arranca…
        Advance(3.05f);
        Assert.IsTrue(view.IsContourBlinking);

        // …y al terminar el escaneo no queda ningún parpadeo pendiente para el siguiente.
        Advance(1.5f);
        Assert.IsFalse(LeftSensor.IsScanActive);
        Assert.IsFalse(view.IsContourBlinking, "El parpadeo no sobrevive al final del escaneo");
    }

    [Test]
    public void Blink_WithALongFrame_IsConsumedInsteadOfLeavingTheLineOff()
    {
        AddLeftCliffAndRestart();
        int drawn = view.CurrentScan.ContourSegments.Count;

        sensors.TickSensors(1.05f);
        view.Refresh();
        Assert.IsTrue(view.IsContourBlinking);

        // Un cuadro largo (0.3 s > 0.1 s) consume el parpadeo completo, no lo deja a medias.
        view.Tick(0.3f);
        view.Refresh();
        Assert.IsFalse(view.IsContourBlinking);
        Assert.AreEqual(drawn, view.VisibleContourSegmentCount, "La línea vuelve completa tras consumir el parpadeo");
    }

    /// <summary>Rehace el escaneo con un barranco a la izquierda, para que haya línea de contorno.</summary>
    private void AddLeftCliffAndRestart()
    {
        Object.DestroyImmediate(groundRoot);
        groundRoot = new GameObject("Ground_S3-07_Cliff");
        groundRoot.transform.SetPositionAndRotation(VehiclePosition, Quaternion.identity);
        AddGround(-10f, 100f, -100f, 100f);
        Physics.SyncTransforms();

        StartScan();
        Assert.IsTrue(view.CurrentScan.HasEdge, "Con el barranco hay borde de terreno firme");
    }

    // ── Escenario 2: Consumo de energía ────────────────────────────────────

    [Test]
    public void LeftScan_ConsumesHundredPercentOfTheRatioDuringOneSecond()
    {
        StartScan();

        SensorImpactRecord impact = manager.GetLastImpact(SensorType.Izquierdo);
        // El doble FakeEnergySource fija su CurrentConsumptionRatio en 3 u/s: es un valor arbitrario
        // del stub (el ratio vigente del GDD es 12 u/s, VehicleEnergySettings). Toda esta aritmética
        // depende de ese 3, así que no se toca.
        Assert.AreEqual(3f, impact.ConsumptionRatio, Tolerance, "Ratio del doble FakeEnergySource (3 u/s): valor arbitrario del stub, no el del GDD");
        Assert.AreEqual(3f, impact.EnergyRatePerSecond, Tolerance, "100 % del ratio del doble (3 u/s)");
        Assert.AreEqual(3f, impact.EnergyPlanned, Tolerance, "3 u/s durante 1 s (valor del doble, no del GDD)");

        Advance(1f);
        Assert.AreEqual(3f, impact.EnergyConsumed, Tolerance);
        Assert.AreEqual(997f, energy.CurrentEnergy, Tolerance);
    }

    [Test]
    public void LeftEnergyConsumption_IsNotExtendedByTheRestOfTheScan()
    {
        StartScan();
        Advance(4f);

        Assert.AreEqual(3f, manager.TotalEnergyConsumed, Tolerance, "Solo 1 s de consumo, no los 4 s");
        Assert.AreEqual(0, manager.ActiveConsumptionCount);
    }

    // ── Escenario 3: Atención y reacción del entorno ───────────────────────

    [Test]
    public void LeftScan_AddsRoundedTwoPercentOfTheCurrentAttractionOnce()
    {
        StartScan();

        Assert.AreEqual(102, attention.CurrentAttractionAmount, "2 % de 100 redondeado = 2");
        Assert.AreEqual(1, attention.AttractionIncreaseCount);
        Assert.AreEqual(2f, manager.GetLastImpact(SensorType.Izquierdo).AttractionAdded, Tolerance);
    }

    [Test]
    public void Reaction_OnlyReachesInterestedInsideTheAttractionArea()
    {
        ProvisionalInterested inside = AddInterested(10f, 50);
        ProvisionalInterested outside = AddInterested(100f, 50);

        StartScan();

        Assert.AreEqual(52, inside.CurrentReaction, "4 % de 50 redondeado = 2");
        Assert.AreEqual(50, outside.CurrentReaction, "Fuera del Área no recibe Reacción");
        Assert.AreEqual(1, reaction.LastReachedCount);
        Assert.AreEqual(1, reaction.LastInsideAreaCount);
        Assert.AreEqual(2f, manager.GetLastImpact(SensorType.Izquierdo).ReactionAdded, Tolerance);
    }

    [Test]
    public void Reaction_IsRoundedPerInterested()
    {
        ProvisionalInterested low = AddInterested(5f, 10);
        ProvisionalInterested high = AddInterested(8f, 75);

        StartScan();

        Assert.AreEqual(10, low.CurrentReaction, "4 % de 10 = 0.4, redondea a 0");
        Assert.AreEqual(0, low.ReactionIncreaseCount);
        Assert.AreEqual(78, high.CurrentReaction, "4 % de 75 = 3");
        Assert.AreEqual(1, reaction.LastReachedCount, "Solo cuenta quien subió de verdad");
        Assert.AreEqual(2, reaction.LastInsideAreaCount, "Los dos estaban dentro del Área");
        Assert.AreEqual(3f, manager.GetLastImpact(SensorType.Izquierdo).ReactionAdded, Tolerance);
    }

    [Test]
    public void Reaction_UsesTheAreaRadiusBeforeTheScanExpandsIt()
    {
        StartScan();

        Assert.AreEqual(BaseAreaRadius, manager.GetLastImpact(SensorType.Izquierdo).AttractionAreaRadius, Tolerance);
        Assert.AreEqual(BaseAreaRadius * 1.8f, attention.CurrentAttractionRadius, Tolerance);
    }

    [Test]
    public void AttractionArea_ReturnsToTheBaseRadiusAfterEightSeconds()
    {
        StartScan();
        Assert.AreEqual(BaseAreaRadius * 1.8f, attention.CurrentAttractionRadius, Tolerance, "+80 % instantáneo");
        Assert.AreEqual(1, attention.ActiveAreaModifierCount);

        attention.Tick(7.9f);
        Assert.AreEqual(BaseAreaRadius * 1.8f, attention.CurrentAttractionRadius, Tolerance, "Sigue vigente antes de los 8 s");

        attention.Tick(0.2f);
        Assert.AreEqual(BaseAreaRadius, attention.CurrentAttractionRadius, Tolerance, "A los 8 s vuelve a la normalidad");
        Assert.AreEqual(0, attention.ActiveAreaModifierCount);
    }

    // ── Regla: los efectos se aplican una sola vez por escaneo ─────────────

    [Test]
    public void ThreeUpdates_DoNotReapplyTheEffects()
    {
        ProvisionalInterested inside = AddInterested(10f, 50);

        StartScan();
        Advance(3.5f);

        Assert.AreEqual(3, LeftSensor.UpdateCountInCurrentScan);
        Assert.AreEqual(1, manager.AppliedScanCount, "Las actualizaciones no son escaneos nuevos");
        Assert.AreEqual(1, attention.AttractionIncreaseCount);
        Assert.AreEqual(102, attention.CurrentAttractionAmount);
        Assert.AreEqual(1, reaction.ReactionIncreaseCount);
        Assert.AreEqual(52, inside.CurrentReaction);
        Assert.AreEqual(1, attention.AreaModificationCount);
        Assert.AreEqual(3f, manager.TotalEnergyConsumed, Tolerance);
    }

    [Test]
    public void ASecondScan_AppliesTheEffectsAgainWithANewScanId()
    {
        StartScan();
        Advance(4.5f);
        Assert.IsFalse(LeftSensor.IsScanActive);

        StartScan();

        Assert.AreEqual(2, LeftSensor.CurrentScanId);
        Assert.AreEqual(2, manager.AppliedScanCount);
        Assert.AreEqual(2, attention.AttractionIncreaseCount);
        Assert.AreEqual(104, attention.CurrentAttractionAmount, "2 % de 102 redondeado = 2");

        // El consumo del segundo escaneo se descuenta a lo largo de su propio segundo.
        Advance(1f);
        Assert.AreEqual(6f, manager.TotalEnergyConsumed, Tolerance, "3 u por escaneo");
    }

    // ── Interesados provisionales de la cabina de pruebas ──────────────────

    [Test]
    public void ProvisionalInterestedTargets_PlacesOneInsideAndOneOnlyInsideTheExpandedArea()
    {
        Object.DestroyImmediate(interestedRoot);
        interestedRoot = ProvisionalInterestedTargets.Build(vehicleGO.transform);

        ProvisionalInterested[] targets = interestedRoot.GetComponentsInChildren<ProvisionalInterested>();
        Assert.AreEqual(2, targets.Length);

        float expanded = BaseAreaRadius * 1.8f;
        Assert.Less(ProvisionalInterestedTargets.InsideDistance, BaseAreaRadius, "Uno dentro del Área normal");
        Assert.Greater(ProvisionalInterestedTargets.OutsideDistance, BaseAreaRadius, "Y otro fuera del Área normal…");
        Assert.Less(ProvisionalInterestedTargets.OutsideDistance, expanded, "…pero dentro del Área expandida");

        StartScan();
        Assert.AreEqual(1, reaction.LastInsideAreaCount, "Con el Área normal solo entra el primero");
    }
}
