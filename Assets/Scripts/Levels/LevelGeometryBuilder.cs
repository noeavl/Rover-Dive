using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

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
    public const string LaRocaName = "LaRoca";

    /// <summary>Nombre del diamante de la meta dentro del nodo <see cref="GoalsName"/>.</summary>
    public const string BeaconName = "Meta_Diamante";

    /// <summary>Material de las caras blancas del diamante.</summary>
    public const string DiamondMaterialPath = "Assets/Materials/Level/M_MetaDiamante.mat";

    /// <summary>Material de las aristas negras del diamante.</summary>
    public const string EdgeMaterialPath = "Assets/Materials/Level/M_MetaArista.mat";

    /// <summary>Material del halo del diamante.</summary>
    public const string HaloMaterialPath = "Assets/Materials/Level/M_MetaHalo.mat";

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
        AudioClip presenceLoop,
        bool hasThreats = false,
        Material laRocaMaterial = null,
        MonsterProfile monster = MonsterProfile.Full,
        GameObject monsterPrefab = null,
        Vector3 monsterSpawnLocal = default,
        Material beaconFaceMaterial = null,
        Material beaconEdgeMaterial = null,
        Material beaconHaloMaterial = null,
        Mesh terrainCollisionMesh = null)
    {
        var root = new GameObject(layout.Id);
        root.transform.position = worldOrigin;

        BuildTerrain(layout, root.transform, groundMaterial, terrainCollisionMesh);
        BuildRocks(layout, root.transform, rockMaterial, laRocaMaterial != null ? laRocaMaterial : rockMaterial);
        Transform start = BuildStart(layout, root.transform);
        LevelGoal[] goals = BuildGoals(layout, root.transform);
        Transform goalsRoot = root.transform.Find(GoalsName);
        if (goalsRoot != null)
        {
            BuildBeacon(layout, goalsRoot, beaconFaceMaterial, beaconEdgeMaterial, beaconHaloMaterial);
        }

        BuildLessons(layout, root.transform);
        BuildAtmosphere(root.transform, presenceLoop);

        LevelDefinition definition = root.AddComponent<LevelDefinition>();
        definition.Configure(
            missionNumber, displayName, hasThreats, start, goals, monster,
            monsterPrefab, monsterSpawnLocal);
        return definition;
    }

    /// <summary>
    /// Rectángulos (columna, fila, ancho, alto) de celdas contiguas al mismo nivel, fusionados de forma
    /// voraz: primero a lo ancho y luego hacia el norte mientras el tramo completo coincida.
    /// Las celdas de rampa no se fusionan: cada rampa es su propio rectángulo de 1×1.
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
                if (used[c, r] || !layout.IsFloor(cell) || layout.IsRamp(cell))
                {
                    continue;
                }

                int level = layout.LevelOf(cell);
                int width = 1;
                while (c + width < layout.Width && !used[c + width, r] && !layout.IsRamp(new Vector2Int(c + width, r)) && layout.LevelOf(new Vector2Int(c + width, r)) == level)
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

        // Add 1x1 rects for ramp cells
        foreach (LevelRamp ramp in layout.Ramps)
        {
            var cell = new Vector2Int(ramp.col, ramp.row);
            if (layout.IsFloor(cell))
            {
                used[cell.x, cell.y] = true;
                rects.Add(new RectInt(cell.x, cell.y, 1, 1));
            }
        }

        return rects;
    }

    private static bool RowMatches(LevelLayout layout, bool[,] used, int col, int row, int width, int level)
    {
        for (int x = col; x < col + width; x++)
        {
            if (used[x, row] || layout.IsRamp(new Vector2Int(x, row)) || layout.LevelOf(new Vector2Int(x, row)) != level)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Malla de colisión de un nivel plano: una sola superficie continua en vez de una caja por
    /// rectángulo. Las cajas contiguas dejan una cara vertical en cada encuentro que el chasis engancha
    /// al cruzar de frente; la malla no tiene esas caras interiores.
    /// </summary>
    public static Mesh BuildFlatCollisionMesh(LevelLayout layout)
    {
        // Esta malla solo vale para un mapa plano de un solo nivel: omite la cara lateral donde el vecino es
        // suelo, que es justo lo que engancha el chasis al cruzar. Con rampas o con dos alturas distintas esa
        // omisión dejaría huecos verticales silenciosos, así que se rechaza el nivel en vez de construirla mal.
        if (layout.Ramps.Count > 0)
        {
            throw new InvalidOperationException(
                $"[LevelGeometryBuilder] '{layout.Id}' has {layout.Ramps.Count} ramp(s): BuildFlatCollisionMesh " +
                "only builds flat, single-level maps. Use the per-rectangle collision boxes instead.");
        }

        for (int y = 0; y < layout.Height; y++)
        {
            for (int x = 0; x < layout.Width; x++)
            {
                var cell = new Vector2Int(x, y);
                if (layout.IsFloor(cell) && layout.LevelOf(cell) != 0)
                {
                    throw new InvalidOperationException(
                        $"[LevelGeometryBuilder] '{layout.Id}' has floor at level {layout.LevelOf(cell)} in {cell}: " +
                        "BuildFlatCollisionMesh only builds flat, single-level maps. Use the per-rectangle " +
                        "collision boxes instead.");
                }
            }
        }

        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        float size = layout.CellSize;

        for (int y = 0; y < layout.Height; y++)
        {
            for (int x = 0; x < layout.Width; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!layout.IsFloor(cell))
                {
                    continue;
                }

                float top = layout.FloorHeight(cell);
                float x0 = x * size;
                float x1 = (x + 1) * size;
                float z0 = y * size;
                float z1 = (y + 1) * size;

                AddQuad(vertices, triangles,
                    new Vector3(x0, top, z0), new Vector3(x1, top, z0),
                    new Vector3(x1, top, z1), new Vector3(x0, top, z1), Vector3.up);

                AddSide(vertices, triangles, new Vector2Int(0, -1), cell, layout, x0, x1, z0, z1, top);
                AddSide(vertices, triangles, new Vector2Int(0, 1), cell, layout, x0, x1, z0, z1, top);
                AddSide(vertices, triangles, new Vector2Int(-1, 0), cell, layout, x0, x1, z0, z1, top);
                AddSide(vertices, triangles, new Vector2Int(1, 0), cell, layout, x0, x1, z0, z1, top);
            }
        }

        var mesh = new Mesh { name = layout.Id + "_Colision" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AddSide(
        List<Vector3> vertices,
        List<int> triangles,
        Vector2Int direction,
        Vector2Int cell,
        LevelLayout layout,
        float x0,
        float x1,
        float z0,
        float z1,
        float top)
    {
        if (layout.IsFloor(cell + direction))
        {
            return;
        }

        Vector3 a;
        Vector3 b;
        Vector3 normal;
        if (direction == new Vector2Int(0, -1))
        {
            a = new Vector3(x0, top, z0);
            b = new Vector3(x1, top, z0);
            normal = Vector3.back;
        }
        else if (direction == new Vector2Int(0, 1))
        {
            a = new Vector3(x1, top, z1);
            b = new Vector3(x0, top, z1);
            normal = Vector3.forward;
        }
        else if (direction == new Vector2Int(-1, 0))
        {
            a = new Vector3(x0, top, z1);
            b = new Vector3(x0, top, z0);
            normal = Vector3.left;
        }
        else
        {
            a = new Vector3(x1, top, z0);
            b = new Vector3(x1, top, z1);
            normal = Vector3.right;
        }

        AddQuad(vertices, triangles, a, b, b + Vector3.down * (top - SlabBottom), a + Vector3.down * (top - SlabBottom), normal);
    }

    private static void AddQuad(
        List<Vector3> vertices,
        List<int> triangles,
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector3 d,
        Vector3 expectedNormal)
    {
        int i = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        vertices.Add(d);

        Vector3 normal = Vector3.Cross(b - a, c - a);
        if (Vector3.Dot(normal, expectedNormal) >= 0f)
        {
            triangles.Add(i);
            triangles.Add(i + 1);
            triangles.Add(i + 2);
            triangles.Add(i);
            triangles.Add(i + 2);
            triangles.Add(i + 3);
        }
        else
        {
            triangles.Add(i);
            triangles.Add(i + 2);
            triangles.Add(i + 1);
            triangles.Add(i);
            triangles.Add(i + 3);
            triangles.Add(i + 2);
        }
    }

    private static void BuildTerrain(LevelLayout layout, Transform root, Material material, Mesh collisionMesh)
    {
        var terrain = new GameObject(TerrainName).transform;
        terrain.SetParent(root, false);
        bool useCollisionMesh = collisionMesh != null;
        foreach (RectInt rect in MergeFloorRects(layout))
        {
            var corner = new Vector2Int(rect.x, rect.y);
            if (layout.IsRamp(corner))
            {
                BuildRamp(layout, terrain, corner, material);
            }
            else
            {
                float top = layout.FloorHeight(corner);
                float thickness = top - SlabBottom;
                GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slab.name = $"Suelo_N{layout.LevelOf(corner)}_{rect.x}_{rect.y}";
                slab.transform.SetParent(terrain, false);
                slab.transform.localPosition = new Vector3(
                    (rect.x + rect.width * 0.5f) * layout.CellSize,
                    top - thickness * 0.5f,
                    (rect.y + rect.height * 0.5f) * layout.CellSize);
                slab.transform.localScale = new Vector3(
                    rect.width * layout.CellSize,
                    thickness,
                    rect.height * layout.CellSize);
                slab.isStatic = true;
                ApplyMaterial(slab, material);
                if (useCollisionMesh)
                {
                    // La colisión la lleva una sola malla: las losas quedan solo como imagen.
                    Object.DestroyImmediate(slab.GetComponent<Collider>());
                }
            }
        }

        if (useCollisionMesh)
        {
            MeshCollider collider = terrain.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = collisionMesh;
            collider.convex = false;
        }
    }

    private static void BuildRamp(LevelLayout layout, Transform parent, Vector2Int cell, Material material)
    {
        float lowY = layout.RampLowHeight(cell);
        float highY = layout.RampHighHeight(cell);
        float rise = highY - lowY;
        float angle = Mathf.Atan2(rise, layout.CellSize) * Mathf.Rad2Deg;
        float length = Mathf.Sqrt(layout.CellSize * layout.CellSize + rise * rise);
        float midY = (lowY + highY) * 0.5f;
        float thickness = Mathf.Max(1f, midY - SlabBottom);

        Quaternion rotation;
        Vector3 scale;
        switch (layout.RampAt(cell).Value.direction)
        {
            case RampDirection.North:
                rotation = Quaternion.Euler(-angle, 0f, 0f);
                scale = new Vector3(layout.CellSize, thickness, length);
                break;
            case RampDirection.South:
                rotation = Quaternion.Euler(angle, 0f, 0f);
                scale = new Vector3(layout.CellSize, thickness, length);
                break;
            case RampDirection.East:
                rotation = Quaternion.Euler(0f, 0f, angle);
                scale = new Vector3(length, thickness, layout.CellSize);
                break;
            case RampDirection.West:
                rotation = Quaternion.Euler(0f, 0f, -angle);
                scale = new Vector3(length, thickness, layout.CellSize);
                break;
            default:
                rotation = Quaternion.identity;
                scale = new Vector3(layout.CellSize, thickness, layout.CellSize);
                break;
        }

        Vector3 topCenter = new Vector3((cell.x + 0.5f) * layout.CellSize, midY, (cell.y + 0.5f) * layout.CellSize);
        Vector3 center = topCenter - rotation * new Vector3(0f, thickness * 0.5f, 0f);

        GameObject ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ramp.name = $"Rampa_{cell.x}_{cell.y}";
        ramp.transform.SetParent(parent, false);
        ramp.transform.localPosition = center;
        ramp.transform.localRotation = rotation;
        ramp.transform.localScale = scale;
        ramp.isStatic = true;
        ApplyMaterial(ramp, material);
        // No TerrainObstacle on ramps
    }

    private static void BuildRocks(LevelLayout layout, Transform root, Material material, Material laRocaMaterial)
    {
        var rocks = new GameObject(RocksName).transform;
        rocks.SetParent(root, false);
        for (int i = 0; i < layout.Rocks.Count; i++)
        {
            LevelRock data = layout.Rocks[i];
            var cell = new Vector2Int(data.col, data.row);
            Vector3 center = layout.CellCenter(cell);
            var position = new Vector3(center.x + data.offset.x, center.y, center.z + data.offset.y);
            if (data.kind == LevelRockKind.LaRoca)
            {
                BuildLaRoca(rocks, position, data, laRocaMaterial);
                continue;
            }

            GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rock.name = $"Roca_{data.col}_{data.row}";
            rock.transform.SetParent(rocks, false);
            rock.transform.localPosition = position + Vector3.up * (data.size.y * 0.5f);
            rock.transform.localRotation = Quaternion.Euler(0f, data.yaw, 0f);
            rock.transform.localScale = data.size;
            rock.isStatic = true;
            rock.AddComponent<TerrainObstacle>();
            ApplyMaterial(rock, material);
        }
    }

    /// <summary>
    /// La Roca (S4-07): un núcleo con collider (obstáculo, X en el Sensor Frente) y dos bloques girados sin
    /// collider que le dan una silueta escarpada distinta de los peñascos comunes. Su raíz queda a ras de
    /// suelo, en el centro del Área de Atracción.
    /// </summary>
    private static void BuildLaRoca(Transform parent, Vector3 groundPosition, LevelRock data, Material material)
    {
        var root = new GameObject(LaRocaName);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = groundPosition;
        root.transform.localRotation = Quaternion.Euler(0f, data.yaw, 0f);
        root.isStatic = true;

        BoxCollider core = root.AddComponent<BoxCollider>();
        core.size = data.size;
        core.center = new Vector3(0f, data.size.y * 0.5f, 0f);
        root.AddComponent<TerrainObstacle>();
        root.AddComponent<AttractionBody>().ConfigId = AttractionConfig.LaRocaId;
        root.AddComponent<LaRoca>();

        AddLaRocaBlock(root.transform, "Bloque_Nucleo", new Vector3(0f, data.size.y * 0.5f, 0f), data.size, Vector3.zero, material);
        AddLaRocaBlock(root.transform, "Bloque_Cresta",
            new Vector3(data.size.x * 0.12f, data.size.y * 0.85f, -data.size.z * 0.1f),
            new Vector3(data.size.x * 0.7f, data.size.y * 0.55f, data.size.z * 0.6f),
            new Vector3(18f, 35f, -12f), material);
        AddLaRocaBlock(root.transform, "Bloque_Flanco",
            new Vector3(-data.size.x * 0.25f, data.size.y * 0.3f, data.size.z * 0.2f),
            new Vector3(data.size.x * 0.75f, data.size.y * 0.6f, data.size.z * 0.75f),
            new Vector3(-10f, -25f, 14f), material);
    }

    private static void AddLaRocaBlock(Transform parent, string name, Vector3 localPosition, Vector3 size, Vector3 euler, Material material)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        Object.DestroyImmediate(block.GetComponent<Collider>());
        block.transform.SetParent(parent, false);
        block.transform.localPosition = localPosition;
        block.transform.localRotation = Quaternion.Euler(euler);
        block.transform.localScale = size;
        block.isStatic = true;
        ApplyMaterial(block, material);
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

    /// <summary>
    /// Punto de la meta en el suelo: centro horizontal de las celdas de salida y la altura del suelo más
    /// alto entre ellas. En el tutorial es la única salida; en la planicie, el centro de la puerta norte.
    /// </summary>
    public static Vector3 BeaconAnchor(LevelLayout layout)
    {
        Vector3 sum = Vector3.zero;
        float top = float.NegativeInfinity;
        int count = 0;
        foreach (Vector2Int exit in layout.Exits())
        {
            Vector3 center = layout.CellCenter(exit);
            sum += new Vector3(center.x, 0f, center.z);
            top = Mathf.Max(top, layout.FloorHeight(exit));
            count++;
        }

        if (count == 0)
        {
            return Vector3.zero;
        }

        return new Vector3(sum.x / count, top, sum.z / count);
    }

    /// <summary>
    /// Coloca el diamante de la meta (GDD 17.3) en el centro de las salidas. Solo guarda el componente y
    /// sus materiales: la geometría la construye <see cref="GoalBeacon"/> en ejecución.
    /// </summary>
    private static GoalBeacon BuildBeacon(LevelLayout layout, Transform goalsRoot, Material face, Material edge, Material halo)
    {
        var go = new GameObject(BeaconName);
        go.transform.SetParent(goalsRoot, false);
        go.transform.localPosition = BeaconAnchor(layout);

        GoalBeacon beacon = go.AddComponent<GoalBeacon>();
        beacon.ConfigureMaterials(face, edge, halo);
        go.AddComponent<GoalBeaconVisibility>();
        return beacon;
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
