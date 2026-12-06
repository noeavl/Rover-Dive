using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Tipo de roca del mapa.</summary>
public enum LevelRockKind
{
    /// <summary>Peñasco común: obstáculo infranqueable (S4-05).</summary>
    Boulder,

    /// <summary>La Roca (S4-07): obstáculo único con Atracción propia.</summary>
    LaRoca,

    /// <summary>Pared vertical infranqueable (S5-11, Tarea 4).</summary>
    Wall
}

/// <summary>Roca obstructora colocada a mano dentro de una celda del mapa (S4-06).</summary>
[Serializable]
public struct LevelRock
{
    public int col;
    public int row;

    [Tooltip("Desplazamiento (m) del centro de la roca respecto al centro de la celda: x = este, y = norte.")]
    public Vector2 offset;

    [Tooltip("Tamaño (m) de la roca: ancho, alto, fondo.")]
    public Vector3 size;

    [Tooltip("Giro (grados) de la roca sobre el eje vertical, solo estético.")]
    public float yaw;

    [Tooltip("Peñasco común o La Roca (S4-07).")]
    public LevelRockKind kind;

    [Tooltip("True solo en La Roca original. Todas las rocas del nivel miden lo mismo, así que su tamaño ya no la distingue.")]
    public bool original;

    public LevelRock(int col, int row, Vector2 offset, Vector3 size, float yaw = 0f, LevelRockKind kind = LevelRockKind.Boulder)
    {
        this.col = col;
        this.row = row;
        this.offset = offset;
        this.size = size;
        this.yaw = yaw;
        this.kind = kind;
        this.original = false;
    }

    /// <summary>True si la roca ocupa el centro de su celda (no se puede cruzar la celda por el centro).</summary>
    public bool BlocksCellCenter => offset.sqrMagnitude < 0.01f;
}

/// <summary>Punto del mapa donde el jugador descubre un sensor o una regla del terreno (S4-06).</summary>
[Serializable]
public struct LevelLesson
{
    public string id;
    public int col;
    public int row;
    public string description;
    public SensorType sensor;

    public LevelLesson(string id, int col, int row, string description, SensorType sensor = SensorType.Frente)
    {
        this.id = id;
        this.col = col;
        this.row = row;
        this.description = description;
        this.sensor = sensor;
    }
}

/// <summary>
/// Mapa fijo de un nivel en celdas cuadradas (S4-06). Cada celda es vacío (barranco) o suelo a un nivel
/// de altura; el nivel <c>n</c> está a <c>-n × StepHeight</c> metros. Entre dos celdas vecinas:
/// <list type="bullet">
/// <item>mismo nivel: se cruza libremente;</item>
/// <item>un nivel más abajo: escalón de 0.5 m, transitable solo bajando (el vehículo no sube escalones);</item>
/// <item>dos o más niveles de diferencia (≥ 1 m) o vacío: barranco, la caída destruye el vehículo (S4-05).</item>
/// </list>
/// Las filas se escriben de sur (fila 0) a norte; el norte es +Z del nivel. La meta es la celda
/// declarada en los datos o, si no hay, las celdas de la última fila con suelo (borde norte).
/// </summary>
public sealed class LevelLayout
{
    /// <summary>Altura (m) de un escalón entre niveles consecutivos.</summary>
    public const float StepHeight = 0.5f;

    private static readonly Vector2Int[] Directions =
    {
        new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0)
    };

    private readonly string[] rows;

    public LevelLayout(
        string id,
        float cellSize,
        string[] southToNorthRows,
        IEnumerable<LevelRock> rocks,
        IEnumerable<LevelLesson> lessons,
        IEnumerable<LevelRamp> ramps = null,
        Vector2Int? goal = null)
    {
        if (southToNorthRows == null || southToNorthRows.Length == 0)
        {
            throw new ArgumentException("El mapa necesita al menos una fila.", nameof(southToNorthRows));
        }

        Id = id;
        CellSize = cellSize;
        rows = southToNorthRows;
        Width = rows[0].Length;
        for (int r = 0; r < rows.Length; r++)
        {
            if (rows[r].Length != Width)
            {
                throw new ArgumentException($"La fila {r} mide {rows[r].Length} y debe medir {Width}.");
            }

            for (int c = 0; c < Width; c++)
            {
                if (rows[r][c] == 'S')
                {
                    Start = new Vector2Int(c, r);
                }
            }
        }

        Rocks = new List<LevelRock>(rocks ?? Array.Empty<LevelRock>());
        Lessons = new List<LevelLesson>(lessons ?? Array.Empty<LevelLesson>());
        Ramps = new List<LevelRamp>(ramps ?? Array.Empty<LevelRamp>());

        Goal = goal;
        if (Goal.HasValue && !IsFloor(Goal.Value))
        {
            throw new ArgumentException($"La meta {Goal.Value} debe estar sobre una celda de suelo.", nameof(goal));
        }

        // O(1) ramp lookup by low cell
        rampByCell = new Dictionary<Vector2Int, LevelRamp>(Ramps.Count);
        foreach (LevelRamp ramp in Ramps)
        {
            rampByCell[new Vector2Int(ramp.col, ramp.row)] = ramp;
        }
    }

    public string Id { get; }

    /// <summary>Lado (m) de cada celda.</summary>
    public float CellSize { get; }

    public int Width { get; }

    public int Height => rows.Length;

    /// <summary>Celda de inicio (marcada con 'S', nivel 0). El vehículo arranca mirando al norte.</summary>
    public Vector2Int Start { get; }

    /// <summary>
    /// Meta declarada en los datos, o null si se deduce de la última fila (borde norte). La Misión 1
    /// termina en un bolsillo interior (J1), así que su meta viene declarada.
    /// </summary>
    public Vector2Int? Goal { get; }

    public IReadOnlyList<LevelRock> Rocks { get; }

    public IReadOnlyList<LevelLesson> Lessons { get; }

    /// <summary>Rampas de 1 m transitables hacia arriba (S5-11).</summary>
    public IReadOnlyList<LevelRamp> Ramps { get; }

    private readonly Dictionary<Vector2Int, LevelRamp> rampByCell;

    /// <summary>True si la celda es el extremo bajo de una rampa.</summary>
    public bool IsRamp(Vector2Int cell) => rampByCell.ContainsKey(cell);

    /// <summary>Devuelve la rampa que empieza en <paramref name="cell"/>, o null si no hay.</summary>
    public LevelRamp? RampAt(Vector2Int cell)
    {
        if (rampByCell.TryGetValue(cell, out LevelRamp ramp))
        {
            return ramp;
        }
        return null;
    }

    /// <summary>Celda vecina hacia la que sube la rampa (extremo alto).</summary>
    public Vector2Int RampHighCell(Vector2Int cell)
    {
        if (!rampByCell.TryGetValue(cell, out LevelRamp ramp))
        {
            throw new InvalidOperationException($"Cell {cell} is not a ramp low cell.");
        }

        Vector2Int offset = ramp.direction switch
        {
            RampDirection.North => new Vector2Int(0, 1),
            RampDirection.East => new Vector2Int(1, 0),
            RampDirection.South => new Vector2Int(0, -1),
            RampDirection.West => new Vector2Int(-1, 0),
            _ => Vector2Int.zero
        };

        return cell + offset;
    }

    /// <summary>Nivel de altura de la celda alta de la rampa (subir = nivel menor).</summary>
    public int RampHighLevel(Vector2Int cell)
    {
        if (!rampByCell.TryGetValue(cell, out LevelRamp ramp))
        {
            throw new InvalidOperationException($"Cell {cell} is not a ramp low cell.");
        }
        return LevelOf(cell) - ramp.riseLevels;
    }

    /// <summary>Altura (m) del suelo de la celda baja de la rampa.</summary>
    public float RampLowHeight(Vector2Int cell) => FloorHeight(cell);

    /// <summary>Altura (m) del suelo de la celda alta de la rampa.</summary>
    public float RampHighHeight(Vector2Int cell)
    {
        if (!rampByCell.TryGetValue(cell, out LevelRamp ramp))
        {
            throw new InvalidOperationException($"Cell {cell} is not a ramp low cell.");
        }
        return RampLowHeight(cell) + ramp.riseLevels * StepHeight;
    }

    /// <summary>Filas tal como se escribieron (sur → norte).</summary>
    public IReadOnlyList<string> Rows => rows;

    public bool InBounds(Vector2Int cell) => cell.x >= 0 && cell.x < Width && cell.y >= 0 && cell.y < Height;

    /// <summary>True si la celda tiene suelo.</summary>
    public bool IsFloor(Vector2Int cell) => InBounds(cell) && rows[cell.y][cell.x] != '.';

    /// <summary>Nivel de altura de la celda (0 = el más alto), o -1 si es vacío.</summary>
    public int LevelOf(Vector2Int cell)
    {
        if (!IsFloor(cell))
        {
            return -1;
        }

        char ch = rows[cell.y][cell.x];
        return ch == 'S' ? 0 : ch - '0';
    }

    /// <summary>Altura (m) de la cara superior del suelo de la celda.</summary>
    public float FloorHeight(Vector2Int cell) => -LevelOf(cell) * StepHeight;

    /// <summary>Centro de la celda en el espacio local del nivel. En rampas devuelve la altura media.</summary>
    public Vector3 CellCenter(Vector2Int cell)
    {
        if (!IsFloor(cell))
        {
            return new Vector3((cell.x + 0.5f) * CellSize, 0f, (cell.y + 0.5f) * CellSize);
        }

        if (IsRamp(cell))
        {
            float midHeight = (RampLowHeight(cell) + RampHighHeight(cell)) * 0.5f;
            return new Vector3((cell.x + 0.5f) * CellSize, midHeight, (cell.y + 0.5f) * CellSize);
        }

        return new Vector3((cell.x + 0.5f) * CellSize, FloorHeight(cell), (cell.y + 0.5f) * CellSize);
    }

    /// <summary>Celdas de salida: la meta declarada, o las de la última fila (norte) con suelo.</summary>
    public IEnumerable<Vector2Int> Exits()
    {
        if (Goal.HasValue)
        {
            yield return Goal.Value;
            yield break;
        }

        for (int c = 0; c < Width; c++)
        {
            var cell = new Vector2Int(c, Height - 1);
            if (IsFloor(cell))
            {
                yield return cell;
            }
        }
    }

    public bool IsExit(Vector2Int cell)
        => Goal.HasValue ? cell == Goal.Value : cell.y == Height - 1 && IsFloor(cell);

    /// <summary>Rocas colocadas en la celda indicada.</summary>
    public IEnumerable<LevelRock> RocksIn(Vector2Int cell)
    {
        foreach (LevelRock rock in Rocks)
        {
            if (rock.col == cell.x && rock.row == cell.y)
            {
                yield return rock;
            }
        }
    }

    /// <summary>Clasificación del borde entre dos celdas vecinas, vista desde <paramref name="from"/>.</summary>
    public LevelEdge EdgeBetween(Vector2Int from, Vector2Int to)
    {
        if (!IsFloor(to))
        {
            return LevelEdge.Cliff;
        }

        // Ramp: traversable both ways between low cell and high cell.
        LevelRamp? fromRamp = RampAt(from);
        if (fromRamp != null && to == RampHighCell(from))
        {
            return LevelEdge.Open;
        }
        LevelRamp? toRamp = RampAt(to);
        if (toRamp != null && from == RampHighCell(to))
        {
            return LevelEdge.Open;
        }

        int delta = LevelOf(to) - LevelOf(from);
        if (delta == 0)
        {
            return LevelEdge.Open;
        }

        if (delta == 1)
        {
            return LevelEdge.StepDown;
        }

        if (delta == -1)
        {
            return LevelEdge.StepUp;
        }

        return delta > 0 ? LevelEdge.Cliff : LevelEdge.Wall;
    }

    /// <summary>Vecinas a las que el vehículo puede pasar desde <paramref name="cell"/> sin caer ni chocar.</summary>
    public IEnumerable<Vector2Int> Moves(Vector2Int cell)
    {
        if (!IsFloor(cell))
        {
            yield break;
        }

        foreach (Vector2Int d in Directions)
        {
            Vector2Int next = cell + d;
            LevelEdge edge = EdgeBetween(cell, next);
            if (edge == LevelEdge.Open || edge == LevelEdge.StepDown)
            {
                yield return next;
            }
        }
    }

    /// <summary>Las cuatro vecinas de una celda (norte, este, sur, oeste), existan o no.</summary>
    public static IEnumerable<Vector2Int> Neighbours(Vector2Int cell)
    {
        foreach (Vector2Int d in Directions)
        {
            yield return cell + d;
        }
    }

    /// <summary>Celdas alcanzables desde <paramref name="from"/> conduciendo.</summary>
    public HashSet<Vector2Int> ReachableFrom(Vector2Int from)
    {
        var seen = new HashSet<Vector2Int> { from };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            foreach (Vector2Int next in Moves(queue.Dequeue()))
            {
                if (seen.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return seen;
    }

    /// <summary>
    /// Ruta más corta (en celdas) desde <paramref name="from"/> hasta <paramref name="to"/>, evitando las
    /// celdas con una roca en el centro y las de <paramref name="avoid"/>. Null si no hay ruta.
    /// </summary>
    public List<Vector2Int> FindRoute(Vector2Int from, Vector2Int to, ICollection<Vector2Int> avoid = null)
    {
        var previous = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            Vector2Int cell = queue.Dequeue();
            if (cell == to)
            {
                var route = new List<Vector2Int> { to };
                while (route[route.Count - 1] != from)
                {
                    route.Add(previous[route[route.Count - 1]]);
                }

                route.Reverse();
                return route;
            }

            foreach (Vector2Int next in Moves(cell))
            {
                if (previous.ContainsKey(next) || HasCenteredRock(next) || (avoid != null && avoid.Contains(next)))
                {
                    continue;
                }

                previous[next] = cell;
                queue.Enqueue(next);
            }
        }

        return null;
    }

    private bool HasCenteredRock(Vector2Int cell)
    {
        foreach (LevelRock rock in RocksIn(cell))
        {
            if (rock.BlocksCellCenter)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Tipo de borde entre dos celdas vecinas.</summary>
public enum LevelEdge
{
    /// <summary>Mismo nivel: se cruza libremente.</summary>
    Open,

    /// <summary>Escalón de 0.5 m hacia abajo: transitable.</summary>
    StepDown,

    /// <summary>Escalón de 0.5 m hacia arriba: el vehículo choca (no lo sube).</summary>
    StepUp,

    /// <summary>Pared de 1 m o más hacia arriba: infranqueable.</summary>
    Wall,

    /// <summary>Vacío o desnivel de 1 m o más hacia abajo: la caída destruye el vehículo.</summary>
    Cliff
}
