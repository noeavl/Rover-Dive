// Assets/Tests/Editor/GameFlowTests.cs
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// S4-08 — Flujo de niveles: meta = nivel completado con señal interna y fundido, misión 1 → misión 2 →
/// final en negro, derrota = percepción del accidente y pantalla de Game Over, y partida completa medida.
/// <para>
/// <b>S5-04 cambió la cola de la derrota.</b> Antes el nivel se recargaba solo tras el fundido; ahora la
/// percepción del accidente desemboca en <see cref="GameFlowPhase.Defeated"/> con la causa, y es el
/// jugador quien elige Reintentar o Menu desde la pantalla de Game Over. Tras S6-09 quedan dos causas
/// —aplastamiento por el monstruo (S5-04) y asfixia (S6-07)— y recorren el mismo camino.
/// </para>
/// </summary>
public class GameFlowTests
{
    private GameObject flowGO;
    private GameFlow flow;
    private readonly List<int> loads = new List<int>();
    private int quits;
    private LevelDefinition level;
    private GameObject vehicle;
    private VehicleMovementController movement;
    private VehicleTerrainGuard guard;
    private VehicleMovementSettings settings;
    private readonly List<VehicleDestructionCause> gameOvers = new List<VehicleDestructionCause>();

    [SetUp]
    public void SetUp()
    {
        TerrainRulesLoader.SetCurrent(TerrainRules.CreateDefault());
        flowGO = new GameObject("GameFlow_Test");
        flow = flowGO.AddComponent<GameFlow>();
        loads.Clear();
        quits = 0;
        flow.LoadMission = m => loads.Add(m);
        flow.QuitGame = () => quits++;
        gameOvers.Clear();
        flow.ShowGameOver = cause => gameOvers.Add(cause);
        flow.Progress = new GameProgress(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "rd_gameflow_progress_unused.json"));
    }

    [TearDown]
    public void TearDown()
    {
        TerrainRulesLoader.SetCurrent(null);
        LevelSession.Reset();
        LevelSession.MissionToInstall = GameFlow.FirstMission;
        if (level != null) Object.DestroyImmediate(level.gameObject);
        if (vehicle != null) Object.DestroyImmediate(vehicle);
        if (settings != null) Object.DestroyImmediate(settings);
        if (flowGO != null) Object.DestroyImmediate(flowGO);
    }

    private void StartMission(int mission)
    {
        string path = mission == 1 ? Mision1TutorialBuilder.PrefabPath : Mision2PlanoBuilder.PrefabPath;
        level = Object.Instantiate(AssetDatabase.LoadAssetAtPath<LevelDefinition>(path));
        vehicle = LevelTestDriver.CreateVehicle();
        vehicle.AddComponent<Rigidbody>();
        movement = vehicle.AddComponent<VehicleMovementController>();
        settings = ScriptableObject.CreateInstance<VehicleMovementSettings>();
        movement.Settings = settings;
        guard = vehicle.AddComponent<VehicleTerrainGuard>();
        level.PlaceAtStart(vehicle.transform);
        flow.Bind(level, guard);
    }

    private void Advance(float seconds)
    {
        const float step = 0.05f;
        for (float t = 0f; t < seconds - 1e-4f; t += step)
        {
            flow.Tick(step);
        }
    }

    // ---------------------------------------------------------------- Regla 1 — Orden fijo

    [Test]
    public void Rule1_FixedOrder_Mission1ThenMission2ThenTheEnd()
    {
        Assert.AreEqual(2, GameFlow.NextMission(1));
        Assert.AreEqual(GameFlow.NoMission, GameFlow.NextMission(2), "Después de la misión 2 viene el final");
        Assert.AreEqual(GameFlow.NoMission, GameFlow.NextMission(0));
        Assert.AreEqual(GameFlow.FirstMission, LevelSession.MissionToInstall, "El juego empieza en el tutorial");
    }

    // ---------------------------------------------------------------- Escenario 1 — Meta = nivel completado

    [Test]
    public void Scenario1_CrossingTheGoal_CompletesTheLevelAtOnce_WithAnInternalSignal()
    {
        StartMission(1);
        int completed = 0;
        flow.LevelCompleted += m => completed = m;
        Assert.AreEqual(GameFlowPhase.Playing, flow.Phase);

        level.NotifyGoalReached(level.Goals[0]);

        Assert.AreEqual(GameFlowPhase.Celebrating, flow.Phase, "Completado de inmediato");
        Assert.AreEqual(1, completed);
        Assert.IsFalse(movement.enabled, "El motor se apaga: fin del control");
        Assert.AreEqual(Marcha.N, movement.CurrentMarcha);
        Assert.AreEqual(0f, flow.Fader.Alpha, "La señal empieza dentro de la cabina, sin cortar a negro");
        Assert.IsFalse(flow.NotifyGoalReached(), "Una sola vez");
    }

    [Test]
    public void Scenario1_AnyGoalCountsTheSame()
    {
        StartMission(2);
        Assert.AreEqual(1, level.Goals.Length, "La planicie nueva declara una sola meta (A10)");

        // Cualquier volumen de meta cuenta, no solo el primero de la lista. El mapa nuevo trae una
        // sola meta declarada, así que se registra otro volumen para comprobar la regla.
        var other = new GameObject("Meta_Registrada").AddComponent<LevelGoal>();
        other.transform.SetParent(level.transform, false);

        level.NotifyGoalReached(other);

        Assert.AreEqual(GameFlowPhase.Celebrating, flow.Phase);
    }

    // ---------------------------------------------------------------- Escenario 2 — Tutorial → nivel 2

    [Test]
    public void Scenario2_CompletingMission1_FadesToBlack_AndWaitsForThePlayer()
    {
        StartMission(1);
        var completedScreens = new List<int>();
        flow.ShowLevelComplete = m => completedScreens.Add(m);
        level.NotifyGoalReached(level.Goals[0]);

        Advance(flow.VictorySignalSeconds - 0.1f);
        Assert.AreEqual(GameFlowPhase.Celebrating, flow.Phase, "La señal dura lo suyo");
        Advance(0.2f);
        Assert.AreEqual(GameFlowPhase.FadingOut, flow.Phase);
        Assert.AreEqual(2, flow.TargetMission);

        Advance(flow.FadeOutSeconds + 0.1f);
        Assert.AreEqual(1f, flow.Fader.Alpha, 1e-4f, "Negro total");
        Assert.AreEqual(GameFlowPhase.LevelCleared, flow.Phase, "El cierre espera al jugador");
        CollectionAssert.AreEqual(new[] { 1 }, completedScreens, "Los dos botones, una sola vez");
        CollectionAssert.IsEmpty(loads, "Nada se carga hasta que el jugador elija");
    }

    [Test]
    public void Scenario2_NextLevel_LoadsMission2_OnlyWhenThePlayerAsks()
    {
        StartMission(1);
        level.NotifyGoalReached(level.Goals[0]);
        Advance(flow.VictorySignalSeconds + flow.FadeOutSeconds + 0.2f);

        Assert.IsTrue(flow.ContinueToNextMission());
        CollectionAssert.AreEqual(new[] { 2 }, loads);
        Assert.AreEqual(GameFlowPhase.Loading, flow.Phase);
        Assert.IsFalse(flow.ContinueToNextMission(), "ya se eligió: no carga dos veces");
    }

    [Test]
    public void Scenario2_TheNewLevel_StartsFromItsStart_AndComesBackFromBlack()
    {
        StartMission(1);
        level.NotifyGoalReached(level.Goals[0]);
        Advance(flow.VictorySignalSeconds + flow.FadeOutSeconds + 0.2f);
        flow.ContinueToNextMission();

        // La escena recargada instala la misión 2 y su vehículo nuevo.
        Object.DestroyImmediate(level.gameObject);
        Object.DestroyImmediate(vehicle);
        StartMission(2);

        Assert.AreEqual(GameFlowPhase.FadingIn, flow.Phase);
        Assert.AreEqual(2, flow.CurrentMission);
        Assert.AreEqual(level.StartPoint.position, vehicle.transform.position, "Desde su punto de inicio");
        Advance(flow.FadeInSeconds + 0.1f);
        Assert.AreEqual(GameFlowPhase.Playing, flow.Phase);
        Assert.AreEqual(0f, flow.Fader.Alpha, 1e-4f);
    }

    // ---------------------------------------------------------------- Escenario 3 — Final

    [Test]
    public void Scenario3_CompletingMission2_EndsTheGame_WithCredits()
    {
        StartMission(2);
        bool finished = false;
        int credits = 0;
        var completedScreens = new List<int>();
        flow.ShowLevelComplete = m => completedScreens.Add(m);
        flow.ShowCredits = () => credits++;
        flow.GameFinished += () => finished = true;

        level.NotifyGoalReached(level.Goals[0]);
        Advance(flow.VictorySignalSeconds + flow.FadeOutSeconds + 0.2f);

        CollectionAssert.IsEmpty(completedScreens,
            "En el último nivel no hay «Siguiente nivel»: van los créditos");

        Assert.AreEqual(GameFlowPhase.Finished, flow.Phase);
        Assert.IsTrue(finished);
        Assert.IsEmpty(loads, "No hay misión 3 ni menú");
        Assert.AreEqual(1f, flow.Fader.Alpha, 1e-4f, "Fundido directo a negro");
        Assert.AreEqual(1, credits, "Los créditos son el final del juego (S5-14)");

        Advance(10f);
        Assert.AreEqual(0, quits, "El juego no se cierra solo: tras los créditos vuelve el menú");
        Assert.AreEqual(1, credits);
        Assert.AreEqual(1f, flow.Fader.Alpha, 1e-4f);
    }

    [Test]
    public void Scenario3_TheFaderHasNoTextNorCredits()
    {
        ScreenFader fader = flow.Fader;
        fader.Alpha = 1f;

        Assert.IsEmpty(fader.GetComponentsInChildren<UnityEngine.UI.Text>(true));
        Assert.AreEqual(1, fader.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).Length, "Solo un fondo negro");
        Assert.AreEqual(Color.black, fader.GetComponentInChildren<UnityEngine.UI.Image>(true).color);
    }

    // ---------------------------------------------------------------- Escenario 4 — Derrota = fin del intento

    [Test]
    public void Scenario4_DestructionEndsTheAttempt_AfterTheCrashIsPerceived()
    {
        StartMission(2);
        int restarting = 0;
        flow.LevelRestarting += m => restarting = m;

        guard.Destroy(VehicleDestructionCause.Aplastamiento);

        Assert.AreEqual(GameFlowPhase.CrashPerceiving, flow.Phase);
        Assert.AreEqual(2, restarting);
        Advance(flow.CrashPerceptionSeconds - 0.1f);
        Assert.IsEmpty(gameOvers, "Primero el susto: sacudida y estruendo");

        Advance(0.2f);
        Assert.AreEqual(GameFlowPhase.Defeated, flow.Phase, "La derrota espera al jugador, no reinicia sola");
        CollectionAssert.AreEqual(new[] { VehicleDestructionCause.Aplastamiento }, gameOvers);
        CollectionAssert.IsEmpty(loads, "Nada se recarga hasta que el jugador elija");
    }

    [Test]
    public void Scenario4_RetryingFromGameOverGoesBackToTheSameLevel()
    {
        StartMission(2);
        guard.Destroy(VehicleDestructionCause.Aplastamiento);
        Advance(flow.CrashPerceptionSeconds + 0.1f);

        flow.RetryCurrentMission();

        CollectionAssert.AreEqual(
            new[] { 2 }, loads, "Vuelve al inicio del MISMO nivel, no al tutorial ni a un menú");
    }

    // ----------------------------------------- S5-04, Escenario 5 — La derrota lleva su causa

    [Test]
    public void BeingCrushedByTheMonsterShowsGameOverWithTheCrushCause()
    {
        StartMission(2);

        guard.Destroy(VehicleDestructionCause.Aplastamiento);
        Assert.AreEqual(GameFlowPhase.CrashPerceiving, flow.Phase);
        Assert.AreEqual(VehicleDestructionCause.Aplastamiento, flow.DefeatCause);

        Advance(flow.CrashPerceptionSeconds + 0.1f);

        Assert.AreEqual(GameFlowPhase.Defeated, flow.Phase);
        CollectionAssert.AreEqual(
            new[] { VehicleDestructionCause.Aplastamiento }, gameOvers,
            "La pantalla de Game Over debe recibir la causa «Aplastamiento»");
    }

    [Test]
    public void DyingOfOxygenShowsGameOverWithTheAsphyxiaCause()
    {
        StartMission(2);

        VehicleOxygenController oxygen = vehicle.AddComponent<VehicleOxygenController>();
        VehicleStorageConfig config = VehicleStorageConfig.CreateDefault();
        config.oxygenCapacity = 1f;
        config.oxygenIncrementMinSeconds = 100000f;
        config.oxygenIncrementMaxSeconds = 100000f;
        oxygen.Config = config;
        oxygen.RandomRange = (min, max) => 100000f;
        oxygen.Initialize();
        flow.Bind(level, guard, oxygen);   // el flujo también escucha la asfixia

        oxygen.Tick(10f);                  // 1 u de capacidad y 0,5 u/s: se agota de inmediato

        Assert.AreEqual(GameFlowPhase.CrashPerceiving, flow.Phase,
            "morir de oxígeno también es derrota: el jugador tiene que ver el fin de partida");
        Assert.AreEqual(VehicleDestructionCause.Asfixia, flow.DefeatCause);

        Advance(flow.CrashPerceptionSeconds + 0.1f);

        Assert.AreEqual(GameFlowPhase.Defeated, flow.Phase);
        CollectionAssert.AreEqual(new[] { VehicleDestructionCause.Asfixia }, gameOvers,
            "La pantalla de Game Over debe recibir la causa «Asfixia»");
    }

    [Test]
    public void TheGameOverMenuLabelsBothCauses()
    {
        Assert.AreEqual("Asfixia", GameOverMenu.CauseLabel(VehicleDestructionCause.Asfixia));
        Assert.AreEqual("Aplastamiento", GameOverMenu.CauseLabel(VehicleDestructionCause.Aplastamiento));
    }

    [Test]
    public void TheGameOverScreenAppearsExactlyOnce()
    {
        StartMission(2);
        guard.Destroy(VehicleDestructionCause.Aplastamiento);
        Advance(flow.CrashPerceptionSeconds + 5f);

        Assert.AreEqual(1, gameOvers.Count, "La derrota se anuncia una sola vez, no en cada tick");
    }

    [Test]
    public void Scenario4_NoVictoryWhileCrashing_NoCrashWhileCelebrating()
    {
        StartMission(1);
        guard.Destroy(VehicleDestructionCause.Aplastamiento);
        Assert.IsFalse(flow.NotifyGoalReached());

        Object.DestroyImmediate(level.gameObject);
        Object.DestroyImmediate(vehicle);
        Object.DestroyImmediate(settings);
        StartMission(1);
        Advance(flow.FadeInSeconds + 0.1f);
        level.NotifyGoalReached(level.Goals[0]);
        Assert.IsFalse(flow.NotifyVehicleDestroyed(VehicleDestructionCause.Aplastamiento));
        Assert.AreEqual(GameFlowPhase.Celebrating, flow.Phase);
    }

    // ---------------------------------------------------------------- Escenario 5 — Estado limpio

    [Test]
    public void Scenario5_EachSceneLoad_InstallsTheMissionAgain_WithAFreshVehicleAtTheStart()
    {
        string previousScene = SceneManager.GetActiveScene().path;
        try
        {
            foreach (int mission in new[] { 1, 2, 2 })
            {
                // Cada reinicio o paso de misión es una escena nueva: todo lo de la escena empieza de cero.
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var freshVehicle = LevelTestDriver.CreateVehicle();
                freshVehicle.AddComponent<Rigidbody>();
                freshVehicle.AddComponent<VehicleMovementController>();
                LevelSession.MissionToInstall = mission;

                LevelDefinition installed = LevelSession.EnsureInstalled();

                Assert.IsNotNull(installed, $"Misión {mission} instalada en la nueva carga");
                Assert.AreEqual(mission, installed.MissionNumber);
                Assert.AreSame(installed, LevelSession.EnsureInstalled(), "Una sola vez por carga");
                Assert.AreEqual(installed.StartPoint.position, freshVehicle.transform.position, "Vehículo en el inicio");
                Assert.AreEqual(installed.StartPoint.rotation, freshVehicle.transform.rotation);
                Assert.IsFalse(installed.IsCompleted, "La meta empieza sin cruzar");
            }
        }
        finally
        {
            if (!string.IsNullOrEmpty(previousScene))
            {
                EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
            }
            else
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }

    // ---------------------------------------------------------------- Escenario 6 — Partida completa

    [Test]
    public void Scenario6_FullRun_Mission1PlusMission2_IsMeasured()
    {
        float total = 0f;
        foreach (int mission in new[] { 1, 2 })
        {
            LevelLayout layout = mission == 1 ? Mision1TutorialLayout.Create() : Mision2PlanoLayout.Create();
            string path = mission == 1 ? Mision1TutorialBuilder.PrefabPath : Mision2PlanoBuilder.PrefabPath;
            var prefab = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);

            float best = float.MaxValue;
            foreach (Vector2Int exit in layout.Exits())
            {
                LevelTestDriver.DriveResult result = LevelTestDriver.DriveRoute(layout, prefab, exit);
                Assert.IsTrue(result.ReachedGoal, $"Misión {mission}: llega a {exit}");
                best = Mathf.Min(best, LevelTestDriver.EstimatedSessionSeconds(result));
            }

            float transition = flow.VictorySignalSeconds + flow.FadeOutSeconds + flow.FadeInSeconds;
            TestContext.WriteLine($"Misión {mission}: {best / 60f:F1} min por la ruta más rápida + {transition:F1} s de transición");
            total += best + transition;
        }

        TestContext.WriteLine($"Partida completa sin accidentes: {total / 60f:F1} min (meta del GDD: ~20 min)");
        Assert.That(total, Is.InRange(10f * 60f, 20f * 60f), "Ni final prematuro ni sesión maratonista");
    }
}
