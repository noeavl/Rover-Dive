// Assets/Tests/Editor/FrontSensorEffectsTests.cs
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-05 — Efectos únicos del Sensor Frente: energía (20 % del Ratio durante 1 s) y Atracción
/// (2 % de la cantidad actual, redondeada) aplicados una sola vez por activación válida, sin
/// Reacción ni Área. Cubre además que la lectura de 3 s y el abandono no repiten ni devuelven los
/// efectos ya aplicados. El minijuego se resuelve con el clasificador de figuras de la Tarea 2.
/// </summary>
public class FrontSensorEffectsTests
{
    private const float Tolerance = 1e-3f;
    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private SensorScreen frontScreen;
    private ShapeClassificationMinigame minigame;
    private SensorEffectsManager manager;
    private FakeEnergySource energy;
    private ProvisionalEnvironmentAttention attention;
    private FakeReaction reaction;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "FrontSensorEffects_" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in System.Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_S3-05_Effects");
        vehicleGO.transform.position = new Vector3(200f, 0f, 0f);
        vehicleGO.AddComponent<FrontTrackDetector>();
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        var screenGO = new GameObject("FrontScreen");
        screenGO.transform.SetParent(vehicleGO.transform, false);
        minigame = screenGO.AddComponent<ShapeClassificationMinigame>();
        frontScreen = screenGO.AddComponent<SensorScreen>();
        frontScreen.Configure(SensorType.Frente, sensors, null, null);

        energy = new FakeEnergySource();
        attention = vehicleGO.AddComponent<ProvisionalEnvironmentAttention>();
        attention.Configure(50, 100);
        reaction = new FakeReaction();
        manager = vehicleGO.AddComponent<SensorEffectsManager>();
        manager.LogImpacts = false;
        manager.Bind(sensors, energy, attention, reaction);

        frontScreen.BeginFocus();
    }

    [TearDown]
    public void TearDown()
    {
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    /// <summary>Envía las seis figuras por su recuadro correcto: el Frente resuelve con distancia 0.</summary>
    private void Solve()
    {
        for (int i = 0; i < ShapeClassificationMinigame.FigureCount; i++)
        {
            minigame.PressBox(minigame.CurrentShape);
        }
    }

    [Test]
    public void ValidFrontActivation_ConsumesTwentyPercentOfTheRatioForOneSecond()
    {
        Solve();
        manager.Tick(1f);

        var impact = manager.GetLastImpact(SensorType.Frente);
        Assert.AreEqual(999.4f, energy.CurrentEnergy, Tolerance);  // 3 u/s × 20% × 1 s
        Assert.AreEqual(0.6f, impact.EnergyRatePerSecond, Tolerance);
        Assert.AreEqual(0.6f, impact.EnergyConsumed, Tolerance);
        Assert.AreEqual(1f, impact.EnergyConsumptionDuration, Tolerance);
        Assert.AreEqual(0, manager.ActiveConsumptionCount);
    }

    [Test]
    public void FrontEnergyConsumption_IsNotExtendedByTheThreeSecondScan()
    {
        Solve();
        manager.Tick(1f);
        Assert.AreEqual(999.4f, energy.CurrentEnergy, Tolerance);

        sensors.TickSensors(3.1f);       // termina la lectura de 3 s
        manager.Tick(5f);

        Assert.AreEqual(999.4f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(0, manager.ActiveConsumptionCount);
    }

    [Test]
    public void EnergyConsumption_UsesTheCurrentRatio()
    {
        energy.CurrentConsumptionRatio = 6f;
        Solve();
        manager.Tick(1f);

        Assert.AreEqual(998.8f, energy.CurrentEnergy, Tolerance);  // 6 u/s × 20% × 1 s
    }

    [Test]
    public void ValidFrontActivation_AddsRoundedTwoPercentOfTheCurrentAttractionOnce()
    {
        Solve();

        Assert.AreEqual(51, attention.CurrentAttractionAmount);    // 2% de 50 = 1
        Assert.AreEqual(1f, manager.GetLastImpact(SensorType.Frente).AttractionAdded, Tolerance);
        Assert.AreEqual(1, attention.AttractionIncreaseCount);

        sensors.TickSensors(3.1f);

        Assert.AreEqual(51, attention.CurrentAttractionAmount, "La lectura no repite Atracción");
        Assert.AreEqual(1, attention.AttractionIncreaseCount);
    }

    [Test]
    public void FrontActivation_AddsNoReactionNorAreaModifier()
    {
        Solve();

        Assert.IsEmpty(reaction.ReactionIncreases);
        Assert.AreEqual(0, attention.AreaModificationCount);
        Assert.AreEqual(0, attention.ActiveAreaModifierCount);
        Assert.AreEqual(0f, attention.TotalAreaAdded);
        Assert.AreEqual(0f, manager.GetLastImpact(SensorType.Frente).ReactionAdded);
        Assert.AreEqual(0f, manager.GetLastImpact(SensorType.Frente).AreaAdded);
    }

    [Test]
    public void LeavingTheScreenAfterActivation_DoesNotRefundEnergyNorAttraction()
    {
        Solve();
        manager.Tick(0.5f);
        Assert.AreEqual(999.7f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(51, attention.CurrentAttractionAmount);

        frontScreen.EndFocus();          // el escaneo sigue su curso
        manager.Tick(0.5f);              // el consumo de 1 s termina igual

        Assert.AreEqual(999.4f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(51, attention.CurrentAttractionAmount);
        Assert.AreEqual(1, attention.AttractionIncreaseCount);
        Assert.AreEqual(1, manager.AppliedScanCount);
    }

    [Test]
    public void AbortingBeforeSolving_AppliesNoEffects()
    {
        minigame.PressBox(minigame.CurrentShape);
        minigame.PressBox(minigame.CurrentShape);
        minigame.Abort();

        manager.Tick(1f);
        Assert.AreEqual(1000f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(50, attention.CurrentAttractionAmount);
        Assert.AreEqual(0, manager.AppliedScanCount);
    }

    [Test]
    public void SecondValidActivation_AppliesTheEffectsAgain()
    {
        Solve();
        manager.Tick(1f);
        sensors.TickSensors(3.1f);       // termina la lectura
        minigame.Begin();                // en runtime lo hace SensorScreen

        Solve();
        manager.Tick(1f);

        Assert.AreEqual(998.8f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(52, attention.CurrentAttractionAmount);    // 51 + 2% de 51 = 52
        Assert.AreEqual(2, attention.AttractionIncreaseCount);
        Assert.AreEqual(2, manager.AppliedScanCount);
    }
}