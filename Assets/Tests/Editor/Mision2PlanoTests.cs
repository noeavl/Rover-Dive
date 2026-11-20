// Assets/Tests/Editor/Mision2PlanoTests.cs
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S4-07 — Misión 2, nivel plano con La Roca. Comprueba el mapa fijo (más plano que el tutorial, zonas de
/// caza, peligros puntuales, varios caminos, meta clara), La Roca (única, reconocible, obstáculo con X en el
/// Sensor Frente y Atracción propia sobre el vehículo) y, con física simulada, que el piloto automático cruce
/// a la meta sin caer, siempre igual y en 5–8 minutos.
/// </summary>
public class Mision2PlanoTests
{
    private const float EdgeProbe = 0.4f;
    private const float MinSessionSeconds = 5f * 60f;
    private const float MaxSessionSeconds = 8f * 60f;

    /// <summary>Lado mínimo (en celdas) de una zona de caza: 5 celdas = 60 m sin barrancos ni rocas.</summary>
    private const int HuntingZoneCells = 5;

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

    // ================================================================= Escenario 1 — Mapa fijo más plano

    [Test]
    public void Scenario1_TheMapIsFixed_FromAClearStartToTheGoal()
    {
        LevelLayout again = Mision2PlanoLayout.Create();
        CollectionAssert.AreEqual(layout.Rows.ToArray(), again.Rows.ToArray(), "Idéntico en cada partida");

        Assert.AreEqual(0, layout.LevelOf(layout.Start));
        Assert.AreEqual(1, layout.Start.y, "Inicio al sur");
        HashSet<Vector2Int> reachable = layout.ReachableFrom(layout.Start);
        foreach (Vector2Int exit in layout.Exits())
        {
            Assert.IsTrue(reachable.Contains(exit), $"Salida {exit} alcanzable");
        }
    }

    [Test]
    public void Scenario1_FlatterAndWiderThanTheTutorial()
    {
        LevelLayout tutorial = Mision1TutorialLayout.Create();

        Assert.Less(MaxLevel(layout), MaxLevel(tutorial), "Menos desnivel total que el tutorial");
        Assert.Greater(FloorRatio(layout), FloorRatio(tutorial) * 1.5f, "Mucho más suelo abierto que el tutorial");
        Assert.Less(CliffSideRatio(layout), CliffSideRatio(tutorial) * 0.5f, "Mucho menos borde de barranco por celda");
    }

    [Test]
    public void Rule7_SeveralWaysToTheGoal()
    {
        List<Vector2Int> shortest = layout.FindRoute(layout.Start, layout.Exits().First());

        // Sin el paso usado por la ruta corta en cada barranco, sigue habiendo camino (el otro paso).
        foreach (RangeInt band in new[] { new RangeInt(13, 2), new RangeInt(23, 2) })
        {
            var blocked = new HashSet<Vector2Int>(shortest.Where(c => c.y >= band.start && c.y < band.end));
            Assert.IsNotEmpty(blocked);
            Assert.IsTrue(layout.Exits().Any(e => layout.FindRoute(layout.Start, e, blocked) != null),
                $"Sin el paso de las filas {band.start}–{band.end - 1} debe quedar otro camino");
        }
    }

    [Test]
    public void Rule7_NoTraps_AndASingleClearGoal()
    {
        var exits = new HashSet<Vector2Int>(layout.Exits());
        foreach (Vector2Int cell in layout.ReachableFrom(layout.Start))
        {
            Assert.IsTrue(layout.ReachableFrom(cell).Overlaps(exits), $"La celda {cell} es una trampa sin salida");
        }

        // Una sola puerta: las salidas son contiguas.
        int[] cols = exits.Select(e => e.x).OrderBy(x => x).ToArray();
        Assert.GreaterOrEqual(cols.Length, 3);
        Assert.AreEqual(cols.Length - 1, cols[cols.Length - 1] - cols[0], "Meta inequívoca: una puerta continua");
    }

    // ================================================================= Escenario 2 — Espacio del enemigo

    [Test]
    public void Scenario2_ThereAreWideHuntingZones_FreeOfCliffsAndRocks()
    {
        List<RectInt> zones = HuntingZones();

        Assert.GreaterOrEqual(zones.Count, 3, "Zonas de caza sur, central y norte");
        foreach (RectInt zone in zones)
        {
            TestContext.WriteLine($"Zona de caza {zone.width}×{zone.height} celdas en ({zone.x},{zone.y})");
        }
    }

    [Test]
    public void Scenario2_HazardsAreConcentrated_NotAClosedLabyrinth()
    {
        // Las filas con barranco que corta el paso son pocas: dos barrancos de dos filas.
        int ravineRows = Enumerable.Range(0, layout.Height)
            .Count(r => Enumerable.Range(0, layout.Width).Count(c => layout.IsFloor(new Vector2Int(c, r))) <= 3);
        Assert.LessOrEqual(ravineRows, 6, "Barrancos en pocos lugares (más las filas de inicio y meta)");

        int boulders = layout.Rocks.Count(r => r.kind == LevelRockKind.Boulder);
        Assert.That(boulders, Is.InRange(2, 6), "Peñascos puntuales");
    }

    // ================================================================= Escenario 3 — La Roca presente y reconocible

    [Test]
    public void Scenario3_LaRocaIsUnique_BigAndOnTheWay()
    {
        LevelRock[] laRoca = layout.Rocks.Where(r => r.kind == LevelRockKind.LaRoca).ToArray();
        Assert.AreEqual(1, laRoca.Length, "Una sola Roca");
        Assert.AreEqual(Mision2PlanoLayout.LaRocaCell, new Vector2Int(laRoca[0].col, laRoca[0].row));

        float biggestBoulder = layout.Rocks.Where(r => r.kind == LevelRockKind.Boulder).Max(r => r.size.x * r.size.y * r.size.z);
        Assert.Greater(laRoca[0].size.x * laRoca[0].size.y * laRoca[0].size.z, biggestBoulder * 5f, "Mucho más grande que un peñasco");

        // Zona útil: pegada al paso central del barranco 2, por donde pasa una de las rutas a la meta.
        Assert.IsTrue(layout.IsFloor(Mision2PlanoLayout.LaRocaCell + new Vector2Int(-1, 1)), "Paso central junto a La Roca");
        float nearest = layout.Exits()
            .Select(e => layout.FindRoute(layout.Start, e))
            .Min(route => route.Min(c => Vector2Int.Distance(c, Mision2PlanoLayout.LaRocaCell)));
        Assert.LessOrEqual(nearest, 1.5f, "La Roca queda junto al trayecto");
        Assert.IsTrue(layout.ReachableFrom(layout.Start).Contains(Mision2PlanoLayout.LaRocaCell), "Plantada en terreno alcanzable");
    }

    [Test]
    public void Scenario3_LaRocaPrefab_IsADistinctObstacleWithAttraction()
    {
        LevelDefinition prefab = LoadPrefab();
        LaRoca[] rocas = prefab.GetComponentsInChildren<LaRoca>(true);

        Assert.AreEqual(1, rocas.Length, "Una sola LaRoca en el nivel");
        LaRoca roca = rocas[0];
        Assert.IsNotNull(roca.GetComponent<TerrainObstacle>(), "Infranqueable (S4-05)");
        Assert.IsNotNull(roca.GetComponent<BoxCollider>(), "Con collider: el vehículo choca");
        Assert.AreEqual(AttractionConfig.LaRocaId, roca.GetComponent<AttractionBody>().ConfigId, "Atracción propia");

        Renderer[] renderers = roca.GetComponentsInChildren<Renderer>();
        Assert.GreaterOrEqual(renderers.Length, 3, "Silueta propia de varios bloques");
        Material rockMaterial = AssetDatabase.LoadAssetAtPath<Material>(Mision1TutorialBuilder.RockMaterialPath);
        Assert.IsTrue(renderers.All(r => r.sharedMaterial != null && r.sharedMaterial != rockMaterial),
            "Material distinto al de los peñascos");
    }

    [Test]
    public void Scenario3_FrontSensorMarksLaRocaWithAnX()
    {
        LevelDefinition level = Object.Instantiate(LoadPrefab());
        GameObject vehicle = LevelTestDriver.CreateVehicle();
        var front = vehicle.AddComponent<FrontTrackDetector>();
        try
        {
            // Dos celdas al sur de La Roca, mirando al norte.
            var cell = Mision2PlanoLayout.LaRocaCell + new Vector2Int(0, -2);
            vehicle.transform.SetPositionAndRotation(level.transform.TransformPoint(layout.CellCenter(cell)), Quaternion.identity);
            Physics.SyncTransforms();

            Assert.IsTrue(front.TryDetectObstacle(FrontTrack.Left, 200f, out float left), "X en la oruga izquierda");
            Assert.IsTrue(front.TryDetectObstacle(FrontTrack.Right, 200f, out float right), "X en la oruga derecha");
            Assert.That(left, Is.InRange(15f, 22f));
            Assert.That(right, Is.InRange(15f, 22f));
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
            Object.DestroyImmediate(level.gameObject);
        }
    }

    // ================================================================= Escenario 4 — La Roca genera su Atracción

    [Test]
    public void Scenario4_EnteringTheAreaOfLaRoca_IsPerceived()
    {
        LevelDefinition level = Object.Instantiate(LoadPrefab());
        try
        {
            LaRoca roca = level.GetComponentInChildren<LaRoca>();
            AttractionBody body = roca.Attraction;
            body.Initialize(AttractionConfigLoader.LoadConfig(AttractionConfig.LaRocaId));
            AttractionRegistry.Register(body);
            int entered = 0;
            int exited = 0;
            roca.VehicleEnteredArea += _ => entered++;
            roca.VehicleExitedArea += _ => exited++;

            Vector3 start = level.StartPoint.position;
            Vector3 rock = roca.transform.position;
            Assert.Greater(Vector3.Distance(start, rock), body.CurrentRadius, "El inicio queda fuera del Área de 120 m");
            Assert.IsFalse(roca.EvaluateVehicle(start));

            Vector3 inside = rock + (start - rock).normalized * (body.CurrentRadius - 5f);
            Assert.IsTrue(roca.EvaluateVehicle(inside), "Dentro del Área de Atracción");
            Assert.AreEqual(1, entered);
            CollectionAssert.Contains(AttractionRegistry.BodiesAt(inside), body, "El monstruo podrá percibir la roca ahí");

            Assert.IsFalse(roca.EvaluateVehicle(start));
            Assert.AreEqual(1, exited);
            CollectionAssert.DoesNotContain(AttractionRegistry.BodiesAt(start), body);
        }
        finally
        {
            Object.DestroyImmediate(level.gameObject);
            foreach (AttractionBody stale in AttractionRegistry.All.ToArray())
            {
                if (stale == null) AttractionRegistry.Unregister(stale);
            }
        }
    }

    [Test]
    public void Scenario4_TheRouteCrossesTheAreaOfLaRoca()
    {
        float radius = AttractionConfig.CreateLaRocaDefault().areaRadius;
        Vector3 rockCenter = layout.CellCenter(Mision2PlanoLayout.LaRocaCell);
        foreach (Vector2Int exit in layout.Exits())
        {
            List<Vector2Int> route = layout.FindRoute(layout.Start, exit);
            int inside = route.Count(c => Flat(layout.CellCenter(c) - rockCenter) <= radius);
            Assert.Greater(inside, 5, $"Ruta a {exit}: atraviesa el Área de La Roca");
        }
    }

    // ================================================================= Escenario 5 — Cruce consistente

    [Test]
    public void Scenario5_EveryCliffSide_IsWhereTheTerrainSays()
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

            Assert.Greater(checkedSides, 50);
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
            Object.DestroyImmediate(level.gameObject);
        }
    }

    // ================================================================= Escenarios 5 y 6 — Pasada completa

    [Test]
    public void Scenario5And6_AutopilotReachesTheGoal_WithoutFalling_InFiveToEightMinutes()
    {
        Vector2Int[] exits = layout.Exits().ToArray();
        foreach (Vector2Int exit in new[] { exits.First(), exits.Last() })
        {
            LevelTestDriver.DriveResult result = LevelTestDriver.DriveRoute(layout, LoadPrefab(), exit);

            Assert.IsFalse(result.Destroyed, $"Salida {exit}: el vehículo cayó en {result.FinalCell}");
            Assert.IsTrue(result.ReachedGoal, $"Salida {exit}: no llegó a la meta (quedó en {result.FinalCell})");
            float session = LevelTestDriver.EstimatedSessionSeconds(result);
            Assert.That(session, Is.InRange(MinSessionSeconds, MaxSessionSeconds), $"Salida {exit}: sesión de {session:F0} s");
            TestContext.WriteLine($"Salida {exit}: {result.RouteMeters:F0} m, conducción {result.DriveSeconds:F0} s, sesión estimada {session:F0} s");
        }
    }

    [Test]
    public void Scenario5_TheSameCrossingIsRepeatable()
    {
        Vector2Int exit = layout.Exits().First();

        LevelTestDriver.DriveResult first = LevelTestDriver.DriveRoute(layout, LoadPrefab(), exit);
        LevelTestDriver.DriveResult second = LevelTestDriver.DriveRoute(layout, LoadPrefab(), exit);

        Assert.IsTrue(first.ReachedGoal && second.ReachedGoal);
        Assert.AreEqual(first.DriveSeconds, second.DriveSeconds, 0.5f);
        Assert.AreEqual(first.FinalPosition.x, second.FinalPosition.x, 0.05f);
        Assert.AreEqual(first.FinalPosition.z, second.FinalPosition.z, 0.05f);
    }

    // ================================================================= Regla 6 — Sin enemigo todavía

    [Test]
    public void Rule6_NoEnemyYet_ButTheLevelIsReadyForIt()
    {
        LevelDefinition prefab = LoadPrefab();

        Assert.AreEqual(2, prefab.MissionNumber);
        Assert.IsTrue(prefab.HasThreats, "El nivel 2 admite al monstruo (llega en S5)");
        Assert.IsEmpty(prefab.GetComponentsInChildren<RearSensorMonster>(true), "Sin monstruo en esta HU");
        Assert.IsEmpty(prefab.GetComponentsInChildren<ProvisionalInterested>(true));
        Assert.AreEqual(Mision2PlanoLayout.WorldOrigin, prefab.transform.position);
        Assert.AreEqual(layout.Exits().Count(), prefab.Goals.Length);

        LevelDefinition level = Object.Instantiate(prefab);
        try
        {
            LevelSession.Install(level, null);
            Assert.IsFalse(LevelSession.SpawnsProvisionalThreats, "Con un nivel instalado no se crean los provisionales de S3");
            Assert.AreEqual(Mision2PlanoLayout.LevelId, Mision2PlanoLayout.Create().Id);
            Assert.AreEqual(LevelSession.Mission2ResourcePath, LevelSession.ResourcePathFor(2));
        }
        finally
        {
            Object.DestroyImmediate(level.gameObject);
        }
    }

    // ================================================================= Ayudas

    private static LevelDefinition LoadPrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<LevelDefinition>(Mision2PlanoBuilder.PrefabPath);
        Assert.IsNotNull(prefab, $"Falta el prefab {Mision2PlanoBuilder.PrefabPath} (Tools/Rover-Dive/Niveles)");
        return prefab;
    }

    private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    private static int MaxLevel(LevelLayout map)
    {
        int max = 0;
        foreach (Vector2Int cell in map.ReachableFrom(map.Start))
        {
            max = Mathf.Max(max, map.LevelOf(cell));
        }

        return max;
    }

    private static float FloorRatio(LevelLayout map) => map.ReachableFrom(map.Start).Count / (float)(map.Width * map.Height);

    private static float CliffSideRatio(LevelLayout map)
    {
        HashSet<Vector2Int> cells = map.ReachableFrom(map.Start);
        int cliffs = cells.Sum(c => LevelLayout.Neighbours(c).Count(n => map.EdgeBetween(c, n) == LevelEdge.Cliff));
        return cliffs / (float)cells.Count;
    }

    /// <summary>Zonas cuadradas de al menos <see cref="HuntingZoneCells"/> celdas sin barrancos ni rocas, sin solaparse.</summary>
    private List<RectInt> HuntingZones()
    {
        var used = new HashSet<Vector2Int>();
        var zones = new List<RectInt>();
        for (int r = 0; r < layout.Height; r++)
        {
            for (int c = 0; c < layout.Width; c++)
            {
                int size = 0;
                while (SquareIsClean(c, r, size + 1, used))
                {
                    size++;
                }

                if (size >= HuntingZoneCells)
                {
                    var zone = new RectInt(c, r, size, size);
                    zones.Add(zone);
                    foreach (Vector2Int cell in zone.allPositionsWithin)
                    {
                        used.Add(cell);
                    }
                }
            }
        }

        return zones;
    }

    private bool SquareIsClean(int col, int row, int size, HashSet<Vector2Int> used)
    {
        for (int y = row; y < row + size; y++)
        {
            for (int x = col; x < col + size; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!layout.IsFloor(cell) || used.Contains(cell) || layout.RocksIn(cell).Any())
                {
                    return false;
                }

                foreach (Vector2Int next in LevelLayout.Neighbours(cell))
                {
                    if (layout.EdgeBetween(cell, next) == LevelEdge.Cliff)
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }
}
