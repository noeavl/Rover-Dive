using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Genera el prefab de la Misión 1 — Tutorial escarpado (S4-06) a partir del mapa fijo de
/// <see cref="Mision1TutorialLayout"/>. Para editar el nivel se cambia el mapa (filas, rocas, lecciones)
/// y se vuelve a generar: así el prefab nunca se desincroniza del diseño probado.
/// </summary>
public static class Mision1TutorialBuilder
{
    public const string PrefabPath = "Assets/Resources/Levels/" + Mision1TutorialLayout.LevelId + ".prefab";
    public const string GroundMaterialPath = "Assets/Materials/M_Ground_Terrain.mat";
    public const string RockMaterialPath = "Assets/Materials/Level/M_Level_Rock.mat";
    public const string PresenceLoopPath = "Assets/Audio/Ambient/ambient_1_loop.wav";

    private static readonly Color RockColor = new Color(0.36f, 0.32f, 0.29f);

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

        GameObject monsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterBuilder.PrefabPath);
        if (monsterPrefab == null)
        {
            Debug.LogWarning("[Mision1TutorialBuilder] No se encontró el prefab del monstruo; genera «Generate Monster Prefab».");
        }

        LevelDefinition level = LevelGeometryBuilder.Build(
            layout,
            Mision1TutorialLayout.MissionNumber,
            "Misión 1 — Tutorial",
            Mision1TutorialLayout.WorldOrigin,
            ground,
            rock,
            presence,
            hasThreats: true,
            monster: MonsterProfile.Reduced,
            monsterPrefab: monsterPrefab,
            monsterSpawnLocal: new Vector3(0f, 0f, -20f));

        EnsureFolder(Path.GetDirectoryName(PrefabPath));
        PrefabUtility.SaveAsPrefabAsset(level.gameObject, PrefabPath, out bool success);
        Object.DestroyImmediate(level.gameObject);
        AssetDatabase.SaveAssets();
        Debug.Log(success
            ? $"[Mision1TutorialBuilder] Misión 1 generada en {PrefabPath}."
            : $"[Mision1TutorialBuilder] No se pudo guardar {PrefabPath}.");
    }

    internal static Material EnsureRockMaterial()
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

    internal static void EnsureFolder(string folder)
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
