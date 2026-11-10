using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Utilidad para la carga y persistencia externa de archivos de configuración JSON de los sensores.
/// Permite editar los parámetros en StreamingAssets/Config/Sensors/ sin recompilar el proyecto.
/// Si un archivo no existe o contiene sintaxis corrupta, recurre limpiamente a los valores por defecto del GDD.
/// </summary>
public static class SensorConfigLoader
{
    private const string DefaultRelativeConfigPath = "Config/Sensors";

    /// <summary>
    /// Retorna la ruta completa al archivo JSON de configuración del sensor solicitado.
    /// Si basePath es nulo o vacío, utiliza la ruta estándar de StreamingAssets.
    /// </summary>
    public static string GetConfigJsonPath(SensorType type, string basePath = null)
    {
        string fileName = $"Sensor{type}.json";
        if (string.IsNullOrEmpty(basePath))
        {
            return Path.Combine(Application.streamingAssetsPath, DefaultRelativeConfigPath, fileName);
        }

        return Path.Combine(basePath, fileName);
    }

    /// <summary>
    /// Carga la configuración de un sensor desde su archivo JSON.
    /// Si el archivo no existe o contiene JSON corrupto, retorna la configuración por defecto.
    /// </summary>
    public static SensorConfig LoadConfig(SensorType type, string basePath = null)
    {
        string filePath = GetConfigJsonPath(type, basePath);

        if (!File.Exists(filePath))
        {
            Debug.LogWarning($"[SensorConfigLoader] Config file not found for {type} at '{filePath}'. Using default values.");
            return SensorConfig.CreateDefault(type);
        }

        try
        {
            string json = File.ReadAllText(filePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                Debug.LogWarning($"[SensorConfigLoader] Config file for {type} at '{filePath}' is empty. Using default values.");
                return SensorConfig.CreateDefault(type);
            }

            var config = JsonUtility.FromJson<SensorConfig>(json);
            if (config == null)
            {
                Debug.LogWarning($"[SensorConfigLoader] Deserialized config for {type} was null. Using default values.");
                return SensorConfig.CreateDefault(type);
            }

            return config;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SensorConfigLoader] Error loading config for {type} from '{filePath}': {ex.Message}. Falling back to default values.");
            return SensorConfig.CreateDefault(type);
        }
    }

    /// <summary>
    /// Serializa y guarda la configuración de un sensor en un archivo JSON en disco.
    /// </summary>
    public static void SaveConfig(SensorConfig config, string basePath = null)
    {
        if (config == null)
        {
            Debug.LogError("[SensorConfigLoader] Cannot save null SensorConfig.");
            return;
        }

        string filePath = GetConfigJsonPath(config.sensorType, basePath);
        string directory = Path.GetDirectoryName(filePath);

        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonUtility.ToJson(config, true);
        File.WriteAllText(filePath, json);
    }
}
