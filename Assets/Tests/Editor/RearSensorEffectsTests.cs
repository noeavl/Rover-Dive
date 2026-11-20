// Assets/Tests/Editor/RearSensorEffectsTests.cs
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-09 — Pruebas de efectos del Sensor Trasero:
/// Consumo de energía (40% durante 3s), incremento de Atracción (+5%),
/// incremento de Reacción (+2%), y modificación del Área de Atracción (+100% durante 10s),
/// ciclo de escaneo de 13s con actualización continua a 40 fps e idempotencia de efectos.
/// </summary>
public class RearSensorEffectsTests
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
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "RearEffectsTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_RearEffects_Test");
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
}
