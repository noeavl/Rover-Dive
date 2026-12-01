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
    private const string MatBootPath = "Assets/Materials/Lever/M_Lever_Boot.mat";
    private const string MatYellowBadgePath = "Assets/Materials/Lever/M_Lever_YellowBadge.mat";
    private const string TexDirectionBadgesPath = "Assets/Materials/Lever/T_Direction_Badges.png";
    private const string MatTerrainPath = "Assets/Materials/M_Ground_Terrain.mat";
    private const string TexGridPath = "Assets/Materials/T_Ground_Grid.png";
    public const string PhysicMaterialPath = "Assets/Materials/Physics/PM_Rover_Vehicle.physicMaterial";

    public const string BellowsBootName = "Bellows_Boot";
    public const string BootNeckName = "Boot_Neck";
    public const string JoystickShaftName = "Joystick_Shaft";
    public const string JoystickGripName = "Joystick_Grip";
    public const string JoystickTriggerName = "Joystick_Trigger";
    public const string JoystickHeadName = "Joystick_Head";
    public const string ButtonAccentName = "Button_Accent";
    public const string ButtonCoreName = "Button_Core";

    public const string BadgeFrontName = "Badge_3_Frente";
    public const string BadgeBackName = "Badge_4_Detras";
    public const string BadgeRightName = "Badge_1_Derecha";
    public const string BadgeLeftName = "Badge_2_Izquierda";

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
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying || EditorApplication.isPaused)
            {
                return;
            }

            if (!File.Exists(PrefabPath))
            {
                Debug.Log("[DirectionLeverBuilder] Generando prefab faltante DirectionLeverConsole.prefab...");
                BuildDirectionLeverPrefab();
            }
        };
    }

    /// <summary>
    /// Abre 'Assets/Scenes/SampleScene.unity', sincroniza la jerarquía de Rover_Vehicle, colisionador
    /// con material antifricción, inclinación de consolas Euler(-15, 0, 0) y enlaces de palancas,
    /// guardando los cambios en disco.
    /// </summary>
    [MenuItem("Tools/Rover-Dive/Synchronize SampleScene")]
    public static void SynchronizeSampleScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying || EditorApplication.isPaused)
        {
            return;
        }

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
        // La caja abarca la cabina entera (3,68 × 4,28 = la huella de las paredes, el piso y el techo).
        // Con 2,4 × 3,5 la cabina sobresalía medio metro por lado y al chocar se veía dentro de la roca.
        col.size = new Vector3(3.68f, 2.0f, 4.28f);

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
        if (seat == null)
        {
            seat = new GameObject("PlayerSeat");
            if (scene.IsValid() && scene.isLoaded)
            {
                SceneManager.MoveGameObjectToScene(seat, scene);
            }
            Undo.RegisterCreatedObjectUndo(seat, "Create PlayerSeat");
        }

        if (seat.transform.parent != vehicleRoot.transform)
        {
            Undo.SetTransformParent(seat.transform, vehicleRoot.transform, "Parent PlayerSeat to Vehicle");
        }
        seat.transform.localPosition = new Vector3(0f, 1f, 0f);
        seat.transform.localRotation = Quaternion.identity;
        EditorUtility.SetDirty(seat.transform);

        // Asegurar Main Camera con AudioListener y CabinCameraLook bajo PlayerSeat
        Camera mainCam = seat.GetComponentInChildren<Camera>(true);
        if (mainCam == null)
        {
            GameObject camGo = GameObject.FindWithTag("MainCamera");
            if (camGo == null)
            {
                camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                if (scene.IsValid() && scene.isLoaded)
                {
                    SceneManager.MoveGameObjectToScene(camGo, scene);
                }
                Undo.RegisterCreatedObjectUndo(camGo, "Create Main Camera");
            }
            mainCam = camGo.GetComponent<Camera>();
            if (mainCam == null)
            {
                mainCam = camGo.AddComponent<Camera>();
            }
            Undo.SetTransformParent(camGo.transform, seat.transform, "Parent Main Camera to PlayerSeat");
            camGo.transform.localPosition = Vector3.zero;
            camGo.transform.localRotation = Quaternion.identity;
        }

        if (mainCam != null)
        {
            mainCam.enabled = true;
            mainCam.targetDisplay = 0;
            if (mainCam.GetComponent<AudioListener>() == null)
            {
                mainCam.gameObject.AddComponent<AudioListener>();
            }
            if (mainCam.GetComponent<CabinCameraLook>() == null)
            {
                mainCam.gameObject.AddComponent<CabinCameraLook>();
            }
            EditorUtility.SetDirty(mainCam.gameObject);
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
            gearConsole.transform.localRotation = GearLeverBuilder.ConsoleRotation;

            SerializedObject soGearTrans = new SerializedObject(gearConsole.transform);
            SerializedProperty posProp = soGearTrans.FindProperty("m_LocalPosition");
            if (posProp != null) posProp.vector3Value = new Vector3(0.32f, 0.68f, 1.15f);
            SerializedProperty rotProp = soGearTrans.FindProperty("m_LocalRotation");
            if (rotProp != null) rotProp.quaternionValue = GearLeverBuilder.ConsoleRotation;
            SerializedProperty eulerProp = soGearTrans.FindProperty("m_LocalEulerAnglesHint");
            if (eulerProp != null) eulerProp.vector3Value = GearLeverBuilder.ConsoleEuler;
            soGearTrans.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(gearConsole.transform);

            Transform gearMoving = gearConsole.transform.Find("Moving_Lever");
            if (gearMoving != null)
            {
                gearMoving.localPosition = new Vector3(0f, 0.05f, -0.08f);
                gearMoving.localRotation = Quaternion.identity;
                EditorUtility.SetDirty(gearMoving);

                CabinInteractable gearInteractable = gearMoving.GetComponent<CabinInteractable>();
                if (gearInteractable != null)
                {
                    SerializedObject soGearInteractable = new SerializedObject(gearInteractable);
                    SerializedProperty initOffsetProp = soGearInteractable.FindProperty("initialOffset");
                    if (initOffsetProp != null) initOffsetProp.floatValue = -0.08f;
                    SerializedProperty anchorProp = soGearInteractable.FindProperty("anchorLocalPosition");
                    if (anchorProp != null) anchorProp.vector3Value = new Vector3(0f, 0.05f, 0f);
                    soGearInteractable.ApplyModifiedPropertiesWithoutUndo();
                    gearInteractable.AnchorLocalPosition = new Vector3(0f, 0.05f, 0f);
                    gearInteractable.SetOffset(-0.08f);
                    EditorUtility.SetDirty(gearInteractable);
                }

                LeverSnapper gearSnapper = gearMoving.GetComponent<LeverSnapper>();
                if (gearSnapper != null)
                {
                    gearSnapper.SnapOnRelease();
                    EditorUtility.SetDirty(gearSnapper);
                }
            }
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

        // Si existe una instancia previa pero no cuenta con el fuelle corrugado o carece del nuevo vástago/cuello, reemplazarla
        if (dirConsole != null && dirConsole.transform.childCount > 0 &&
            (dirConsole.transform.Find(BellowsBootName) == null || dirConsole.transform.Find("Moving_Direction_Lever/" + BootNeckName) == null))
        {
            Debug.Log("[DirectionLeverBuilder] Instancia previa de DirectionLeverConsole no posee Bellows_Boot o Boot_Neck. Reemplazando con instancia de prefab...");
            Object.DestroyImmediate(dirConsole);
            dirConsole = null;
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
        dirConsole.transform.localRotation = Quaternion.Euler(-15f, 0f, 0f);

        SerializedObject soDirTrans = new SerializedObject(dirConsole.transform);
        SerializedProperty dirPosProp = soDirTrans.FindProperty("m_LocalPosition");
        if (dirPosProp != null) dirPosProp.vector3Value = new Vector3(-0.32f, 0.68f, 1.15f);
        SerializedProperty dirRotProp = soDirTrans.FindProperty("m_LocalRotation");
        if (dirRotProp != null) dirRotProp.quaternionValue = Quaternion.Euler(-15f, 0f, 0f);
        SerializedProperty dirEulerProp = soDirTrans.FindProperty("m_LocalEulerAnglesHint");
        if (dirEulerProp != null) dirEulerProp.vector3Value = new Vector3(-15f, 0f, 0f);
        soDirTrans.ApplyModifiedProperties();

        Transform dirMoving = dirConsole.transform.Find("Moving_Direction_Lever");
        if (dirMoving != null)
        {
            dirMoving.localPosition = new Vector3(0f, 0.05f, 0f);
            dirMoving.localRotation = Quaternion.identity;
            EditorUtility.SetDirty(dirMoving);

            CabinInteractable dirInteractable = dirMoving.GetComponent<CabinInteractable>();
            if (dirInteractable != null)
            {
                SerializedObject soDirInteractable = new SerializedObject(dirInteractable);
                SerializedProperty pivotProp = soDirInteractable.FindProperty("pivotDrag");
                if (pivotProp != null) pivotProp.boolValue = true;
                SerializedProperty planarProp = soDirInteractable.FindProperty("planarDrag");
                if (planarProp != null) planarProp.boolValue = true;
                SerializedProperty anchorProp = soDirInteractable.FindProperty("anchorLocalPosition");
                if (anchorProp != null) anchorProp.vector3Value = new Vector3(0f, 0.05f, 0f);
                SerializedProperty initPlanarProp = soDirInteractable.FindProperty("initialPlanarOffset");
                if (initPlanarProp != null) initPlanarProp.vector2Value = Vector2.zero;
                SerializedProperty initOffsetProp = soDirInteractable.FindProperty("initialOffset");
                if (initOffsetProp != null) initOffsetProp.floatValue = 0f;
                SerializedProperty maxTiltProp = soDirInteractable.FindProperty("maxTiltAngle");
                if (maxTiltProp != null) maxTiltProp.floatValue = 22f;
                soDirInteractable.ApplyModifiedPropertiesWithoutUndo();

                dirInteractable.AnchorLocalPosition = new Vector3(0f, 0.05f, 0f);
                dirInteractable.ConfigurePivotDrag(
                    Vector3.right,
                    Vector3.forward,
                    new Vector2(-0.18f, -0.18f),
                    new Vector2(0.18f, 0.18f));
                EditorUtility.SetDirty(dirInteractable);
            }

            DirectionLeverController dirControllerInstance = dirMoving.GetComponent<DirectionLeverController>();
            if (dirControllerInstance != null)
            {
                dirControllerInstance.SetDirection(DireccionPalanca.Ninguna);
                EditorUtility.SetDirty(dirControllerInstance);
            }
        }

        PrefabUtility.RecordPrefabInstancePropertyModifications(dirConsole.transform);
        EditorUtility.SetDirty(dirConsole.transform);

        // 5. Configurar VehicleMovementController
        VehicleMovementController movement = vehicleRoot.GetComponent<VehicleMovementController>();
        if (movement == null) movement = vehicleRoot.AddComponent<VehicleMovementController>();

        GearLeverController gearController = gearConsole != null ? gearConsole.GetComponentInChildren<GearLeverController>(true) : null;
        if (gearController == null)
            gearController = vehicleRoot.GetComponentInChildren<GearLeverController>(true);
        if (gearController == null)
            gearController = Object.FindFirstObjectByType<GearLeverController>();

        DirectionLeverController dirController = dirConsole != null ? dirConsole.GetComponentInChildren<DirectionLeverController>(true) : null;
        if (dirController == null)
            dirController = vehicleRoot.GetComponentInChildren<DirectionLeverController>(true);
        if (dirController == null)
            dirController = Object.FindFirstObjectByType<DirectionLeverController>();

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
        soMovement.ApplyModifiedProperties();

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
    /// en memoria como joystick industrial con fuelle corrugado, mango ergonómico con botón y 4 badges cardinales.
    /// </summary>
    /// <returns>El GameObject raíz de la consola creada.</returns>
    public static GameObject BuildDirectionLeverHierarchy()
    {
        EnsureMaterialsExist();

        Material matHousing = AssetDatabase.LoadAssetAtPath<Material>(MatHousingPath);
        Material matBezel = AssetDatabase.LoadAssetAtPath<Material>(MatBezelPath);
        Material matHandle = AssetDatabase.LoadAssetAtPath<Material>(MatHandlePath);
        Material matSlot = AssetDatabase.LoadAssetAtPath<Material>(MatSlotPath);
        Material matBoot = AssetDatabase.LoadAssetAtPath<Material>(MatBootPath);
        Material matYellowBadge = AssetDatabase.LoadAssetAtPath<Material>(MatYellowBadgePath);

        GameObject root = new GameObject("DirectionLeverConsole");

        // 1. Base Housing (Cuerpo de consola oscuro con pernos de acento y biseles curvos)
        GameObject baseHousing = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseHousing.name = "Base_Housing";
        baseHousing.transform.SetParent(root.transform, false);
        baseHousing.transform.localPosition = new Vector3(0f, -0.02f, 0f);
        baseHousing.transform.localScale = new Vector3(0.24f, 0.08f, 0.26f);
        if (matHousing != null) baseHousing.GetComponent<Renderer>().sharedMaterial = matHousing;

        CreateSideBolt(baseHousing.transform, new Vector3(-0.122f, 0.01f, 0.09f), matBezel, "Bolt_FL");
        CreateSideBolt(baseHousing.transform, new Vector3(0.122f, 0.01f, 0.09f), matBezel, "Bolt_FR");
        CreateSideBolt(baseHousing.transform, new Vector3(-0.122f, 0.01f, -0.09f), matBezel, "Bolt_RL");
        CreateSideBolt(baseHousing.transform, new Vector3(0.122f, 0.01f, -0.09f), matBezel, "Bolt_RR");

        CreateBevelCap(baseHousing.transform, "Bevel_Front", new Vector3(0f, 0.038f, 0.128f), matBezel);
        CreateBevelCap(baseHousing.transform, "Bevel_Back", new Vector3(0f, 0.038f, -0.128f), matBezel);

        // 2. Cavidad central / Ranura para el fuelle
        GameObject slotRecess = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        slotRecess.name = "Slot_Recess";
        slotRecess.transform.SetParent(root.transform, false);
        slotRecess.transform.localPosition = new Vector3(0f, 0.021f, 0f);
        slotRecess.transform.localScale = new Vector3(0.13f, 0.003f, 0.13f);
        if (matSlot != null) slotRecess.GetComponent<Renderer>().sharedMaterial = matSlot;
        SafeDestroyCollider(slotRecess);

        // 3. Fuelle de goma escalonado tipo acordeón (Bellows_Boot)
        GameObject bellows = new GameObject(BellowsBootName);
        bellows.transform.SetParent(root.transform, false);
        bellows.transform.localPosition = new Vector3(0f, 0.02f, 0f);

        float[] ringScales = { 0.115f, 0.100f, 0.085f, 0.070f, 0.055f };
        float[] ringHeights = { 0.005f, 0.012f, 0.019f, 0.026f, 0.033f };
        for (int i = 0; i < ringScales.Length; i++)
        {
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = $"Boot_Ring_{i}";
            ring.transform.SetParent(bellows.transform, false);
            ring.transform.localPosition = new Vector3(0f, ringHeights[i], 0f);
            ring.transform.localScale = new Vector3(ringScales[i], 0.007f, ringScales[i]);
            if (matBoot != null) ring.GetComponent<Renderer>().sharedMaterial = matBoot;
            SafeDestroyCollider(ring);
        }

        // 4. Badges / Marcas cardinales amarillas con flechas direccionales (3 Frente, 4 Detras, 1 Derecha, 2 Izquierda)
        CreateCardinalBadge(root.transform, BadgeFrontName, new Vector3(0f, 0.025f, 0.095f), new Vector3(0f, 0.003f, 0.008f), new Vector3(0.012f, 0.002f, 0.016f), matYellowBadge, matHousing);
        CreateCardinalBadge(root.transform, BadgeBackName, new Vector3(0f, 0.025f, -0.095f), new Vector3(0f, 0.003f, -0.008f), new Vector3(0.012f, 0.002f, 0.016f), matYellowBadge, matHousing);
        CreateCardinalBadge(root.transform, BadgeRightName, new Vector3(0.085f, 0.025f, 0f), new Vector3(0.008f, 0.003f, 0f), new Vector3(0.016f, 0.002f, 0.012f), matYellowBadge, matHousing);
        CreateCardinalBadge(root.transform, BadgeLeftName, new Vector3(-0.085f, 0.025f, 0f), new Vector3(-0.008f, 0.003f, 0f), new Vector3(0.016f, 0.002f, 0.012f), matYellowBadge, matHousing);

        // 5. Palanca Móvil (Moving_Direction_Lever) y Mango Ergonómico Industrial Conectado
        GameObject movingLever = new GameObject("Moving_Direction_Lever");
        movingLever.transform.SetParent(root.transform, false);
        movingLever.transform.localPosition = new Vector3(0f, 0.05f, 0f);

        // Cuello de inserción en el fuelle (Boot_Neck)
        GameObject bootNeck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bootNeck.name = BootNeckName;
        bootNeck.transform.SetParent(movingLever.transform, false);
        bootNeck.transform.localPosition = new Vector3(0f, 0.015f, 0f);
        bootNeck.transform.localRotation = Quaternion.identity;
        bootNeck.transform.localScale = new Vector3(0.026f, 0.020f, 0.026f);
        if (matBoot != null) bootNeck.GetComponent<Renderer>().sharedMaterial = matBoot;
        SafeDestroyCollider(bootNeck);

        // Vástago cilíndrico continuo oscuro (Joystick_Shaft y alias Lever_Shaft)
        GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        shaft.name = JoystickShaftName;
        shaft.transform.SetParent(movingLever.transform, false);
        shaft.transform.localPosition = new Vector3(0f, 0.055f, -0.008f);
        shaft.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
        shaft.transform.localScale = new Vector3(0.022f, 0.045f, 0.022f);
        if (matHandle != null) shaft.GetComponent<Renderer>().sharedMaterial = matHandle;
        SafeDestroyCollider(shaft);

        GameObject legacyShaft = new GameObject("Lever_Shaft");
        legacyShaft.transform.SetParent(movingLever.transform, false);
        legacyShaft.transform.localPosition = shaft.transform.localPosition;
        legacyShaft.transform.localRotation = shaft.transform.localRotation;

        // Empuñadura ergonómica anatómica (Joystick_Grip y alias Lever_Grip)
        GameObject grip = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        grip.name = JoystickGripName;
        grip.transform.SetParent(movingLever.transform, false);
        grip.transform.localPosition = new Vector3(0f, 0.115f, -0.022f);
        grip.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
        grip.transform.localScale = new Vector3(0.040f, 0.045f, 0.044f);
        if (matHousing != null) grip.GetComponent<Renderer>().sharedMaterial = matHousing;
        SafeDestroyCollider(grip);

        GameObject legacyGrip = new GameObject("Lever_Grip");
        legacyGrip.transform.SetParent(movingLever.transform, false);
        legacyGrip.transform.localPosition = grip.transform.localPosition;
        legacyGrip.transform.localRotation = grip.transform.localRotation;

        // Gatillo amarillo de inserción (Joystick_Trigger). El mango se arma "de frente" al conductor
        // (gatillo y cabezal hacia -Z, inclinación hacia +Z), como si la palanca girara 180°, sin tocar el
        // mapeo de control: empujar hacia adelante (+Z) sigue siendo Frente.
        GameObject trigger = GameObject.CreatePrimitive(PrimitiveType.Cube);
        trigger.name = JoystickTriggerName;
        trigger.transform.SetParent(movingLever.transform, false);
        trigger.transform.localPosition = new Vector3(0f, 0.100f, -0.042f);
        trigger.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
        trigger.transform.localScale = new Vector3(0.018f, 0.016f, 0.008f);
        if (matYellowBadge != null) trigger.GetComponent<Renderer>().sharedMaterial = matYellowBadge;
        SafeDestroyCollider(trigger);

        // Cabezal superior biselado continuo (Joystick_Head)
        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        head.name = JoystickHeadName;
        head.transform.SetParent(movingLever.transform, false);
        head.transform.localPosition = new Vector3(0f, 0.155f, -0.032f);
        head.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
        head.transform.localScale = new Vector3(0.042f, 0.015f, 0.042f);
        if (matHousing != null) head.GetComponent<Renderer>().sharedMaterial = matHousing;
        SafeDestroyCollider(head);

        // Anillo bisel plateado del botón superior (Button_Accent)
        GameObject buttonAccent = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        buttonAccent.name = ButtonAccentName;
        buttonAccent.transform.SetParent(movingLever.transform, false);
        buttonAccent.transform.localPosition = new Vector3(0f, 0.168f, -0.035f);
        buttonAccent.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
        buttonAccent.transform.localScale = new Vector3(0.026f, 0.004f, 0.026f);
        if (matBezel != null) buttonAccent.GetComponent<Renderer>().sharedMaterial = matBezel;
        SafeDestroyCollider(buttonAccent);

        // Núcleo central del botón superior (Button_Core)
        GameObject buttonCore = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        buttonCore.name = ButtonCoreName;
        buttonCore.transform.SetParent(movingLever.transform, false);
        buttonCore.transform.localPosition = new Vector3(0f, 0.170f, -0.035f);
        buttonCore.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
        buttonCore.transform.localScale = new Vector3(0.016f, 0.003f, 0.016f);
        if (matHousing != null) buttonCore.GetComponent<Renderer>().sharedMaterial = matHousing;
        SafeDestroyCollider(buttonCore);

        // BoxCollider de interacción centrado para abarcar todo el mango, gatillo y cabezal
        BoxCollider boxCol = movingLever.AddComponent<BoxCollider>();
        boxCol.center = new Vector3(0f, 0.12f, 0.025f);
        boxCol.size = new Vector3(0.12f, 0.20f, 0.12f);

        // CabinInteractable con arrastre planar y pivote angular fijo
        CabinInteractable interactable = movingLever.AddComponent<CabinInteractable>();
        SerializedObject soInteractable = new SerializedObject(interactable);
        soInteractable.FindProperty("anchorLocalPosition").vector3Value = new Vector3(0f, 0.05f, 0f);
        soInteractable.FindProperty("dragAxis").vector3Value = Vector3.forward;
        soInteractable.FindProperty("minOffset").floatValue = -0.18f;
        soInteractable.FindProperty("maxOffset").floatValue = 0.18f;
        soInteractable.FindProperty("dragSensitivity").floatValue = 0.002f;
        soInteractable.FindProperty("highlightColor").colorValue = new Color(0.4f, 1.2f, 1.6f, 1f);
        SerializedProperty pivotProp = soInteractable.FindProperty("pivotDrag");
        if (pivotProp != null) pivotProp.boolValue = true;
        SerializedProperty planarProp = soInteractable.FindProperty("planarDrag");
        if (planarProp != null) planarProp.boolValue = true;
        SerializedProperty planarAxisXProp = soInteractable.FindProperty("planarAxisX");
        if (planarAxisXProp != null) planarAxisXProp.vector3Value = Vector3.right;
        SerializedProperty planarAxisYProp = soInteractable.FindProperty("planarAxisY");
        if (planarAxisYProp != null) planarAxisYProp.vector3Value = Vector3.forward;
        SerializedProperty planarMinProp = soInteractable.FindProperty("planarMin");
        if (planarMinProp != null) planarMinProp.vector2Value = new Vector2(-0.18f, -0.18f);
        SerializedProperty planarMaxProp = soInteractable.FindProperty("planarMax");
        if (planarMaxProp != null) planarMaxProp.vector2Value = new Vector2(0.18f, 0.18f);
        SerializedProperty maxTiltProp = soInteractable.FindProperty("maxTiltAngle");
        if (maxTiltProp != null) maxTiltProp.floatValue = 22f;
        SerializedProperty initPlanarProp = soInteractable.FindProperty("initialPlanarOffset");
        if (initPlanarProp != null) initPlanarProp.vector2Value = Vector2.zero;
        SerializedProperty initOffsetProp = soInteractable.FindProperty("initialOffset");
        if (initOffsetProp != null) initOffsetProp.floatValue = 0f;
        soInteractable.ApplyModifiedPropertiesWithoutUndo();
        interactable.AnchorLocalPosition = new Vector3(0f, 0.05f, 0f);
        interactable.ConfigurePivotDrag(
            Vector3.right,
            Vector3.forward,
            new Vector2(-0.18f, -0.18f),
            new Vector2(0.18f, 0.18f));

        // LeverSnapper con muescas cardinales 2D
        LeverSnapper snapper = movingLever.AddComponent<LeverSnapper>();
        SerializedObject soSnapper = new SerializedObject(snapper);
        SerializedProperty notchesProp = soSnapper.FindProperty("notchOffsets");
        notchesProp.arraySize = NotchOffsets.Length;
        for (int i = 0; i < NotchOffsets.Length; i++)
        {
            notchesProp.GetArrayElementAtIndex(i).floatValue = NotchOffsets[i];
        }
        SerializedProperty planarNotchesProp = soSnapper.FindProperty("planarNotchOffsets");
        if (planarNotchesProp != null)
        {
            Vector2[] cardinalNotches = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0.08f, 0f),
                new Vector2(-0.08f, 0f),
                new Vector2(0f, 0.08f),
                new Vector2(0f, -0.08f)
            };
            planarNotchesProp.arraySize = cardinalNotches.Length;
            for (int i = 0; i < cardinalNotches.Length; i++)
            {
                planarNotchesProp.GetArrayElementAtIndex(i).vector2Value = cardinalNotches[i];
            }
        }
        soSnapper.ApplyModifiedPropertiesWithoutUndo();
        snapper.ConfigureNotches(NotchOffsets);
        snapper.ConfigurePlanarNotches(new[]
        {
            new Vector2(0f, 0f),
            new Vector2(0.08f, 0f),
            new Vector2(-0.08f, 0f),
            new Vector2(0f, 0.08f),
            new Vector2(0f, -0.08f)
        });

        // DirectionLeverController
        DirectionLeverController dirController = movingLever.AddComponent<DirectionLeverController>();
        SerializedObject soDir = new SerializedObject(dirController);
        soDir.FindProperty("directionLever").objectReferenceValue = snapper;
        soDir.ApplyModifiedPropertiesWithoutUndo();
        dirController.ConfigureDirectionLever(snapper);

        return root;
    }

    private static GameObject CreateCardinalBadge(Transform parent, string name, Vector3 localPos, Vector3 arrowLocalPos, Vector3 arrowScale, Material matBadge, Material matArrow)
    {
        GameObject badge = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        badge.name = name;
        badge.transform.SetParent(parent, false);
        badge.transform.localPosition = localPos;
        badge.transform.localRotation = Quaternion.identity;
        badge.transform.localScale = new Vector3(0.038f, 0.004f, 0.038f);
        if (matBadge != null) badge.GetComponent<Renderer>().sharedMaterial = matBadge;
        SafeDestroyCollider(badge);

        GameObject arrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
        arrow.name = "Arrow";
        arrow.transform.SetParent(badge.transform, false);
        arrow.transform.localPosition = arrowLocalPos;
        arrow.transform.localRotation = Quaternion.identity;
        arrow.transform.localScale = arrowScale;
        if (matArrow != null) arrow.GetComponent<Renderer>().sharedMaterial = matArrow;
        SafeDestroyCollider(arrow);

        return badge;
    }

    private static void CreateSideBolt(Transform parent, Vector3 localPos, Material mat, string name)
    {
        GameObject bolt = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bolt.name = name;
        bolt.transform.SetParent(parent, false);
        bolt.transform.localPosition = localPos;
        bolt.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        bolt.transform.localScale = new Vector3(0.016f, 0.005f, 0.016f);
        if (mat != null) bolt.GetComponent<Renderer>().sharedMaterial = mat;
        SafeDestroyCollider(bolt);
    }

    private static void CreateBevelCap(Transform parent, string name, Vector3 localPos, Material mat)
    {
        GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cap.name = name;
        cap.transform.SetParent(parent, false);
        cap.transform.localPosition = localPos;
        cap.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        cap.transform.localScale = new Vector3(0.012f, 0.09f, 0.012f);
        if (mat != null) cap.GetComponent<Renderer>().sharedMaterial = mat;
        SafeDestroyCollider(cap);
    }

    public static void EnsureMaterialsExist()
    {
        GearLeverBuilder.EnsureMaterialsExist();

        GetOrCreateMaterial(MatBootPath, new Color(0.12f, 0.12f, 0.13f, 1f), 0.02f, 0.15f);
        Material matYellow = GetOrCreateMaterial(MatYellowBadgePath, new Color(0.95f, 0.78f, 0.10f, 1f), 0.05f, 0.50f);

        Texture2D texBadges = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDirectionBadgesPath);
        if (texBadges != null && matYellow != null)
        {
            matYellow.SetTexture("_BaseMap", texBadges);
            matYellow.SetTexture("_MainTex", texBadges);
            matYellow.SetColor("_BaseColor", new Color(0.95f, 0.78f, 0.10f, 1f));
            matYellow.SetColor("_Color", new Color(0.95f, 0.78f, 0.10f, 1f));
        }
    }

    private static Material GetOrCreateMaterial(string path, Color baseColor, float metallic, float smoothness, bool emission = false)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");

            mat = new Material(litShader)
            {
                name = Path.GetFileNameWithoutExtension(path)
            };
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);

            if (emission)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            if (!Directory.Exists(MaterialsDirectory))
            {
                Directory.CreateDirectory(MaterialsDirectory);
            }
            AssetDatabase.CreateAsset(mat, path);
        }
        return mat;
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
