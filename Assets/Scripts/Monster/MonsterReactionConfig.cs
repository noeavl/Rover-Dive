using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Umbrales, duraciones y efectos de las Reacciones del monstruo frente al vehículo (S5-03, GDD 16.6). Es
/// el «Monstruo_Acciones.cfg» que el GDD 16.1 coloca en <c>Nivel_1/Objetos_Activos/</c> y que
/// <see cref="MonsterConfig"/> (S5-02) dejó anunciado explícitamente para esta HU: se lee de
/// <c>StreamingAssets/Config/Monster/MonstruoAcciones.json</c> para calibrar el ritmo de las reacciones sin
/// recompilar.
/// <para>
/// <b>Solapamiento de umbrales (10–30 y 20–40).</b> Rondar e Interacción comparten el rango 20–30. Se
/// resuelve evaluando de mayor a menor umbral (Seguir → Interacción → Rondar,
/// <see cref="MonsterVehicleReactionBrain.SelectLevel"/>): a más Reacción acumulada, conducta más intensa,
/// nunca más leve.
/// </para>
/// </summary>
[Serializable]
public class MonsterReactionConfig
{
    // ------------------------------------------------------------------ Umbrales (GDD 16.6)

    public const int DefaultRoamingMinReaction = 10;
    public const int DefaultRoamingMaxReaction = 30;
    public const int DefaultInteractionMinReaction = 20;
    public const int DefaultInteractionMaxReaction = 40;
    public const int DefaultFollowingMinReaction = 40;
    public const int DefaultFollowingMaxReaction = 80;

    // ------------------------------------------------------------------ Duraciones (GDD 16.6)

    public const float DefaultRoamingDurationSeconds = 12f;
    public const float DefaultInteractionDurationSeconds = 9f;
    public const float DefaultFollowingDurationSeconds = 15f;

    // ------------------------------------------------------------------ Velocidades y deltas (GDD 16.6)

    /// <summary>Velocidad de salida del Área al terminar cualquiera de las 3 reacciones (0.5× la normal).</summary>
    public const float DefaultExitSpeedMultiplier = 0.5f;

    /// <summary>Multiplicador de la subida de Reacción mientras dura Seguir (1.5× la normal).</summary>
    public const float DefaultFollowingReactionRiseMultiplier = 1.5f;

    /// <summary>Puntos planos de Reacción al terminar Interacción (no es un porcentaje).</summary>
    public const int DefaultInteractionReactionDelta = 10;

    /// <summary>Puntos planos de Reacción al terminar Seguir (no es un porcentaje).</summary>
    public const int DefaultFollowingReactionDelta = 4;

    // ----------------------------------------- Valores que el GDD no fija y el equipo debe calibrar

    /// <summary>Distancia (m) al lado del vehículo para Rondar e Interacción.</summary>
    public const float DefaultSideStandoffMeters = 6f;

    /// <summary>Distancia (m) detrás del vehículo para Seguir («distancia considerable»).</summary>
    public const float DefaultFollowDistanceMeters = 10f;

    /// <summary>
    /// Subida pasiva de Reacción (u/s) dentro del Área del vehículo (GDD 16.6: «a un ritmo 1/2 más lento
    /// que la velocidad a la que sube la Atracción»; la unidad base de autorregulación de Atracción es
    /// 1 u/2s, GDD 16.3, así que la mitad es 0.25 u/s).
    /// </summary>
    public const float DefaultPassiveRisePerSecond = 0.25f;

    /// <summary>
    /// Bajada pasiva de Reacción (u/s) fuera del Área (GDD 16.4: 1/4 de la velocidad de subida dentro
    /// del área, es decir 0.125 u/s con los valores por defecto).
    /// </summary>
    public const float DefaultPassiveDecayPerSecond = 0.125f;

    // ---------------------------------------------------------------------------------- Campos

    [Tooltip("Identificador del objeto, solo informativo.")]
    public string objectId = "MonstruoAcciones";

    [Header("Umbrales de Reacción hacia el vehículo (GDD 16.6)")]
    [Tooltip("Reacción 1 «Rondar»: límite inferior.")]
    public int roamingMinReaction = DefaultRoamingMinReaction;

    [Tooltip("Reacción 1 «Rondar»: límite superior.")]
    public int roamingMaxReaction = DefaultRoamingMaxReaction;

    [Tooltip("Reacción 2 «Interacción»: límite inferior.")]
    public int interactionMinReaction = DefaultInteractionMinReaction;

    [Tooltip("Reacción 2 «Interacción»: límite superior.")]
    public int interactionMaxReaction = DefaultInteractionMaxReaction;

    [Tooltip("Reacción 3 «Seguir»: límite inferior.")]
    public int followingMinReaction = DefaultFollowingMinReaction;

    [Tooltip("Reacción 3 «Seguir»: límite superior.")]
    public int followingMaxReaction = DefaultFollowingMaxReaction;

    [Header("Duraciones (s)")]
    public float roamingDurationSeconds = DefaultRoamingDurationSeconds;
    public float interactionDurationSeconds = DefaultInteractionDurationSeconds;
    public float followingDurationSeconds = DefaultFollowingDurationSeconds;

    [Header("Velocidades y deltas de Reacción")]
    [Tooltip("Velocidad de salida del Área al terminar, como fracción de la velocidad normal del monstruo.")]
    public float exitSpeedMultiplier = DefaultExitSpeedMultiplier;

    [Tooltip("Multiplicador de la subida de Reacción mientras dura Seguir.")]
    public float followingReactionRiseMultiplier = DefaultFollowingReactionRiseMultiplier;

    [Tooltip("Puntos planos de Reacción que se suman al terminar Interacción.")]
    public int interactionReactionDelta = DefaultInteractionReactionDelta;

    [Tooltip("Puntos planos de Reacción que se suman al terminar Seguir.")]
    public int followingReactionDelta = DefaultFollowingReactionDelta;

    [Header("Geometría")]
    [Tooltip("Distancia (m) al lado del vehículo para Rondar e Interacción.")]
    public float sideStandoffMeters = DefaultSideStandoffMeters;

    [Tooltip("Distancia (m) detrás del vehículo para Seguir.")]
    public float followDistanceMeters = DefaultFollowDistanceMeters;

    [Header("Subida/bajada pasiva de Reacción (GDD 16.4/16.6)")]
    [Tooltip("Subida (u/s) mientras el monstruo está dentro del Área de Atracción del vehículo.")]
    public float passiveRisePerSecond = DefaultPassiveRisePerSecond;

    [Tooltip("Bajada (u/s) mientras el monstruo está fuera del Área de Atracción del vehículo.")]
    public float passiveDecayPerSecond = DefaultPassiveDecayPerSecond;

    /// <summary>Valores del GDD 16.6 para las Reacciones 1 a 3.</summary>
    public static MonsterReactionConfig CreateDefault()
    {
        return new MonsterReactionConfig();
    }

    /// <summary>
    /// Copia con los valores imposibles corregidos (umbrales invertidos, duraciones negativas, etc.).
    /// Nunca lanza.
    /// </summary>
    public MonsterReactionConfig Sanitized()
    {
        var copy = (MonsterReactionConfig)MemberwiseClone();

        copy.roamingMinReaction = NonNegativeInt(roamingMinReaction, DefaultRoamingMinReaction);
        copy.roamingMaxReaction = Mathf.Max(copy.roamingMinReaction, NonNegativeInt(roamingMaxReaction, DefaultRoamingMaxReaction));

        copy.interactionMinReaction = NonNegativeInt(interactionMinReaction, DefaultInteractionMinReaction);
        copy.interactionMaxReaction = Mathf.Max(copy.interactionMinReaction, NonNegativeInt(interactionMaxReaction, DefaultInteractionMaxReaction));

        copy.followingMinReaction = NonNegativeInt(followingMinReaction, DefaultFollowingMinReaction);
        copy.followingMaxReaction = Mathf.Max(copy.followingMinReaction, NonNegativeInt(followingMaxReaction, DefaultFollowingMaxReaction));

        copy.roamingDurationSeconds = Positive(roamingDurationSeconds, DefaultRoamingDurationSeconds);
        copy.interactionDurationSeconds = Positive(interactionDurationSeconds, DefaultInteractionDurationSeconds);
        copy.followingDurationSeconds = Positive(followingDurationSeconds, DefaultFollowingDurationSeconds);

        copy.exitSpeedMultiplier = PositiveClamped01(exitSpeedMultiplier, DefaultExitSpeedMultiplier);
        copy.followingReactionRiseMultiplier = Positive(followingReactionRiseMultiplier, DefaultFollowingReactionRiseMultiplier);

        copy.interactionReactionDelta = NonNegativeInt(interactionReactionDelta, DefaultInteractionReactionDelta);
        copy.followingReactionDelta = NonNegativeInt(followingReactionDelta, DefaultFollowingReactionDelta);

        copy.sideStandoffMeters = Positive(sideStandoffMeters, DefaultSideStandoffMeters);
        copy.followDistanceMeters = Positive(followDistanceMeters, DefaultFollowDistanceMeters);

        copy.passiveRisePerSecond = NonNegative(passiveRisePerSecond, DefaultPassiveRisePerSecond);
        copy.passiveDecayPerSecond = NonNegative(passiveDecayPerSecond, DefaultPassiveDecayPerSecond);

        if (string.IsNullOrWhiteSpace(copy.objectId))
        {
            copy.objectId = "MonstruoAcciones";
        }

        return copy;
    }

    private static float Positive(float value, float fallback)
    {
        return float.IsNaN(value) || value <= 0f ? fallback : value;
    }

    private static float NonNegative(float value, float fallback)
    {
        return float.IsNaN(value) ? fallback : Mathf.Max(0f, value);
    }

    private static float PositiveClamped01(float value, float fallback)
    {
        return float.IsNaN(value) || value <= 0f ? fallback : Mathf.Clamp01(value);
    }

    private static int NonNegativeInt(int value, int fallback)
    {
        return value < 0 ? fallback : value;
    }
}

/// <summary>
/// Carga los umbrales y efectos de las Reacciones del monstruo desde StreamingAssets, con los valores del
/// GDD si el archivo falta o está roto. Mismo trato que <see cref="MonsterConfigLoader"/>: nunca lanza, y
/// el parámetro <c>basePath</c> existe para que las pruebas EditMode apunten a un directorio temporal.
/// </summary>
public static class MonsterReactionConfigLoader
{
    private const string DefaultRelativeConfigPath = "Config/Monster";

    /// <summary>Nombre del archivo, el «Monstruo_Acciones.cfg» del GDD 16.1.</summary>
    public const string FileName = "MonstruoAcciones.json";

    /// <summary>Ruta completa al JSON; con <paramref name="basePath"/> vacío, la de StreamingAssets.</summary>
    public static string GetConfigJsonPath(string basePath = null)
    {
        return string.IsNullOrEmpty(basePath)
            ? Path.Combine(Application.streamingAssetsPath, DefaultRelativeConfigPath, FileName)
            : Path.Combine(basePath, FileName);
    }

    /// <summary>Configuración de reacciones, ya saneada. Con el archivo ausente o roto, la del GDD.</summary>
    public static MonsterReactionConfig LoadConfig(string basePath = null)
    {
        string filePath = GetConfigJsonPath(basePath);
        if (!File.Exists(filePath))
        {
            Debug.LogWarning($"[MonsterReactionConfigLoader] No se encontró '{filePath}'. Se usan los valores por defecto.");
            return MonsterReactionConfig.CreateDefault().Sanitized();
        }

        try
        {
            string json = File.ReadAllText(filePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                Debug.LogWarning($"[MonsterReactionConfigLoader] '{filePath}' está vacío. Se usan los valores por defecto.");
                return MonsterReactionConfig.CreateDefault().Sanitized();
            }

            MonsterReactionConfig config = JsonUtility.FromJson<MonsterReactionConfig>(json);
            if (config == null)
            {
                Debug.LogWarning($"[MonsterReactionConfigLoader] '{filePath}' no se pudo interpretar. Se usan los valores por defecto.");
                return MonsterReactionConfig.CreateDefault().Sanitized();
            }

            return config.Sanitized();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[MonsterReactionConfigLoader] Error al leer '{filePath}': {ex.Message}. Se usan los valores por defecto.");
            return MonsterReactionConfig.CreateDefault().Sanitized();
        }
    }

    /// <summary>Serializa y guarda la configuración de reacciones en disco.</summary>
    public static void SaveConfig(MonsterReactionConfig config, string basePath = null)
    {
        if (config == null)
        {
            Debug.LogError("[MonsterReactionConfigLoader] No se puede guardar un MonsterReactionConfig nulo.");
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
