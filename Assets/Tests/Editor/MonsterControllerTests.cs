// Assets/Tests/Editor/MonsterControllerTests.cs
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-02 — El monstruo en movimiento (GDD 16.6): ciclo de turnos de 7 a 10 s que solo se reinicia cuando
/// termina el desplazamiento (Escenario 1), desplazamiento físico en x/z que no sale del mapa ni cae por
/// un borde (Escenario 4) y parámetros ajustables sin recompilar (Escenario 7).
/// <para>
/// El reloj se comprueba con <see cref="MonsterController.Tick"/>, puro respecto al tiempo. El
/// desplazamiento real se comprueba con física simulada a mano
/// (<see cref="SimulationMode.Script"/> + <see cref="Physics.Simulate"/>), como hace
/// <see cref="LevelTestDriver"/>, porque en EditMode no corre <c>FixedUpdate</c>.
/// </para>
/// </summary>
public class MonsterControllerTests
{
    private const float Dt = 0.02f;

    /// <summary>Lejos de SampleScene y de los niveles instalados, como el resto de las pruebas de terreno.</summary>
    private static readonly Vector3 Arena = new Vector3(-900f, 0f, -900f);

    private SimulationMode previousSimulationMode;
    private string tempDir;
    private GameObject monsterGO;
    private MonsterController monster;
    private readonly List<GameObject> spawned = new List<GameObject>();
    private readonly List<AttractionBody> registered = new List<AttractionBody>();

    [SetUp]
    public void SetUp()
    {
        previousSimulationMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        TerrainRulesLoader.SetCurrent(TerrainRules.CreateDefault());

        // El registro de Atracción es estático y en EditMode no se reinicia solo: se parte de cero.
        foreach (AttractionBody stale in new List<AttractionBody>(AttractionRegistry.All))
        {
            AttractionRegistry.Unregister(stale);
        }

        tempDir = Path.Combine(Path.GetTempPath(), "RoverDive_S5-02_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        monsterGO = new GameObject("Monstruo_S5-02_Test");
        monsterGO.transform.position = Arena;
        monster = monsterGO.AddComponent<MonsterController>();
        monster.Config = MonsterConfig.CreateDefault();
        monster.Random01 = () => 0.5f;
        monster.EnforceRigidbodySetup();
        spawned.Add(monsterGO);
    }

    [TearDown]
    public void TearDown()
    {
        // El registro de Atracción es estático y en EditMode nunca se reinicia solo: una entrada que se
        // quede aquí envenenaría a AttractionBodyTests y a Mision2PlanoTests.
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

        TerrainRulesLoader.SetCurrent(null);
        Physics.simulationMode = previousSimulationMode;
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, true);
        }
    }

    // ------------------------------------------------------------------------------- Utilidades

    /// <summary>Tiradas en el orden en que las consume el controlador, repetidas en bucle.</summary>
    private void UseRolls(params float[] rolls)
    {
        int index = 0;
        monster.Random01 = () => rolls[index++ % rolls.Length];
    }

    private void Teleport(Vector3 position)
    {
        monsterGO.transform.position = position;
        monster.Body.position = position;
        Physics.SyncTransforms();
    }

    private AttractionBody AddTarget(Vector3 position, int amount, float radius)
    {
        var go = new GameObject("Atraccion_S5-02_Test");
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

    private GameObject AddGround(float xMin, float xMax, float zMin, float zMax, float topY = 0f)
    {
        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = "Suelo_S5-02_Test";
        slab.transform.position = new Vector3((xMin + xMax) * 0.5f, topY - 0.5f, (zMin + zMax) * 0.5f);
        slab.transform.localScale = new Vector3(xMax - xMin, 1f, zMax - zMin);
        spawned.Add(slab);
        Physics.SyncTransforms();
        return slab;
    }

    /// <summary>Avanza reloj y física a la vez, como haría el bucle de <c>FixedUpdate</c>.</summary>
    private void Simulate(float seconds)
    {
        int steps = Mathf.CeilToInt(seconds / Dt);
        for (int i = 0; i < steps; i++)
        {
            monster.Tick(Dt);
            Physics.Simulate(Dt);
        }
    }

    // --------------------------------------------------- Escenario 1: ciclo de turnos

    [Test]
    public void TheWaitIsAlwaysBetweenSevenAndTenSeconds()
    {
        for (int i = 0; i <= 20; i++)
        {
            float roll = i / 20f;
            monster.Random01 = () => roll;
            monster.Initialize();

            Assert.GreaterOrEqual(monster.SecondsToNextTurn, 7f, "El turno nunca baja de 7 s");
            Assert.LessOrEqual(monster.SecondsToNextTurn, 10f, "El turno nunca pasa de 10 s");
        }
    }

    [Test]
    public void ANewTurnStartsOnlyWhenTheDisplacementEnds()
    {
        monster.Initialize();
        Assert.AreEqual(MonsterController.TurnPhase.Waiting, monster.Phase);

        monster.Tick(6.9f);
        Assert.AreEqual(MonsterController.TurnPhase.Waiting, monster.Phase, "A los 6.9 s todavía espera");

        monster.Tick(1.7f);
        Assert.AreEqual(MonsterController.TurnPhase.Moving, monster.Phase, "Pasados los 8.5 s se desplaza");
        Assert.Greater(monster.CurrentPlan.Distance, 0f);

        // Mientras no llega al punto de llegada no empieza ningún turno nuevo.
        for (int i = 0; i < 100; i++)
        {
            monster.Tick(Dt);
            Assert.AreEqual(MonsterController.TurnPhase.Moving, monster.Phase, "El turno siguiente no arranca a medio camino");
        }

        Teleport(monster.CurrentPlan.LandingPoint);
        monster.Tick(Dt);

        Assert.AreEqual(MonsterController.TurnPhase.Waiting, monster.Phase, "Al llegar se abre la espera siguiente");
        Assert.GreaterOrEqual(monster.SecondsToNextTurn, 7f);
        Assert.LessOrEqual(monster.SecondsToNextTurn, 10f);
    }

    [Test]
    public void EachTurnDrawsAFreshWaitWithinTheRange()
    {
        float[] rolls = { 0f, 1f, 0.5f, 0.25f };
        int index = 0;
        monster.Random01 = () => rolls[index++ % rolls.Length];
        monster.Initialize();

        var waits = new List<float>();
        for (int turn = 0; turn < 6; turn++)
        {
            waits.Add(monster.SecondsToNextTurn);
            monster.Tick(monster.SecondsToNextTurn + Dt);
            Assert.AreEqual(MonsterController.TurnPhase.Moving, monster.Phase);
            Teleport(monster.CurrentPlan.LandingPoint);
            monster.Tick(Dt);
            Assert.AreEqual(MonsterController.TurnPhase.Waiting, monster.Phase);
        }

        foreach (float wait in waits)
        {
            Assert.GreaterOrEqual(wait, 7f);
            Assert.LessOrEqual(wait, 10f);
        }

        Assert.Greater(new HashSet<float>(waits).Count, 1, "Cada turno sortea su propia espera, no la repite");
    }

    [Test]
    public void AHugeFrameConsumesOnlyOneWaitAndSpillsIntoTheDisplacement()
    {
        // Los turnos del monstruo van en serie, no en ciclo: un delta enorme no puede comerse dos esperas.
        monster.Initialize();
        float wait = monster.SecondsToNextTurn;

        monster.Tick(wait + 5f);

        Assert.AreEqual(MonsterController.TurnPhase.Moving, monster.Phase, "Un frame largo abre un desplazamiento, no dos esperas");
        Assert.AreEqual(5f, monster.DisplacementSeconds, 1e-3f, "El sobrante de la espera se le regala al desplazamiento");
    }

    [Test]
    public void AHungDisplacementIsCutByTheSafetyTimeout()
    {
        MonsterConfig config = MonsterConfig.CreateDefault();
        config.maxDisplacementSeconds = 3f;
        monster.Config = config;
        monster.Initialize();

        monster.Tick(monster.SecondsToNextTurn + Dt);
        Assert.AreEqual(MonsterController.TurnPhase.Moving, monster.Phase);

        // Sin física el cuerpo no avanza: sin el seguro, el ciclo de turnos se quedaría colgado.
        for (int i = 0; i < 200 && monster.Phase == MonsterController.TurnPhase.Moving; i++)
        {
            monster.Tick(Dt);
        }

        Assert.AreEqual(MonsterController.TurnPhase.Waiting, monster.Phase, "El seguro cierra el desplazamiento");
        Assert.GreaterOrEqual(monster.SecondsToNextTurn, 7f);
    }

    // ------------------------------------------- Escenario 4: desplazamiento físico

    [Test]
    public void TheFiftyNewtonsOfTheGddBecomeTheAccelerationAndTheTopSpeed()
    {
        MonsterConfig config = MonsterConfig.CreateDefault();

        Assert.AreEqual(50f, config.pushForceNewtons, 1e-4f, "Los 50 N del GDD 16.6");
        Assert.AreEqual(1f, config.Acceleration, 1e-4f, "F / m");
        Assert.AreEqual(5f, config.TerminalSpeed, 1e-4f, "F / (m · d): la misma velocidad base del vehículo");
    }

    [Test]
    public void TheSpeedRampsUpToTheTopSpeedAndBrakesToArriveExactly()
    {
        Assert.AreEqual(0f, MonsterController.SpeedTowards(0f, 0f, 1f, 5f, Dt), 1e-4f, "Sin camino no hay velocidad");
        Assert.AreEqual(Dt, MonsterController.SpeedTowards(0f, 100f, 1f, 5f, Dt), 1e-4f, "Arranca acelerando a F/m");
        Assert.AreEqual(5f, MonsterController.SpeedTowards(5f, 100f, 1f, 5f, Dt), 1e-4f, "No pasa de la velocidad punta");

        // A 2 m del destino, la velocidad que todavía permite frenar es sqrt(2·a·d) = 2 m/s.
        Assert.AreEqual(2f, MonsterController.SpeedTowards(5f, 2f, 1f, 5f, Dt), 1e-4f, "Frena para no pasarse de la banda");
    }

    [Test]
    public void OverAHoleWithNoGroundTheMonsterKeepsItsHeight()
    {
        Assert.AreEqual(0f, MonsterController.VerticalSpeedToGround(4f, false, 0f, 0f, Dt), 1e-4f,
            "Sin suelo bajo los pies no hay velocidad vertical: cruza el hoyo sin caer");
        Assert.AreEqual(0f, MonsterController.VerticalSpeedToGround(0f, true, 0f, 0f, Dt), 1e-4f);

        // Con suelo medio metro más abajo, baja ese medio metro en un paso de física.
        Assert.AreEqual(-0.5f / Dt, MonsterController.VerticalSpeedToGround(0f, true, -0.5f, 0f, Dt), 1e-3f);
    }

    [Test]
    public void WithRealPhysicsItLandsInTheIntermediateBandWithoutLeavingTheGround()
    {
        AddGround(Arena.x - 200f, Arena.x + 200f, Arena.z - 200f, Arena.z + 200f);
        AttractionBody target = AddTarget(Arena, 24, 120f);

        MonsterConfig config = MonsterConfig.CreateDefault();
        config.maxDisplacementSeconds = 60f;
        monster.Config = config;

        // rollAction 0.9 = acción determinada; rollBand 0.5 = el centro de la banda (60 m).
        UseRolls(0.5f, 0.9f, 0f, 0.5f, 0.5f, 0.5f);
        Teleport(Arena + new Vector3(0f, 0f, 100f));
        monster.Initialize();

        Simulate(monster.SecondsToNextTurn + 0.1f);
        Assert.AreEqual(MonsterController.TurnPhase.Moving, monster.Phase);
        Assert.AreEqual(MonsterTurnKind.Determined, monster.CurrentPlan.Kind, "70 %: va a por el objeto con Atracción");

        float topSpeed = 0f;
        for (int i = 0; i < 4000 && monster.Phase == MonsterController.TurnPhase.Moving; i++)
        {
            monster.Tick(Dt);
            Physics.Simulate(Dt);
            topSpeed = Mathf.Max(topSpeed, new Vector2(monster.Body.linearVelocity.x, monster.Body.linearVelocity.z).magnitude);
        }

        Assert.AreEqual(MonsterController.TurnPhase.Waiting, monster.Phase, "El desplazamiento terminó por llegada, no por el seguro");
        Assert.LessOrEqual(topSpeed, config.TerminalSpeed + 0.1f, "Nunca pasa de la velocidad punta que dan los 50 N");

        Vector3 delta = monster.CurrentPosition - target.transform.position;
        delta.y = 0f;
        Assert.AreEqual(60f, delta.magnitude, 1.5f, "Queda en el rango intermedio del Área, ni en el borde ni encima");
        Assert.AreEqual(0f, monster.CurrentPosition.y, 0.05f, "Sigue la altura del suelo sondeado");
    }

    [Test]
    public void WithRealPhysicsItCrossesAHoleWithoutFalling()
    {
        // Dos losas con un hueco de 40 m entre ellas: el monstruo lo atraviesa conservando su altura.
        AddGround(Arena.x - 100f, Arena.x + 100f, Arena.z + 20f, Arena.z + 120f);
        AddGround(Arena.x - 100f, Arena.x + 100f, Arena.z - 120f, Arena.z - 20f);
        AttractionBody target = AddTarget(Arena + new Vector3(0f, 0f, -100f), 24, 120f);

        MonsterConfig config = MonsterConfig.CreateDefault();
        config.maxDisplacementSeconds = 60f;
        config.maxStepMeters = 200f;
        monster.Config = config;

        UseRolls(0.5f, 0.9f, 0f, 0.5f, 0.5f, 0.5f);
        Teleport(Arena + new Vector3(0f, 0f, 100f));
        monster.Initialize();

        float lowest = float.PositiveInfinity;
        Simulate(monster.SecondsToNextTurn + 0.1f);
        Assert.AreEqual(MonsterController.TurnPhase.Moving, monster.Phase);
        for (int i = 0; i < 4000 && monster.Phase == MonsterController.TurnPhase.Moving; i++)
        {
            monster.Tick(Dt);
            Physics.Simulate(Dt);
            lowest = Mathf.Min(lowest, monster.CurrentPosition.y);
        }

        Assert.GreaterOrEqual(lowest, -0.1f, "Nunca cae por el hueco: sin suelo conserva su altura");
        Assert.Less(monster.CurrentPosition.z, Arena.z + 20f, "Cruzó el hueco de camino al objetivo");
        Assert.IsNotNull(target);
    }

    [Test]
    public void TheMonsterNeverLeavesTheMap()
    {
        monster.MapBounds = new Bounds(Arena, new Vector3(200f, 20f, 200f));
        MonsterConfig config = MonsterConfig.CreateDefault();
        monster.Config = config;

        float limit = 100f - config.edgeMarginMeters;

        for (int turn = 0; turn < 24; turn++)
        {
            float roll = (turn * 7 % 20) / 20f;
            monster.Random01 = () => roll;
            monster.Initialize();
            monster.Tick(monster.SecondsToNextTurn + Dt);

            Vector3 landing = monster.CurrentPlan.LandingPoint;
            Assert.LessOrEqual(Mathf.Abs(landing.x - Arena.x), limit + 0.01f, "El punto de llegada nunca sale del mapa");
            Assert.LessOrEqual(Mathf.Abs(landing.z - Arena.z), limit + 0.01f);

            Teleport(landing);
            monster.Tick(Dt);
        }
    }

    [Test]
    public void PlacedOutsideTheMapItIsBroughtBackBeforeMoving()
    {
        monster.MapBounds = new Bounds(Arena, new Vector3(200f, 20f, 200f));
        monster.Initialize();
        Teleport(Arena + new Vector3(500f, 0f, 500f));

        monster.Tick(monster.SecondsToNextTurn + Dt);

        Vector3 position = monster.CurrentPosition;
        float limit = 100f - monster.Config.edgeMarginMeters;
        Assert.LessOrEqual(Mathf.Abs(position.x - Arena.x), limit + 0.01f);
        Assert.LessOrEqual(Mathf.Abs(position.z - Arena.z), limit + 0.01f);
    }

    [Test]
    public void TheRigidbodyIsTheSameModelAsTheVehicleButNeitherFallsNorRotates()
    {
        Rigidbody body = monster.Body;

        Assert.IsFalse(body.isKinematic, "Mismo modelo físico que el vehículo (decisión de PM)");
        Assert.IsFalse(body.useGravity, "No cae por los bordes del mapa (GDD 1.1 §17.2)");
        Assert.AreEqual(RigidbodyConstraints.FreezeRotation, body.constraints);
        Assert.AreEqual(MonsterConfig.DefaultMassKg, body.mass, 1e-4f);
        Assert.AreEqual(MonsterConfig.DefaultLinearDamping, body.linearDamping, 1e-4f);
    }

    // ---------------------------------------- Objetivos: el registro de Atracción

    [Test]
    public void TheTargetsAreTheLiveAttractionObjectsOfTheLevel()
    {
        AttractionBody roca = AddTarget(Arena + Vector3.forward * 40f, 24, 120f);
        AttractionBody senuelo = AddTarget(Arena + Vector3.right * 40f, 60, 80f);

        IReadOnlyList<MonsterTargetSnapshot> targets = monster.CollectTargets();

        Assert.AreEqual(2, targets.Count);
        Assert.AreEqual(24, targets[0].Amount);
        Assert.AreEqual(120f, targets[0].BaseRadius, 1e-3f);
        Assert.AreEqual(60, targets[1].Amount);
        Assert.AreEqual(80f, targets[1].BaseRadius, 1e-3f);
        Assert.IsNotNull(roca);
        Assert.IsNotNull(senuelo);
    }

    [Test]
    public void ADestroyedAttractionObjectIsNoLongerATarget()
    {
        AttractionBody doomed = AddTarget(Arena + Vector3.forward * 40f, 24, 120f);
        AddTarget(Arena + Vector3.right * 40f, 60, 80f);

        Object.DestroyImmediate(doomed.gameObject);

        Assert.AreEqual(1, monster.CollectTargets().Count, "Las entradas muertas del registro estático se descartan");
    }

    [Test]
    public void TheMonsterEmitsNoAttraction()
    {
        // Regla 7 de la HU: el monstruo es «Interesado», no emisor, y no se elige a sí mismo.
        Assert.IsNull(monsterGO.GetComponent<AttractionBody>());
        foreach (MonsterTargetSnapshot target in monster.CollectTargets())
        {
            Assert.AreNotEqual(monsterGO.transform.position, target.Position, "El monstruo no se elige a sí mismo");
        }
    }

    // ----------------------------- Puntos de extensión para las Reacciones 1 a 3 (S5-03)

    [Test]
    public void FreezingTheTurnKeepsTheWaitCountdownAndTheLandingPointIntact()
    {
        monster.Initialize();
        monster.Tick(3f);
        float secondsLeftBeforeFreeze = monster.SecondsToNextTurn;

        monster.ExternalControl = true;
        monster.Tick(100f);

        Assert.AreEqual(MonsterController.TurnPhase.Waiting, monster.Phase, "Congelado no avanza de fase");
        Assert.AreEqual(secondsLeftBeforeFreeze, monster.SecondsToNextTurn, 1e-4f, "El progreso de la espera no se pierde");

        monster.ExternalControl = false;
        monster.Tick(monster.SecondsToNextTurn + Dt);
        Assert.AreEqual(MonsterController.TurnPhase.Moving, monster.Phase, "Al descongelar retoma donde iba");
    }

    [Test]
    public void ExclusionAppliesToExactlyOneUpcomingPlanThenClears()
    {
        // Se simula el vehículo como un AttractionBody más (hoy el real es S5-07): el mecanismo de
        // exclusión debe funcionar sobre cualquier identidad, no solo sobre un tipo concreto.
        AttractionBody roca = AddTarget(Arena, 24, 120f);
        AttractionBody fakeVehicle = AddTarget(Arena + Vector3.right * 10f, 90, 50f);

        monster.ExcludeFromNextDeterminedTurn(fakeVehicle.gameObject);

        IReadOnlyList<MonsterTargetSnapshot> filtered = monster.CollectTargets();
        Assert.AreEqual(1, filtered.Count, "El objetivo vedado no aparece mientras la exclusión siga sin consumirse");
        Assert.AreEqual(roca.CurrentAmount, filtered[0].Amount, "La roca sigue disponible");

        monster.Initialize();
        monster.Tick(monster.SecondsToNextTurn + Dt);

        IReadOnlyList<MonsterTargetSnapshot> afterOneTurn = monster.CollectTargets();
        Assert.AreEqual(2, afterOneTurn.Count, "La exclusión se consumió en el primer BeginDisplacement y no vuelve a aplicarse");
    }

    // ------------------------------------------ Escenario 7: ajustable sin recompilar

    [Test]
    public void ShippedJsonHasTheGddValues()
    {
        MonsterConfig config = MonsterConfigLoader.LoadConfig();

        Assert.AreEqual(7f, config.turnMinSeconds, 1e-4f);
        Assert.AreEqual(10f, config.turnMaxSeconds, 1e-4f);
        Assert.AreEqual(30f, config.wanderPercentage, 1e-4f);
        Assert.AreEqual(0.5f, config.targetHalvingFactor, 1e-4f);
        Assert.AreEqual(50f, config.pushForceNewtons, 1e-4f);
    }

    [Test]
    public void ConfigIsAdjustableWithoutRecompilingAndSanitized()
    {
        File.WriteAllText(
            MonsterConfigLoader.GetConfigJsonPath(tempDir),
            "{ \"turnMinSeconds\": 2.0, \"turnMaxSeconds\": 1.0, \"wanderPercentage\": 180.0, " +
            "\"targetHalvingFactor\": 4.0, \"pushForceNewtons\": -5.0, \"areaBandMinFraction\": 0.9, " +
            "\"areaBandMaxFraction\": 0.1 }");

        MonsterConfig config = MonsterConfigLoader.LoadConfig(tempDir);

        Assert.AreEqual(2f, config.turnMinSeconds, 1e-4f, "El rango del turno se puede calibrar");
        Assert.AreEqual(2f, config.turnMaxSeconds, 1e-4f, "Un rango invertido se endereza");
        Assert.AreEqual(100f, config.wanderPercentage, 1e-4f, "Un porcentaje imposible se recorta");
        Assert.AreEqual(1f, config.targetHalvingFactor, 1e-4f, "Un factor mayor que 1 invertiría la jerarquía");
        Assert.AreEqual(MonsterConfig.DefaultPushForceNewtons, config.pushForceNewtons, 1e-4f, "Una fuerza nula o negativa vuelve al GDD");
        Assert.AreEqual(0.9f, config.areaBandMinFraction, 1e-4f);
        Assert.AreEqual(0.9f, config.areaBandMaxFraction, 1e-4f, "Una banda invertida se endereza");
    }

    [Test]
    public void AMissingOrBrokenConfigFallsBackToTheGddValues()
    {
        MonsterConfig missing = MonsterConfigLoader.LoadConfig(tempDir);
        Assert.AreEqual(MonsterConfig.DefaultTurnMinSeconds, missing.turnMinSeconds, 1e-4f);

        File.WriteAllText(MonsterConfigLoader.GetConfigJsonPath(tempDir), "esto no es json");
        MonsterConfig broken = MonsterConfigLoader.LoadConfig(tempDir);
        Assert.AreEqual(MonsterConfig.DefaultTurnMaxSeconds, broken.turnMaxSeconds, 1e-4f);
    }

    [Test]
    public void TheCalibratedRhythmChangesTheTurnWithoutTouchingTheCode()
    {
        MonsterConfig faster = MonsterConfig.CreateDefault();
        faster.turnMinSeconds = 1f;
        faster.turnMaxSeconds = 2f;
        monster.Config = faster;
        monster.Random01 = () => 0f;
        monster.Initialize();

        Assert.AreEqual(1f, monster.SecondsToNextTurn, 1e-4f);
    }

    // ------------------------------------- S5-04: turno forzado y teletransporte

    [Test]
    public void ForcedTurnHappensOnlyOnce()
    {
        AddTarget(Arena + Vector3.forward * 40f, 24, 120f);
        monster.Random01 = () => 0.1f; // 0.1 < 30 %: vagaría
        monster.Initialize();

        monster.ForceDeterminedTurnNow();
        Assert.AreEqual(MonsterTurnKind.Determined, monster.CurrentPlan.Kind);

        monster.Tick(monster.Config.maxDisplacementSeconds + 1f);
        monster.Tick(monster.Config.turnMaxSeconds + 1f);

        Assert.AreEqual(MonsterTurnKind.Wander, monster.CurrentPlan.Kind);
    }

    [Test]
    public void TeleportOutsideLeavesTheArea()
    {
        AttractionBody area = AddTarget(Arena, 24, 20f);
        monsterGO.transform.position = area.transform.position;
        monster.Body.position = area.transform.position;
        Physics.SyncTransforms();

        monster.TeleportOutside(area);

        Assert.IsFalse(area.IsInsideArea(monster.CurrentPosition));
    }
}
