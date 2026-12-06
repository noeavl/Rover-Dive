using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Umbrales y efectos de las dos acciones de La Roca frente al monstruo (S5-04, GDD 16.7). Es el
/// «Roca_Acciones.cfg» del GDD 16.1, leído de
/// <c>StreamingAssets/Config/Monster/RocaAcciones.json</c> para calibrarlo sin recompilar.
/// </summary>
[Serializable]
public class RockInteractionConfig
{
    public const int DefaultReleaseMinReaction = 5;
    public const int DefaultReleaseReactionDelta = 120;
    public const int DefaultDestroyMinReaction = 20;

    [Tooltip("Identificador del objeto, solo informativo.")]
    public string objectId = "RocaAcciones";

    [Header("Acción 1 «Soltar frutos»")]
    [Tooltip("Reacción mínima del monstruo hacia la roca para soltar frutos.")]
    public int releaseMinReaction = DefaultReleaseMinReaction;

    [Tooltip("Puntos planos que suma la roca al monstruo al soltar frutos.")]
    public int releaseReactionDelta = DefaultReleaseReactionDelta;

    [Header("Acción 2 «Destrucción frutos»")]
    [Tooltip("Reacción mínima del monstruo hacia la roca para destruir sus frutos. Con 0 rompería por mera presencia.")]
    public int destroyMinReaction = DefaultDestroyMinReaction;

    [Tooltip("Si la roca destructiva está habilitada (false en el perfil reducido).")]
    public bool destructiveEnabled = true;

    public static RockInteractionConfig CreateDefault()
    {
        return new RockInteractionConfig();
    }

    public RockInteractionConfig Sanitized()
    {
        var copy = (RockInteractionConfig)MemberwiseClone();
        copy.releaseMinReaction = Mathf.Max(0, releaseMinReaction);
        copy.releaseReactionDelta = Mathf.Max(0, releaseReactionDelta);
        copy.destroyMinReaction = Mathf.Max(0, destroyMinReaction);
        if (string.IsNullOrWhiteSpace(copy.objectId))
        {
            copy.objectId = "RocaAcciones";
        }

        return copy;
    }
}

/// <summary>Carga <see cref="RockInteractionConfig"/> desde StreamingAssets, sin lanzar.</summary>
public static class RockInteractionConfigLoader
{
    private const string DefaultRelativeConfigPath = "Config/Monster";

    public const string FileName = "RocaAcciones.json";

    public static string GetConfigJsonPath(string basePath = null)
    {
        return string.IsNullOrEmpty(basePath)
            ? Path.Combine(Application.streamingAssetsPath, DefaultRelativeConfigPath, FileName)
            : Path.Combine(basePath, FileName);
    }

    public static RockInteractionConfig LoadConfig(string basePath = null)
    {
        string filePath = GetConfigJsonPath(basePath);
        if (!File.Exists(filePath))
        {
            Debug.LogWarning($"[RockInteractionConfigLoader] No se encontró '{filePath}'. Se usan los valores por defecto.");
            return RockInteractionConfig.CreateDefault().Sanitized();
        }

        try
        {
            string json = File.ReadAllText(filePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                return RockInteractionConfig.CreateDefault().Sanitized();
            }

            RockInteractionConfig config = JsonUtility.FromJson<RockInteractionConfig>(json);
            return config != null ? config.Sanitized() : RockInteractionConfig.CreateDefault().Sanitized();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[RockInteractionConfigLoader] Error al leer '{filePath}': {ex.Message}.");
            return RockInteractionConfig.CreateDefault().Sanitized();
        }
    }

    public static void SaveConfig(RockInteractionConfig config, string basePath = null)
    {
        if (config == null)
        {
            return;
        }

        string filePath = GetConfigJsonPath(basePath);
        string directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(filePath, JsonUtility.ToJson(config, true));
    }
}