using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Genera el prefab de la Misión 1 — Tutorial escarpado (S4-06) a partir del mapa fijo de
/// <see cref="Mision1TutorialLayout"/>. Para editar el nivel se cambia el mapa (filas, rocas, lecciones)
/// y se vuelve a generar: así el prefab nunca se desincroniza del diseño probado.
/// </summary>
[InitializeOnLoad]
public static class Mision1TutorialBuilder
{
    public const string PrefabPath = "Assets/Resources/Levels/" + Mision1TutorialLayout.LevelId + ".prefab";
    public const string GroundMaterialPath = "Assets/Materials/M_Ground_Terrain.mat";
    public const string RockMaterialPath = "Assets/Materials/Level/M_Level_Rock.mat";
    public const string PresenceLoopPath = "Assets/Audio/Ambient/ambient_1_loop.wav";

    private const string AutoInstallMenu = "Tools/Rover-Dive/Niveles/Cargar Misión 1 al dar Play";
    private const string AutoInstallPrefKey = "RoverDive.Levels.AutoInstallMission1";

    private static readonly Color RockColor = new Color(0.36f, 0.32f, 0.29f);

    static Mision1TutorialBuilder()
    {
        LevelSession.AutoInstallEnabled = EditorPrefs.GetBool(AutoInstallPrefKey, true);
    }

    [MenuItem("Tools/Rover-Dive/Niveles/Generar Misión 1 (Tutorial)")]
    public static void BuildPrefab()
    {
        LevelLayout layout = Mision1TutorialLayout.Create();
        Material ground = AssetDatabase.LoadAssetAtPath<Material>(GroundMaterialPath);
        Material rock = EnsureRockMaterial();
        AudioClip presence = AssetDatabase.LoadAssetAtPath<AudioClip>(PresenceLoopPath);
        if (presence == null)
        {
            Debug.LogWarning($"[Mision1TutorialBuilder] No se encontró '{PresenceLoopPath}': la atmósfera quedará muda.");
        }

        LevelDefinition level = LevelGeometryBuilder.Build(
            layout,
            Mision1TutorialLayout.MissionNumber,
            "Misión 1 — Tutorial",
            Mision1TutorialLayout.WorldOrigin,
            ground,
            rock,
            presence);

        EnsureFolder(Path.GetDirectoryName(PrefabPath));
        PrefabUtility.SaveAsPrefabAsset(level.gameObject, PrefabPath, out bool success);
        Object.DestroyImmediate(level.gameObject);
        AssetDatabase.SaveAssets();
        Debug.Log(success
            ? $"[Mision1TutorialBuilder] Misión 1 generada en {PrefabPath}."
            : $"[Mision1TutorialBuilder] No se pudo guardar {PrefabPath}.");
    }

    [MenuItem(AutoInstallMenu)]
    private static void ToggleAutoInstall()
    {
        bool enabled = !EditorPrefs.GetBool(AutoInstallPrefKey, true);
        EditorPrefs.SetBool(AutoInstallPrefKey, enabled);
        LevelSession.AutoInstallEnabled = enabled;
    }

    [MenuItem(AutoInstallMenu, true)]
    private static bool ToggleAutoInstallValidate()
    {
        Menu.SetChecked(AutoInstallMenu, EditorPrefs.GetBool(AutoInstallPrefKey, true));
        return true;
    }

    private static Material EnsureRockMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(RockMaterialPath);
        if (material != null)
        {
            return material;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        material = new Material(shader) { name = Path.GetFileNameWithoutExtension(RockMaterialPath) };
        material.SetColor("_BaseColor", RockColor);
        material.SetColor("_Color", RockColor);
        material.SetFloat("_Smoothness", 0.1f);
        EnsureFolder(Path.GetDirectoryName(RockMaterialPath));
        AssetDatabase.CreateAsset(material, RockMaterialPath);
        return material;
    }

    private static void EnsureFolder(string folder)
    {
        folder = folder.Replace('\\', '/');
        if (AssetDatabase.IsValidFolder(folder))
        {
            return;
        }

        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
