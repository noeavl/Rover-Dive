using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Estilo visual de la cabina tomado de la referencia (terror retro de baja resolución):
/// acabados sucios y mate en las consolas de palancas y un filtro de imagen global
/// (grano, viñeta, tono cálido oscuro y resolución reducida).
/// Solo toca recursos gráficos: materiales, perfil de posprocesado y ajustes de render.
/// No modifica jerarquías, componentes ni lógica de juego.
/// </summary>
public static class CabinRetroStyle
{
    public const string LeverMaterialsDirectory = "Assets/Materials/Lever";
    public const string VolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";
    public const string RenderPipelineAssetPath = "Assets/Settings/PC_RPAsset.asset";

    public const float RenderScale = 0.7f;

    private const string TexturesDir = "Assets/Pipes/Source/Textures/";
    private const string MetalColor = TexturesDir + "T_Metal003_2K_Color.TGA";
    private const string MetalNormal = TexturesDir + "T_Metal003_2K_Normal.TGA";
    private const string PlasticColor = TexturesDir + "T_Plastic006_2K_Color.TGA";
    private const string PlasticNormal = TexturesDir + "T_Plastic006_2K_Normal.TGA";

    [MenuItem("Tools/Rover-Dive/Apply Cabin Retro Style")]
    public static void Apply()
    {
        ApplyLeverFinishes();
        ApplyImageFilter();
        AssetDatabase.SaveAssets();
        Debug.Log("[CabinRetroStyle] Estilo retro aplicado a palancas, posprocesado y resolución de render.");
    }

    /// <summary>Envejece los acabados de las consolas de palancas sin cambiar qué material usa cada pieza.</summary>
    public static void ApplyLeverFinishes()
    {
        // nombre, tinte, metálico, suavidad, ¿plástico?
        Finish("M_Lever_Housing", new Color(0.20f, 0.19f, 0.17f), 0.05f, 0.16f, true);
        Finish("M_Lever_Bezel", new Color(0.40f, 0.41f, 0.43f), 0.35f, 0.24f, false);
        Finish("M_Lever_Handle", new Color(0.47f, 0.47f, 0.48f), 0.40f, 0.26f, false);
        Finish("M_Lever_Boot", new Color(0.13f, 0.12f, 0.11f), 0f, 0.10f, true);
        Finish("M_Lever_Slot", new Color(0.04f, 0.04f, 0.04f), 0f, 0.08f, true);
        Finish("M_Lever_YellowBadge", new Color(0.62f, 0.44f, 0.10f), 0f, 0.18f, true);
        Finish("M_Lever_Labels", new Color(0.86f, 0.82f, 0.72f), 0f, 0.15f, true);
    }

    private static void Finish(string name, Color tint, float metallic, float smoothness, bool plastic)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(LeverMaterialsDirectory + "/" + name + ".mat");
        if (mat == null)
            return;

        // Las piezas con textura propia (rótulos, flechas) la conservan; el resto recibe una textura gastada.
        if (mat.GetTexture("_BaseMap") == null)
        {
            Texture color = AssetDatabase.LoadAssetAtPath<Texture>(plastic ? PlasticColor : MetalColor);
            Texture normal = AssetDatabase.LoadAssetAtPath<Texture>(plastic ? PlasticNormal : MetalNormal);
            mat.SetTexture("_BaseMap", color);
            mat.SetTexture("_MainTex", color);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
        }

        mat.SetColor("_BaseColor", tint);
        mat.SetColor("_Color", tint);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_SpecularHighlights", 0f);
        mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        mat.SetFloat("_EnvironmentReflections", 0f);
        mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        EditorUtility.SetDirty(mat);
    }

    /// <summary>Filtro de imagen global: grano de película, viñeta, tono cálido apagado y resolución reducida.</summary>
    public static void ApplyImageFilter()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile != null)
        {
            FilmGrain grain = GetOrAdd<FilmGrain>(profile);
            grain.active = true;
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.55f);
            grain.response.Override(0.6f);

            Vignette vignette = GetOrAdd<Vignette>(profile);
            vignette.active = true;
            vignette.color.Override(Color.black);
            vignette.intensity.Override(0.42f);
            vignette.smoothness.Override(0.45f);

            ColorAdjustments color = GetOrAdd<ColorAdjustments>(profile);
            color.active = true;
            color.postExposure.Override(-0.25f);
            color.contrast.Override(18f);
            color.saturation.Override(-22f);
            color.colorFilter.Override(new Color(1f, 0.92f, 0.80f));

            ChromaticAberration aberration = GetOrAdd<ChromaticAberration>(profile);
            aberration.active = true;
            aberration.intensity.Override(0.12f);

            EditorUtility.SetDirty(profile);
        }

        UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(RenderPipelineAssetPath);
        if (pipeline != null)
        {
            pipeline.renderScale = RenderScale;
            pipeline.upscalingFilter = UpscalingFilterSelection.Linear;
            EditorUtility.SetDirty(pipeline);
        }
    }

    private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (profile.TryGet(out T component))
            return component;

        component = profile.Add<T>(true);
        component.name = typeof(T).Name;
        component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
    }
}
