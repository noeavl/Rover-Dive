// Assets/Tests/Editor/SensorEffectsManagerTests.cs
using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

/// <summary>
/// S3-02 — Conexión de los sensores con la energía, la atención del entorno y la reacción
/// del enemigo a través de la conexión única central <see cref="SensorEffectsManager"/>.
/// </summary>
public class SensorEffectsManagerTests
{
    private const float Tolerance = 1e-3f;

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private SensorEffectsManager manager;
    private FakeEnergySource energy;
    private FakeAttention attention;
    private FakeReaction reaction;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "SensorEffectsTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_SensorEffects_Test");
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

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
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    private SensorBase Sensor(SensorType type) => sensors.GetSensor(type);

    private void CompleteMinigame(SensorType type)
    {
        Assert.IsTrue(Sensor(type).NotifyMinigameCompleted(type == SensorType.Frente ? 100f : 0f));
    }

    // ── Escenario 1: Conexión con la energía ───────────────────────────────

    [Test]
    public void LeftScan_ConsumesHundredPercentOfRatioDuringOneSecond()
    {
        CompleteMinigame(SensorType.Izquierdo);
        manager.Tick(1f);

        Assert.AreEqual(997f, energy.CurrentEnergy, Tolerance);
        var impact = manager.GetLastImpact(SensorType.Izquierdo);
        Assert.AreEqual(3f, impact.EnergyPlanned, Tolerance);
        Assert.AreEqual(3f, impact.EnergyConsumed, Tolerance);
        Assert.AreEqual(3f, impact.ConsumptionRatio, Tolerance);
    }

    // La aritmética usa el ratio del doble FakeEnergySource (3 u/s), un valor arbitrario del stub y
    // no el ratio vigente del GDD (12 u/s, VehicleEnergySettings): no cambiar el 3 del doble.
    [TestCase(SensorType.Izquierdo, 3f)]   // 100% × 3 u/s × 1 s
    [TestCase(SensorType.Frente, 0.6f)]    // 20%  × 3 u/s × 1 s
    [TestCase(SensorType.Derecho, 1.5f)]   // 10%  × 3 u/s × 5 s
    [TestCase(SensorType.Trasero, 3.6f)]   // 40%  × 3 u/s × 3 s
    public void EachSensor_ConsumesWhatItsTableDefines(SensorType type, float expectedTotal)
    {
        CompleteMinigame(type);
        manager.Tick(20f);

        Assert.AreEqual(1000f - expectedTotal, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(expectedTotal, manager.GetLastImpact(type).EnergyConsumed, Tolerance);
        Assert.AreEqual(expectedTotal, manager.TotalEnergyConsumed, Tolerance);
    }

    [Test]
    public void Consumption_IsSpreadOverItsDuration_AndStopsAtTheTotal()
    {
        CompleteMinigame(SensorType.Derecho); // 0.3 u/s durante 5 s

        manager.Tick(1f);
        Assert.AreEqual(999.7f, energy.CurrentEnergy, Tolerance);
        Assert.IsTrue(manager.GetLastImpact(SensorType.Derecho).IsConsuming);

        manager.Tick(10f);
        Assert.AreEqual(998.5f, energy.CurrentEnergy, Tolerance);
        Assert.IsFalse(manager.GetLastImpact(SensorType.Derecho).IsConsuming);
        Assert.AreEqual(0, manager.ActiveConsumptionCount);

        manager.Tick(10f);
        Assert.AreEqual(998.5f, energy.CurrentEnergy, Tolerance);
    }

    [Test]
    public void Consumption_IsFramerateIndependent()
    {
        CompleteMinigame(SensorType.Trasero);
        for (int i = 0; i < 300; i++)
        {
            manager.Tick(1f / 60f);
        }

        Assert.AreEqual(3.6f, manager.GetLastImpact(SensorType.Trasero).EnergyConsumed, Tolerance);
    }

    [Test]
    public void Consumption_UsesTheCurrentConsumptionRatioOfTheEnergySystem()
    {
        energy.CurrentConsumptionRatio = 6f;
        CompleteMinigame(SensorType.Izquierdo);
        manager.Tick(1f);

        Assert.AreEqual(994f, energy.CurrentEnergy, Tolerance);
    }

    [Test]
    public void Energy_NeverDropsBelowZero()
    {
        energy.CurrentEnergy = 1f;
        CompleteMinigame(SensorType.Izquierdo);
        manager.Tick(1f);

        Assert.AreEqual(0f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(1f, manager.GetLastImpact(SensorType.Izquierdo).EnergyConsumed, Tolerance);
    }

    [Test]
    public void RealEnergySystem_IsReduced_WithoutChangingGearConsumption()
    {
        var energyGO = new GameObject("Energy_Test");
        var settings = ScriptableObject.CreateInstance<VehicleEnergySettings>();
        try
        {
            var energyController = energyGO.AddComponent<VehicleEnergyController>();
            energyController.Settings = settings;
            energyController.Initialize();
            manager.Bind(sensors, new VehicleEnergySensorAdapter(energyController), attention, reaction);

            CompleteMinigame(SensorType.Izquierdo);
            manager.Tick(1f);
            Assert.AreEqual(988f, energyController.CurrentEnergy, Tolerance);

            // El consumo por marcha de S2-03 sigue igual: Marcha 2 = 60% × 12 u/s.
            energyController.ConsumeStep(Marcha.Dos, DireccionPalanca.Frente, 1f);
            Assert.AreEqual(980.8f, energyController.CurrentEnergy, Tolerance);
        }
        finally
        {
            Object.DestroyImmediate(settings);
            Object.DestroyImmediate(energyGO);
        }
    }

    // ── Escenario 2: Conexión con la atención del entorno ──────────────────

    [Test]
    public void CompletedScan_IncreasesVehicleAttention()
    {
        CompleteMinigame(SensorType.Izquierdo);

        CollectionAssert.AreEqual(new[] { 2f }, attention.AttractionIncreases);
        Assert.AreSame(vehicleGO, attention.LastSource);
        Assert.AreEqual(2f, manager.GetLastImpact(SensorType.Izquierdo).AttractionAdded, Tolerance);
    }

    [Test]
    public void CompletedScan_ModifiesAttractionAreaForItsDuration()
    {
        CompleteMinigame(SensorType.Izquierdo);

        Assert.AreEqual(1, attention.AreaModifications.Count);
        Assert.AreEqual(80f, attention.AreaModifications[0].percentage, Tolerance);
        Assert.AreEqual(8f, attention.AreaModifications[0].duration, Tolerance);
    }

    // ── Escenario 3: Conexión con la reacción del enemigo ──────────────────

    [Test]
    public void CompletedScan_IncreasesReactionOfInterestedElements()
    {
        CompleteMinigame(SensorType.Izquierdo);

        CollectionAssert.AreEqual(new[] { 4f }, reaction.ReactionIncreases);
        Assert.AreSame(vehicleGO, reaction.LastSource);
    }

    [Test]
    public void FrontScan_ZeroReactionAndArea_AreNotApplied()
    {
        CompleteMinigame(SensorType.Frente);

        CollectionAssert.AreEqual(new[] { 2f }, attention.AttractionIncreases);
        Assert.IsEmpty(attention.AreaModifications);
        Assert.IsEmpty(reaction.ReactionIncreases);

        var impact = manager.GetLastImpact(SensorType.Frente);
        Assert.AreEqual(0f, impact.ReactionAdded);
        Assert.AreEqual(0f, impact.AreaAdded);
    }

    // ── Regla 2: Cada efecto se aplica una sola vez por escaneo ────────────

    [Test]
    public void SameScanDeliveredTwice_AppliesEffectsOnce()
    {
        var left = Sensor(SensorType.Izquierdo);
        CompleteMinigame(SensorType.Izquierdo);

        Assert.IsFalse(manager.ApplyScanEffects(left.CurrentRegisteredEffects));
        manager.Tick(10f);

        Assert.AreEqual(1, attention.AttractionIncreases.Count);
        Assert.AreEqual(1, reaction.ReactionIncreases.Count);
        Assert.AreEqual(1, attention.AreaModifications.Count);
        Assert.AreEqual(997f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(1, manager.AppliedScanCount);
    }

    [Test]
    public void RearScanUpdatingAt40Fps_AppliesEffectsOnce()
    {
        var rear = Sensor(SensorType.Trasero);
        CompleteMinigame(SensorType.Trasero);

        for (int i = 0; i < 40; i++)
        {
            rear.Tick(0.025f);
            manager.Tick(0.025f);
        }

        Assert.AreEqual(40, rear.UpdateCountInCurrentScan);
        CollectionAssert.AreEqual(new[] { 5f }, attention.AttractionIncreases);
        CollectionAssert.AreEqual(new[] { 2f }, reaction.ReactionIncreases);
        Assert.AreEqual(1, attention.AreaModifications.Count);
    }

    [Test]
    public void RepeatedBinding_DoesNotDuplicateSubscriptions()
    {
        manager.Bind(sensors, energy, attention, reaction);
        manager.SubscribeToSensors();

        CompleteMinigame(SensorType.Izquierdo);

        Assert.AreEqual(1, attention.AttractionIncreases.Count);
        Assert.AreEqual(1, manager.AppliedScanCount);
    }

    [Test]
    public void NewScanOfSameSensor_AppliesEffectsAgain()
    {
        var left = Sensor(SensorType.Izquierdo);
        CompleteMinigame(SensorType.Izquierdo);
        left.CompleteScan();
        CompleteMinigame(SensorType.Izquierdo);

        CollectionAssert.AreEqual(new[] { 2f, 2f }, attention.AttractionIncreases);
        Assert.AreEqual(2, manager.AppliedScanCount);
        Assert.AreEqual(2, manager.GetLastImpact(SensorType.Izquierdo).ScanId);
        Assert.AreEqual(4f, manager.TotalAttractionAdded, Tolerance);
    }

    [Test]
    public void ScanWithoutCompletedMinigame_AppliesNothing()
    {
        var left = Sensor(SensorType.Izquierdo);
        left.TriggerInformationUpdate();
        left.Tick(1f);
        left.CancelScan();
        manager.Tick(1f);

        Assert.AreEqual(0, manager.AppliedScanCount);
        Assert.AreEqual(1000f, energy.CurrentEnergy, Tolerance);
        Assert.IsEmpty(attention.AttractionIncreases);
    }

    [Test]
    public void ApplyScanEffects_Null_ReturnsFalse()
    {
        Assert.IsFalse(manager.ApplyScanEffects(null));
        Assert.AreEqual(0, manager.AppliedScanCount);
    }

    [Test]
    public void ImpactApplied_IsRaisedOncePerScan()
    {
        int raised = 0;
        SensorImpactRecord received = null;
        manager.ImpactApplied += record =>
        {
            raised++;
            received = record;
        };

        // El record guarda los puntos que devuelve el puerto de reacción, no el porcentaje (S3-07).
        reaction.PointsToApply = 3;

        CompleteMinigame(SensorType.Derecho);
        manager.ApplyScanEffects(Sensor(SensorType.Derecho).CurrentRegisteredEffects);

        Assert.AreEqual(1, raised);
        Assert.AreEqual(SensorType.Derecho, received.SensorType);
        Assert.AreEqual(3f, received.ReactionAdded, Tolerance);
        Assert.AreEqual(30f, received.AreaAdded, Tolerance);
        Assert.AreEqual(5f, received.AreaDuration, Tolerance);
    }

    [Test]
    public void DisconnectedSystems_DoNotThrow_AndAreReportedAsDisconnected()
    {
        manager.Bind(sensors, null, null, null);

        CompleteMinigame(SensorType.Izquierdo);
        Assert.DoesNotThrow(() => manager.Tick(1f));

        var impact = manager.GetLastImpact(SensorType.Izquierdo);
        Assert.IsFalse(impact.EnergyConnected);
        Assert.IsFalse(impact.AttentionConnected);
        Assert.IsFalse(impact.ReactionConnected);
        Assert.AreEqual(0f, impact.EnergyConsumed);
    }

    [Test]
    public void ThrowingConsumer_DoesNotBreakSensorNorOtherConsumers()
    {
        var left = Sensor(SensorType.Izquierdo);
        left.ScanEffectsRegistered += (sensor, effects) => throw new InvalidOperationException("consumidor roto");
        manager.SubscribeToSensors(); // el gestor queda suscrito después del consumidor roto

        LogAssert.Expect(LogType.Exception, new Regex("consumidor roto"));
        bool started = left.NotifyMinigameCompleted();

        Assert.IsTrue(started);
        Assert.IsTrue(left.IsScanActive);
        Assert.AreEqual(1, attention.AttractionIncreases.Count);
    }

    // ── Escenario 4: Sustitución futura sin tocar los sensores ─────────────

    [Test]
    public void DefinitiveSystemsInScene_TakePrecedenceOverProvisionalOnes()
    {
        var worldGO = new GameObject("World_Test");
        var otherVehicleGO = new GameObject("Vehicle_Resolve_Test");
        try
        {
            worldGO.AddComponent<ProvisionalEnvironmentAttention>();
            worldGO.AddComponent<ProvisionalEnemyReaction>();
            var definitiveAttention = worldGO.AddComponent<DefinitiveAttentionStub>();
            var definitiveReaction = worldGO.AddComponent<DefinitiveReactionStub>();

            var resolvingManager = otherVehicleGO.AddComponent<SensorEffectsManager>();
            resolvingManager.ResolveDependencies();

            Assert.AreSame(definitiveAttention, resolvingManager.Attention);
            Assert.AreSame(definitiveReaction, resolvingManager.Reaction);
        }
        finally
        {
            Object.DestroyImmediate(worldGO);
            Object.DestroyImmediate(otherVehicleGO);
        }
    }

    [Test]
    public void WithoutDefinitiveSystems_ProvisionalOnesAreUsed()
    {
        var otherVehicleGO = new GameObject("Vehicle_Provisional_Test");
        try
        {
            var resolvingManager = otherVehicleGO.AddComponent<SensorEffectsManager>();
            resolvingManager.ResolveDependencies();

            Assert.IsInstanceOf<ProvisionalEnvironmentAttention>(resolvingManager.Attention);
            Assert.IsInstanceOf<ProvisionalEnemyReaction>(resolvingManager.Reaction);
        }
        finally
        {
            Object.DestroyImmediate(otherVehicleGO);
        }
    }

    [Test]
    public void ResolveDependencies_KeepsSystemsAlreadyConnected()
    {
        manager.ResolveDependencies();

        Assert.AreSame(energy, manager.Energy);
        Assert.AreSame(attention, manager.Attention);
        Assert.AreSame(reaction, manager.Reaction);
    }

    [Test]
    public void SwappingSystems_RequiresNoSensorChanges()
    {
        var newAttention = new FakeAttention();
        var newReaction = new FakeReaction();
        manager.Bind(sensors, energy, newAttention, newReaction);

        CompleteMinigame(SensorType.Trasero);

        CollectionAssert.AreEqual(new[] { 5f }, newAttention.AttractionIncreases);
        CollectionAssert.AreEqual(new[] { 2f }, newReaction.ReactionIncreases);
        Assert.IsEmpty(attention.AttractionIncreases);
    }

    // ── Sistemas provisionales ─────────────────────────────────────────────

    [Test]
    public void ProvisionalSystems_AccumulateWhatSensorsAdd_AndExpireTheArea()
    {
        var provisionalAttention = vehicleGO.AddComponent<ProvisionalEnvironmentAttention>();
        var provisionalReaction = vehicleGO.AddComponent<ProvisionalEnemyReaction>();
        manager.Bind(sensors, energy, provisionalAttention, provisionalReaction);

        CompleteMinigame(SensorType.Izquierdo);
        CompleteMinigame(SensorType.Derecho);

        Assert.AreEqual(5f, provisionalAttention.TotalAttractionAdded, Tolerance);   // 2 + 3
        Assert.AreEqual(5f, manager.TotalAttractionAdded, Tolerance);                // 2 + 3 puntos aplicados
        Assert.AreEqual(7f, provisionalReaction.TotalReactionAdded, Tolerance);      // 4 + 3
        Assert.AreEqual(110f, provisionalAttention.ActiveAreaModifierPercentage, Tolerance); // 80 + 30
        Assert.AreEqual(105, provisionalAttention.CurrentAttractionAmount);          // 100 + 2 + 3
        Assert.AreEqual(100, provisionalAttention.MaxAttractionAmount, "El máximo propio no cambia");
        Assert.AreEqual(5, provisionalAttention.TotalAttractionAmountAdded);         // 2 + 3 puntos

        provisionalAttention.Tick(5f);  // expira el +30% del Derecho (5 s)
        Assert.AreEqual(80f, provisionalAttention.ActiveAreaModifierPercentage, Tolerance);

        provisionalAttention.Tick(3f);  // expira el +80% del Izquierdo (8 s)
        Assert.AreEqual(0, provisionalAttention.ActiveAreaModifierCount);
        Assert.AreEqual(110f, provisionalAttention.TotalAreaAdded, Tolerance);
    }

    [Test]
    public void ProvisionalAttention_RoundsTwoPercentOfTheCurrentAmount()
    {
        var attentionProbe = vehicleGO.AddComponent<ProvisionalEnvironmentAttention>();

        attentionProbe.Configure(50, 100);
        Assert.AreEqual(1, attentionProbe.IncreaseAttraction(vehicleGO, 2f));  // 1.0
        Assert.AreEqual(51, attentionProbe.CurrentAttractionAmount);

        attentionProbe.Configure(75, 100);
        Assert.AreEqual(2, attentionProbe.IncreaseAttraction(vehicleGO, 2f));  // 1.5 → 2
        Assert.AreEqual(77, attentionProbe.CurrentAttractionAmount);

        attentionProbe.Configure(25, 100);
        Assert.AreEqual(0, attentionProbe.IncreaseAttraction(vehicleGO, 2f));  // 0.5 → 0
        Assert.AreEqual(25, attentionProbe.CurrentAttractionAmount);
    }

    [Test]
    public void ProvisionalAttention_NonPositivePercentage_ReturnsZeroAndKeepsAmount()
    {
        var attentionProbe = vehicleGO.AddComponent<ProvisionalEnvironmentAttention>();

        attentionProbe.Configure(50, 100);
        Assert.AreEqual(0, attentionProbe.IncreaseAttraction(vehicleGO, 0f));
        Assert.AreEqual(50, attentionProbe.CurrentAttractionAmount);
        Assert.AreEqual(0, attentionProbe.TotalAttractionAmountAdded);
    }

    [Test]
    public void ProvisionalAttention_CanExceedTheMaximumWithoutChangingIt()
    {
        var attentionProbe = vehicleGO.AddComponent<ProvisionalEnvironmentAttention>();
        attentionProbe.Configure(100, 100);

        Assert.AreEqual(2, attentionProbe.IncreaseAttraction(vehicleGO, 2f));
        Assert.AreEqual(102, attentionProbe.CurrentAttractionAmount);
        Assert.AreEqual(100, attentionProbe.MaxAttractionAmount, "El máximo propio no se modifica");
        Assert.AreEqual(2, attentionProbe.TotalAttractionAmountAdded);
    }
}
