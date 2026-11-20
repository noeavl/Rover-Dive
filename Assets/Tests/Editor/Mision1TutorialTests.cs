// Assets/Tests/Editor/Mision1TutorialTests.cs
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S4-06 — Misión 1, tutorial escarpado. Comprueba el mapa fijo (inicio, metas, sin trampas, varias
/// salidas), que no haya amenazas, que cada filo sea legible con los sensores y, con física simulada,
/// que un piloto automático cruce el mapa de inicio a meta sin caer, siempre igual y en 5–8 minutos.
/// </summary>
public class Mision1TutorialTests
{
    private const float Dt = 0.02f;
    private const float EdgeProbe = 0.4f;

    // Modelo de ritmo de un jugador que ya conoce las mecánicas: conduce en Marcha 2 y cada
    // ScanEveryMeters se detiene, gira 90° para apuntar un lateral, escanea con el Sensor Izquierdo y
    // vuelve a girar (S1-06/S3-03/S3-07).
    private const float ScanEveryMeters = 24f;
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

    // ================================================================= Escenario 1 — Mapa fijo, de inicio a meta

    [Test]
    public void Scenario1_TheMapIsFixed_IdenticalEveryTime()
    {
        LevelLayout again = Mision1TutorialLayout.Create();

        CollectionAssert.AreEqual(layout.Rows.ToArray(), again.Rows.ToArray());
        Assert.AreEqual(layout.Rocks.Count, again.Rocks.Count);
        Assert.AreEqual(layout.Start, again.Start);
    }

    [Test]
    public void Scenario1_StartIsClear_AndEveryExitIsReachable()
    {
        Assert.AreEqual(0, layout.LevelOf(layout.Start), "El inicio está en el nivel más alto");
        Assert.AreEqual(1, layout.Start.y, "El inicio está al sur del mapa");

        HashSet<Vector2Int> reachable = layout.ReachableFrom(layout.Start);
        Vector2Int[] exits = layout.Exits().ToArray();
        Assert.GreaterOrEqual(exits.Length, 3, "Laberinto con varias salidas");
        foreach (Vector2Int exit in exits)
        {
            Assert.IsTrue(reachable.Contains(exit), $"Salida {exit} alcanzable");
            Assert.IsNotNull(layout.FindRoute(layout.Start, exit), $"Ruta conducible a la salida {exit}");
        }
    }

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

    [Test]
    public void Rule5_SeveralWaysOut_NotASingleCorridor()
    {
        Vector2Int exit = layout.Exits().First();
        List<Vector2Int> shortest = layout.FindRoute(layout.Start, exit);

        // Se bloquea la ruta más corta en el tramo medio (filas 8–14) y en el alto (17–24): en cada tramo
        // debe existir otra ruta (brazos oeste/este del cruce en T y rutas oeste/este hacia el norte).
        foreach (RangeInt band in new[] { new RangeInt(8, 7), new RangeInt(17, 8) })
        {
            var blocked = new HashSet<Vector2Int>(shortest.Where(c => c.y >= band.start && c.y < band.end));
            Assert.IsNotEmpty(blocked);
            bool anyExit = layout.Exits().Any(e => layout.FindRoute(layout.Start, e, blocked) != null);
            Assert.IsTrue(anyExit, $"Sin la ruta corta entre las filas {band.start} y {band.end - 1} debe quedar otro camino");
        }

        Assert.AreEqual(3, layout.Exits().Count(), "Tres salidas");
    }

    // ================================================================= Escenario 2 — Escarpado, sin amenazas

    [Test]
    public void Scenario2_TheMapHasCliffsStepsAndRocks()
    {
        int steps = 0;
        int ledges = 0;
        foreach (Vector2Int cell in layout.ReachableFrom(layout.Start))
        {
            foreach (Vector2Int next in LevelLayout.Neighbours(cell))
            {
                LevelEdge edge = layout.EdgeBetween(cell, next);
                if (edge == LevelEdge.StepDown) steps++;
                if (edge == LevelEdge.Cliff && layout.IsFloor(next)) ledges++;
            }
        }

        Assert.GreaterOrEqual(steps, 4, "Escalones de 0.5 m");
        Assert.GreaterOrEqual(ledges, 2, "Cornisas de 1 m o más junto al recorrido");
        Assert.GreaterOrEqual(layout.Rocks.Count, 3, "Rocas obstructoras");
    }

    [Test]
    public void Scenario2_ThePrefabHasNoThreats()
    {
        LevelDefinition prefab = LoadPrefab();

        Assert.IsFalse(prefab.HasThreats, "El tutorial no admite amenazas");
        Assert.AreEqual(1, prefab.MissionNumber);
        Assert.IsEmpty(prefab.GetComponentsInChildren<RearSensorMonster>(true), "Sin monstruo");
        Assert.IsEmpty(prefab.GetComponentsInChildren<ProvisionalInterested>(true), "Sin Interesados");
        Assert.IsEmpty(prefab.GetComponentsInChildren<Rigidbody>(true), "Sin objetos móviles ni reactivos");
    }

    [Test]
    public void Scenario2_ActiveTutorial_DisablesTheProvisionalThreats()
    {
        LevelDefinition level = Object.Instantiate(LoadPrefab());
        try
        {
            LevelSession.Install(level, null);
            Assert.IsFalse(LevelSession.AllowsThreats, "CabinTestRig no debe crear monstruo ni Interesados");

            LevelSession.Reset();
            Assert.IsTrue(LevelSession.AllowsThreats, "Sin nivel, la escena de pruebas conserva sus provisionales");
        }
        finally
        {
            Object.DestroyImmediate(level.gameObject);
        }
    }

    // ================================================================= Prefab = mapa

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

    // ================================================================= Escenario 3 — Terreno legible en sensores

    [Test]
    public void Scenario3_EveryCliffSide_IsWhereTheTerrainSaysAndInsideSensorCoverage()
    {
        LevelDefinition level = Object.Instantiate(LoadPrefab());
        GameObject vehicle = CreateVehicle();
        var lateral = vehicle.AddComponent<LateralTerrainScanner>();
        try
        {
            Physics.SyncTransforms();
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

                    // Vehículo en el centro de la celda, con el borde a su derecha (lateral del sensor).
                    Vector2Int d = next - cell;
                    float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg - 90f;
                    vehicle.transform.SetPositionAndRotation(
                        level.transform.TransformPoint(layout.CellCenter(cell)),
                        Quaternion.Euler(0f, yaw, 0f));
                    Physics.SyncTransforms();

                    float half = layout.CellSize * 0.5f;
                    TerrainKind inside = TerrainGround.Classify(vehicle.transform, half - EdgeProbe, 0f, ~0);
                    TerrainKind outside = TerrainGround.Classify(vehicle.transform, half + EdgeProbe, 0f, ~0);

                    Assert.AreEqual(TerrainKind.Firm, inside, $"{cell}→{next}: antes del borde hay suelo");
                    Assert.AreEqual(edge == LevelEdge.Cliff ? TerrainKind.Cliff : TerrainKind.Firm, outside,
                        $"{cell}→{next}: {(edge == LevelEdge.Cliff ? "barranco: se dibuja y mata" : "escalón: firme, no se dibuja")}");
                    Assert.IsTrue(lateral.IsInCoverage(new Vector3(half + EdgeProbe, 0f, 0f)),
                        $"{cell}→{next}: el borde cae dentro de la cobertura lateral");
                    checkedSides++;
                }
            }

            Assert.Greater(checkedSides, 100);
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
            Object.DestroyImmediate(level.gameObject);
        }
    }

    [Test]
    public void Scenario3_AtTheStart_RearSensorSeesTheCliffAndFrontSensorSeesTheRock()
    {
        LevelDefinition level = Object.Instantiate(LoadPrefab());
        GameObject vehicle = CreateVehicle();
        var rear = vehicle.AddComponent<RearTerrainScanner>();
        rear.ConfigureCoverage(62.5f, 45f);
        var front = vehicle.AddComponent<FrontTrackDetector>();
        try
        {
            level.PlaceAtStart(vehicle.transform);

            TerrainEdgeScan scan = rear.Scan();
            Assert.IsTrue(scan.HasEdge, "Barranco detrás del inicio");
            int back = Enumerable.Range(0, scan.SampleCount).First(i => Mathf.Approximately(scan.GetAngle(i), 180f));
            Assert.AreEqual(layout.CellSize * 0.5f, scan.GetEdgeDistance(back), 0.15f, "A media celda detrás");

            Assert.IsTrue(front.TryDetectObstacle(FrontTrack.Left, 200f, out float left), "Roca al frente (oruga izquierda)");
            Assert.IsTrue(front.TryDetectObstacle(FrontTrack.Right, 200f, out float right), "Roca al frente (oruga derecha)");
            Assert.AreEqual(33f, left, 1.5f);
            Assert.AreEqual(33f, right, 1.5f);
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
            Object.DestroyImmediate(level.gameObject);
        }
    }

    // ================================================================= Escenarios 4 y 6 — Cruce constante en 5–8 min

    [Test]
    public void Scenario4And6_AutopilotCrossesToEveryExit_WithoutFalling_InFiveToEightMinutes()
    {
        foreach (Vector2Int exit in layout.Exits())
        {
            DriveResult result = DriveRoute(exit);

            Assert.IsFalse(result.Destroyed, $"Salida {exit}: el vehículo cayó en {result.FinalCell}");
            Assert.IsTrue(result.ReachedGoal, $"Salida {exit}: no llegó a la meta (quedó en {result.FinalCell})");

            float session = EstimatedSessionSeconds(result);
            Assert.GreaterOrEqual(session, MinSessionSeconds, $"Salida {exit}: sesión de {session:F0} s");
            Assert.LessOrEqual(session, MaxSessionSeconds, $"Salida {exit}: sesión de {session:F0} s");
            TestContext.WriteLine($"Salida {exit}: {result.RouteMeters:F0} m, conducción {result.DriveSeconds:F0} s, sesión estimada {session:F0} s");
        }
    }

    [Test]
    public void Scenario4_TheSameCrossingIsRepeatable()
    {
        Vector2Int exit = layout.Exits().First();

        DriveResult first = DriveRoute(exit);
        DriveResult second = DriveRoute(exit);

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

    private static LevelDefinition LoadPrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<LevelDefinition>(Mision1TutorialBuilder.PrefabPath);
        Assert.IsNotNull(prefab, $"Falta el prefab {Mision1TutorialBuilder.PrefabPath} (Tools/Rover-Dive/Niveles)");
        return prefab;
    }

    private static GameObject CreateVehicle()
    {
        var vehicle = new GameObject("Vehicle_S4-06_Test");
        var box = vehicle.AddComponent<BoxCollider>();
        box.size = new Vector3(2.4f, 2f, 3.5f);
        box.center = new Vector3(0f, 1f, 0f);
        return vehicle;
    }

    private struct DriveResult
    {
        public bool Destroyed;
        public bool ReachedGoal;
        public float DriveSeconds;
        public float RouteMeters;
        public Vector3 FinalPosition;
        public Vector2Int FinalCell;
    }

    private float EstimatedSessionSeconds(DriveResult result)
    {
        SensorConfig lateral = SensorConfig.CreateDefault(SensorType.Izquierdo);
        var settings = ScriptableObject.CreateInstance<VehicleMovementSettings>();
        float turnSpeed = settings.BaseTurnSpeed;
        Object.DestroyImmediate(settings);
        float scanCycle = 2f * (90f / turnSpeed) + lateral.scanDuration + 2f * lateral.screenFocusDuration;
        int scans = Mathf.CeilToInt(result.RouteMeters / ScanEveryMeters);
        return result.DriveSeconds + scans * scanCycle;
    }

    /// <summary>
    /// Piloto automático: sigue la ruta más corta hacia <paramref name="exit"/> con los mismos mandos del
    /// jugador (giro en el sitio en Marcha 1, avance en Marcha 2), con física simulada.
    /// </summary>
    private DriveResult DriveRoute(Vector2Int exit)
    {
        SimulationMode previousMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        LevelDefinition level = Object.Instantiate(LoadPrefab());
        GameObject vehicle = CreateVehicle();
        Rigidbody body = vehicle.AddComponent<Rigidbody>();
        body.mass = 800f;
        var movement = vehicle.AddComponent<VehicleMovementController>();
        var settings = ScriptableObject.CreateInstance<VehicleMovementSettings>();
        movement.Settings = settings;
        movement.EnforceRigidbodySetup();
        var guard = vehicle.AddComponent<VehicleTerrainGuard>();

        try
        {
            level.PlaceAtStart(vehicle.transform);
            List<Vector2Int> route = layout.FindRoute(layout.Start, exit);
            List<Vector3> waypoints = Waypoints(route).Select(p => level.transform.TransformPoint(p)).ToList();
            float meters = 0f;
            Vector3 previous = vehicle.transform.position;
            foreach (Vector3 w in waypoints)
            {
                meters += Vector2.Distance(new Vector2(previous.x, previous.z), new Vector2(w.x, w.z));
                previous = w;
            }

            int steps = 0;
            const int maxSteps = 60000;
            int index = 0;
            while (index < waypoints.Count && steps < maxSteps && !guard.IsDestroyed)
            {
                if (level.IsInsideAnyGoal(vehicle.transform.position) && index == waypoints.Count - 1)
                {
                    break;
                }

                Vector3 target = waypoints[index];
                Vector3 to = target - vehicle.transform.position;
                to.y = 0f;
                float distance = to.magnitude;
                Vector3 forward = vehicle.transform.forward;
                forward.y = 0f;
                if (distance < 0.5f || (distance < 2f && Vector3.Dot(to, forward) < 0f))
                {
                    index++;
                    continue;
                }

                float error = Vector3.SignedAngle(forward, to, Vector3.up);
                bool turning = Mathf.Abs(error) > (distance > 3f ? 2f : 6f) ||
                               (movement.CurrentDirection != DireccionPalanca.Frente && Mathf.Abs(error) > 0.75f);
                if (turning)
                {
                    movement.CurrentMarcha = Marcha.Uno;
                    movement.CurrentDirection = error > 0f ? DireccionPalanca.Derecha : DireccionPalanca.Izquierda;
                }
                else
                {
                    movement.CurrentMarcha = distance < 2f ? Marcha.Uno : Marcha.Dos;
                    movement.CurrentDirection = DireccionPalanca.Frente;
                }

                if (guard.EvaluateTerrain())
                {
                    break;
                }

                movement.ApplyMovementStep(Dt);
                Physics.Simulate(Dt);
                steps++;
            }

            guard.EvaluateTerrain();
            Vector3 local = level.transform.InverseTransformPoint(vehicle.transform.position);
            return new DriveResult
            {
                Destroyed = guard.IsDestroyed,
                ReachedGoal = !guard.IsDestroyed && level.IsInsideAnyGoal(vehicle.transform.position),
                DriveSeconds = steps * Dt,
                RouteMeters = meters,
                FinalPosition = vehicle.transform.position,
                FinalCell = new Vector2Int(Mathf.FloorToInt(local.x / layout.CellSize), Mathf.FloorToInt(local.z / layout.CellSize)),
            };
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
            Object.DestroyImmediate(settings);
            Object.DestroyImmediate(level.gameObject);
            Physics.simulationMode = previousMode;
        }
    }

    /// <summary>
    /// Puntos locales a seguir: el centro de cada celda donde la ruta gira o hay que esquivar una roca
    /// (por el lado libre del carril).
    /// </summary>
    private IEnumerable<Vector3> Waypoints(List<Vector2Int> route)
    {
        for (int i = 1; i < route.Count; i++)
        {
            Vector2Int cell = route[i];
            Vector3 point = layout.CellCenter(cell);
            bool hasRock = false;
            foreach (LevelRock rock in layout.RocksIn(cell))
            {
                Vector2 away = -rock.offset.normalized * 3f;
                point += new Vector3(away.x, 0f, away.y);
                hasRock = true;
            }

            bool last = i == route.Count - 1;
            bool corner = !last && (route[i + 1] - cell) != (cell - route[i - 1]);
            bool beforeRock = !last && layout.RocksIn(route[i + 1]).Any();
            bool afterRock = layout.RocksIn(route[i - 1]).Any();
            if (last || corner || hasRock || beforeRock || afterRock)
            {
                yield return point;
            }
        }
    }
}
