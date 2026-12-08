using UnityEngine;

/// <summary>
/// Materiales de URP para todo lo que se construye en tiempo de ejecución.
/// <para>
/// <see cref="GameObject.CreatePrimitive"/> NO sirve como fuente de material: el material por defecto
/// que trae el primitivo solo es de URP dentro del Editor, porque
/// <c>UniversalRenderPipelineAsset.defaultMaterial</c> devuelve <c>null</c> fuera de él (su
/// implementación termina en <c>#else return null; #endif</c>). En el compilado el primitivo nace con
/// el shader <c>Standard</c> del pipeline integrado, y un material <c>Standard</c> bajo URP se dibuja
/// magenta. Por eso aquí nunca se copia el material del primitivo: se crea desde el shader de URP.
/// </para>
/// <para>
/// Los dos shaders que se buscan aquí tienen que estar en «Project Settings &gt; Graphics &gt; Always
/// Included Shaders» (los garantiza <c>RuntimeShaderInclusion</c>): un shader al que solo se llega por
/// <see cref="Shader.Find"/> se descarta en el build, la búsqueda devuelve <c>null</c> y el material
/// sale rosa.
/// </para>
/// </summary>
public static class UrpMaterials
{
    /// <summary>Nombre del shader Lit de URP.</summary>
    public const string LitShaderName = "Universal Render Pipeline/Lit";

    /// <summary>Nombre del shader Unlit de URP.</summary>
    public const string UnlitShaderName = "Universal Render Pipeline/Unlit";

    private static Shader lit;
    private static Shader unlit;

    /// <summary>Shader Lit de URP, cacheado.</summary>
    public static Shader Lit => lit != null ? lit : lit = Shader.Find(LitShaderName);

    /// <summary>Shader Unlit de URP, cacheado.</summary>
    public static Shader Unlit => unlit != null ? unlit : unlit = Shader.Find(UnlitShaderName);

    /// <summary>
    /// Material opaco de URP (Lit) con el color base puesto. La emisión la enciende quien la use con
    /// <see cref="WithEmission"/>.
    /// </summary>
    public static Material CreateLit(string name, Color baseColor)
    {
        return Tint(Create(Lit, name), baseColor);
    }

    /// <summary>
    /// Material sin iluminación de URP (Unlit) con el color base puesto. Para superficies que deben
    /// leerse con su propio color aunque la cabina esté a oscuras (el papel del manual).
    /// </summary>
    public static Material CreateUnlit(string name, Color baseColor)
    {
        return Tint(Create(Unlit, name), baseColor);
    }

    /// <summary>Enciende la emisión del material con el color dado. Tolera un material nulo.</summary>
    public static Material WithEmission(Material material, Color emission)
    {
        if (material != null)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }

        return material;
    }

    private static Material Tint(Material material, Color baseColor)
    {
        if (material == null)
        {
            return null;
        }

        material.SetColor("_BaseColor", baseColor);
        material.SetColor("_Color", baseColor);
        return material;
    }

    private static Material Create(Shader shader, string name)
    {
        if (shader == null)
        {
            // No debería ocurrir: RuntimeShaderInclusion deja los shaders en el build. Si pasa, el
            // objeto se queda sin material visible en vez de tumbar la construcción que lo crea.
            Debug.LogError($"[UrpMaterials] Falta un shader de URP y «{name}» se verá rosa. Revisa Project Settings > Graphics > Always Included Shaders.");
            return null;
        }

        return new Material(shader) { name = name };
    }
}
