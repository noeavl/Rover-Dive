// Assets/Tests/Editor/FrontTrackDetectorTests.cs
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-04 — Paso del sondeo de terreno a lo largo de la oruga del Sensor Frente. El vehículo de
/// prueba se coloca lejos de cualquier objeto de SampleScene (x = 300 m) y el terreno se construye
/// con losas locales, como en <c>FrontTerrainScannerTests</c>.
/// </summary>
public class FrontTrackDetectorTests
{
    private const float StepTolerance = 1e-3f;
    private static readonly Vector3 VehiclePosition = new Vector3(300f, 0f, 0f);

    private GameObject vehicleGO;
    private FrontTrackDetector detector;
    private GameObject groundRoot;

    [SetUp]
    public void SetUp()
    {
        vehicleGO = new GameObject("Vehicle_S3-04_TrackDetector_Test");
        vehicleGO.transform.position = VehiclePosition;
        var body = vehicleGO.AddComponent<BoxCollider>();
        body.size = new Vector3(2.4f, 2f, 3.5f);
        body.center = new Vector3(0f, 1f, 0f);
        detector = vehicleGO.AddComponent<FrontTrackDetector>();

        groundRoot = new GameObject("Ground_S3-04_TrackDetector_Test");
        groundRoot.transform.SetPositionAndRotation(VehiclePosition, Quaternion.identity);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        if (groundRoot != null) Object.DestroyImmediate(groundRoot);
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
    }

    /// <summary>Losa de suelo (coordenadas locales del vehículo) con la cara superior a <paramref name="topY"/>.</summary>
    private void AddGround(float xMin, float xMax, float zMin, float zMax, float topY = 0f)
    {
        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = "Ground_" + groundRoot.transform.childCount;
        slab.transform.SetParent(groundRoot.transform, false);
        slab.transform.localPosition = new Vector3((xMin + xMax) * 0.5f, topY - 0.5f, (zMin + zMax) * 0.5f);
        slab.transform.localScale = new Vector3(xMax - xMin, 1f, zMax - zMin);
        Physics.SyncTransforms();
    }

    [Test]
    public void Pit_AtSixtyFiveCentimetres_IsDetectedAtTheQuarterMetreStep()
    {
        // El origen de la oruga izquierda está en z = 1.8 m (espacio local del vehículo): el borde
        // del barranco queda 0.65 m delante de ese origen. El sondeo empieza en el primer paso
        // (0.25 m) y avanza en múltiplos desde el doble del paso, así que con 0.25 m el primer
        // punto sin suelo es d = 0.75 m; con el paso viejo de 0.5 m sería d = 1.0 m.
        float originZ = detector.GetLocalOrigin(FrontTrack.Left).z;
        AddGround(-100f, 100f, -100f, originZ + 0.65f);

        Assert.IsTrue(detector.TryDetectObstacle(FrontTrack.Left, 2f, out float distance),
            "El barranco frente a la oruga se detecta");
        Assert.AreEqual(0.75f, distance, StepTolerance,
            "El sondeo de oruga avanza cada 0.25 m (con 0.5 m daría 1.0 m)");
    }

    [Test]
    public void FlatGround_ReportsNoObstacle()
    {
        AddGround(-100f, 100f, -100f, 100f);

        Assert.IsFalse(detector.TryDetectObstacle(FrontTrack.Left, 2f, out _),
            "El terreno plano no es peligro para la oruga");
    }
}