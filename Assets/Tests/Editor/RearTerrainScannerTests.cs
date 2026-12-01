// Assets/Tests/Editor/RearTerrainScannerTests.cs
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-08 — Cobertura trasera y línea del terreno firme del Sensor Trasero.
/// El vehículo de prueba se coloca lejos de cualquier objeto de SampleScene (x = 300 m) y cada
/// prueba construye su propio suelo con losas locales, como en <c>LeftSensorMinigameTests</c>.
/// </summary>
public class RearTerrainScannerTests
{
    private const float EdgeTolerance = 0.15f;
    private static readonly Vector3 VehiclePosition = new Vector3(300f, 0f, 0f);

    private GameObject vehicleGO;
    private RearTerrainScanner scanner;
    private GameObject groundRoot;

    [SetUp]
    public void SetUp()
    {
        vehicleGO = new GameObject("Vehicle_S3-08_RearTerrain_Test");
        vehicleGO.transform.position = VehiclePosition;
        var body = vehicleGO.AddComponent<BoxCollider>();
        body.size = new Vector3(2.4f, 2f, 3.5f);
        body.center = new Vector3(0f, 1f, 0f);
        scanner = vehicleGO.AddComponent<RearTerrainScanner>();

        groundRoot = new GameObject("Ground_S3-08_RearTerrain_Test");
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

    /// <summary>Punto del plano local del vehículo a <paramref name="angle"/> grados y <paramref name="radius"/> m.</summary>
    private static Vector3 PointAt(float angle, float radius)
    {
        float radians = angle * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(radians) * radius, 0f, Mathf.Cos(radians) * radius);
    }

    [Test]
    public void Coverage_IsOnlyAWideFanBehindTheVehicle()
    {
        scanner.ConfigureCoverage(40f, 70f);

        Assert.IsTrue(scanner.IsConfigured);
        Assert.IsTrue(scanner.IsInCoverage(new Vector3(0f, 0f, -20f)));
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, 20f)), "Frente");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(20f, 0f, 0f)), "Lateral");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -45f)), "Fuera de alcance");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -1f)), "Dentro de la carrocería");
        Assert.AreEqual(40f, scanner.CoverageRadius(180f), 1e-3f);
        Assert.AreEqual(0f, scanner.CoverageRadius(0f), 1e-3f);
        Assert.AreEqual(0f, scanner.CoverageRadius(90f), 1e-3f);
    }

    [Test]
    public void RearCliff_IsDelimitedByASingleLine()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddGround(-100f, 100f, -10f, 100f); // el suelo termina 10 m detrás del vehículo

        TerrainEdgeScan scan = scanner.Scan();

        Assert.IsTrue(scan.HasEdge);
        Assert.AreEqual(1, scan.ContourChainCount, "Una sola línea de contorno");
        Assert.Greater(scan.ContourSegments.Count, 0);
        for (int i = 0; i < scan.SampleCount; i++)
        {
            if (scan.HasEdgeAt(i))
            {
                // TerrainEdgeScan expone puntos 2D en el plano del vehículo: x = derecha, y = adelante.
                Assert.AreEqual(-10f, scan.GetEdgePoint(i).y, EdgeTolerance, "La línea sigue el borde real");
            }
        }

        int rear = Enumerable.Range(0, scan.SampleCount).First(i => Mathf.Approximately(scan.GetAngle(i), 180f));
        Assert.AreEqual(10f, scan.GetEdgeDistance(rear), EdgeTolerance);
    }

    [Test]
    public void FrontCliff_IsNotDetectedByTheRearCoverage()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddGround(-100f, 100f, -100f, 10f); // el suelo termina 10 m delante

        Assert.IsFalse(scanner.Scan().HasEdge);
    }

    [Test]
    public void UnconfiguredCoverage_ReturnsAnEmptyScan()
    {
        // Los defaults ahora son 50/50/70 (configurados); para probar el estado sin configurar se
        // resetea explícitamente a 0/0.
        scanner.ConfigureCoverage(0f, 0f);
        Assert.IsFalse(scanner.IsConfigured);
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -10f)));
        TerrainEdgeScan scan = scanner.Scan();

        Assert.AreEqual(0, scan.SampleCount);
        Assert.IsFalse(scan.HasEdge);
        Assert.AreEqual(0, scan.ContourSegments.Count);
    }

    [Test]
    public void SmallStepDown_IsStillFirmGround_ButADropIsAnEdge()
    {
        scanner.ConfigureCoverage(40f, 70f);
        AddGround(-100f, 100f, -10f, 100f);
        AddGround(-100f, 100f, -100f, -10f, topY: -0.5f);
        Assert.IsFalse(scanner.Scan().HasEdge, "Un escalón de 0.5 m no es barranco");

        Object.DestroyImmediate(groundRoot.transform.GetChild(1).gameObject);
        AddGround(-100f, 100f, -100f, -10f, topY: -1f);
        Assert.IsTrue(scanner.Scan().HasEdge, "Un desnivel de 1 m sí es barranco");
    }

    [Test]
    public void Coverage_ExcludesAnglesBeyondTheHalfAngle()
    {
        scanner.ConfigureCoverage(40f, 70f);

        Assert.IsFalse(scanner.IsAngleCovered(109f), "A 71° del eje trasero");
        Assert.IsFalse(scanner.IsInCoverage(PointAt(109f, 10f)), "Un punto a 71° del eje trasero queda fuera");
        Assert.IsTrue(scanner.IsAngleCovered(111f), "A 69° del eje trasero");
        Assert.IsTrue(scanner.IsInCoverage(PointAt(111f, 10f)), "A 69° sigue dentro del abanico");
    }

    [Test]
    public void NearestContour_KeepsOnlyTheClosestShore_WhenTwoDisconnectedDropsExist()
    {
        // Dos caídas desconectadas: muestras 0-1 con borde a 5 m (orilla cercana) y muestras 3-4 con
        // borde a 30 m (orilla lejana); la muestra 2 no tiene borde y separa las dos cadenas.
        var scan = new TerrainEdgeScan(
            new[] { 170f, 175f, 180f, 185f, 190f },
            new[] { 40f, 40f, 40f, 40f, 40f },
            new[] { 5f, 5f, float.NaN, 30f, 30f });

        Assert.AreEqual(2, scan.ContourChainCount, "Dos cadenas separadas");
        Assert.AreEqual(2, scan.ContourSegments.Count, "La línea completa trae los dos tramos");
        Assert.AreEqual(1, scan.NearestContourSegments.Count, "La cota dibujada conserva solo la orilla cercana");
        Assert.AreEqual(scan.GetEdgePoint(0), scan.NearestContourSegments[0].Key);
        Assert.AreEqual(scan.GetEdgePoint(1), scan.NearestContourSegments[0].Value);
    }

    [Test]
    public void NearestContour_EqualsFullContour_WhenThereIsASingleDrop()
    {
        var scan = new TerrainEdgeScan(
            new[] { 170f, 175f, 180f, 185f, 190f },
            new[] { 40f, 40f, 40f, 40f, 40f },
            new[] { 10f, 10f, 10f, 10f, 10f });

        Assert.AreEqual(1, scan.ContourChainCount);
        Assert.AreEqual(scan.ContourSegments.Count, scan.NearestContourSegments.Count);
        for (int i = 0; i < scan.ContourSegments.Count; i++)
        {
            Assert.AreEqual(scan.ContourSegments[i].Key, scan.NearestContourSegments[i].Key);
            Assert.AreEqual(scan.ContourSegments[i].Value, scan.NearestContourSegments[i].Value);
        }
    }

    [Test]
    public void ConfigureCoverage_ClampsRangeAndHalfAngle_AndKeepsTheFrontOut()
    {
        scanner.ConfigureCoverage(40f, 120f);

        Assert.AreEqual(40f, scanner.CoverageRange, 1e-3f);
        Assert.AreEqual(90f, scanner.CoverageHalfAngle, 1e-3f, "El semiángulo se limita a 90°");
        Assert.AreEqual(40f, scanner.CoverageRadius(90f), 1e-3f, "90° es el borde lateral exacto");
        Assert.AreEqual(0f, scanner.CoverageRadius(0f), 1e-3f, "El frente queda fuera");

        scanner.ConfigureCoverage(-5f, -10f);
        Assert.AreEqual(0f, scanner.CoverageRange, 1e-3f);
        Assert.AreEqual(0f, scanner.CoverageHalfAngle, 1e-3f);
        Assert.IsFalse(scanner.IsConfigured, "Sin alcance ni semiángulo no hay cobertura");
    }

    [Test]
    public void Coverage_ReachesRearCorners_WithTheRoundFiftyMetreReach()
    {
        // Defaults del componente: 50 m redondos, igual que el Frente y el Izquierdo; solo cambia la
        // zona que escanea (abanico de ±70° hacia atrás, la escena depende de ellos).
        Assert.AreEqual(50f, scanner.LateralRange, 1e-3f, "Alcance lateral por defecto");
        Assert.AreEqual(50f, scanner.RearRange, 1e-3f, "Alcance trasero por defecto: redondo");
        Assert.AreEqual(70f, scanner.CoverageHalfAngle, 1e-3f, "Semiángulo por defecto ampliado");
        Assert.IsTrue(scanner.IsConfigured);

        // Esquinas traseras (≈135° y 225° absolutos, 45° del eje trasero) dentro del abanico.
        Assert.IsTrue(scanner.IsAngleCovered(135f), "45° del eje trasero: esquina trasera");
        Assert.IsTrue(scanner.IsAngleCovered(225f), "45° del eje trasero: otra esquina");
        // 70° del eje trasero = 110°/250° absolutos: borde del abanico, dentro.
        Assert.IsTrue(scanner.IsAngleCovered(110f), "70° del eje trasero (borde)");
        Assert.IsTrue(scanner.IsAngleCovered(250f), "70° del eje trasero (borde)");
        // 71° del eje trasero: fuera.
        Assert.IsFalse(scanner.IsAngleCovered(109f), "71° del eje trasero");
        // No alcanza el frente ni el lateral exacto.
        Assert.IsFalse(scanner.IsAngleCovered(0f), "Frente");
        Assert.IsFalse(scanner.IsAngleCovered(90f), "Lateral derecho exacto");
        Assert.IsFalse(scanner.IsAngleCovered(270f), "Lateral izquierdo exacto");
        // Cobertura redonda: los 50 m valen justo atrás y en los dos bordes del abanico.
        Assert.AreEqual(50f, scanner.CoverageRadius(180f), 1e-3f);
        Assert.AreEqual(50f, scanner.CoverageRadius(110f), 1e-3f, "Borde del abanico");
        Assert.AreEqual(50f, scanner.CoverageRadius(250f), 1e-3f, "Borde opuesto");
        Assert.IsTrue(scanner.IsInCoverage(new Vector3(0f, 0f, -45f)), "Atrás a 45 m");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -55f)), "Atrás más allá de 50 m");
        Assert.IsTrue(scanner.IsInCoverage(PointAt(110f, 45f)), "110° a 45 m");
        Assert.IsFalse(scanner.IsInCoverage(PointAt(110f, 55f)), "110° más allá de 50 m");
    }

    [Test]
    public void Defaults_UseTheRoundFiftyMetreReach()
    {
        Assert.AreEqual(50f, scanner.LateralRange, 1e-3f);
        Assert.AreEqual(50f, scanner.RearRange, 1e-3f);
        Assert.AreEqual(70f, scanner.CoverageHalfAngle, 1e-3f);
        Assert.IsTrue(scanner.IsConfigured);

        Assert.AreEqual(50f, scanner.CoverageRadius(180f), 1e-3f, "Justo atrás, el alcance redondo");
        Assert.AreEqual(50f, scanner.CoverageRadius(110f), 1e-3f, "Borde del abanico");
        Assert.AreEqual(50f, scanner.CoverageRadius(250f), 1e-3f);
        Assert.AreEqual(0f, scanner.CoverageRadius(90f), 1e-3f);
        Assert.AreEqual(0f, scanner.CoverageRadius(0f), 1e-3f);

        Assert.IsTrue(scanner.IsInCoverage(new Vector3(0f, 0f, -45f)));
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -55f)), "Atrás más allá de 50 m");
        Assert.IsTrue(scanner.IsInCoverage(PointAt(110f, 45f)), "110° a 45 m");
        Assert.IsFalse(scanner.IsInCoverage(PointAt(110f, 55f)), "110° más allá de 50 m");

        // La columna de cobertura del barrido también usa la curva real: si Scan() intercambiara los
        // rangos, el borde del abanico daría 16 m en vez de 50 m.
        TerrainEdgeScan scan = scanner.Scan();
        int rear = Enumerable.Range(0, scan.SampleCount).First(i => Mathf.Approximately(scan.GetAngle(i), 180f));
        Assert.AreEqual(50f, scan.GetCoverageRadius(rear), 1e-3f, "Justo atrás, el alcance redondo");
        Assert.AreEqual(50f, scan.GetCoverageRadius(0), 1e-3f, "Borde del abanico (110°) con la curva real");
        Assert.AreEqual(50f, scan.GetCoverageRadius(scan.SampleCount - 1), 1e-3f, "Borde opuesto (250°)");
    }

    [Test]
    public void SharedCurve_StillDrawsTheLeftEllipse_ForTheLeftSensor()
    {
        // La curva compartida 50/16 no se pierde: el Sensor Izquierdo la sigue usando y su elipse
        // mide 16 m justo detrás y ≈35,13 m en los bordes del abanico del Trasero.
        scanner.ConfigureCoverage(50f, 16f, 70f);

        Assert.AreEqual(50f, scanner.LateralRange, 1e-3f);
        Assert.AreEqual(16f, scanner.RearRange, 1e-3f);
        Assert.AreEqual(16f, scanner.CoverageRadius(180f), 1e-3f, "Justo atrás, la distancia corta");
        Assert.AreEqual(35.13f, scanner.CoverageRadius(110f), 0.2f, "Borde del abanico");
        Assert.AreEqual(35.13f, scanner.CoverageRadius(250f), 0.2f, "Borde opuesto");
        Assert.IsTrue(scanner.IsInCoverage(new Vector3(0f, 0f, -15f)), "Atrás a 15 m");
        Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -17f)), "Atrás más allá de 16 m");
        Assert.IsTrue(scanner.IsInCoverage(PointAt(110f, 30f)), "110° a 30 m");
        Assert.IsFalse(scanner.IsInCoverage(PointAt(110f, 40f)), "110° más allá de 35 m");
    }

    [Test]
    public void Scan_RearWindow_SweepsFiftySevenSamples_From110To250()
    {
        TerrainEdgeScan scan = scanner.Scan();

        Assert.AreEqual(57, scan.SampleCount, "La rejilla fina de la ventana trasera");
        Assert.AreEqual(110f, scan.GetAngle(0), 1e-3f, "El barrido empieza en 110°");
        Assert.AreEqual(250f, scan.GetAngle(56), 1e-3f, "El barrido termina en 250°");
        for (int i = 1; i < scan.SampleCount; i++)
        {
            Assert.AreEqual(2.5f, scan.GetAngle(i) - scan.GetAngle(i - 1), 1e-3f,
                "El paso angular del Trasero es 2.5°");
        }
    }

    [Test]
    public void TwoArgConfigureCoverage_KeepsTheFlatCircle_ForExistingCallers()
    {
        scanner.ConfigureCoverage(40f, 70f);

        Assert.AreEqual(40f, scanner.CoverageRadius(180f), 1e-3f);
        Assert.AreEqual(40f, scanner.CoverageRadius(110f), 1e-3f);
    }

    [Test]
    public void ThreeArgConfigureCoverage_AppliesTheLeftCurve()
    {
        scanner.ConfigureCoverage(50f, 16f, 70f);

        Assert.AreEqual(16f, scanner.CoverageRadius(180f), 1e-3f);
        Assert.Greater(scanner.CoverageRadius(110f), 16f);
    }

    /// <summary>Losa de suelo plano (coordenadas locales del vehículo) en todo el plano.</summary>
    private void AddFlatGround() => AddGround(-200f, 200f, -200f, 200f);

    [Test]
    public void Scan_ExposesFillRadius_PerSample()
    {
        // Suelo firme hasta 10 m detrás; más allá, barranco. Cobertura 125 m.
        scanner.ConfigureCoverage(125f, 70f);
        AddGround(-100f, 100f, -10f, 100f);
        TerrainEdgeScan scan = scanner.Scan();

        int rear = System.Linq.Enumerable.Range(0, scan.SampleCount)
            .First(i => Mathf.Approximately(scan.GetAngle(i), 180f));
        // Hay borde a 10 m: el relleno transitable llega hasta el borde.
        Assert.AreEqual(10f, scan.GetFillRadius(rear), 0.15f);
        Assert.IsTrue(scan.IsTransitableAt(rear));
        Assert.Greater(scan.FillSampleCount, 0);
    }

    [Test]
    public void Scan_FillRadius_IsCoverageRadius_WhenNoEdge()
    {
        scanner.ConfigureCoverage(125f, 70f);
        AddFlatGround();
        TerrainEdgeScan scan = scanner.Scan();

        int rear = System.Linq.Enumerable.Range(0, scan.SampleCount)
            .First(i => Mathf.Approximately(scan.GetAngle(i), 180f));
        // Sin borde: todo el alcance es transitable.
        Assert.AreEqual(125f, scan.GetFillRadius(rear), 0.15f);
        Assert.IsTrue(scan.IsTransitableAt(rear));
    }

    [Test]
    public void Scan_NonFirmFirstSample_IsNotTransitable()
    {
        // Hoyo justo detrás del vehículo: la primera muestra ya no es firme.
        scanner.ConfigureCoverage(125f, 70f);
        AddGround(-100f, -3f, -100f, 100f);   // izquierda
        AddGround(3f, 100f, -100f, 100f);     // derecha
        AddGround(-3f, 3f, 0f, 100f);         // frente (z>=0)
        // z<0 entre x[-3,3] queda sin suelo: no transitable justo detrás.
        TerrainEdgeScan scan = scanner.Scan();
        int rear = System.Linq.Enumerable.Range(0, scan.SampleCount)
            .First(i => Mathf.Approximately(scan.GetAngle(i), 180f));
        Assert.IsFalse(scan.IsTransitableAt(rear));
        Assert.AreEqual(0f, scan.GetFillRadius(rear), 1e-3f);
    }

    [Test]
    public void Scan_RockInCoverage_FillsUpToTheRock_AndIsFlaggedObstacle()
    {
        scanner.ConfigureCoverage(125f, 70f);
        AddFlatGround();
        // Roca a 20 m detrás del vehículo.
        var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rock.name = "Rock_Test";
        rock.transform.SetParent(groundRoot.transform, false);
        rock.transform.localPosition = new Vector3(0f, 0.5f, -20f);
        rock.transform.localScale = new Vector3(2f, 1f, 2f);
        rock.AddComponent<TerrainObstacle>();
        Physics.SyncTransforms();
        TerrainEdgeScan scan = scanner.Scan();

        int rear = System.Linq.Enumerable.Range(0, scan.SampleCount)
            .First(i => Mathf.Approximately(scan.GetAngle(i), 180f));
        Assert.IsTrue(scan.IsObstacleAt(rear), "El borde lo provoca la roca");
        Assert.IsTrue(scan.IsTransitableAt(rear), "Hay relleno hasta la roca: el rayo no desaparece");
        // La roca está centrada a 20 m y tiene 2 m de fondo: su cara cercana queda a 19 m. El sondeo
        // (paso de 0.5 m y 6 bisecciones) resuelve a ~0.008 m, así que 0.05 m de margen es holgado.
        Assert.AreEqual(19f, scan.GetEdgeDistance(rear), 0.05f,
            "El borde es la cara cercana de la roca");
        Assert.AreEqual(scan.GetEdgeDistance(rear), scan.GetFillRadius(rear), 1e-3f,
            "El relleno llega justo hasta el borde y se detiene ahí, como con un barranco");
        Assert.Less(scan.GetFillRadius(rear), scan.GetCoverageRadius(rear), "No alcanza el límite del área");
    }

    [Test]
    public void Scan_Pit_IsNotTransitable_AndFlaggedCliff()
    {
        scanner.ConfigureCoverage(125f, 70f);
        // Suelo con hoyo detrás (z<-10).
        AddGround(-100f, 100f, -10f, 100f);
        TerrainEdgeScan scan = scanner.Scan();
        int rear = System.Linq.Enumerable.Range(0, scan.SampleCount)
            .First(i => Mathf.Approximately(scan.GetAngle(i), 180f));
        // El borde es un barranco (no obstáculo); el relleno llega hasta el borde.
        Assert.AreEqual(TerrainKind.Cliff, scan.GetEdgeKind(rear));
        Assert.IsFalse(scan.IsObstacleAt(rear));
        Assert.Greater(scan.GetFillRadius(rear), 0f, "El relleno llega hasta el borde del barranco");
    }
}
