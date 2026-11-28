// Assets/Tests/Editor/VehicleAttractionTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-04 — El vehículo es un emisor de Atracción (máx. 30, radio 20 m) y el nivel 2 tiene puntos
/// naturales; ambos entran en la jerarquía de objetivos del monstruo.
/// </summary>
public class VehicleAttractionTests
{
    private readonly List<GameObject> spawned = new List<GameObject>();
    private readonly List<AttractionBody> registered = new List<AttractionBody>();

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < registered.Count; i++)
        {
            if (registered[i] != null)
            {
                AttractionRegistry.Unregister(registered[i]);
            }
        }

        registered.Clear();

        for (int i = 0; i < spawned.Count; i++)
        {
            if (spawned[i] != null)
            {
                Object.DestroyImmediate(spawned[i]);
            }
        }

        spawned.Clear();
    }

    private GameObject NewObject(string name)
    {
        GameObject go = new GameObject(name);
        spawned.Add(go);
        return go;
    }

    private AttractionBody Register(GameObject go, string configId)
    {
        AttractionBody body = go.AddComponent<AttractionBody>();
        body.ConfigId = configId;
        body.Initialize(AttractionConfigLoader.LoadConfig(configId));
        AttractionRegistry.Register(body);
        registered.Add(body);
        return body;
    }

    [Test]
    public void VehicleIsAnAttractionEmitterWithMax30()
    {
        GameObject vehicle = NewObject("Rover_Vehicle");

        AttractionBody body = VehicleAttractionInstaller.InstallInHierarchy(vehicle);

        Assert.IsNotNull(body);
        Assert.AreEqual(30, body.Config.maxAttraction);
        Assert.AreEqual(30, body.CurrentAmount);
        Assert.AreEqual(20f, body.Config.areaRadius, 1e-3f);
    }

    [Test]
    public void InstallerIsIdempotent()
    {
        GameObject vehicle = NewObject("Rover_Vehicle");

        VehicleAttractionInstaller.InstallInHierarchy(vehicle);
        VehicleAttractionInstaller.InstallInHierarchy(vehicle);

        Assert.AreEqual(1, vehicle.GetComponents<AttractionBody>().Length);
    }

    [Test]
    public void MonsterTargetsIncludeVehicleAndNaturalPoints()
    {
        GameObject monsterGO = NewObject("Monster");
        MonsterController monster = monsterGO.AddComponent<MonsterController>();
        monster.Config = MonsterConfig.CreateDefault();

        GameObject vehicle = NewObject("Rover_Vehicle");
        AttractionBody vehicleBody = VehicleAttractionInstaller.InstallInHierarchy(vehicle);
        AttractionRegistry.Register(vehicleBody);
        registered.Add(vehicleBody);

        GameObject point = NewObject("NaturalPoint");
        AttractionBody pointBody = Register(point, "NaturalPoint");

        IReadOnlyList<MonsterTargetSnapshot> targets = monster.CollectTargets();

        bool hasVehicle = false;
        bool hasPoint = false;
        for (int i = 0; i < targets.Count; i++)
        {
            hasVehicle |= targets[i].Identity == vehicle;
            hasPoint |= targets[i].Identity == point;
        }

        Assert.IsTrue(hasVehicle, "El vehículo es un objetivo válido");
        Assert.IsTrue(hasPoint, "Los puntos naturales son objetivos válidos");
    }

    [Test]
    public void NaturalPointConfigHasTheExpectedValues()
    {
        AttractionConfig config = AttractionConfigLoader.LoadConfig("NaturalPoint");

        Assert.AreEqual(50, config.maxAttraction);
        Assert.AreEqual(30f, config.areaRadius, 1e-3f);
        Assert.IsFalse(config.turnsEnabled);
    }
}