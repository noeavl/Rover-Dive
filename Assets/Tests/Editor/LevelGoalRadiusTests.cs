using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>HU B — La meta se alcanza a 20 m en horizontal, no al tocar la celda (GDD 17.3).</summary>
public class LevelGoalRadiusTests
{
    private GameObject goalGO;
    private GameObject levelGO;
    private LevelGoal goal;
    private LevelDefinition level;

    [SetUp]
    public void SetUp()
    {
        goalGO = new GameObject("Meta_Test");
        goalGO.transform.position = new Vector3(100f, -1.5f, 200f);
        goal = goalGO.AddComponent<LevelGoal>();
        goal.ConfigureVictoryRadius(LevelGoal.DefaultVictoryRadius);

        levelGO = new GameObject("Level_Test");
        level = levelGO.AddComponent<LevelDefinition>();
        level.Configure(1, "Test", false, null, new[] { goal });
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(levelGO);
        Object.DestroyImmediate(goalGO);
    }

    [Test]
    public void Reached_AtNineteenPointNineAndAtTwenty_ButNotAtTwentyPointOne()
    {
        Assert.IsTrue(goal.IsReachedBy(new Vector3(119.9f, -1.5f, 200f)));
        Assert.IsTrue(goal.IsReachedBy(new Vector3(120f, -1.5f, 200f)), "20,0 m exactos cuentan");
        Assert.IsFalse(goal.IsReachedBy(new Vector3(120.1f, -1.5f, 200f)));
    }

    [Test]
    public void OnlyHorizontalDistanceCounts()
    {
        Assert.IsTrue(goal.IsReachedBy(new Vector3(100f, 28.5f, 200f)),
            "30 m por encima sigue siendo llegar: el diamante flota");
        Assert.IsTrue(goal.IsReachedBy(new Vector3(110f, -21.5f, 200f)));
        Assert.IsFalse(goal.IsReachedBy(new Vector3(130f, 28.5f, 200f)),
            "alejarse en horizontal sigue siendo no llegar, aunque baje la altura");
    }

    [Test]
    public void TheLevelReportsTheGoalOnce_NotOnEveryPoll()
    {
        int events = 0;
        level.GoalReached += (l, g) => events++;

        Assert.IsTrue(level.CheckGoalReached(new Vector3(105f, 0f, 200f)));
        Assert.IsFalse(level.CheckGoalReached(new Vector3(105f, 0f, 200f)));
        Assert.AreEqual(1, events);
        Assert.IsTrue(level.IsCompleted);
    }

    [Test]
    public void TheWatcher_ReportsWhenTheVehicleEntersTheRadius()
    {
        var vehicleGO = new GameObject("Vehicle_Test");
        vehicleGO.transform.position = new Vector3(100f, -1.5f, 170f);
        int events = 0;
        level.GoalReached += (l, g) => events++;

        LevelGoalWatcher watcher = LevelGoalWatcher.Attach(level, vehicleGO.transform);
        watcher.Poll();
        Assert.AreEqual(0, events, "a 30 m todavía no");

        vehicleGO.transform.position = new Vector3(100f, -1.5f, 185f);
        watcher.Poll();
        Assert.AreEqual(1, events, "a 15 m sí");

        Object.DestroyImmediate(vehicleGO);
    }

    [Test]
    public void TheWatcher_WithoutLevelOrVehicle_DoesNothing()
    {
        LevelGoalWatcher watcher = LevelGoalWatcher.Attach(null, null);
        Assert.DoesNotThrow(watcher.Poll);
        Object.DestroyImmediate(watcher.gameObject);
    }
}