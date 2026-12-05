// Assets/Tests/Editor/RightSensorMapBuilderTests.cs
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>Minimapa del Sensor Derecho: rejilla completa, rocas y meta dentro del display.</summary>
public class RightSensorMapBuilderTests
{
    private static LevelLayout CreateLayout()
    {
        return new LevelLayout(
            "test",
            10f,
            new[] { "SSS", "S.S", "SSS" },
            new[] { new LevelRock(1, 2, Vector2.zero, new Vector3(4f, 2f, 4f)) },
            new LevelLesson[0],
            null,
            new Vector2Int(0, 2));
    }

    [Test]
    public void Scale_FitsTheWholeLayoutInsideTheDisplay()
    {
        LevelLayout layout = CreateLayout();
        float scale = RightSensorMapBuilder.ScaleFor(layout);

        Assert.LessOrEqual(layout.Width * layout.CellSize * scale,
            RightSensorMapBuilder.UsableWidth + 1e-4f);
        Assert.LessOrEqual(layout.Height * layout.CellSize * scale,
            RightSensorMapBuilder.UsableHeight + 1e-4f);
    }

    [Test]
    public void Build_DrawsFloorRocksAndTheGoal()
    {
        LevelLayout layout = CreateLayout();
        var cells = RightSensorMapBuilder.Build(layout);

        Assert.Greater(cells.Count, 0);
        Assert.AreEqual(1, cells.Count(cell => cell.kind == RightMapCellKind.Background));
        Assert.AreEqual(1, cells.Count(cell => cell.kind == RightMapCellKind.Rock));
        Assert.AreEqual(2, cells.Count(cell => cell.kind == RightMapCellKind.RockEdge),
            "El peñasco solo tiñe amarillo por donde se puede pisar");
        Assert.AreEqual(3, cells.Count(cell => cell.kind == RightMapCellKind.GoalEdge));
        Assert.Greater(cells.Count(cell => cell.kind == RightMapCellKind.Floor), 0);
    }

    [Test]
    public void Build_ObstacleEdgesOnlyWhereTheFloorIsWalkable()
    {
        LevelLayout layout = CreateLayout();
        var cells = RightSensorMapBuilder.Build(layout);

        Assert.AreEqual(2, cells.Count(cell => cell.kind == RightMapCellKind.RockEdge),
            "Norte es borde del mapa y sur es barranco: solo quedan oeste y este");
        Assert.AreEqual(0, cells.Count(cell => cell.kind == RightMapCellKind.RockEdge && cell.angle != 0f),
            "Los bordes del obstáculo son rectos");
    }

    [Test]
    public void EveryCell_StaysInsideTheUsableArea()
    {
        LevelLayout layout = CreateLayout();
        var cells = RightSensorMapBuilder.Build(layout);
        Assert.Greater(cells.Count, 0, "El mapa debe tener celdas que comprobar");
        float halfWidth = RightSensorMapBuilder.UsableWidth * 0.5f + 1e-4f;
        float halfHeight = RightSensorMapBuilder.UsableHeight * 0.5f + 1e-4f;

        foreach (RightMapCell cell in cells)
        {
            Assert.GreaterOrEqual(cell.rect.xMin, -halfWidth);
            Assert.LessOrEqual(cell.rect.xMax, halfWidth);
            Assert.GreaterOrEqual(cell.rect.yMin, -halfHeight);
            Assert.LessOrEqual(cell.rect.yMax, halfHeight);
        }
    }
}