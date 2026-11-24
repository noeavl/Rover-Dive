// Assets/Tests/Editor/LevelLayoutRampTests.cs
using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Tests for the ramp model in LevelLayout (S5-11 Task 2).
/// </summary>
public class LevelLayoutRampTests
{
    private static LevelLayout LayoutWithRamp()
    {
        // (0,1) is the low cell (level 1); (0,2) is the high cell (level 0).
        return new LevelLayout(
            "RampTest", 10f,
            new[] { "00", "10", "00" },
            Array.Empty<LevelRock>(),
            Array.Empty<LevelLesson>(),
            new[] { new LevelRamp(0, 1, RampDirection.North, 1) });
    }

    [Test]
    public void Ramp_HighEdge_IsOpenInBothDirections()
    {
        LevelLayout layout = LayoutWithRamp();

        Assert.AreEqual(LevelEdge.Open, layout.EdgeBetween(new Vector2Int(0, 1), new Vector2Int(0, 2)));
        Assert.AreEqual(LevelEdge.Open, layout.EdgeBetween(new Vector2Int(0, 2), new Vector2Int(0, 1)));
    }

    [Test]
    public void Ramp_CellCenter_IsMidHeight()
    {
        LevelLayout layout = LayoutWithRamp();
        Vector2Int cell = new Vector2Int(0, 1);

        Assert.AreEqual(-0.5f, layout.RampLowHeight(cell), 1e-4f);
        Assert.AreEqual(0f, layout.RampHighHeight(cell), 1e-4f);
        Assert.AreEqual(-0.25f, layout.CellCenter(cell).y, 1e-4f);
    }

    [Test]
    public void Route_CrossesTheRampWithoutStepUp()
    {
        LevelLayout layout = LayoutWithRamp();

        List<Vector2Int> route = layout.FindRoute(layout.Start, new Vector2Int(0, 2));

        Assert.IsNotNull(route);
        CollectionAssert.Contains(route, new Vector2Int(0, 1));
    }

    [Test]
    public void RampAt_ReturnsRampAtLowCell()
    {
        LevelLayout layout = LayoutWithRamp();

        LevelRamp? ramp = layout.RampAt(new Vector2Int(0, 1));

        Assert.IsTrue(ramp.HasValue);
        Assert.AreEqual(0, ramp.Value.col);
        Assert.AreEqual(1, ramp.Value.row);
        Assert.AreEqual(RampDirection.North, ramp.Value.direction);
        Assert.AreEqual(1, ramp.Value.riseLevels);
    }

    [Test]
    public void RampAt_ReturnsNullForNonRampCell()
    {
        LevelLayout layout = LayoutWithRamp();

        LevelRamp? ramp = layout.RampAt(new Vector2Int(0, 0));

        Assert.IsFalse(ramp.HasValue);
    }

    [Test]
    public void IsRamp_TrueForLowCell_FalseForOthers()
    {
        LevelLayout layout = LayoutWithRamp();

        Assert.IsTrue(layout.IsRamp(new Vector2Int(0, 1)));
        Assert.IsFalse(layout.IsRamp(new Vector2Int(0, 0)));
        Assert.IsFalse(layout.IsRamp(new Vector2Int(0, 2)));
    }

    [Test]
    public void RampHighCell_NorthDirection()
    {
        LevelLayout layout = LayoutWithRamp();

        Vector2Int high = layout.RampHighCell(new Vector2Int(0, 1));

        Assert.AreEqual(new Vector2Int(0, 2), high);
    }

    [Test]
    public void RampHighLevel_ReturnsCorrectLevel()
    {
        LevelLayout layout = LayoutWithRamp();

        int highLevel = layout.RampHighLevel(new Vector2Int(0, 1));

        Assert.AreEqual(0, highLevel);
    }

    [Test]
    public void LevelRockKind_Wall_Exists()
    {
        // Just verify the enum value exists
        LevelRockKind wall = LevelRockKind.Wall;
        Assert.AreNotEqual(LevelRockKind.Boulder, wall);
        Assert.AreNotEqual(LevelRockKind.LaRoca, wall);
    }
}
