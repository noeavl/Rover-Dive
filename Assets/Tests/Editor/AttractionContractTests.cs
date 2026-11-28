// Assets/Tests/Editor/AttractionContractTests.cs
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-01 — Contrato común de Atracción y Reacción (GDD 16.3 y 16.4): objeto con Atracción
/// (<see cref="AttractionBody"/>) e Interesado (<see cref="InterestedBody"/>), con autorregulación, sobrepaso
/// y retorno, máximo por Marcha, drenaje, atención única, Reacción individual con decaimiento, sustitución
/// de los puertos provisionales sin tocar sensores y parámetros ajustables sin recompilar.
/// </summary>
public class AttractionContractTests
{
    private readonly List<GameObject> created = new List<GameObject>();
    private readonly List<InterestedBody> registeredInterested = new List<InterestedBody>();
    private readonly List<AttractionBody> registeredBodies = new List<AttractionBody>();
    private string tempDir;

    [SetUp]
    public void SetUp()
    {
        AttractionSystemConfig.Current = AttractionSystemConfig.CreateDefault();
        tempDir = Path.Combine(Path.GetTempPath(), "RoverDive_S5-01_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (InterestedBody interested in registeredInterested) InterestedRegistry.Unregister(interested);
        foreach (AttractionBody body in registeredBodies) AttractionRegistry.Unregister(body);
        foreach (GameObject go in created) if (go != null) Object.DestroyImmediate(go);
        created.Clear();
        registeredInterested.Clear();
        registeredBodies.Clear();
        AttractionSystemConfig.Current = null;
        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
    }

    // ---------------------------------------------------------------- Helpers

    private GameObject NewObject(string name, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        created.Add(go);
        return go;
    }

    private static AttractionConfig Emitter(string id, int max, int initial, float radius)
    {
        AttractionConfig config = AttractionConfig.CreateDefault(id);
        config.turnsEnabled = false;
        config.maxAttraction = max;
        config.initialAttraction = initial;
        config.areaRadius = radius;
        return config;
    }

    private AttractionBody NewBody(string id, int max, int initial, float radius, Vector3 position, bool register = true)
    {
        AttractionBody body = NewObject(id, position).AddComponent<AttractionBody>();
        body.Random01 = () => 0.5f;
        body.Initialize(Emitter(id, max, initial, radius));
        if (register)
        {
            AttractionRegistry.Register(body);
            registeredBodies.Add(body);
        }

        return body;
    }

    private InterestedBody NewInterested(string name, Vector3 position, bool register = true)
    {
        InterestedBody interested = NewObject(name, position).AddComponent<InterestedBody>();
        if (register)
        {
            InterestedRegistry.Register(interested);
            registeredInterested.Add(interested);
        }

        return interested;
    }

    // ---------------------------------------------------------------- Escenario 1

    [Test]
    public void Scenario1_ShippedMaxima_AreVehicle30_AndLaRoca24()
    {
        Assert.AreEqual(30, AttractionConfigLoader.LoadConfig(AttractionConfig.VehicleId).maxAttraction);
        Assert.AreEqual(24, AttractionConfigLoader.LoadConfig(AttractionConfig.LaRocaId).maxAttraction);
    }

    [Test]
    public void Scenario1_RisesOneUnitEveryTwoSeconds_UpToItsOwnMax()
    {
        AttractionBody vehicle = NewBody("Vehiculo", 30, 27, 20f, Vector3.zero);

        vehicle.Tick(1.5f);
        Assert.AreEqual(27, vehicle.CurrentAmount, "Aún no pasan 2 s");
        vehicle.Tick(0.5f);
        Assert.AreEqual(28, vehicle.CurrentAmount);
        vehicle.Tick(4f);
        Assert.AreEqual(30, vehicle.CurrentAmount);
        vehicle.Tick(20f);
        Assert.AreEqual(30, vehicle.CurrentAmount, "No pasa de su máximo por autorregulación");
    }

    [Test]
    public void Scenario1_NeverBelowOne_NorAbove100()
    {
        AttractionBody low = NewBody("Bajo", 30, 0, 20f, Vector3.zero);
        Assert.AreEqual(1, low.CurrentAmount, "Nunca baja de 1");

        AttractionBody high = NewBody("Alto", 150, 150, 20f, Vector3.zero);
        Assert.AreEqual(100, high.CurrentMax);
        Assert.AreEqual(100, high.CurrentAmount);
        high.AddAttractionPercentage(50f);
        Assert.AreEqual(100, high.CurrentAmount, "Nunca supera 100");
    }

    // ---------------------------------------------------------------- Escenario 2

    [Test]
    public void Scenario2_AboveTheMax_ComesBackOneUnitEveryTwoSeconds_WithoutJumps()
    {
        AttractionBody vehicle = NewBody("Vehiculo", 30, 30, 20f, Vector3.zero);
        vehicle.AddAttractionPercentage(20f); // 30 → 36
        Assert.AreEqual(36, vehicle.CurrentAmount);

        for (int expected = 35; expected >= 30; expected--)
        {
            vehicle.Tick(2f);
            Assert.AreEqual(expected, vehicle.CurrentAmount, "Baja de a 1 cada 2 s");
        }

        vehicle.Tick(10f);
        Assert.AreEqual(30, vehicle.CurrentAmount, "Se queda en su máximo");
    }

    // ---------------------------------------------------------------- Escenario 3

    [Test]
    public void Scenario3_MaxChangeInGear_IsApproachedGradually()
    {
        AttractionBody vehicle = NewBody("Vehiculo", 30, 30, 20f, Vector3.zero);

        vehicle.SetMax(72);
        Assert.AreEqual(72, vehicle.CurrentMax);
        Assert.AreEqual(30, vehicle.CurrentAmount, "Sin saltos");
        vehicle.Tick(2f);
        Assert.AreEqual(31, vehicle.CurrentAmount);
        vehicle.Tick(10f);
        Assert.AreEqual(36, vehicle.CurrentAmount);

        vehicle.SetMax(30);
        vehicle.Tick(2f);
        Assert.AreEqual(35, vehicle.CurrentAmount, "Baja hacia el nuevo máximo con la misma regla");
        Assert.IsFalse(vehicle.IsBoosting, "El cambio por Marcha no acelera la generación");
    }

    [Test]
    public void Scenario3_GearComponent_UsesGear2Is30_AndGear3Is72()
    {
        GameObject vehicleObject = NewObject("Vehiculo", Vector3.zero);
        AttractionBody body = vehicleObject.AddComponent<AttractionBody>();
        body.Initialize(AttractionConfigLoader.LoadConfig(AttractionConfig.VehicleId));
        VehicleAttractionGear gear = vehicleObject.AddComponent<VehicleAttractionGear>();

        Assert.AreEqual(30, gear.ApplyGear(Marcha.Dos));
        Assert.AreEqual(72, gear.ApplyGear(Marcha.Tres));
        Assert.AreEqual(72, body.CurrentMax);
        Assert.AreEqual(30, body.CurrentAmount, "La cantidad no salta al cambiar de Marcha");
        Assert.AreEqual(30, gear.ApplyGear(Marcha.Dos));
    }

    // ---------------------------------------------------------------- Escenario 4

    [Test]
    public void Scenario4_InterestedInside_DrainsToOne_AndRecoversWhenItLeaves()
    {
        AttractionBody vehicle = NewBody("Vehiculo", 30, 30, 20f, Vector3.zero);
        InterestedBody monster = NewInterested("Monstruo", new Vector3(10f, 0f, 0f));

        vehicle.Tick(2f);
        Assert.IsTrue(vehicle.IsDrained);
        Assert.AreEqual(29, vehicle.CurrentAmount, "Baja de forma gradual");

        vehicle.Tick(200f);
        Assert.AreEqual(1, vehicle.CurrentAmount, "Baja hasta 1 y no menos");

        monster.transform.position = new Vector3(50f, 0f, 0f);
        vehicle.Tick(2f);
        Assert.IsFalse(vehicle.IsDrained);
        Assert.AreEqual(2, vehicle.CurrentAmount, "Sube de nuevo en cuanto sale");
        vehicle.Tick(200f);
        Assert.AreEqual(30, vehicle.CurrentAmount, "Hasta su máximo");
    }

    [Test]
    public void Scenario4_InterestedOutside_DoesNotDrain()
    {
        AttractionBody vehicle = NewBody("Vehiculo", 30, 20, 20f, Vector3.zero);
        NewInterested("Monstruo", new Vector3(25f, 0f, 0f));

        vehicle.Tick(2f);
        Assert.IsFalse(vehicle.IsDrained);
        Assert.AreEqual(21, vehicle.CurrentAmount);
    }

    // ---------------------------------------------------------------- Escenario 5

    [Test]
    public void Scenario5_InTwoAreas_AttendsOnlyOne_ChosenAtRandom()
    {
        AttractionBody vehicle = NewBody("Vehiculo", 30, 30, 20f, Vector3.zero, register: false);
        AttractionBody roca = NewBody("LaRoca", 24, 24, 120f, Vector3.zero, register: false);
        InterestedBody monster = NewInterested("Monstruo", Vector3.zero, register: false);

        monster.Random01 = () => 0f;
        monster.RefreshAttention(new IAttractionEmitter[] { vehicle, roca });
        Assert.AreSame(vehicle, monster.AttendedEmitter);

        InterestedBody other = NewInterested("Otro", Vector3.zero, register: false);
        other.Random01 = () => 0.99f;
        other.RefreshAttention(new IAttractionEmitter[] { vehicle, roca });
        Assert.AreSame(roca, other.AttendedEmitter, "La elección depende del azar");
    }

    [Test]
    public void Scenario5_KeepsItsChoice_UntilANewAreaTouchesIt_ThenRechoosesAmongActive()
    {
        AttractionBody vehicle = NewBody("Vehiculo", 30, 30, 20f, Vector3.zero, register: false);
        AttractionBody roca = NewBody("LaRoca", 24, 24, 120f, Vector3.zero, register: false);
        AttractionBody third = NewBody("Tercero", 10, 10, 50f, Vector3.zero, register: false);
        InterestedBody monster = NewInterested("Monstruo", Vector3.zero, register: false);

        float roll = 0f;
        int rolls = 0;
        monster.Random01 = () => { rolls++; return roll; };

        monster.RefreshAttention(new IAttractionEmitter[] { vehicle, roca });
        Assert.AreSame(vehicle, monster.AttendedEmitter);

        roll = 0.99f;
        monster.RefreshAttention(new IAttractionEmitter[] { vehicle, roca });
        Assert.AreSame(vehicle, monster.AttendedEmitter, "Sin Área nueva no vuelve a elegir");
        Assert.AreEqual(1, rolls);

        monster.RefreshAttention(new IAttractionEmitter[] { vehicle, roca, third });
        Assert.AreEqual(2, rolls, "Un Área nueva provoca otra elección al azar");
        Assert.AreSame(third, monster.AttendedEmitter);

        roll = 0f;
        monster.RefreshAttention(new IAttractionEmitter[] { vehicle, roca });
        Assert.AreSame(vehicle, monster.AttendedEmitter, "Si pierde la atendida, elige entre las activas");

        monster.RefreshAttention(Array.Empty<IAttractionEmitter>());
        Assert.IsNull(monster.AttendedEmitter);
    }

    [Test]
    public void Scenario5_RefreshFromTheRegistry_OnlySeesAreasThatContainIt()
    {
        AttractionBody vehicle = NewBody("Vehiculo", 30, 30, 20f, Vector3.zero);
        NewBody("LaRoca", 24, 24, 120f, new Vector3(500f, 0f, 0f));
        InterestedBody monster = NewInterested("Monstruo", new Vector3(5f, 0f, 0f));

        monster.Tick(0.1f);

        Assert.AreEqual(1, monster.ActiveAreas.Count);
        Assert.AreSame(vehicle, monster.AttendedEmitter);
    }

    // ---------------------------------------------------------------- Escenario 6

    [Test]
    public void Scenario6_DecayRate_IsAQuarterOfTheDrainRate()
    {
        AttractionSystemConfig config = AttractionSystemConfig.Current;
        Assert.AreEqual(0.5f, config.DrainUnitsPerSecond, 1e-5f, "1 u / 2 s");
        Assert.AreEqual(0.125f, config.ReactionDecayPerSecond, 1e-5f, "1/4 del drenaje");
    }

    [Test]
    public void Scenario6_OutsideTheArea_ReactionDecays_InsideItDoesNot()
    {
        AttractionBody vehicle = NewBody("Vehiculo", 30, 30, 20f, Vector3.zero, register: false);
        InterestedBody monster = NewInterested("Monstruo", Vector3.zero, register: false);
        monster.SetReaction(vehicle, 100f);

        monster.RefreshAttention(new IAttractionEmitter[] { vehicle });
        monster.DecayReactions(8f);
        Assert.AreEqual(100f, monster.GetReaction(vehicle), 1e-4f, "Dentro del Área no decae");

        monster.RefreshAttention(Array.Empty<IAttractionEmitter>());
        monster.DecayReactions(8f);
        Assert.AreEqual(99f, monster.GetReaction(vehicle), 1e-4f, "8 s × 0.125 u/s");

        monster.DecayReactions(10000f);
        Assert.AreEqual(0f, monster.GetReaction(vehicle), 1e-4f, "Nunca baja de 0");
    }

    [Test]
    public void Scenario6_ReactionIsSeparate_PerInterested_AndPerEmitter()
    {
        AttractionBody vehicle = NewBody("Vehiculo", 30, 30, 20f, Vector3.zero, register: false);
        AttractionBody roca = NewBody("LaRoca", 24, 24, 120f, Vector3.zero, register: false);
        InterestedBody a = NewInterested("A", Vector3.zero, register: false);
        InterestedBody b = NewInterested("B", Vector3.zero, register: false);

        a.AddReaction(vehicle, 50f);
        a.AddReaction(roca, 10f);
        b.AddReaction(vehicle, 5f);

        Assert.AreEqual(50f, a.GetReaction(vehicle));
        Assert.AreEqual(10f, a.GetReaction(roca));
        Assert.AreEqual(5f, b.GetReaction(vehicle));
        Assert.AreEqual(0f, b.GetReaction(roca));

        Assert.AreEqual(150f, a.AddReaction(vehicle, 500f), 1e-4f, "Solo sube hasta 200");
        Assert.AreEqual(200f, a.GetReaction(vehicle));
    }

    // ---------------------------------------------------------------- Escenario 7

    [Test]
    public void Scenario7_AttentionPort_RoutesToTheSourceBody_NotToTheBodyThatWasResolved()
    {
        AttractionBody roca = NewBody("LaRoca", 24, 24, 120f, new Vector3(300f, 0f, 0f));
        AttractionBody vehicle = NewBody("Vehiculo", 30, 30, 20f, Vector3.zero);
        IEnvironmentAttention port = roca; // lo que resolvería SensorEffectsManager si encuentra primero a La Roca

        Assert.AreEqual(3, port.IncreaseAttraction(vehicle.gameObject, 10f), "10 % de 30");
        Assert.AreEqual(33, vehicle.CurrentAmount);
        Assert.AreEqual(24, roca.CurrentAmount, "La Roca no recibe la Atracción del vehículo");

        port.ModifyAttractionArea(vehicle.gameObject, 80f, 5f);
        Assert.AreEqual(36f, port.GetAttractionRadius(vehicle.gameObject), 1e-3f, "Área del vehículo +80 %, instantánea");
        Assert.AreEqual(120f, roca.CurrentRadius, 1e-3f);

        GameObject noAttraction = NewObject("SinAtraccion", Vector3.zero);
        Assert.AreEqual(0, port.IncreaseAttraction(noAttraction, 10f));
        Assert.AreEqual(0f, port.GetAttractionRadius(noAttraction));
    }

    [Test]
    public void Scenario7_ReactionPort_RaisesOnlyInterestedInsideTheArea_TowardsThatObject()
    {
        AttractionBody vehicle = NewBody("Vehiculo", 30, 30, 20f, Vector3.zero);
        InterestedBody inside = NewInterested("Dentro", new Vector3(10f, 0f, 0f));
        InterestedBody outside = NewInterested("Fuera", new Vector3(30f, 0f, 0f));
        inside.SetReaction(vehicle, 50f);
        outside.SetReaction(vehicle, 50f);

        IEnemyReaction port = NewObject("Sistema", Vector3.zero).AddComponent<AttractionSystem>();
        int applied = port.IncreaseReaction(vehicle.gameObject, 4f, vehicle.CurrentRadius);

        Assert.AreEqual(2, applied, "4 % de 50");
        Assert.AreEqual(52f, inside.GetReaction(vehicle));
        Assert.AreEqual(50f, outside.GetReaction(vehicle), "Fuera del Área no recibe nada");
    }

    [Test]
    public void Scenario7_ReactionPort_KeepsFeedingTheProvisionalInterested()
    {
        AttractionBody vehicle = NewBody("Vehiculo", 30, 30, 20f, Vector3.zero);
        ProvisionalInterested legacy = NewObject("Provisional", new Vector3(5f, 0f, 0f)).AddComponent<ProvisionalInterested>();
        legacy.Configure(50);

        IEnemyReaction port = NewObject("Sistema", Vector3.zero).AddComponent<AttractionSystem>();
        Assert.AreEqual(2, port.IncreaseReaction(vehicle.gameObject, 4f, vehicle.CurrentRadius));
        Assert.AreEqual(52, legacy.CurrentReaction, "El monstruo de S5-03 no retrocede");
    }

    [Test]
    public void Scenario7_SensorEffectsManager_PrefersTheDefinitivePorts_WithoutSensorChanges()
    {
        NewBody("Vehiculo", 30, 30, 20f, Vector3.zero);
        NewObject("Sistema", Vector3.zero).AddComponent<AttractionSystem>();
        SensorEffectsManager manager = NewObject("Sensores", Vector3.zero).AddComponent<SensorEffectsManager>();

        manager.ResolveDependencies();

        Assert.IsInstanceOf<AttractionBody>(manager.Attention);
        Assert.IsInstanceOf<AttractionSystem>(manager.Reaction);
        Assert.IsNull(manager.GetComponent<ProvisionalEnvironmentAttention>(), "No hace falta el provisional");
        Assert.IsNull(manager.GetComponent<ProvisionalEnemyReaction>(), "No hace falta el provisional");
    }

    [Test]
    public void Scenario7_Bootstrap_IsIdempotent()
    {
        GameObject vehicle = NewObject("Vehiculo", Vector3.zero);

        AttractionBody first = AttractionBootstrap.InstallVehicle(vehicle);
        AttractionBody second = AttractionBootstrap.InstallVehicle(vehicle);

        Assert.AreSame(first, second);
        Assert.AreEqual(AttractionConfig.VehicleId, first.ConfigId);
        Assert.AreEqual(30, first.BaseMax);
        Assert.AreEqual(1, vehicle.GetComponents<VehicleAttractionGear>().Length);

        GameObject monster = NewObject("Monstruo", Vector3.zero);
        Assert.AreSame(AttractionBootstrap.InstallInterested(monster), AttractionBootstrap.InstallInterested(monster));
    }

    // ---------------------------------------------------------------- Escenario 8

    [Test]
    public void Scenario8_ShippedSystemJson_HasTheGddValues()
    {
        AttractionSystemConfig config = AttractionSystemConfigLoader.LoadConfig();

        Assert.AreEqual(1, config.minAttraction);
        Assert.AreEqual(100, config.maxAttraction);
        Assert.AreEqual(2f, config.regulationIntervalSeconds);
        Assert.AreEqual(1, config.regulationStep);
        Assert.AreEqual(2f, config.drainIntervalSeconds);
        Assert.AreEqual(0f, config.minReaction);
        Assert.AreEqual(200f, config.maxReaction);
        Assert.AreEqual(0.25f, config.reactionDecayFactor);
    }

    [Test]
    public void Scenario8_SystemParameters_AreAdjustableWithoutRecompiling()
    {
        AttractionSystemConfig custom = AttractionSystemConfig.CreateDefault();
        custom.maxAttraction = 80;
        custom.regulationIntervalSeconds = 1f;
        custom.reactionDecayFactor = 0.5f;
        AttractionSystemConfigLoader.SaveConfig(custom, tempDir);

        AttractionSystemConfig.Current = AttractionSystemConfigLoader.LoadConfig(tempDir);
        AttractionBody body = NewBody("Calibrado", 90, 70, 20f, Vector3.zero);

        Assert.AreEqual(80, body.CurrentMax, "El tope absoluto sale del JSON");
        body.Tick(1f);
        Assert.AreEqual(71, body.CurrentAmount, "El ritmo sale del JSON");
        Assert.AreEqual(0.25f, AttractionSystemConfig.Current.ReactionDecayPerSecond, 1e-5f);
    }

    [Test]
    public void Scenario8_MissingOrBrokenJson_FallsBackToTheGdd_AndSanitizes()
    {
        Assert.AreEqual(100, AttractionSystemConfigLoader.LoadConfig(tempDir).maxAttraction, "Sin archivo → GDD");

        AttractionSystemConfig broken = AttractionSystemConfig.CreateDefault();
        broken.regulationIntervalSeconds = 0f;
        broken.drainStep = 0;
        broken.maxReaction = -5f;
        AttractionSystemConfig sane = broken.Sanitized();

        Assert.AreEqual(2f, sane.regulationIntervalSeconds);
        Assert.AreEqual(1, sane.drainStep);
        Assert.GreaterOrEqual(sane.maxReaction, sane.minReaction);
    }
}
