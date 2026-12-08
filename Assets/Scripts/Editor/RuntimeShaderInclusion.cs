using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Deja en el build los shaders a los que solo se llega por <see cref="Shader.Find"/>.
/// <para>
/// Un shader que ningún material del build referencia se descarta al compilar: dentro del Editor
/// <see cref="Shader.Find"/> siempre lo encuentra, así que el defecto únicamente se ve en el
/// ejecutable —el material sale rosa, o <c>new Material(shader)</c> lanza
/// <c>ArgumentNullException</c> y tumba lo que se estaba construyendo—. El ancla es un material en
/// <c>Assets/Resources/RuntimeShaders</c>: lo que está en Resources entra siempre al build y arrastra
/// su shader con las variantes justas.
/// </para>
/// <para>
/// Esto NO va en «Project Settings &gt; Graphics &gt; Always Included Shaders»: esa lista compila
/// TODAS las variantes del shader, y un shader de URP con sus ~19 keywords son cientos de miles de
/// variantes (el compilador las enumera una por una y el build no termina). Los shaders de URP nunca
/// deben ir ahí.
/// </para>
/// </summary>
public class RuntimeShaderInclusion : IPreprocessBuildWithReport
{
    private const string AnchorDirectory = "Assets/Resources/RuntimeShaders";

    /// <summary>Shaders a los que el código llega por nombre y que ningún material del build referencia.</summary>
    private static readonly Anchor[] Anchors =
    {
        new Anchor("M_UrpUnlit", UrpMaterials.UnlitShaderName),
        new Anchor("M_OutlineOnly", "RoverDive/OutlineOnly")
    };

    /// <summary>Se ejecuta antes de cada build: avisa si a algún shader de runtime le falta el ancla.</summary>
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        Validate();
    }

    /// <summary>Crea el ancla que falte. Se corre a mano al agregar un shader de tiempo de ejecución.</summary>
    [MenuItem("Tools/Rover-Dive/Create Runtime Shader Anchors")]
    public static void Create()
    {
        if (!AssetDatabase.IsValidFolder(AnchorDirectory))
        {
            AssetDatabase.CreateFolder("Assets/Resources", "RuntimeShaders");
        }

        foreach (Anchor anchor in Anchors)
        {
            string path = AnchorDirectory + "/" + anchor.AssetName + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
            {
                continue;
            }

            Shader shader = Shader.Find(anchor.ShaderName);
            if (shader == null)
            {
                Debug.LogError($"[RuntimeShaderInclusion] No existe el shader «{anchor.ShaderName}»: revisa su nombre en el código.");
                continue;
            }

            var material = new Material(shader) { name = anchor.AssetName };
            AssetDatabase.CreateAsset(material, path);
            Debug.Log($"[RuntimeShaderInclusion] Ancla creada: {path} → {anchor.ShaderName}.");
        }

        AssetDatabase.SaveAssets();
    }

    /// <summary>Comprueba, sin tocar nada, que cada shader de runtime tenga su ancla en Resources.</summary>
    [MenuItem("Tools/Rover-Dive/Validate Runtime Shaders")]
    public static void Validate()
    {
        var missing = new List<string>();
        foreach (Anchor anchor in Anchors)
        {
            Shader shader = Shader.Find(anchor.ShaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(AnchorDirectory + "/" + anchor.AssetName + ".mat");
            if (shader == null)
            {
                missing.Add($"{anchor.ShaderName}: no existe el shader");
            }
            else if (material == null || material.shader != shader)
            {
                missing.Add($"{anchor.ShaderName}: falta el ancla {AnchorDirectory}/{anchor.AssetName}.mat");
            }
        }

        if (missing.Count > 0)
        {
            Debug.LogError("[RuntimeShaderInclusion] Shaders de tiempo de ejecución sin ancla (en el build saldrían rosas): "
                           + string.Join("; ", missing) + ". Corre Tools/Rover-Dive/Create Runtime Shader Anchors.");
        }
        else
        {
            Debug.Log("[RuntimeShaderInclusion] Los shaders de tiempo de ejecución tienen su ancla en Resources.");
        }
    }

    /// <summary>Material que retiene un shader en el build.</summary>
    private readonly struct Anchor
    {
        public readonly string AssetName;
        public readonly string ShaderName;

        public Anchor(string assetName, string shaderName)
        {
            AssetName = assetName;
            ShaderName = shaderName;
        }
    }
}
