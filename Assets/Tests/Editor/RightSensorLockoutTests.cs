// Assets/Tests/Editor/RightSensorLockoutTests.cs
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Sensor Derecho: 15 s sin señal tras un fallo y 90 s de recarga tras resolver, con la vista del
/// mapa durante los primeros 6 s. El escaneo pasivo de 9 s y su única actualización no cambian.
/// </summary>
public class RightSensorLockoutTests
{
    private const float Tolerance = 1e-3f;

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private RightSensor sensor;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "RightSensorTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_RightSensor_Test");
        vehicleGO.transform.position = new Vector3(-2400f, 0f, -2400f);
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);
        sensor = (RightSensor)sensors.GetSensor(SensorType.Derecho);
    }

    [TearDown]
    public void TearDown()
    {
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    [Test]
    public void Failure_ShowsNoSignalFor15Seconds_ThenAllowsAnotherAttempt()
    {
        sensor.NotifyMinigameFailed();

        Assert.IsTrue(sensor.IsRecharging);
        Assert.IsFalse(sensor.CanStartMinigame);
        Assert.IsFalse(sensor.IsScanActive);
        Assert.AreEqual(0, sensor.CurrentScanId, "Un fallo no inicia escaneo");

        sensors.TickSensors(14.9f);
        Assert.IsTrue(sensor.IsRecharging, "A los 14.9 s todavía no hay señal");

        sensors.TickSensors(0.2f);
        Assert.IsFalse(sensor.IsRecharging);
        Assert.IsTrue(sensor.CanStartMinigame);
    }

    [Test]
    public void Solving_RevealsTheMapFor6Seconds_ThenLocksTheSensorFor90()
    {
        Assert.IsTrue(sensor.NotifyMinigameCompleted());
        Assert.IsTrue(sensor.IsScanActive);
        Assert.IsTrue(sensor.IsRevealingMap);
        Assert.IsTrue(sensor.IsRecharging);

        sensors.TickSensors(5.9f);
        Assert.IsTrue(sensor.IsRevealingMap, "A los 5.9 s el mapa sigue visible");

        sensors.TickSensors(0.2f);
        Assert.IsFalse(sensor.IsRevealingMap);
        Assert.IsFalse(sensor.CanStartMinigame);
        Assert.IsTrue(sensor.IsScanActive, "El escaneo pasivo sigue su curso de 9 s");

        sensors.TickSensors(83.8f); // 89.9 s desde el acierto
        Assert.IsTrue(sensor.IsRecharging);

        sensors.TickSensors(0.2f); // 90.1 s
        Assert.IsFalse(sensor.IsRecharging);
        Assert.IsFalse(sensor.IsScanActive);
        Assert.IsTrue(sensor.CanStartMinigame);
    }

    [Test]
    public void PassiveScan_KeepsItsSingleInformationUpdate()
    {
        sensor.NotifyMinigameCompleted();

        sensors.TickSensors(0.1f);
        Assert.AreEqual(1, sensor.UpdateCountInCurrentScan);

        sensors.TickSensors(1f);
        Assert.AreEqual(1, sensor.UpdateCountInCurrentScan, "Sigue siendo una sola actualización");

        sensors.TickSensors(9f);
        Assert.IsFalse(sensor.IsScanActive);
    }

    [Test]
    public void Initialize_ClearsAnyLockout()
    {
        sensor.NotifyMinigameFailed();
        sensor.Initialize(sensor.Config);

        Assert.IsFalse(sensor.IsRecharging);
        Assert.IsFalse(sensor.IsRevealingMap);
        Assert.IsTrue(sensor.CanStartMinigame);
        Assert.AreEqual(0f, sensor.RechargeRemaining, Tolerance);
    }
}