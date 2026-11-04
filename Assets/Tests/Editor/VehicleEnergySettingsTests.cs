using NUnit.Framework;
using UnityEngine;

public class VehicleEnergySettingsTests
{
    private VehicleEnergySettings settings;

    [SetUp]
    public void SetUp()
    {
        settings = ScriptableObject.CreateInstance<VehicleEnergySettings>();
    }

    [TearDown]
    public void TearDown()
    {
        if (settings != null) Object.DestroyImmediate(settings);
    }

    [Test]
    public void InitialEnergy_Is1000()
    {
        Assert.AreEqual(1000f, settings.InitialEnergy, 1e-4f);
    }

    [Test]
    public void BaseConsumptionRate_Is3()
    {
        Assert.AreEqual(3f, settings.BaseConsumptionRate, 1e-4f);
    }

    [Test]
    public void Multiplier_MarchaN_Is0()
    {
        Assert.AreEqual(0f, settings.GetConsumptionMultiplier(Marcha.N), 1e-4f);
    }

    [Test]
    public void Multiplier_MarchaUno_Is040()
    {
        Assert.AreEqual(0.4f, settings.GetConsumptionMultiplier(Marcha.Uno), 1e-4f);
    }

    [Test]
    public void Multiplier_MarchaDos_Is060()
    {
        Assert.AreEqual(0.6f, settings.GetConsumptionMultiplier(Marcha.Dos), 1e-4f);
    }

    [Test]
    public void Multiplier_MarchaTres_Is140()
    {
        Assert.AreEqual(1.4f, settings.GetConsumptionMultiplier(Marcha.Tres), 1e-4f);
    }

    [Test]
    public void Multiplier_MarchaReversa_Is250()
    {
        Assert.AreEqual(2.5f, settings.GetConsumptionMultiplier(Marcha.Reversa), 1e-4f);
    }
}
