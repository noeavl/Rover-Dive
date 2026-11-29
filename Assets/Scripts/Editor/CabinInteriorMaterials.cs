using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Materiales de la cabina (S6-07): acabados URP Lit mates, opacos y desgastados que reutilizan las
/// texturas de baja resolución del set de tuberías. Se crean una sola vez en <see cref="MaterialsDirectory"/>
/// y se exponen como una lista ordenada para que el builder del prefab los asigne a cada panel.
/// <para>
/// Convención de estilo retro: textura de 128 px con filtrado Point, sin mapa de relieve, sin brillos
/// especulares ni reflejos de entorno. Los siete acabados comparten esa base y solo cambian el tinte.
/// </para>
/// </summary>
public static class CabinInteriorMaterials
{
    /// <summary>Carpeta donde se guardan los siete materiales de la cabina.</summary>
    public const string MaterialsDirectory = "Assets/Materials/Cabin";

    /// <summary>
    /// Separación mínima (m) entre la decoración/desgaste y la cara de un panel. Evita el z-fighting
    /// entre piezas coplanares sin que el desgaste parezca flotar.
    /// </summary>
    public const float SurfaceClearance = 0.02f;

    private const string MetalTexturePath = "Assets/Materials/EnergyTank/T_Tank_T_Metal003_2K_Color_LowRes.png";
    private const string PlasticTexturePath = "Assets/Materials/EnergyTank/T_Tank_T_Plastic006_2K_Color_LowRes.png";

    private static Material _wall;
    private static Material _floor;
    private static Material _ceiling;
    private static Material _trim;
    private static Material _rust;
    private static Material _scuff;
    private static Material _pipe;

    /// <summary>Pared: verde óxido oscuro.</summary>
    public static Material Wall => _wall ??= Create("M_Cabin_Wall", new Color(0.26f, 0.33f, 0.25f), MetalTexturePath);

    /// <summary>Piso: gris sucio.</summary>
    public static Material Floor => _floor ??= Create("M_Cabin_Floor", new Color(0.24f, 0.24f, 0.22f), MetalTexturePath);

    /// <summary>Techo: gris apagado.</summary>
    public static Material Ceiling => _ceiling ??= Create("M_Cabin_Ceiling", new Color(0.30f, 0.30f, 0.28f), MetalTexturePath);

    /// <summary>Cercos y molduras: acero desgastado.</summary>
    public static Material Trim => _trim ??= Create("M_Cabin_Trim", new Color(0.52f, 0.50f, 0.46f), MetalTexturePath);

    /// <summary>Óxido: marrón herrumbre.</summary>
    public static Material Rust => _rust ??= Create("M_Cabin_Rust", new Color(0.38f, 0.20f, 0.12f), MetalTexturePath);

    /// <summary>Roces: metal claro.</summary>
    public static Material Scuff => _scuff ??= Create("M_Cabin_Scuff", new Color(0.70f, 0.68f, 0.62f), PlasticTexturePath);

    /// <summary>Tubería: tubería oscura.</summary>
    public static Material Pipe => _pipe ??= Create("M_Cabin_Pipe", new Color(0.15f, 0.15f, 0.16f), PlasticTexturePath);

    /// <summary>Orden estable de los siete acabados: pared, piso, techo, cerco, óxido, roce y tubería.</summary>
    public static IReadOnlyList<Material> All => new[]
    {
        Wall, Floor, Ceiling, Trim, Rust, Scuff, Pipe,
    };

    /// <summary>Crea (o reutiliza) los siete materiales y sus texturas de baja resolución.</summary>
    public static void EnsureCreated()
    {
        _ = All;
        AssetDatabase.SaveAssets();
    }

    private static Material Create(string name, Color tint, string texturePath)
    {
        EnsureDirectory();

        string path = MaterialsDirectory + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew)
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };

        mat.SetColor("_BaseColor", tint);
        mat.SetColor("_Color", tint);

        Texture lowRes = AssetDatabase.LoadAssetAtPath<Texture>(texturePath);
        if (lowRes != null)
        {
            mat.SetTexture("_BaseMap", lowRes);
            mat.SetTexture("_MainTex", lowRes);
        }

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

    private static void EnsureDirectory()
    {
        if (!Directory.Exists(MaterialsDirectory))
        {
            Directory.CreateDirectory(MaterialsDirectory);
            AssetDatabase.Refresh();
        }
    }
}