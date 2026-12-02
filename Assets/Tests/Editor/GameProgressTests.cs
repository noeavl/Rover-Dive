// Assets/Tests/Editor/GameProgressTests.cs
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

/// <summary>
/// S5-13 — El juego recuerda el avance por niveles: completar la misión 1 guarda y habilita la 2, el avance
/// sobrevive a recargar, se recuerda el último nivel jugado, "nueva partida" reinicia, hay un solo archivo y
/// nunca se guarda estado de mitad de nivel.
/// </summary>
public class GameProgressTests
{
    private string dir;
    private string path;
    private GameObject flowGO;
    private LevelDefinition level;
    private GameObject vehicle;

    [SetUp]
    public void SetUp()
    {
        dir = Path.Combine(Path.GetTempPath(), "rd_progress_" + System.Guid.NewGuid().ToString("N"));
        path = Path.Combine(dir, GameProgress.FileName);
    }

    [TearDown]
    public void TearDown()
    {
        if (level != null) Object.DestroyImmediate(level.gameObject);
        if (vehicle != null) Object.DestroyImmediate(vehicle);
        if (flowGO != null) Object.DestroyImmediate(flowGO);
        LevelSession.Reset();
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
    }

    [Test]
    public void FreshGame_OnlyMission1Available_NothingCompleted()
    {
        var p = GameProgress.Load(path);
        Assert.AreEqual(1, p.AvailableMission);
        Assert.AreEqual(0, p.CompletedMissions.Count);
        CollectionAssert.AreEqual(new[] { 1 }, p.UnlockedMissions);
        Assert.AreEqual(1, p.ContinueMission);
        Assert.IsFalse(p.IsUnlocked(2));
        Assert.IsFalse(File.Exists(path), "Cargar sin avance no crea archivo");
    }

    [Test]
    public void CompletingMission1_SavesAndUnlocksMission2()
    {
        var p = GameProgress.Load(path);
        p.RecordLevelCompleted(1);

        Assert.IsTrue(File.Exists(path));
        Assert.IsTrue(p.IsCompleted(1));
        Assert.AreEqual(2, p.AvailableMission);
        CollectionAssert.AreEqual(new[] { 1, 2 }, p.UnlockedMissions);
    }

    [Test]
    public void Reload_KeepsProgress_LikeClosingTheGame()
    {
        var p = GameProgress.Load(path);
        p.RecordLevelCompleted(1);
        p.RecordLevelStarted(2);

        var reloaded = GameProgress.Load(path);
        Assert.IsTrue(reloaded.IsCompleted(1));
        Assert.AreEqual(2, reloaded.AvailableMission);
        Assert.AreEqual(2, reloaded.LastPlayedMission);
        Assert.AreEqual(2, reloaded.ContinueMission);
    }

    [Test]
    public void LastPlayedLevel_IsRememberedOnEntering_AndContinueUsesIt()
    {
        var p = GameProgress.Load(path);
        p.RecordLevelCompleted(1);
        p.RecordLevelStarted(2);
        p.RecordLevelStarted(1); // vuelve a jugar la misión 1 desde "Cargar"

        var reloaded = GameProgress.Load(path);
        Assert.AreEqual(1, reloaded.ContinueMission);
        Assert.AreEqual(2, reloaded.AvailableMission, "Rejugar la 1 no quita la 2");
    }

    [Test]
    public void NewGame_ErasesProgress_LeavesOnlyMission1()
    {
        var p = GameProgress.Load(path);
        p.RecordLevelCompleted(1);
        p.RecordLevelStarted(2);

        p.NewGame();

        var reloaded = GameProgress.Load(path);
        Assert.AreEqual(0, reloaded.CompletedMissions.Count);
        Assert.AreEqual(1, reloaded.AvailableMission);
        Assert.AreEqual(1, reloaded.ContinueMission);
        CollectionAssert.AreEqual(new[] { 1 }, reloaded.UnlockedMissions);
    }

    [Test]
    public void Saving_UsesASingleFile()
    {
        var p = GameProgress.Load(path);
        p.RecordLevelStarted(1);
        p.RecordLevelCompleted(1);
        p.RecordLevelStarted(2);
        p.RecordLevelCompleted(2);
        p.NewGame();

        string[] files = Directory.GetFiles(dir);
        Assert.AreEqual(1, files.Length, string.Join(", ", files));
        Assert.AreEqual(path, files[0]);
    }

    [Test]
    public void SavedFile_OnlyHoldsLevelProgress_NoMidLevelState()
    {
        var p = GameProgress.Load(path);
        p.RecordLevelCompleted(1);

        string[] keys = ((System.Collections.Generic.Dictionary<string, object>)MiniJsonKeys(File.ReadAllText(path)))
            .Keys.OrderBy(k => k).ToArray();
        CollectionAssert.AreEqual(new[] { "availableMission", "completedMissions", "lastPlayedMission" }, keys);
    }

    [Test]
    public void CorruptFile_FallsBackToFreshGame()
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(path, "{ esto no es json");
        LogAssert.ignoreFailingMessages = true;
        var p = GameProgress.Load(path);
        LogAssert.ignoreFailingMessages = false;
        Assert.AreEqual(1, p.AvailableMission);
    }

    [Test]
    public void TamperedFile_IsClampedToValidMissions()
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(path, "{\"completedMissions\":[1,9],\"availableMission\":7,\"lastPlayedMission\":5}");
        var p = GameProgress.Load(path);
        CollectionAssert.AreEqual(new[] { 1 }, p.CompletedMissions);
        Assert.AreEqual(2, p.AvailableMission);
        Assert.AreEqual(2, p.ContinueMission);
    }

    // ---------------------------------------------------------------- Integración con GameFlow

    private GameFlow StartMission(int mission, GameProgress progress)
    {
        flowGO = new GameObject("GameFlow_Test");
        GameFlow flow = flowGO.AddComponent<GameFlow>();
        flow.LoadMission = m => { };
        flow.QuitGame = () => { };
        flow.Progress = progress;

        string prefab = mission == 1 ? Mision1TutorialBuilder.PrefabPath : Mision2PlanoBuilder.PrefabPath;
        level = Object.Instantiate(AssetDatabase.LoadAssetAtPath<LevelDefinition>(prefab));
        vehicle = LevelTestDriver.CreateVehicle();
        level.PlaceAtStart(vehicle.transform);
        flow.Bind(level, null);
        return flow;
    }

    [Test]
    public void GameFlow_EnteringALevel_RemembersIt_WithoutCompletingIt()
    {
        GameFlow flow = StartMission(2, GameProgress.Load(path));
        Assert.AreEqual(GameFlowPhase.Playing, flow.Phase);

        var reloaded = GameProgress.Load(path);
        Assert.AreEqual(2, reloaded.LastPlayedMission);
        Assert.AreEqual(0, reloaded.CompletedMissions.Count);
    }

    [Test]
    public void GameFlow_CompletingMission1_WritesProgressAndUnlocksMission2()
    {
        GameFlow flow = StartMission(1, GameProgress.Load(path));
        Assert.IsFalse(File.Exists(path) && GameProgress.Load(path).IsCompleted(1));

        Assert.IsTrue(flow.NotifyGoalReached());

        var reloaded = GameProgress.Load(path);
        Assert.IsTrue(reloaded.IsCompleted(1));
        Assert.AreEqual(2, reloaded.AvailableMission);
    }

    [Test]
    public void GameFlow_PlayingAndTicking_DoesNotRewriteTheFile()
    {
        GameFlow flow = StartMission(2, GameProgress.Load(path)); // entrar a la 2 escribe el archivo
        string before = File.ReadAllText(path);
        System.DateTime stamp = File.GetLastWriteTimeUtc(path);

        for (int i = 0; i < 100; i++) flow.Tick(0.05f);
        vehicle.transform.position += new Vector3(5f, 0f, 5f);
        for (int i = 0; i < 20; i++) flow.Tick(0.05f);

        Assert.AreEqual(before, File.ReadAllText(path));
        Assert.AreEqual(stamp, File.GetLastWriteTimeUtc(path));
    }

    [Test]
    public void GameFlow_CrashRestart_DoesNotCompleteTheLevel()
    {
        GameFlow flow = StartMission(1, GameProgress.Load(path));
        Assert.IsTrue(flow.NotifyVehicleDestroyed(VehicleDestructionCause.Asfixia));
        Assert.AreEqual(0, GameProgress.Load(path).CompletedMissions.Count);
    }

    // Lee las claves del nivel superior del JSON sin depender de un parser externo.
    private static object MiniJsonKeys(string json)
    {
        var keys = new System.Collections.Generic.Dictionary<string, object>();
        foreach (System.Text.RegularExpressions.Match m in
                 System.Text.RegularExpressions.Regex.Matches(json, "\"(\\w+)\"\\s*:"))
        {
            keys[m.Groups[1].Value] = null;
        }

        return keys;
    }
}
