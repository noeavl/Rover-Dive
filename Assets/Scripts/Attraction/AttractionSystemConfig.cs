using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Parámetros globales del contrato de Atracción y Reacción (S5-01, GDD 16.3 y 16.4), compartidos por
/// todos los objetos con Atracción (vehículo, La Roca) y todos los Interesados (monstruo). Se leen de
/// <c>StreamingAssets/Config/Attraction/SistemaAtraccion.json</c> al entrar en Play, así que el equipo
/// los calibra sin recompilar (Escenario 8). Lo propio de cada objeto (máximo, Área, turnos) sigue en
/// <see cref="AttractionConfig"/>.
/// </summary>
[Serializable]
public class AttractionSystemConfig
{
    /// <summary>Nombre del JSON (sin extensión) dentro de <c>Config/Attraction</c>.</summary>
    public const string FileName = "SistemaAtraccion";

    [Header("Cantidad de Atracción (GDD 16.3)")]
    [Tooltip("Mínimo absoluto de la Cantidad de Atracción: nunca baja de aquí (GDD: 1).")]
    public int minAttraction = 1;

    [Tooltip("Máximo absoluto de la Cantidad de Atracción: nunca se supera (GDD: 100).")]
    public int maxAttraction = 100;

    [Tooltip("Cada cuántos segundos la cantidad se acerca a su máximo propio (autorregulación, GDD: 2 s).")]
    public float regulationIntervalSeconds = 2f;

    [Tooltip("Unidades por paso de autorregulación (GDD: 1).")]
    public int regulationStep = 1;

    [Tooltip("Cada cuántos segundos baja la cantidad mientras hay un Interesado dentro del Área (drenaje).")]
    public float drainIntervalSeconds = 2f;

    [Tooltip("Unidades por paso de drenaje.")]
    public int drainStep = 1;

    [Header("Reacción (GDD 16.4)")]
    [Tooltip("Mínimo de la Reacción de un Interesado hacia un objeto (GDD: 0).")]
    public float minReaction = 0f;

    [Tooltip("Máximo de la Reacción de un Interesado hacia un objeto (GDD: 200).")]
    public float maxReaction = 200f;

    [Tooltip("Reacción con la que un Interesado empieza hacia un objeto que todavía no conoce.")]
    public float initialReaction = 0f;

    [Tooltip("Fracción de la velocidad de drenaje de Atracción a la que decae la Reacción fuera del Área (GDD: 1/4).")]
    public float reactionDecayFactor = 0.25f;

    private static AttractionSystemConfig current;

    /// <summary>
    /// Configuración vigente. Se carga del JSON la primera vez que se pide en cada sesión de Play; las
    /// pruebas pueden asignar una propia (y <c>null</c> para volver a leer el JSON).
    /// </summary>
    public static AttractionSystemConfig Current
    {
        get => current ??= AttractionSystemConfigLoader.LoadConfig();
        set => current = value?.Sanitized();
    }

    /// <summary>Velocidad del drenaje de Atracción, en unidades por segundo (GDD: 1 u / 2 s = 0.5 u/s).</summary>
    public float DrainUnitsPerSecond => drainStep / drainIntervalSeconds;

    /// <summary>Velocidad del decaimiento de Reacción fuera del Área (GDD: 1/4 del drenaje = 0.125 u/s).</summary>
    public float ReactionDecayPerSecond => DrainUnitsPerSecond * reactionDecayFactor;

    /// <summary>Valores literales del GDD 16.3 y 16.4.</summary>
    public static AttractionSystemConfig CreateDefault()
    {
        return new AttractionSystemConfig();
    }

    /// <summary>Recorta <paramref name="amount"/> al rango absoluto de la Cantidad de Atracción.</summary>
    public int ClampAttraction(int amount)
    {
        return Mathf.Clamp(amount, minAttraction, maxAttraction);
    }

    /// <summary>Recorta <paramref name="reaction"/> al rango de la Reacción.</summary>
    public float ClampReaction(float reaction)
    {
        return Mathf.Clamp(reaction, minReaction, maxReaction);
    }

    /// <summary>Copia con los valores fuera de rango corregidos.</summary>
    public AttractionSystemConfig Sanitized()
    {
        var copy = (AttractionSystemConfig)MemberwiseClone();
        copy.minAttraction = Mathf.Max(0, minAttraction);
        copy.maxAttraction = Mathf.Max(copy.minAttraction, maxAttraction);
        copy.regulationIntervalSeconds = regulationIntervalSeconds > 0f ? regulationIntervalSeconds : 2f;
        copy.regulationStep = Mathf.Max(1, regulationStep);
        copy.drainIntervalSeconds = drainIntervalSeconds > 0f ? drainIntervalSeconds : 2f;
        copy.drainStep = Mathf.Max(1, drainStep);
        copy.minReaction = Mathf.Max(0f, minReaction);
        copy.maxReaction = Mathf.Max(copy.minReaction, maxReaction);
        copy.initialReaction = Mathf.Clamp(initialReaction, copy.minReaction, copy.maxReaction);
        copy.reactionDecayFactor = Mathf.Max(0f, reactionDecayFactor);
        return copy;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        // Cada Play vuelve a leer el JSON: se calibra entre corridas sin recompilar.
        current = null;
    }
}

/// <summary>Carga <see cref="AttractionSystemConfig"/> desde StreamingAssets, con los valores del GDD si falta.</summary>
public static class AttractionSystemConfigLoader
{
    private const string DefaultRelativeConfigPath = "Config/Attraction";

    public static string GetConfigJsonPath(string basePath = null)
    {
        string fileName = AttractionSystemConfig.FileName + ".json";
        return string.IsNullOrEmpty(basePath)
            ? Path.Combine(Application.streamingAssetsPath, DefaultRelativeConfigPath, fileName)
            : Path.Combine(basePath, fileName);
    }

    public static AttractionSystemConfig LoadConfig(string basePath = null)
    {
        string filePath = GetConfigJsonPath(basePath);
        if (!File.Exists(filePath))
        {
            Debug.LogWarning($"[AttractionSystemConfigLoader] No se encontró '{filePath}'. Se usan los valores del GDD.");
            return AttractionSystemConfig.CreateDefault().Sanitized();
        }

        try
        {
            AttractionSystemConfig config = JsonUtility.FromJson<AttractionSystemConfig>(File.ReadAllText(filePath));
            return (config ?? AttractionSystemConfig.CreateDefault()).Sanitized();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[AttractionSystemConfigLoader] Error al leer '{filePath}': {ex.Message}. Se usan los valores del GDD.");
            return AttractionSystemConfig.CreateDefault().Sanitized();
        }
    }

    public static void SaveConfig(AttractionSystemConfig config, string basePath = null)
    {
        string filePath = GetConfigJsonPath(basePath);
        string directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(filePath, JsonUtility.ToJson(config, true));
    }
}
