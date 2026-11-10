// Assets/Tests/Editor/SensorConfigTests.cs
using NUnit.Framework;
using System.IO;
using UnityEngine;

public class SensorConfigTests
{
    private string tempConfigDir;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "TestSensorConfigs_" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(tempConfigDir))
            Directory.Delete(tempConfigDir, true);
    }

    [Test]
    public void CreateDefault_LeftSensor_MatchesSpecValues()
    {
        var config = SensorConfig.CreateDefault(SensorType.Izquierdo);
        Assert.AreEqual(SensorType.Izquierdo, config.sensorType);
        Assert.AreEqual(100f, config.energyConsumptionPercentage);
        Assert.AreEqual(1f, config.energyConsumptionDuration);
        Assert.AreEqual(2f, config.attractionIncreasePercentage);
        Assert.AreEqual(4f, config.reactionIncreasePercentage);
        Assert.AreEqual(80f, config.attractionAreaModifierPercentage);
        Assert.AreEqual(8f, config.attractionAreaDuration);
        Assert.AreEqual(4f, config.scanDuration);
        Assert.AreEqual(3, config.updateCount);
    }

    [Test]
    public void CreateDefault_FrontSensor_MatchesSpecValues()
    {
        var config = SensorConfig.CreateDefault(SensorType.Frente);
        Assert.AreEqual(SensorType.Frente, config.sensorType);
        Assert.AreEqual(20f, config.energyConsumptionPercentage);
        Assert.AreEqual(1f, config.energyConsumptionDuration);
        Assert.AreEqual(2f, config.attractionIncreasePercentage);
        Assert.AreEqual(0f, config.reactionIncreasePercentage);
        Assert.AreEqual(0f, config.attractionAreaModifierPercentage);
        Assert.AreEqual(0f, config.attractionAreaDuration);
        Assert.AreEqual(200f, config.maxDistance);
        Assert.AreEqual(38f, config.distanceIncrementRate);
        Assert.AreEqual(3f, config.additionalDuration);
    }

    [Test]
    public void CreateDefault_RightSensor_MatchesSpecValues()
    {
        var config = SensorConfig.CreateDefault(SensorType.Derecho);
        Assert.AreEqual(SensorType.Derecho, config.sensorType);
        Assert.AreEqual(10f, config.energyConsumptionPercentage);
        Assert.AreEqual(5f, config.energyConsumptionDuration);
        Assert.AreEqual(3f, config.attractionIncreasePercentage);
        Assert.AreEqual(3f, config.reactionIncreasePercentage);
        Assert.AreEqual(30f, config.attractionAreaModifierPercentage);
        Assert.AreEqual(5f, config.attractionAreaDuration);
        Assert.AreEqual(9f, config.scanDuration);
        Assert.AreEqual(1, config.updateCount);
    }

    [Test]
    public void CreateDefault_RearSensor_MatchesSpecValues()
    {
        var config = SensorConfig.CreateDefault(SensorType.Trasero);
        Assert.AreEqual(SensorType.Trasero, config.sensorType);
        Assert.AreEqual(40f, config.energyConsumptionPercentage);
        Assert.AreEqual(3f, config.energyConsumptionDuration);
        Assert.AreEqual(5f, config.attractionIncreasePercentage);
        Assert.AreEqual(2f, config.reactionIncreasePercentage);
        Assert.AreEqual(100f, config.attractionAreaModifierPercentage);
        Assert.AreEqual(10f, config.attractionAreaDuration);
        Assert.AreEqual(13f, config.scanDuration);
        Assert.AreEqual(40f, config.updateFrequencyFps);
    }

    [Test]
    public void CalculateScanDuration_FrontSensor_ComputesTraceTimePlus3Seconds()
    {
        var config = SensorConfig.CreateDefault(SensorType.Frente);
        // 76m at 38m/s = 2.0s + 3.0s = 5.0s
        float duration = config.CalculateScanDuration(76f);
        Assert.AreEqual(5f, duration, 1e-4f);
    }

    [Test]
    public void CalculateScanDuration_FrontSensor_ClampsToMaxDistance()
    {
        var config = SensorConfig.CreateDefault(SensorType.Frente);
        // Distance 300m clamped to 200m -> 200/38 = 5.2631s + 3s = 8.2631s
        float duration = config.CalculateScanDuration(300f);
        float expected = (200f / 38f) + 3f;
        Assert.AreEqual(expected, duration, 1e-3f);
    }

    [Test]
    public void CalculateScanDuration_ZeroOrInvalidRate_HandlesGracefullyWithoutThrowing()
    {
        var config = SensorConfig.CreateDefault(SensorType.Frente);
        config.distanceIncrementRate = 0f;
        float duration = config.CalculateScanDuration(50f);
        Assert.AreEqual(3f, duration, 1e-4f);
    }

    [Test]
    public void SaveAndLoadConfig_RoundTripsJsonCorrectly()
    {
        var original = SensorConfig.CreateDefault(SensorType.Izquierdo);
        original.energyConsumptionPercentage = 75f;
        SensorConfigLoader.SaveConfig(original, tempConfigDir);

        var loaded = SensorConfigLoader.LoadConfig(SensorType.Izquierdo, tempConfigDir);
        Assert.AreEqual(75f, loaded.energyConsumptionPercentage);
        Assert.AreEqual(original.attractionIncreasePercentage, loaded.attractionIncreasePercentage);
    }

    [Test]
    public void LoadConfig_MissingFile_FallsBackToDefaultsWithoutCrashing()
    {
        string emptyDir = Path.Combine(tempConfigDir, "NonExistentSubDir");
        var loaded = SensorConfigLoader.LoadConfig(SensorType.Derecho, emptyDir);
        Assert.IsNotNull(loaded);
        Assert.AreEqual(SensorType.Derecho, loaded.sensorType);
        Assert.AreEqual(10f, loaded.energyConsumptionPercentage);
    }

    [Test]
    public void LoadConfig_CorruptedJson_FallsBackToDefaults()
    {
        string filePath = SensorConfigLoader.GetConfigJsonPath(SensorType.Trasero, tempConfigDir);
        Directory.CreateDirectory(Path.GetDirectoryName(filePath));
        File.WriteAllText(filePath, "{ corrupt json ::: 123 }");

        var loaded = SensorConfigLoader.LoadConfig(SensorType.Trasero, tempConfigDir);
        Assert.IsNotNull(loaded);
        Assert.AreEqual(40f, loaded.energyConsumptionPercentage);
    }
}
