// Assets/Tests/Editor/EdgeContourTests.cs
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S6-11 — La línea amarilla del borde que tocó el rayo. El ejemplo del PM: verde es el abanico de
/// cobertura (lo que el sensor alcanza); amarillo, el punto donde el rayo chocó. Donde el rayo llegó
/// al alcance sin chocar no hay amarillo. El arnés de suelo es el mismo que el de las pantallas de
/// sensores: losa sintética más escáner real, con el vehículo aislado en x = 300 m.
/// </summary>
public class EdgeContourTests
{
    // Aislado de los demás arneses (x = 300, 400): el escaneo de este archivo no debe verse afectado
    // por colisionadores que otras fixtures dejen en la escena al correr la suite completa.
    private static readonly Vector3 VehiclePosition = new Vector3(8000f, 0f, 0f);
    private static readonly Color ContourYellow = new Color(1f, 0.8f, 0.2f);
    private const float Scale = 0.0042f;
    private static readonly Rect Bounds = new Rect(-0.5f, -0.5f, 1f, 1f);

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private LateralTerrainScanner scanner;
    private SensorScreen leftScreen;
    private LeftSensorMinigame minigame;
    private LeftSensorScreenView view;
    private GameObject groundRoot;
    private GameObject barRoot;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "EdgeContourTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_S6-11_Test");
        vehicleGO.transform.position = VehiclePosition;
        var body = vehicleGO.AddComponent<BoxCollider>();
        body.size = new Vector3(2.4f, 2f, 3.5f);
        body.center = new Vector3(0f, 1f, 0f);
        scanner = vehicleGO.AddComponent<LateralTerrainScanner>();
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        var seat = new GameObject("PlayerSeat");
        seat.transform.SetParent(vehicleGO.transform, false);
        seat.transform.localPosition = new Vector3(0f, 1f, 0f);

        SensorScreen[] screens = ProvisionalSensorScreens.Build(seat.transform, sensors);
        leftScreen = screens.First(screen => screen.SensorType == SensorType.Izquierdo);
        minigame = leftScreen.GetComponent<LeftSensorMinigame>();
        view = leftScreen.GetComponent<LeftSensorScreenView>();
        minigame.SetRandomSeed(1234);

        groundRoot = new GameObject("Ground_S6-11_Test");
        groundRoot.transform.SetPositionAndRotation(VehiclePosition, Quaternion.identity);
        barRoot = new GameObject("EdgeContourBars_S6-11_Test");
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        if (barRoot != null) Object.DestroyImmediate(barRoot);
        if (groundRoot != null) Object.DestroyImmediate(groundRoot);
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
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

    private void AddFlatGround() => AddGround(-100f, 100f, -100f, 100f);

    /// <summary>Barranco a la izquierda: el suelo firme termina en x = -10 m.</summary>
    private void AddLeftCliff() => AddGround(-10f, 100f, -100f, 100f);

    /// <summary>Meseta estrecha: suelo firme solo entre x = -10 y x = 10.</summary>
    private void AddNarrowPlatform() => AddGround(-10f, 10f, -100f, 100f);

    private Vector2 Point(int index) => minigame.GetPointPosition(index);

    /// <summary>Enfoca la pantalla y resuelve el patrón (0-4-8); con ello arranca el escaneo del sensor.</summary>
    private void StartScan()
    {
        leftScreen.BeginFocus();
        minigame.Pattern.SetTargets(0, 4, 8);
        minigame.PointerDown(Point(0));
        minigame.PointerMove(Point(4));
        Assert.AreEqual(PatternStrokeOutcome.Solved, minigame.PointerMove(Point(8)), "El patrón debe resolverse");
        view.Refresh();
    }

    /// <summary>Barras de contorno vacías, en su propia raíz para no depender de la vista.</summary>
    private Transform[] CreateBars(int count)
    {
        var bars = new Transform[count];
        for (int i = 0; i < count; i++)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "EdgeContourBar_" + i;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(barRoot.transform, false);
            go.gameObject.SetActive(false);
            bars[i] = go.transform;
        }

        return bars;
    }

    /// <summary>Barras de contorno reales de la vista del Izquierdo (las que crea el panel provisional).</summary>
    private Transform[] ViewContourBars()
    {
        return view.MapRoot
            .GetComponentsInChildren<Transform>(true)
            .Where(t => t.name.StartsWith("Contour_"))
            .OrderBy(t => int.Parse(t.name.Substring("Contour_".Length)))
            .ToArray();
    }

    /// <summary>Extremos (m de panel) de una barra ya colocada.</summary>
    private static void Endpoints(Transform bar, out Vector2 from, out Vector2 to)
    {
        Vector3 center = bar.localPosition;
        Vector3 axis = bar.localRotation * Vector3.right * (bar.localScale.x * 0.5f);
        from = new Vector2(center.x - axis.x, center.y - axis.y);
        to = new Vector2(center.x + axis.x, center.y + axis.y);
    }

    /// <summary>Distancia de <paramref name="p"/> al segmento <paramref name="a"/>-<paramref name="b"/>.</summary>
    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSq = ab.sqrMagnitude;
        if (lengthSq < 1e-9f)
        {
            return Vector2.Distance(p, a);
        }

        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSq);
        return Vector2.Distance(p, a + ab * t);
    }

    // ── La regla: amarillo solo donde el rayo chocó ────────────────────────

    [Test]
    public void Contour_IsDrawnOnlyWhereBothSamplesHit()
    {
        // Barranco de un solo lado: solo los pares con borde en AMBOS extremos llevan barra; en la
        // mitad sin borde (el rayo llegó al alcance) no hay ninguna.
        AddLeftCliff();
        TerrainEdgeScan scan = scanner.Scan();
        Transform[] bars = CreateBars(scan.SampleCount);

        SensorMapView.DrawEdgeContour(scan, bars, Vector2.zero, Scale, Bounds);

        int expected = 0;
        for (int i = 0; i + 1 < scan.SampleCount; i++)
        {
            bool hitsBoth = scan.HasEdgeAt(i) && scan.HasEdgeAt(i + 1) && scan.IsContiguousWith(i, i + 1);
            Assert.AreEqual(hitsBoth, bars[i].gameObject.activeSelf,
                "La barra " + i + " solo se enciende donde el rayo chocó en los dos extremos");
            if (hitsBoth)
            {
                expected++;
            }
        }

        Assert.Greater(expected, 0, "El barranco sí deja línea amarilla");
        Assert.AreEqual(expected, SensorMapView.CountActive(bars));
    }

    [Test]
    public void Contour_UsesTheHitPoint_NotTheCoverage()
    {
        // El trazo cae sobre el punto REAL del choque (GetEdgePoint), no sobre el borde del abanico
        // de cobertura (GetCoveragePoint): el extremo queda por dentro del relleno verde.
        AddLeftCliff();
        TerrainEdgeScan scan = scanner.Scan();
        Transform[] bars = CreateBars(scan.SampleCount);

        SensorMapView.DrawEdgeContour(scan, bars, Vector2.zero, Scale, Bounds);

        int first = Enumerable.Range(0, scan.SampleCount - 1)
            .First(i => scan.HasEdgeAt(i) && scan.HasEdgeAt(i + 1) && scan.IsContiguousWith(i, i + 1));
        Assert.IsTrue(bars[first].gameObject.activeSelf);

        Vector2 hitA = SensorMapView.MapPoint(Vector2.zero, Scale, scan.GetEdgePoint(first));
        Vector2 hitB = SensorMapView.MapPoint(Vector2.zero, Scale, scan.GetEdgePoint(first + 1));
        Endpoints(bars[first], out Vector2 barA, out Vector2 barB);

        Assert.Less(DistanceToSegment(hitA, barA, barB), 1e-3f, "El extremo sigue el punto real del choque");
        Assert.Less(DistanceToSegment(hitB, barA, barB), 1e-3f);

        // Y el choque está por dentro del abanico: por eso no coincide con la cobertura.
        Assert.Less(scan.GetEdgeDistance(first), scan.GetCoverageRadius(first),
            "El punto del choque queda por dentro del abanico verde");
        Vector2 coverage = SensorMapView.MapPoint(Vector2.zero, Scale, scan.GetCoveragePoint(first));
        Assert.Greater(Vector2.Distance(hitA, coverage), 0.01f,
            "El trazo no se pega al borde de la cobertura");
    }

    [Test]
    public void Contour_IsCutBetweenTheLeftWindows()
    {
        // El Izquierdo barre dos ventanas laterales. Con borde en las dos, la línea no debe tender una
        // cuerda por el hueco del frente/abanico trasero (el par que salta de 110° a 250°).
        AddNarrowPlatform();
        TerrainEdgeScan scan = scanner.Scan();
        Transform[] bars = CreateBars(scan.SampleCount);

        SensorMapView.DrawEdgeContour(scan, bars, Vector2.zero, Scale, Bounds);

        Assert.IsTrue(scan.HasEdgeAt(0) && scan.HasEdgeAt(scan.SampleCount - 1),
            "Las dos mitades tienen borde: sin el corte, se unirían");

        int jump = Enumerable.Range(0, scan.SampleCount - 1).First(i => !scan.IsContiguousWith(i, i + 1));
        Assert.IsFalse(bars[jump].gameObject.activeSelf, "La línea se corta entre las dos mitades");

        // Todos los pares vecinos con borde en ambos extremos sí se dibujan: ninguna muestra con borde
        // se queda sin su trazo dentro de su ventana.
        int expected = Enumerable.Range(0, scan.SampleCount - 1)
            .Count(i => scan.HasEdgeAt(i) && scan.HasEdgeAt(i + 1) && scan.IsContiguousWith(i, i + 1));
        Assert.AreEqual(expected, SensorMapView.CountActive(bars));
        Assert.AreEqual(scan.SampleCount - 2, expected, "Dos ventanas de 17 muestras: 16 tramos cada una");
    }

    [Test]
    public void Contour_IsYellow()
    {
        // Las barras del contorno del Izquierdo son amarillas: es el color compartido del borde que
        // tocó el rayo (verde es el abanico; amarillo, el choque).
        AddLeftCliff();
        StartScan();

        Transform[] bars = ViewContourBars();
        Assert.Greater(bars.Length, 0, "El panel del Izquierdo tiene sus barras de contorno");

        Transform active = bars.FirstOrDefault(bar => bar != null && bar.gameObject.activeSelf);
        Assert.IsNotNull(active, "Con un barranco queda al menos una barra amarilla encendida");

        Renderer renderer = active.GetComponent<Renderer>();
        Assert.IsNotNull(renderer, "La barra necesita su renderer");
        Color color = renderer.sharedMaterial.HasProperty("_BaseColor")
            ? renderer.sharedMaterial.GetColor("_BaseColor")
            : renderer.sharedMaterial.color;

        Assert.AreEqual(ContourYellow.r, color.r, 1e-3f, "Amarillo");
        Assert.AreEqual(ContourYellow.g, color.g, 1e-3f, "Amarillo");
        Assert.AreEqual(ContourYellow.b, color.b, 1e-3f, "Amarillo");
    }

    [Test]
    public void Contour_HidesWithTheMap()
    {
        // La línea es parte del mapa: apagado el mapa (sin foco), la cuenta vuelve a 0.
        AddLeftCliff();
        StartScan();
        Assert.Greater(view.VisibleContourSegmentCount, 0, "Encendido el mapa, la línea del borde se ve");

        leftScreen.EndFocus();
        view.Refresh();

        Assert.IsFalse(view.IsMapVisible);
        Assert.AreEqual(0, view.VisibleContourSegmentCount, "Apagado el mapa, la línea también se apaga");
    }
}
