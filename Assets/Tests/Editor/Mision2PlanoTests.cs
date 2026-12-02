// Assets/Tests/Editor/Mision2PlanoTests.cs
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-12 — Misión 2, planicie abierta con obstáculos. Comprueba el mapa fijo (una planicie a un solo nivel,
/// sin pasillos ni un único camino, con la meta por cualquier ruta y obstáculos repartidos que no forman
/// corredores), La Roca conservada (única, reconocible, obstáculo con X en el Sensor Frente y Atracción
/// propia), el terreno que leen los sensores, el mapa ajustable desde su JSON sin recompilar y, con física
/// simulada, que el piloto automático cruce a la meta sin caer, siempre igual y en 3–4.9 minutos.
/// </summary>
public class Mision2PlanoTests
{
    private const float EdgeProbe = 0.4f;
    // Ritmo de sesión: ver LevelTestDriver.EstimatedSessionSeconds. Ventana recalculada con la ruta
    // medida al recortar otro 20 % (324–360 m → 264–300 m, factor 0.815): la sesión baja de
    // ~4.1 a ~3.3 min.
    private const float MinSessionSeconds = 3f * 60f;
    private const float MaxSessionSeconds = 4.9f * 60f;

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

    // ================================================================= Escenarios 1 y 5 — Planicie, distinta del tutorial

    [Test]
    public void Scenario1_ThePlainIsASingleLevel_WithNoRampsOrSteps()
    {
        Assert.AreEqual(0, MaxLevel(layout), "Una planicie: todo el suelo al mismo nivel");
        Assert.IsEmpty(layout.Ramps);
        foreach (Vector2Int cell in layout.ReachableFrom(layout.Start))
        {
            foreach (Vector2Int next in LevelLayout.Neighbours(cell).Where(layout.IsFloor))
            {
                Assert.AreEqual(LevelEdge.Open, layout.EdgeBetween(cell, next), $"{cell}→{next}: sin escalones");
            }
        }
    }

    [Test]
    public void Scenario1_NoCellIsACorridor_WithBlockedSidesOnBothEnds()
    {
        foreach (Vector2Int cell in AllFloor())
        {
            Assert.IsFalse(IsBlocked(cell + Vector2Int.left) && IsBlocked(cell + Vector2Int.right), $"{cell}: pasillo este-oeste");
            Assert.IsFalse(IsBlocked(cell + Vector2Int.up) && IsBlocked(cell + Vector2Int.down), $"{cell}: pasillo norte-sur");
        }
    }

    [Test]
    public void Scenario5_OpenAndWiderThanTheTutorial()
    {
        LevelLayout tutorial = Mision1TutorialLayout.Create();

        Assert.Greater(layout.Width, tutorial.Width, "Más ancho que la meseta");
        Assert.AreEqual(0, MaxLevel(tutorial), "El tutorial quedó plano (S5-11: sin rampas ni bajadas)");
        Assert.AreEqual(0, MaxLevel(layout), "La planicie es de un solo nivel");
        Assert.Greater(OpenArea(layout), OpenArea(tutorial) * 2f, "Mucho más suelo abierto que el tutorial");
        Assert.Less(CliffSideRatio(layout), CliffSideRatio(tutorial) * 0.5f, "Mucho menos borde de barranco por celda");
        Assert.AreNotEqual(tutorial.Id, layout.Id);
        Assert.Greater(layout.Exits().Count(), tutorial.Exits().Count(), "La meta es una puerta ancha, no un paso estrecho");
    }

    // ================================================================= Escenario 2 — Movimiento libre

    [Test]
    public void Scenario2_FromAnyOpenCell_TheVehicleCanGoInEveryDirection()
    {
        int free = 0;
        foreach (Vector2Int cell in AllFloor())
        {
            if (LevelLayout.Neighbours(cell).Any(IsBlocked) || LevelLayout.Neighbours(cell).Any(n => LevelLayout.Neighbours(n).Any(IsBlocked)))
            {
                continue;
            }

            CollectionAssert.AreEquivalent(LevelLayout.Neighbours(cell).ToArray(), layout.Moves(cell).ToArray(), $"{cell}: cuatro direcciones");
            free++;
        }

        Assert.Greater(free, layout.Width * layout.Height / 4, "La mayor parte del mapa es campo libre");
    }

    [Test]
    public void Scenario2_OnlyTheMapLimitsStopTheVehicle()
    {
        // Cada borde que no es obstáculo ni hoyo aislado cae en el límite exterior del mapa.
        foreach (Vector2Int cell in layout.ReachableFrom(layout.Start))
        {
            foreach (Vector2Int next in LevelLayout.Neighbours(cell).Where(n => !layout.IsFloor(n)))
            {
                bool outerLimit = next.x <= 0 || next.x >= layout.Width - 1 || next.y <= 0 || next.y >= layout.Height - 1;
                bool isolatedHole = !outerLimit && LevelLayout.Neighbours(next).Count(layout.IsFloor) == 4;
                Assert.IsTrue(outerLimit || isolatedHole, $"{cell}→{next}: el vacío está en el borde o es un hoyo puntual");
            }
        }
    }

    // ================================================================= Escenario 3 — Meta por cualquier ruta

    [Test]
    public void Scenario3_TheMapIsFixed_AndEveryFloorCellReachesTheGoal()
    {
        LevelLayout again = Mision2PlanoLayout.Create();
        CollectionAssert.AreEqual(layout.Rows.ToArray(), again.Rows.ToArray(), "Idéntico en cada partida");

        Assert.AreEqual(0, layout.LevelOf(layout.Start));
        var exits = new HashSet<Vector2Int>(layout.Exits());
        Assert.GreaterOrEqual(exits.Count, 5, "Meta ancha");
        HashSet<Vector2Int> reachable = layout.ReachableFrom(layout.Start);
        Assert.AreEqual(AllFloor().Count() + layout.Rocks.Count, reachable.Count, "Todo el suelo es alcanzable");
        foreach (Vector2Int cell in reachable)
        {
            Assert.IsTrue(layout.ReachableFrom(cell).Overlaps(exits), $"La celda {cell} es una trampa sin salida");
        }
    }

    [Test]
    public void Scenario3_NoSingleRouteIsMandatory_ThereAreDisjointWaysToEveryExit()
    {
        foreach (Vector2Int exit in layout.Exits())
        {
            List<Vector2Int> first = layout.FindRoute(layout.Start, exit);
            Assert.IsNotNull(first, $"Ruta a {exit}");

            // Sin ninguna celda intermedia de la primera ruta sigue habiendo otra ruta completa.
            var blocked = new HashSet<Vector2Int>(first.Skip(1).Take(first.Count - 2));
            List<Vector2Int> second = layout.FindRoute(layout.Start, exit, blocked);
            Assert.IsNotNull(second, $"Segunda ruta a {exit}, sin compartir celdas con la primera");
            Assert.LessOrEqual(second.Count, first.Count * 1.3f, $"{exit}: la ruta alterna no es un rodeo enorme");
        }
    }

    [Test]
    public void Scenario3_ThereAreMultipleRoutesStartingInDifferentDirections()
    {
        Vector2Int exit = layout.Exits().ElementAt(layout.Exits().Count() / 2);
        List<Vector2Int> west = layout.FindRoute(layout.Start, exit, ColumnsAtOrAbove(layout.Start.x));
        List<Vector2Int> east = layout.FindRoute(layout.Start, exit, ColumnsAtOrBelow(layout.Start.x));
        Assert.IsNotNull(west, "Ruta por el oeste");
        Assert.IsNotNull(east, "Ruta por el este");
        Assert.AreNotEqual(west[1].x, east[1].x, "Salen del inicio en direcciones distintas");
    }

    // ================================================================= Escenario 4 — Obstáculos que no forman pasillos

    [Test]
    public void Scenario4_ObstaclesAreScattered_NeverChainedIntoWalls()
    {
        List<Vector2Int> blockers = AllFloorAndHoles().Where(c => IsInteriorBlocker(c)).ToList();

        Assert.That(blockers.Count, Is.InRange(15, 60), "Obstáculos repartidos, ni vacío ni saturado");
        for (int i = 0; i < blockers.Count; i++)
        {
            for (int j = i + 1; j < blockers.Count; j++)
            {
                int gap = Mathf.Max(Mathf.Abs(blockers[i].x - blockers[j].x), Mathf.Abs(blockers[i].y - blockers[j].y));
                Assert.GreaterOrEqual(gap, 2, $"{blockers[i]} y {blockers[j]} se tocan: formarían un muro");
            }
        }

        Assert.LessOrEqual(blockers.Count / (float)AllFloor().Count(), 0.08f, "Obstáculos dispersos: menos del 8 % del mapa");
    }

    [Test]
    public void Scenario4_ObstaclesSpreadOverTheWholePlain()
    {
        List<Vector2Int> blockers = AllFloorAndHoles().Where(c => IsInteriorBlocker(c)).ToList();
        foreach (RectInt zone in new[]
        {
            new RectInt(0, 0, layout.Width / 2, layout.Height / 2),
            new RectInt(layout.Width / 2, 0, layout.Width - layout.Width / 2, layout.Height / 2),
            new RectInt(0, layout.Height / 2, layout.Width / 2, layout.Height - layout.Height / 2),
            new RectInt(layout.Width / 2, layout.Height / 2, layout.Width - layout.Width / 2, layout.Height - layout.Height / 2)
        })
        {
            Assert.GreaterOrEqual(blockers.Count(b => zone.Contains(b)), 4, $"Cuadrante {zone} con obstáculos");
        }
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

        // Zona útil: a media planicie, entre el inicio y la meta, y cerca del trayecto hacia la puerta.
        Vector2Int cell = Mision2PlanoLayout.LaRocaCell;
        Assert.That(cell.y, Is.InRange(layout.Height / 4, layout.Height * 3 / 4), "A media planicie");
        float nearest = layout.Exits()
            .Select(e => layout.FindRoute(layout.Start, e))
            .Min(route => route.Min(c => Vector2Int.Distance(c, cell)));
        Assert.LessOrEqual(nearest, 3f, "La Roca queda junto al trayecto");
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

            // El recorte deja menos perímetro: con 24 filas hay 92 lados de barranco (antes >100).
            Assert.Greater(checkedSides, 80);
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
            Object.DestroyImmediate(level.gameObject);
        }
    }

    // ================================================================= Escenarios 5 y 6 — Pasada completa

    [Test]
    public void Scenario7_AutopilotReachesTheGoal_WithoutFalling_InTheSessionWindow()
    {
        Vector2Int[] exits = layout.Exits().ToArray();
        foreach (Vector2Int exit in new[] { exits.First(), exits[exits.Length / 2], exits.Last() })
        {
            LevelTestDriver.DriveResult result = LevelTestDriver.DriveRoute(layout, LoadPrefab(), exit, LevelTestDriver.FindSmoothRoute(layout, layout.Start, exit));

            Assert.IsFalse(result.LeftFirmGround, $"Salida {exit}: el vehículo salió del suelo firme en {result.FinalCell}");
            Assert.IsTrue(result.ReachedGoal, $"Salida {exit}: no llegó a la meta (quedó en {result.FinalCell})");
            float session = LevelTestDriver.EstimatedSessionSeconds(result);
            Assert.That(session, Is.InRange(MinSessionSeconds, MaxSessionSeconds), $"Salida {exit}: sesión de {session:F0} s");
            TestContext.WriteLine($"Salida {exit}: {result.RouteMeters:F0} m, conducción {result.DriveSeconds:F0} s, sesión estimada {session:F0} s");
        }
    }

    [Test]
    public void Scenario8_TheSameCrossingIsRepeatable()
    {
        Vector2Int exit = layout.Exits().First();

        LevelTestDriver.DriveResult first = LevelTestDriver.DriveRoute(layout, LoadPrefab(), exit, LevelTestDriver.FindSmoothRoute(layout, layout.Start, exit));
        LevelTestDriver.DriveResult second = LevelTestDriver.DriveRoute(layout, LoadPrefab(), exit, LevelTestDriver.FindSmoothRoute(layout, layout.Start, exit));

        Assert.IsTrue(first.ReachedGoal && second.ReachedGoal);
        Assert.AreEqual(first.DriveSeconds, second.DriveSeconds, 0.5f);
        Assert.AreEqual(first.FinalPosition.x, second.FinalPosition.x, 0.05f);
        Assert.AreEqual(first.FinalPosition.z, second.FinalPosition.z, 0.05f);
    }

    // ================================================================= Escenario 8 — Mapa ajustable desde la configuración

    [Test]
    public void Scenario8_TheMapIsAdjustedFromItsJson_WithoutRecompiling()
    {
        string source = LevelLayoutLoader.GetConfigJsonPath("Mision2_Plano.json", null);
        Assert.IsTrue(File.Exists(source), "El mapa vive en StreamingAssets/Config/Levels");

        string dir = Path.Combine(Path.GetTempPath(), "rover-s5-12-" + Path.GetRandomFileName());
        Directory.CreateDirectory(dir);
        try
        {
            LevelLayoutConfig config = JsonUtility.FromJson<LevelLayoutConfig>(File.ReadAllText(source));
            config.cellSize = 20f;
            config.rows = config.rows.Take(config.rows.Length - 1).Select(r => r + "0").ToArray();
            config.rocks = config.rocks.Where(r => r.kind != LevelRockKind.Boulder).ToArray();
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

    private IEnumerable<Vector2Int> AllFloor()
    {
        for (int r = 0; r < layout.Height; r++)
        {
            for (int c = 0; c < layout.Width; c++)
            {
                var cell = new Vector2Int(c, r);
                if (layout.IsFloor(cell) && !HasCenteredRock(cell))
                {
                    yield return cell;
                }
            }
        }
    }

    /// <summary>Celdas con un peñasco o La Roca en el centro, o un hoyo (vacío fuera del límite exterior).</summary>
    private IEnumerable<Vector2Int> AllFloorAndHoles()
    {
        for (int r = 0; r < layout.Height; r++)
        {
            for (int c = 0; c < layout.Width; c++)
            {
                yield return new Vector2Int(c, r);
            }
        }
    }

    private bool HasCenteredRock(Vector2Int cell) => layout.RocksIn(cell).Any(r => r.BlocksCellCenter);

    /// <summary>Vacío (borde u hoyo) o roca en el centro.</summary>
    private bool IsBlocked(Vector2Int cell) => !layout.IsFloor(cell) || HasCenteredRock(cell);

    /// <summary>Obstáculo dentro de la planicie: roca centrada o hoyo, sin contar el límite exterior del mapa.</summary>
    private bool IsInteriorBlocker(Vector2Int cell)
    {
        if (cell.x <= 0 || cell.x >= layout.Width - 1 || cell.y <= 0 || cell.y >= layout.Height - 1)
        {
            return false;
        }

        return IsBlocked(cell);
    }

    private HashSet<Vector2Int> ColumnsAtOrAbove(int col)
    {
        return new HashSet<Vector2Int>(AllFloor().Where(c => c.x >= col && c.y > 1 && c.y < layout.Height - 2));
    }

    private HashSet<Vector2Int> ColumnsAtOrBelow(int col)
    {
        return new HashSet<Vector2Int>(AllFloor().Where(c => c.x <= col && c.y > 1 && c.y < layout.Height - 2));
    }

    private static float OpenArea(LevelLayout map) => map.ReachableFrom(map.Start).Count * map.CellSize * map.CellSize;
}
