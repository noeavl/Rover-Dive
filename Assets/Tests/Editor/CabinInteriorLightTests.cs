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

    [SetUp]
    public void SetUp()
    {
        vehicle = new GameObject("Vehicle_Light_Test");
        vehicle.transform.position = new Vector3(-1700f, 0f, -1700f);
        var body = vehicle.AddComponent<Rigidbody>();
        body.useGravity = false;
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