using NUnit.Framework;
using UnityEngine;

/// <summary>HU A — El diamante no compite con la información de un sensor abierto (GDD 17.3, P14).</summary>
public class GoalBeaconVisibilityTests
{
    private GameObject root;
    private GoalBeacon beacon;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Visibility_Test");
        beacon = GoalBeacon.Create(root.transform, new Vector3(0f, -10f, 60f));
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(root);

    private GoalBeaconVisibility AttachWithFocus(bool focused)
    {
        GoalBeaconVisibility vis = GoalBeaconVisibility.Attach(beacon);
        vis.Configure(beacon);
        vis.ViewIsFocused = () => focused;
        return vis;
    }

    [Test]
    public void Visibility_IsOne_WhileThePlayerLooksAroundTheCabin()
    {
        GoalBeaconVisibility vis = AttachWithFocus(false);
        vis.Refresh();

        Assert.AreEqual(1f, vis.Visibility, 1e-3f, "la brújula se ve completa en la vista normal");
        Assert.IsFalse(vis.HiddenByFocus);
    }

    [Test]
    public void Visibility_IsZero_WhileTheViewIsInsideAScreen()
    {
        GoalBeaconVisibility vis = AttachWithFocus(true);
        vis.Refresh();

        Assert.AreEqual(0f, vis.Visibility, 1e-3f, "el instrumento manda: nada encima");
        Assert.IsTrue(vis.HiddenByFocus);
    }

    [Test]
    public void Visibility_ComesBack_WhenTheViewLeavesTheScreen()
    {
        bool focused = true;
        GoalBeaconVisibility vis = GoalBeaconVisibility.Attach(beacon);
        vis.Configure(beacon);
        vis.ViewIsFocused = () => focused;
        vis.Refresh();
        Assert.AreEqual(0f, vis.Visibility, 1e-3f);

        focused = false;
        vis.Refresh();
        Assert.AreEqual(1f, vis.Visibility, 1e-3f, "al salir, la brújula vuelve");
    }

    [Test]
    public void TheDefaultFocusProbe_FollowsTheCabinCameraLook()
    {
        var camGO = new GameObject("Cam_Test");
        camGO.transform.SetParent(root.transform, false);
        camGO.AddComponent<Camera>();
        CabinCameraLook look = camGO.AddComponent<CabinCameraLook>();

        var screenGO = new GameObject("Pantalla_Test");
        screenGO.transform.SetParent(root.transform, false);
        screenGO.transform.localPosition = new Vector3(0f, 1f, 2f);
        SensorScreen screen = screenGO.AddComponent<SensorScreen>();

        GoalBeaconVisibility vis = GoalBeaconVisibility.Attach(beacon);
        vis.Configure(beacon);
        vis.Refresh();
        Assert.AreEqual(1f, vis.Visibility, 1e-3f, "sin pantalla abierta no se esconde");

        Assert.IsTrue(look.EnterScreenFocus(screen));
        vis.Refresh();
        Assert.AreEqual(0f, vis.Visibility, 1e-3f, "con la vista en la pantalla se esconde");
    }

    [Test]
    public void Refresh_WithoutBeacon_DoesNotThrow()
    {
        var go = new GameObject("Sin_Beacon");
        GoalBeaconVisibility vis = go.AddComponent<GoalBeaconVisibility>();
        vis.Configure(null);
        Assert.DoesNotThrow(vis.Refresh);
        Assert.AreEqual(1f, vis.Visibility, 1e-3f);
        Object.DestroyImmediate(go);
    }

    [Test]
    public void AtTheArrivalRadius_TheDiamondFillsLessThanEightyFivePercentOfTheView()
    {
        // Calibración del tamaño: a 20 m (el radio de llegada) todavía se ve la cabina.
        var camGO = new GameObject("Cam_Test");
        camGO.transform.SetParent(root.transform, false);
        Camera cam = camGO.AddComponent<Camera>();
        cam.fieldOfView = 60f;
        cam.transform.SetPositionAndRotation(new Vector3(0f, 5f, 0f), Quaternion.identity);

        beacon.AnchorWorld = new Vector3(0f, -10f, 20f);
        Bounds b = beacon.WorldBounds;
        Vector3 low = cam.WorldToViewportPoint(new Vector3(b.center.x, b.center.y - b.extents.y, b.center.z));
        Vector3 high = cam.WorldToViewportPoint(new Vector3(b.center.x, b.center.y + b.extents.y, b.center.z));

        Assert.Less(Mathf.Abs(high.y - low.y), 0.85f, "a 20 m el diamante no tapa la vista");
    }
}