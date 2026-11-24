// Assets/Tests/Editor/LevelGeometryRampTests.cs
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Tests for ramp geometry in LevelGeometryBuilder (S5-11 Task 3).
/// </summary>
public class LevelGeometryRampTests
{
    [Test]
    public void MergeFloorRects_DoesNotMergeRampCells()
    {
        LevelLayout layout = new LevelLayout(
            "RampMerge", 10f,
            new[] { "S00", "010", "000" },
            System.Array.Empty<LevelRock>(),
            System.Array.Empty<LevelLesson>(),
            new[] { new LevelRamp(1, 1, RampDirection.North, 1) });

        List<RectInt> rects = LevelGeometryBuilder.MergeFloorRects(layout);

        int rampRectCount = rects.Count(r => r.x == 1 && r.y == 1 && r.width == 1 && r.height == 1);
        Assert.AreEqual(1, rampRectCount, "La rampa es su propio rectángulo de 1×1");
    }

    [Test]
    public void Ramp_IsFirmGround_NotACliff()
    {
        LevelLayout layout = new LevelLayout(
            "RampGround", 10f,
            new[] { "S00", "010", "000" },
            System.Array.Empty<LevelRock>(),
            System.Array.Empty<LevelLesson>(),
            new[] { new LevelRamp(1, 1, RampDirection.North, 1) });
        LevelDefinition level = LevelGeometryBuilder.Build(
            layout, 1, "Ramp", new Vector3(2000f, 0f, 0f), null, null, null);
        GameObject vehicle = LevelTestDriver.CreateVehicle();
        try
        {
            level.PlaceAtStart(vehicle.transform);
            Vector2Int cell = new Vector2Int(1, 1);
            vehicle.transform.position = level.transform.TransformPoint(layout.CellCenter(cell));
            Physics.SyncTransforms();

            Assert.AreEqual(TerrainKind.Firm, TerrainGround.Classify(vehicle.transform, 0f, 0f, ~0),
                "El centro de la rampa es suelo firme, no barranco");
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
            Object.DestroyImmediate(level.gameObject);
        }
    }
}
