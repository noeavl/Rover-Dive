using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Generador de la consola de palanca de dirección (DirectionLeverConsole) y ensamblador
/// de la jerarquía motriz del vehículo rover en escena.
/// </summary>
public static class DirectionLeverBuilder
{
    private const string PrefabsDirectory = "Assets/Prefabs";
    private const string PrefabPath = "Assets/Prefabs/DirectionLeverConsole.prefab";
    private const string MaterialsDirectory = "Assets/Materials/Lever";

    private const string MatHousingPath = "Assets/Materials/Lever/M_Lever_Housing.mat";
    private const string MatBezelPath = "Assets/Materials/Lever/M_Lever_Bezel.mat";
    private const string MatHandlePath = "Assets/Materials/Lever/M_Lever_Handle.mat";
    private const string MatSlotPath = "Assets/Materials/Lever/M_Lever_Slot.mat";
    private const string MatLabelsPath = "Assets/Materials/Lever/M_Lever_Labels.mat";
    private const string MatTerrainPath = "Assets/Materials/M_Ground_Terrain.mat";
    private const string TexGridPath = "Assets/Materials/T_Ground_Grid.png";

    // Muescas ordenadas para coincidir exactamente con el enum DireccionPalanca:
    // 0 = Ninguna (0.00f, centro/reposo)
    // 1 = Derecha (0.08f)
    // 2 = Izquierda (-0.08f)
    // 3 = Frente (0.16f)
    // 4 = Detras (-0.16f)
    private static readonly float[] NotchOffsets = { 0.00f, 0.08f, -0.08f, 0.16f, -0.16f };

    /// <summary>
    /// Genera y guarda el prefab modular de la consola de dirección en 'Assets/Prefabs/DirectionLeverConsole.prefab'.
    /// </summary>
    /// <returns>El prefab creado en el proyecto.</returns>
    [MenuItem("Tools/Rover-Dive/Generate Direction Lever Prefab")]
    public static GameObject BuildDirectionLeverPrefab()
    {
        if (!Directory.Exists(PrefabsDirectory))
        {
            Directory.CreateDirectory(PrefabsDirectory);
            AssetDatabase.Refresh();
        }

        GameObject console = BuildDirectionLeverHierarchy();
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(console, PrefabPath);
        Object.DestroyImmediate(console);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[DirectionLeverBuilder] Prefab generado en '{PrefabPath}'.");
        return savedPrefab;
    }

    /// <summary>
    /// Configura el objeto raíz Rover_Vehicle y la motricidad física en la escena activa.
    /// </summary>
    [MenuItem("Tools/Rover-Dive/Setup Vehicle Root and Movement in Active Scene")]
    public static void SetupVehicleInActiveScene()
    {
        SetupVehicleRootInScene(SceneManager.GetActiveScene());
    }

    /// <summary>
    /// Genera o localiza el objeto de terreno exterior Ground_Terrain con BoxCollider sólido
    /// (dimensiones mínimas de 300 x 1 x 300 m) y sitúa su superficie superior exactamente en Y = 0.
    /// </summary>
    /// <param name="scene">Escena donde buscar o crear el terreno exterior.</param>
    /// <returns>El GameObject Ground_Terrain configurado.</returns>
    public static GameObject CreateOrGetGroundTerrain(Scene scene = default)
    {
        GameObject terrain = null;
        if (scene.IsValid() && scene.isLoaded)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Ground_Terrain")
                {
                    terrain = root;
                    break;
                }
            }
        }

        if (terrain == null)
        {
            terrain = GameObject.Find("Ground_Terrain");
        }

        if (terrain == null)
        {
            terrain = GameObject.CreatePrimitive(PrimitiveType.Cube);
            terrain.name = "Ground_Terrain";
            terrain.transform.position = new Vector3(0f, -0.5f, 0f);
            terrain.transform.localScale = new Vector3(300f, 1f, 300f);

            if (scene.IsValid() && scene.isLoaded)
            {
                SceneManager.MoveGameObjectToScene(terrain, scene);
            }
            Undo.RegisterCreatedObjectUndo(terrain, "Create Ground_Terrain");
        }

        // Asegurar BoxCollider sólido
        BoxCollider col = terrain.GetComponent<BoxCollider>();
        if (col == null)
        {
            col = terrain.AddComponent<BoxCollider>();
        }
        col.isTrigger = false;

        // Asegurar dimensiones mínimas y posición para que la superficie superior esté en Y = 0
        if (terrain.transform.localScale.x < 100f || terrain.transform.localScale.z < 100f)
        {
            terrain.transform.localScale = new Vector3(300f, 1f, 300f);
        }
        terrain.transform.position = new Vector3(terrain.transform.position.x, -terrain.transform.localScale.y * 0.5f, terrain.transform.position.z);

        // Asignar material URP Lit oscuro/texturizado si tiene Renderer
        Renderer rend = terrain.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.sharedMaterial = GetOrCreateTerrainMaterial();
        }

        return terrain;
    }

    /// <summary>
    /// Configura o instancia la raíz Rover_Vehicle en la escena especificada (o activa por defecto),
    /// asegurando Rigidbody físico con masa y amortiguación, BoxCollider sólido, terreno exterior Ground_Terrain,
    /// emparentado rígido de cabina/consolas en disposición simétrica y VehicleMovementController con palancas vinculadas.
    /// </summary>
    /// <param name="scene">Escena donde buscar o crear el vehículo.</param>
    /// <returns>El GameObject raíz Rover_Vehicle configurado.</returns>
    public static GameObject SetupVehicleRootInScene(Scene scene = default)
    {
        // 0. Asegurar terreno exterior
        CreateOrGetGroundTerrain(scene);

        // 1. Buscar o crear el objeto raíz Rover_Vehicle
        GameObject vehicleRoot = null;
        if (scene.IsValid() && scene.isLoaded)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Rover_Vehicle")
                {
                    vehicleRoot = root;
                    break;
                }
            }
        }

        if (vehicleRoot == null)
        {
            vehicleRoot = GameObject.Find("Rover_Vehicle");
        }

        if (vehicleRoot == null)
        {
            vehicleRoot = new GameObject("Rover_Vehicle");
            if (scene.IsValid() && scene.isLoaded)
            {
                SceneManager.MoveGameObjectToScene(vehicleRoot, scene);
            }
            Undo.RegisterCreatedObjectUndo(vehicleRoot, "Create Rover_Vehicle");
        }

        // Configurar posición del vehículo
        vehicleRoot.transform.position = new Vector3(0f, 0f, -10f);

        // 2. Configurar Rigidbody
        Rigidbody rb = vehicleRoot.GetComponent<Rigidbody>();
        if (rb == null) rb = vehicleRoot.AddComponent<Rigidbody>();
        rb.mass = 800f;
        rb.linearDamping = 1.5f;
        rb.angularDamping = 3.0f;
        rb.isKinematic = false;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // 3. Configurar BoxCollider físico para colisiones contra obstáculos y apoyo sobre terreno
        BoxCollider col = vehicleRoot.GetComponent<BoxCollider>();
        if (col == null) col = vehicleRoot.AddComponent<BoxCollider>();
        col.isTrigger = false;
        col.center = new Vector3(0f, 1f, 0f);
        col.size = new Vector3(2.4f, 2.0f, 3.5f);

        // 4. Emparentar PlayerSeat y Consolas bajo Rover_Vehicle
        GameObject seat = GameObject.Find("PlayerSeat");
        if (seat == null)
        {
            Transform t = vehicleRoot.transform.Find("PlayerSeat");
            if (t != null) seat = t.gameObject;
        }
        if (seat != null)
        {
            if (seat.transform.parent != vehicleRoot.transform)
            {
                Undo.SetTransformParent(seat.transform, vehicleRoot.transform, "Parent PlayerSeat to Vehicle");
            }
            seat.transform.localPosition = new Vector3(0f, 1f, 0f);
            seat.transform.localRotation = Quaternion.identity;
        }

        GameObject gearConsole = GameObject.Find("GearLeverConsole");
        if (gearConsole == null)
        {
            Transform t = vehicleRoot.transform.Find("GearLeverConsole");
            if (t != null) gearConsole = t.gameObject;
        }
        if (gearConsole != null)
        {
            if (gearConsole.transform.parent != vehicleRoot.transform)
            {
                Undo.SetTransformParent(gearConsole.transform, vehicleRoot.transform, "Parent GearLeverConsole to Vehicle");
            }
            gearConsole.transform.localPosition = new Vector3(0.32f, 0.68f, 1.15f);
            gearConsole.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
        }

        GameObject dirConsole = null;
        if (scene.IsValid() && scene.isLoaded)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "DirectionLeverConsole")
                {
                    dirConsole = root;
                    break;
                }
            }
        }
        if (dirConsole == null)
        {
            Transform t = vehicleRoot.transform.Find("DirectionLeverConsole");
            if (t != null) dirConsole = t.gameObject;
        }
        if (dirConsole == null)
        {
            dirConsole = GameObject.Find("DirectionLeverConsole");
        }
        if (dirConsole == null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab != null)
            {
                dirConsole = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            }
            else
            {
                dirConsole = BuildDirectionLeverHierarchy();
            }
            if (scene.IsValid() && scene.isLoaded)
            {
                SceneManager.MoveGameObjectToScene(dirConsole, scene);
            }
            Undo.RegisterCreatedObjectUndo(dirConsole, "Create DirectionLeverConsole");
        }

        if (dirConsole.transform.parent != vehicleRoot.transform)
        {
            Undo.SetTransformParent(dirConsole.transform, vehicleRoot.transform, "Parent DirectionLeverConsole to Vehicle");
        }
        dirConsole.transform.localPosition = new Vector3(-0.32f, 0.68f, 1.15f);
        dirConsole.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);

        // 5. Configurar VehicleMovementController
        VehicleMovementController movement = vehicleRoot.GetComponent<VehicleMovementController>();
        if (movement == null) movement = vehicleRoot.AddComponent<VehicleMovementController>();

        GearLeverController gearController = Object.FindFirstObjectByType<GearLeverController>();
        if (gearController == null)
            gearController = vehicleRoot.GetComponentInChildren<GearLeverController>(true);

        DirectionLeverController dirController = Object.FindFirstObjectByType<DirectionLeverController>();
        if (dirController == null)
            dirController = vehicleRoot.GetComponentInChildren<DirectionLeverController>(true);

        movement.BindLevers(gearController, dirController);
        movement.EnforceRigidbodySetup();

        Debug.Log("[DirectionLeverBuilder] Rover_Vehicle configurado con éxito en la escena activa.");
        return vehicleRoot;
    }

    /// <summary>
    /// Construye la jerarquía GameObject completa de la consola de palanca de dirección (DirectionLeverConsole)
    /// en memoria, incluyendo base, riel, vástago móvil, colisionadores y componentes interactuables y controladores.
    /// </summary>
    /// <returns>El GameObject raíz de la consola creada.</returns>
    public static GameObject BuildDirectionLeverHierarchy()
    {
        EnsureMaterialsExist();

        Material matHousing = AssetDatabase.LoadAssetAtPath<Material>(MatHousingPath);
        Material matBezel = AssetDatabase.LoadAssetAtPath<Material>(MatBezelPath);
        Material matHandle = AssetDatabase.LoadAssetAtPath<Material>(MatHandlePath);
        Material matSlot = AssetDatabase.LoadAssetAtPath<Material>(MatSlotPath);

        GameObject root = new GameObject("DirectionLeverConsole");

        // Base Housing
        GameObject baseHousing = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseHousing.name = "Base_Housing";
        baseHousing.transform.SetParent(root.transform, false);
        baseHousing.transform.localPosition = new Vector3(0f, -0.02f, 0f);
        baseHousing.transform.localScale = new Vector3(0.18f, 0.08f, 0.44f);
        if (matHousing != null) baseHousing.GetComponent<Renderer>().sharedMaterial = matHousing;

        // Slot Recess
        GameObject slotRecess = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slotRecess.name = "Slot_Recess";
        slotRecess.transform.SetParent(root.transform, false);
        slotRecess.transform.localPosition = new Vector3(0f, 0.012f, 0f);
        slotRecess.transform.localScale = new Vector3(0.035f, 0.01f, 0.38f);
        if (matSlot != null) slotRecess.GetComponent<Renderer>().sharedMaterial = matSlot;
        SafeDestroyCollider(slotRecess);

        // Moving Lever
        GameObject movingLever = new GameObject("Moving_Direction_Lever");
        movingLever.transform.SetParent(root.transform, false);
        movingLever.transform.localPosition = new Vector3(0f, 0.05f, 0f);

        GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shaft.name = "Lever_Shaft";
        shaft.transform.SetParent(movingLever.transform, false);
        shaft.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        shaft.transform.localScale = new Vector3(0.018f, 0.16f, 0.018f);
        if (matHandle != null) shaft.GetComponent<Renderer>().sharedMaterial = matHandle;
        SafeDestroyCollider(shaft);

        BoxCollider boxCol = movingLever.AddComponent<BoxCollider>();
        boxCol.center = new Vector3(0f, 0.07f, 0f);
        boxCol.size = new Vector3(0.16f, 0.16f, 0.08f);

        CabinInteractable interactable = movingLever.AddComponent<CabinInteractable>();
        SerializedObject soInteractable = new SerializedObject(interactable);
        soInteractable.FindProperty("anchorLocalPosition").vector3Value = new Vector3(0f, 0.05f, 0f);
        soInteractable.FindProperty("dragAxis").vector3Value = Vector3.forward;
        soInteractable.FindProperty("minOffset").floatValue = -0.18f;
        soInteractable.FindProperty("maxOffset").floatValue = 0.18f;
        soInteractable.FindProperty("dragSensitivity").floatValue = 0.002f;
        soInteractable.FindProperty("highlightColor").colorValue = new Color(0.4f, 1.2f, 1.6f, 1f);
        soInteractable.ApplyModifiedPropertiesWithoutUndo();
        interactable.AnchorLocalPosition = new Vector3(0f, 0.05f, 0f);

        LeverSnapper snapper = movingLever.AddComponent<LeverSnapper>();
        SerializedObject soSnapper = new SerializedObject(snapper);
        SerializedProperty notchesProp = soSnapper.FindProperty("notchOffsets");
        notchesProp.arraySize = NotchOffsets.Length;
        for (int i = 0; i < NotchOffsets.Length; i++)
        {
            notchesProp.GetArrayElementAtIndex(i).floatValue = NotchOffsets[i];
        }
        soSnapper.ApplyModifiedPropertiesWithoutUndo();
        snapper.ConfigureNotches(NotchOffsets);

        DirectionLeverController dirController = movingLever.AddComponent<DirectionLeverController>();
        SerializedObject soDir = new SerializedObject(dirController);
        soDir.FindProperty("directionLever").objectReferenceValue = snapper;
        soDir.ApplyModifiedPropertiesWithoutUndo();
        dirController.ConfigureDirectionLever(snapper);

        return root;
    }

    private static void EnsureMaterialsExist()
    {
        GearLeverBuilder.EnsureMaterialsExist();
    }

    /// <summary>
    /// Obtiene o genera el material para el terreno base del vehículo, asignando la textura
    /// de cuadrícula métrica repetida (tiling) para visualizar el movimiento y rotación.
    /// </summary>
    /// <returns>Material configurado para el suelo exterior.</returns>
    private static Material GetOrCreateTerrainMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatTerrainPath);
        if (mat == null)
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");

            mat = new Material(litShader)
            {
                name = "M_Ground_Terrain"
            };
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Metallic", 0.05f);
            mat.SetFloat("_Smoothness", 0.20f);

            if (!Directory.Exists("Assets/Materials"))
            {
                Directory.CreateDirectory("Assets/Materials");
            }
            AssetDatabase.CreateAsset(mat, MatTerrainPath);
        }

        Texture2D texGrid = AssetDatabase.LoadAssetAtPath<Texture2D>(TexGridPath);
        if (texGrid != null && mat != null)
        {
            mat.SetTexture("_BaseMap", texGrid);
            mat.SetTexture("_MainTex", texGrid);
            mat.SetTextureScale("_BaseMap", new Vector2(150f, 150f));
            mat.SetTextureScale("_MainTex", new Vector2(150f, 150f));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(mat);
        }

        return mat;
    }

    private static void SafeDestroyCollider(GameObject go)
    {
        Collider col = go.GetComponent<Collider>();
        if (col != null)
            Object.DestroyImmediate(col);
    }
}
