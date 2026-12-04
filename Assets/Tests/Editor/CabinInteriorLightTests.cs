using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S6-07: el foco colgante debe iluminar un radio suficiente para que las paredes trasera,
/// izquierda y derecha no queden a oscuras. Se comprueban los dos Light que crea CageLampModel.
/// </summary>
public class CabinInteriorLightTests
{
    private GameObject vehicle;
    private HangingLamp lamp;
    private VehicleEnergyController energy;
    private VehicleEnergySettings energySettings;
    private VehiclePowerController power;

    [SetUp]
    public void SetUp()
    {
        vehicle = new GameObject("Vehicle_Light_Test");
        vehicle.transform.position = new Vector3(-1700f, 0f, -1700f);
        var body = vehicle.AddComponent<Rigidbody>();
        body.useGravity = false;

        energy = vehicle.AddComponent<VehicleEnergyController>();
        energySettings = ScriptableObject.CreateInstance<VehicleEnergySettings>();
        energy.Settings = energySettings;
        energy.Initialize();

        power = vehicle.AddComponent<VehiclePowerController>();
        power.EnergyController = energy;
        power.ResolveDependencies();

        lamp = HangingLamp.CreatePlaceholder(body, vehicle.transform.position + Vector3.up * 2f, 1.55f);
    }

    [TearDown]
    public void TearDown()
    {
        if (lamp != null && lamp.LampBody != null)
        {
            Object.DestroyImmediate(lamp.LampBody.gameObject);
        }

        if (vehicle != null)
        {
            Object.DestroyImmediate(vehicle);
        }

        if (energySettings != null)
        {
            Object.DestroyImmediate(energySettings);
        }
    }

    [Test]
    public void LampGoesCompletelyDarkWhenEnergyTankIsEmpty()
    {
        energy.ConsumeExternal(energy.MaxEnergy);
        power.Evaluate();

        Assert.IsTrue(power.IsShutdown, "Precondición: el tanque llegó a 0 y el vehículo se apagó.");
        Light[] lights = lamp.LampBody.GetComponentsInChildren<Light>(true);
        Assert.Greater(lights.Length, 0, "El foco debe tener luces.");
        foreach (Light light in lights)
        {
            Assert.AreEqual(0f, light.intensity, 1e-4f,
                $"'{light.name}' debe apagarse por completo con el tanque vacío.");
        }
    }

    [Test]
    public void LampComesBackWhenEnergyReturns()
    {
        energy.ConsumeExternal(energy.MaxEnergy);
        power.Evaluate();
        energy.RestoreEnergy(74f);
        power.Evaluate();

        Assert.IsFalse(power.IsShutdown);
        foreach (Light light in lamp.LampBody.GetComponentsInChildren<Light>(true))
        {
            Assert.Greater(light.intensity, 0f, $"'{light.name}' debe volver a encenderse.");
        }
    }

    [Test]
    public void LampLightsCoverTheCabinWalls()
    {
        Light[] lights = lamp.LampBody.GetComponentsInChildren<Light>(true);
        Light spot = null;
        Light fill = null;
        foreach (Light light in lights)
        {
            if (light.type == LightType.Spot) spot = light;
            if (light.type == LightType.Point) fill = light;
        }

        Assert.IsNotNull(spot, "El foco debe tener una luz spot.");
        Assert.IsNotNull(fill, "El foco debe tener una luz de relleno.");
        Assert.GreaterOrEqual(spot.range, 10f, "El spot debe alcanzar las cuatro paredes.");
        Assert.GreaterOrEqual(spot.intensity, 3.4f, "El spot debe iluminar con fuerza suficiente.");
        Assert.GreaterOrEqual(fill.range, 7f, "El relleno debe cubrir la pared trasera (~3 m) y las laterales (~1.8 m).");
        Assert.GreaterOrEqual(fill.intensity, 1.2f, "El relleno debe evitar que las paredes queden a oscuras.");
    }
}