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

    /// <summary>Vehículo de prueba: la caja del chasis de Rover_Vehicle.</summary>
    public static GameObject CreateVehicle()
    {
        var vehicle = new GameObject("Vehicle_Level_Test");
        var box = vehicle.AddComponent<BoxCollider>();
        box.size = new Vector3(2.4f, 2f, 3.5f);
        box.center = new Vector3(0f, 1f, 0f);
        return vehicle;
    }

    public struct DriveResult
    {
        public bool Destroyed;
        public bool ReachedGoal;
        public float DriveSeconds;
        public float RouteMeters;
        public Vector3 FinalPosition;
        public Vector2Int FinalCell;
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
            List<Vector2Int> route = layout.FindRoute(layout.Start, exit);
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
                    movement.CurrentMarcha = Marcha.Dos;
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
}
