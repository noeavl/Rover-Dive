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
/// estructura (paredes, piso, techo y postes de esquina) lleva <see cref="BoxCollider"/> sólido; la
/// decoración y los soportes no bloquean la vista ni el apuntado.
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
        AddBoxCollider(floor, slabSize);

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
            }
        }
    }

    private static void BuildTrim(Transform trim)
    {
        // Cercos bajos y altos: molduras que enmarcan el habitáculo sin estorbar el paso.
        float y = CabinInteriorInfo.FloorY + 0.06f;
        Vector3 size = new Vector3(CabinInteriorInfo.HalfWidth * 2f, 0.12f, 0.06f);
        EnergyTankBuilder.Piece(trim, "Zocalo_Frente", BracketPrefab,
            new Vector3(0f, y, CabinInteriorInfo.FrontZ - 0.03f), Quaternion.identity, size,
            CabinInteriorMaterials.Trim);
        EnergyTankBuilder.Piece(trim, "Zocalo_Atras", BracketPrefab,
            new Vector3(0f, y, CabinInteriorInfo.RearZ + 0.03f), Quaternion.identity, size,
            CabinInteriorMaterials.Trim);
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
    /// <paramref name="wallPos"/> el punto de la pared; <paramref name="towardSeat"/> apunta del
    /// asiento hacia la pared.
    /// </summary>
    private static void AddScreenMount(Transform mounts, string name, Vector3 screenPos, Vector3 wallPos,
        Vector3 towardSeat)
    {
        Transform mount = EnergyTankBuilder.Group(mounts, "ScreenMount_" + name, Vector3.zero, Quaternion.identity);

        // Placa atornillada a la pared, ligeramente mayor que la pantalla.
        Vector3 platePos = Vector3.Lerp(screenPos, wallPos, 0.85f);
        EnergyTankBuilder.Piece(mount, "Plate", BracketPrefab, platePos,
            Quaternion.LookRotation(-towardSeat, Vector3.up),
            new Vector3(0.5f, 0.4f, 0.04f), CabinInteriorMaterials.Trim);

        // Brazo que nace en la pared y termina justo detrás del marco de la pantalla (sin asomar por delante).
        Vector3 armStart = wallPos;
        Vector3 armEnd = screenPos + towardSeat * 0.06f;
        Vector3 armCenter = (armStart + armEnd) * 0.5f;
        float armLength = Vector3.Distance(armStart, armEnd);
        EnergyTankBuilder.Piece(mount, "Arm", BracketPrefab, armCenter,
            Quaternion.LookRotation(towardSeat, Vector3.up),
            new Vector3(0.12f, 0.12f, armLength), CabinInteriorMaterials.Rust);
    }

    private static void BuildDecor(Transform decor)
    {
        // Tramos de tubería a lo largo del techo: decoración sin collider (tarea posterior los detalla).
        Vector3 pipeSize = new Vector3(0.12f, CabinInteriorInfo.FrontZ - CabinInteriorInfo.RearZ, 0.12f);
        Quaternion alongZ = Quaternion.Euler(90f, 0f, 0f);
        EnergyTankBuilder.Piece(decor, "Tuberia_Techo_Izquierda", PipePrefab,
            new Vector3(-CabinInteriorInfo.HalfWidth + 0.18f, CabinInteriorInfo.CeilingY - 0.18f, 0f),
            alongZ, pipeSize, CabinInteriorMaterials.Pipe);
        EnergyTankBuilder.Piece(decor, "Tuberia_Techo_Derecha", PipePrefab,
            new Vector3(CabinInteriorInfo.HalfWidth - 0.18f, CabinInteriorInfo.CeilingY - 0.18f, 0f),
            alongZ, pipeSize, CabinInteriorMaterials.Pipe);
    }

    private static void AddBoxCollider(Transform target, Vector3 size)
    {
        BoxCollider box = target.gameObject.AddComponent<BoxCollider>();
        box.size = size;
        box.center = Vector3.zero;
    }
}