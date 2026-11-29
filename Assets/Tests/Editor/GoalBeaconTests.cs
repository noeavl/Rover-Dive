using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>HU A — El diamante de la meta: forma, giro, oscilación y halo (GDD 17.3, P14).</summary>
public class GoalBeaconTests
{
    private GameObject root;
    private Material face;
    private Material edge;
    private Material halo;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Beacon_Test");
        face = new Material(Shader.Find("RoverDive/GoalBeacon"));
        edge = new Material(Shader.Find("RoverDive/GoalBeacon"));
        halo = new Material(Shader.Find("RoverDive/GoalBeaconHalo"));
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(root);
        Object.DestroyImmediate(face);
        Object.DestroyImmediate(edge);
        Object.DestroyImmediate(halo);
    }

    private GoalBeacon Build() =>
        GoalBeacon.Create(root.transform, new Vector3(78f, -1.5f, 402f), face, edge, halo);

    [Test]
    public void Beacon_HasEightFacesTwelveEdgesAndOneHalo()
    {
        GoalBeacon beacon = Build();
        Assert.IsNotNull(beacon.FaceMesh, "el diamante trae su propio mesh");
        Assert.AreEqual(24, beacon.FaceMesh.triangles.Length, "8 caras triangulares");
        Assert.AreEqual(12, beacon.Edges.Count, "4 aristas del ecuador + 8 inclinadas");
        Assert.Less(beacon.Edges[0].startWidth, 0.5f, "aristas finas: contorno, no tubos");
        Assert.AreEqual(1, beacon.HaloRenderers.Count, "un solo halo, como el ejemplo del PM");
    }

    [Test]
    public void Beacon_EquatorIsARhombus_NotAnAxisAlignedSquare()
    {
        var unique = new HashSet<Vector3>(Build().FaceMesh.vertices);
        Assert.AreEqual(6, unique.Count, "2 ápices + 4 vértices de ecuador");
        Assert.IsTrue(unique.Contains(new Vector3(4f, 0f, 0f)), "vértice del ecuador en +X");
        Assert.IsTrue(unique.Contains(new Vector3(0f, 0f, 4f)), "vértice del ecuador en +Z");
        Assert.IsFalse(unique.Contains(new Vector3(4f, 0f, 4f)),
            "el ecuador va girado 45°, como el diamante del ejemplo");
    }

    [Test]
    public void Beacon_IsEightMetersWideAndFifteenAndAHalfTall()
    {
        GoalBeacon beacon = Build();
        Assert.AreEqual(8f, beacon.FaceBounds.size.x, 0.01f);
        Assert.AreEqual(15.5f, beacon.FaceBounds.size.y, 0.01f, "alargado en vertical (1.94 : 1)");
        Assert.AreEqual(8f, beacon.FaceBounds.size.z, 0.01f);
    }

    [Test]
    public void Beacon_SpinsOnItsVerticalAxis_AsInTheReference()
    {
        GoalBeacon beacon = Build();
        beacon.Tick(1f);
        Assert.AreEqual(31.5f, beacon.SpinDegrees, 0.01f, "0.55 rad/s del ejemplo");
        beacon.Tick(2f);
        Assert.AreEqual(94.5f, beacon.SpinDegrees, 0.01f);
        Assert.AreEqual(0f, beacon.transform.localEulerAngles.x, 0.01f, "gira solo sobre la vertical");
    }

    [Test]
    public void Beacon_BobsButNeverDriftsFromItsAnchor()
    {
        GoalBeacon beacon = Build();
        Vector3 anchor = beacon.AnchorWorld;

        beacon.Tick(GoalBeacon.DefaultBobPeriod * 0.25f);
        Assert.AreEqual(1f, beacon.BobOffset, 0.02f, "media oscilación arriba");
        Assert.AreEqual(anchor.y + 10f + 1f, beacon.CenterWorld.y, 0.02f);
        Assert.AreEqual(anchor.x, beacon.CenterWorld.x, 1e-4f, "no se desplaza por el mapa");
        Assert.AreEqual(anchor.z, beacon.CenterWorld.z, 1e-4f);

        beacon.Tick(GoalBeacon.DefaultBobPeriod * 0.5f);
        Assert.AreEqual(-1f, beacon.BobOffset, 0.02f, "media oscilación abajo");
    }

    [Test]
    public void Beacon_HaloPulsesWithinItsBand()
    {
        GoalBeacon beacon = Build();
        float min = float.MaxValue;
        float max = float.MinValue;
        for (int i = 0; i < 120; i++)
        {
            beacon.Tick(0.1f);
            min = Mathf.Min(min, beacon.HaloAlpha);
            max = Mathf.Max(max, beacon.HaloAlpha);
        }

        Assert.AreEqual(GoalBeacon.DefaultHaloMinAlpha, min, 0.01f);
        Assert.AreEqual(GoalBeacon.DefaultHaloMaxAlpha, max, 0.01f);
    }

    [Test]
    public void Beacon_HaloIsTallerThanWide_LikeTheReference()
    {
        GoalBeacon beacon = Build();
        Vector3 scale = beacon.HaloTransform.localScale;
        Assert.AreEqual(8f * 2f, scale.x, 0.01f);
        Assert.AreEqual(15.5f * 1.58f, scale.y, 0.01f);
        Assert.Greater(scale.y / scale.x, 1.4f, "proporción alta acompañando la silueta vertical");
    }

    [Test]
    public void Beacon_FadesAsAWhole_WithoutMovingItsPosition()
    {
        GoalBeacon beacon = Build();
        Vector3 before = beacon.CenterWorld;
        var block = new MaterialPropertyBlock();

        beacon.SetVisibility(0.4f);
        beacon.FaceRenderer.GetPropertyBlock(block);
        Assert.AreEqual(0.4f, block.GetColor("_Color").a, 0.01f);
        Assert.AreEqual(before, beacon.CenterWorld, "atenuar no mueve la brújula");

        beacon.SetVisibility(-1f);
        beacon.FaceRenderer.GetPropertyBlock(block);
        Assert.AreEqual(0f, block.GetColor("_Color").a, 1e-3f, "se acota a 0");

        beacon.SetVisibility(3f);
        beacon.FaceRenderer.GetPropertyBlock(block);
        Assert.AreEqual(1f, block.GetColor("_Color").a, 1e-3f, "se acota a 1");
    }

    [Test]
    public void Beacon_IsOnlyVisual_NoColliders()
    {
        GoalBeacon beacon = Build();
        Assert.IsEmpty(beacon.GetComponentsInChildren<Collider>(),
            "no se toca, no se recoge, no arrastra y no captura el cursor");
    }

    [Test]
    public void BothShaders_IgnoreDepth()
    {
        StringAssert.Contains("ZTest Always",
            System.IO.File.ReadAllText("Assets/Shaders/GoalBeacon.shader"));
        StringAssert.Contains("ZTest Always",
            System.IO.File.ReadAllText("Assets/Shaders/GoalBeaconHalo.shader"));
        StringAssert.Contains("\"Queue\"=\"Transparent\"",
            System.IO.File.ReadAllText("Assets/Shaders/GoalBeacon.shader"));
    }
}