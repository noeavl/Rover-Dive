// Assets/Tests/Editor/MonsterVehicleReactionControllerTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-03 — Las Reacciones 1 a 3 del monstruo frente al vehículo (GDD 16.6), de punta a punta sobre el
/// mismo <see cref="Rigidbody"/> y el mismo ciclo de turnos de S5-02: Rondar (Escenario 1), Interacción
/// (Escenario 2), Seguir (Escenario 3), la exclusión de turno (Escenario 4) y la salida del Área con la
/// Reacción disponible para volver a subir (Escenario 6).
/// <para>
/// Física simulada a mano (<see cref="SimulationMode.Script"/> + <see cref="Physics.Simulate"/>), como
/// <see cref="MonsterControllerTests"/>: en EditMode no corre <c>FixedUpdate</c>, así que el reloj avanza
/// llamando a <see cref="MonsterVehicleReactionController.Tick"/> directamente.
/// </para>
/// </summary>
public class MonsterVehicleReactionControllerTests
{
    private const float Dt = 0.02f;

    /// <summary>Lejos de SampleScene y de otras pruebas, como el resto de las pruebas de terreno.</summary>
    private static readonly Vector3 Arena = new Vector3(-1300f, 0f, -1300f);

    private SimulationMode previousSimulationMode;
    private GameObject monsterGO;
    private MonsterController monsterController;
    private MonsterVehicleReactionController reactionController;
    private ProvisionalInterested interested;
    private GameObject vehicleGO;
    private VehicleMovementController vehicle;
    private readonly List<GameObject> spawned = new List<GameObject>();
    private readonly List<AttractionBody> registered = new List<AttractionBody>();

    [SetUp]
    public void SetUp()
    {
        previousSimulationMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;

        foreach (AttractionBody stale in new List<AttractionBody>(AttractionRegistry.All))
        {
            AttractionRegistry.Unregister(stale);
        }

        monsterGO = MonsterBuilder.BuildMonsterHierarchy();
        spawned.Add(monsterGO);

        monsterController = monsterGO.GetComponent<MonsterController>();
        monsterController.Config = MonsterConfig.CreateDefault();
        monsterController.EnforceRigidbodySetup();

        // El Rigidbody no sincroniza su posición interna con el transform hasta el primer paso de
        // física: sin esto, el primer Tick (antes de cualquier Physics.Simulate) leería (0,0,0).
        Teleport(Arena);

        interested = monsterGO.GetComponent<ProvisionalInterested>();

        vehicleGO = new GameObject("Vehiculo_S5-03_Test");
        vehicleGO.transform.position = Arena + new Vector3(0f, 0f, 20f);
        vehicle = vehicleGO.AddComponent<VehicleMovementController>();
        spawned.Add(vehicleGO);

        // Sin terreno bajo él, el Rigidbody del vehículo caería por gravedad durante Physics.Simulate:
        // estas pruebas lo mueven a mano (transform), así que se vuelve cinemático.
        vehicle.Rigidbody.isKinematic = true;

        SensorEffectsManager sensors = vehicleGO.AddComponent<SensorEffectsManager>();
        sensors.ResolveDependencies();
        ProvisionalEnvironmentAttention attention = vehicleGO.GetComponent<ProvisionalEnvironmentAttention>();
        Assert.IsNotNull(attention, "SensorEffectsManager debe auto-agregar la atención provisional al vehículo");
        attention.Configure(100, 100, 50f);

        reactionController = monsterGO.GetComponent<MonsterVehicleReactionController>();
        reactionController.Vehicle = vehicle;
        reactionController.Config = ZeroPassiveConfig();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (AttractionBody body in registered)
        {
            AttractionRegistry.Unregister(body);
        }

        registered.Clear();

        foreach (GameObject go in spawned)
        {
            if (go != null)
            {
                Object.DestroyImmediate(go);
            }
        }

        spawned.Clear();
        Physics.simulationMode = previousSimulationMode;
    }

    // ------------------------------------------------------------------------------- Utilidades

    private static MonsterReactionConfig ZeroPassiveConfig()
    {
        MonsterReactionConfig config = MonsterReactionConfig.CreateDefault();
        config.passiveRisePerSecond = 0f;
        config.passiveDecayPerSecond = 0f;
        return config.Sanitized();
    }

    private void Teleport(Vector3 position)
    {
        monsterGO.transform.position = position;
        monsterController.Body.position = position;
        Physics.SyncTransforms();
    }

    private void Simulate(float seconds)
    {
        int steps = Mathf.CeilToInt(seconds / Dt);
        for (int i = 0; i < steps; i++)
        {
            reactionController.Tick(Dt);
            Physics.Simulate(Dt);
        }
    }

    private AttractionBody RegisterVehicleAsTarget(int amount = 77, float radius = 50f)
    {
        AttractionBody body = vehicleGO.AddComponent<AttractionBody>();
        AttractionConfig config = AttractionConfig.CreateDefault("VehiculoTest");
        config.turnsEnabled = false;
        config.maxAttraction = amount;
        config.initialAttraction = amount;
        config.areaRadius = radius;
        body.Initialize(config);
        AttractionRegistry.Register(body);
        registered.Add(body);
        return body;
    }

    private AttractionBody AddRock(Vector3 position, int amount, float radius)
    {
        var go = new GameObject("Roca_S5-03_Test");
        go.transform.position = position;
        AttractionBody body = go.AddComponent<AttractionBody>();

        AttractionConfig config = AttractionConfig.CreateLaRocaDefault();
        config.turnsEnabled = false;
        config.maxAttraction = amount;
        config.initialAttraction = amount;
        config.areaRadius = radius;
        body.Initialize(config);

        AttractionRegistry.Register(body);
        registered.Add(body);
        spawned.Add(go);
        return body;
    }

    // --------------------------------------------------------------- Escenario 1: Rondar (10-30)

    [Test]
    public void RoamingPositionsAtTheNearestSideOrbitsTwelveSecondsThenExitsSlowlyWithoutAddingReaction()
    {
        interested.Configure(15); // dentro del tramo exclusivo de Rondar (10-20): 20-30 lo gana Interacción

        reactionController.Tick(Dt);
        Assert.AreEqual(MonsterVehicleReactionController.ReactionPhase.Active, reactionController.Phase);
        Assert.AreEqual(MonsterReactionLevel.Roaming, reactionController.ActiveLevel);
        Assert.IsTrue(monsterController.ExternalControl, "El ciclo de Turno de S5-02 queda congelado");

        Simulate(12f);
        Assert.AreEqual(MonsterVehicleReactionController.ReactionPhase.Exiting, reactionController.Phase, "A los 12 s empieza a salir");

        Simulate(45f);
        Assert.AreEqual(MonsterVehicleReactionController.ReactionPhase.Idle, reactionController.Phase, "Termina de salir del Área");
        Assert.IsFalse(monsterController.ExternalControl, "El Turno de S5-02 se descongela al terminar");
        Assert.AreEqual(15, interested.CurrentReaction, "Rondar no suma ni resta Reacción al terminar");
    }

    [Test]
    public void OrbitRecentersOnTheVehicleIfItMovesWhileRoaming()
    {
        // Duración de Rondar estirada para esta prueba: lo que importa aquí es la geometría del
        // recentrado, no el límite de 12 s (ya cubierto en la prueba anterior).
        MonsterReactionConfig longRoaming = ZeroPassiveConfig();
        longRoaming.roamingDurationSeconds = 60f;
        reactionController.Config = longRoaming;

        interested.Configure(15); // dentro del tramo exclusivo de Rondar (10-20): 20-30 lo gana Interacción
        reactionController.Tick(Dt);
        Assert.AreEqual(MonsterReactionLevel.Roaming, reactionController.ActiveLevel);

        Simulate(8f); // tiempo de sobra para alcanzar el primer punto de rondeo

        vehicleGO.transform.position += new Vector3(40f, 0f, 0f);
        Physics.SyncTransforms();

        Simulate(8f); // tiempo de sobra para re-converger sobre el nuevo punto

        float distance = Vector3.Distance(monsterController.CurrentPosition, vehicle.transform.position);
        Assert.Less(distance, longRoaming.sideStandoffMeters + 2f, "El punto de rondeo sigue al vehículo tras moverse, en vez de quedar fijo en el sitio original");
    }

    // ---------------------------------------------------------- Escenario 2: Interacción (20-40)

    [Test]
    public void AtTwentyToThirtyInteractionWinsAndSnapsStaysStillForNineSecondsThenAddsTenFlatPoints()
    {
        interested.Configure(25); // solape 20-30: debe ganar Interacción, no Rondar

        reactionController.Tick(Dt);
        Assert.AreEqual(MonsterReactionLevel.Interaction, reactionController.ActiveLevel);

        Vector3 positionRightAfterSnap = monsterController.CurrentPosition;
        Assert.LessOrEqual(
            Vector3.Distance(positionRightAfterSnap, vehicle.transform.position),
            reactionController.Config.sideStandoffMeters + 0.5f,
            "Se ubica al lado del vehículo de inmediato");

        for (int i = 0; i < 50; i++)
        {
            reactionController.Tick(Dt);
            Physics.Simulate(Dt);
            Assert.AreEqual(Vector3.zero, monsterController.Body.linearVelocity, "Completamente quieto mientras dura la interacción");
        }

        Simulate(9f);
        Assert.AreEqual(MonsterVehicleReactionController.ReactionPhase.Exiting, reactionController.Phase, "A los 9 s empieza a salir");

        Simulate(45f);
        Assert.AreEqual(MonsterVehicleReactionController.ReactionPhase.Idle, reactionController.Phase);
        Assert.AreEqual(35, interested.CurrentReaction, "25 + 10 puntos planos, no 25 incrementado en un 10%");
    }

    // ---------------------------------------------------------------- Escenario 3: Seguir (40-80)

    [Test]
    public void FollowingPositionsBehindTheVehicleForFifteenSecondsThenAddsFourFlatPoints()
    {
        interested.Configure(60);

        reactionController.Tick(Dt);
        Assert.AreEqual(MonsterReactionLevel.Following, reactionController.ActiveLevel);

        Simulate(15f);
        Assert.AreEqual(MonsterVehicleReactionController.ReactionPhase.Exiting, reactionController.Phase, "A los 15 s empieza a salir");

        Vector3 behind = vehicle.transform.position - vehicle.transform.forward * reactionController.Config.followDistanceMeters;
        Assert.Less(Vector3.Distance(monsterController.CurrentPosition, behind), 3f, "Se acercó a la parte trasera del vehículo");

        Simulate(45f);
        Assert.AreEqual(MonsterVehicleReactionController.ReactionPhase.Idle, reactionController.Phase);
        Assert.AreEqual(64, interested.CurrentReaction, "60 + 4 puntos planos, no 60 incrementado en un 4%");
    }

    [Test]
    public void FollowingStaysStillWhenTheVehicleStopsAndConvergesWithoutOvershootWhenItMoves()
    {
        // Duración de Seguir estirada para esta prueba: lo que importa aquí es la convergencia con
        // retraso, no el límite de 15 s (ya cubierto en la prueba anterior).
        MonsterReactionConfig longFollowing = ZeroPassiveConfig();
        longFollowing.followingDurationSeconds = 120f;
        reactionController.Config = longFollowing;

        interested.Configure(60);
        reactionController.Tick(Dt);

        Simulate(8f); // vehículo quieto: el monstruo alcanza el punto trasero y se detiene
        Vector3 settled = monsterController.CurrentPosition;
        Simulate(1f);
        Assert.Less(
            Vector3.Distance(settled, monsterController.CurrentPosition), 0.01f,
            "Quieto una vez alcanzado, mientras el vehículo no se mueva");

        vehicleGO.transform.position += new Vector3(0f, 0f, 20f);
        Physics.SyncTransforms();

        float previousDistance = float.PositiveInfinity;
        for (int i = 0; i < 600; i++)
        {
            reactionController.Tick(Dt);
            Physics.Simulate(Dt);

            Vector3 behindNow = vehicle.transform.position - vehicle.transform.forward * reactionController.Config.followDistanceMeters;
            float distance = Vector3.Distance(monsterController.CurrentPosition, behindNow);
            Assert.LessOrEqual(distance, previousDistance + 0.5f, "Converge hacia el punto trasero, sin alejarse ni oscilar sin control");
            previousDistance = distance;
        }

        Assert.Less(previousDistance, 1f, "Termina alcanzando al vehículo por detrás, con retraso pero sin quedarse atrás para siempre");
    }

    // --------------------------------------------------------- Escenario 4: exclusión de turno

    [Test]
    public void EndingAnyReactionExcludesTheVehicleFromTheNextDeterminedTurnOnlyOnce()
    {
        interested.Configure(15); // Rondar: la más corta de simular

        AttractionBody vehicleTarget = RegisterVehicleAsTarget();
        AttractionBody roca = AddRock(Arena + new Vector3(400f, 0f, 0f), 24, 120f);

        Simulate(0.1f);
        Assert.AreEqual(MonsterReactionLevel.Roaming, reactionController.ActiveLevel);

        Simulate(60f);
        Assert.AreEqual(MonsterVehicleReactionController.ReactionPhase.Idle, reactionController.Phase, "La Reacción terminó de salir del Área");

        IReadOnlyList<MonsterTargetSnapshot> firstPlanTargets = monsterController.CollectTargets();
        Assert.AreEqual(1, firstPlanTargets.Count, "El vehículo queda vedado del próximo plan");
        Assert.AreEqual(roca.CurrentAmount, firstPlanTargets[0].Amount, "La roca sigue disponible (Escenario 4)");

        monsterController.Initialize();
        monsterController.Tick(monsterController.SecondsToNextTurn + Dt);

        IReadOnlyList<MonsterTargetSnapshot> afterOneTurn = monsterController.CollectTargets();
        Assert.AreEqual(2, afterOneTurn.Count, "La exclusión se consumió una sola vez y no vuelve a aplicarse");
        Assert.IsNotNull(vehicleTarget);
    }

    // -------------------------------------------------- Escenario 6: Reacción disponible de nuevo

    [Test]
    public void AfterExitingTheAreaThePassiveReactionIsAvailableToRiseAgain()
    {
        reactionController.Config = MonsterReactionConfig.CreateDefault(); // tasas reales, no en cero
        interested.Configure(15);

        Simulate(60f);
        Assert.AreEqual(MonsterVehicleReactionController.ReactionPhase.Idle, reactionController.Phase);
        Assert.IsFalse(
            MonsterVehicleReactionBrain.IsInsideArea(monsterController.CurrentPosition, vehicle.transform.position, 50f),
            "Terminó fuera del Área de Atracción del vehículo");

        int afterExit = interested.CurrentReaction;

        Teleport(vehicle.transform.position + Vector3.right * 5f);
        Simulate(4f);

        Assert.Greater(interested.CurrentReaction, afterExit, "Dentro del Área de nuevo, la Reacción vuelve a subir sola");
    }
}
