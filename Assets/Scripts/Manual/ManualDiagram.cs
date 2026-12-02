using UnityEngine;

/// <summary>Nivel cuyo mapa dibuja el diagrama del manual.</summary>
public enum ManualDiagramLevel
{
    /// <summary>Sin nivel: se dibuja el Nivel 1.</summary>
    None,

    /// <summary>Misión 1 — Tutorial.</summary>
    Level1,

    /// <summary>Misión 2 — Planicie abierta.</summary>
    Level2
}

/// <summary>
/// Dibujo del mapa de un nivel para el manual del piloto: una textura <c>RGBA32</c> generada por código a
/// partir del <see cref="LevelLayout"/> real (el mismo JSON que usa el juego), no de un croquis aparte.
/// <para>
/// Es determinista —misma semilla, mismo dibujo— para que las pruebas puedan medirlo y el manual no cambie
/// entre partidas. Cada celda del mapa ocupa <see cref="CellPixels"/> píxeles; la fila 0 es el sur y queda
/// abajo de la textura. El dibujo va por capas: relleno de suelo, contorno de la meseta, rocas y, por
/// último, los marcadores de inicio y meta.
/// </para>
/// </summary>
public static class ManualDiagram
{
    /// <summary>Lado (px) de cada celda del mapa en la textura.</summary>
    public const int CellPixels = 16;

    /// <summary>Tinta del dibujo (contornos, rocas y marcadores).</summary>
    private static readonly Color Ink = new Color(0.12f, 0.10f, 0.08f, 0.92f);

    /// <summary>Tinte del suelo; el alfa varía ±0.03 por celda para que no quede plano.</summary>
    private static readonly Color GroundTint = new Color(0.35f, 0.28f, 0.18f, 0.20f);

    private const int Level1Seed = 1977;
    private const int Level2Seed = 2026;

    /// <summary>Layout del nivel indicado. <see cref="ManualDiagramLevel.None"/> dibuja el Nivel 1.</summary>
    public static LevelLayout LayoutFor(ManualDiagramLevel level)
        => level == ManualDiagramLevel.Level2 ? Mision2PlanoLayout.Create() : Mision1TutorialLayout.Create();

    /// <summary>
    /// Crea la textura del diagrama del nivel: fondo transparente, suelo teñido, contorno de la meseta,
    /// rocas y marcadores de inicio y meta. Misma semilla, mismo dibujo.
    /// </summary>
    public static Texture2D Create(ManualDiagramLevel level)
    {
        LevelLayout layout = LayoutFor(level);
        int width = layout.Width * CellPixels;
        int height = layout.Height * CellPixels;
        var pixels = new Color32[width * height];
        var random = new System.Random(SeedFor(level));

        FillGround(pixels, width, height, layout, random);
        DrawOutline(pixels, width, height, layout, random);
        DrawRocks(pixels, width, height, layout, random);
        DrawMarker(pixels, width, height, layout.Start, MarkerKind.Start);
        if (layout.Goal.HasValue)
        {
            DrawMarker(pixels, width, height, layout.Goal.Value, MarkerKind.Goal);
        }

        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "T_Manual_Diagram_" + level,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static int SeedFor(ManualDiagramLevel level) => level == ManualDiagramLevel.Level2 ? Level2Seed : Level1Seed;

    /// <summary>Tiende el suelo: tiñe cada celda de suelo con un alfa ligeramente distinto.</summary>
    private static void FillGround(Color32[] pixels, int width, int height, LevelLayout layout, System.Random random)
    {
        for (int row = 0; row < layout.Height; row++)
        {
            for (int col = 0; col < layout.Width; col++)
            {
                if (!layout.IsFloor(new Vector2Int(col, row)))
                {
                    continue;
                }

                float alpha = GroundTint.a + ((float)random.NextDouble() - 0.5f) * 0.06f;
                var tint = new Color(GroundTint.r, GroundTint.g, GroundTint.b, alpha);
                int x0 = col * CellPixels;
                int y0 = row * CellPixels;

                for (int y = y0; y < y0 + CellPixels; y++)
                {
                    for (int x = x0; x < x0 + CellPixels; x++)
                    {
                        Blend(pixels, width, height, x, y, tint);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Traza el contorno de la meseta: las cuatro aristas de cada celda de suelo cuya vecina sea vacío o esté
    /// fuera del mapa, con un jitter perpendicular de ±0.8 px (el trazo no queda recto, como el PM).
    /// </summary>
    private static void DrawOutline(Color32[] pixels, int width, int height, LevelLayout layout, System.Random random)
    {
        for (int row = 0; row < layout.Height; row++)
        {
            for (int col = 0; col < layout.Width; col++)
            {
                var cell = new Vector2Int(col, row);
                if (!layout.IsFloor(cell))
                {
                    continue;
                }

                int x0 = col * CellPixels;
                int y0 = row * CellPixels;
                int x1 = x0 + CellPixels - 1;
                int y1 = y0 + CellPixels - 1;

                if (!layout.IsFloor(cell + Vector2Int.down))
                {
                    DrawLine(pixels, width, height, new Vector2(x0, y0), new Vector2(x1, y0), random, 1);
                }

                if (!layout.IsFloor(cell + Vector2Int.up))
                {
                    DrawLine(pixels, width, height, new Vector2(x0, y1), new Vector2(x1, y1), random, 1);
                }

                if (!layout.IsFloor(cell + Vector2Int.left))
                {
                    DrawLine(pixels, width, height, new Vector2(x0, y0), new Vector2(x0, y1), random, 1);
                }

                if (!layout.IsFloor(cell + Vector2Int.right))
                {
                    DrawLine(pixels, width, height, new Vector2(x1, y0), new Vector2(x1, y1), random, 1);
                }
            }
        }
    }

    /// <summary>Dibuja las rocas en el centro de su celda: disco irregular o línea gruesa si es pared.</summary>
    private static void DrawRocks(Color32[] pixels, int width, int height, LevelLayout layout, System.Random random)
    {
        foreach (LevelRock rock in layout.Rocks)
        {
            float cx = (rock.col + 0.5f) * CellPixels;
            float cy = (rock.row + 0.5f) * CellPixels;

            if (rock.kind == LevelRockKind.Wall)
            {
                float half = CellPixels * 0.36f;
                DrawLine(pixels, width, height,
                    new Vector2(cx - half, cy), new Vector2(cx + half, cy), random, 3);
                continue;
            }

            DrawBlob(pixels, width, height, cx, cy, CellPixels * 0.28f, random);
        }
    }

    private enum MarkerKind
    {
        Start,
        Goal
    }

    /// <summary>Dibuja el marcador de inicio (círculo) o de meta (rombo) con un punto central.</summary>
    private static void DrawMarker(Color32[] pixels, int width, int height, Vector2Int cell, MarkerKind kind)
    {
        float cx = (cell.x + 0.5f) * CellPixels;
        float cy = (cell.y + 0.5f) * CellPixels;
        float radius = CellPixels * (kind == MarkerKind.Start ? 0.34f : 0.40f);
        int reach = Mathf.CeilToInt(radius) + 2;

        for (int y = Mathf.FloorToInt(cy) - reach; y <= Mathf.FloorToInt(cy) + reach; y++)
        {
            for (int x = Mathf.FloorToInt(cx) - reach; x <= Mathf.FloorToInt(cx) + reach; x++)
            {
                float dx = x + 0.5f - cx;
                float dy = y + 0.5f - cy;
                float distance = kind == MarkerKind.Start
                    ? Mathf.Sqrt(dx * dx + dy * dy)
                    : Mathf.Abs(dx) + Mathf.Abs(dy);

                bool onRing = Mathf.Abs(distance - radius) <= 1f;
                bool onDot = distance <= 1.6f;
                if (onRing || onDot)
                {
                    Blend(pixels, width, height, x, y, Ink);
                }
            }
        }
    }

    /// <summary>Disco irregular de tinta (la roca no es un círculo perfecto).</summary>
    private static void DrawBlob(Color32[] pixels, int width, int height, float cx, float cy, float radius, System.Random random)
    {
        const int Steps = 20;
        var radii = new float[Steps];
        for (int i = 0; i < Steps; i++)
        {
            radii[i] = radius * (0.82f + (float)random.NextDouble() * 0.36f);
        }

        int reach = Mathf.CeilToInt(radius * 1.2f) + 1;
        for (int y = Mathf.FloorToInt(cy) - reach; y <= Mathf.FloorToInt(cy) + reach; y++)
        {
            for (int x = Mathf.FloorToInt(cx) - reach; x <= Mathf.FloorToInt(cx) + reach; x++)
            {
                float dx = x + 0.5f - cx;
                float dy = y + 0.5f - cy;
                float angle = Mathf.Atan2(dy, dx);
                if (angle < 0f)
                {
                    angle += 2f * Mathf.PI;
                }

                float step = angle / (2f * Mathf.PI) * Steps;
                int index = Mathf.FloorToInt(step);
                float t = step - index;
                float edge = Mathf.Lerp(radii[index % Steps], radii[(index + 1) % Steps], t);

                if (dx * dx + dy * dy <= edge * edge)
                {
                    Blend(pixels, width, height, x, y, Ink);
                }
            }
        }
    }

    /// <summary>Trazo de <paramref name="a"/> a <paramref name="b"/> con jitter perpendicular y grosor.</summary>
    private static void DrawLine(
        Color32[] pixels,
        int width,
        int height,
        Vector2 a,
        Vector2 b,
        System.Random random,
        int thickness)
    {
        const float Jitter = 0.8f;
        Vector2 delta = b - a;
        float length = delta.magnitude;
        if (length < 0.001f)
        {
            return;
        }

        Vector2 perpendicular = new Vector2(-delta.y, delta.x) / length;
        a += perpendicular * ((float)random.NextDouble() * 2f - 1f) * Jitter;
        b += perpendicular * ((float)random.NextDouble() * 2f - 1f) * Jitter;

        int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y))));
        for (int i = 0; i <= steps; i++)
        {
            Vector2 point = Vector2.Lerp(a, b, i / (float)steps);
            int px = Mathf.RoundToInt(point.x);
            int py = Mathf.RoundToInt(point.y);

            for (int t = 0; t < thickness; t++)
            {
                // El grosor se centra en el trazo: así la línea cubre siempre su propio eje (el jitter
                // perpendicular puede mover el trazo ±0.8 px y un grosor de un solo lado se salta el centro).
                int offset = t - (thickness - 1) / 2;
                int ox = px + Mathf.RoundToInt(perpendicular.x * offset);
                int oy = py + Mathf.RoundToInt(perpendicular.y * offset);
                Blend(pixels, width, height, ox, oy, Ink);
            }
        }
    }

    /// <summary>Mezcla <paramref name="color"/> sobre el píxel (x, y) con composición src-over.</summary>
    private static void Blend(Color32[] pixels, int width, int height, int x, int y, Color color)
    {
        if (x < 0 || y < 0 || x >= width || y >= height || color.a <= 0f)
        {
            return;
        }

        int index = y * width + x;
        Color32 dst = pixels[index];
        float dstAlpha = dst.a / 255f;
        float outAlpha = color.a + dstAlpha * (1f - color.a);
        if (outAlpha <= 0f)
        {
            pixels[index] = default;
            return;
        }

        float dstWeight = dstAlpha * (1f - color.a) / outAlpha;
        float srcWeight = color.a / outAlpha;
        pixels[index] = new Color32(
            (byte)(Mathf.Clamp01(color.r * srcWeight + dst.r / 255f * dstWeight) * 255f),
            (byte)(Mathf.Clamp01(color.g * srcWeight + dst.g / 255f * dstWeight) * 255f),
            (byte)(Mathf.Clamp01(color.b * srcWeight + dst.b / 255f * dstWeight) * 255f),
            (byte)(Mathf.Clamp01(outAlpha) * 255f));
    }
}