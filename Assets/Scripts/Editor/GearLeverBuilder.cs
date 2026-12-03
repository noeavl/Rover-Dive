using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generador de la consola de palanca de cambios de marcha 3D para la cabina del rover.
/// Construye la consola modular (base, bisel superior curvo, riel empotrado, panel de marcas
/// y palanca móvil con empuñadura en T, puntero, colisionador y componentes interactuables).
/// </summary>
public static class GearLeverBuilder
{
    private const string PrefabsDirectory = "Assets/Prefabs";
    private const string PrefabPath = "Assets/Prefabs/GearLeverConsole.prefab";
    private const string MaterialsDirectory = "Assets/Materials/Lever";

    private const string MatHousingPath = "Assets/Materials/Lever/M_Lever_Housing.mat";
    private const string MatBezelPath = "Assets/Materials/Lever/M_Lever_Bezel.mat";
    private const string MatHandlePath = "Assets/Materials/Lever/M_Lever_Handle.mat";
    private const string MatSlotPath = "Assets/Materials/Lever/M_Lever_Slot.mat";
    private const string MatLabelsPath = "Assets/Materials/Lever/M_Lever_Labels.mat";
    private const string TexLabelsPath = "Assets/Materials/Lever/T_GearLever_Labels.png";

    private static readonly float[] NotchOffsets = { -0.16f, -0.08f, 0.00f, 0.08f, 0.16f };
    /// <summary>
    /// Orientación de la consola en la cabina: girada 180° (la R queda al fondo, lejos del conductor, y las
    /// etiquetas se leen derechas desde el asiento) e inclinada 15° con su cara superior hacia el conductor.
    /// Empujar la palanca hacia adelante la lleva hacia la R.
    /// </summary>
    public static readonly Vector3 ConsoleEuler = new Vector3(15f, 180f, 0f);
    public static readonly Quaternion ConsoleRotation = Quaternion.Euler(ConsoleEuler);

    private static readonly string[] NotchLabels = { "R", "N", "1", "2", "3" };

    [MenuItem("Tools/Rover-Dive/Generate Gear Lever Prefab")]
    public static GameObject BuildGearLeverPrefab()
    {
        EnsureMaterialsExist();

        if (!Directory.Exists(PrefabsDirectory))
        {
            Directory.CreateDirectory(PrefabsDirectory);
            AssetDatabase.Refresh();
        }

        GameObject console = BuildConsoleHierarchy();
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(console, PrefabPath);
        Object.DestroyImmediate(console);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[GearLeverBuilder] Prefab de consola de palanca de cambios generado con éxito en '{PrefabPath}'.");
        return savedPrefab;
    }

    [MenuItem("Tools/Rover-Dive/Generate Gear Lever Prefab and Scene Instance")]
    public static GameObject GeneratePrefabAndSceneInstance()
    {
        GameObject prefab = BuildGearLeverPrefab();
        GameObject instance = CreateSceneInstance(prefab);
        return instance;
    }

    [InitializeOnLoadMethod]
    private static void AutoGeneratePrefabIfMissing()
    {
        EditorApplication.delayCall += () =>
        {
            if (!File.Exists(PrefabPath))
            {
                Debug.Log("[GearLeverBuilder] Generando prefab faltante GearLeverConsole.prefab...");
                BuildGearLeverPrefab();
            }
        };
    }

    /// <summary>
    /// Crea una instancia del prefab en la escena activa en la posición ergonómica de la cabina.
    /// </summary>
    public static GameObject CreateSceneInstance(GameObject prefab = null)
    {
        if (prefab == null)
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

        GameObject instance;
        if (prefab != null)
        {
            instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(instance, "Instantiate Gear Lever Console");
        }
        else
        {
            instance = BuildConsoleHierarchy();
            Undo.RegisterCreatedObjectUndo(instance, "Create Gear Lever Console");
        }

        instance.transform.position = new Vector3(0.32f, 0.68f, -8.85f);
        instance.transform.rotation = ConsoleRotation;

        Selection.activeGameObject = instance;
        Debug.Log($"[GearLeverBuilder] Instancia de consola colocada en {instance.transform.position}.");
        return instance;
    }

    /// <summary>
    /// Construye la jerarquía completa de la consola de palanca de cambios en memoria.
    /// </summary>
    public static GameObject BuildConsoleHierarchy()
    {
        EnsureMaterialsExist();

        Material matHousing = AssetDatabase.LoadAssetAtPath<Material>(MatHousingPath);
        Material matBezel = AssetDatabase.LoadAssetAtPath<Material>(MatBezelPath);
        Material matHandle = AssetDatabase.LoadAssetAtPath<Material>(MatHandlePath);
        Material matSlot = AssetDatabase.LoadAssetAtPath<Material>(MatSlotPath);
        Material matLabels = AssetDatabase.LoadAssetAtPath<Material>(MatLabelsPath);

        // 1. Raíz de la consola
        GameObject consoleRoot = new GameObject("GearLeverConsole");
        consoleRoot.transform.position = Vector3.zero;
        consoleRoot.transform.rotation = Quaternion.identity;

        // 2. Base_Housing (Cuerpo de montaje oscuro con pernos de acento laterales)
        GameObject baseHousing = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseHousing.name = "Base_Housing";
        baseHousing.transform.SetParent(consoleRoot.transform, false);
        baseHousing.transform.localPosition = new Vector3(0f, -0.02f, 0f);
        baseHousing.transform.localRotation = Quaternion.identity;
        baseHousing.transform.localScale = new Vector3(0.18f, 0.08f, 0.44f);
        baseHousing.GetComponent<Renderer>().sharedMaterial = matHousing;
        
        // Conservar BoxCollider en Base_Housing para permitir la selección de la consola completa
        // en Scene View y definir el volumen físico de la base (isTrigger = false, tamaño físico = 0.18 x 0.08 x 0.44).
        BoxCollider housingCollider = baseHousing.GetComponent<BoxCollider>();
        if (housingCollider == null)
        {
            housingCollider = baseHousing.AddComponent<BoxCollider>();
        }
        housingCollider.isTrigger = false;
        housingCollider.center = Vector3.zero;
        housingCollider.size = Vector3.one;

        CreateSideBolt(baseHousing.transform, new Vector3(-0.092f, 0.01f, 0.16f), matBezel, "Bolt_FL");
        CreateSideBolt(baseHousing.transform, new Vector3(0.092f, 0.01f, 0.16f), matBezel, "Bolt_FR");
        CreateSideBolt(baseHousing.transform, new Vector3(-0.092f, 0.01f, -0.16f), matBezel, "Bolt_RL");
        CreateSideBolt(baseHousing.transform, new Vector3(0.092f, 0.01f, -0.16f), matBezel, "Bolt_RR");

        // 3. Bezel_Top (Placa frontal de aluminio cepillado con apertura central para la ranura)
        GameObject bezelTop = new GameObject("Bezel_Top");
        bezelTop.transform.SetParent(consoleRoot.transform, false);
        bezelTop.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        bezelTop.transform.localRotation = Quaternion.identity;

        CreateSubPlate(bezelTop.transform, "Plate_Left", new Vector3(-0.055f, 0f, 0f), new Vector3(0.07f, 0.01f, 0.42f), matBezel);
        CreateSubPlate(bezelTop.transform, "Plate_Right", new Vector3(0.055f, 0f, 0f), new Vector3(0.07f, 0.01f, 0.42f), matBezel);
        CreateSubPlate(bezelTop.transform, "Plate_Front", new Vector3(0f, 0f, 0.195f), new Vector3(0.04f, 0.01f, 0.03f), matBezel);
        CreateSubPlate(bezelTop.transform, "Plate_Back", new Vector3(0f, 0f, -0.195f), new Vector3(0.04f, 0.01f, 0.03f), matBezel);

        CreateBevelCap(bezelTop.transform, "Bevel_Front", new Vector3(0f, -0.003f, 0.21f), matBezel);
        CreateBevelCap(bezelTop.transform, "Bevel_Rear", new Vector3(0f, -0.003f, -0.21f), matBezel);

        // 4. Slot_Recess (Riel interior longitudinal oscuro)
        GameObject slotRecess = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slotRecess.name = "Slot_Recess";
        slotRecess.transform.SetParent(consoleRoot.transform, false);
        slotRecess.transform.localPosition = new Vector3(0f, 0.012f, 0f);
        slotRecess.transform.localRotation = Quaternion.identity;
        slotRecess.transform.localScale = new Vector3(0.035f, 0.01f, 0.38f);
        slotRecess.GetComponent<Renderer>().sharedMaterial = matSlot;
        SafeDestroyCollider(slotRecess);

        // 5. Markings_Panel (Panel con marcas de posición y textura de marchas)
        GameObject markingsPanel = new GameObject("Markings_Panel");
        markingsPanel.transform.SetParent(consoleRoot.transform, false);
        markingsPanel.transform.localPosition = new Vector3(-0.055f, 0.026f, 0f);
        markingsPanel.transform.localRotation = Quaternion.identity;

        CreateSubPlate(markingsPanel.transform, "Panel_Base", Vector3.zero, new Vector3(0.045f, 0.002f, 0.40f), matLabels);

        for (int i = 0; i < NotchOffsets.Length; i++)
        {
            float z = NotchOffsets[i];
            string label = NotchLabels[i];

            // Marca/Tick físico como acento 3D alineado con la muesca
            GameObject tick = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tick.name = $"Tick_{label}";
            tick.transform.SetParent(markingsPanel.transform, false);
            tick.transform.localPosition = new Vector3(0.016f, 0.002f, z);
            tick.transform.localRotation = Quaternion.identity;
            tick.transform.localScale = new Vector3(0.008f, 0.003f, 0.004f);
            tick.GetComponent<Renderer>().sharedMaterial = matBezel;
            SafeDestroyCollider(tick);
        }

        // 6. Moving_Lever (Objeto interactuable que se desliza sobre el eje Z)
        GameObject movingLever = new GameObject("Moving_Lever");
        movingLever.transform.SetParent(consoleRoot.transform, false);
        movingLever.transform.localPosition = new Vector3(0f, 0.05f, -0.08f); // Posición inicial en Neutral (N)
        movingLever.transform.localRotation = Quaternion.identity;

        // Vástago de la palanca (Lever_Shaft)
        GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shaft.name = "Lever_Shaft";
        shaft.transform.SetParent(movingLever.transform, false);
        shaft.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        shaft.transform.localScale = new Vector3(0.018f, 0.16f, 0.018f);
        shaft.GetComponent<Renderer>().sharedMaterial = matHandle;
        SafeDestroyCollider(shaft);

        // Montaje de la palanca en la ranura: base, buje, collar y pernos (piezas nuevas, sin tocar
        // el vástago ni el mango existentes).
        EnsureLeverMount(movingLever.transform);

        // Mango en T (Lever_Handle)
        GameObject handle = new GameObject("Lever_Handle");
        handle.transform.SetParent(movingLever.transform, false);
        handle.transform.localPosition = new Vector3(0f, 0.10f, 0f);

        // Barra cilíndrica de agarre
        GameObject grip = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        grip.name = "Grip_Main";
        grip.transform.SetParent(handle.transform, false);
        grip.transform.localPosition = Vector3.zero;
        grip.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        grip.transform.localScale = new Vector3(0.032f, 0.065f, 0.032f);
        grip.GetComponent<Renderer>().sharedMaterial = matHandle;
        SafeDestroyCollider(grip);

        // Bisel izquierdo
        GameObject capLeft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        capLeft.name = "Cap_Left";
        capLeft.transform.SetParent(handle.transform, false);
        capLeft.transform.localPosition = new Vector3(-0.065f, 0f, 0f);
        capLeft.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        capLeft.transform.localScale = new Vector3(0.033f, 0.006f, 0.033f);
        capLeft.GetComponent<Renderer>().sharedMaterial = matBezel;
        SafeDestroyCollider(capLeft);

        // Bisel derecho
        GameObject capRight = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        capRight.name = "Cap_Right";
        capRight.transform.SetParent(handle.transform, false);
        capRight.transform.localPosition = new Vector3(0.065f, 0f, 0f);
        capRight.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        capRight.transform.localScale = new Vector3(0.033f, 0.006f, 0.033f);
        capRight.GetComponent<Renderer>().sharedMaterial = matBezel;
        SafeDestroyCollider(capRight);

        // Puntero de posición de marcha (Position_Pointer)
        GameObject pointer = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pointer.name = "Position_Pointer";
        pointer.transform.SetParent(movingLever.transform, false);
        pointer.transform.localPosition = new Vector3(-0.025f, -0.022f, 0f);
        pointer.transform.localScale = new Vector3(0.020f, 0.004f, 0.006f);
        pointer.GetComponent<Renderer>().sharedMaterial = matLabels;
        SafeDestroyCollider(pointer);

        // Colisionador de interacción para raycast
        BoxCollider boxCol = movingLever.AddComponent<BoxCollider>();
        boxCol.center = new Vector3(0f, 0.07f, 0f);
        boxCol.size = new Vector3(0.16f, 0.16f, 0.08f);

        // Configuración de componentes interactuables
        CabinInteractable interactable = movingLever.AddComponent<CabinInteractable>();
        SerializedObject soInteractable = new SerializedObject(interactable);
        soInteractable.FindProperty("anchorLocalPosition").vector3Value = new Vector3(0f, 0.05f, 0f);
        soInteractable.FindProperty("dragAxis").vector3Value = Vector3.forward;
        soInteractable.FindProperty("minOffset").floatValue = -0.18f;
        soInteractable.FindProperty("maxOffset").floatValue = 0.18f;
        soInteractable.FindProperty("dragSensitivity").floatValue = 0.002f;
        soInteractable.FindProperty("highlightColor").colorValue = new Color(0.4f, 1.2f, 1.6f, 1f);
        soInteractable.FindProperty("initialOffset").floatValue = -0.08f;
        soInteractable.ApplyModifiedPropertiesWithoutUndo();
        interactable.AnchorLocalPosition = new Vector3(0f, 0.05f, 0f);
        interactable.SetWorksWithoutPower(true);   // con energía 0 la palanca se mueve, pero no propulsa

        LeverSnapper snapper = movingLever.AddComponent<LeverSnapper>();
        SerializedObject soSnapper = new SerializedObject(snapper);
        SerializedProperty notchesProp = soSnapper.FindProperty("notchOffsets");
        notchesProp.arraySize = NotchOffsets.Length;
        for (int i = 0; i < NotchOffsets.Length; i++)
        {
            notchesProp.GetArrayElementAtIndex(i).floatValue = NotchOffsets[i];
        }
        soSnapper.ApplyModifiedPropertiesWithoutUndo();

        GearLeverController controller = movingLever.AddComponent<GearLeverController>();
        SerializedObject soController = new SerializedObject(controller);
        soController.FindProperty("gearLever").objectReferenceValue = snapper;
        soController.ApplyModifiedPropertiesWithoutUndo();

        // 7. Componente raíz GearLeverConsole
        GearLeverConsole consoleComponent = consoleRoot.AddComponent<GearLeverConsole>();
        SerializedObject soConsole = new SerializedObject(consoleComponent);
        soConsole.FindProperty("movingLever").objectReferenceValue = interactable;
        SerializedProperty consoleNotchesProp = soConsole.FindProperty("notchOffsets");
        consoleNotchesProp.arraySize = NotchOffsets.Length;
        for (int i = 0; i < NotchOffsets.Length; i++)
        {
            consoleNotchesProp.GetArrayElementAtIndex(i).floatValue = NotchOffsets[i];
        }
        soConsole.ApplyModifiedPropertiesWithoutUndo();
        consoleComponent.MovingLever = interactable;
        consoleComponent.OnValidate();

        movingLever.transform.localPosition = new Vector3(0f, 0.05f, -0.08f);

        return consoleRoot;
    }

    private static void CreateSideBolt(Transform parent, Vector3 localPos, Material mat, string name)
    {
        GameObject bolt = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bolt.name = name;
        bolt.transform.SetParent(parent, false);
        bolt.transform.localPosition = localPos;
        bolt.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        bolt.transform.localScale = new Vector3(0.016f, 0.005f, 0.016f);
        bolt.GetComponent<Renderer>().sharedMaterial = mat;
        SafeDestroyCollider(bolt);
    }

    private static void CreateSubPlate(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plate.name = name;
        plate.transform.SetParent(parent, false);
        plate.transform.localPosition = localPos;
        plate.transform.localScale = scale;
        plate.GetComponent<Renderer>().sharedMaterial = mat;
        SafeDestroyCollider(plate);
    }

    /// <summary>
    /// Montaje de la palanca de marchas en su ranura: una base que se apoya en el bezel, un buje que
    /// rodea el vástago y un collar biselado con cuatro pernos. Cuelga de <paramref name="movingLever"/>,
    /// así que acompaña a la palanca en todo su recorrido. Idempotente: si ya existe, no hace nada.
    /// No mueve ni toca el vástago, el mango ni el puntero.
    /// </summary>
    public static void EnsureLeverMount(Transform movingLever)
    {
        if (movingLever == null || movingLever.Find("Lever_Mount") != null)
        {
            return;
        }

        Material housing = AssetDatabase.LoadAssetAtPath<Material>(MatHousingPath);
        Material bezel = AssetDatabase.LoadAssetAtPath<Material>(MatBezelPath);

        GameObject mount = new GameObject("Lever_Mount");
        mount.transform.SetParent(movingLever, false);
        mount.transform.localPosition = Vector3.zero;
        mount.transform.localRotation = Quaternion.identity;

        CreateSubPlate(mount.transform, "Mount_Base", new Vector3(0f, -0.030f, 0f), new Vector3(0.040f, 0.014f, 0.040f), housing);
        CreateMountCylinder(mount.transform, "Mount_Sleeve", new Vector3(0f, -0.008f, 0f), 0.034f, 0.026f, housing);
        CreateMountCylinder(mount.transform, "Mount_Collar", new Vector3(0f, 0.006f, 0f), 0.038f, 0.008f, bezel);
        CreateMountCylinder(mount.transform, "Mount_Bolt_FL", new Vector3(-0.015f, -0.026f, 0.015f), 0.010f, 0.004f, bezel);
        CreateMountCylinder(mount.transform, "Mount_Bolt_FR", new Vector3(0.015f, -0.026f, 0.015f), 0.010f, 0.004f, bezel);
        CreateMountCylinder(mount.transform, "Mount_Bolt_RL", new Vector3(-0.015f, -0.026f, -0.015f), 0.010f, 0.004f, bezel);
        CreateMountCylinder(mount.transform, "Mount_Bolt_RR", new Vector3(0.015f, -0.026f, -0.015f), 0.010f, 0.004f, bezel);
    }

    private static void CreateMountCylinder(Transform parent, string name, Vector3 localPos, float diameter, float height, Material mat)
    {
        GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cylinder.name = name;
        cylinder.transform.SetParent(parent, false);
        cylinder.transform.localPosition = localPos;
        cylinder.transform.localRotation = Quaternion.identity;
        cylinder.transform.localScale = new Vector3(diameter, height, diameter);
        if (mat != null) cylinder.GetComponent<Renderer>().sharedMaterial = mat;
        SafeDestroyCollider(cylinder);
    }

    private static void CreateBevelCap(Transform parent, string name, Vector3 localPos, Material mat)
    {
        GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cap.name = name;
        cap.transform.SetParent(parent, false);
        cap.transform.localPosition = localPos;
        cap.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        cap.transform.localScale = new Vector3(0.012f, 0.09f, 0.012f);
        cap.GetComponent<Renderer>().sharedMaterial = mat;
        SafeDestroyCollider(cap);
    }

    private static void SafeDestroyCollider(GameObject go)
    {
        Collider col = go.GetComponent<Collider>();
        if (col != null)
            Object.DestroyImmediate(col);
    }

    /// <summary>
    /// Verifica y asegura que los 5 materiales URP existan en Assets/Materials/Lever/.
    /// </summary>
    public static void EnsureMaterialsExist()
    {
        if (!Directory.Exists(MaterialsDirectory))
        {
            Directory.CreateDirectory(MaterialsDirectory);
            AssetDatabase.Refresh();
        }

        GetOrCreateMaterial(MatHousingPath, new Color(0.10f, 0.10f, 0.12f, 1f), 0.15f, 0.35f);
        GetOrCreateMaterial(MatBezelPath, new Color(0.82f, 0.82f, 0.84f, 1f), 0.85f, 0.70f);
        GetOrCreateMaterial(MatHandlePath, new Color(0.90f, 0.90f, 0.92f, 1f), 0.90f, 0.80f, emission: true);
        GetOrCreateMaterial(MatSlotPath, new Color(0.03f, 0.03f, 0.04f, 1f), 0.00f, 0.10f);
        Material matLabels = GetOrCreateMaterial(MatLabelsPath, Color.white, 0.00f, 0.50f);

        Texture2D texLabels = AssetDatabase.LoadAssetAtPath<Texture2D>(TexLabelsPath);
        if (texLabels != null && matLabels != null)
        {
            matLabels.SetTexture("_BaseMap", texLabels);
            matLabels.SetTexture("_MainTex", texLabels);
            matLabels.SetColor("_BaseColor", Color.white);
            matLabels.SetColor("_Color", Color.white);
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

            AssetDatabase.CreateAsset(mat, path);
        }
        return mat;
    }
}
