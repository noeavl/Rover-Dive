using System.Collections.Generic;
using UnityEngine;

/// <summary>Tipo de celda del minimapa del Sensor Derecho.</summary>
public enum RightMapCellKind
{
    Floor,
    Rock,
    Goal
}

/// <summary>Un rectángulo del minimapa, en metros sobre el display.</summary>
public struct RightMapCell
{
    public Rect rect;
    public Color color;
    public RightMapCellKind kind;
}

/// <summary>
/// Convierte un <see cref="LevelLayout"/> en rectángulos de minimapa dentro del display del sensor.
/// Reutiliza la fusión de celdas de <see cref="LevelGeometryBuilder.MergeFloorRects"/> para no dibujar
/// una casilla por celda: el mapa completo del nivel cabe en unas decenas de piezas.
/// </summary>
public static class RightSensorMapBuilder
{
    /// <summary>Ancho (m) del display disponible para el mapa.</summary>
    public const float UsableWidth = 0.84f;

    /// <summary>Alto (m) del display disponible para el mapa.</summary>
    public const float UsableHeight = 0.50f;

    /// <summary>Lado (m) del marcador de la meta.</summary>
    public const float GoalMarkerWidth = 0.018f;

    /// <summary>Alto (m) del marcador de la meta.</summary>
    public const float GoalMarkerHeight = 0.024f;

    private static readonly Color RockColor = new Color(0.35f, 0.12f, 0.08f);
    private static readonly Color GoalColor = Color.white;
    private static readonly Color LowFloor = new Color(0.10f, 0.32f, 0.18f);
    private static readonly Color HighFloor = new Color(0.42f, 0.85f, 0.48f);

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

    /// <summary>Rectángulos de suelo, rocas y meta del nivel.</summary>
    public static List<RightMapCell> Build(LevelLayout layout)
    {
        var cells = new List<RightMapCell>();
        if (layout == null)
        {
            return cells;
        }

        float scale = ScaleFor(layout);
        Vector2 origin = OriginFor(layout);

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

        foreach (LevelRock rock in layout.Rocks)
        {
            cells.Add(new RightMapCell
            {
                kind = RightMapCellKind.Rock,
                color = RockColor,
                rect = CellRect(new Vector2Int(rock.col, rock.row), layout.CellSize, scale, origin)
            });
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
            Rect cellRect = CellRect(goal.Value, layout.CellSize, scale, origin);
            cells.Add(new RightMapCell
            {
                kind = RightMapCellKind.Goal,
                color = GoalColor,
                rect = new Rect(
                    cellRect.center.x - GoalMarkerWidth * 0.5f,
                    cellRect.center.y - GoalMarkerHeight * 0.5f,
                    GoalMarkerWidth,
                    GoalMarkerHeight)
            });
        }

        return cells;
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