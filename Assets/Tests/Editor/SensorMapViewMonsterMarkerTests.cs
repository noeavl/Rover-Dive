// Assets/Tests/Editor/SensorMapViewMonsterMarkerTests.cs
using NUnit.Framework;
using UnityEngine;

public class SensorMapViewMonsterMarkerTests
{
    private static Transform NewMarker(out GameObject root)
    {
        root = new GameObject("MapRoot");
        Material source = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        return SensorMapView.EnsureMonsterMarker(root.transform, source);
    }

    [Test]
    public void InsideCoverage_PlacesAtTheRealPosition()
    {
        Transform marker = NewMarker(out GameObject root);
        var bounds = new Rect(-1f, -1f, 2f, 2f);
        Vector2 point = new Vector2(0.2f, 0.3f);

        Assert.IsTrue(SensorMapView.PlaceMonsterMarker(marker, point, bounds, true));
        Assert.IsTrue(marker.gameObject.activeSelf);
        Assert.AreEqual(point.x, marker.localPosition.x, 1e-4f);
        Assert.AreEqual(point.y, marker.localPosition.y, 1e-4f);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void OutsideCoverage_HidesTheMarker()
    {
        Transform marker = NewMarker(out GameObject root);
        var bounds = new Rect(-1f, -1f, 2f, 2f);

        Assert.IsFalse(SensorMapView.PlaceMonsterMarker(marker, new Vector2(0.2f, 0.3f), bounds, false));
        Assert.IsFalse(marker.gameObject.activeSelf, "fuera de cobertura no se dibuja");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void NullMarker_IsSafe()
    {
        Assert.IsFalse(SensorMapView.PlaceMonsterMarker(null, Vector2.zero, new Rect(-1f, -1f, 2f, 2f), true));
    }
}