using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ensamblador del tanque de energía de la pared trasera (S3-11).
/// No crea geometría nueva: combina mallas del set de tuberías industriales (cuerpo cilíndrico con
/// bridas atornilladas, sección con instrumento, abrazaderas, válvulas y codos) y del kit de interiores
/// modulares (tapas, soportes de pared, carátula, aguja y marcas), ajustando solo composición, tamaño y acabado.
/// El tanque no lleva colliders ni componentes interactuables: es puramente informativo.
///
/// Convención del prefab: origen en el eje del cilindro, +X a lo largo de la pared,
/// +Z hacia el asiento (el dial mira hacia +Z) y la pared queda en -Z.
/// </summary>
public static class EnergyTankBuilder
{
    public const string PrefabPath = "Assets/Prefabs/EnergyTank.prefab";
    public const string TankName = "EnergyTank";

    private const string PrefabsDirectory = "Assets/Prefabs";
    private const string MaterialsDirectory = "Assets/Materials/EnergyTank";

    // Estilo de la referencia (pocas caras, sombreado suave, acabados sucios y mate): de cada pieza de
    // tubería se usa su nivel de detalle más bajo disponible, que ya viene en el set, y sus texturas se
    // reducen a baja resolución sin filtrado para que no se vea "HD".
    public const int RetroTextureSize = 128;

    // LOD más bajo que se acepta: el LOD3 del set deforma las bridas y la carcasa del dial.
    private const string LowestPipeLod = "_LOD2";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    internal const string PipesDir = "Assets/Pipes/Prefabs/";
    private const string KitDir = "Assets/Modular_SciFi_Pack (146 Objects, LowPoly)/Prefabs/Metal/Elements/";

    internal const string PipeSection = PipesDir + "PipeShort.prefab";
    internal const string PipeInstrument = PipesDir + "PipeShort1Instrument.prefab";
    internal const string PipeElbow = PipesDir + "PipeMiddleShortAngled.prefab";
    private const string PipeValve = PipesDir + "PipeMiddleShort2Valve.prefab";
    internal const string KitDisc = KitDir + "Light.prefab";
    internal const string KitBlock = KitDir + "Element2Corner.prefab";

    // Escala uniforme de la sección con instrumento: define el diámetro del tanque y del dial.
    internal const float BodyScale = 1.85f;
    private const float SideSectionLength = 0.30f;

    // Posición provisional respecto a PlayerSeat. La cara interior de la pared trasera de la cabina
    // estrecha (S6-07) está a 2.1 m del asiento (CabinInteriorInfo.RearZ); el tanque cuelga de ella por
    // debajo de la línea de visión, sin tocar el piso. S4-04: se acorta (tramos laterales de 0.30 m) y se
    // corre hacia el lado derecho del observador (-X) para que la pared completa quede dentro del campo de
    // visión sin deformación de borde; ver Pared3Layout.
    // S6-07: el ancho real del tanque (3.27 m) no cabe centrado en el habitáculo de 3.6 m con el reparto
    // pedido (-1.15); se ajusta X al mínimo para que su envolvente quede dentro de ±1.8 m (límite de la
    // pared). El modelo se adapta a los instrumentos, no al revés.
    public static readonly Vector3 SeatOffset = new Vector3(-0.45f, -0.62f, -1.735f);

    /// <summary>Distancia del eje del tanque a la pared (hacia -Z del prefab).</summary>
    public const float WallOffset = 0.365f;

    internal static readonly float[] MarkAngles = { -110f, -55f, 0f, 55f, 110f };

    [MenuItem("Tools/Rover-Dive/Generate Energy Tank Prefab")]
    public static GameObject BuildEnergyTankPrefab()
    {
        if (!Directory.Exists(PrefabsDirectory))
        {
            Directory.CreateDirectory(PrefabsDirectory);
            AssetDatabase.Refresh();
        }

        GameObject tank = BuildTankHierarchy();
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tank, PrefabPath);
        Object.DestroyImmediate(tank);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[EnergyTankBuilder] Prefab del tanque de energía generado en '{PrefabPath}'.");
        return savedPrefab;
    }

    [MenuItem("Tools/Rover-Dive/Generate Energy Tank Prefab and Install in SampleScene")]
    public static void BuildAndInstallInSampleScene()
    {
        BuildEnergyTankPrefab();
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        InstallInScene(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>
    /// Instala (o reinstala) el tanque como hijo de Rover_Vehicle, en la pared trasera,
    /// y enlaza su dial con el <see cref="VehicleEnergyController"/> de la escena.
    /// </summary>
    public static GameObject InstallInScene(Scene scene)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
            prefab = BuildEnergyTankPrefab();

        GameObject vehicle = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "Rover_Vehicle")
                vehicle = root;
        }
        if (vehicle == null)
        {
            Debug.LogError("[EnergyTankBuilder] No se encontró Rover_Vehicle en la escena.");
            return null;
        }

        Transform existing = vehicle.transform.Find(TankName);
        if (existing != null)
            Object.DestroyImmediate(existing.gameObject);

        Transform seat = vehicle.transform.Find("PlayerSeat");
        Vector3 seatLocal = seat != null ? seat.localPosition : new Vector3(0f, 1f, 0f);

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        instance.name = TankName;
        instance.transform.SetParent(vehicle.transform, false);
        instance.transform.localPosition = seatLocal + SeatOffset;
        instance.transform.localRotation = Quaternion.identity;

        EnergyGaugeDial dial = instance.GetComponentInChildren<EnergyGaugeDial>(true);
        VehicleEnergyController controller = vehicle.GetComponentInChildren<VehicleEnergyController>(true);
        if (controller == null)
            controller = Object.FindFirstObjectByType<VehicleEnergyController>();
        if (dial != null)
        {
            dial.Configure(controller, dial.Needle);
            PrefabUtility.RecordPrefabInstancePropertyModifications(dial);
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);

        EditorSceneManager.MarkSceneDirty(scene);
        return instance;
    }

    /// <summary>Construye la jerarquía completa del tanque sin guardarla como prefab.</summary>
    public static GameObject BuildTankHierarchy()
    {
        GameObject tank = BuildTankBody(TankName, SideSectionLength, out Transform dial, out Transform needle);

        EnergyGaugeDial gauge = dial.gameObject.AddComponent<EnergyGaugeDial>();
        gauge.Configure(null, needle);
        gauge.SnapToCurrentEnergy();
        return tank;
    }

    /// <summary>
    /// Ensambla el tanque (cuerpo, sujeciones, conexiones y dial sin lógica). Lo comparten el tanque de
    /// energía (S4-04 reutiliza <see cref="BuildDial"/> y las piezas para el de oxígeno).
    /// </summary>
    internal static GameObject BuildTankBody(string tankName, float sideSectionLength,
        out Transform dialRoot, out Transform needleRoot)
    {
        EnsureMaterialsDirectory();

        GameObject tank = new GameObject(tankName);

        // ── Cuerpo: tres tramos de tubería embridados, acostados a lo largo de la pared ──
        Transform body = Group(tank.transform, "Body", Vector3.zero, Quaternion.identity);
        Quaternion alongWall = Quaternion.Euler(0f, 0f, 90f); // eje Y de la tubería -> eje X del tanque

        Vector3 instrumentSize = SourceSize(PipeInstrument) * BodyScale;
        Vector3 sectionSize = SourceSize(PipeSection);
        Vector3 sideSize = new Vector3(sectionSize.x * BodyScale, sideSectionLength, sectionSize.z * BodyScale);

        float centerHalf = instrumentSize.y * 0.5f;
        float sideX = centerHalf + sideSectionLength * 0.5f;
        float endX = centerHalf + sideSectionLength;
        float radius = sideSize.x * 0.5f;

        Piece(body, "Section_Center_Instrument", PipeInstrument, Vector3.zero, alongWall, instrumentSize, null);
        Piece(body, "Section_Left", PipeSection, new Vector3(-sideX, 0f, 0f), alongWall, sideSize, null);
        Piece(body, "Section_Right", PipeSection, new Vector3(sideX, 0f, 0f), alongWall, sideSize, null);

        // Las tapas usan el acero de la tubería: el acabado propio del disco del kit tiene zonas luminosas.
        Material steel = FinishOf(PipeSection, 0);
        const float capThickness = 0.06f;
        Vector3 capSize = new Vector3(radius * 1.72f, capThickness, radius * 1.72f);
        Piece(body, "Cap_Left", KitDisc, new Vector3(-endX - capThickness * 0.4f, 0f, 0f), alongWall, capSize, steel);
        Piece(body, "Cap_Right", KitDisc, new Vector3(endX + capThickness * 0.4f, 0f, 0f), alongWall, capSize, steel);

        // Tapas escalonadas: un cubo central más pequeño da volumen al extremo del tanque.
        Vector3 hubSize = new Vector3(radius * 0.95f, capThickness, radius * 0.95f);
        Piece(body, "CapHub_Left", KitDisc, new Vector3(-endX - capThickness * 1.2f, 0f, 0f), alongWall, hubSize, steel);
        Piece(body, "CapHub_Right", KitDisc, new Vector3(endX + capThickness * 1.2f, 0f, 0f), alongWall, hubSize, steel);

        // ── Sujeción a la pared: por cada lado, placa atornillada a la pared, ménsula inferior con
        //    tornapunta, brazo superior y abrazadera (zuncho) que rodea el cilindro ──
        Transform mounts = Group(tank.transform, "Mounts", Vector3.zero, Quaternion.identity);
        float cradleY = -radius - 0.035f;
        float cradleFront = radius * 0.80f;
        float plateBottom = cradleY - 0.42f;
        float plateTop = radius + 0.10f;
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * sideX;
            string suffix = side < 0 ? "_Left" : "_Right";

            Piece(mounts, "WallPlate" + suffix, KitBlock,
                new Vector3(x, (plateTop + plateBottom) * 0.5f, -WallOffset + 0.02f), Quaternion.identity,
                new Vector3(0.24f, plateTop - plateBottom, 0.04f), steel);

            Piece(mounts, "Cradle" + suffix, KitBlock,
                new Vector3(x, cradleY, (cradleFront - WallOffset) * 0.5f), Quaternion.identity,
                new Vector3(0.14f, 0.07f, cradleFront + WallOffset), steel);

            Vector3 braceLow = new Vector3(x, plateBottom + 0.05f, -WallOffset + 0.04f);
            Vector3 braceHigh = new Vector3(x, cradleY - 0.03f, cradleFront - 0.06f);
            Vector3 braceDir = braceHigh - braceLow;
            Piece(mounts, "Brace" + suffix, KitBlock,
                (braceLow + braceHigh) * 0.5f, Quaternion.LookRotation(braceDir.normalized, Vector3.up),
                new Vector3(0.07f, 0.05f, braceDir.magnitude), steel);

            Piece(mounts, "TopArm" + suffix, KitBlock,
                new Vector3(x, radius + 0.02f, -WallOffset * 0.5f), Quaternion.identity,
                new Vector3(0.10f, 0.05f, WallOffset), steel);

            Piece(mounts, "Strap" + suffix, PipeSection,
                new Vector3(x, 0f, 0f), alongWall,
                new Vector3(sideSize.x * 1.06f, 0.09f, sideSize.z * 1.06f), steel);
        }

        // ── Conexiones: tubería de la misma sección en ambos extremos, entrando a la pared.
        //    Izquierda: codo directo. Derecha: tramo con válvulas de corte y codo ──
        Transform connections = Group(tank.transform, "Connections", Vector3.zero, Quaternion.identity);
        Vector3 elbowSize = SourceSize(PipeElbow);
        Vector3 valveSize = SourceSize(PipeValve);
        // Malla del codo: boca de entrada mirando a -Z (a 0.195 m del centro) y boca de salida mirando a +Y
        // (a 0.199 m del centro). La salida se apoya en la pared y la entrada mira al tanque.
        float pipeZ = -WallOffset + 0.199f + 0.079f;
        float capOuter = endX + capThickness * 1.7f;

        Piece(connections, "Elbow_Left", PipeElbow,
            new Vector3(-capOuter - 0.195f, 0f, pipeZ - 0.079f), Quaternion.LookRotation(Vector3.left, Vector3.back), elbowSize, null);

        Piece(connections, "Valve_Right", PipeValve,
            new Vector3(capOuter + valveSize.y * 0.5f, 0f, pipeZ + 0.04f), alongWall, valveSize, null);
        Piece(connections, "Elbow_Right", PipeElbow,
            new Vector3(capOuter + valveSize.y + 0.195f, 0f, pipeZ - 0.079f), Quaternion.LookRotation(Vector3.right, Vector3.back), elbowSize, null);

        Transform dial = BuildDial(tank.transform, instrumentSize.z, out Transform needle);
        dialRoot = dial;
        needleRoot = needle;
        return tank;
    }

    /// <summary>
    /// Dial redondo (carátula, marcas de vacío/lleno y aguja) sobre el instrumento de una sección.
    /// Lo comparten el tanque de energía y el de oxígeno. Se observa desde +Z del tanque.
    /// </summary>
    internal static Transform BuildDial(Transform tankRoot, float instrumentDepth, out Transform needle)
    {
        Material face = GetOrCreateFlatMaterial("M_Tank_DialFace", new Color(0.90f, 0.87f, 0.76f), 0f, 0.2f, new Color(0.22f, 0.21f, 0.17f));
        Material needleMat = GetOrCreateFlatMaterial("M_Tank_Needle", new Color(0.05f, 0.05f, 0.06f), 0.1f, 0.3f, Color.black);
        Material emptyMat = GetOrCreateFlatMaterial("M_Tank_MarkEmpty", new Color(0.80f, 0.10f, 0.08f), 0f, 0.3f, new Color(0.35f, 0.03f, 0.02f));
        Material fullMat = GetOrCreateFlatMaterial("M_Tank_MarkFull", new Color(0.12f, 0.62f, 0.20f), 0f, 0.3f, new Color(0.03f, 0.25f, 0.06f));

        // ── Dial: carátula, marcas y aguja sobre el instrumento de la sección central ──
        // El dial se observa desde +Z del tanque; su eje X local es la derecha del observador.
        float faceRadius = 0.078f * BodyScale;
        float dialZ = instrumentDepth * 0.5f + 0.012f;
        Transform dial = Group(tankRoot, "Dial", new Vector3(0f, 0f, dialZ), Quaternion.Euler(0f, 180f, 0f));

        Quaternion discFacing = Quaternion.Euler(90f, 0f, 0f);
        Piece(dial, "Face", KitDisc, Vector3.zero, discFacing, new Vector3(faceRadius * 2f, 0.012f, faceRadius * 2f), face);

        float markRadius = faceRadius * 0.80f;
        for (int i = 0; i < MarkAngles.Length; i++)
        {
            float angle = MarkAngles[i];
            bool isEmpty = i == 0;
            bool isFull = i == MarkAngles.Length - 1;
            string name = isEmpty ? "Mark_Empty" : isFull ? "Mark_Full" : "Tick_" + i;
            Material mat = isEmpty ? emptyMat : isFull ? fullMat : needleMat;
            Vector3 size = isEmpty || isFull
                ? new Vector3(faceRadius * 0.40f, faceRadius * 0.32f, 0.006f)
                : new Vector3(faceRadius * 0.11f, faceRadius * 0.24f, 0.006f);

            float rad = angle * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(Mathf.Sin(rad) * markRadius, Mathf.Cos(rad) * markRadius, -0.010f);
            Piece(dial, name, KitBlock, pos, Quaternion.Euler(0f, 0f, -angle), size, mat);
        }

        needle = Group(dial, "Needle", new Vector3(0f, 0f, -0.020f), Quaternion.identity);
        float needleLength = faceRadius * 0.92f;
        float needleTail = faceRadius * 0.18f;
        Piece(needle, "Needle_Arm", KitBlock, new Vector3(0f, (needleLength - needleTail) * 0.5f, 0f), Quaternion.identity,
            new Vector3(faceRadius * 0.12f, needleLength + needleTail, 0.008f), needleMat);
        Piece(needle, "Needle_Hub", KitDisc, new Vector3(0f, 0f, -0.004f), discFacing,
            new Vector3(faceRadius * 0.30f, 0.010f, faceRadius * 0.30f), needleMat);


        return dial;
    }

    internal static Transform Group(Transform parent, string name, Vector3 localPos, Quaternion localRot)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        return go.transform;
    }

    private static MeshFilter SourceMesh(string prefabPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
            throw new FileNotFoundException("No se encontró la pieza del kit: " + prefabPath);

        MeshFilter[] filters = prefab.GetComponentsInChildren<MeshFilter>(true);
        // Tuberías: el LOD con menos caras hasta LowestPipeLod. Kit de interiores: su única malla.
        bool lowest = IsPipePiece(prefabPath);
        MeshFilter best = filters[0];
        foreach (MeshFilter mf in filters)
        {
            string tag = LodTag(mf.name);
            bool better = lowest
                ? string.CompareOrdinal(tag, LodTag(best.name)) > 0 && string.CompareOrdinal(tag, LowestPipeLod) <= 0
                : tag == "_LOD0";
            if (better)
                best = mf;
        }
        return best;
    }

    private static bool IsPipePiece(string prefabPath) => prefabPath.StartsWith(PipesDir);

    private static string LodTag(string name)
    {
        int i = name.LastIndexOf("_LOD", System.StringComparison.Ordinal);
        return i < 0 ? "" : name.Substring(i);
    }

    /// <summary>
    /// Copia reducida (128 px, sin filtrado) de una textura del set, guardada junto a los acabados del tanque.
    /// </summary>
    private static Texture LowRes(Texture source)
    {
        if (source == null)
            return null;

        string path = MaterialsDirectory + "/T_Tank_" + source.name + "_LowRes.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null)
            return existing;

        RenderTexture rt = RenderTexture.GetTemporary(RetroTextureSize, RetroTextureSize, 0,
            RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, rt);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        var copy = new Texture2D(RetroTextureSize, RetroTextureSize, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, RetroTextureSize, RetroTextureSize), 0, 0);
        copy.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        File.WriteAllBytes(path, copy.EncodeToPNG());
        Object.DestroyImmediate(copy);
        AssetDatabase.ImportAsset(path);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.filterMode = FilterMode.Point;
        importer.maxTextureSize = RetroTextureSize;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    internal static Vector3 SourceSize(string prefabPath) => SourceMesh(prefabPath).sharedMesh.bounds.size;

    /// <summary>Acabado (ya en URP) que usa una pieza existente en uno de sus submateriales.</summary>
    internal static Material FinishOf(string prefabPath, int index) =>
        UrpFinish(SourceMesh(prefabPath).GetComponent<Renderer>().sharedMaterials[index]);

    /// <summary>
    /// Coloca la malla de una pieza existente centrada en un contenedor, escalada para ocupar
    /// <paramref name="size"/> (en los ejes propios de la pieza), sin collider ni LODGroup.
    /// </summary>
    internal static Transform Piece(Transform parent, string name, string prefabPath, Vector3 localPos, Quaternion localRot,
        Vector3 size, Material overrideMaterial)
    {
        MeshFilter source = SourceMesh(prefabPath);
        Mesh mesh = source.sharedMesh;
        Bounds bounds = mesh.bounds;

        Transform holder = Group(parent, name, localPos, localRot);

        GameObject meshGo = new GameObject("Mesh");
        meshGo.transform.SetParent(holder, false);
        Vector3 scale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
        meshGo.transform.localScale = scale;
        meshGo.transform.localPosition = -Vector3.Scale(bounds.center, scale);

        meshGo.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = meshGo.AddComponent<MeshRenderer>();

        Material[] sourceMaterials = source.GetComponent<Renderer>().sharedMaterials;
        Material[] materials = new Material[mesh.subMeshCount];
        for (int i = 0; i < materials.Length; i++)
        {
            Material original = sourceMaterials[Mathf.Min(i, sourceMaterials.Length - 1)];
            materials[i] = overrideMaterial != null ? overrideMaterial : UrpFinish(original);
        }
        renderer.sharedMaterials = materials;
        return holder;
    }

    private static void EnsureMaterialsDirectory()
    {
        if (!Directory.Exists(MaterialsDirectory))
        {
            Directory.CreateDirectory(MaterialsDirectory);
            AssetDatabase.Refresh();
        }
    }

    /// <summary>
    /// Los acabados del set de tuberías usan shaders del pipeline integrado (se ven rosas en URP).
    /// Devuelve una copia URP con las mismas texturas y color, sin modificar el paquete original.
    /// </summary>
    private static Material UrpFinish(Material source)
    {
        if (source == null)
            return null;
        if (source.shader != null && source.shader.name.StartsWith("Universal Render Pipeline"))
            return source;

        string path = MaterialsDirectory + "/M_Tank_" + source.name.Replace("MI_", "") + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew)
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = Path.GetFileNameWithoutExtension(path) };

        if (source.HasProperty("_MainTex"))
            mat.SetTexture("_BaseMap", LowRes(source.GetTexture("_MainTex")));
        if (source.HasProperty("_Color"))
            mat.SetColor("_BaseColor", GrimTint(source));

        // Acabado retro: textura de baja resolución, sin mapa de relieve, sin brillos ni reflejos de entorno.
        mat.SetTexture("_BumpMap", null);
        mat.DisableKeyword("_NORMALMAP");
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.1f);
        mat.SetFloat("_SpecularHighlights", 0f);
        mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        mat.SetFloat("_EnvironmentReflections", 0f);
        mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");

        if (isNew)
            AssetDatabase.CreateAsset(mat, path);
        else
            EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>
    /// Paleta tétrica del tanque: los acabados vivos del set (naranja y amarillo) se sustituyen por
    /// tonos oscuros y apagados; el acero se oscurece un poco. El resto conserva su color.
    /// </summary>
    public static readonly Color BodyTint = new Color(0.26f, 0.33f, 0.25f);   // verde óxido
    public static readonly Color PipeTint = new Color(0.38f, 0.20f, 0.12f);   // marrón herrumbre
    public static readonly Color SteelTint = new Color(0.85f, 0.83f, 0.78f);  // acero sucio

    private static Color GrimTint(Material source)
    {
        if (source.name.Contains("Bross")) return BodyTint;
        if (source.name.Contains("Yellow")) return PipeTint;
        if (source.name == "MI_Metal") return SteelTint;
        return source.GetColor("_Color");
    }

    internal static Material GetOrCreateFlatMaterial(string name, Color baseColor, float metallic, float smoothness, Color emission)
    {
        string path = MaterialsDirectory + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null)
            return mat;

        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        mat.SetColor("_BaseColor", baseColor);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        if (emission.maxColorComponent > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }

        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
