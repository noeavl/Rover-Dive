using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Ensamblador del monstruo (S5-02). En este proyecto los prefabs no se escriben a mano nunca: todo llega
/// por un <c>[MenuItem]</c> re-ejecutable, porque un merge ya dejó una vez la manivela fuera de la escena
/// (<c>87dd52e</c>).
/// <para>
/// La silueta es <b>provisional</b>: el jugador nunca ve el exterior salvo como el punto azul del Sensor
/// Trasero, así que aquí solo hace falta un volumen reconocible en la vista de Escena para calibrar el
/// ritmo del monstruo. El modelado definitivo no es de esta HU.
/// </para>
/// <para>
/// <b>El monstruo no se instala en el nivel.</b> La integración en la Misión 2 y los puntos de atracción
/// naturales del escenario son de S5-07, así que ni <c>SampleScene.unity</c> ni
/// <c>Mision2_Plano.prefab</c> se tocan. <see cref="PlaceMonsterInMission2"/> lo coloca a demanda en la
/// escena abierta, para calibrar, y deliberadamente <b>no</b> guarda la escena.
/// </para>
/// </summary>
public static class MonsterBuilder
{
    public const string PrefabPath = "Assets/Prefabs/Monstruo.prefab";
    public const string MonsterName = "Monstruo";
    public const string SilhouetteName = "Silueta";
    public const string HitboxName = "Hitbox";

    private const string MaterialsDirectory = "Assets/Materials/Monster";

    /// <summary>Celda de la «Zona de caza central» de la Misión 2, dentro del Área de La Roca.</summary>
    public static readonly Vector2Int CalibrationCell = new Vector2Int(8, 17);

    [MenuItem("Tools/Rover-Dive/Generate Monster Prefab")]
    public static GameObject BuildMonsterPrefab()
    {
        if (!Directory.Exists("Assets/Prefabs"))
        {
            Directory.CreateDirectory("Assets/Prefabs");
            AssetDatabase.Refresh();
        }

        GameObject monster = BuildMonsterHierarchy();
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(monster, PrefabPath);
        Object.DestroyImmediate(monster);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[MonsterBuilder] Prefab del monstruo generado en '{PrefabPath}'.");
        return saved;
    }

    /// <summary>
    /// Coloca el monstruo en la escena abierta, en la zona de caza central de la Misión 2 y con los
    /// límites de ese mapa. Es la herramienta de calibración del Escenario 7: se ejecuta a demanda y no
    /// guarda la escena, porque el monstruo todavía no pertenece a ningún nivel.
    /// </summary>
    [MenuItem("Tools/Rover-Dive/Place Monster In Mission 2")]
    public static GameObject PlaceMonsterInMission2()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            prefab = BuildMonsterPrefab();
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.name = MonsterName;
        instance.transform.position = Mission2CalibrationPosition();

        MonsterController controller = instance.GetComponent<MonsterController>();
        controller.MapBounds = Mission2MapBounds();
        MonsterVehicleReactionController reactions = instance.GetComponent<MonsterVehicleReactionController>();
        if (reactions != null)
        {
            reactions.ApplyProfile(LevelSession.MonsterProfile);
        }

        Selection.activeGameObject = instance;
        Debug.Log(
            $"[MonsterBuilder] Monstruo colocado en {instance.transform.position} (zona de caza central de la " +
            "Misión 2). La escena NO se guarda: la integración en el nivel es de S5-07. Calibra con " +
            "Tools/Rover-Dive/Niveles → Misión 2.");
        return instance;
    }

    /// <summary>Punto de calibración: el centro de la zona de caza central de la Misión 2.</summary>
    public static Vector3 Mission2CalibrationPosition()
    {
        LevelLayout layout = Mision2PlanoLayout.Create();
        Vector3 cell = layout.CellCenter(CalibrationCell);
        return Mision2PlanoLayout.WorldOrigin + new Vector3(cell.x, 0f, cell.z);
    }

    /// <summary>Límites del mapa de la Misión 2 en coordenadas del mundo.</summary>
    public static Bounds Mission2MapBounds()
    {
        LevelLayout layout = Mision2PlanoLayout.Create();
        var size = new Vector3(layout.Width * layout.CellSize, 20f, layout.Height * layout.CellSize);
        Vector3 center = Mision2PlanoLayout.WorldOrigin + new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
        return new Bounds(center, size);
    }

    /// <summary>
    /// Arma la jerarquía del monstruo sin guardarla como prefab. Lo único que importa aquí es el contrato
    /// físico: cuerpo no cinemático sin gravedad, <b>sin ningún collider</b> —así atraviesa paredes, rocas
    /// y hoyos sin nada que resolver, no empuja al vehículo y no contamina el sondeo del terreno ni el
    /// Sensor Frente— y el marcador que el Sensor Trasero busca para pintar su punto azul.
    /// </summary>
    public static GameObject BuildMonsterHierarchy()
    {
        var monster = new GameObject(MonsterName);

        Rigidbody body = monster.AddComponent<Rigidbody>();
        MonsterConfig config = MonsterConfig.CreateDefault();
        body.isKinematic = false;
        body.useGravity = false;
        body.constraints = RigidbodyConstraints.FreezeRotation;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.mass = config.massKg;
        body.linearDamping = config.linearDamping;
        body.angularDamping = 0f;

        monster.AddComponent<MonsterController>();

        // Reacción del monstruo hacia el vehículo (S3-07): lo hace un «Interesado» más, para que
        // ProvisionalEnemyReaction lo encuentre junto con el resto sin que el monstruo implemente
        // IEnemyReaction (eso desplazaría la resolución de SensorEffectsManager para toda la escena).
        // Arranca en 0: el monstruo no reacciona a un vehículo que todavía no se ha acercado.
        ProvisionalInterested interested = monster.AddComponent<ProvisionalInterested>();
        interested.Configure(0);

        // Atención única y Reacción pasiva por emisor (S5-04, GDD 16.3/16.4).
        monster.AddComponent<MonsterAttentionController>();

        // Reacciones 1 a 3 frente al vehículo (S5-03, GDD 16.6): rondar, interactuar y seguir.
        monster.AddComponent<MonsterVehicleReactionController>();

        // Target del marcador azul de la pantalla del Sensor Trasero (S3-08).
        monster.AddComponent<RearSensorMonster>();

        // Hitbox de contacto (S5-04): volumen trigger independiente de la silueta. Es la única
        // geometría que detecta el choque letal; la malla visible sigue sin colliders.
        GameObject hitboxGO = new GameObject(HitboxName);
        hitboxGO.transform.SetParent(monster.transform, false);
        hitboxGO.transform.localPosition = new Vector3(0f, 1.5f, 0f);
        BoxCollider hitboxCollider = hitboxGO.AddComponent<BoxCollider>();
        hitboxCollider.isTrigger = true;
        MonsterHitbox hitbox = hitboxGO.AddComponent<MonsterHitbox>();
        hitbox.NormalSize = new Vector3(2f, 3f, 2f);
        hitbox.ReducedSize = new Vector3(1f, 1.5f, 1f);
        hitboxGO.AddComponent<MonsterContactController>();

        Transform silhouette = new GameObject(SilhouetteName).transform;
        silhouette.SetParent(monster.transform, false);

        Material hide = GetOrCreateMonsterMaterial(
            "M_Monstruo", new Color(0.85f, 0.28f, 0.12f), new Color(0.25f, 0.04f, 0.01f));
        Material eyes = GetOrCreateMonsterMaterial(
            "M_Monstruo_Ojos", new Color(0.55f, 0.72f, 1f), new Color(0.25f, 0.45f, 0.9f));

        // Volumen provisional: tronco, cabeza y dos marcas que indican hacia dónde mira.
        Piece(silhouette, "Tronco", PrimitiveType.Capsule, new Vector3(0f, 1.6f, 0f), Vector3.zero,
            new Vector3(1.6f, 1.6f, 1.6f), hide);
        Piece(silhouette, "Cabeza", PrimitiveType.Cube, new Vector3(0f, 3.1f, 0.15f), new Vector3(0f, 0f, 12f),
            new Vector3(1.1f, 0.7f, 1.3f), hide);
        Piece(silhouette, "Ojo_Izquierdo", PrimitiveType.Sphere, new Vector3(-0.26f, 3.2f, 0.72f), Vector3.zero,
            new Vector3(0.18f, 0.18f, 0.18f), eyes);
        Piece(silhouette, "Ojo_Derecho", PrimitiveType.Sphere, new Vector3(0.26f, 3.2f, 0.72f), Vector3.zero,
            new Vector3(0.18f, 0.18f, 0.18f), eyes);

        return monster;
    }

    private static void Piece(
        Transform parent,
        string name,
        PrimitiveType primitive,
        Vector3 localPosition,
        Vector3 localEuler,
        Vector3 localScale,
        Material material)
    {
        GameObject piece = GameObject.CreatePrimitive(primitive);
        piece.name = name;
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = localPosition;
        piece.transform.localRotation = Quaternion.Euler(localEuler);
        piece.transform.localScale = localScale;

        // Sin collider, a propósito: el monstruo no choca con nada (GDD 1.1 §17.2).
        Collider collider = piece.GetComponent<Collider>();
        if (collider != null)
        {
            Object.DestroyImmediate(collider);
        }

        piece.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static Material GetOrCreateMonsterMaterial(string name, Color baseColor, Color emission)
    {
        string path = MaterialsDirectory + "/" + name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            existing.SetColor("_BaseColor", baseColor);
            existing.SetColor("_Color", baseColor);
            existing.SetFloat("_Metallic", 0f);
            existing.SetFloat("_Smoothness", 0.12f);
            existing.EnableKeyword("_EMISSION");
            existing.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        if (!Directory.Exists(MaterialsDirectory))
        {
            Directory.CreateDirectory(MaterialsDirectory);
            AssetDatabase.Refresh();
        }

        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        material.SetColor("_BaseColor", baseColor);
        material.SetColor("_Color", baseColor);
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Smoothness", 0.12f);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", emission);
        AssetDatabase.CreateAsset(material, path);
        AssetDatabase.SaveAssets();
        return material;
    }
}
