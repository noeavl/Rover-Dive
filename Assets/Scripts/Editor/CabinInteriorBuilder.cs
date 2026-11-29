using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ensamblador de la cabina cerrada (S6-07). No crea geometría nueva: reutiliza paneles modulares del kit
/// de interiores (<c>Element4.4m</c>, <c>ElementCorner4.4m</c>, <c>Element2Corner</c>, <c>Floor4_4</c>,
/// <c>Ceiling4_4</c>) y tuberías del set industrial, ajustando solo composición, tamaño y acabado.
/// <para>
/// La cabina es un habitáculo cerrado de 3.6 × 4.2 × 4.0 m (ancho × fondo × alto) con el piso a
/// <see cref="CabinInteriorInfo.FloorY"/> y el techo a <see cref="CabinInteriorInfo.CeilingY"/>. Solo la
/// estructura lleva <see cref="BoxCollider"/>, y todos son trigger: la parte baja de la cabina queda por
/// debajo del terreno (el asiento está a y = 1 m y el piso interior a -1 m del mundo), así que un collider
/// sólido empujaría el vehículo al resolver la penetración con el suelo del mapa. Como trigger, la cabina
/// sigue cerrando la envolvente para los raycasts de la retícula, pero no aporta colisión física. La
/// decoración y los soportes no llevan collider.
/// </para>
/// </summary>
public static class CabinInteriorBuilder
{
    public const string PrefabPath = "Assets/Prefabs/CabinInterior.prefab";

    private const string PrefabsDirectory = "Assets/Prefabs";
    private const string KitDir = "Assets/Modular_SciFi_Pack (146 Objects, LowPoly)/Prefabs/Metal/";
    private const string ElementsDir = KitDir + "Elements/";

    private const string PanelPrefab = ElementsDir + "Element4.4m.prefab";
    private const string CornerPrefab = ElementsDir + "ElementCorner4.4m.prefab";
    private const string BracketPrefab = ElementsDir + "Element2Corner.prefab";
    private const string FloorPrefab = KitDir + "Floor/Floor4_4.prefab";
    private const string CeilingPrefab = KitDir + "Ceiling/Ceiling4_4.prefab";
    private const string PipePrefab = "Assets/Pipes/Prefabs/PipeMiddleShort.prefab";

    // Cada panel modular se escala a 1.8 × 2.0 m; dos columnas (con 0.02 m de solape) y dos filas
    // cubren exactamente la pared de 3.6 × 4.0 m sin dejar rendija contra el piso ni el techo.
    private const float PanelWidth = 1.8f;
    private const float PanelHeight = 2.0f;
    private const float PanelOverlap = 0.02f;

    private const float CornerPostSize = 0.30f;

    // Grosor de las tiras de desgaste (óxido, tornillos y roces). Se usan como cajas finas apoyadas en
    // la cara interior de cada paño, separadas SurfaceClearance para no competir en profundidad.
    private const float WearThickness = 0.02f;

    /// <summary>
    /// Cara interior de un paño de pared: centro a y = 0, eje horizontal <see cref="Right"/> y normal
    /// <see cref="Normal"/> apuntando hacia el asiento. <see cref="HalfLength"/> es el semiancho útil
    /// del paño (los paneles llegan a ±1.79 m; se dejan 4 cm para no invadir los postes de esquina).
    /// </summary>
    private struct WallSurface
    {
        public string Name;
        public Vector3 Center;
        public Vector3 Right;
        public Vector3 Normal;
        public float HalfLength;

        public Vector3 Point(float u, float y, float offset) =>
            Center + Right * u + Vector3.up * y + Normal * offset;

        /// <summary>Orientación de una caja cuya cara +Z mira hacia la pared (grosor según la normal).</summary>
        public Quaternion Facing => Quaternion.LookRotation(-Normal, Vector3.up);

        /// <summary>Orientación de un disco (KitDisc) con su grosor según la normal del paño.</summary>
        public Quaternion DiscFacing =>
            Mathf.Abs(Normal.z) > 0.5f ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.Euler(0f, 0f, 90f);
    }

    private static readonly WallSurface[] CabinWalls =
    {
        new WallSurface
        {
            Name = "Frente",
            Center = new Vector3(0f, 0f, CabinInteriorInfo.FrontZ),
            Right = Vector3.right,
            Normal = Vector3.back,
            HalfLength = 1.75f,
        },
        new WallSurface
        {
            Name = "Atras",
            Center = new Vector3(0f, 0f, CabinInteriorInfo.RearZ),
            Right = Vector3.right,
            Normal = Vector3.forward,
            HalfLength = 1.75f,
        },
        new WallSurface
        {
            Name = "Derecha",
            Center = new Vector3(CabinInteriorInfo.HalfWidth, 0f, 0f),
            Right = Vector3.forward,
            Normal = Vector3.left,
            HalfLength = 1.75f,
        },
        new WallSurface
        {
            Name = "Izquierda",
            Center = new Vector3(-CabinInteriorInfo.HalfWidth, 0f, 0f),
            Right = Vector3.forward,
            Normal = Vector3.right,
            HalfLength = 1.75f,
        },
    };

    [MenuItem("Tools/Rover-Dive/Generate Cabin Interior Prefab")]
    public static GameObject BuildCabinPrefab()
    {
        if (!Directory.Exists(PrefabsDirectory))
        {
            Directory.CreateDirectory(PrefabsDirectory);
            AssetDatabase.Refresh();
        }

        GameObject cabin = BuildHierarchy();
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(cabin, PrefabPath);
        Object.DestroyImmediate(cabin);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[CabinInteriorBuilder] Prefab de la cabina generado en '{PrefabPath}'.");
        return savedPrefab;
    }

    /// <summary>
    /// Regenera el prefab de la cabina (para que incluya los soportes de pantalla y el desgaste más
    /// recientes) y lo instala bajo <c>Rover_Vehicle/PlayerSeat</c> en SampleScene, guardando la escena.
    /// Es el instalador re-ejecutable que sustituye a la estructura provisional de <see cref="CabinTestRig"/>.
    /// </summary>
    [MenuItem("Tools/Rover-Dive/Install Cabin Interior in SampleScene")]
    public static void InstallInSampleScene()
    {
        // El prefab guardado puede estar desactualizado (las pruebas lo regeneran y lo revierten): se
        // reconstruye siempre antes de instanciar para que la escena reciba la última geometría.
        BuildCabinPrefab();

        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        if (InstallInScene(scene) != null)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[CabinInteriorBuilder] Cabina instalada en SampleScene y escena guardada.");
        }
    }

    /// <summary>
    /// Instala (o reinstala) la cabina como hija de <c>PlayerSeat</c> en la escena indicada. El modelo
    /// cuelga del asiento con su origen local en (0,0,0), tal como define <see cref="CabinInteriorInfo"/>.
    /// </summary>
    public static GameObject InstallInScene(Scene scene)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
            prefab = BuildCabinPrefab();

        GameObject vehicle = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "Rover_Vehicle")
                vehicle = root;
        }
        if (vehicle == null)
        {
            Debug.LogError("[CabinInteriorBuilder] No se encontró Rover_Vehicle en la escena.");
            return null;
        }

        Transform seat = vehicle.transform.Find("PlayerSeat");
        if (seat == null)
        {
            Debug.LogError("[CabinInteriorBuilder] No se encontró PlayerSeat en Rover_Vehicle.");
            return null;
        }

        Transform existing = CabinInteriorInfo.Find(seat);
        if (existing != null)
            Object.DestroyImmediate(existing.gameObject);

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        instance.name = CabinInteriorInfo.RootName;
        instance.transform.SetParent(seat, false);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;

        PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
        EditorSceneManager.MarkSceneDirty(scene);
        return instance;
    }

    /// <summary>Construye la jerarquía completa de la cabina sin guardarla como prefab.</summary>
    public static GameObject BuildHierarchy()
    {
        CabinInteriorMaterials.EnsureCreated();

        GameObject cabin = new GameObject(CabinInteriorInfo.RootName);

        Transform structure = EnergyTankBuilder.Group(cabin.transform, "Structure", Vector3.zero, Quaternion.identity);
        Transform trim = EnergyTankBuilder.Group(cabin.transform, "Trim", Vector3.zero, Quaternion.identity);
        Transform mounts = EnergyTankBuilder.Group(cabin.transform, "Mounts", Vector3.zero, Quaternion.identity);
        Transform decor = EnergyTankBuilder.Group(cabin.transform, "Decor", Vector3.zero, Quaternion.identity);

        BuildWalls(structure);
        BuildFloorAndCeiling(structure);
        BuildCornerPosts(structure);
        BuildTrim(trim);
        BuildMounts(mounts);
        BuildScreenMounts(mounts);
        BuildDecor(decor);

        return cabin;
    }

    private static void BuildWalls(Transform structure)
    {
        float wallOffset = CabinInteriorInfo.WallThickness * 0.5f;

        // Paredes frontales y traseras: el ancho del panel corre a lo largo de X.
        BuildWall(structure, "Pared_Frente", new Vector3(0f, 0f, CabinInteriorInfo.FrontZ + wallOffset),
            Quaternion.identity);
        BuildWall(structure, "Pared_Atras", new Vector3(0f, 0f, CabinInteriorInfo.RearZ - wallOffset),
            Quaternion.identity);

        // Paredes laterales: se gira 90° sobre Y para que el ancho del panel corra a lo largo de Z.
        Quaternion sideways = Quaternion.Euler(0f, 90f, 0f);
        BuildWall(structure, "Pared_Derecha", new Vector3(CabinInteriorInfo.HalfWidth + wallOffset, 0f, 0f), sideways);
        BuildWall(structure, "Pared_Izquierda", new Vector3(-CabinInteriorInfo.HalfWidth - wallOffset, 0f, 0f), sideways);
    }

    private static void BuildWall(Transform structure, string name, Vector3 localPos, Quaternion localRot)
    {
        Transform wall = EnergyTankBuilder.Group(structure, name, localPos, localRot);

        float columnOffset = PanelWidth * 0.5f - PanelOverlap * 0.5f;
        // Las dos filas se encuentran exactamente en y = 0 y llegan a ±2.0 m: la pared mide 4.0 m
        // (sin solape vertical que deje una rendija de ~1 cm contra el piso o el techo).
        float rowOffset = PanelHeight * 0.5f;
        Vector3 panelSize = new Vector3(PanelWidth, PanelHeight, CabinInteriorInfo.WallThickness);

        for (int row = 0; row < 2; row++)
        {
            for (int column = 0; column < 2; column++)
            {
                float x = (column - 0.5f) * 2f * columnOffset;
                float y = (row - 0.5f) * 2f * rowOffset;
                EnergyTankBuilder.Piece(wall, $"Panel_{row}_{column}", PanelPrefab,
                    new Vector3(x, y, 0f), Quaternion.identity, panelSize, CabinInteriorMaterials.Wall);
            }
        }

        // Un único collider sólido cubre toda la pared: 4.0 m de alto para cerrar contra piso y techo.
        AddBoxCollider(wall, new Vector3(PanelWidth * 2f - PanelOverlap, PanelHeight * 2f,
            CabinInteriorInfo.WallThickness));
    }

    private static void BuildFloorAndCeiling(Transform structure)
    {
        float halfWidth = CabinInteriorInfo.HalfWidth + CabinInteriorInfo.WallThickness * 0.5f;
        float halfDepth = CabinInteriorInfo.FrontZ + CabinInteriorInfo.WallThickness * 0.5f;
        Vector3 slabSize = new Vector3(halfWidth * 2f, CabinInteriorInfo.WallThickness, halfDepth * 2f);

        Transform floor = EnergyTankBuilder.Group(structure, "Piso_Cabina",
            new Vector3(0f, CabinInteriorInfo.FloorY - CabinInteriorInfo.WallThickness * 0.5f, 0f), Quaternion.identity);
        EnergyTankBuilder.Piece(floor, "Slab", FloorPrefab, Vector3.zero, Quaternion.identity, slabSize,
            CabinInteriorMaterials.Floor);
        // Trigger: toda la estructura es visual/oclusiva, no física. La parte baja de la cabina queda
        // por debajo del terreno (FloorY = -2 m relativo al asiento, que está a y = 1 m). Un collider
        // sólido ahí empuja el vehículo al resolver la penetración con el suelo del mapa y puede
        // lanzarlo por encima del umbral de caída. Como trigger sigue cerrando la envolvente para los
        // raycasts, pero no aporta colisión física.
        AddBoxCollider(floor, slabSize);

        // Piso visible: tapa el terreno exterior. Su cara superior queda 2 cm sobre el mundo (local
        // VisibleFloorY = -0.98 con el asiento a y=1). Es trigger, como el resto de la estructura.
        Transform visibleFloor = EnergyTankBuilder.Group(structure, "Piso_Visible",
            new Vector3(0f, CabinInteriorInfo.VisibleFloorY - 0.02f, 0f), Quaternion.identity);
        Vector3 visibleSize = new Vector3(halfWidth * 2f, 0.04f, halfDepth * 2f);
        EnergyTankBuilder.Piece(visibleFloor, "Slab", FloorPrefab, Vector3.zero, Quaternion.identity,
            visibleSize, CabinInteriorMaterials.Floor);
        AddBoxCollider(visibleFloor, visibleSize);

        Transform ceiling = EnergyTankBuilder.Group(structure, "Techo_Cabina",
            new Vector3(0f, CabinInteriorInfo.CeilingY + CabinInteriorInfo.WallThickness * 0.5f, 0f), Quaternion.identity);
        EnergyTankBuilder.Piece(ceiling, "Slab", CeilingPrefab, Vector3.zero, Quaternion.identity, slabSize,
            CabinInteriorMaterials.Ceiling);
        AddBoxCollider(ceiling, slabSize);
    }

    private static void BuildCornerPosts(Transform structure)
    {
        Transform corners = EnergyTankBuilder.Group(structure, "Corners", Vector3.zero, Quaternion.identity);
        Vector3 postSize = new Vector3(CornerPostSize, CabinInteriorInfo.CeilingY - CabinInteriorInfo.FloorY,
            CornerPostSize);

        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                string name = (sz > 0 ? "Frente_" : "Atras_") + (sx > 0 ? "Derecha" : "Izquierda");
                Transform post = EnergyTankBuilder.Piece(corners, name, CornerPrefab,
                    new Vector3(sx * CabinInteriorInfo.HalfWidth, 0f, sz * CabinInteriorInfo.FrontZ),
                    Quaternion.identity, postSize, CabinInteriorMaterials.Trim);
                AddBoxCollider(post, postSize);

                // Cartela de esquina: solapa el final del paño lateral, el frontal/trasero y el poste.
                // Sin ella queda una ranura vertical de ~0.16 m entre el paño lateral (±1.79) y el poste (±1.95).
                Transform filler = EnergyTankBuilder.Piece(corners, "Filler_" + name, PanelPrefab,
                    new Vector3(sx * CabinInteriorInfo.HalfWidth, 0f, sz * (CabinInteriorInfo.FrontZ - 0.10f)),
                    Quaternion.identity, new Vector3(0.50f, postSize.y, 0.50f), CabinInteriorMaterials.Wall);
                AddBoxCollider(filler, new Vector3(0.50f, postSize.y, 0.50f));
            }
        }
    }

    private static void BuildTrim(Transform trim)
    {
        // Cercos bajos y altos: molduras que enmarcan el habitáculo sin estorbar el paso.
        float y = CabinInteriorInfo.VisibleFloorY + 0.06f;
        Vector3 size = new Vector3(CabinInteriorInfo.HalfWidth * 2f, 0.12f, 0.06f);
        EnergyTankBuilder.Piece(trim, "Zocalo_Frente", BracketPrefab,
            new Vector3(0f, y, CabinInteriorInfo.FrontZ - 0.03f), Quaternion.identity, size,
            CabinInteriorMaterials.Trim);
        EnergyTankBuilder.Piece(trim, "Zocalo_Atras", BracketPrefab,
            new Vector3(0f, y, CabinInteriorInfo.RearZ + 0.03f), Quaternion.identity, size,
            CabinInteriorMaterials.Trim);

        BuildJoints(trim);
        BuildBolts(trim);
    }

    /// <summary>
    /// Óxido localizado en las juntas de los paneles (vertical central y horizontal a y = 0) y en las
    /// esquinas de cada paño. Son tiras finas apoyadas a <see cref="CabinInteriorMaterials.SurfaceClearance"/>
    /// de la pared, sin collider: no bloquean la vista ni el apuntado.
    /// </summary>
    private static void BuildJoints(Transform trim)
    {
        Transform joints = EnergyTankBuilder.Group(trim, "Joints", Vector3.zero, Quaternion.identity);

        foreach (WallSurface wall in CabinWalls)
        {
            // Junta vertical central: tres manchas altas/bajas y una pequeña entre el soporte de la
            // pantalla (hasta y = 0.55) y el marco de roce (desde y = 0.755).
            float[] jointY = { -1.35f, -0.45f, 0.65f, 1.45f };
            for (int i = 0; i < jointY.Length; i++)
            {
                float height = i == 2 ? 0.16f : 0.38f;
                AddWearStrip(joints, wall, $"Oxido_Vertical_{wall.Name}_{i}", 0f, jointY[i], 0.07f, height,
                    CabinInteriorMaterials.Rust);
            }

            // Junta horizontal (y = 0): tres manchas a lo largo del paño.
            for (int i = 0; i < 3; i++)
            {
                float u = -1.2f + i * 1.2f;
                AddWearStrip(joints, wall, $"Oxido_Horizontal_{wall.Name}_{i}", u, 0f, 0.5f, 0.055f,
                    CabinInteriorMaterials.Rust);
            }

            // Esquinas: óxido vertical en ambos extremos del paño.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 3; i++)
                {
                    float y = -1.2f + i * 1.2f;
                    AddWearStrip(joints, wall, $"Oxido_Esquina_{wall.Name}_{side}_{i}",
                        side * (wall.HalfLength - 0.17f), y, 0.06f, 0.30f, CabinInteriorMaterials.Rust);
                }
            }
        }
    }

    /// <summary>
    /// Tornillos y remaches oxidados en las juntas y esquinas. Usan el disco del kit (KitDisc) con el
    /// grosor orientado según la normal del paño; tampoco llevan collider.
    /// </summary>
    private static void BuildBolts(Transform trim)
    {
        Transform bolts = EnergyTankBuilder.Group(trim, "Bolts", Vector3.zero, Quaternion.identity);

        foreach (WallSurface wall in CabinWalls)
        {
            // Se evita la franja del soporte de la pantalla (y = 0.15..0.55); el perno de y = 0.70
            // queda entre el soporte y el marco de roce, por encima del bisel.
            float[] boltY = { -1.6f, -0.55f, 0.70f, 1.55f };
            for (int i = 0; i < boltY.Length; i++)
            {
                AddBolt(bolts, wall, $"Perno_Vertical_{wall.Name}_{i}", 0f, boltY[i]);
            }

            for (int i = 0; i < 4; i++)
            {
                float u = -1.4f + i * (2.8f / 3f);
                AddBolt(bolts, wall, $"Perno_Horizontal_{wall.Name}_{i}", u, 0f);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                AddBolt(bolts, wall, $"Perno_Esquina_{wall.Name}_{side}",
                    side * (wall.HalfLength - 0.20f), 1.55f);
            }
        }
    }

    private static void AddWearStrip(Transform parent, WallSurface wall, string name, float u, float y,
        float width, float height, Material material)
    {
        float offset = CabinInteriorMaterials.SurfaceClearance + WearThickness * 0.5f;
        EnergyTankBuilder.Piece(parent, name, BracketPrefab, wall.Point(u, y, offset), wall.Facing,
            new Vector3(width, height, WearThickness), material);
    }

    private static void AddBolt(Transform parent, WallSurface wall, string name, float u, float y)
    {
        const float diameter = 0.06f;
        // Los pernos van 1 cm por delante del óxido para que su cara no quede coplanar con la mancha.
        float offset = CabinInteriorMaterials.SurfaceClearance + WearThickness * 0.5f + 0.01f;
        EnergyTankBuilder.Piece(parent, name, EnergyTankBuilder.KitDisc, wall.Point(u, y, offset),
            wall.DiscFacing, new Vector3(diameter, WearThickness, diameter), CabinInteriorMaterials.Rust);
    }

    private static void BuildMounts(Transform mounts)
    {
        // Soportes de esquina (Element2Corner) que refuerzan visualmente los postes.
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                EnergyTankBuilder.Piece(mounts, "Soporte_" + (sx > 0 ? "Der" : "Izq") + (sz > 0 ? "Frente" : "Atras"),
                    BracketPrefab,
                    new Vector3(sx * (CabinInteriorInfo.HalfWidth - 0.10f), CabinInteriorInfo.CeilingY - 0.18f,
                        sz * (CabinInteriorInfo.FrontZ - 0.10f)),
                    Quaternion.identity, new Vector3(0.20f, 0.30f, 0.20f), CabinInteriorMaterials.Rust);
            }
        }
    }

    /// <summary>
    /// Soportes de montaje de las cuatro pantallas de sensor (S6-07). Cada soporte es una placa contra
    /// la pared y un brazo que llega hasta la parte trasera de la pantalla, sin collider: no deben
    /// bloquear el raycast de la retícula ni la vista del jugador. Se colocan en la misma cota y
    /// distancia que usa <see cref="ProvisionalSensorScreens"/>.
    /// </summary>
    private static void BuildScreenMounts(Transform mounts)
    {
        float y = ProvisionalSensorScreens.ScreenHeight;
        float[] distances = ProvisionalSensorScreens.WallScreenDistances;
        float wallOffset = CabinInteriorInfo.WallThickness * 0.5f;

        // Orden de pantallas: Frente (+Z), Derecho (+X), Trasero (-Z), Izquierdo (-X).
        AddScreenMount(mounts, "Frente", new Vector3(0f, y, distances[0]),
            new Vector3(0f, y, CabinInteriorInfo.FrontZ + wallOffset), Vector3.forward);
        AddScreenMount(mounts, "Derecho", new Vector3(distances[1], y, 0f),
            new Vector3(CabinInteriorInfo.HalfWidth + wallOffset, y, 0f), Vector3.right);
        AddScreenMount(mounts, "Atras", new Vector3(0f, y, -distances[2]),
            new Vector3(0f, y, CabinInteriorInfo.RearZ - wallOffset), Vector3.back);
        AddScreenMount(mounts, "Izquierdo", new Vector3(-distances[3], y, 0f),
            new Vector3(-CabinInteriorInfo.HalfWidth - wallOffset, y, 0f), Vector3.left);
    }

    /// <summary>
    /// Crea un soporte de pantalla: una placa contra la pared y un brazo que la une con la parte
    /// trasera de la pantalla. <paramref name="screenPos"/> es el centro de la pantalla y
    /// <paramref name="wallPos"/> el punto de la pared; <paramref name="towardWall"/> apunta del
    /// asiento hacia la pared.
    /// </summary>
    private static void AddScreenMount(Transform mounts, string name, Vector3 screenPos, Vector3 wallPos,
        Vector3 towardWall)
    {
        Transform mount = EnergyTankBuilder.Group(mounts, "ScreenMount_" + name, Vector3.zero, Quaternion.identity);

        // Placa atornillada a la pared, ligeramente mayor que la pantalla.
        Vector3 platePos = Vector3.Lerp(screenPos, wallPos, 0.85f);
        EnergyTankBuilder.Piece(mount, "Plate", BracketPrefab, platePos,
            Quaternion.LookRotation(-towardWall, Vector3.up),
            new Vector3(0.5f, 0.4f, 0.04f), CabinInteriorMaterials.Trim);

        // Brazo que nace en la pared y termina justo detrás del marco de la pantalla (sin asomar por delante).
        Vector3 armStart = wallPos;
        Vector3 armEnd = screenPos + towardWall * 0.06f;
        Vector3 armCenter = (armStart + armEnd) * 0.5f;
        float armLength = Vector3.Distance(armStart, armEnd);
        EnergyTankBuilder.Piece(mount, "Arm", BracketPrefab, armCenter,
            Quaternion.LookRotation(towardWall, Vector3.up),
            new Vector3(0.12f, 0.12f, armLength), CabinInteriorMaterials.Rust);
    }

    private static void BuildDecor(Transform decor)
    {
        BuildPipes(decor);
        BuildScuffs(decor);
    }

    /// <summary>
    /// Tuberías y cables altos: dos tramos longitudinales en el techo, dos cables transversales por
    /// delante y por detrás del foco, y bajantes en las cuatro esquinas altas. Todo sin collider y
    /// fuera del barrido del foco colgante (eje en x = 0, z = 0.9).
    /// </summary>
    private static void BuildPipes(Transform decor)
    {
        Transform pipes = EnergyTankBuilder.Group(decor, "Pipes", Vector3.zero, Quaternion.identity);

        Vector3 pipeSize = new Vector3(0.12f, CabinInteriorInfo.FrontZ - CabinInteriorInfo.RearZ, 0.12f);
        Quaternion alongZ = Quaternion.Euler(90f, 0f, 0f);
        EnergyTankBuilder.Piece(pipes, "Tuberia_Techo_Izquierda", PipePrefab,
            new Vector3(-CabinInteriorInfo.HalfWidth + 0.18f, CabinInteriorInfo.CeilingY - 0.18f, 0f),
            alongZ, pipeSize, CabinInteriorMaterials.Pipe);
        EnergyTankBuilder.Piece(pipes, "Tuberia_Techo_Derecha", PipePrefab,
            new Vector3(CabinInteriorInfo.HalfWidth - 0.18f, CabinInteriorInfo.CeilingY - 0.18f, 0f),
            alongZ, pipeSize, CabinInteriorMaterials.Pipe);

        // Cables transversales pegados al techo, por delante y por detrás del barrido del foco.
        Quaternion alongX = Quaternion.Euler(0f, 0f, 90f);
        Vector3 cableSize = new Vector3(0.05f, 3.2f, 0.05f);
        EnergyTankBuilder.Piece(pipes, "Cable_Techo_Frente", PipePrefab,
            new Vector3(0f, CabinInteriorInfo.CeilingY - 0.07f, 1.90f), alongX, cableSize,
            CabinInteriorMaterials.Pipe);
        EnergyTankBuilder.Piece(pipes, "Cable_Techo_Atras", PipePrefab,
            new Vector3(0f, CabinInteriorInfo.CeilingY - 0.07f, -1.90f), alongX, cableSize,
            CabinInteriorMaterials.Pipe);

        // Bajantes en las cuatro esquinas altas, apartados de los postes y de las pantallas.
        Vector3 dropSize = new Vector3(0.06f, 1.0f, 0.06f);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                string name = $"Tuberia_Esquina_{(sz > 0 ? "Frente" : "Atras")}_{(sx > 0 ? "Der" : "Izq")}";
                EnergyTankBuilder.Piece(pipes, name, PipePrefab,
                    new Vector3(sx * 1.55f, 1.45f, sz * 1.78f), Quaternion.identity, dropSize,
                    CabinInteriorMaterials.Pipe);
            }
        }
    }

    /// <summary>
    /// Pintura saltada y roces: tiras finas <c>M_Cabin_Scuff</c> en los cantos de los paños, un marco
    /// por fuera del bisel de cada consola y marcas alrededor de la manivela y la palanca de vaivén.
    /// Ninguna tapa pantallas, empuñaduras, rótulos ni el resaltado de los mandos.
    /// </summary>
    private static void BuildScuffs(Transform decor)
    {
        Transform scuffs = EnergyTankBuilder.Group(decor, "Scuffs", Vector3.zero, Quaternion.identity);

        // Pintura saltada en los cantos superiores e inferiores de cada paño.
        foreach (WallSurface wall in CabinWalls)
        {
            for (int i = 0; i < 3; i++)
            {
                float u = -1.2f + i * 1.2f;
                AddWearStrip(scuffs, wall, $"Pintura_Saltada_Superior_{wall.Name}_{i}", u, 1.82f, 0.45f,
                    0.035f, CabinInteriorMaterials.Scuff);
                AddWearStrip(scuffs, wall, $"Pintura_Saltada_Inferior_{wall.Name}_{i}", u, -1.82f, 0.45f,
                    0.035f, CabinInteriorMaterials.Scuff);
            }
        }

        // Roce alrededor de las cuatro consolas de sensor.
        foreach (WallSurface wall in CabinWalls)
        {
            AddScreenScuffs(scuffs, wall);
        }

        // Roce alrededor de la manivela y de la palanca de vaivén de la pared trasera.
        AddCrankScuffs(scuffs);
        AddSeesawScuffs(scuffs);
    }

    private static void AddScreenScuffs(Transform parent, WallSurface wall)
    {
        float y = ProvisionalSensorScreens.ScreenHeight;

        // Marco por fuera del bisel (0.49 × 0.315 m): no cubre display, etiquetas ni el panel del minijuego.
        AddWearStrip(parent, wall, $"Roces_Consola_{wall.Name}_Izq", -0.58f, y, 0.05f, 0.80f,
            CabinInteriorMaterials.Scuff);
        AddWearStrip(parent, wall, $"Roces_Consola_{wall.Name}_Der", 0.58f, y, 0.05f, 0.80f,
            CabinInteriorMaterials.Scuff);
        AddWearStrip(parent, wall, $"Roces_Consola_{wall.Name}_Arriba", 0f, y + 0.43f, 1.21f, 0.05f,
            CabinInteriorMaterials.Scuff);
        AddWearStrip(parent, wall, $"Roces_Consola_{wall.Name}_Abajo", 0f, y - 0.43f, 1.21f, 0.05f,
            CabinInteriorMaterials.Scuff);
    }

    private static void AddCrankScuffs(Transform parent)
    {
        WallSurface rear = CabinWalls[1];
        float x = Pared3Layout.CrankSeatOffset.x;
        float y = Pared3Layout.CrankSeatOffset.y;

        // Arcos de roce en la mitad superior del aro (la placa posterior tapa la inferior).
        for (int i = 0; i < 5; i++)
        {
            float angle = 15f + i * 40f;
            float rad = angle * Mathf.Deg2Rad;
            float u = x + Mathf.Cos(rad) * 0.36f;
            float py = y + Mathf.Sin(rad) * 0.36f;
            AddScuffArc(parent, rear, $"Roces_Manivela_{i}", u, py, angle);
        }

        // Cantos libres de la placa posterior y del aro.
        AddWearStrip(parent, rear, "Roces_Manivela_Arriba", x, y + 0.55f, 0.55f, 0.045f,
            CabinInteriorMaterials.Scuff);
        AddWearStrip(parent, rear, "Roces_Manivela_Abajo", x, y - 0.53f, 0.55f, 0.045f,
            CabinInteriorMaterials.Scuff);
        AddWearStrip(parent, rear, "Roces_Manivela_Derecha", x + 0.50f, y, 0.045f, 0.50f,
            CabinInteriorMaterials.Scuff);
    }

    private static void AddSeesawScuffs(Transform parent)
    {
        WallSurface rear = CabinWalls[1];
        float x = Pared3Layout.SeesawSeatOffset.x;
        float y = Pared3Layout.SeesawSeatOffset.y;

        // A los lados de la placa de la ranura y por encima/debajo del recorrido (±0.13 m). Se separan
        // 0.30 m del centro para no cruzar la junta horizontal (x = 1.2 ± 0.25) ni el óxido de esquina.
        AddWearStrip(parent, rear, "Roces_Palanca_Izq", x - 0.30f, y, 0.05f, 0.60f,
            CabinInteriorMaterials.Scuff);
        AddWearStrip(parent, rear, "Roces_Palanca_Der", x + 0.30f, y, 0.05f, 0.60f,
            CabinInteriorMaterials.Scuff);
        AddWearStrip(parent, rear, "Roces_Palanca_Arriba", x, y + 0.35f, 0.49f, 0.05f,
            CabinInteriorMaterials.Scuff);
        AddWearStrip(parent, rear, "Roces_Palanca_Abajo", x, y - 0.35f, 0.49f, 0.05f,
            CabinInteriorMaterials.Scuff);
    }

    private static void AddScuffArc(Transform parent, WallSurface wall, string name, float u, float y,
        float angle)
    {
        float offset = CabinInteriorMaterials.SurfaceClearance + WearThickness * 0.5f;
        Quaternion rotation = wall.Facing * Quaternion.Euler(0f, 0f, angle + 90f);
        EnergyTankBuilder.Piece(parent, name, BracketPrefab, wall.Point(u, y, offset), rotation,
            new Vector3(0.12f, 0.045f, WearThickness), CabinInteriorMaterials.Scuff);
    }

    private static void AddBoxCollider(Transform target, Vector3 size)
    {
        BoxCollider box = target.gameObject.AddComponent<BoxCollider>();
        box.size = size;
        box.center = Vector3.zero;
        // Trigger en toda la estructura: la cabina no debe empujar el vehículo contra el terreno.
        box.isTrigger = true;
    }
}