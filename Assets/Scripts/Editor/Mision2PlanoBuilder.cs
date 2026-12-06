using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Genera el prefab de la Misión 2 — planicie abierta (S5-12) a partir del mapa fijo de
/// <see cref="Mision2PlanoLayout"/>. Para editar el nivel se cambia su JSON y se vuelve a generar.
/// </summary>
public static class Mision2PlanoBuilder
{
    public const string PrefabPath = "Assets/Resources/Levels/" + Mision2PlanoLayout.LevelId + ".prefab";
    public const string CollisionMeshPath = "Assets/Resources/Levels/" + Mision2PlanoLayout.LevelId + "_Collision.asset";
    public const string LaRocaMaterialPath = "Assets/Materials/Level/M_LaRoca.mat";

    /// <summary>Loop de ambiente propio del nivel 2 (GDD 12): sustituye al ambiente base del AudioManager.</summary>
    public const string AmbientLoopPath = "Assets/Audio/Ambient/ambient_loop_2.wav";

    // Basalto rojizo: La Roca se distingue de los peñascos grises a simple vista.
    private static readonly Color LaRocaColor = new Color(0.42f, 0.2f, 0.14f);

    [MenuItem("Tools/Rover-Dive/Niveles/Generar Misión 2 (Planicie abierta)")]
    public static void BuildPrefab()
    {
        Material ground = AssetDatabase.LoadAssetAtPath<Material>(Mision1TutorialBuilder.GroundMaterialPath);
        Material rock = Mision1TutorialBuilder.EnsureRockMaterial();
        Material laRoca = EnsureLaRocaMaterial();
        AudioClip presence = AssetDatabase.LoadAssetAtPath<AudioClip>(Mision1TutorialBuilder.PresenceLoopPath);
        AudioClip ambient = AssetDatabase.LoadAssetAtPath<AudioClip>(AmbientLoopPath);
        if (ambient == null)
        {
            Debug.LogWarning($"[Mision2PlanoBuilder] No se encontró '{AmbientLoopPath}': el nivel usará el ambiente base.");
        }
        else
        {
            // El ambiente del nivel 2 es también su presencia lejana: es la misma cama, más grave y en 3D.
            presence = ambient;
        }

        GameObject monsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterBuilder.PrefabPath);
        if (monsterPrefab == null)
        {
            Debug.LogWarning("[Mision2PlanoBuilder] No se encontró el prefab del monstruo; genera «Generate Monster Prefab».");
        }

        LevelLayout layout = Mision2PlanoLayout.Create();

        // Una sola malla de colisión para todo el piso plano: con las losas contiguas, cada junta dejaba
        // una cara vertical que el chasis enganchaba al cruzar de frente (misma pieza que la Misión 1).
        Mesh collisionMesh = LevelGeometryBuilder.BuildFlatCollisionMesh(layout);
        Mision1TutorialBuilder.EnsureFolder(Path.GetDirectoryName(CollisionMeshPath));
        AssetDatabase.DeleteAsset(CollisionMeshPath);
        AssetDatabase.CreateAsset(collisionMesh, CollisionMeshPath);

        LevelDefinition level = LevelGeometryBuilder.Build(
            layout,
            Mision2PlanoLayout.MissionNumber,
            Mision2PlanoLayout.Config.displayName,
            Mision2PlanoLayout.WorldOrigin,
            ground,
            rock,
            presence,
            hasThreats: true,
            laRocaMaterial: laRoca,
            monster: MonsterProfile.Full,
            monsterPrefab: monsterPrefab,
            // Nace en su zona de caza central —la misma celda con la que calibra el prefab del monstruo—. El punto
            // declarado antes (0, 0, −40) caía 40 m fuera del mapa y MonsterController lo reubicaba en el borde,
            // 12 m detrás del jugador.
            monsterSpawnLocal: layout.CellCenter(MonsterBuilder.CalibrationCell),
            beaconFaceMaterial: Mision1TutorialBuilder.EnsureMetaMaterial(LevelGeometryBuilder.DiamondMaterialPath, "RoverDive/GoalBeacon"),
            beaconEdgeMaterial: Mision1TutorialBuilder.EnsureMetaMaterial(LevelGeometryBuilder.EdgeMaterialPath, "RoverDive/GoalBeacon"),
            beaconHaloMaterial: Mision1TutorialBuilder.EnsureMetaMaterial(LevelGeometryBuilder.HaloMaterialPath, "RoverDive/GoalBeaconHalo"),
            terrainCollisionMesh: collisionMesh);

        AddNaturalAttractionPoints(level);
        level.SetAmbientLoop(ambient);

        Mision1TutorialBuilder.EnsureFolder(Path.GetDirectoryName(PrefabPath));
        PrefabUtility.SaveAsPrefabAsset(level.gameObject, PrefabPath, out bool success);
        Object.DestroyImmediate(level.gameObject);
        AssetDatabase.SaveAssets();
        Debug.Log(success
            ? $"[Mision2PlanoBuilder] Misión 2 generada en {PrefabPath}."
            : $"[Mision2PlanoBuilder] No se pudo guardar {PrefabPath}.");
    }

    /// <summary>Crea 2–3 puntos de Atracción naturales del nivel 2 (GDD 16.1/16.6).</summary>
    public static void AddNaturalAttractionPoints(LevelDefinition level)
    {
        if (level == null)
        {
            return;
        }

        AttractionConfig config = AttractionConfigLoader.LoadConfig("NaturalPoint");
        Vector3[] positions =
        {
            new Vector3(-40f, 0f, -30f),
            new Vector3(40f, 0f, 30f),
            new Vector3(0f, 0f, 60f)
        };

        for (int i = 0; i < positions.Length; i++)
        {
            var go = new GameObject("PuntoAtraccionNatural_" + (i + 1));
            go.transform.SetParent(level.transform, false);
            go.transform.localPosition = positions[i];
            AttractionBody body = go.AddComponent<AttractionBody>();
            body.ConfigId = "NaturalPoint";
            body.Initialize(config);
        }
    }

    private static Material EnsureLaRocaMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(LaRocaMaterialPath);
        if (material != null)
        {
            return material;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        material = new Material(shader) { name = Path.GetFileNameWithoutExtension(LaRocaMaterialPath) };
        material.SetColor("_BaseColor", LaRocaColor);
        material.SetColor("_Color", LaRocaColor);
        material.SetFloat("_Smoothness", 0.05f);
        Mision1TutorialBuilder.EnsureFolder(Path.GetDirectoryName(LaRocaMaterialPath));
        AssetDatabase.CreateAsset(material, LaRocaMaterialPath);
        return material;
    }
}

/// <summary>
/// Menú de pruebas: qué misión se instala al dar Play en el Editor (S4-06/S4-07). En el juego siempre empieza
/// la Misión 1; el paso a la 2 lo gestiona S4-08.
/// </summary>
[InitializeOnLoad]
public static class LevelPlayModeMenu
{
    private const string PrefKey = "RoverDive.Levels.MissionOnPlay";
    private const string LegacyPrefKey = "RoverDive.Levels.AutoInstallMission1";
    private const string Root = "Tools/Rover-Dive/Niveles/Al dar Play/";
    private const string Mission1Menu = Root + "Misión 1 (Tutorial)";
    private const string Mission2Menu = Root + "Misión 2 (Planicie abierta)";
    private const string NoneMenu = Root + "Sin nivel (suelo de pruebas)";

    static LevelPlayModeMenu()
    {
        int fallback = EditorPrefs.GetBool(LegacyPrefKey, true) ? 1 : 0;
        LevelSession.MissionToInstall = EditorPrefs.GetInt(PrefKey, fallback);
    }

    [MenuItem(Mission1Menu, false, 100)]
    private static void SelectMission1() => Select(1);

    [MenuItem(Mission2Menu, false, 101)]
    private static void SelectMission2() => Select(2);

    [MenuItem(NoneMenu, false, 102)]
    private static void SelectNone() => Select(0);

    [MenuItem(Mission1Menu, true)]
    private static bool ValidateMission1() => Validate();

    [MenuItem(Mission2Menu, true)]
    private static bool ValidateMission2() => Validate();

    [MenuItem(NoneMenu, true)]
    private static bool ValidateNone() => Validate();

    private static void Select(int mission)
    {
        EditorPrefs.SetInt(PrefKey, mission);
        LevelSession.MissionToInstall = mission;
    }

    private static bool Validate()
    {
        int mission = LevelSession.MissionToInstall;
        Menu.SetChecked(Mission1Menu, mission == 1);
        Menu.SetChecked(Mission2Menu, mission == 2);
        Menu.SetChecked(NoneMenu, mission == 0);
        return true;
    }
}
