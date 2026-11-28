using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>
/// Ensamblador de la palanca de vaivén de la pared trasera (S4-03), la que reinicia el ritmo de bajada
/// del oxígeno. Representación <b>provisional</b>: el modelado definitivo de la palanca y de la pared es
/// de S4-04, así que aquí no se crea geometría nueva, solo se combinan mallas del set de tuberías y del
/// kit de interiores modulares con el mismo acabado retro del resto de la pared.
///
/// Legibilidad sin texto: una ranura vertical oscura marca el recorrido, dos marcas en los extremos
/// señalan los topes y un chevrón apunta hacia abajo (el final del movimiento, GDD 16.8.1).
///
/// Convención del prefab (igual que la manivela y los tanques): origen en el centro del recorrido,
/// +Z hacia el asiento, la pared en -Z.
/// </summary>
public static class SeesawLeverBuilder
{
    public const string PrefabPath = "Assets/Prefabs/SeesawLever.prefab";
    public const string LeverName = "SeesawLever";
    public const string HandleName = "Moving_Handle";

    private const string PipeSection = "Assets/Pipes/Prefabs/PipeShort.prefab";
    private const string KitDir = "Assets/Modular_SciFi_Pack (146 Objects, LowPoly)/Prefabs/Metal/Elements/";
    private const string KitDisc = KitDir + "Light.prefab";
    private const string KitBlock = KitDir + "Element2Corner.prefab";

    /// <summary>
    /// Distancia de la empuñadura a la pared (hacia -Z del prefab). La retícula solo alcanza 3 m desde
    /// el asiento y la pared trasera está a 3.475 m, así que la palanca sale de la pared sobre un
    /// soporte largo para quedar al alcance de la mira, igual que la manivela.
    /// </summary>
    public const float WallOffset = 1.0f;

    /// <summary>Medio recorrido de la empuñadura (metros): sube y baja ±Travel sobre el centro.</summary>
    public const float Travel = 0.13f;

    /// <summary>Plano en el que vive la ranura, medido desde el origen hacia la pared.</summary>
    private const float SlotPlateZ = 0.06f;

    public static Vector3 SeatOffset => Pared3Layout.SeesawSeatOffset;

    [MenuItem("Tools/Rover-Dive/Generate Seesaw Lever Prefab")]
    public static GameObject BuildSeesawLeverPrefab()
    {
        if (!Directory.Exists("Assets/Prefabs"))
        {
            Directory.CreateDirectory("Assets/Prefabs");
            AssetDatabase.Refresh();
        }

        GameObject lever = BuildLeverHierarchy();
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(lever, PrefabPath);
        Object.DestroyImmediate(lever);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[SeesawLeverBuilder] Prefab de la palanca de vaivén generado en '{PrefabPath}'.");
        return saved;
    }

    /// <summary>
    /// Regenera el prefab e instala (o reemplaza) únicamente la palanca en SampleScene, sin tocar el
    /// resto de la pared trasera.
    /// </summary>
    [MenuItem("Tools/Rover-Dive/Generate Seesaw Lever Prefab and Install in SampleScene")]
    public static void BuildAndInstallSeesawLever()
    {
        BuildSeesawLeverPrefab();
        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        Pared3Layout.SeesawInstall(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>Construye la jerarquía completa de la palanca sin guardarla como prefab.</summary>
    public static GameObject BuildLeverHierarchy()
    {
        Material steel = EnergyTankBuilder.FinishOf(PipeSection, 0);
        Material plateMat = EnergyTankBuilder.GetOrCreateFlatMaterial("M_Seesaw_Plate", new Color(0.13f, 0.14f, 0.15f), 0f, 0.1f, Color.black);
        Material slotMat = EnergyTankBuilder.GetOrCreateFlatMaterial("M_Seesaw_Slot", new Color(0.05f, 0.05f, 0.06f), 0f, 0.05f, Color.black);
        Material gripMat = EnergyTankBuilder.GetOrCreateFlatMaterial("M_Seesaw_Grip", new Color(0.85f, 0.62f, 0.08f), 0f, 0.25f, new Color(0.30f, 0.20f, 0.01f));
        Material arrowMat = EnergyTankBuilder.GetOrCreateFlatMaterial("M_Seesaw_Arrow", new Color(0.95f, 0.70f, 0.10f), 0f, 0.2f, new Color(0.55f, 0.36f, 0.02f));
        Material markMat = EnergyTankBuilder.GetOrCreateFlatMaterial("M_Seesaw_Mark", new Color(0.72f, 0.74f, 0.76f), 0f, 0.2f, Color.black);

        GameObject lever = new GameObject(LeverName);

        // Todo el frente se arma en un grupo girado 180° sobre Y (como la manivela y el dial del tanque):
        // ahí +X es la derecha del observador, +Y arriba, y la cara que ve el jugador queda hacia -Z local.
        Transform face = EnergyTankBuilder.Group(lever.transform, "Face", Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
        Quaternion discFacing = Quaternion.Euler(90f, 0f, 0f);

        float plateHalfHeight = Travel + 0.10f;

        // ── Fijo: brida en la pared, soporte hasta el plano de trabajo y placa con la ranura ──
        EnergyTankBuilder.Piece(face, "WallFlange", KitBlock, new Vector3(0f, 0f, WallOffset - 0.02f), Quaternion.identity,
            new Vector3(0.34f, 0.34f, 0.04f), plateMat);

        float stemStart = SlotPlateZ + 0.02f;
        float stemEnd = WallOffset - 0.03f;
        EnergyTankBuilder.Piece(face, "Stem", PipeSection, new Vector3(0f, 0f, (stemStart + stemEnd) * 0.5f), discFacing,
            new Vector3(0.10f, stemEnd - stemStart, 0.10f), steel);
        EnergyTankBuilder.Piece(face, "StemCollar", KitDisc, new Vector3(0f, 0f, (stemStart + stemEnd) * 0.5f), discFacing,
            new Vector3(0.16f, 0.05f, 0.16f), steel);

        EnergyTankBuilder.Piece(face, "SlotPlate", KitBlock, new Vector3(0f, 0f, SlotPlateZ), Quaternion.identity,
            new Vector3(0.28f, plateHalfHeight * 2f, 0.035f), plateMat);
        EnergyTankBuilder.Piece(face, "Slot_Recess", KitBlock, new Vector3(0f, 0f, SlotPlateZ - 0.022f), Quaternion.identity,
            new Vector3(0.075f, Travel * 2f + 0.07f, 0.02f), slotMat);

        // Topes del recorrido: una marca a cada extremo, sin números ni texto.
        for (int side = -1; side <= 1; side += 2)
        {
            EnergyTankBuilder.Piece(face, side < 0 ? "Mark_Bottom" : "Mark_Top", KitBlock,
                new Vector3(0f, side * (Travel + 0.055f), SlotPlateZ - 0.03f), Quaternion.identity,
                new Vector3(0.14f, 0.016f, 0.012f), markMat);
        }

        // Chevrón hacia abajo junto a la ranura: el movimiento concluye en la parte de abajo (GDD 16.8.1).
        BuildDownChevron(face, "Chevron_Down", new Vector3(0.115f, -Travel * 0.35f, SlotPlateZ - 0.03f), arrowMat);
        BuildDownChevron(face, "Chevron_Down_Low", new Vector3(0.115f, -Travel * 0.95f, SlotPlateZ - 0.03f), arrowMat);

        // ── Empuñadura móvil: es el objeto interactuable y se desliza sobre su eje Y local ──
        Transform handle = EnergyTankBuilder.Group(face, HandleName, new Vector3(0f, -Travel, 0f), Quaternion.identity);
        EnergyTankBuilder.Piece(handle, "Handle_Shoe", KitBlock, new Vector3(0f, 0f, SlotPlateZ - 0.045f), Quaternion.identity,
            new Vector3(0.11f, 0.09f, 0.05f), steel);
        EnergyTankBuilder.Piece(handle, "Handle_Stem", KitBlock, new Vector3(0f, 0f, -0.02f), Quaternion.identity,
            new Vector3(0.05f, 0.05f, 0.18f), steel);
        EnergyTankBuilder.Piece(handle, "Handle_Grip", PipeSection, new Vector3(0f, 0f, -0.13f), discFacing,
            new Vector3(0.095f, 0.17f, 0.095f), gripMat);
        EnergyTankBuilder.Piece(handle, "Handle_Knob", KitDisc, new Vector3(0f, 0f, -0.215f), discFacing,
            new Vector3(0.11f, 0.04f, 0.11f), gripMat);

        // Interacción: un collider ajustado a la empuñadura. Trigger por la misma razón que la manivela
        // (la mira acierta triggers y así no se aporta masa al Rigidbody del vehículo).
        BoxCollider box = handle.gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(0.20f, 0.17f, 0.34f);
        box.center = new Vector3(0f, 0f, -0.08f);

        // Chasquido del recorrido completado: fuente propia, sin espacializar, como el resto de la cabina.
        GameObject audioHost = new GameObject("SeesawSource");
        audioHost.transform.SetParent(handle, false);
        AudioSource clack = audioHost.AddComponent<AudioSource>();
        // Sin clip propio: el controlador usa su golpe sintetizado de respaldo. Se deja el AudioSource
        // porque la fuente tiene que existir para el one-shot y para que el volumen del mixer la alcance.
        clack.loop = false;
        clack.playOnAwake = false;
        clack.spatialBlend = 0f;
        clack.volume = 0.7f;
        // Al grupo de efectos de interfaz: así el fader del mixer manda también sobre este golpe.
        AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(
            "Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer");
        AudioMixerGroup[] sfxGroups = mixer != null ? mixer.FindMatchingGroups("SFX") : null;
        clack.outputAudioMixerGroup = sfxGroups != null && sfxGroups.Length > 0 ? sfxGroups[0] : null;

        CabinInteractable interactable = handle.gameObject.AddComponent<CabinInteractable>();
        // Riel vertical: el recorrido empieza ABAJO, de modo que el primer reinicio también exija subir
        // y después bajar, igual que todos los siguientes.
        interactable.ConfigureDrag(Vector3.up, -Travel, Travel, -Travel);
        // Acción manual de la pared trasera: sigue viva con el vehículo apagado por energía 0
        // (S4-02 dejó este filtro preparado precisamente para esta palanca).
        interactable.SetWorksWithoutPower(true);

        SeesawLeverController controller = handle.gameObject.AddComponent<SeesawLeverController>();
        controller.ConfigureLever(interactable, clack);

        return lever;
    }

    /// <summary>Chevrón «v» de dos brazos apuntando hacia abajo, con la punta en <paramref name="tip"/>.</summary>
    private static void BuildDownChevron(Transform parent, string name, Vector3 tip, Material mat)
    {
        Transform chevron = EnergyTankBuilder.Group(parent, name, tip, Quaternion.identity);

        const float armLength = 0.055f;
        const float armThickness = 0.018f;

        for (int side = -1; side <= 1; side += 2)
        {
            // Cada brazo sube desde la punta, abierto 38° a cada lado de la vertical.
            Vector3 back = Quaternion.Euler(0f, 0f, side * 38f) * Vector3.up;
            Vector3 center = back * (armLength * 0.5f);
            float zAngle = Mathf.Atan2(back.y, back.x) * Mathf.Rad2Deg - 90f;
            EnergyTankBuilder.Piece(chevron, side < 0 ? "Arm_A" : "Arm_B", KitBlock, center, Quaternion.Euler(0f, 0f, zAngle),
                new Vector3(armThickness, armLength, 0.012f), mat);
        }
    }
}
