// Assets/Tests/Editor/FrontTerrainScannerTests.cs
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-04/S3-05 — Cobertura del cono frontal y línea del terreno firme del Sensor Frente.
/// El vehículo de prueba se coloca lejos de cualquier objeto de SampleScene (x = 300 m) y cada
/// prueba construye su propio suelo con losas locales, como en <c>LeftSensorMinigameTests</c>.
/// </summary>
public class FrontTerrainScannerTests
{
    private const float EdgeTolerance = 0.15f;
    private static readonly Vector3 VehiclePosition = new Vector3(300f, 0f, 0f);

    private GameObject vehicleGO;
    private FrontTerrainScanner scanner;
    private GameObject groundRoot;

    [SetUp]
    public void SetUp()
    {
        vehicleGO = new GameObject("Vehicle_S3-04_FrontTerrain_Test");
        vehicleGO.transform.position = VehiclePosition;
        var body = vehicleGO.AddComponent<BoxCollider>();
        body.size = new Vector3(2.4f, 2f, 3.5f);
        body.center = new Vector3(0f, 1f, 0f);
        scanner = vehicleGO.AddComponent<FrontTerrainScanner>();

        groundRoot = new GameObject("Ground_S3-04_FrontTerrain_Test");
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
    public void Coverage_IsOnlyTheFrontalWedge()
    {
        Assert.AreEqual(50f, scanner.LateralRange, 1e-3f);
        Assert.AreEqual(16f, scanner.RearRange, 1e-3f);
        Assert.AreEqual(30f, scanner.CoverageHalfAngle, 1e-3f);
        Assert.IsTrue(scanner.IsConfigured);

        Assert.IsTrue(scanner.IsAngleCovered(0f));
        Assert.IsTrue(scanner.IsAngleCovered(30f));
        Assert.IsTrue(scanner.IsAngleCovered(-30f));
        Assert.IsTrue(scanner.IsAngleCovered(330f));
        Assert.IsFalse(scanner.IsAngleCovered(31f));
        Assert.IsFalse(scanner.IsAngleCovered(-31f));
        Assert.IsFalse(scanner.IsAngleCovered(90f));
        Assert.IsFalse(scanner.IsAngleCovered(180f));

        Assert.AreEqual(50f, scanner.CoverageRadius(0f), 1e-3f);
        Assert.AreEqual(50f, scanner.CoverageRadius(30f), 1e-3f);
        Assert.AreEqual(50f, scanner.CoverageRadius(-30f), 1e-3f);
        Assert.AreEqual(0f, scanner.CoverageRadius(31f), 1e-3f);
        Assert.AreEqual(0f, scanner.CoverageRadius(180f), 1e-3f);
        Assert.IsTrue(scanner.IsInCoverage(new Vector3(0f, 0f, 10f)));
        Assert.IsTrue(scanner.IsInCoverage(new Vector3(-3f, 0f, 10f)), "Dentro del cono");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -10f)), "Atrás");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, 1f)), "Dentro de la carrocería");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(55f, 0f, 0f)), "Más allá de 50 m");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, 55f)), "A 55 m por el frente, fuera del cono");
    }

    [Test]
    public void FrontCliff_IsDelimitedByTheSingleLine()
    {
        AddGround(-100f, 100f, -100f, 10f); // el suelo termina 10 m delante del vehículo

        TerrainEdgeScan scan = scanner.Scan();

        Assert.IsTrue(scan.HasEdge);
        Assert.AreEqual(1, scan.ContourChainCount, "Una sola línea de contorno");
        int front = Enumerable.Range(0, scan.SampleCount)
            .First(i => Mathf.Approximately(scan.GetAngle(i), 0f));
        Assert.AreEqual(10f, scan.GetEdgeDistance(front), 0.15f);
        for (int i = 0; i < scan.SampleCount; i++)
        {
            if (scan.HasEdgeAt(i))
            {
                Assert.AreEqual(10f, scan.GetEdgePoint(i).y, 0.15f, "La línea sigue el borde real");
            }
        }
    }

    [Test]
    public void RearCliff_IsNotDetectedByTheFrontCoverage()
    {
        AddGround(-100f, 100f, -10f, 100f); // falta el suelo detrás, no delante

        Assert.IsFalse(scanner.Scan().HasEdge);
    }

    [Test]
    public void UnconfiguredCoverage_ReturnsAnEmptyScan()
    {
        scanner.ConfigureCoverage(0f, 0f);

        Assert.IsFalse(scanner.IsConfigured);
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, 10f)));
        TerrainEdgeScan scan = scanner.Scan();
        Assert.AreEqual(0, scan.SampleCount);
        Assert.IsFalse(scan.HasEdge);
    }

    [Test]
    public void ConfigureCoverage_WithZeroRearRange_KeepsTheFrontalCone()
    {
        scanner.ConfigureCoverage(50f, 0f, 30f);

        Assert.AreEqual(0f, scanner.RearRange, 1e-3f);
        Assert.IsTrue(scanner.IsConfigured, "El cono frontal no usa el alcance trasero");
        TerrainEdgeScan scan = scanner.Scan();
        Assert.AreEqual(25, scan.SampleCount, "El cono frontal sigue barriendo sus 25 muestras");
    }

    [Test]
    public void ConfigureCoverage_ClampsRangesAndHalfAngle()
    {
        scanner.ConfigureCoverage(60f, 20f, 120f);
        Assert.AreEqual(60f, scanner.LateralRange, 1e-3f);
        Assert.AreEqual(20f, scanner.RearRange, 1e-3f);
        Assert.AreEqual(90f, scanner.CoverageHalfAngle, 1e-3f, "El semiángulo se limita a 90°");

        scanner.ConfigureCoverage(-5f, -10f, -3f);
        Assert.AreEqual(0f, scanner.LateralRange, 1e-3f);
        Assert.AreEqual(0f, scanner.RearRange, 1e-3f);
        Assert.AreEqual(0f, scanner.CoverageHalfAngle, 1e-3f);
        Assert.IsFalse(scanner.IsConfigured);
    }

    [Test]
    public void Scan_ExposesFillRadius_AndStopsAtTheFrontEdge()
    {
        AddGround(-100f, 100f, -100f, 10f);
        TerrainEdgeScan scan = scanner.Scan();

        int front = Enumerable.Range(0, scan.SampleCount)
            .First(i => Mathf.Approximately(scan.GetAngle(i), 0f));
        Assert.AreEqual(10f, scan.GetFillRadius(front), 0.15f);
        Assert.IsTrue(scan.IsTransitableAt(front));
    }

    [Test]
    public void Scan_RockInTheCone_FillsUpToTheRock_AndIsFlaggedObstacle()
    {
        AddGround(-100f, 100f, -100f, 100f);
        var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rock.name = "Rock_Front_Test";
        rock.transform.SetParent(groundRoot.transform, false);
        rock.transform.localPosition = new Vector3(0f, 0.5f, 20f);
        rock.transform.localScale = new Vector3(2f, 1f, 2f);
        rock.AddComponent<TerrainObstacle>();
        Physics.SyncTransforms();

        TerrainEdgeScan scan = scanner.Scan();
        int front = Enumerable.Range(0, scan.SampleCount)
            .First(i => Mathf.Approximately(scan.GetAngle(i), 0f));
        Assert.IsTrue(scan.IsObstacleAt(front), "El borde lo provoca la roca");
        Assert.IsTrue(scan.IsTransitableAt(front), "Hay relleno hasta la roca: el rayo no desaparece");
        // La roca está centrada a 20 m y tiene 2 m de fondo: su cara cercana queda a 19 m. El sondeo
        // (paso de 0.5 m y 6 bisecciones) resuelve a ~0.008 m, así que 0.05 m de margen es holgado y
        // no admite relleno dentro de la roca.
        Assert.AreEqual(19f, scan.GetEdgeDistance(front), 0.05f,
            "El borde es la cara cercana de la roca");
        Assert.AreEqual(scan.GetEdgeDistance(front), scan.GetFillRadius(front), 1e-3f,
            "El relleno llega justo hasta el borde y se detiene ahí, como con un barranco");
        Assert.Less(scan.GetFillRadius(front), scanner.CoverageRange, "No alcanza el límite del área");
    }

    [Test]
    public void Scan_RockAgainstTheInnerRadius_LeavesNoFill_AndIsFlaggedObstacle()
    {
        AddGround(-100f, 100f, -100f, 100f);
        // Roca pegada al borde interior (2.2 m): la primera muestra ya está bloqueada.
        var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rock.name = "Rock_Front_Inner_Test";
        rock.transform.SetParent(groundRoot.transform, false);
        rock.transform.localPosition = new Vector3(0f, 0.5f, 3f);
        rock.transform.localScale = new Vector3(4f, 1f, 2f);
        rock.AddComponent<TerrainObstacle>();
        Physics.SyncTransforms();

        TerrainEdgeScan scan = scanner.Scan();
        int front = Enumerable.Range(0, scan.SampleCount)
            .First(i => Mathf.Approximately(scan.GetAngle(i), 0f));
        Assert.IsTrue(scan.IsObstacleAt(front), "El borde lo provoca la roca");
        Assert.IsFalse(scan.IsTransitableAt(front), "No hay terreno que pintar: la roca ya está encima");
        Assert.AreEqual(0f, scan.GetFillRadius(front), 1e-3f);
    }

    [Test]
    public void Scan_FrontWindow_SweepsTwentyFiveSamples_FromMinus30To30()
    {
        TerrainEdgeScan scan = scanner.Scan();

        Assert.AreEqual(25, scan.SampleCount, "La rejilla fina de la ventana frontal");
        Assert.AreEqual(-30f, scan.GetAngle(0), 1e-3f, "El barrido empieza en −30°");
        Assert.AreEqual(30f, scan.GetAngle(24), 1e-3f, "El barrido termina en 30°");
        for (int i = 0; i < scan.SampleCount; i++)
        {
            Assert.AreEqual(50f, scan.GetCoverageRadius(i), 1e-3f, "Ninguna muestra hereda la elipse");
            Assert.Less(scan.GetAngle(i), 180f, "El frente no toca el ángulo trasero");
            if (i > 0)
            {
                Assert.AreEqual(2.5f, scan.GetAngle(i) - scan.GetAngle(i - 1), 1e-3f,
                    "El paso angular por defecto es 2.5°");
            }
        }
    }
}
