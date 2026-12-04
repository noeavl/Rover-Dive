// Assets/Tests/Editor/TerrainEdgeScanCoverageTests.cs
using NUnit.Framework;
using UnityEngine;

public class TerrainEdgeScanCoverageTests
{
    private static TerrainEdgeScan Scan(params float[] angles)
    {
        var coverage = new float[angles.Length];
        var edges = new float[angles.Length];
        for (int i = 0; i < angles.Length; i++) { coverage[i] = 50f; edges[i] = float.NaN; }
        return new TerrainEdgeScan(angles, coverage, edges, 2.2f, null, 5f);
    }

    [Test]
    public void InsideASample_IsCovered()
    {
        TerrainEdgeScan scan = Scan(0f, 5f, 10f);
        Assert.IsTrue(scan.IsInCoverage(new Vector2(0f, 10f), 2.2f));
    }

    [Test]
    public void BetweenContiguousSamples_IsCovered()
    {
        TerrainEdgeScan scan = Scan(0f, 5f, 10f);
        Assert.IsTrue(scan.IsInCoverage(new Vector2(0f, 10f), 2.2f));
        Assert.IsTrue(scan.IsInCoverage(new Vector2(0.5f, 10f), 2.2f), "entre 0° y 5° hay cobertura continua");
    }

    [Test]
    public void OutsideTheAngularEdge_IsNotCovered()
    {
        TerrainEdgeScan scan = Scan(0f, 5f, 10f);
        Assert.IsFalse(scan.IsInCoverage(new Vector2(-10f, 0f), 2.2f), "a 270° no lo cubre este barrido");
    }

    [Test]
    public void BeyondTheEffectiveRange_IsNotCovered()
    {
        var scan = new TerrainEdgeScan(
            new[] { 0f, 5f },
            new[] { 20f, 20f },
            new[] { float.NaN, float.NaN },
            2.2f, null, 5f);
        Assert.IsFalse(scan.IsInCoverage(new Vector2(0f, 25f), 2.2f));
    }

    [Test]
    public void GapBetweenWindows_IsNotCovered()
    {
        // Dos ventanas: 30°–110° y 250°–330°; el hueco 110°–250° queda fuera.
        TerrainEdgeScan scan = Scan(30f, 60f, 90f, 110f, 250f, 280f, 310f, 330f);
        Assert.IsFalse(scan.IsInCoverage(new Vector2(0f, -20f), 2.2f), "180° está en el hueco");
    }

    [Test]
    public void InsideTheInnerRadius_IsNotCovered()
    {
        TerrainEdgeScan scan = Scan(0f, 5f, 10f);
        Assert.IsFalse(scan.IsInCoverage(new Vector2(0f, 1f), 2.2f));
    }
}