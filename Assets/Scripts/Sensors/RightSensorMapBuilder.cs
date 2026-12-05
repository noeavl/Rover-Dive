using System.Collections.Generic;
using UnityEngine;

/// <summary>Tipo de celda del minimapa del Sensor Derecho.</summary>
public enum RightMapCellKind
{
    Background,
    Floor,
    Rock,
    RockEdge,
    GoalEdge
}

/// <summary>Un rectángulo del minimapa, en metros sobre el display.</summary>
public struct RightMapCell
{
    public Rect rect;
    public Color color;
    public RightMapCellKind kind;
    public float angle;
}

/// <summary>
/// Convierte un <see cref="LevelLayout"/> en rectángulos de minimapa dentro del display del sensor con
/// el mismo lenguaje que los mapas topográficos: suelo transitable verde, obstáculos negros con el
/// borde amarillo por donde se puede pisar, resto negro y meta en triángulo blanco.
/// </summary>
public static class RightSensorMapBuilder
{
    /// <summary>Ancho (m) del display disponible para el mapa.</summary>
    public const float UsableWidth = 0.84f;

    /// <summary>Alto (m) del display disponible para el mapa.</summary>
    public const float UsableHeight = 0.50f;

    /// <summary>Grosor (m) del borde amarillo de los obstáculos.</summary>
    public const float EdgeThickness = 0.0035f;

    /// <summary>Ancho (m) del triángulo blanco de la meta.</summary>
    public const float GoalMarkerWidth = 0.020f;

    /// <summary>Alto (m) del triángulo blanco de la meta.</summary>
    public const float GoalMarkerHeight = 0.018f;

    private static readonly Color RockColor = Color.black;
    private static readonly Color EdgeColor = new Color(1f, 0.85f, 0.1f);
    private static readonly Color GoalColor = Color.white;
    private static readonly Color LowFloor = new Color(0.10f, 0.32f, 0.18f);
    private static readonly Color HighFloor = new Color(0.42f, 0.85f, 0.48f);

    private static readonly Vector2Int[] Directions =
    {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1)
    };

    /// <summary>Metros de pantalla por metro de terreno para que el layout entero quepa.</summary>
    public static float ScaleFor(LevelLayout layout)
    {
        float width = layout.Width * layout.CellSize;
        float height = layout.Height * layout.CellSize;
        return Mathf.Min(UsableWidth / width, UsableHeight / height);
    }

    /// <summary>Esquina sur-oeste del layout en el plano del display, ya centrada.</summary>
    public static Vector2 OriginFor(LevelLayout layout)
    {
        float scale = ScaleFor(layout);
        return new Vector2(
            -layout.Width * layout.CellSize * scale * 0.5f,
            -layout.Height * layout.CellSize * scale * 0.5f);
    }

    /// <summary>Rectángulos de fondo, suelo, obstáculos, bordes y meta del nivel.</summary>
    public static List<RightMapCell> Build(LevelLayout layout)
    {
        var cells = new List<RightMapCell>();
        if (layout == null)
        {
            return cells;
        }

        float scale = ScaleFor(layout);
        Vector2 origin = OriginFor(layout);
        float mapWidth = layout.Width * layout.CellSize * scale;
        float mapHeight = layout.Height * layout.CellSize * scale;

        // Fondo negro: lo que no es suelo ni obstáculo se lee como terreno no transitable.
        cells.Add(new RightMapCell
        {
            kind = RightMapCellKind.Background,
            color = Color.black,
            rect = new Rect(origin.x, origin.y, mapWidth, mapHeight)
        });

        int maxLevel = 0;
        for (int row = 0; row < layout.Height; row++)
        {
            for (int column = 0; column < layout.Width; column++)
            {
                var cell = new Vector2Int(column, row);
                if (layout.IsFloor(cell))
                {
                    maxLevel = Mathf.Max(maxLevel, layout.LevelOf(cell));
                }
            }
        }

        foreach (RectInt rect in LevelGeometryBuilder.MergeFloorRects(layout))
        {
            int level = layout.LevelOf(new Vector2Int(rect.x, rect.y));
            float brightness = maxLevel > 0 ? 1f - 0.45f * level / maxLevel : 1f;
            cells.Add(new RightMapCell
            {
                kind = RightMapCellKind.Floor,
                color = Color.Lerp(LowFloor, HighFloor, brightness),
                rect = ToDisplayRect(rect, layout.CellSize, scale, origin)
            });
        }

        var rocks = new HashSet<Vector2Int>();
        foreach (LevelRock rock in layout.Rocks)
        {
            rocks.Add(new Vector2Int(rock.col, rock.row));
        }

        foreach (LevelRock rock in layout.Rocks)
        {
            var cell = new Vector2Int(rock.col, rock.row);
            Rect cellRect = CellRect(cell, layout.CellSize, scale, origin);

            cells.Add(new RightMapCell
            {
                kind = RightMapCellKind.Rock,
                color = RockColor,
                rect = cellRect
            });

            foreach (Vector2Int direction in Directions)
            {
                Vector2Int neighbour = cell + direction;
                if (!layout.IsFloor(neighbour) || rocks.Contains(neighbour))
                {
                    continue;
                }

                cells.Add(new RightMapCell
                {
                    kind = RightMapCellKind.RockEdge,
                    color = EdgeColor,
                    rect = EdgeRect(cellRect, direction)
                });
            }
        }

        Vector2Int? goal = layout.Goal;
        if (!goal.HasValue)
        {
            foreach (Vector2Int exit in layout.Exits())
            {
                goal = exit;
                break;
            }
        }

        if (goal.HasValue)
        {
            AddGoalTriangle(cells, CellRect(goal.Value, layout.CellSize, scale, origin));
        }

        return cells;
    }

    private static void AddGoalTriangle(List<RightMapCell> cells, Rect cellRect)
    {
        float halfWidth = GoalMarkerWidth * 0.5f;
        float side = Mathf.Sqrt(halfWidth * halfWidth + GoalMarkerHeight * GoalMarkerHeight);
        float angle = Mathf.Atan2(GoalMarkerHeight, halfWidth) * Mathf.Rad2Deg;
        Vector2 center = cellRect.center;

        cells.Add(new RightMapCell
        {
            kind = RightMapCellKind.GoalEdge,
            color = GoalColor,
            rect = new Rect(
                center.x - GoalMarkerWidth * 0.5f,
                center.y - GoalMarkerHeight * 0.5f - EdgeThickness * 0.5f,
                GoalMarkerWidth,
                EdgeThickness)
        });

        cells.Add(new RightMapCell
        {
            kind = RightMapCellKind.GoalEdge,
            color = GoalColor,
            angle = angle,
            rect = new Rect(
                center.x - GoalMarkerWidth * 0.25f - side * 0.5f,
                center.y - EdgeThickness * 0.5f,
                side,
                EdgeThickness)
        });

        cells.Add(new RightMapCell
        {
            kind = RightMapCellKind.GoalEdge,
            color = GoalColor,
            angle = -angle,
            rect = new Rect(
                center.x + GoalMarkerWidth * 0.25f - side * 0.5f,
                center.y - EdgeThickness * 0.5f,
                side,
                EdgeThickness)
        });
    }

    private static Rect EdgeRect(Rect cell, Vector2Int direction)
    {
        if (direction.x > 0)
        {
            return new Rect(cell.xMax - EdgeThickness, cell.yMin, EdgeThickness, cell.height);
        }

        if (direction.x < 0)
        {
            return new Rect(cell.xMin, cell.yMin, EdgeThickness, cell.height);
        }

        if (direction.y > 0)
        {
            return new Rect(cell.xMin, cell.yMax - EdgeThickness, cell.width, EdgeThickness);
        }

        return new Rect(cell.xMin, cell.yMin, cell.width, EdgeThickness);
    }

    private static Rect ToDisplayRect(RectInt rect, float cellSize, float scale, Vector2 origin)
    {
        return new Rect(
            origin.x + rect.x * cellSize * scale,
            origin.y + rect.y * cellSize * scale,
            rect.width * cellSize * scale,
            rect.height * cellSize * scale);
    }

    private static Rect CellRect(Vector2Int cell, float cellSize, float scale, Vector2 origin)
    {
        return new Rect(
            origin.x + cell.x * cellSize * scale,
            origin.y + cell.y * cellSize * scale,
            cellSize * scale,
            cellSize * scale);
    }
}