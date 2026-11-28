using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Parámetros de un objeto con Atracción (Sistema de Atracción, GDD 16.3; La Roca, GDD 16.7). Se leen
/// de <c>StreamingAssets/Config/Attraction/&lt;id&gt;.json</c> para ajustarlos sin recompilar
/// (S4-07, regla 4).
/// </summary>
[Serializable]
public class AttractionConfig
{
    /// <summary>Mínimo absoluto de la Cantidad de Atracción (GDD 16.3). El valor vigente es <see cref="AttractionSystemConfig.minAttraction"/>.</summary>
    public const int MinAmount = 1;

    /// <summary>Máximo absoluto de la Cantidad de Atracción (GDD 16.3). El valor vigente es <see cref="AttractionSystemConfig.maxAttraction"/>.</summary>
    public const int MaxAmount = 100;

    public const string LaRocaId = "LaRoca";

    /// <summary>Id del JSON del vehículo (S5-01): máximo 30 base, Marcha 3 = 72 y Área circular de 20 m.</summary>
    public const string VehicleId = "Vehiculo";

    [Tooltip("Identificador del objeto (nombre del JSON).")]
    public string objectId = LaRocaId;

    [Header("Cantidad de Atracción")]
    [Tooltip("Máximo propio base del objeto (1–100).")]
    public int maxAttraction = 24;

    [Tooltip("Cantidad con la que empieza el objeto (1–100).")]
    public int initialAttraction = 24;

    [Tooltip("Máximo propio según la Marcha del vehículo (S5-01). Las Marchas que no aparecen usan maxAttraction. " +
             "El ritmo de autorregulación y el drenaje son globales: SistemaAtraccion.json.")]
    public GearMaxAttraction[] gearMaxAttraction = new GearMaxAttraction[0];

    [Header("Área de Atracción")]
    [Tooltip("Geometría del área. Por ahora solo «Circle».")]
    public string areaShape = "Circle";

    [Tooltip("Radio (m) del área circular.")]
    public float areaRadius = 120f;

    [Header("Turnos (GDD 16.7)")]
    [Tooltip("Si el objeto cambia su máximo por turnos (La Roca: sí).")]
    public bool turnsEnabled = true;

    [Tooltip("Duración mínima (s) de un turno.")]
    public float turnMinSeconds = 9f;

    [Tooltip("Duración máxima (s) de un turno.")]
    public float turnMaxSeconds = 13f;

    [Tooltip("Unidades que el máximo vigente sube o baja (al azar) al terminar cada turno (GDD: 10).")]
    public int maxVariation = 10;

    [Tooltip("Aumento (%) de la velocidad de generación mientras alcanza un máximo recién modificado (+300 % = 4×).")]
    public float generationBoostPercentage = 300f;

    [Tooltip("Cada cuántos segundos la cantidad se acerca 1 unidad a su máximo actual (autorregulación).")]
    public float regulationIntervalSeconds = 2f;

    [Tooltip("Unidades que se acercan al máximo en cada paso de autorregulación.")]
    public int regulationStep = 1;

    [Tooltip("Unidades por segundo que baja la Atracción mientras un Interesado atiende el Área (GDD 16.3: hasta 1).")]
    public float drainPerSecond = 0.5f;

    /// <summary>Valores del GDD 16.7 para La Roca: máximo 24, +10 o −10 por turno de 9–13 s, +300 %, círculo de 120 m.</summary>
    public static AttractionConfig CreateLaRocaDefault()
    {
        return new AttractionConfig();
    }

    /// <summary>Valores por defecto para <paramref name="objectId"/>.</summary>
    public static AttractionConfig CreateDefault(string objectId)
    {
        AttractionConfig config = CreateLaRocaDefault();
        config.objectId = objectId;
        return config;
    }

    /// <summary>Copia con los valores fuera de rango corregidos.</summary>
    public AttractionConfig Sanitized()
    {
        var copy = (AttractionConfig)MemberwiseClone();
        copy.maxAttraction = Mathf.Clamp(maxAttraction, MinAmount, MaxAmount);
        copy.initialAttraction = Mathf.Clamp(initialAttraction, MinAmount, MaxAmount);
        copy.gearMaxAttraction = SanitizeGearMax(gearMaxAttraction);
        copy.areaRadius = Mathf.Max(0f, areaRadius);
        copy.turnMinSeconds = Mathf.Max(0.1f, turnMinSeconds);
        copy.turnMaxSeconds = Mathf.Max(copy.turnMinSeconds, turnMaxSeconds);
        copy.maxVariation = Mathf.Max(0, maxVariation);
        copy.generationBoostPercentage = Mathf.Max(0f, generationBoostPercentage);
        copy.regulationIntervalSeconds = regulationIntervalSeconds > 0f ? regulationIntervalSeconds : 2f;
        copy.regulationStep = Mathf.Max(1, regulationStep);
        copy.drainPerSecond = NonNegative(drainPerSecond, 0.5f);
        return copy;
    }

    /// <summary>
    /// Máximo propio para la Marcha <paramref name="gearName"/> (nombre de <see cref="Marcha"/>, p. ej. «Tres»);
    /// <see cref="maxAttraction"/> si la Marcha no tiene un máximo propio configurado.
    /// </summary>
    public int MaxForGear(string gearName)
    {
        if (gearMaxAttraction != null)
        {
            foreach (GearMaxAttraction entry in gearMaxAttraction)
            {
                if (entry != null && string.Equals(entry.gear, gearName, StringComparison.OrdinalIgnoreCase))
                {
                    return entry.max;
                }
            }
        }

        return maxAttraction;
    }

    private static GearMaxAttraction[] SanitizeGearMax(GearMaxAttraction[] entries)
    {
        if (entries == null)
        {
            return new GearMaxAttraction[0];
        }

        var copy = new GearMaxAttraction[entries.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            GearMaxAttraction entry = entries[i];
            copy[i] = entry == null
                ? null
                : new GearMaxAttraction { gear = entry.gear, max = Mathf.Clamp(entry.max, MinAmount, MaxAmount) };
        }

        return copy;
    }

    private static float NonNegative(float value, float fallback)
    {
        return float.IsNaN(value) ? fallback : Mathf.Max(0f, value);
    }
}

/// <summary>Máximo propio de Atracción para una Marcha concreta del vehículo (GDD: Marcha 3 = 72).</summary>
[Serializable]
public class GearMaxAttraction
{
    [Tooltip("Nombre de la Marcha: N, Reversa, Uno, Dos o Tres.")]
    public string gear;

    [Tooltip("Máximo propio de Atracción con esa Marcha (1–100).")]
    public int max;
}

/// <summary>Carga los <see cref="AttractionConfig"/> desde StreamingAssets, con valores por defecto si faltan.</summary>
public static class AttractionConfigLoader
{
    private const string DefaultRelativeConfigPath = "Config/Attraction";

    public static string GetConfigJsonPath(string objectId, string basePath = null)
    {
        string fileName = objectId + ".json";
        return string.IsNullOrEmpty(basePath)
            ? Path.Combine(Application.streamingAssetsPath, DefaultRelativeConfigPath, fileName)
            : Path.Combine(basePath, fileName);
    }

    public static AttractionConfig LoadConfig(string objectId, string basePath = null)
    {
        string filePath = GetConfigJsonPath(objectId, basePath);
        if (!File.Exists(filePath))
        {
            Debug.LogWarning($"[AttractionConfigLoader] No se encontró '{filePath}'. Se usan los valores por defecto.");
            return AttractionConfig.CreateDefault(objectId).Sanitized();
        }

        try
        {
            AttractionConfig config = JsonUtility.FromJson<AttractionConfig>(File.ReadAllText(filePath));
            if (config == null)
            {
                return AttractionConfig.CreateDefault(objectId).Sanitized();
            }

            config.objectId = objectId;
            return config.Sanitized();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[AttractionConfigLoader] Error al leer '{filePath}': {ex.Message}. Se usan los valores por defecto.");
            return AttractionConfig.CreateDefault(objectId).Sanitized();
        }
    }

    public static void SaveConfig(AttractionConfig config, string basePath = null)
    {
        string filePath = GetConfigJsonPath(config.objectId, basePath);
        string directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(filePath, JsonUtility.ToJson(config, true));
    }
}
