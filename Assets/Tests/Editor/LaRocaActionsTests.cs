// Assets/Tests/Editor/LaRocaActionsTests.cs
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-06 — La Roca reacciona al monstruo (GDD 16.7): Acción 1 «Soltar frutos» (+120 de Reacción, expulsión y
/// exclusión del siguiente turno) y Acción 2 «Destrucción de frutos» (desactivación permanente y una Acción
/// determinada inmediata). La roca actúa al terminar cada turno, una vez como mucho: Acción 1 con ≥5 de
/// Reacción; si no, Acción 2 con la probabilidad configurada (decisión de equipo).
/// </summary>
public class LaRocaActionsTests
{
    private const float Dt = 0.02f;
    private static readonly Vector3 Arena = new Vector3(-1500f, 0f, -1500f);

    private readonly List<GameObject> spawned = new List<GameObject>();
    private readonly List<AttractionBody> bodies = new List<AttractionBody>();
    private SimulationMode previousSimulationMode;
    private string tempDir;

    private LaRoca roca;
    private MonsterController monster;
    private InterestedBody interested;

    [SetUp]
    public void SetUp()
    {
        previousSimulationMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        TerrainRulesLoader.SetCurrent(TerrainRules.CreateDefault());
        AttractionSystemConfig.Current = AttractionSystemConfig.CreateDefault();
        foreach (AttractionBody stale in new List<AttractionBody>(AttractionRegistry.All)) AttractionRegistry.Unregister(stale);
        foreach (InterestedBody stale in new List<InterestedBody>(InterestedRegistry.All)) InterestedRegistry.Unregister(stale);
        tempDir = Path.Combine(Path.GetTempPath(), "RoverDive_S5-06_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        GameObject rocaGO = Spawn("LaRoca_S5-06", Arena);
        roca = rocaGO.AddComponent<LaRoca>();
        roca.Attraction.Initialize(AttractionConfigLoader.LoadConfig(AttractionConfig.LaRocaId));
        roca.Attraction.HasInterestedInside = _ => false;
        roca.ActionsConfig = LaRocaActionsConfig.CreateDefault();
        roca.MonsterReactionRisePerSecond = MonsterReactionConfig.DefaultPassiveRisePerSecond;
        roca.Random01 = () => 0.9f; // por defecto la Acción 2 no sale
        Register(roca.Attraction);

        GameObject monsterGO = Spawn("Monstruo_S5-06", Arena + new Vector3(50f, 0f, 0f));
        monster = monsterGO.AddComponent<MonsterController>();
        monster.Config = MonsterConfig.CreateDefault();
        monster.Random01 = () => 0.5f;
        monster.EnforceRigidbodySetup();
        interested = monsterGO.AddComponent<InterestedBody>();
        InterestedRegistry.Register(interested);
    }

    [TearDown]
    public void TearDown()
    {
        InterestedRegistry.Unregister(interested);
        foreach (AttractionBody body in bodies) AttractionRegistry.Unregister(body);
        foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
        spawned.Clear();
        bodies.Clear();
        AttractionSystemConfig.Current = null;
        Physics.simulationMode = previousSimulationMode;
        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
    }

    private GameObject Spawn(string name, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        spawned.Add(go);
        return go;
    }

    private void Register(AttractionBody body)
    {
        AttractionRegistry.Register(body);
        bodies.Add(body);
    }

    private AttractionBody AddOtherTarget(Vector3 position, int amount, float radius)
    {
        AttractionBody body = Spawn("OtroObjetivo", position).AddComponent<AttractionBody>();
        AttractionConfig config = AttractionConfig.CreateDefault("OtroObjetivo");
        config.turnsEnabled = false;
        config.maxAttraction = amount;
        config.initialAttraction = amount;
        config.areaRadius = radius;
        body.Initialize(config);
        body.HasInterestedInside = _ => false;
        Register(body);
        return body;
    }

    private void PlaceMonster(Vector3 position)
    {
        monster.transform.position = position;
        if (monster.Body != null) monster.Body.position = position;
    }

    private float DistanceToRock()
    {
        Vector3 delta = monster.CurrentPosition - roca.transform.position;
        delta.y = 0f;
        return delta.magnitude;
    }

    private bool RockIsATarget()
    {
        foreach (MonsterTargetSnapshot target in monster.CollectTargets())
        {
            if (ReferenceEquals(target.Identity, roca.gameObject)) return true;
        }

        return false;
    }

    // ---------------------------------------------------------------- Regla de elección

    [Test]
    public void Rule_Action1HasPriority_Action2IsRandom_NothingWhenOutside()
    {
        LaRocaActionsConfig config = LaRocaActionsConfig.CreateDefault();

        Assert.AreEqual(LaRocaAction.None, LaRocaActionRules.Choose(false, 50f, 0f, config), "Fuera del Área no pasa nada");
        Assert.AreEqual(LaRocaAction.DropFruits, LaRocaActionRules.Choose(true, 5f, 0f, config), "≥5: Acción 1 aunque la tirada saque la 2");
        Assert.AreEqual(LaRocaAction.DestroyFruits, LaRocaActionRules.Choose(true, 4.9f, 0.49f, config));
        Assert.AreEqual(LaRocaAction.None, LaRocaActionRules.Choose(true, 4.9f, 0.5f, config), "50 % por defecto");
    }

    // ---------------------------------------------------------------- Escenario 1

    [Test]
    public void Scenario1_DropFruits_Adds120Reaction_ExpelsTheMonster_AndExcludesTheRockNextTurn()
    {
        interested.SetReaction(roca.Attraction, 5f);
        MonsterController dropped = null;
        roca.FruitsDropped += (_, m) => dropped = m;

        Assert.AreEqual(LaRocaAction.DropFruits, roca.EvaluateTurn());

        Assert.AreEqual(125f, interested.GetReaction(roca.Attraction), 1e-4f, "5 + 120");
        Assert.Greater(DistanceToRock(), 120f, "Expulsado del Área de 120 m");
        Assert.IsFalse(roca.Attraction.IsInsideArea(monster.CurrentPosition));
        Assert.AreEqual(MonsterController.TurnPhase.Waiting, monster.Phase, "La expulsión termina su desplazamiento en curso");
        Assert.IsFalse(RockIsATarget(), "La roca no puede ser objetivo en el siguiente turno");
        Assert.AreSame(monster, dropped);
    }

    [Test]
    public void Scenario1_TheExclusion_LastsExactlyOneMonsterTurn()
    {
        interested.SetReaction(roca.Attraction, 5f);
        roca.EvaluateTurn();
        Assert.IsFalse(RockIsATarget());

        monster.Initialize();
        monster.Tick(monster.SecondsToNextTurn + Dt);

        Assert.IsTrue(RockIsATarget(), "Tras ese turno vuelve a ser elegible");
    }

    [Test]
    public void Scenario1_ExpulsionNearTheMapEdge_PicksAnotherDirectionInsideTheMap()
    {
        var map = new Bounds(Vector3.zero, new Vector3(400f, 20f, 400f));
        Vector3 rock = new Vector3(150f, 0f, 0f); // a 50 m del borde este
        Vector3 monsterAt = new Vector3(180f, 0f, 0f); // la salida natural es hacia el borde

        Vector3 exit = LaRocaActionRules.ExpulsionPoint(rock, monsterAt, 120f, 2f, map, 6f);

        Vector3 offset = exit - rock;
        offset.y = 0f;
        Assert.Greater(offset.magnitude, 120f, "Fuera del Área");
        Assert.LessOrEqual(Mathf.Abs(exit.x), 194f, "Dentro del mapa (con margen)");
        Assert.LessOrEqual(Mathf.Abs(exit.z), 194f);
    }

    // ---------------------------------------------------------------- Escenario 2 y 3

    [Test]
    public void Scenario2_DestroyFruits_DisablesTheRock_AndForcesOneImmediateDeterminedAction()
    {
        AttractionBody vehicle = AddOtherTarget(Arena + new Vector3(0f, 0f, 400f), 30, 20f);
        monster.Random01 = () => 0.1f; // con esta tirada el monstruo vagaría (30 %): la acción forzada no sortea
        roca.Random01 = () => 0f;
        bool destroyedEvent = false;
        roca.Destroyed += _ => destroyedEvent = true;

        Assert.AreEqual(LaRocaAction.DestroyFruits, roca.EvaluateTurn());

        Assert.IsTrue(roca.IsDestroyed);
        Assert.IsTrue(destroyedEvent);
        Assert.IsFalse(roca.gameObject.activeSelf, "Desactivada");
        Assert.AreEqual(MonsterController.TurnPhase.Moving, monster.Phase, "La Acción determinada empieza de inmediato");
        Assert.AreEqual(MonsterTurnKind.Determined, monster.CurrentPlan.Kind);
        Assert.IsFalse(RockIsATarget(), "La roca destruida ya no es objetivo");
        Assert.AreEqual(1, monster.CollectTargets().Count);
        Assert.AreEqual(vehicle.CurrentAmount, monster.CollectTargets()[0].Amount);
    }

    [Test]
    public void Scenario2_AfterTheForcedAction_TheMonsterGoesBackToItsNormalCycle()
    {
        AddOtherTarget(Arena + new Vector3(0f, 0f, 400f), 30, 20f);
        monster.ForceDeterminedActionNow();
        Assert.AreEqual(MonsterController.TurnPhase.Moving, monster.Phase);

        for (int i = 0; i < 2000 && monster.Phase == MonsterController.TurnPhase.Moving; i++)
        {
            monster.Tick(Dt);
            Physics.Simulate(Dt);
        }

        Assert.AreEqual(MonsterController.TurnPhase.Waiting, monster.Phase, "Termina el desplazamiento forzado");
        Assert.That(monster.SecondsToNextTurn, Is.InRange(7f, 10f), "Y vuelve a su espera normal de 7–10 s");
    }

    [Test]
    public void Scenario3_TheDestroyedRock_NeverActsOrEmitsAgain()
    {
        roca.Random01 = () => 0f;
        roca.EvaluateTurn();

        interested.SetReaction(roca.Attraction, 50f);
        Assert.AreEqual(LaRocaAction.None, roca.EvaluateTurn(), "No vuelve a actuar");
        float before = interested.GetReaction(roca.Attraction);
        roca.TickMonsterReaction(10f);
        Assert.AreEqual(before, interested.GetReaction(roca.Attraction), "Ya no hace subir la Reacción");
        Assert.IsFalse(roca.Attraction.isActiveAndEnabled, "Sin Atracción activa");
        CollectionAssert.DoesNotContain(AttractionRegistry.BodiesAt(Arena), roca.Attraction);
    }

    // ---------------------------------------------------------------- Escenario 4

    [Test]
    public void Scenario4_DropFruits_DoesNotDestroyTheRock_AndItCanActAgainLater()
    {
        interested.SetReaction(roca.Attraction, 5f);
        roca.EvaluateTurn();

        Assert.IsFalse(roca.IsDestroyed);
        Assert.IsTrue(roca.gameObject.activeSelf);

        PlaceMonster(Arena + new Vector3(30f, 0f, 0f));
        Assert.AreEqual(LaRocaAction.DropFruits, roca.EvaluateTurn(), "En un turno posterior vuelve a soltar frutos");
        Assert.AreEqual(200f, interested.GetReaction(roca.Attraction), 1e-4f, "125 + 120 recortado a 200");
    }

    // ---------------------------------------------------------------- Escenario 5

    [Test]
    public void Scenario5_ReactionTowardsTheRock_RisesInsideItsArea_LikeTowardsTheVehicle()
    {
        roca.TickMonsterReaction(20f);
        Assert.AreEqual(5f, interested.GetReaction(roca.Attraction), 1e-3f, "0.25 u/s × 20 s");

        PlaceMonster(Arena + new Vector3(300f, 0f, 0f));
        roca.TickMonsterReaction(20f);
        Assert.AreEqual(5f, interested.GetReaction(roca.Attraction), 1e-3f, "Fuera del Área la roca no la sube");
    }

    [Test]
    public void Scenario5_WhileChasingTheVehicle_TheMonsterCanStillTriggerTheRock()
    {
        monster.ExternalControl = true; // una Reacción frente al vehículo tiene el control (S5-03)
        interested.SetReaction(roca.Attraction, 6f);

        Assert.AreEqual(LaRocaAction.DropFruits, roca.EvaluateTurn());
        Assert.Greater(DistanceToRock(), 120f);
        Assert.IsTrue(monster.ExternalControl, "La roca no toca las reglas de las Reacciones del monstruo");
    }

    [Test]
    public void Scenario5_MonsterOutsideTheArea_TriggersNothing()
    {
        PlaceMonster(Arena + new Vector3(200f, 0f, 0f));
        interested.SetReaction(roca.Attraction, 50f);
        roca.Random01 = () => 0f;

        Assert.AreEqual(LaRocaAction.None, roca.EvaluateTurn());
        Assert.IsFalse(roca.IsDestroyed);
    }

    // ---------------------------------------------------------------- Escenario 6

    [Test]
    public void Scenario6_ShippedJson_HasTheGddValues()
    {
        LaRocaActionsConfig config = LaRocaActionsConfigLoader.LoadConfig();

        Assert.AreEqual(5f, config.action1ReactionThreshold);
        Assert.AreEqual(120f, config.action1ReactionBonus);
        Assert.IsTrue(config.excludeFromNextMonsterTurn);
        Assert.AreEqual(0.5f, config.action2ChancePerTurn);
        Assert.AreEqual(120f, AttractionConfigLoader.LoadConfig(AttractionConfig.LaRocaId).areaRadius, "Radio en LaRoca.json");
    }

    [Test]
    public void Scenario6_InteractionParameters_AreAdjustableWithoutRecompiling()
    {
        LaRocaActionsConfig custom = LaRocaActionsConfig.CreateDefault();
        custom.action1ReactionThreshold = 10f;
        custom.action1ReactionBonus = 30f;
        custom.excludeFromNextMonsterTurn = false;
        custom.action2ChancePerTurn = 0f;
        LaRocaActionsConfigLoader.SaveConfig(custom, tempDir);
        roca.ActionsConfig = LaRocaActionsConfigLoader.LoadConfig(tempDir);
        roca.Random01 = () => 0f;

        interested.SetReaction(roca.Attraction, 9f);
        Assert.AreEqual(LaRocaAction.None, roca.EvaluateTurn(), "Umbral 10 y Acción 2 apagada");

        interested.SetReaction(roca.Attraction, 10f);
        Assert.AreEqual(LaRocaAction.DropFruits, roca.EvaluateTurn());
        Assert.AreEqual(40f, interested.GetReaction(roca.Attraction), 1e-4f, "Bono del JSON");
        Assert.IsTrue(RockIsATarget(), "Exclusión apagada desde el JSON");

        Assert.AreEqual(0.5f, LaRocaActionsConfigLoader.LoadConfig(Path.Combine(tempDir, "no-existe")).action2ChancePerTurn,
            "Sin archivo → valores por defecto");
    }
}
