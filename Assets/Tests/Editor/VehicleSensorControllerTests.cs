// Assets/Tests/Editor/VehicleSensorControllerTests.cs
using NUnit.Framework;
using System.IO;
using UnityEngine;

public class VehicleSensorControllerTests
{
    private GameObject vehicleGO;
    private VehicleSensorController controller;
    private string tempConfigDir;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "VehicleSensorTest_" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);

        vehicleGO = new GameObject("Vehicle_Sensor_Test");
        controller = vehicleGO.AddComponent<VehicleSensorController>();
        controller.Initialize(tempConfigDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    [Test]
    public void Initialize_CreatesAndConfiguresAllFourSensors()
    {
        Assert.IsNotNull(controller.GetSensor(SensorType.Izquierdo));
        Assert.IsNotNull(controller.GetSensor(SensorType.Frente));
        Assert.IsNotNull(controller.GetSensor(SensorType.Derecho));
        Assert.IsNotNull(controller.GetSensor(SensorType.Trasero));
    }

    // Escenario 2: Configuración independiente (modificar uno no altera los demás)
    [Test]
    public void ModifySingleSensorConfig_DoesNotAffectOtherSensors()
    {
        // Custom config for Left sensor: 50% consumption
        var customLeft = SensorConfig.CreateDefault(SensorType.Izquierdo);
        customLeft.energyConsumptionPercentage = 50f;
        SensorConfigLoader.SaveConfig(customLeft, tempConfigDir);

        var newGO = new GameObject("Vehicle_Second");
        var newCtrl = newGO.AddComponent<VehicleSensorController>();
        newCtrl.Initialize(tempConfigDir);

        Assert.AreEqual(50f, newCtrl.GetSensor(SensorType.Izquierdo).Config.energyConsumptionPercentage);
        Assert.AreEqual(20f, newCtrl.GetSensor(SensorType.Frente).Config.energyConsumptionPercentage);
        Assert.AreEqual(10f, newCtrl.GetSensor(SensorType.Derecho).Config.energyConsumptionPercentage);
        Assert.AreEqual(40f, newCtrl.GetSensor(SensorType.Trasero).Config.energyConsumptionPercentage);

        Object.DestroyImmediate(newGO);
    }

    // Front sensor immediate cancellation and reset
    [Test]
    public void FrontSensor_RequestImmediateCancelAndReset_PreparesForNewScanInstantly()
    {
        var front = (FrontSensor)controller.GetSensor(SensorType.Frente);
        front.NotifyMinigameCompleted(76f); // 2s + 3s = 5s
        Assert.IsTrue(front.IsScanActive);

        front.RequestImmediateCancelAndReset();
        Assert.IsFalse(front.IsScanActive);
        Assert.AreEqual(SensorStage.Inactive, front.CurrentStage);

        bool newStarted = front.NotifyMinigameCompleted(38f);
        Assert.IsTrue(newStarted);
        Assert.AreEqual(2, front.CurrentScanId);
    }

    // Rear sensor 40 fps tick simulation without duplicating effects
    [Test]
    public void RearSensor_TickingAt40Fps_DoesNotDuplicateEffects()
    {
        var rear = (RearSensor)controller.GetSensor(SensorType.Trasero);
        rear.NotifyMinigameCompleted();

        // Simulate 40 frames of 0.025s (1 second)
        for (int i = 0; i < 40; i++)
        {
            rear.Tick(0.025f);
        }

        Assert.AreEqual(40, rear.UpdateCountInCurrentScan);
        Assert.AreEqual(40f, rear.CurrentRegisteredEffects.energyConsumptionPercentage);
        Assert.AreEqual(5f, rear.CurrentRegisteredEffects.attractionIncreasePercentage);
        Assert.AreEqual(2f, rear.CurrentRegisteredEffects.reactionIncreasePercentage);
    }
}
