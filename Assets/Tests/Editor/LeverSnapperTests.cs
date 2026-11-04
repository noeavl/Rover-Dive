using NUnit.Framework;
using UnityEngine;

public class LeverSnapperTests
{
    private static readonly float[] FiveNotches = { -0.2f, -0.1f, 0f, 0.1f, 0.2f };

    private static readonly Vector2[] CardinalPlanarNotches =
    {
        new Vector2(0f, 0f),      // 0 = Ninguna (Centro)
        new Vector2(0.08f, 0f),   // 1 = Derecha
        new Vector2(-0.08f, 0f),  // 2 = Izquierda
        new Vector2(0f, 0.08f),   // 3 = Frente
        new Vector2(0f, -0.08f)   // 4 = Detras
    };

    [Test]
    public void PicksLowestOnExactMiddle()
    {
        Assert.AreEqual(1, LeverSnapper.FindNearestNotch(-0.05f, FiveNotches));
    }

    [Test]
    public void PicksNearestAbove()
    {
        Assert.AreEqual(3, LeverSnapper.FindNearestNotch(0.09f, FiveNotches));
    }

    [Test]
    public void PicksNearestBelow()
    {
        Assert.AreEqual(0, LeverSnapper.FindNearestNotch(-0.19f, FiveNotches));
    }

    [Test]
    public void PicksExactMatch()
    {
        Assert.AreEqual(2, LeverSnapper.FindNearestNotch(0f, FiveNotches));
    }

    [Test]
    public void ReturnsZeroOnNullOrEmpty()
    {
        Assert.AreEqual(0, LeverSnapper.FindNearestNotch(0.5f, null));
        Assert.AreEqual(0, LeverSnapper.FindNearestNotch(0.5f, new float[0]));
    }

    [Test]
    public void FindNearestNotch_PlanarCardinal_SelectsCorrectCardinalNotches()
    {
        // Centro
        Assert.AreEqual(0, LeverSnapper.FindNearestNotch(Vector2.zero, CardinalPlanarNotches));
        Assert.AreEqual(0, LeverSnapper.FindNearestNotch(new Vector2(0.01f, 0.01f), CardinalPlanarNotches));

        // Derecha (+X)
        Assert.AreEqual(1, LeverSnapper.FindNearestNotch(new Vector2(0.07f, 0.01f), CardinalPlanarNotches));

        // Izquierda (-X)
        Assert.AreEqual(2, LeverSnapper.FindNearestNotch(new Vector2(-0.07f, -0.01f), CardinalPlanarNotches));

        // Frente (+Y)
        Assert.AreEqual(3, LeverSnapper.FindNearestNotch(new Vector2(0.01f, 0.07f), CardinalPlanarNotches));

        // Detras (-Y)
        Assert.AreEqual(4, LeverSnapper.FindNearestNotch(new Vector2(-0.01f, -0.07f), CardinalPlanarNotches));
    }

    [Test]
    public void FindNearestNotch_Planar_ReturnsZeroOnNullOrEmpty()
    {
        Assert.AreEqual(0, LeverSnapper.FindNearestNotch(new Vector2(0.5f, 0.5f), null));
        Assert.AreEqual(0, LeverSnapper.FindNearestNotch(new Vector2(0.5f, 0.5f), new Vector2[0]));
    }

    [Test]
    public void FindNearestCardinalNotch_PolarAnglesAndDeadzone_SelectsCorrectCardinalNotches()
    {
        // Centro (dentro de zona muerta)
        Assert.AreEqual(0, LeverSnapper.FindNearestCardinalNotch(Vector2.zero));
        Assert.AreEqual(0, LeverSnapper.FindNearestCardinalNotch(new Vector2(0.01f, 0.01f)));
        Assert.AreEqual(0, LeverSnapper.FindNearestCardinalNotch(new Vector2(-0.02f, 0.02f)));

        // Derecha (+X, ángulo cercano a 0°)
        Assert.AreEqual(1, LeverSnapper.FindNearestCardinalNotch(new Vector2(0.08f, 0f)));
        Assert.AreEqual(1, LeverSnapper.FindNearestCardinalNotch(new Vector2(0.15f, 0.05f)));

        // Izquierda (-X, ángulo cercano a 180° / -180°)
        Assert.AreEqual(2, LeverSnapper.FindNearestCardinalNotch(new Vector2(-0.08f, 0f)));
        Assert.AreEqual(2, LeverSnapper.FindNearestCardinalNotch(new Vector2(-0.16f, 0.02f)));

        // Frente (+Y, ángulo cercano a 90°)
        Assert.AreEqual(3, LeverSnapper.FindNearestCardinalNotch(new Vector2(0f, 0.08f)));
        Assert.AreEqual(3, LeverSnapper.FindNearestCardinalNotch(new Vector2(0.04f, 0.14f)));

        // Detrás (-Y, ángulo cercano a -90°)
        Assert.AreEqual(4, LeverSnapper.FindNearestCardinalNotch(new Vector2(0f, -0.08f)));
        Assert.AreEqual(4, LeverSnapper.FindNearestCardinalNotch(new Vector2(-0.03f, -0.15f)));
    }
}
