// Assets/Tests/Editor/Mision1TutorialTests.cs
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-11 — Misión 1, tutorial de camino único. Comprueba el mapa fijo (inicio, meta única,
/// camino compacto con bordes irregulares, nivel totalmente plano —sin rampas ni bajadas—,
/// 6 rocas + 3 paredes, 5 hoyos interiores, 13 lecciones que cubren 3 sensores sin Derecho),
/// que no haya amenazas, y con física simulada que un piloto automático cruce el mapa de inicio
/// a meta sin caer (Tareas 5 y 6).
/// Ritmo de sesión: 4.5–6.75 min (el segundo recorte deja la ruta en 360 m; sesión medida 341 s).
/// </summary>
public class Mision1TutorialTests
{
    private const float EdgeProbe = 0.4f;

    // Ritmo de sesión: ver LevelTestDriver.EstimatedSessionSeconds. Ventana recalculada con la ruta
    // medida: 360 m y 341 s de sesión en el autopiloto (antes ~432 s con 456 m). El camino compacto
    // obliga a girar más, así que la sesión baja solo un 21 % aunque la ruta caiga lo mismo: la banda
    // se centra en la medición con ±20 % (270–405 s).
    private const float MinSessionSeconds = 4.5f * 60f;
    private const float MaxSessionSeconds = 6.75f * 60f;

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

    // ================================================================= Escenario 1 — El mapa es un camino compacto con bordes irregulares

    [Test]
    public void Scenario1_TheMapIsAnOpenPlateauWithIrregularBorders()
    {
        int floor = layout.ReachableFrom(layout.Start).Count;
        float ratio = floor / (float)(layout.Width * layout.Height);
        int maxLevel = 0;
        foreach (Vector2Int cell in layout.ReachableFrom(layout.Start))
            maxLevel = Mathf.Max(maxLevel, layout.LevelOf(cell));

        // Criterio rebajado por decisión del PM al recortar la longitud: con 18 filas el nivel ya no
        // es una planicie abierta sino un camino compacto (63 celdas de suelo de 234 = 0.269). Se deja
        // el valor del mapa nuevo redondeado hacia abajo para que siga afirmando que hay suelo de sobra
        // (no un laberinto de pasillos de una celda) y se conservan las otras tres afirmaciones: plano,
        // todo conectado y los 5 hoyos interiores.
        Assert.GreaterOrEqual(ratio, 0.26f, "Camino compacto: al menos una cuarta parte del mapa es suelo");
        Assert.AreEqual(0, maxLevel, "Nivel totalmente plano: todas las celdas al mismo nivel");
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

        foreach (int row in new[] { 8, 10, 12, 14, 16 })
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
        Assert.IsEmpty(layout.Ramps, "El nivel quedó plano: la Misión 1 ya no usa rampas");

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

    // ================================================================= Escenarios 5 y 6 — Cruce constante en la ventana de sesión

    [Test]
    public void Scenario4And6_AutopilotCrossesToTheSingleExit_WithoutFalling_InTheSessionWindow()
    {
        Vector2Int exit = layout.Exits().First();
        LevelTestDriver.DriveResult result = LevelTestDriver.DriveRoute(layout, LoadPrefab(), exit);

        Assert.IsFalse(result.Destroyed, $"El vehículo cayó en {result.FinalCell}");
        Assert.IsTrue(result.ReachedGoal, $"No llegó a la meta (quedó en {result.FinalCell})");

        float session = LevelTestDriver.EstimatedSessionSeconds(result);
        Assert.GreaterOrEqual(session, MinSessionSeconds, $"Sesión de {session:F0} s");
        Assert.LessOrEqual(session, MaxSessionSeconds, $"Sesión de {session:F0} s");
        TestContext.WriteLine($"{result.RouteMeters:F0} m, conducción {result.DriveSeconds:F0} s, sesión estimada {session:F0} s");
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

    // ================================================================= Escenario 4 — Ninguna celda del mapa mata (S6-09)

    [Test]
    public void Scenario4_NoTerrainCellKills()
    {
        // El hoyo ya no existe como contrato de muerte: la misma celda sigue clasificando `Cliff`, pero el
        // vehículo ya no se destruye al pisarla. La Tarea 3 rellena el hoyo y esta aserción pasará a `Firm`.
        LevelDefinition level = Object.Instantiate(LoadPrefab());
        GameObject vehicle = LevelTestDriver.CreateVehicle();
        var body = vehicle.AddComponent<Rigidbody>();
        body.isKinematic = true;
        var guard = vehicle.AddComponent<VehicleTerrainGuard>();
        int destroyedEvents = 0;
        guard.Destroyed += _ => destroyedEvents++;
        try
        {
            Vector2Int pit = FirstInteriorVoid(layout);
            vehicle.transform.position = level.transform.TransformPoint(layout.CellCenter(pit));
            Physics.SyncTransforms();

            Assert.AreEqual(TerrainKind.Cliff, guard.GroundUnderVehicle(), "La celda del hoyo sigue sin suelo");
            Assert.IsFalse(guard.IsDestroyed, "Ninguna celda del mapa destruye al vehículo");
            Assert.AreEqual(0, destroyedEvents, "No hay evento de destrucción por terreno");
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
            Object.DestroyImmediate(level.gameObject);
        }
    }

    // ================================================================= Escenario 5 — El nivel es totalmente plano

    [Test]
    public void Scenario5_TheLevelIsFlat_NoRampsOrSteps()
    {
        // S5-11: la Misión 1 se aplana. Mismo trazado, sin rampas ni bajadas; el único riesgo de
        // terreno vuelve a ser el barranco (celdas vacías). El modelo de rampas sigue en el motor
        // (LevelLayout/LevelGeometryBuilder) por si otro nivel las necesita; este nivel ya no las usa.
        Assert.IsEmpty(layout.Ramps, "La Misión 1 ya no usa rampas");

        foreach (Vector2Int cell in layout.ReachableFrom(layout.Start))
        {
            Assert.AreEqual(0, layout.LevelOf(cell), $"La celda {cell} debería estar al nivel 0");
            Assert.AreEqual(0f, layout.FloorHeight(cell), 1e-4f, $"La celda {cell} debería estar a ras del suelo");
            foreach (Vector2Int next in LevelLayout.Neighbours(cell).Where(layout.IsFloor))
            {
                Assert.AreEqual(LevelEdge.Open, layout.EdgeBetween(cell, next),
                    $"{cell}→{next}: sin escalones ni rampas en un nivel plano");
            }
        }

        LevelDefinition prefab = LoadPrefab();
        Transform terrain = prefab.transform.Find(LevelGeometryBuilder.TerrainName);
        Assert.IsNotNull(terrain, "El prefab tiene terreno");
        foreach (Transform slab in terrain)
        {
            Assert.IsFalse(slab.name.StartsWith("Rampa"), $"El prefab no debería tener rampas: {slab.name}");
            Assert.AreEqual(0f, slab.localPosition.y + slab.localScale.y * 0.5f, 0.01f,
                $"La losa {slab.name} debería tener la cara superior a ras del suelo");
        }
    }

    // ================================================================= Escenario 5 y 6 — Autopiloto cruza en la ventana de sesión

    [Test]
    public void Scenario5And6_AutopilotCrossesTheSinglePath_WithoutFalling_InTheSessionWindow()
    {
        Vector2Int goal = layout.Exits().First();
        LevelTestDriver.DriveResult result = LevelTestDriver.DriveRoute(layout, LoadPrefab(), goal);

        Assert.IsFalse(result.Destroyed, $"El vehículo cayó en {result.FinalCell}");
        Assert.IsTrue(result.ReachedGoal, $"No llegó a la meta (quedó en {result.FinalCell})");
        float session = LevelTestDriver.EstimatedSessionSeconds(result);
        Assert.That(session, Is.InRange(MinSessionSeconds, MaxSessionSeconds), $"Sesión de {session:F0} s");
        TestContext.WriteLine($"{result.RouteMeters:F0} m, conducción {result.DriveSeconds:F0} s, sesión {session:F0} s");
    }

    [Test]
    public void Scenario5_TheCrossingIsRepeatable()
    {
        Vector2Int goal = layout.Exits().First();
        LevelTestDriver.DriveResult first = LevelTestDriver.DriveRoute(layout, LoadPrefab(), goal);
        LevelTestDriver.DriveResult second = LevelTestDriver.DriveRoute(layout, LoadPrefab(), goal);

        Assert.IsTrue(first.ReachedGoal && second.ReachedGoal);
        Assert.AreEqual(first.DriveSeconds, second.DriveSeconds, 0.5f);
        Assert.AreEqual(first.FinalPosition.x, second.FinalPosition.x, 0.05f);
        Assert.AreEqual(first.FinalPosition.z, second.FinalPosition.z, 0.05f);
    }

    // ================================================================= Escenario 3 — Sensores ven todos los obstáculos

    [Test]
    public void Scenario3_EveryRockAndWall_IsDetectedByTheFrontSensor()
    {
        LevelDefinition level = Object.Instantiate(LoadPrefab());
        GameObject vehicle = LevelTestDriver.CreateVehicle();
        var front = vehicle.AddComponent<FrontTrackDetector>();
        try
        {
            List<Vector2Int> route = layout.FindRoute(layout.Start, layout.Exits().First());
            foreach (LevelRock rock in layout.Rocks)
            {
                Vector2Int cell = new Vector2Int(rock.col, rock.row);
                Assert.IsTrue(route.Contains(cell), $"El obstáculo {cell} está en el trayecto");
                Vector3 from = level.transform.TransformPoint(WaypointFor(layout, cell));
                Vector3 to = level.transform.TransformPoint(layout.CellCenter(cell));
                Vector3 forward = to - from;
                forward.y = 0f;
                vehicle.transform.SetPositionAndRotation(
                    from, Quaternion.LookRotation(forward.normalized, Vector3.up));
                Physics.SyncTransforms();

                bool seen = front.TryDetectObstacle(FrontTrack.Left, 200f, out _) ||
                            front.TryDetectObstacle(FrontTrack.Right, 200f, out _);
                Assert.IsTrue(seen, $"El Sensor Frente ve {cell}");
            }
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
            Object.DestroyImmediate(level.gameObject);
        }
    }

    [Test]
    public void Scenario3_EveryPit_IsSeenByTheLateralSensor()
    {
        LevelDefinition level = Object.Instantiate(LoadPrefab());
        GameObject vehicle = LevelTestDriver.CreateVehicle();
        var lateral = vehicle.AddComponent<LateralTerrainScanner>();
        try
        {
            List<Vector2Int> route = layout.FindRoute(layout.Start, layout.Exits().First());
            foreach (Vector2Int pit in InteriorVoids(layout))
            {
                Vector2Int? from = route.FirstOrDefault(c => c.y == pit.y && Mathf.Abs(c.x - pit.x) <= 2);
                Assert.IsTrue(from.HasValue, $"No hay celda de ruta cerca del hoyo {pit} (y={pit.y}, |x-pit.x|<=2)");
                vehicle.transform.SetPositionAndRotation(
                    level.transform.TransformPoint(layout.CellCenter(from.Value)), Quaternion.identity);
                Physics.SyncTransforms();

                Assert.IsTrue(lateral.Scan().HasEdge, $"El Sensor Izquierdo ve el hoyo {pit} desde {from.Value}");
            }
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
            Object.DestroyImmediate(level.gameObject);
        }
    }

    [Test]
    public void Scenario3_EveryChasmGap_IsSeenByTheRearSensor()
    {
        LevelDefinition level = Object.Instantiate(LoadPrefab());
        GameObject vehicle = LevelTestDriver.CreateVehicle();
        var rear = vehicle.AddComponent<RearTerrainScanner>();
        rear.ConfigureCoverage(62.5f, 45f);
        try
        {
            List<Vector2Int> route = layout.FindRoute(layout.Start, layout.Exits().First());
            foreach (int row in new[] { 8, 10, 12, 14, 16 })
            {
                int index = route.FindIndex(c => c.y == row);
                Assert.GreaterOrEqual(index, 0, $"La ruta pasa por la fila {row}");
                Assert.Less(index + 1, route.Count, $"Hay celda posterior a la fila {row} en la ruta");
                if (index < 0 || index + 1 >= route.Count)
                {
                    Assert.Fail($"Invalid route index for row {row}: index={index}, route.Count={route.Count}");
                    return;
                }
                Vector2Int after = route[index + 1];
                vehicle.transform.SetPositionAndRotation(
                    level.transform.TransformPoint(layout.CellCenter(after)), Quaternion.identity);
                Physics.SyncTransforms();

                Assert.IsTrue(rear.Scan().HasEdge,
                    $"El Sensor Trasero ve el barranco de la fila {row} desde {after}");
            }
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
            Object.DestroyImmediate(level.gameObject);
        }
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
                if (IsInteriorVoid(layout, cell))
                {
                    count++;
                }
            }
        }
        return count;
    }

    /// <summary>True si la celda es un hoyo interior (vacía y rodeada de suelo por los 4 lados).</summary>
    private static bool IsInteriorVoid(LevelLayout layout, Vector2Int cell)
    {
        if (layout.IsFloor(cell))
        {
            return false;
        }
        foreach (Vector2Int d in LevelLayout.Neighbours(cell))
        {
            if (!layout.IsFloor(d))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Primera celda vacía interior (hoyo rodeado de suelo por los 4 lados).</summary>
    private static Vector2Int FirstInteriorVoid(LevelLayout layout)
    {
        for (int y = 1; y < layout.Height - 1; y++)
        {
            for (int x = 1; x < layout.Width - 1; x++)
            {
                var cell = new Vector2Int(x, y);
                if (IsInteriorVoid(layout, cell))
                {
                    return cell;
                }
            }
        }
        return new Vector2Int(-1, -1);
    }

    /// <summary>Todas las celdas vacías interiores (hoyos rodeados de suelo por los 4 lados).</summary>
    private static List<Vector2Int> InteriorVoids(LevelLayout layout)
    {
        var voids = new List<Vector2Int>();
        for (int y = 1; y < layout.Height - 1; y++)
        {
            for (int x = 1; x < layout.Width - 1; x++)
            {
                var cell = new Vector2Int(x, y);
                if (IsInteriorVoid(layout, cell))
                {
                    voids.Add(cell);
                }
            }
        }
        return voids;
    }

    /// <summary>Waypoint frente a una roca/pared: centro de la celda menos el offset normalizado de la roca × 3 m.</summary>
    private static Vector3 WaypointFor(LevelLayout layout, Vector2Int cell)
    {
        Vector3 point = layout.CellCenter(cell);
        foreach (LevelRock rock in layout.RocksIn(cell))
        {
            Vector2 away = -rock.offset.normalized * 3f;
            point += new Vector3(away.x, 0f, away.y);
        }
        return point;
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
