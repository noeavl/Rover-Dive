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

    [Test]
    public void Loader_RejectsAGoal_ThatDeclaresOnlyOneCoordinate()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "RoverDive_goal_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string path = Path.Combine(tempDir, "Mision1_Tutorial.json");

            File.WriteAllText(path,
                "{ \"id\": \"SoloColumna\", \"missionNumber\": 1, \"displayName\": \"Test\", " +
                "\"cellSize\": 24.0, \"worldOrigin\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }, " +
                "\"goalCol\": 1, \"rows\": [\"S00\", \"000\"], \"rocks\": [], \"ramps\": [], \"lessons\": [] }");
            Assert.Throws<InvalidOperationException>(() => LevelLayoutLoader.LoadTutorial(tempDir),
                "Media meta (solo goalCol) debe fallar, no caer en silencio a la fila del norte");

            File.WriteAllText(path,
                "{ \"id\": \"SoloFila\", \"missionNumber\": 1, \"displayName\": \"Test\", " +
                "\"cellSize\": 24.0, \"worldOrigin\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }, " +
                "\"goalRow\": 1, \"rows\": [\"S00\", \"000\"], \"rocks\": [], \"ramps\": [], \"lessons\": [] }");
            Assert.Throws<InvalidOperationException>(() => LevelLayoutLoader.LoadTutorial(tempDir),
                "Media meta (solo goalRow) debe fallar, no caer en silencio a la fila del norte");
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Test]
    public void Loader_WithoutADeclaredGoal_FallsBackToTheNorthEdge()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "RoverDive_nogoal_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            File.WriteAllText(Path.Combine(tempDir, "Mision1_Tutorial.json"),
                "{ \"id\": \"SinMeta\", \"missionNumber\": 1, \"displayName\": \"Test\", " +
                "\"cellSize\": 24.0, \"worldOrigin\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }, " +
                "\"rows\": [\"S00\", \"000\"], \"rocks\": [], \"ramps\": [], \"lessons\": [] }");

            LevelLayout layout = LevelLayoutLoader.LoadTutorial(tempDir);

            Assert.IsFalse(layout.Goal.HasValue, "Sin meta declarada no hay celda de meta fija");
            CollectionAssert.AreEquivalent(
                new[] { new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1) },
                layout.Exits().ToArray(),
                "La meta cae al borde norte: las tres celdas de suelo de la última fila");
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }
}
