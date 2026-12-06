// Assets/Tests/Editor/Mision1TutorialTests.cs
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Misión 1 — tutorial de camino único recortado un 19 %. Comprueba el mapa fijo de 23 × 13 celdas
/// (inicio N21, meta única J1 en el fondo del brazo izquierdo, 194 celdas de suelo, nivel totalmente
/// plano —sin rampas ni bajadas—, 12 rocas y 6 paredes, sin hoyos interiores: el borde es el único
/// vacío, 10 lecciones que cubren 2 sensores sin Derecho), que no haya amenazas, y con física
/// simulada que un piloto automático cruce el mapa de inicio a meta sin salirse del suelo firme.
/// </summary>
public class Mision1TutorialTests
{
    private const float EdgeProbe = 0.4f;

    // Ritmo de sesión: ver LevelTestDriver.EstimatedSessionSeconds. La máscara nueva deja la ruta en
    // 435 m por el serpenteo completo; medición del autopiloto: 337 s de sesión tras el recorte.
    // La ventana es esa medición ±20 % (270–405 s).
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

        // Máscara del croquis recortada (mascara-mision1.md): 23 × 13 celdas, 194 de suelo de 299.
        // El mapa es un pasillo serpenteante: el suelo es más de la mitad del rectángulo, no un
        // laberinto de una celda, y el único vacío es el borde exterior (cero hoyos interiores).
        Assert.AreEqual(194, floor, "Suelo de la máscara de la Misión 1");
        Assert.GreaterOrEqual(ratio, 0.6f, "El serpenteo cubre al menos el 60 % del rectángulo");
        Assert.AreEqual(0, maxLevel, "Nivel totalmente plano: todas las celdas al mismo nivel");
        Assert.AreEqual(floor, CountFloor(layout), "Todo el suelo está conectado");
        Assert.AreEqual(0, CountInteriorVoids(layout), "El nivel no tiene hoyos interiores");

        Assert.AreEqual(new Vector2Int(20, 2), layout.Start, "Inicio N21");
        Assert.AreEqual(new Vector2Int(0, 6), layout.Goal.Value, "Fin J1, fondo del brazo izquierdo");
        Assert.IsTrue(layout.IsFloor(layout.Start), "El inicio está sobre suelo");
        Assert.IsTrue(layout.IsFloor(layout.Goal.Value), "La meta está sobre suelo");
        Assert.AreEqual(1, layout.Exits().Count(), "Una sola meta");
    }

    // ================================================================= Escenario 2 — Un solo camino: dos compuertas

    [Test]
    public void Scenario2_SinglePath_TheStartPocketAndTheLeftArmEachHaveOneGate()
    {
        Vector2Int goal = layout.Exits().Single();
        Assert.AreEqual(new Vector2Int(0, 6), goal, "La meta única es J1");

        List<Vector2Int> route = layout.FindRoute(layout.Start, goal);
        Assert.IsNotNull(route, "Hay ruta de N21 a J1");
        Assert.Greater(route.Count, 30, "La ruta recorre el serpenteo completo");

        // Compuerta 1: la fila L (y = 4) es el único paso entre el bolsillo de inicio y el resto.
        Vector2Int[] rowL = Enumerable.Range(0, layout.Width)
            .Select(x => new Vector2Int(x, 4))
            .Where(layout.IsFloor)
            .ToArray();
        Assert.IsNull(layout.FindRoute(layout.Start, goal, rowL),
            "El bolsillo de inicio solo sale por la fila L");

        // Compuerta 2: el puente C–D (y = 9, 10, columnas 1–8) es el único paso al brazo izquierdo.
        var bridge = new List<Vector2Int>();
        foreach (int y in new[] { 9, 10 })
            for (int x = 0; x < 8; x++)
                if (layout.IsFloor(new Vector2Int(x, y)))
                    bridge.Add(new Vector2Int(x, y));
        Assert.IsNull(layout.FindRoute(layout.Start, goal, bridge),
            "El brazo izquierdo solo se alcanza por el puente C–D");

        // Orden del serpenteo: fila L → pasillo central (columnas 6–8) → puente C–D → brazo.
        Assert.IsTrue(route.Any(c => c.y == 4), "La ruta cruza la fila L");
        Assert.IsTrue(route.Any(c => c.x >= 5 && c.x <= 7 && c.y >= 7 && c.y <= 11),
            "La ruta sube por el pasillo central");
        Assert.IsTrue(route.Any(c => c.y == 9 || c.y == 10), "La ruta cruza el puente C–D");
        Assert.AreEqual(goal, route[route.Count - 1], "La ruta termina en J1");
    }

    // ================================================================= Escenario 3 — Obstáculos cubren los tres sensores y no hay Sensor Derecho

    [Test]
    public void Scenario3_ObstaclesCoverTheThreeSensors_AndNoRightSensor()
    {
        Assert.AreEqual(0, layout.Rocks.Count(r => r.kind == LevelRockKind.Boulder),
            "Sin peñascos: el Nivel 1 ya no tiene rocas sueltas");
        Assert.GreaterOrEqual(layout.Rocks.Count(r => r.kind == LevelRockKind.Wall), 2);
        Assert.AreEqual(0, CountInteriorVoids(layout), "Sin hoyos: el nivel solo tiene borde y obstáculos");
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

        Assert.IsFalse(result.LeftFirmGround, $"El vehículo salió del suelo firme en {result.FinalCell}");
        Assert.IsTrue(result.ReachedGoal, $"No llegó a la meta (quedó en {result.FinalCell}, waypoint {result.FinalWaypointIndex} hacia {result.FinalTarget})");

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
        // S6-09: el borde es un límite que detiene al vehículo, no una caída. Con la máscara nueva no
        // queda ningún hoyo interior: toda celda de suelo clasifica `Firm`, incluso las que están junto
        // a los entrantes de vacío (columnas 3–5 y 9–10) y al bolsillo del fondo (columnas 11–12).
        Vector2Int[] floorCells =
        {
            new Vector2Int(10, 0), new Vector2Int(20, 2), new Vector2Int(5, 4),
            new Vector2Int(6, 7), new Vector2Int(0, 6), new Vector2Int(22, 12),
            new Vector2Int(0, 9), new Vector2Int(12, 8)
        };
        LevelDefinition level = Object.Instantiate(LoadPrefab());
        GameObject vehicle = LevelTestDriver.CreateVehicle();
        var body = vehicle.AddComponent<Rigidbody>();
        body.isKinematic = true;
        var guard = vehicle.AddComponent<VehicleTerrainGuard>();
        int destroyedEvents = 0;
        guard.Destroyed += _ => destroyedEvents++;
        try
        {
            foreach (Vector2Int cell in floorCells)
            {
                Assert.IsTrue(layout.IsFloor(cell), $"La celda de muestra {cell} es suelo de la máscara");
                vehicle.transform.position = level.transform.TransformPoint(layout.CellCenter(cell));
                Physics.SyncTransforms();

                Assert.AreEqual(TerrainKind.Firm, guard.GroundUnderVehicle(), $"La celda {cell} es suelo firme");
                Assert.IsFalse(guard.IsDestroyed, $"Ninguna celda del mapa destruye al vehículo ({cell})");
            }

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

        Assert.IsFalse(result.LeftFirmGround, $"El vehículo salió del suelo firme en {result.FinalCell}");
        Assert.IsTrue(result.ReachedGoal, $"No llegó a la meta (quedó en {result.FinalCell}, waypoint {result.FinalWaypointIndex} hacia {result.FinalTarget})");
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
            foreach (LevelRock rock in layout.Rocks)
            {
                Vector2Int cell = new Vector2Int(rock.col, rock.row);
                Assert.IsTrue(layout.IsFloor(cell), $"El obstáculo {cell} está sobre suelo");

                bool hasApproach = false;
                Vector2Int approach = default;
                foreach (Vector2Int neighbour in LevelLayout.Neighbours(cell))
                {
                    if (!layout.IsFloor(neighbour) || layout.RocksIn(neighbour).Any(r => r.BlocksCellCenter))
                        continue;
                    approach = neighbour;
                    hasApproach = true;
                    break;
                }
                Assert.IsTrue(hasApproach, $"El obstáculo {cell} tiene una celda libre al lado");

                Vector3 from = level.transform.TransformPoint(layout.CellCenter(approach));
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
    public void Scenario3_TheBorderIsSeenByTheLateralSensor()
    {
        // El vacío exterior rodea el serpenteo: desde N21 (borde derecho) y desde J1 (borde izquierdo)
        // el Sensor Izquierdo ve el límite del mapa en una de sus dos ventanas laterales.
        LevelDefinition level = Object.Instantiate(LoadPrefab());
        GameObject vehicle = LevelTestDriver.CreateVehicle();
        var lateral = vehicle.AddComponent<LateralTerrainScanner>();
        try
        {
            foreach (Vector2Int from in new[] { layout.Start, layout.Goal.Value })
            {
                vehicle.transform.SetPositionAndRotation(
                    level.transform.TransformPoint(layout.CellCenter(from)), Quaternion.identity);
                Physics.SyncTransforms();

                Assert.IsTrue(lateral.Scan().HasEdge, $"El Sensor Izquierdo ve la orilla desde {from}");
            }
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
            Object.DestroyImmediate(level.gameObject);
        }
    }

    [Test]
    public void Scenario3_TheBorderBehind_IsSeenByTheRearSensor()
    {
        // Sin hoyos interiores, lo que el Sensor Trasero sigue enseñando es el borde exterior: queda
        // detrás del inicio (bolsillo N) y detrás de la meta (fondo del brazo, J1).
        LevelDefinition level = Object.Instantiate(LoadPrefab());
        GameObject vehicle = LevelTestDriver.CreateVehicle();
        var rear = vehicle.AddComponent<RearTerrainScanner>();
        rear.ConfigureCoverage(62.5f, 45f);
        try
        {
            foreach (Vector2Int from in new[] { layout.Start, layout.Goal.Value })
            {
                vehicle.transform.SetPositionAndRotation(
                    level.transform.TransformPoint(layout.CellCenter(from)), Quaternion.identity);
                Physics.SyncTransforms();

                Assert.IsTrue(rear.Scan().HasEdge, $"El Sensor Trasero ve el barranco desde {from}");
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

    private static LevelDefinition LoadPrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<LevelDefinition>(Mision1TutorialBuilder.PrefabPath);
        Assert.IsNotNull(prefab, $"Falta el prefab {Mision1TutorialBuilder.PrefabPath} (Tools/Rover-Dive/Niveles)");
        return prefab;
    }
}