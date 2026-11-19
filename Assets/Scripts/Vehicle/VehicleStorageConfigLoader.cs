using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Carga y persistencia del archivo externo de configuración de los tanques del vehículo.
/// Permite editar los parámetros en StreamingAssets/Config/Vehicle/ sin recompilar el proyecto,
/// con la misma mecánica que <see cref="SensorConfigLoader"/> usa para los sensores.
/// Si el archivo no existe o contiene sintaxis corrupta, recurre limpiamente a los valores del GDD.
/// </summary>
public static class VehicleStorageConfigLoader
{
    private const string DefaultRelativeConfigPath = "Config/Vehicle";
    private const string FileName = "VehiculoAlmacenamiento.json";

    /// <summary>
    /// Ruta completa al archivo JSON de almacenamiento. Si basePath es nulo o vacío,
    /// utiliza la ruta estándar de StreamingAssets.
    /// </summary>
    public static string GetConfigJsonPath(string basePath = null)
    {
        if (string.IsNullOrEmpty(basePath))
        {
            return Path.Combine(Application.streamingAssetsPath, DefaultRelativeConfigPath, FileName);
        }

        return Path.Combine(basePath, FileName);
    }

    /// <summary>
    /// Carga la configuración de los tanques desde su archivo JSON.
    /// Si el archivo no existe o contiene JSON corrupto, retorna la configuración por defecto.
    /// </summary>
    public static VehicleStorageConfig LoadConfig(string basePath = null)
    {
        string filePath = GetConfigJsonPath(basePath);

        if (!File.Exists(filePath))
        {
            Debug.LogWarning($"[VehicleStorageConfigLoader] Config file not found at '{filePath}'. Using default values.");
            return VehicleStorageConfig.CreateDefault();
        }

        try
        {
            string json = File.ReadAllText(filePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                Debug.LogWarning($"[VehicleStorageConfigLoader] Config file at '{filePath}' is empty. Using default values.");
                return VehicleStorageConfig.CreateDefault();
            }

            var config = JsonUtility.FromJson<VehicleStorageConfig>(json);
            if (config == null)
            {
                Debug.LogWarning("[VehicleStorageConfigLoader] Deserialized config was null. Using default values.");
                return VehicleStorageConfig.CreateDefault();
            }

            return config;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[VehicleStorageConfigLoader] Error loading config from '{filePath}': {ex.Message}. Falling back to default values.");
            return VehicleStorageConfig.CreateDefault();
        }
    }

    /// <summary>Serializa y guarda la configuración de los tanques en disco.</summary>
    public static void SaveConfig(VehicleStorageConfig config, string basePath = null)
    {
        if (config == null)
        {
            Debug.LogError("[VehicleStorageConfigLoader] Cannot save null VehicleStorageConfig.");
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
