// Assets/Tests/Editor/LevelTestDriver.cs
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Piloto automático de pruebas para los niveles (S4-06, S4-07): conduce un vehículo de prueba por la ruta
/// más corta de un <see cref="LevelLayout"/> con los mismos mandos del jugador y física simulada, y estima
/// la duración de la sesión.
/// </summary>
public static class LevelTestDriver
{
    public const float Dt = 0.02f;

    /// <summary>Cada cuántos metros se detiene a escanear un jugador (alcance lateral del Sensor Izquierdo).</summary>
    public const float ScanEveryMeters = 24f;

    /// <summary>Vehículo de prueba: la caja del chasis de producción (3.68 × 4.28), la misma que escribe el
    /// constructor de la palanca de dirección (<c>DirectionLeverBuilder.cs:302-304</c>, commit 9215ec8); no
    /// la bajes a 2.4 × 3.5, que es la caja vieja de las pruebas de S4-05 (R12: el arnés mide con la huella real).</summary>
    public static GameObject CreateVehicle()
    {
        var vehicle = new GameObject("Vehicle_Level_Test");
        var box = vehicle.AddComponent<BoxCollider>();
        box.size = new Vector3(3.68f, 2.0f, 4.28f);
        box.center = new Vector3(0f, 1f, 0f);
        return vehicle;
    }

    public struct DriveResult
    {
        public bool ReachedGoal;

        /// <summary>
        /// True si en algún paso el centro del vehículo pisó una celda sin suelo (salió del terreno firme).
        /// Es lo que el arnés sí puede medir tras S6-09: la orilla ya no destruye al vehículo, pero el
        /// límite del borde debe mantenerlo sobre el suelo firme de principio a fin. Sustituye al viejo
        /// <c>Destroyed</c>, que quedó siempre en falso al desaparecer la muerte por terreno.
        /// </summary>
        public bool LeftFirmGround;
        public float DriveSeconds;
        public float RouteMeters;
        public Vector3 FinalPosition;
        public Vector2Int FinalCell;

        /// <summary>Índice del waypoint que el piloto seguía al terminar (diagnóstico de atascos).</summary>
        public int FinalWaypointIndex;

        /// <summary>Waypoint que el piloto seguía al terminar (diagnóstico de atascos).</summary>
        public Vector3 FinalTarget;
    }

    /// <summary>
    /// Duración estimada de la sesión de un jugador que ya conoce las mecánicas: el tiempo de conducción del
    /// piloto más un ciclo de escaneo cada <see cref="ScanEveryMeters"/> (girar 90° y volver, escanear con el
    /// Sensor Izquierdo, acercarse y alejarse de la pantalla).
    /// </summary>
    public static float EstimatedSessionSeconds(DriveResult result)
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
    public static DriveResult DriveRoute(LevelLayout layout, LevelDefinition prefab, Vector2Int exit)
        => DriveRoute(layout, prefab, exit, null);

    /// <summary>
    /// Igual que <see cref="DriveRoute(LevelLayout, LevelDefinition, Vector2Int)"/> pero siguiendo una ruta
    /// dada (p. ej. <see cref="FindSmoothRoute"/>); con null usa la ruta más corta del mapa.
    /// </summary>
    public static DriveResult DriveRoute(LevelLayout layout, LevelDefinition prefab, Vector2Int exit, List<Vector2Int> routeOverride)
    {
        SimulationMode previousMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        LevelDefinition level = Object.Instantiate(prefab);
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
            List<Vector2Int> route = routeOverride ?? layout.FindRoute(layout.Start, exit);
            List<Vector3> waypoints = Waypoints(layout, route).Select(p => level.transform.TransformPoint(p)).ToList();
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
            bool leftFirmGround = false;
            while (index < waypoints.Count && steps < maxSteps && !guard.IsDestroyed)
            {
                // La llegada se mide como la mide el juego (radio de victoria, ~20 m), no como «estar
                // dentro del volumen del faro»: con la cabina a tamaño real el chasis no cabe en la caja
                // del faro aunque la misión ya esté ganada.
                if (level.IsWithinVictoryRadius(vehicle.transform.position))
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
                    movement.CurrentMarcha = Marcha.Dos;
                    movement.CurrentDirection = error > 0f ? DireccionPalanca.Derecha : DireccionPalanca.Izquierda;
                }
                else
                {
                    movement.CurrentMarcha = distance < 2f ? Marcha.Uno : Marcha.Dos;
                    movement.CurrentDirection = DireccionPalanca.Frente;
                }

                movement.ApplyMovementStep(Dt);
                Physics.Simulate(Dt);
                steps++;

                // El centro del vehículo nunca debería salir del suelo firme: el límite del borde frena el
                // paso motriz (S6-09). Si lo hace, el límite falló y el arnés debe poder decirlo.
                if (!layout.IsFloor(CellOf(layout, level.transform.InverseTransformPoint(vehicle.transform.position))))
                {
                    leftFirmGround = true;
                }
            }

            Vector3 local = level.transform.InverseTransformPoint(vehicle.transform.position);
            return new DriveResult
            {
                ReachedGoal = level.IsWithinVictoryRadius(vehicle.transform.position),
                LeftFirmGround = leftFirmGround,
                DriveSeconds = steps * Dt,
                RouteMeters = meters,
                FinalPosition = vehicle.transform.position,
                FinalCell = CellOf(layout, local),
                FinalWaypointIndex = index,
                FinalTarget = index < waypoints.Count ? waypoints[index] : Vector3.zero,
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
    /// Ruta que prefiere seguir recto (un jugador en una planicie no zigzaguea): como <see cref="LevelLayout.FindRoute"/>
    /// pero penaliza cada giro. Evita las celdas con una roca en el centro. Null si no hay ruta.
    /// </summary>
    public static List<Vector2Int> FindSmoothRoute(LevelLayout layout, Vector2Int from, Vector2Int to, float turnCost = 4f)
    {
        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
        var best = new Dictionary<(Vector2Int, int), float>();
        var previous = new Dictionary<(Vector2Int, int), (Vector2Int, int)>();
        var open = new SortedSet<(float cost, int id, Vector2Int cell, int dir)>(
            Comparer<(float cost, int id, Vector2Int cell, int dir)>.Create((a, b) =>
                a.cost != b.cost ? a.cost.CompareTo(b.cost) : a.id.CompareTo(b.id)));
        int counter = 0;
        for (int d = 0; d < 4; d++)
        {
            best[(from, d)] = d == 0 ? 0f : turnCost;
            open.Add((best[(from, d)], counter++, from, d));
        }

        while (open.Count > 0)
        {
            var current = open.Min;
            open.Remove(current);
            if (current.cost > best[(current.cell, current.dir)])
            {
                continue;
            }

            if (current.cell == to)
            {
                var route = new List<Vector2Int> { to };
                (Vector2Int cell, int dir) key = (current.cell, current.dir);
                while (previous.TryGetValue(key, out var back))
                {
                    key = back;
                    route.Add(key.cell);
                }

                route.Reverse();
                return route;
            }

            for (int d = 0; d < 4; d++)
            {
                Vector2Int next = current.cell + dirs[d];
                if (!layout.Moves(current.cell).Contains(next) || layout.RocksIn(next).Any(r => r.BlocksCellCenter))
                {
                    continue;
                }

                float cost = current.cost + 1f + (d == current.dir ? 0f : turnCost);
                if (!best.TryGetValue((next, d), out float known) || cost < known)
                {
                    best[(next, d)] = cost;
                    previous[(next, d)] = (current.cell, current.dir);
                    open.Add((cost, counter++, next, d));
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Puntos locales a seguir: el centro de cada celda donde la ruta gira o hay que esquivar una roca
    /// (por el lado libre del carril).
    /// </summary>
    public static IEnumerable<Vector3> Waypoints(LevelLayout layout, List<Vector2Int> route)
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

    /// <summary>Celda del mapa que contiene un punto local del nivel.</summary>
    private static Vector2Int CellOf(LevelLayout layout, Vector3 local)
        => new Vector2Int(Mathf.FloorToInt(local.x / layout.CellSize), Mathf.FloorToInt(local.z / layout.CellSize));
}
