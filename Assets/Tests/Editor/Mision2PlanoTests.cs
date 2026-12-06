// Assets/Tests/Editor/Mision2PlanoTests.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Misión 2 — planicie abierta del croquis del PM. Comprueba el mapa fijo de 16 × 33 celdas (inicio AF8,
/// meta A10 declarada, las 528 celdas de suelo —cero pozos y cero vacío interior—, 19 rocas: las 17 del
/// croquis más las 2 que cortan la recta inicio→meta, nivel totalmente plano), que el mapa salga del JSON sin
/// recompilar y, con física simulada, que un piloto automático cruce de inicio a meta sin salirse del suelo firme.
/// </summary>
public class Mision2PlanoTests
{
    // Ritmo de sesión: ver LevelTestDriver.EstimatedSessionSeconds. Medición del autopiloto en la
    // planicie nueva sin paredes: 299.8 s de sesión. La ventana es esa medición ±20 % (240–360 s).
    private const float MinSessionSeconds = 4.0f * 60f;
    private const float MaxSessionSeconds = 6.0f * 60f;

    /// <summary>Margen (m) a cada lado del filo de la celda para sondear el terreno de un borde.</summary>
    private const float EdgeProbe = 0.4f;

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
    public void Scenario2_TheObstaclesAreThe19RocksOfTheSketch()
    {
        LevelRock[] rocks = layout.Rocks.Where(r => r.kind != LevelRockKind.Wall).ToArray();
        LevelRock[] walls = layout.Rocks.Where(r => r.kind == LevelRockKind.Wall).ToArray();

        Assert.AreEqual(19, rocks.Length, "Las 17 rocas del croquis más las 2 que cortan la recta");
        Assert.IsEmpty(walls, "Sin paredes: el Nivel 2 ya no tiene paredes");
        Assert.AreEqual(19, rocks.Count(r => r.kind == LevelRockKind.LaRoca),
            "Las 19 rocas: la mecánica de S4-07 sigue viva en el nivel");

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

        // Celdas exactas de la lectura aprobada (rejilla-lectura.md, sección Misión 2). Los conteos no bastan:
        // una roca intercambiada por otra del mismo tipo seguiría sumando 19 y movería el trazado del jugador.
        // En el croquis la fila va de A (norte) a AG; en el JSON, desde el sur, y la columna desde 0.
        CollectionAssert.AreEquivalent(
            SketchRocks.Select(SketchCell).ToList(),
            rocks.Select(r => new Vector2Int(r.col, r.row)).ToList(),
            "Las 19 rocas en las celdas aprobadas (K8 es la Roca original)");
    }

    [Test]
    public void Scenario2_TheTwelveWallRunsOfTheSketchAreGone()
    {
        LevelRock[] walls = layout.Rocks.Where(r => r.kind == LevelRockKind.Wall).ToArray();
        Assert.IsEmpty(WallRuns(walls), "Ningún tramo de pared sobrevive en el nivel");

        // El croquis del PM (rejilla-lectura.md) sigue siendo la referencia: sus celdas de pared quedaron sin pared.
        foreach (Vector2Int cell in SketchWallRuns.SelectMany(run => run.Select(SketchCell)))
        {
            Assert.IsFalse(layout.RocksIn(cell).Any(r => r.kind == LevelRockKind.Wall),
                $"{cell}: la pared del croquis ya no está");
        }
    }

    // ================================================================= Escenario 2c — Tamaños acordados

    [Test]
    public void Scenario2c_EveryRockHasTheSameSizeAndOnlyOneIsTheOriginal()
    {
        // Petición del PM: todas las rocas del nivel quedan del mismo tamaño que la más grande (La Roca original,
        // 5.0 × 3.0 × 5.0 escalada un 50 %). Como el tamaño ya no la distingue, se marca en los datos.
        foreach (LevelRock rock in layout.Rocks)
        {
            Assert.AreEqual(7.5f, rock.size.x, 1e-4f, $"{rock.col},{rock.row}: ancho");
            Assert.AreEqual(4.5f, rock.size.y, 1e-4f, $"{rock.col},{rock.row}: alto");
            Assert.AreEqual(7.5f, rock.size.z, 1e-4f, $"{rock.col},{rock.row}: fondo");
        }

        LevelRock[] originales = layout.Rocks.Where(r => r.original).ToArray();
        Assert.AreEqual(1, originales.Length, "Una sola roca marcada como La Roca original");
        var celda = new Vector2Int(originales[0].col, originales[0].row);
        Assert.AreEqual(new Vector2Int(7, 22), celda, "La Roca original sigue en K8");
        Assert.AreEqual(celda, Mision2PlanoLayout.LaRocaCell, "La marcada es la que el código usa como La Roca");
    }

    // ================================================================= Escenario 2b — La recta inicio→meta no está libre

    [Test]
    public void Scenario2b_TheStraightLineFromStartToTheGoalIsBlockedByAtLeastTwoRocks()
    {
        // Petición del PM: del inicio a la meta no se puede conducir en línea recta. Se recorren las celdas que
        // corta la recta exacta y se exige que al menos dos de ellas tengan una roca plantada en el centro.
        Vector2Int from = layout.Start;
        Vector2Int to = layout.Goal.Value;
        var crossed = new List<Vector2Int>();
        int steps = Mathf.Max(Mathf.Abs(to.x - from.x), Mathf.Abs(to.y - from.y));
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            var cell = new Vector2Int(
                Mathf.RoundToInt(Mathf.Lerp(from.x, to.x, t)),
                Mathf.RoundToInt(Mathf.Lerp(from.y, to.y, t)));
            if (!crossed.Contains(cell) && layout.RocksIn(cell).Any(r => r.BlocksCellCenter))
            {
                crossed.Add(cell);
            }
        }

        Assert.GreaterOrEqual(crossed.Count, 2,
            $"La recta {from}→{to} cruza al menos dos rocas; cruza {crossed.Count}: {string.Join(", ", crossed)}");
    }

    // ================================================================= Escenario 3 — La meta se alcanza por cualquier ruta

    // Con una sola meta ya no aplica «varias salidas», pero «varios caminos hacia la meta» sigue vivo:
    // Mision2PlanoLayout promete «la ruta que el jugador elija» y el nivel no tiene un único camino obligado.
    // Esta prueba cubre eso —que haya más de una ruta hasta la meta—, no que haya varias salidas.

    [Test]
    public void Scenario3_NoSingleRouteIsMandatory_ThereAreDisjointWaysToTheGoal()
    {
        Vector2Int goal = layout.Exits().Single();
        List<Vector2Int> first = layout.FindRoute(layout.Start, goal);
        Assert.IsNotNull(first, $"Ruta de {layout.Start} a {goal}");

        // Sin ninguna celda intermedia de la primera ruta sigue habiendo otra ruta completa a la misma meta.
        var blocked = new HashSet<Vector2Int>(first.Skip(1).Take(first.Count - 2));
        List<Vector2Int> second = layout.FindRoute(layout.Start, goal, blocked);
        Assert.IsNotNull(second, $"Segunda ruta a {goal}, sin compartir celdas intermedias con la primera");
        Assert.LessOrEqual(second.Count, first.Count * 1.3f, $"{goal}: la ruta alterna no es un rodeo enorme");
    }

    [Test]
    public void Scenario3_ThereAreMultipleRoutesStartingInDifferentDirections()
    {
        Vector2Int goal = layout.Exits().Single();
        List<Vector2Int> west = layout.FindRoute(layout.Start, goal, ColumnsAtOrAbove(layout.Start.x));
        List<Vector2Int> east = layout.FindRoute(layout.Start, goal, ColumnsAtOrBelow(layout.Start.x));
        Assert.IsNotNull(west, $"Ruta por el oeste hasta {goal}");
        Assert.IsNotNull(east, $"Ruta por el este hasta {goal}");
        Assert.AreNotEqual(west[1].x, east[1].x, "Salen del inicio en direcciones distintas");
    }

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

    [Test]
    public void Scenario3_TheMapIsFixed_AndEveryFloorCellReachesTheGoal()
    {
        LevelLayout again = Mision2PlanoLayout.Create();
        CollectionAssert.AreEqual(layout.Rows.ToArray(), again.Rows.ToArray(), "Idéntico en cada partida");

        Vector2Int goal = layout.Exits().Single();
        Assert.AreEqual(0, layout.LevelOf(layout.Start), "El inicio está al nivel 0");

        HashSet<Vector2Int> reachable = layout.ReachableFrom(layout.Start);
        Assert.AreEqual(CountFloor(layout), reachable.Count, "Todo el suelo es alcanzable");
        Assert.IsTrue(reachable.Contains(goal), "La meta es alcanzable desde el inicio");

        // Celda a celda: ninguna celda de suelo es una trampa sin salida — desde todas se llega a la meta.
        foreach (Vector2Int cell in reachable)
        {
            Assert.IsTrue(layout.ReachableFrom(cell).Contains(goal), $"La celda {cell} es una trampa sin salida");
        }
    }

    // ================================================================= Escenario 4 — La Roca conservada

    [Test]
    public void Scenario4_LaRoca_IsStillOneObstacleInsideTheMonsterArea()
    {
        LevelRock[] laRocas = layout.Rocks.Where(r => r.kind == LevelRockKind.LaRoca).ToArray();
        Assert.AreEqual(19, laRocas.Length, "Las 19 rocas: la mecánica de S4-07 sigue viva en el nivel");

        foreach (LevelRock laRoca in laRocas)
        {
            var cell = new Vector2Int(laRoca.col, laRoca.row);
            Assert.IsTrue(layout.IsFloor(cell), $"{cell}: La Roca está sobre suelo");
            Assert.IsTrue(layout.ReachableFrom(layout.Start).Contains(cell), $"{cell}: Plantada en terreno alcanzable");
        }

        // El monstruo calibra en el centro de la planicie: la Roca original (la marcada en los datos) queda dentro
        // de su Área de 120 m.
        Vector3 spot = MonsterBuilder.Mission2CalibrationPosition() - Mision2PlanoLayout.WorldOrigin;
        LevelRock[] originales = laRocas.Where(r => r.original).ToArray();
        Assert.AreEqual(1, originales.Length, "Una sola roca marcada como La Roca original");
        LevelRock original = originales[0];
        Vector3 rock = layout.CellCenter(new Vector2Int(original.col, original.row));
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

    [Test]
    public void TheMonsterSpawnsInItsHuntingZone_NotOutsideTheMap()
    {
        // El nivel declaraba el nacimiento 40 m al sur del mapa (z = −40): al arrancar, MonsterController lo
        // detectaba fuera y lo reubicaba en el borde, justo detrás del jugador. Debe nacer en su zona de caza.
        LevelDefinition prefab = LoadPrefab();
        LevelLayout map = Mision2PlanoLayout.Create();
        Vector3 spawn = prefab.MonsterSpawnLocal;
        Vector3 hunting = map.CellCenter(MonsterBuilder.CalibrationCell);

        Assert.AreEqual(hunting.x, spawn.x, 1e-3f, $"Columna de la zona de caza (centro {hunting})");
        Assert.AreEqual(hunting.z, spawn.z, 1e-3f,
            $"El monstruo nace en su zona de caza (centro {hunting}), no fuera del mapa; hoy nace en {spawn}");

        var cell = new Vector2Int(Mathf.FloorToInt(spawn.x / map.CellSize), Mathf.FloorToInt(spawn.z / map.CellSize));
        Assert.IsTrue(map.IsFloor(cell), $"El nacimiento cae sobre suelo del mapa: {cell}");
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

    // ================================================================= Escenario 7 — El terreno coincide con la línea del mapa

    [Test]
    public void Scenario7_EveryCliffSide_IsWhereTheTerrainSays()
    {
        LevelDefinition level = Object.Instantiate(LoadPrefab());
        GameObject vehicle = LevelTestDriver.CreateVehicle();
        var lateral = vehicle.AddComponent<LateralTerrainScanner>();
        try
        {
            int checkedSides = 0;
            foreach (Vector2Int cell in layout.ReachableFrom(layout.Start))
            {
                foreach (Vector2Int next in LevelLayout.Neighbours(cell))
                {
                    LevelEdge edge = layout.EdgeBetween(cell, next);
                    if (edge != LevelEdge.Cliff && edge != LevelEdge.StepDown)
                    {
                        continue;
                    }

                    Vector2Int d = next - cell;
                    float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg - 90f;
                    vehicle.transform.SetPositionAndRotation(
                        level.transform.TransformPoint(layout.CellCenter(cell)),
                        Quaternion.Euler(0f, yaw, 0f));
                    Physics.SyncTransforms();

                    float half = layout.CellSize * 0.5f;
                    Assert.AreEqual(TerrainKind.Firm, TerrainGround.Classify(vehicle.transform, half - EdgeProbe, 0f, ~0),
                        $"{cell}→{next}: antes del borde hay suelo");
                    Assert.AreEqual(edge == LevelEdge.Cliff ? TerrainKind.Cliff : TerrainKind.Firm,
                        TerrainGround.Classify(vehicle.transform, half + EdgeProbe, 0f, ~0),
                        $"{cell}→{next}: el filo coincide con la línea");
                    Assert.IsTrue(lateral.IsInCoverage(new Vector3(half + EdgeProbe, 0f, 0f)));
                    checkedSides++;
                }
            }

            // El rectángulo plano de 16 × 33 deja 98 lados de barranco en todo el perímetro del mapa.
            Assert.Greater(checkedSides, 80);
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
            Object.DestroyImmediate(level.gameObject);
        }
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
            Assert.AreEqual(19, edited.Rocks.Count, "Obstáculos ajustables");
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    // ================================================================= Ayudas

    /// <summary>
    /// Las 19 rocas: las 17 que repartió el PM (al azar con separación; K8 es la Roca original), la roca 1 que
    /// se mudó enfrente del inicio y las 2 que cierran la recta. Fila desde el norte + columna base 1, como el
    /// croquis.
    /// </summary>
    private static readonly string[] SketchRocks =
    {
        "J2", "Z3", "S3", "J5", "Z6", "O6", "R7", "K8", "D8", "AD8", "V9", "H9", "M10", "Z12",
        "Q9", "G10", "Q14", "K14", "F15"
    };

    /// <summary>
    /// Las 12 paredes de la lectura aprobada, ya enderezadas al eje dominante como en el JSON (los trazos
    /// diagonales del croquis se convierten en el tramo recto de la fila o columna con más celdas).
    /// </summary>
    private static readonly string[][] SketchWallRuns =
    {
        new[] { "B5", "B6", "B7", "B8" },                          // A5→C8
        new[] { "A12", "B12", "C12" },                             // A12→C12
        new[] { "D2", "E2" },                                      // D1→E2
        new[] { "G6", "G7", "G8", "G9", "G10", "G11", "G12", "G13" }, // F6→H13
        new[] { "K13", "K14", "K15", "K16" },                      // J13→K16
        new[] { "L2", "L3", "L4", "L5" },                          // K2→L5
        new[] { "Q6", "Q7", "Q8", "Q9", "Q10", "Q11", "Q12" },     // P6→Q12
        new[] { "S3", "T3", "U3", "V3", "W3" },                    // S3→W3
        new[] { "V11", "V12", "V13", "V14" },                      // V11→X14
        new[] { "Z1", "AA1" },                                     // Z1→AA2
        new[] { "AA4", "AA5", "AA6", "AA7", "AA8", "AA9", "AA10" }, // Z9→AC5
        new[] { "AB14", "AB15", "AB16" }                           // AA14→AC16
    };

    /// <summary>
    /// Celda del croquis («AC12»: letras = fila desde el norte, número = columna desde 1) en las coordenadas
    /// internas del mapa (fila desde el sur, columna desde 0).
    /// </summary>
    private Vector2Int SketchCell(string label)
    {
        int split = 0;
        while (split < label.Length && char.IsLetter(label[split]))
        {
            split++;
        }

        int rowFromNorth = 0;
        for (int i = 0; i < split; i++)
        {
            rowFromNorth = rowFromNorth * 26 + (label[i] - 'A' + 1);
        }

        int col = int.Parse(label.Substring(split));
        return new Vector2Int(col - 1, layout.Height - 1 - (rowFromNorth - 1));
    }

    /// <summary>Celdas de suelo al este de <paramref name="col"/> en las filas interiores (la prueba del oeste las evita).</summary>
    private HashSet<Vector2Int> ColumnsAtOrAbove(int col) => new HashSet<Vector2Int>(FloorCells().Where(c => c.x >= col));

    /// <summary>Celdas de suelo al oeste de <paramref name="col"/> en las filas interiores (la prueba del este las evita).</summary>
    private HashSet<Vector2Int> ColumnsAtOrBelow(int col) => new HashSet<Vector2Int>(FloorCells().Where(c => c.x <= col));

    /// <summary>Suelo de las filas interiores: deja libres la fila del inicio y la de la meta, que son el paso obligado.</summary>
    private IEnumerable<Vector2Int> FloorCells()
    {
        for (int y = 2; y < layout.Height - 2; y++)
        {
            for (int x = 0; x < layout.Width; x++)
            {
                var cell = new Vector2Int(x, y);
                if (layout.IsFloor(cell))
                {
                    yield return cell;
                }
            }
        }
    }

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
}