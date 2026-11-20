using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Arma la geometría de un nivel a partir de su <see cref="LevelLayout"/> (S4-06): bloques de suelo
/// low-poly por nivel de altura (fusionados en rectángulos para reducir juntas), rocas obstructoras
/// (<see cref="TerrainObstacle"/>), punto de inicio, metas, marcas de lección y atmósfera. Los barrancos
/// son vacío: sin suelo bajo el sondeo, el terreno los clasifica como caída (S4-05).
/// </summary>
public static class LevelGeometryBuilder
{
    /// <summary>Altura (m) a la que llega la base de todos los bloques de suelo: las paredes de los escalones son sólidas.</summary>
    public const float SlabBottom = -8f;

    /// <summary>Altura (m) del volumen de cada meta.</summary>
    public const float GoalHeight = 6f;

    public const string TerrainName = "Terreno";
    public const string RocksName = "Rocas";
    public const string StartName = "Inicio";
    public const string GoalsName = "Metas";
    public const string LessonsName = "Lecciones";
    public const string AtmosphereName = "Atmosfera";

    /// <summary>
    /// Construye el nivel bajo un nuevo GameObject raíz en <paramref name="worldOrigin"/> y devuelve su
    /// <see cref="LevelDefinition"/>.
    /// </summary>
    public static LevelDefinition Build(
        LevelLayout layout,
        int missionNumber,
        string displayName,
        Vector3 worldOrigin,
        Material groundMaterial,
        Material rockMaterial,
        AudioClip presenceLoop)
    {
        var root = new GameObject(layout.Id);
        root.transform.position = worldOrigin;

        BuildTerrain(layout, root.transform, groundMaterial);
        BuildRocks(layout, root.transform, rockMaterial);
        Transform start = BuildStart(layout, root.transform);
        LevelGoal[] goals = BuildGoals(layout, root.transform);
        BuildLessons(layout, root.transform);
        BuildAtmosphere(root.transform, presenceLoop);

        LevelDefinition definition = root.AddComponent<LevelDefinition>();
        definition.Configure(missionNumber, displayName, false, start, goals);
        return definition;
    }

    /// <summary>
    /// Rectángulos (columna, fila, ancho, alto) de celdas contiguas al mismo nivel, fusionados de forma
    /// voraz: primero a lo ancho y luego hacia el norte mientras el tramo completo coincida.
    /// </summary>
    public static List<RectInt> MergeFloorRects(LevelLayout layout)
    {
        var rects = new List<RectInt>();
        var used = new bool[layout.Width, layout.Height];
        for (int r = 0; r < layout.Height; r++)
        {
            for (int c = 0; c < layout.Width; c++)
            {
                var cell = new Vector2Int(c, r);
                if (used[c, r] || !layout.IsFloor(cell))
                {
                    continue;
                }

                int level = layout.LevelOf(cell);
                int width = 1;
                while (c + width < layout.Width && !used[c + width, r] && layout.LevelOf(new Vector2Int(c + width, r)) == level)
                {
                    width++;
                }

                int height = 1;
                while (r + height < layout.Height && RowMatches(layout, used, c, r + height, width, level))
                {
                    height++;
                }

                for (int y = r; y < r + height; y++)
                {
                    for (int x = c; x < c + width; x++)
                    {
                        used[x, y] = true;
                    }
                }

                rects.Add(new RectInt(c, r, width, height));
            }
        }

        return rects;
    }

    private static bool RowMatches(LevelLayout layout, bool[,] used, int col, int row, int width, int level)
    {
        for (int x = col; x < col + width; x++)
        {
            if (used[x, row] || layout.LevelOf(new Vector2Int(x, row)) != level)
            {
                return false;
            }
        }

        return true;
    }

    private static void BuildTerrain(LevelLayout layout, Transform root, Material material)
    {
        var terrain = new GameObject(TerrainName).transform;
        terrain.SetParent(root, false);
        foreach (RectInt rect in MergeFloorRects(layout))
        {
            var corner = new Vector2Int(rect.x, rect.y);
            float top = layout.FloorHeight(corner);
            float thickness = top - SlabBottom;
            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = $"Suelo_N{layout.LevelOf(corner)}_{rect.x}_{rect.y}";
            slab.transform.SetParent(terrain, false);
            slab.transform.localPosition = new Vector3(
                (rect.x + rect.width * 0.5f) * layout.CellSize,
                top - thickness * 0.5f,
                (rect.y + rect.height * 0.5f) * layout.CellSize);
            slab.transform.localScale = new Vector3(rect.width * layout.CellSize, thickness, rect.height * layout.CellSize);
            slab.isStatic = true;
            ApplyMaterial(slab, material);
        }
    }

    private static void BuildRocks(LevelLayout layout, Transform root, Material material)
    {
        var rocks = new GameObject(RocksName).transform;
        rocks.SetParent(root, false);
        for (int i = 0; i < layout.Rocks.Count; i++)
        {
            LevelRock data = layout.Rocks[i];
            var cell = new Vector2Int(data.col, data.row);
            Vector3 center = layout.CellCenter(cell);
            GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rock.name = $"Roca_{data.col}_{data.row}";
            rock.transform.SetParent(rocks, false);
            rock.transform.localPosition = new Vector3(
                center.x + data.offset.x,
                center.y + data.size.y * 0.5f,
                center.z + data.offset.y);
            rock.transform.localRotation = Quaternion.Euler(0f, data.yaw, 0f);
            rock.transform.localScale = data.size;
            rock.isStatic = true;
            rock.AddComponent<TerrainObstacle>();
            ApplyMaterial(rock, material);
        }
    }

    private static Transform BuildStart(LevelLayout layout, Transform root)
    {
        var start = new GameObject(StartName).transform;
        start.SetParent(root, false);
        start.localPosition = layout.CellCenter(layout.Start);
        start.localRotation = Quaternion.identity;
        return start;
    }

    private static LevelGoal[] BuildGoals(LevelLayout layout, Transform root)
    {
        var goalsRoot = new GameObject(GoalsName).transform;
        goalsRoot.SetParent(root, false);
        var goals = new List<LevelGoal>();
        foreach (Vector2Int exit in layout.Exits())
        {
            var goalGO = new GameObject($"Meta_{exit.x}");
            goalGO.transform.SetParent(goalsRoot, false);
            goalGO.transform.localPosition = layout.CellCenter(exit);
            LevelGoal goal = goalGO.AddComponent<LevelGoal>();
            goal.ConfigureVolume(
                new Vector3(layout.CellSize, GoalHeight, layout.CellSize),
                new Vector3(0f, GoalHeight * 0.5f - 1f, 0f));
            goals.Add(goal);
        }

        return goals.ToArray();
    }

    private static void BuildLessons(LevelLayout layout, Transform root)
    {
        var lessons = new GameObject(LessonsName).transform;
        lessons.SetParent(root, false);
        foreach (LevelLesson lesson in layout.Lessons)
        {
            var marker = new GameObject(lesson.id);
            marker.transform.SetParent(lessons, false);
            marker.transform.localPosition = layout.CellCenter(new Vector2Int(lesson.col, lesson.row));
            marker.AddComponent<LevelLessonMarker>().Description = lesson.description;
        }
    }

    private static void BuildAtmosphere(Transform root, AudioClip presenceLoop)
    {
        var atmosphere = new GameObject(AtmosphereName);
        atmosphere.transform.SetParent(root, false);
        AudioSource source = atmosphere.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 1f;
        atmosphere.AddComponent<LevelAtmosphere>().Configure(presenceLoop);
    }

    private static void ApplyMaterial(GameObject go, Material material)
    {
        if (material == null)
        {
            return;
        }

        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = material;
        }
    }
}
