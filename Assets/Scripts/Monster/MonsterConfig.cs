using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Conductas sistémicas del monstruo (S5-02, GDD 16.6). Es el «Monstruo_Conductas.cfg» que el GDD 16.1
/// coloca en <c>Nivel_1/Objetos_Activos/</c>, traducido a la convención del proyecto: se lee de
/// <c>StreamingAssets/Config/Monster/MonstruoConductas.json</c> para calibrar el ritmo del monstruo sin
/// recompilar (HU S5-02, Escenario 7). Los umbrales y efectos de sus 5 acciones frente al vehículo
/// («Monstruo_Acciones.cfg») no viven aquí: llegan con S5-03 y S5-04 en su propio archivo.
/// <para>
/// <b>Sobre los «50 Newtons» del GDD.</b> Una fuerza por sí sola no define ninguna velocidad. El propio
/// GDD usa la unidad con libertad (la marcha 2 del vehículo es «50 Newtons por segundo» y
/// <see cref="VehicleMovementSettings"/> la convirtió en 5 m/s, dejando <c>baseForce = 50</c> como dato de
/// compatibilidad). Aquí los 50 N se conservan y se usan de verdad, pero a través de los dos valores que
/// les dan sentido: la masa, que convierte la fuerza en <see cref="Acceleration"/>, y la amortiguación,
/// que la convierte en <see cref="TerminalSpeed"/>. Así el monstruo acelera exactamente como lo haría un
/// <c>AddForce</c> de 50 N y además puede frenar para quedarse en el rango intermedio del Área, que es lo
/// que pide el Escenario 5 y lo que un empuje sin control de llegada nunca conseguiría (a 5 m/s con esta
/// amortiguación, soltar la fuerza son 25 m de deriva).
/// </para>
/// </summary>
[Serializable]
public class MonsterConfig
{
    // ------------------------------------------------------------------ Valores del GDD 16.6

    /// <summary>Espera mínima (s) de un «Turno» (GDD 16.6: «mayor a 7 segundos»).</summary>
    public const float DefaultTurnMinSeconds = 7f;

    /// <summary>Espera máxima (s) de un «Turno» (GDD 16.6: «menor a 10 segundos»).</summary>
    public const float DefaultTurnMaxSeconds = 10f;

    /// <summary>Probabilidad (%) de elegir el comportamiento aleatorio (GDD 16.6: decisión 30/70).</summary>
    public const float DefaultWanderPercentage = 30f;

    /// <summary>
    /// Factor de reducción de probabilidad por cada posición de la jerarquía de Atracción
    /// (GDD 16.6: cada posición tiene «la mitad de probabilidad» que la anterior).
    /// </summary>
    public const float DefaultTargetHalvingFactor = 0.5f;

    /// <summary>Fuerza (N) que mueve al monstruo en el plano x/z (GDD 16.6: 50 Newtons).</summary>
    public const float DefaultPushForceNewtons = 50f;

    // ----------------------------------------- Valores que el GDD no fija y el equipo debe calibrar

    /// <summary>Masa (kg) del monstruo: con la fuerza da la aceleración.</summary>
    public const float DefaultMassKg = 50f;

    /// <summary>Amortiguación lineal: con la fuerza y la masa da la velocidad punta.</summary>
    public const float DefaultLinearDamping = 0.2f;

    /// <summary>Tope (m) de lo que el monstruo avanza en un solo turno.</summary>
    public const float DefaultMaxStepMeters = 40f;

    /// <summary>Distancia mínima (m) del desplazamiento del comportamiento aleatorio.</summary>
    public const float DefaultWanderStepMinMeters = 15f;

    /// <summary>Distancia máxima (m) del desplazamiento del comportamiento aleatorio.</summary>
    public const float DefaultWanderStepMaxMeters = 40f;

    /// <summary>Borde interior del «rango intermedio» del Área, como fracción de su radio base.</summary>
    public const float DefaultAreaBandMinFraction = 0.35f;

    /// <summary>Borde exterior del «rango intermedio» del Área, como fracción de su radio base.</summary>
    public const float DefaultAreaBandMaxFraction = 0.65f;

    /// <summary>
    /// Separación mínima absoluta (m) al objeto, por si su Área es tan pequeña que el 35 % de su radio
    /// dejaría al monstruo encima del objeto («ni encima del objeto», GDD 16.6).
    /// </summary>
    public const float DefaultMinStandoffMeters = 8f;

    /// <summary>
    /// Margen (m) por fuera del Área en el que se detiene el monstruo cuando el tope del turno no le
    /// alcanza para llegar a la banda: nunca se queda pegado al borde del Área.
    /// </summary>
    public const float DefaultAreaBorderMarginMeters = 10f;

    /// <summary>Distancia (m) a la que se da por llegado el desplazamiento.</summary>
    public const float DefaultArrivalToleranceMeters = 0.5f;

    /// <summary>Margen (m) hacia dentro del borde del mapa en el que el monstruo ya no entra.</summary>
    public const float DefaultEdgeMarginMeters = 6f;

    /// <summary>
    /// Seguro (s): duración máxima de un desplazamiento. Sin él, un desplazamiento que no avanza dejaría
    /// el ciclo de turnos colgado para siempre.
    /// </summary>
    public const float DefaultMaxDisplacementSeconds = 20f;

    /// <summary>Separación (m) entre el origen del monstruo y el suelo que pisa.</summary>
    public const float DefaultGroundOffsetMeters = 0f;

    // ---------------------------------------------------------------------------------- Campos

    [Tooltip("Identificador del objeto, solo informativo.")]
    public string objectId = "Monstruo";

    [Header("Ciclo de «Turno» (GDD 16.6)")]
    [Tooltip("Espera mínima (s) antes de un desplazamiento.")]
    public float turnMinSeconds = DefaultTurnMinSeconds;

    [Tooltip("Espera máxima (s) antes de un desplazamiento.")]
    public float turnMaxSeconds = DefaultTurnMaxSeconds;

    [Tooltip("Seguro (s): duración máxima de un desplazamiento antes de darlo por terminado.")]
    public float maxDisplacementSeconds = DefaultMaxDisplacementSeconds;

    [Header("Decisión 30/70 y selección del objetivo (GDD 16.6)")]
    [Tooltip("Probabilidad (%) de vagar sin objetivo. El resto ejecuta la «Acción determinada».")]
    public float wanderPercentage = DefaultWanderPercentage;

    [Tooltip("Cuánto se reduce la probabilidad por cada posición de la jerarquía (0.5 = la mitad).")]
    public float targetHalvingFactor = DefaultTargetHalvingFactor;

    [Header("Desplazamiento físico (GDD 16.6)")]
    [Tooltip("Fuerza (N) que mueve al monstruo. Con la masa da la aceleración; con la amortiguación, la velocidad punta.")]
    public float pushForceNewtons = DefaultPushForceNewtons;

    [Tooltip("Masa (kg) del monstruo.")]
    public float massKg = DefaultMassKg;

    [Tooltip("Amortiguación lineal del Rigidbody.")]
    public float linearDamping = DefaultLinearDamping;

    [Tooltip("Tope (m) de lo que avanza en un solo turno.")]
    public float maxStepMeters = DefaultMaxStepMeters;

    [Tooltip("Distancia (m) a la que se da por llegado el desplazamiento.")]
    public float arrivalToleranceMeters = DefaultArrivalToleranceMeters;

    [Tooltip("Separación (m) entre el origen del monstruo y el suelo.")]
    public float groundOffsetMeters = DefaultGroundOffsetMeters;

    [Tooltip("Margen (m) hacia dentro del borde del mapa en el que el monstruo ya no entra.")]
    public float edgeMarginMeters = DefaultEdgeMarginMeters;

    [Header("Comportamiento aleatorio")]
    [Tooltip("Distancia mínima (m) de un desplazamiento sin objetivo.")]
    public float wanderStepMinMeters = DefaultWanderStepMinMeters;

    [Tooltip("Distancia máxima (m) de un desplazamiento sin objetivo.")]
    public float wanderStepMaxMeters = DefaultWanderStepMaxMeters;

    [Header("Rango intermedio dentro del Área de Atracción")]
    [Tooltip("Borde interior de la banda, como fracción del radio base del Área (0.35 = al 35 % del radio).")]
    public float areaBandMinFraction = DefaultAreaBandMinFraction;

    [Tooltip("Borde exterior de la banda, como fracción del radio base del Área.")]
    public float areaBandMaxFraction = DefaultAreaBandMaxFraction;

    [Tooltip("Separación mínima absoluta (m) al objeto, para Áreas pequeñas.")]
    public float minStandoffMeters = DefaultMinStandoffMeters;

    [Tooltip("Margen (m) por fuera del Área donde se detiene si el turno no le alcanza para llegar a la banda.")]
    public float areaBorderMarginMeters = DefaultAreaBorderMarginMeters;

    // ------------------------------------------------------------------------ Valores derivados

    /// <summary>
    /// Probabilidad (%) de ejecutar la «Acción determinada»: el 70 % del GDD, calculado en un solo sitio
    /// para que al cambiar el 30 % del JSON no haya que tocar nada más.
    /// </summary>
    public float DeterminedPercentage => 100f - wanderPercentage;

    /// <summary>
    /// Aceleración (m/s²) del monstruo: <c>F / m</c>, los mismos 50 N del GDD sobre su masa. Con los
    /// valores por defecto, 1 m/s². Se usa también para frenar, así que el empuje es simétrico.
    /// </summary>
    public float Acceleration => massKg > 0f ? pushForceNewtons / massKg : 0f;

    /// <summary>
    /// Velocidad punta (m/s) a la que el empuje acaba llevando al monstruo: <c>F / (m · d)</c>. Con los
    /// valores por defecto son 5 m/s, la misma velocidad base del vehículo en marcha 2: el monstruo no es
    /// más rápido que el jugador, es impredecible.
    /// </summary>
    public float TerminalSpeed => massKg > 0f && linearDamping > 0f
        ? pushForceNewtons / (massKg * linearDamping)
        : 0f;

    /// <summary>Valores del GDD 16.6: turno de 7–10 s, 30/70, factor 0.5 y 50 N.</summary>
    public static MonsterConfig CreateDefault()
    {
        return new MonsterConfig();
    }

    /// <summary>
    /// Copia con los valores imposibles corregidos, para que un JSON mal editado no deje al monstruo
    /// quieto, con un turno infinito ni con la jerarquía invertida. Nunca lanza.
    /// </summary>
    public MonsterConfig Sanitized()
    {
        var copy = (MonsterConfig)MemberwiseClone();

        copy.turnMinSeconds = Positive(turnMinSeconds, DefaultTurnMinSeconds);
        copy.turnMaxSeconds = Mathf.Max(copy.turnMinSeconds, Positive(turnMaxSeconds, DefaultTurnMaxSeconds));
        copy.maxDisplacementSeconds = Positive(maxDisplacementSeconds, DefaultMaxDisplacementSeconds);

        copy.wanderPercentage = float.IsNaN(wanderPercentage)
            ? DefaultWanderPercentage
            : Mathf.Clamp(wanderPercentage, 0f, 100f);

        // Un factor mayor que 1 invertiría la jerarquía del GDD; 0 dejaría solo al primero.
        copy.targetHalvingFactor = float.IsNaN(targetHalvingFactor)
            ? DefaultTargetHalvingFactor
            : Mathf.Clamp(targetHalvingFactor, 0.01f, 1f);

        copy.pushForceNewtons = Positive(pushForceNewtons, DefaultPushForceNewtons);
        copy.massKg = Positive(massKg, DefaultMassKg);
        copy.linearDamping = Positive(linearDamping, DefaultLinearDamping);
        copy.maxStepMeters = Positive(maxStepMeters, DefaultMaxStepMeters);
        copy.arrivalToleranceMeters = Positive(arrivalToleranceMeters, DefaultArrivalToleranceMeters);
        copy.groundOffsetMeters = NonNegative(groundOffsetMeters, DefaultGroundOffsetMeters);
        copy.edgeMarginMeters = NonNegative(edgeMarginMeters, DefaultEdgeMarginMeters);
        copy.minStandoffMeters = NonNegative(minStandoffMeters, DefaultMinStandoffMeters);
        copy.areaBorderMarginMeters = NonNegative(areaBorderMarginMeters, DefaultAreaBorderMarginMeters);

        copy.wanderStepMinMeters = NonNegative(wanderStepMinMeters, DefaultWanderStepMinMeters);
        copy.wanderStepMaxMeters = Mathf.Max(
            copy.wanderStepMinMeters,
            NonNegative(wanderStepMaxMeters, DefaultWanderStepMaxMeters));

        copy.areaBandMinFraction = float.IsNaN(areaBandMinFraction)
            ? DefaultAreaBandMinFraction
            : Mathf.Clamp01(areaBandMinFraction);
        copy.areaBandMaxFraction = Mathf.Clamp(
            float.IsNaN(areaBandMaxFraction) ? DefaultAreaBandMaxFraction : areaBandMaxFraction,
            copy.areaBandMinFraction,
            1f);

        if (string.IsNullOrWhiteSpace(copy.objectId))
        {
            copy.objectId = "Monstruo";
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
}

/// <summary>
/// Carga las conductas del monstruo desde StreamingAssets, con los valores del GDD si el archivo falta o
/// está roto. Mismo trato que <see cref="AttractionConfigLoader"/>: nunca lanza, y el parámetro
/// <c>basePath</c> existe para que las pruebas EditMode apunten a un directorio temporal.
/// </summary>
public static class MonsterConfigLoader
{
    private const string DefaultRelativeConfigPath = "Config/Monster";

    /// <summary>Nombre del archivo, el «Monstruo_Conductas.cfg» del GDD 16.1.</summary>
    public const string FileName = "MonstruoConductas.json";

    /// <summary>Ruta completa al JSON; con <paramref name="basePath"/> vacío, la de StreamingAssets.</summary>
    public static string GetConfigJsonPath(string basePath = null)
    {
        return string.IsNullOrEmpty(basePath)
            ? Path.Combine(Application.streamingAssetsPath, DefaultRelativeConfigPath, FileName)
            : Path.Combine(basePath, FileName);
    }

    /// <summary>Conductas del monstruo, ya saneadas. Con el archivo ausente o roto, las del GDD.</summary>
    public static MonsterConfig LoadConfig(string basePath = null)
    {
        string filePath = GetConfigJsonPath(basePath);
        if (!File.Exists(filePath))
        {
            Debug.LogWarning($"[MonsterConfigLoader] No se encontró '{filePath}'. Se usan los valores por defecto.");
            return MonsterConfig.CreateDefault().Sanitized();
        }

        try
        {
            string json = File.ReadAllText(filePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                Debug.LogWarning($"[MonsterConfigLoader] '{filePath}' está vacío. Se usan los valores por defecto.");
                return MonsterConfig.CreateDefault().Sanitized();
            }

            MonsterConfig config = JsonUtility.FromJson<MonsterConfig>(json);
            if (config == null)
            {
                Debug.LogWarning($"[MonsterConfigLoader] '{filePath}' no se pudo interpretar. Se usan los valores por defecto.");
                return MonsterConfig.CreateDefault().Sanitized();
            }

            return config.Sanitized();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[MonsterConfigLoader] Error al leer '{filePath}': {ex.Message}. Se usan los valores por defecto.");
            return MonsterConfig.CreateDefault().Sanitized();
        }
    }

    /// <summary>Serializa y guarda las conductas en disco.</summary>
    public static void SaveConfig(MonsterConfig config, string basePath = null)
    {
        if (config == null)
        {
            Debug.LogError("[MonsterConfigLoader] No se puede guardar un MonsterConfig nulo.");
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
