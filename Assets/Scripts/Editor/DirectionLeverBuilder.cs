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
    public const string PhysicMaterialPath = "Assets/Materials/Physics/PM_Rover_Vehicle.physicMaterial";

    public const string MarkingsPanelName = "Markings_Panel";
    public const string PanelBaseName = "Panel_Base";
    public const string PositionPointerName = "Position_Pointer";

    /// <summary>
    /// Nombres de los ticks físicos 3D correspondientes a los 5 índices del enum DireccionPalanca y muescas:
    /// Index 0: 0.00f -> Tick_0 (Centro / Reposo)
    /// Index 1: 0.08f -> Tick_1 (Derecha)
    /// Index 2: -0.08f -> Tick_2 (Izquierda)
    /// Index 3: 0.16f -> Tick_3 (Frente)
    /// Index 4: -0.16f -> Tick_4 (Detras)
    /// </summary>
    public static readonly string[] DirectionTickNames = { "Tick_0", "Tick_1", "Tick_2", "Tick_3", "Tick_4" };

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
        EnsureMaterialsExist();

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

    [InitializeOnLoadMethod]
    private static void AutoSyncPrefabOnLoad()
    {
        EditorApplication.delayCall += () =>
        {
            bool needsGeneration = false;
            if (!File.Exists(PrefabPath))
            {
                needsGeneration = true;
            }
            else
            {
                GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (existing == null || existing.transform.Find(MarkingsPanelName) == null)
                {
                    needsGeneration = true;
                }
            }

            if (needsGeneration)
            {
                Debug.Log("[DirectionLeverBuilder] Generando o actualizando prefab DirectionLeverConsole.prefab...");
                BuildDirectionLeverPrefab();
            }
        };
    }

    /// <summary>
    /// Abre 'Assets/Scenes/SampleScene.unity', sincroniza la jerarquía de Rover_Vehicle, colisionador
    /// con material antifricción, inclinación de consolas Euler(15, 0, 0) y enlaces de palancas,
    /// guardando los cambios en disco.
    /// </summary>
    [MenuItem("Tools/Rover-Dive/Synchronize SampleScene")]
    public static void SynchronizeSampleScene()
    {
        string scenePath = "Assets/Scenes/SampleScene.unity";
        Scene scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError($"[DirectionLeverBuilder] No se pudo abrir la escena en '{scenePath}'.");
            return;
        }

        SetupVehicleRootInScene(scene);

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[DirectionLeverBuilder] Escena '{scenePath}' sincronizada y guardada exitosamente.");
    }

    /// <summary>
    /// Ejecuta la suite de pruebas unitarias de DirectionLeverBuilderTests en el entorno del Editor y reporta el resultado en consola.
    /// </summary>
    [MenuItem("Tools/Rover-Dive/Run Direction Lever Tests")]
    public static void RunTests()
    {
        var testSuite = new DirectionLeverBuilderTests();
        var methods = typeof(DirectionLeverBuilderTests).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        int passed = 0;
        int failed = 0;

        foreach (var m in methods)
        {
            if (m.GetCustomAttributes(typeof(NUnit.Framework.TestAttribute), false).Length > 0)
            {
                try
                {
                    m.Invoke(testSuite, null);
                    Debug.Log($"[DirectionLeverBuilderTests - PASS] {m.Name}");
                    passed++;
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"[DirectionLeverBuilderTests - FAIL] {m.Name}: {ex.InnerException?.Message ?? ex.Message}");
                    failed++;
                }
            }
        }

        Debug.Log($"[DirectionLeverBuilderTests - SUMMARY] Total: {passed + failed}, Pasadas: {passed}, Fallidas: {failed}");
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

        PhysicsMaterial vehicleMat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(PhysicMaterialPath);
        if (vehicleMat != null)
        {
            col.sharedMaterial = vehicleMat;
            SerializedObject soCol = new SerializedObject(col);
            SerializedProperty matProp = soCol.FindProperty("m_Material");
            if (matProp != null) matProp.objectReferenceValue = vehicleMat;
            soCol.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorUtility.SetDirty(col);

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
            EditorUtility.SetDirty(seat.transform);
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

            SerializedObject soGearTrans = new SerializedObject(gearConsole.transform);
            SerializedProperty posProp = soGearTrans.FindProperty("m_LocalPosition");
            if (posProp != null) posProp.vector3Value = new Vector3(0.32f, 0.68f, 1.15f);
            SerializedProperty rotProp = soGearTrans.FindProperty("m_LocalRotation");
            if (rotProp != null) rotProp.quaternionValue = Quaternion.Euler(15f, 0f, 0f);
            SerializedProperty eulerProp = soGearTrans.FindProperty("m_LocalEulerAnglesHint");
            if (eulerProp != null) eulerProp.vector3Value = new Vector3(15f, 0f, 0f);
            soGearTrans.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(gearConsole.transform);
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

        SerializedObject soDirTrans = new SerializedObject(dirConsole.transform);
        SerializedProperty dirPosProp = soDirTrans.FindProperty("m_LocalPosition");
        if (dirPosProp != null) dirPosProp.vector3Value = new Vector3(-0.32f, 0.68f, 1.15f);
        SerializedProperty dirRotProp = soDirTrans.FindProperty("m_LocalRotation");
        if (dirRotProp != null) dirRotProp.quaternionValue = Quaternion.Euler(15f, 0f, 0f);
        SerializedProperty dirEulerProp = soDirTrans.FindProperty("m_LocalEulerAnglesHint");
        if (dirEulerProp != null) dirEulerProp.vector3Value = new Vector3(15f, 0f, 0f);
        soDirTrans.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.RecordPrefabInstancePropertyModifications(dirConsole.transform);
        EditorUtility.SetDirty(dirConsole.transform);

        // 5. Configurar VehicleMovementController
        VehicleMovementController movement = vehicleRoot.GetComponent<VehicleMovementController>();
        if (movement == null) movement = vehicleRoot.AddComponent<VehicleMovementController>();

        GearLeverController gearController = Object.FindFirstObjectByType<GearLeverController>();
        if (gearController == null)
            gearController = vehicleRoot.GetComponentInChildren<GearLeverController>(true);

        DirectionLeverController dirController = Object.FindFirstObjectByType<DirectionLeverController>();
        if (dirController == null)
            dirController = vehicleRoot.GetComponentInChildren<DirectionLeverController>(true);

        const string settingsPath = "Assets/Settings/VehicleMovementSettings.asset";
        VehicleMovementSettings movementSettings = AssetDatabase.LoadAssetAtPath<VehicleMovementSettings>(settingsPath);
        if (movementSettings == null)
        {
            movementSettings = ScriptableObject.CreateInstance<VehicleMovementSettings>();
            if (!Directory.Exists("Assets/Settings"))
            {
                Directory.CreateDirectory("Assets/Settings");
            }
            AssetDatabase.CreateAsset(movementSettings, settingsPath);
            AssetDatabase.SaveAssets();
        }

        SerializedObject soMovement = new SerializedObject(movement);
        if (movementSettings != null)
        {
            SerializedProperty sProp = soMovement.FindProperty("settings");
            if (sProp != null) sProp.objectReferenceValue = movementSettings;
        }
        if (gearController != null)
        {
            SerializedProperty gProp = soMovement.FindProperty("gearLever");
            if (gProp != null) gProp.objectReferenceValue = gearController;
        }
        if (dirController != null)
        {
            SerializedProperty dProp = soMovement.FindProperty("directionLever");
            if (dProp != null) dProp.objectReferenceValue = dirController;
        }
        if (vehicleMat != null)
        {
            SerializedProperty vMatProp = soMovement.FindProperty("vehiclePhysicMaterial");
            if (vMatProp != null) vMatProp.objectReferenceValue = vehicleMat;
        }
        soMovement.ApplyModifiedPropertiesWithoutUndo();

        movement.VehiclePhysicMaterial = vehicleMat;
        movement.BindLevers(gearController, dirController);
        movement.EnforceRigidbodySetup();

        EditorUtility.SetDirty(movement);
        EditorUtility.SetDirty(rb);
        EditorUtility.SetDirty(vehicleRoot);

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
        Material matLabels = AssetDatabase.LoadAssetAtPath<Material>(MatLabelsPath);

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

        GameObject lateralSlot = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lateralSlot.name = "Slot_Recess_Lateral";
        lateralSlot.transform.SetParent(root.transform, false);
        lateralSlot.transform.localPosition = new Vector3(0f, 0.013f, 0f);
        lateralSlot.transform.localScale = new Vector3(0.38f, 0.01f, 0.035f);
        if (matSlot != null) lateralSlot.GetComponent<Renderer>().sharedMaterial = matSlot;
        SafeDestroyCollider(lateralSlot);

        // Markings_Panel (Panel lateral con marcas de muescas y ticks 3D)
        GameObject markingsPanel = new GameObject(MarkingsPanelName);
        markingsPanel.transform.SetParent(root.transform, false);
        markingsPanel.transform.localPosition = new Vector3(0.055f, 0.026f, 0f);
        markingsPanel.transform.localRotation = Quaternion.identity;

        // Panel_Base con matLabels (M_Lever_Labels.mat)
        GameObject panelBase = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panelBase.name = PanelBaseName;
        panelBase.transform.SetParent(markingsPanel.transform, false);
        panelBase.transform.localPosition = Vector3.zero;
        panelBase.transform.localRotation = Quaternion.identity;
        panelBase.transform.localScale = new Vector3(0.045f, 0.002f, 0.40f);
        if (matLabels != null) panelBase.GetComponent<Renderer>().sharedMaterial = matLabels;
        SafeDestroyCollider(panelBase);

        // 5 Ticks físicos 3D alineados con las muescas de dirección:
        // Index 0: 0.00f -> Tick_0 (Centro / Reposo)
        // Index 1: 0.08f -> Tick_1 (Derecha)
        // Index 2: -0.08f -> Tick_2 (Izquierda)
        // Index 3: 0.16f -> Tick_3 (Frente)
        // Index 4: -0.16f -> Tick_4 (Detras)
        for (int i = 0; i < NotchOffsets.Length; i++)
        {
            float z = NotchOffsets[i];
            string tickName = DirectionTickNames[i];

            GameObject tick = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tick.name = tickName;
            tick.transform.SetParent(markingsPanel.transform, false);
            tick.transform.localPosition = new Vector3(-0.016f, 0.002f, z);
            tick.transform.localRotation = Quaternion.identity;
            tick.transform.localScale = new Vector3(0.008f, 0.003f, 0.004f);
            if (matBezel != null) tick.GetComponent<Renderer>().sharedMaterial = matBezel;
            SafeDestroyCollider(tick);
        }

        // Moving Lever
        GameObject movingLever = new GameObject("Moving_Direction_Lever");
        movingLever.transform.SetParent(root.transform, false);
        movingLever.transform.localPosition = new Vector3(0f, 0.05f, 0f);

        GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shaft.name = "Lever_Shaft";
        shaft.transform.SetParent(movingLever.transform, false);
        shaft.transform.localPosition = new Vector3(0f, 0.035f, 0.025f);
        shaft.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
        shaft.transform.localScale = new Vector3(0.018f, 0.16f, 0.018f);
        if (matHandle != null) shaft.GetComponent<Renderer>().sharedMaterial = matHandle;
        SafeDestroyCollider(shaft);

        GameObject grip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        grip.name = "Lever_Grip";
        grip.transform.SetParent(movingLever.transform, false);
        grip.transform.localPosition = new Vector3(0f, 0.18f, 0.07f);
        grip.transform.localScale = new Vector3(0.055f, 0.045f, 0.075f);
        if (matHandle != null) grip.GetComponent<Renderer>().sharedMaterial = matHandle;
        SafeDestroyCollider(grip);

        // Position_Pointer (Puntero indicador solidario a la palanca orientado hacia Markings_Panel)
        GameObject pointer = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pointer.name = PositionPointerName;
        pointer.transform.SetParent(movingLever.transform, false);
        pointer.transform.localPosition = new Vector3(0.025f, -0.022f, 0f);
        pointer.transform.localRotation = Quaternion.identity;
        pointer.transform.localScale = new Vector3(0.020f, 0.004f, 0.006f);
        if (matLabels != null) pointer.GetComponent<Renderer>().sharedMaterial = matLabels;
        SafeDestroyCollider(pointer);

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
        interactable.ConfigurePlanarDrag(
            Vector3.right,
            Vector3.forward,
            new Vector2(-0.18f, -0.18f),
            new Vector2(0.18f, 0.18f));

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
        snapper.ConfigurePlanarNotches(new[]
        {
            new Vector2(0f, 0f),
            new Vector2(0.08f, 0f),
            new Vector2(-0.08f, 0f),
            new Vector2(0f, 0.16f),
            new Vector2(0f, -0.16f)
        });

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
