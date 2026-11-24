// Assets/Tests/Editor/LevelLayoutConfigTests.cs
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Tests for the level layout JSON config and loader (S5-11 Task 1).
/// </summary>
public class LevelLayoutConfigTests
{
    [Test]
    public void ShippedConfig_MatchesTheTutorialLayout()
    {
        LevelLayoutConfig config = LevelLayoutLoader.LoadConfig();
        LevelLayout layout = Mision1TutorialLayout.Create();

        Assert.AreEqual("Mision1_Tutorial", config.id);
        Assert.AreEqual(1, config.missionNumber);
        Assert.AreEqual(12f, config.cellSize, 1e-4f);
        Assert.AreEqual(new Vector3(1000f, 0f, 0f), config.worldOrigin);
        CollectionAssert.AreEqual(config.rows, layout.Rows.ToArray());
        Assert.AreEqual(config.rocks.Length, layout.Rocks.Count);
        Assert.AreEqual(config.ramps.Length, layout.Ramps.Count);
        Assert.AreEqual(config.lessons.Length, layout.Lessons.Count);
    }

    [Test]
    public void Loader_ReadsAnEditedConfigWithoutRecompiling()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "RoverDive_S5-11_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            File.WriteAllText(Path.Combine(tempDir, "Mision1_Tutorial.json"),
                "{ \"id\": \"Mision1_Tutorial\", \"missionNumber\": 1, \"displayName\": \"Test\", " +
                "\"cellSize\": 24.0, \"worldOrigin\": { \"x\": 1000.0, \"y\": 0.0, \"z\": 0.0 }, " +
                "\"rows\": [\"S0\", \"00\"], \"rocks\": [], \"ramps\": [], \"lessons\": [] }");

            LevelLayout changed = LevelLayoutLoader.LoadTutorial(tempDir);

            Assert.AreEqual(24f, changed.CellSize, 1e-4f);
            Assert.AreEqual(2, changed.Width);
            Assert.AreEqual(new Vector2Int(0, 0), changed.Start);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }
}
