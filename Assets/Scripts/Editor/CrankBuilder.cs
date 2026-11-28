using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>
/// Ensamblador de la manivela de recarga de la pared trasera (S4-04).
/// No crea geometría nueva: combina mallas del set de tuberías (eje) y del kit de interiores modulares
/// (placa, cubo, aro poligonal, rayos, empuñadura y flechas), con el mismo acabado retro del tanque.
///
/// Legibilidad: la empuñadura amarilla sobresale del aro (se ve dónde agarrar) y tres chevrones sobre la
/// placa, alrededor de la rueda, apuntan en sentido ANTIHORARIO (la dirección de uso) sin texto alguno.
/// Giro y restauración de energía (S4-01): el pivote "Wheel" rota sobre su eje Z y
/// <see cref="HandCrankController"/> acredita la energía de cada vuelta completa.
///
/// Convención del prefab (igual que el tanque): origen en el eje de la rueda, +Z hacia el asiento, la pared en -Z.
/// </summary>
public static class CrankBuilder
{
    public const string PrefabPath = "Assets/Prefabs/Crank.prefab";
    public const string CrankName = "Crank";
    public const string WheelName = "Wheel";

    private const string PipeSection = "Assets/Pipes/Prefabs/PipeShort.prefab";
    private const string KitDir = "Assets/Modular_SciFi_Pack (146 Objects, LowPoly)/Prefabs/Metal/Elements/";
    private const string KitDisc = KitDir + "Light.prefab";
    private const string KitBlock = KitDir + "Element2Corner.prefab";

    /// <summary>Zumbido eléctrico provisional de la restauración; la mezcla definitiva es de audio.</summary>
    private const string ElectricLoopClip = "Assets/Audio/SFX/crank_electric_loop.wav";

    /// <summary>
    /// Distancia de la rueda a la pared (hacia -Z del prefab). La retícula solo alcanza 3 m desde el asiento
    /// y la pared trasera está a 3.475 m, así que la rueda sale de la pared sobre un vástago largo (husillo
    /// prolongado, como en las válvulas industriales) para quedar al alcance de la mira.
    /// </summary>
    public const float WallOffset = 0.95f;

    /// <summary>Profundidad de la placa de flechas detrás de la rueda (Face, hacia la pared).</summary>
    private const float BackPlateZ = 0.28f;

    /// <summary>Radio del aro de la rueda (m).</summary>
    public const float RimRadius = 0.26f;

    private const int RimSegments = 12;
    private const float HandleAngle = 45f; // grados horarios desde la vertical, vista de frente

    // Posición provisional respecto a PlayerSeat (se ajusta en <see cref="Pared3Layout"/>).
    public static Vector3 SeatOffset => Pared3Layout.CrankSeatOffset;

    [MenuItem("Tools/Rover-Dive/Generate Crank Prefab")]
    public static GameObject BuildCrankPrefab()
    {
        if (!Directory.Exists("Assets/Prefabs"))
        {
            Directory.CreateDirectory("Assets/Prefabs");
            AssetDatabase.Refresh();
        }

        GameObject crank = BuildCrankHierarchy();
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(crank, PrefabPath);
        Object.DestroyImmediate(crank);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[CrankBuilder] Prefab de la manivela generado en '{PrefabPath}'.");
        return saved;
    }

    /// <summary>
    /// Regenera el prefab e instala (o reemplaza) únicamente la manivela en SampleScene, sin tocar el
    /// resto de la pared trasera. Equivalente de un solo elemento al menú completo de <see cref="Pared3Layout"/>.
    /// </summary>
    [MenuItem("Tools/Rover-Dive/Generate Crank Prefab and Install in SampleScene")]
    public static void BuildAndInstallCrank()
    {
        BuildCrankPrefab();
        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        Pared3Layout.CrankInstall(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>Construye la jerarquía completa de la manivela sin guardarla como prefab.</summary>
    public static GameObject BuildCrankHierarchy()
    {
        Material steel = EnergyTankBuilder.FinishOf("Assets/Pipes/Prefabs/PipeShort.prefab", 0);
        Material plateMat = EnergyTankBuilder.GetOrCreateFlatMaterial("M_Crank_Plate", new Color(0.13f, 0.14f, 0.15f), 0f, 0.1f, Color.black);
        Material gripMat = EnergyTankBuilder.GetOrCreateFlatMaterial("M_Crank_Grip", new Color(0.85f, 0.62f, 0.08f), 0f, 0.25f, new Color(0.30f, 0.20f, 0.01f));
        Material arrowMat = EnergyTankBuilder.GetOrCreateFlatMaterial("M_Crank_Arrow", new Color(0.95f, 0.70f, 0.10f), 0f, 0.2f, new Color(0.55f, 0.36f, 0.02f));

        GameObject crank = new GameObject(CrankName);

        // Todo el frente se arma en un grupo girado 180° sobre Y (como el dial del tanque): ahí +X es la
        // derecha del observador, +Y arriba y la cara que ve el jugador queda hacia -Z local.
        Transform face = EnergyTankBuilder.Group(crank.transform, "Face", Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
        Quaternion discFacing = Quaternion.Euler(90f, 0f, 0f);

        // ── Fijo: placa de flechas tras la rueda, husillo hasta la pared y brida atornillada a ella ──
        float plateRadius = RimRadius + 0.17f;
        EnergyTankBuilder.Piece(face, "BackPlate", KitDisc, new Vector3(0f, 0f, BackPlateZ), discFacing,
            new Vector3(plateRadius * 2f, 0.04f, plateRadius * 2f), plateMat);
        float stemStart = BackPlateZ + 0.02f;
        float stemEnd = WallOffset - 0.03f;
        EnergyTankBuilder.Piece(face, "Stem", PipeSection, new Vector3(0f, 0f, (stemStart + stemEnd) * 0.5f), discFacing,
            new Vector3(0.10f, stemEnd - stemStart, 0.10f), steel);
        EnergyTankBuilder.Piece(face, "StemCollar", KitDisc, new Vector3(0f, 0f, (stemStart + stemEnd) * 0.5f), discFacing,
            new Vector3(0.15f, 0.05f, 0.15f), steel);
        EnergyTankBuilder.Piece(face, "WallFlange", KitDisc, new Vector3(0f, 0f, WallOffset - 0.02f), discFacing,
            new Vector3(0.30f, 0.04f, 0.30f), plateMat);
        EnergyTankBuilder.Piece(face, "Axle", PipeSection, new Vector3(0f, 0f, 0.19f), discFacing,
            new Vector3(0.07f, 0.15f, 0.07f), steel);
        EnergyTankBuilder.Piece(face, "Bushing", KitDisc, new Vector3(0f, 0f, 0.225f), discFacing,
            new Vector3(0.12f, 0.05f, 0.12f), steel);

        // ── Chevrones antihorarios sobre la placa, fuera del aro ──
        Transform arrows = EnergyTankBuilder.Group(face, "CounterClockwiseArrows", new Vector3(0f, 0f, 0.25f), Quaternion.identity);
        float arrowRadius = RimRadius + 0.095f;
        float[] arrowAngles = { 70f, 0f, -70f };
        for (int i = 0; i < arrowAngles.Length; i++)
            BuildChevron(arrows, "Chevron_" + i, arrowAngles[i], arrowRadius, arrowMat);

        // ── Rueda (pivote Wheel, gira sobre Z): aro poligonal, rayos, cubo y empuñadura ──
        Transform wheel = EnergyTankBuilder.Group(face, WheelName, new Vector3(0f, 0f, 0.15f), Quaternion.identity);

        float chord = 2f * RimRadius * Mathf.Sin(Mathf.PI / RimSegments) * 1.04f;
        for (int i = 0; i < RimSegments; i++)
        {
            float angle = i * 360f / RimSegments;
            float rad = angle * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(Mathf.Sin(rad) * RimRadius, Mathf.Cos(rad) * RimRadius, 0f);
            EnergyTankBuilder.Piece(wheel, "Rim_" + i, KitBlock, pos, Quaternion.Euler(0f, 0f, -angle),
                new Vector3(chord, 0.05f, 0.045f), steel);
        }

        for (int i = 0; i < 4; i++)
        {
            float angle = i * 90f + 45f;
            float rad = angle * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(Mathf.Sin(rad), Mathf.Cos(rad), 0f) * (RimRadius * 0.5f);
            EnergyTankBuilder.Piece(wheel, "Spoke_" + i, KitBlock, pos, Quaternion.Euler(0f, 0f, -angle),
                new Vector3(0.05f, RimRadius, 0.04f), steel);
        }

        EnergyTankBuilder.Piece(wheel, "Hub", KitDisc, new Vector3(0f, 0f, -0.03f), discFacing,
            new Vector3(0.17f, 0.07f, 0.17f), steel);

        // Empuñadura: vástago hacia el jugador y mango amarillo; es lo que se "agarra" y marca el giro.
        float handleRad = HandleAngle * Mathf.Deg2Rad;
        Vector3 handleBase = new Vector3(Mathf.Sin(handleRad), Mathf.Cos(handleRad), 0f) * RimRadius;
        EnergyTankBuilder.Piece(wheel, "Handle_Stem", KitBlock, handleBase + new Vector3(0f, 0f, -0.07f), Quaternion.identity,
            new Vector3(0.05f, 0.05f, 0.14f), steel);
        EnergyTankBuilder.Piece(wheel, "Handle_Grip", PipeSection, handleBase + new Vector3(0f, 0f, -0.17f), discFacing,
            new Vector3(0.085f, 0.20f, 0.085f), gripMat);

        // ── Interacción: un collider ajustado a la rueda (la mira lo resalta y permite sujetarla) ──
        BoxCollider box = crank.AddComponent<BoxCollider>();
        float side = (RimRadius + 0.07f) * 2f;
        // Trigger: la mira lo apunta igual (Physics.Raycast acierta triggers) pero no aporta masa ni empuja el
        // centro de masa del Rigidbody del vehículo, así que el movimiento queda idéntico.
        box.isTrigger = true;
        box.size = new Vector3(side, side, 0.42f);
        box.center = new Vector3(0f, 0f, -0.08f);

        // Sonido eléctrico de la restauración: fuente propia del dispositivo, en loop y sin espacializar,
        // como el resto del audio de la cabina. Arranca y para desde HandCrankController.
        GameObject audioHost = new GameObject("CrankSource");
        audioHost.transform.SetParent(crank.transform, false);
        AudioSource loopSource = audioHost.AddComponent<AudioSource>();
        loopSource.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ElectricLoopClip);
        loopSource.loop = true;
        loopSource.playOnAwake = false;
        loopSource.spatialBlend = 0f;
        loopSource.volume = 0.5f;
        // Al grupo de efectos de interfaz, no al AudioListener: así el control de volumen del mixer
        // (y su fader) también manda sobre este sonido, igual que sobre el resto de la cabina.
        AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(
            "Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer");
        AudioMixerGroup[] sfxGroups = mixer != null ? mixer.FindMatchingGroups("SFX") : null;
        loopSource.outputAudioMixerGroup = sfxGroups != null && sfxGroups.Length > 0 ? sfxGroups[0] : null;
        if (loopSource.clip == null)
            Debug.LogWarning($"[CrankBuilder] No se encontró el sonido provisional en '{ElectricLoopClip}'.");

        // La manivela no se desplaza: el arrastre hace girar el pivote "Wheel" sobre su eje Z (S4-01).
        CabinInteractable interactable = crank.AddComponent<CabinInteractable>();
        interactable.ConfigureCrankDrag(wheel, RimRadius);

        HandCrankController controller = crank.AddComponent<HandCrankController>();
        controller.ConfigureCrank(interactable, loopSource);

        return crank;
    }

    /// <summary>
    /// Chevrón "›" (dos brazos) con la punta en el aro de radio <paramref name="radius"/>, apuntando en sentido
    /// antihorario visto de frente: la tangente hacia ángulos decrecientes es (-cos θ, sen θ).
    /// </summary>
    private static void BuildChevron(Transform parent, string name, float angle, float radius, Material mat)
    {
        float rad = angle * Mathf.Deg2Rad;
        Vector3 tip = new Vector3(Mathf.Sin(rad), Mathf.Cos(rad), 0f) * radius;
        Vector3 forward = new Vector3(-Mathf.Cos(rad), Mathf.Sin(rad), 0f); // dirección antihoraria
        Transform chevron = EnergyTankBuilder.Group(parent, name, tip, Quaternion.identity);

        // Cola de la flecha: un trazo hacia atrás que la distingue de una simple escuadra.
        Vector3 tail = -forward;
        float tailAngle = Mathf.Atan2(tail.y, tail.x) * Mathf.Rad2Deg - 90f;
        EnergyTankBuilder.Piece(chevron, "Shaft", KitBlock, tail * 0.06f, Quaternion.Euler(0f, 0f, tailAngle),
            new Vector3(0.022f, 0.12f, 0.012f), mat);

        const float armLength = 0.095f;
        const float armThickness = 0.032f;
        for (int side = -1; side <= 1; side += 2)
        {
            // Cada brazo sale hacia atrás desde la punta, abierto 40° a cada lado de la dirección de marcha.
            Vector3 back = Quaternion.Euler(0f, 0f, side * 38f) * -forward;
            Vector3 center = back * (armLength * 0.5f);
            float zAngle = Mathf.Atan2(back.y, back.x) * Mathf.Rad2Deg - 90f;
            EnergyTankBuilder.Piece(chevron, side < 0 ? "Arm_A" : "Arm_B", KitBlock, center, Quaternion.Euler(0f, 0f, zAngle),
                new Vector3(armThickness, armLength, 0.012f), mat);
        }
    }
}
