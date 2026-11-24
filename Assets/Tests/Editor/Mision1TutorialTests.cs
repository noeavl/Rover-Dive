// Assets/Tests/Editor/Mision1TutorialTests.cs
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-11 — Misión 1, tutorial meseta de camino único. Comprueba el mapa fijo (inicio, meta única,
/// planicie abierta con bordes irregulares, 5 rampas, 6 rocas + 3 paredes, 5 hoyos interiores,
/// 13 lecciones que cubren 3 sensores sin Derecho), que no haya amenazas, y con física simulada
/// que un piloto automático cruce el mapa de inicio a meta sin caer (Tareas 5 y 6).
/// </summary>
public class Mision1TutorialTests
{
    private const float EdgeProbe = 0.4f;

    // Ritmo de sesión: ver LevelTestDriver.EstimatedSessionSeconds.
    private const float MinSessionSeconds = 5f * 60f;
    private const float MaxSessionSeconds = 8f * 60f;

    private LevelLayout layout;

    [SetUp]
    public void SetUp()
    {
        layout = Mision1TutorialLayout.Create();
        TerrainRulesLoader.SetCurrent(TerrainRules.CreateDefault());
    }

    [TearDown]
    public void TearDown()
    {
        TerrainRulesLoader.SetCurrent(null);
        LevelSession.Reset();
    }

    // ================================================================= Escenario 1 — La meseta es una planicie abierta con bordes irregulares

    [Test]
    public void Scenario1_TheMapIsAnOpenPlateauWithIrregularBorders()
    {
        int floor = layout.ReachableFrom(layout.Start).Count;
        float ratio = floor / (float)(layout.Width * layout.Height);
        int maxLevel = 0;
        foreach (Vector2Int cell in layout.ReachableFrom(layout.Start))
            maxLevel = Mathf.Max(maxLevel, layout.LevelOf(cell));

        Assert.GreaterOrEqual(ratio, 0.40f, "Planicie abierta, no laberinto de pasillos");
        Assert.LessOrEqual(maxLevel, 3, "Desniveles bajos");
        Assert.AreEqual(floor, CountFloor(layout), "Todo el suelo está conectado");
        Assert.GreaterOrEqual(CountInteriorVoids(layout), 5, "Bordes y hoyos irregulares");
    }

    // ================================================================= Escenario 2 — Un solo camino: cada cruce de barranco es un embudo

    [Test]
    public void Scenario2_SinglePath_EveryChasmCrossingIsAFunnel()
    {
        Vector2Int goal = layout.Exits().First();
        List<Vector2Int> route = layout.FindRoute(layout.Start, goal);
        Assert.IsNotNull(route);
        Assert.AreEqual(1, layout.Exits().Count(), "Una sola meta");

        foreach (int row in new[] { 6, 12, 18, 24, 30 })
        {
            Vector2Int gap = route.First(c => c.y == row);
            Assert.IsTrue(layout.FindRoute(layout.Start, goal, new[] { gap }) == null,
                $"El paso {gap} es el único cruce de la fila {row}");
        }
    }

    // ================================================================= Escenario 3 — Obstáculos cubren los tres sensores y no hay Sensor Derecho

    [Test]
    public void Scenario3_ObstaclesCoverTheThreeSensors_AndNoRightSensor()
    {
        Assert.GreaterOrEqual(layout.Rocks.Count(r => r.kind == LevelRockKind.Boulder), 4);
        Assert.GreaterOrEqual(layout.Rocks.Count(r => r.kind == LevelRockKind.Wall), 2);
        Assert.GreaterOrEqual(CountInteriorVoids(layout), 5);
        Assert.AreEqual(5, layout.Ramps.Count);

        var sensors = layout.Lessons.Select(l => l.sensor).ToArray();
        Assert.Contains(SensorType.Frente, sensors);
        Assert.Contains(SensorType.Izquierdo, sensors);
        Assert.Contains(SensorType.Trasero, sensors);
        Assert.IsFalse(sensors.Contains(SensorType.Derecho), "El Sensor Derecho queda fuera (W-09)");
    }

    // ================================================================= Escenario 4 — No hay trampas (heredado, se mantiene)

    [Test]
    public void Scenario4_NoTraps_EveryReachableCellKeepsAWayOut()
    {
        // El vehículo no sube escalones: cualquier zona a la que se baja debe seguir teniendo salida.
        var exits = new HashSet<Vector2Int>(layout.Exits());
        foreach (Vector2Int cell in layout.ReachableFrom(layout.Start))
        {
            Assert.IsTrue(layout.ReachableFrom(cell).Overlaps(exits), $"La celda {cell} es una trampa sin salida");
        }
    }

    // ================================================================= Escenario 6 — Orden de aprendizaje: alterna sensores y cubre los tres

    [Test]
    public void Scenario6_LearningOrder_AlternatesSensorsAndCoversAllThree()
    {
        SensorType[] sensors = layout.Lessons.Select(l => l.sensor).ToArray();

        Assert.Contains(SensorType.Frente, sensors);
        Assert.Contains(SensorType.Izquierdo, sensors);
        Assert.Contains(SensorType.Trasero, sensors);
        for (int i = 1; i < sensors.Length; i++)
            Assert.AreNotEqual(sensors[i], sensors[i - 1],
                "Ningún sensor se repite como única respuesta consecutiva");
    }

    // ================================================================= Escenario 7 — El mapa es fijo y ajustable desde el JSON

    [Test]
    public void Scenario7_TheMapIsFixedAndAdjustableFromConfig()
    {
        LevelLayout again = Mision1TutorialLayout.Create();
        CollectionAssert.AreEqual(layout.Rows.ToArray(), again.Rows.ToArray());

        // El test de LevelLayoutConfigTests ya demuestra la edición sin recompilar;
        // aquí se comprueba que el layout sale del JSON y no de una constante C#.
        Assert.AreEqual(LevelLayoutLoader.LoadConfig().rows.Length, layout.Height);
    }

    // ================================================================= Prefab = mapa (se ejecuta en Tarea 6)

    [Test]
    public void Prefab_MatchesTheLayout()
    {
        LevelDefinition prefab = LoadPrefab();
        Transform root = prefab.transform;

        Assert.AreEqual(Mision1TutorialLayout.WorldOrigin, root.position, "El nivel vive lejos del suelo de pruebas");
        Assert.AreEqual(LevelGeometryBuilder.MergeFloorRects(layout).Count,
            root.Find(LevelGeometryBuilder.TerrainName).childCount, "Bloques de suelo");
        Assert.AreEqual(layout.Rocks.Count,
            root.Find(LevelGeometryBuilder.RocksName).GetComponentsInChildren<TerrainObstacle>().Length,
            "Cada roca es una roca obstructora (S4-05)");
        Assert.AreEqual(layout.Exits().Count(), prefab.Goals.Length, "Una meta por salida");
        Assert.AreEqual(layout.Lessons.Count, prefab.GetComponentsInChildren<LevelLessonMarker>().Length);
        Assert.IsNotNull(prefab.StartPoint);
        Assert.AreEqual(root.TransformPoint(layout.CellCenter(layout.Start)), prefab.StartPoint.position);
        Assert.AreEqual(Quaternion.identity, prefab.StartPoint.rotation, "Arranca mirando al norte");
    }

    // ================================================================= Escenarios 5 y 6 — Cruce constante en 5–8 min (se ejecutan en Tareas 5 y 6)

    [Test]
    public void Scenario4And6_AutopilotCrossesToEveryExit_WithoutFalling_InFiveToEightMinutes()
    {
        foreach (Vector2Int exit in layout.Exits())
        {
            LevelTestDriver.DriveResult result = LevelTestDriver.DriveRoute(layout, LoadPrefab(), exit);

            Assert.IsFalse(result.Destroyed, $"Salida {exit}: el vehículo cayó en {result.FinalCell}");
            Assert.IsTrue(result.ReachedGoal, $"Salida {exit}: no llegó a la meta (quedó en {result.FinalCell})");

            float session = LevelTestDriver.EstimatedSessionSeconds(result);
            Assert.GreaterOrEqual(session, MinSessionSeconds, $"Salida {exit}: sesión de {session:F0} s");
            Assert.LessOrEqual(session, MaxSessionSeconds, $"Salida {exit}: sesión de {session:F0} s");
            TestContext.WriteLine($"Salida {exit}: {result.RouteMeters:F0} m, conducción {result.DriveSeconds:F0} s, sesión estimada {session:F0} s");
        }
    }

    [Test]
    public void Scenario4_TheSameCrossingIsRepeatable()
    {
        Vector2Int exit = layout.Exits().First();

        LevelTestDriver.DriveResult first = LevelTestDriver.DriveRoute(layout, LoadPrefab(), exit);
        LevelTestDriver.DriveResult second = LevelTestDriver.DriveRoute(layout, LoadPrefab(), exit);

        Assert.IsTrue(first.ReachedGoal && second.ReachedGoal);
        Assert.AreEqual(first.DriveSeconds, second.DriveSeconds, 0.5f, "Mismo cruce, mismo resultado");
        Assert.AreEqual(first.FinalPosition.x, second.FinalPosition.x, 0.05f);
        Assert.AreEqual(first.FinalPosition.z, second.FinalPosition.z, 0.05f);
    }

    // ================================================================= Escenario 5 — Atmósfera

    [Test]
    public void Scenario5_AtmosphereUsesAnExistingLoop_AndNeverComesClose()
    {
        LevelAtmosphere atmosphere = LoadPrefab().GetComponentInChildren<LevelAtmosphere>();

        Assert.IsNotNull(atmosphere, "El nivel tiene atmósfera");
        Assert.IsNotNull(atmosphere.PresenceLoop, "Usa el loop de ambiente existente");
        Assert.AreEqual("ambient_1_loop", atmosphere.PresenceLoop.name);
        Assert.GreaterOrEqual(atmosphere.MinDistance, 40f, "La presencia siempre queda lejos");
        Assert.LessOrEqual(atmosphere.PeakVolume, 0.4f, "Se intuye, no es una señal clara");

        for (float a = 0f; a < 1f; a += 0.1f)
        {
            for (float d = 0f; d <= 1f; d += 0.25f)
            {
                Vector3 p = atmosphere.PresencePosition(Vector3.zero, a, d);
                float flat = new Vector2(p.x, p.z).magnitude;
                Assert.GreaterOrEqual(flat, atmosphere.MinDistance - 1e-3f);
                Assert.LessOrEqual(flat, atmosphere.MaxDistance + 1e-3f);
            }
        }

        Assert.AreEqual(0f, atmosphere.PresenceVolume(-1f));
        Assert.Greater(atmosphere.PresenceVolume(8f), 0f, "La presencia crece y se apaga");
        Assert.AreEqual(0f, atmosphere.PresenceVolume(1000f));
    }

    // ================================================================= Ayudas

    private static int CountFloor(LevelLayout layout)
    {
        int count = 0;
        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
                if (layout.IsFloor(new Vector2Int(x, y)))
                    count++;
        return count;
    }

    private static int CountInteriorVoids(LevelLayout layout)
    {
        int count = 0;
        for (int y = 1; y < layout.Height - 1; y++)
        {
            for (int x = 1; x < layout.Width - 1; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!layout.IsFloor(cell))
                {
                    bool surrounded = true;
                    foreach (Vector2Int d in LevelLayout.Neighbours(cell))
                    {
                        if (!layout.IsFloor(d))
                        {
                            surrounded = false;
                            break;
                        }
                    }
                    if (surrounded)
                        count++;
                }
            }
        }
        return count;
    }

    private static LevelDefinition LoadPrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<LevelDefinition>(Mision1TutorialBuilder.PrefabPath);
        Assert.IsNotNull(prefab, $"Falta el prefab {Mision1TutorialBuilder.PrefabPath} (Tools/Rover-Dive/Niveles)");
        return prefab;
    }

    private static GameObject CreateVehicle()
    {
        var vehicle = new GameObject("Vehicle_S5-11_Test");
        var box = vehicle.AddComponent<BoxCollider>();
        box.size = new Vector3(2.4f, 2f, 3.5f);
        box.center = new Vector3(0f, 1f, 0f);
        return vehicle;
    }
}