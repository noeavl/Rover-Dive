// Assets/Tests/Editor/Mision2PlanoTests.cs
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Misión 2 — planicie abierta del croquis del PM. Comprueba el mapa fijo de 16 × 33 celdas (inicio AF8,
/// meta A10 declarada, las 528 celdas de suelo —cero pozos y cero vacío interior—, 17 rocas y 12 paredes
/// enderezadas al eje dominante, nivel totalmente plano), que el mapa salga del JSON sin recompilar y, con
/// física simulada, que un piloto automático cruce de inicio a meta sin salirse del suelo firme.
/// </summary>
public class Mision2PlanoTests
{
    // Ritmo de sesión: ver LevelTestDriver.EstimatedSessionSeconds. Medición del autopiloto en la
    // planicie nueva: 564 m de ruta, 230 s de conducción y 441 s de sesión. La ventana es esa medición
    // ±20 % (353–529 s).
    private const float MinSessionSeconds = 5.9f * 60f;
    private const float MaxSessionSeconds = 8.8f * 60f;

    private LevelLayout layout;

    [SetUp]
    public void SetUp()
    {
        layout = Mision2PlanoLayout.Create();
        TerrainRulesLoader.SetCurrent(TerrainRules.CreateDefault());
    }

    [TearDown]
    public void TearDown()
    {
        TerrainRulesLoader.SetCurrent(null);
        LevelSession.Reset();
    }

    // ================================================================= Escenario 1 — La planicie es un rectángulo de suelo

    [Test]
    public void Scenario1_ThePlainIsAFullRectangle_WithNoInteriorVoids()
    {
        int floor = layout.ReachableFrom(layout.Start).Count;

        // Máscara aprobada del croquis (mascara-mision2.md): 16 × 33 celdas, las 528 de suelo. El
        // contorno es un rectángulo completo, así que el único vacío posible es el exterior.
        Assert.AreEqual(16, layout.Width, "16 columnas (1–16)");
        Assert.AreEqual(33, layout.Height, "33 filas (A–AG)");
        Assert.AreEqual(528, floor, "Las 528 celdas de suelo de la máscara");
        Assert.AreEqual(floor, CountFloor(layout), "Todo el suelo está conectado");
        Assert.AreEqual(0, CountInteriorVoids(layout), "El nivel no tiene hoyos interiores");
        Assert.AreEqual(0, MaxLevel(layout), "Nivel totalmente plano: todas las celdas al nivel 0");
        Assert.IsEmpty(layout.Ramps, "La planicie no tiene rampas ni escalones");
    }

    [Test]
    public void Scenario1_StartAndGoal_AreWhereTheSketchMarksThem()
    {
        // Rejilla del croquis: columnas 1–16 de oeste a este, filas A–AG de norte a sur. El JSON va de
        // sur a norte, así que AF es la fila 1 (32 − 31) y A la 32 (32 − 0).
        Assert.AreEqual(new Vector2Int(7, 1), layout.Start, "Inicio AF8");
        Assert.AreEqual(new Vector2Int(9, 32), layout.Goal.Value, "Fin A10");
        Assert.IsTrue(layout.IsFloor(layout.Start), "El inicio está sobre suelo");
        Assert.IsTrue(layout.IsFloor(layout.Goal.Value), "La meta está sobre suelo");
        Assert.AreEqual(1, layout.Exits().Count(), "Una sola meta");

        LevelLayoutConfig config = Mision2PlanoLayout.Config;
        Assert.AreEqual(33, config.rows.Length, "33 filas en el JSON");
        Assert.IsTrue(config.rows.All(r => r.Length == 16), "16 caracteres por fila");
        Assert.AreEqual('S', config.rows[1][7], "El inicio se marca con S en AF8");
        Assert.AreEqual(1, config.rows.Sum(r => r.Count(ch => ch == 'S')), "Un solo inicio");
        Assert.AreEqual(9, config.goalCol, "La meta se declara en la columna 10");
        Assert.AreEqual(32, config.goalRow, "La meta se declara en la fila A");
    }

    // ================================================================= Escenario 2 — Obstáculos repartidos, todos sobre suelo

    [Test]
    public void Scenario2_TheObstaclesAreTheOnesOfTheSketch_17RocksAnd12Walls()
    {
        LevelRock[] rocks = layout.Rocks.Where(r => r.kind != LevelRockKind.Wall).ToArray();
        LevelRock[] walls = layout.Rocks.Where(r => r.kind == LevelRockKind.Wall).ToArray();

        Assert.AreEqual(17, rocks.Length, "Las 17 rocas azules del croquis");
        Assert.AreEqual(12, CountWallRuns(walls), "Las 12 paredes naranjas del croquis");
        Assert.AreEqual(1, rocks.Count(r => r.kind == LevelRockKind.LaRoca),
            "Una sola La Roca: la mecánica de S4-07 sigue viva en el nivel");

        var cells = new HashSet<Vector2Int>();
        foreach (LevelRock rock in layout.Rocks)
        {
            var cell = new Vector2Int(rock.col, rock.row);
            Assert.IsTrue(layout.IsFloor(cell), $"{cell}: el obstáculo está sobre suelo");
            Assert.IsTrue(cell.x >= 0 && cell.x < layout.Width && cell.y >= 0 && cell.y < layout.Height,
                $"{cell}: dentro del mapa");
            Assert.IsTrue(cells.Add(cell), $"{cell}: dos obstáculos en la misma celda");
            Assert.AreNotEqual(layout.Start, cell, "Nada obstruye el inicio");
            Assert.AreNotEqual(layout.Goal.Value, cell, "Nada obstruye la meta");
            Assert.LessOrEqual(rock.size.x, layout.CellSize, $"{cell}: la roca cabe en su celda");
            Assert.LessOrEqual(rock.size.z, layout.CellSize, $"{cell}: la roca cabe en su celda");
        }

        Assert.LessOrEqual(cells.Count / (float)CountFloor(layout), 0.2f, "Obstáculos dispersos, no un muro");
    }

    [Test]
    public void Scenario2_EveryWall_IsAStraightRunOfWholeCells()
    {
        LevelRock[] walls = layout.Rocks.Where(r => r.kind == LevelRockKind.Wall).ToArray();
        List<List<Vector2Int>> runs = WallRuns(walls);

        Assert.AreEqual(12, runs.Count, "12 paredes, cada una enderezada a una sola línea");
        foreach (List<Vector2Int> run in runs)
        {
            Assert.GreaterOrEqual(run.Count, 2, "Una pared ocupa al menos dos celdas");
            bool sameRow = run.All(c => c.y == run[0].y);
            bool sameCol = run.All(c => c.x == run[0].x);
            Assert.IsTrue(sameRow || sameCol, $"La pared {run[0]} no quedó en un solo eje");
            for (int i = 1; i < run.Count; i++)
            {
                int step = Mathf.Abs(run[i].x - run[i - 1].x) + Mathf.Abs(run[i].y - run[i - 1].y);
                Assert.AreEqual(1, step, $"La pared {run[0]} tiene un hueco en {run[i]}");
            }
        }
    }

    // ================================================================= Escenario 3 — La meta se alcanza por cualquier ruta

    [Test]
    public void Scenario3_NoTraps_EveryFloorCellKeepsAWayToTheGoal()
    {
        Vector2Int goal = layout.Exits().Single();
        List<Vector2Int> route = layout.FindRoute(layout.Start, goal);

        Assert.IsNotNull(route, $"Hay ruta de {layout.Start} a {goal}");
        Assert.Greater(route.Count, 25, "El cruce recorre la planicie de sur a norte");
        Assert.AreEqual(goal, route[route.Count - 1], "La ruta termina en la meta");
        Assert.AreEqual(CountFloor(layout), layout.ReachableFrom(layout.Start).Count,
            "Todo el suelo (sin contar obstáculos) es alcanzable");

        foreach (Vector2Int cell in route)
        {
            Assert.IsFalse(layout.RocksIn(cell).Any(r => r.BlocksCellCenter), $"{cell}: la ruta no cruza un obstáculo");
        }
    }

    // ================================================================= Escenario 4 — La Roca conservada

    [Test]
    public void Scenario4_LaRoca_IsStillOneObstacleInsideTheMonsterArea()
    {
        LevelRock laRoca = layout.Rocks.Single(r => r.kind == LevelRockKind.LaRoca);
        var cell = new Vector2Int(laRoca.col, laRoca.row);

        Assert.IsTrue(layout.IsFloor(cell), "La Roca está sobre suelo");
        Assert.IsTrue(layout.ReachableFrom(layout.Start).Contains(cell), "Plantada en terreno alcanzable");

        // El monstruo calibra en el centro de la planicie: la roca debe caer dentro de su Área de 120 m.
        Vector3 spot = MonsterBuilder.Mission2CalibrationPosition() - Mision2PlanoLayout.WorldOrigin;
        Vector3 rock = layout.CellCenter(cell);
        float distance = new Vector2(spot.x - rock.x, spot.z - rock.z).magnitude;
        Assert.Less(distance, AttractionConfig.CreateLaRocaDefault().areaRadius,
            "La Roca queda dentro del Área que percibe el monstruo");
    }

    // ================================================================= Prefab = mapa

    [Test]
    public void Prefab_MatchesTheLayout()
    {
        LevelDefinition prefab = LoadPrefab();
        Transform root = prefab.transform;

        Assert.AreEqual(Mision2PlanoLayout.WorldOrigin, root.position, "El nivel vive lejos del suelo de pruebas");
        Assert.AreEqual(LevelGeometryBuilder.MergeFloorRects(layout).Count,
            root.Find(LevelGeometryBuilder.TerrainName).childCount, "Bloques de suelo");
        Assert.AreEqual(layout.Rocks.Count,
            root.Find(LevelGeometryBuilder.RocksName).GetComponentsInChildren<TerrainObstacle>().Length,
            "Cada roca y cada pared es un obstáculo (S4-05)");
        Assert.AreEqual(layout.Exits().Count(), prefab.Goals.Length, "Una meta por salida");
        Assert.IsNotNull(prefab.StartPoint);
        Assert.AreEqual(root.TransformPoint(layout.CellCenter(layout.Start)), prefab.StartPoint.position);
        Assert.AreEqual(Quaternion.identity, prefab.StartPoint.rotation, "Arranca mirando al norte");
        Assert.AreEqual(root.TransformPoint(layout.CellCenter(layout.Goal.Value)),
            prefab.Goals[0].transform.position, "La meta del prefab es A10");
    }

    // ================================================================= Escenario 5 — Cruce constante en la ventana de sesión

    [Test]
    public void Scenario5_AutopilotReachesTheGoal_WithoutFalling_InTheSessionWindow()
    {
        Vector2Int exit = layout.Exits().Single();
        LevelTestDriver.DriveResult result = LevelTestDriver.DriveRoute(
            layout, LoadPrefab(), exit, LevelTestDriver.FindSmoothRoute(layout, layout.Start, exit));

        Assert.IsFalse(result.LeftFirmGround, $"El vehículo salió del suelo firme en {result.FinalCell}");
        Assert.IsTrue(result.ReachedGoal,
            $"No llegó a la meta (quedó en {result.FinalCell}, waypoint {result.FinalWaypointIndex} hacia {result.FinalTarget})");

        float session = LevelTestDriver.EstimatedSessionSeconds(result);
        Assert.That(session, Is.InRange(MinSessionSeconds, MaxSessionSeconds), $"Sesión de {session:F0} s");
        TestContext.WriteLine(
            $"{result.RouteMeters:F0} m, conducción {result.DriveSeconds:F0} s, sesión estimada {session:F0} s");
    }

    // ================================================================= Escenario 6 — Mapa ajustable desde la configuración

    [Test]
    public void Scenario6_TheMapIsAdjustedFromItsJson_WithoutRecompiling()
    {
        string source = LevelLayoutLoader.GetConfigJsonPath("Mision2_Plano.json", null);
        Assert.IsTrue(File.Exists(source), "El mapa vive en StreamingAssets/Config/Levels");

        string dir = Path.Combine(Path.GetTempPath(), "rover-m2-" + Path.GetRandomFileName());
        Directory.CreateDirectory(dir);
        try
        {
            LevelLayoutConfig config = JsonUtility.FromJson<LevelLayoutConfig>(File.ReadAllText(source));
            config.cellSize = 20f;
            config.rows = config.rows.Take(config.rows.Length - 1).Select(r => r + "0").ToArray();
            config.goalRow = config.rows.Length - 1;
            config.rocks = config.rocks.Where(r => r.kind == LevelRockKind.LaRoca).ToArray();
            File.WriteAllText(Path.Combine(dir, "Mision2_Plano.json"), JsonUtility.ToJson(config));

            LevelLayout edited = LevelLayoutLoader.LoadMision2(dir);
            Assert.AreEqual(20f, edited.CellSize, "Dimensión de celda ajustable");
            Assert.AreEqual(layout.Width + 1, edited.Width, "Ancho ajustable");
            Assert.AreEqual(layout.Height - 1, edited.Height, "Alto ajustable");
            Assert.AreEqual(1, edited.Rocks.Count, "Obstáculos ajustables");
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    // ================================================================= Ayudas

    private static LevelDefinition LoadPrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<LevelDefinition>(Mision2PlanoBuilder.PrefabPath);
        Assert.IsNotNull(prefab, $"Falta el prefab {Mision2PlanoBuilder.PrefabPath} (Tools/Rover-Dive/Niveles)");
        return prefab;
    }

    private static int MaxLevel(LevelLayout map) =>
        map.ReachableFrom(map.Start).Max(cell => map.LevelOf(cell));

    private static int CountFloor(LevelLayout map)
    {
        int count = 0;
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
                if (map.IsFloor(new Vector2Int(x, y)))
                    count++;
        return count;
    }

    private static int CountInteriorVoids(LevelLayout map)
    {
        int count = 0;
        for (int y = 1; y < map.Height - 1; y++)
        {
            for (int x = 1; x < map.Width - 1; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!map.IsFloor(cell) && LevelLayout.Neighbours(cell).All(map.IsFloor))
                {
                    count++;
                }
            }
        }

        return count;
    }

    /// <summary>Paredes contiguas: cada tramo recto es una pared de las 12 del croquis.</summary>
    private static List<List<Vector2Int>> WallRuns(IEnumerable<LevelRock> walls)
    {
        var pending = new HashSet<Vector2Int>(walls.Select(w => new Vector2Int(w.col, w.row)));
        var runs = new List<List<Vector2Int>>();
        while (pending.Count > 0)
        {
            Vector2Int start = pending.First();
            var run = new List<Vector2Int>();
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);
            pending.Remove(start);
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                run.Add(cell);
                foreach (Vector2Int next in LevelLayout.Neighbours(cell))
                {
                    if (pending.Remove(next))
                    {
                        queue.Enqueue(next);
                    }
                }
            }

            run.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            runs.Add(run);
        }

        return runs;
    }

    private static int CountWallRuns(IEnumerable<LevelRock> walls) => WallRuns(walls).Count;
}