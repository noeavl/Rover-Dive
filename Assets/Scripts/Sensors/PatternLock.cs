using System;
using System.Collections.Generic;

/// <summary>Resultado de pasar el trazo por un punto del patrón.</summary>
public enum PatternStrokeOutcome
{
    /// <summary>Sin efecto (sin trazo en curso o punto ya conectado).</summary>
    Ignored,

    /// <summary>Se conectó un punto señalado y el patrón sigue en curso.</summary>
    Connected,

    /// <summary>Se conectaron los tres puntos señalados: patrón resuelto.</summary>
    Solved,

    /// <summary>Se pasó por un punto no señalado o se soltó a medias: patrón fallido.</summary>
    Failed
}

/// <summary>
/// Lógica del minijuego del Sensor Izquierdo (S3-06, GDD 16.8.3): una cuadrícula de 3×3 puntos
/// (índices 0..8, fila por fila desde arriba a la izquierda) con 3 puntos señalados que deben unirse
/// en cualquier orden, una única vez, en un solo trazo. Pasar por un punto no señalado o terminar
/// el trazo a medias hace fallar el patrón.
/// </summary>
public sealed class PatternLock
{
    /// <summary>Puntos por lado de la cuadrícula.</summary>
    public const int GridSize = 3;

    /// <summary>Total de puntos de la cuadrícula.</summary>
    public const int PointCount = GridSize * GridSize;

    /// <summary>Cantidad de puntos señalados por patrón.</summary>
    public const int TargetCount = 3;

    private readonly List<int> targets = new List<int>(TargetCount);
    private readonly List<int> connected = new List<int>(TargetCount);

    /// <summary>Puntos señalados del patrón actual.</summary>
    public IReadOnlyList<int> Targets => targets;

    /// <summary>Puntos ya conectados por el trazo en curso, en orden.</summary>
    public IReadOnlyList<int> Connected => connected;

    /// <summary>True mientras hay un trazo en curso.</summary>
    public bool IsDrawing { get; private set; }

    /// <summary>True cuando el patrón actual ya se resolvió.</summary>
    public bool IsSolved { get; private set; }

    /// <summary>True si <paramref name="point"/> es uno de los puntos señalados.</summary>
    public bool IsTarget(int point) => targets.Contains(point);

    /// <summary>
    /// Genera un patrón aleatorio resoluble con trazos rectos, distinto de <paramref name="previous"/>
    /// si se indica uno.
    /// </summary>
    public void Generate(Random random, IReadOnlyList<int> previous = null)
    {
        if (random == null)
        {
            throw new ArgumentNullException(nameof(random));
        }

        var candidate = new int[TargetCount];
        do
        {
            var pool = new List<int>(PointCount);
            for (int i = 0; i < PointCount; i++)
            {
                pool.Add(i);
            }

            for (int i = 0; i < TargetCount; i++)
            {
                int pick = random.Next(pool.Count);
                candidate[i] = pool[pick];
                pool.RemoveAt(pick);
            }
        }
        while (!IsSolvable(candidate) || SameSet(candidate, previous));

        SetTargets(candidate);
    }

    /// <summary>Fija los puntos señalados (por ejemplo, en pruebas) y reinicia el trazo.</summary>
    public void SetTargets(params int[] points)
    {
        if (points == null || points.Length != TargetCount)
        {
            throw new ArgumentException("El patrón debe tener exactamente " + TargetCount + " puntos.", nameof(points));
        }

        var unique = new HashSet<int>();
        foreach (int point in points)
        {
            if (point < 0 || point >= PointCount || !unique.Add(point))
            {
                throw new ArgumentException("Puntos fuera de la cuadrícula o repetidos.", nameof(points));
            }
        }

        targets.Clear();
        targets.AddRange(points);
        ResetStroke();
    }

    /// <summary>Empieza el trazo sobre <paramref name="point"/>. Empezar en un punto no señalado es un fallo.</summary>
    public PatternStrokeOutcome BeginStroke(int point)
    {
        if (IsSolved || targets.Count == 0)
        {
            return PatternStrokeOutcome.Ignored;
        }

        ResetStroke();
        IsDrawing = true;
        return Visit(point);
    }

    /// <summary>El trazo pasa por <paramref name="point"/>.</summary>
    public PatternStrokeOutcome PassOver(int point)
    {
        return IsDrawing ? Visit(point) : PatternStrokeOutcome.Ignored;
    }

    /// <summary>Termina el trazo. Soltar antes de unir los tres puntos es un fallo.</summary>
    public PatternStrokeOutcome EndStroke()
    {
        if (!IsDrawing)
        {
            return PatternStrokeOutcome.Ignored;
        }

        IsDrawing = false;
        return PatternStrokeOutcome.Failed;
    }

    /// <summary>Cancela el trazo en curso sin resolverlo ni contarlo como fallo.</summary>
    public void ResetStroke()
    {
        connected.Clear();
        IsDrawing = false;
        IsSolved = false;
    }

    /// <summary>
    /// True si los tres puntos pueden unirse con trazos rectos en algún orden sin pasar por el
    /// centro de un punto no señalado.
    /// </summary>
    public static bool IsSolvable(IReadOnlyList<int> points)
    {
        if (points == null || points.Count != TargetCount)
        {
            return false;
        }

        int[][] orders =
        {
            new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 },
            new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 }
        };

        foreach (int[] order in orders)
        {
            int a = points[order[0]];
            int b = points[order[1]];
            int c = points[order[2]];
            if (SegmentIsClear(a, b, points) && SegmentIsClear(b, c, points))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Punto de la cuadrícula que queda exactamente entre <paramref name="a"/> y <paramref name="b"/>
    /// en línea recta (fila, columna o diagonal), o -1 si no hay ninguno.
    /// </summary>
    public static int Midpoint(int a, int b)
    {
        int rowA = a / GridSize, colA = a % GridSize;
        int rowB = b / GridSize, colB = b % GridSize;
        int dRow = rowB - rowA, dCol = colB - colA;
        if ((dRow == 0 && dCol == 0) || dRow % 2 != 0 || dCol % 2 != 0)
        {
            return -1;
        }

        return (rowA + dRow / 2) * GridSize + colA + dCol / 2;
    }

    private PatternStrokeOutcome Visit(int point)
    {
        if (connected.Contains(point))
        {
            return PatternStrokeOutcome.Ignored;
        }

        if (!IsTarget(point))
        {
            IsDrawing = false;
            return PatternStrokeOutcome.Failed;
        }

        connected.Add(point);
        if (connected.Count < TargetCount)
        {
            return PatternStrokeOutcome.Connected;
        }

        IsDrawing = false;
        IsSolved = true;
        return PatternStrokeOutcome.Solved;
    }

    private static bool SegmentIsClear(int a, int b, IReadOnlyList<int> points)
    {
        int middle = Midpoint(a, b);
        if (middle < 0)
        {
            return true;
        }

        for (int i = 0; i < points.Count; i++)
        {
            if (points[i] == middle)
            {
                return true;
            }
        }

        return false;
    }

    private static bool SameSet(IReadOnlyList<int> candidate, IReadOnlyList<int> previous)
    {
        if (previous == null || previous.Count != candidate.Count)
        {
            return false;
        }

        foreach (int point in candidate)
        {
            bool found = false;
            for (int i = 0; i < previous.Count; i++)
            {
                if (previous[i] == point)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                return false;
            }
        }

        return true;
    }
}
