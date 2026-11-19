using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Reglas únicas del terreno (S4-05): qué desnivel cuenta como barranco y cómo se sondea el suelo.
/// Las comparten el filo físico del mundo (<see cref="VehicleTerrainGuard"/>) y la línea de terreno
/// firme de los sensores (<see cref="LateralTerrainScanner"/>, <see cref="RearTerrainScanner"/>):
/// lo que se dibuja es lo que mata. Se ajustan sin recompilar desde
/// <c>StreamingAssets/Config/Vehicle/Terreno.json</c> (ver <see cref="TerrainRulesLoader"/>).
/// </summary>
[Serializable]
public class TerrainRules
{
    /// <summary>Desnivel de referencia (m) que cuenta como barranco según la HU S4-05.</summary>
    public const float DefaultCliffDropThreshold = 1f;

    /// <summary>Altura (m) por defecto sobre la base del vehículo desde la que se sondea el suelo.</summary>
    public const float DefaultProbeHeight = 3f;

    /// <summary>Profundidad (m) por defecto bajo la base del vehículo que alcanza el sondeo.</summary>
    public const float DefaultProbeDepth = 30f;

    /// <summary>
    /// Holgura (m) para que un desnivel exactamente igual al umbral cuente como barranco aunque el
    /// raycast devuelva la altura con error de coma flotante.
    /// </summary>
    public const float ThresholdTolerance = 1e-3f;

    private const float MinimumCliffDropThreshold = 0.05f;

    [Tooltip("Desnivel (m) bajo la base del vehículo a partir del cual el suelo es barranco. " +
             "Igual o mayor al umbral: la caída destruye el vehículo y el sensor dibuja la orilla.")]
    public float cliffDropThreshold = DefaultCliffDropThreshold;

    [Tooltip("Altura (m) sobre la base del vehículo desde la que se sondea el suelo.")]
    public float probeHeight = DefaultProbeHeight;

    [Tooltip("Profundidad (m) bajo la base del vehículo que alcanza el sondeo. Sin suelo dentro de " +
             "esta profundidad, el punto es barranco.")]
    public float probeDepth = DefaultProbeDepth;

    /// <summary>Reglas por defecto del diseño (umbral de barranco de 1 m).</summary>
    public static TerrainRules CreateDefault()
    {
        return new TerrainRules();
    }

    /// <summary>
    /// True si un desnivel de <paramref name="drop"/> metros bajo la base del vehículo es barranco
    /// (igual o mayor al umbral).
    /// </summary>
    public bool IsCliffDrop(float drop)
    {
        return drop >= cliffDropThreshold - ThresholdTolerance;
    }

    /// <summary>
    /// Corrige valores imposibles (umbral nulo o negativo, sondeo sin alcance) para que un JSON mal
    /// editado no convierta todo el mundo en barranco ni deje de detectarlo.
    /// </summary>
    public TerrainRules Sanitized()
    {
        float threshold = float.IsNaN(cliffDropThreshold) || cliffDropThreshold < MinimumCliffDropThreshold
            ? DefaultCliffDropThreshold
            : cliffDropThreshold;

        return new TerrainRules
        {
            cliffDropThreshold = threshold,
            probeHeight = float.IsNaN(probeHeight) || probeHeight <= 0f ? DefaultProbeHeight : probeHeight,
            // El sondeo debe llegar más abajo que el umbral; si no, ningún desnivel se vería como barranco.
            probeDepth = float.IsNaN(probeDepth) || probeDepth <= threshold
                ? Mathf.Max(DefaultProbeDepth, threshold * 2f)
                : probeDepth
        };
    }
}

/// <summary>
/// Carga y comparte las <see cref="TerrainRules"/> vigentes. Se leen una vez al iniciar la partida
/// desde <c>StreamingAssets/Config/Vehicle/Terreno.json</c>; si el archivo no existe o está corrupto
/// se usan los valores por defecto, igual que <see cref="SensorConfigLoader"/>.
/// </summary>
public static class TerrainRulesLoader
{
    private const string DefaultRelativeConfigPath = "Config/Vehicle";
    private const string FileName = "Terreno.json";

    private static TerrainRules current;

    /// <summary>Reglas vigentes del terreno, compartidas por el mundo y los sensores.</summary>
    public static TerrainRules Current
    {
        get
        {
            if (current == null)
            {
                current = LoadRules();
            }

            return current;
        }
    }

    /// <summary>Ruta del JSON de reglas del terreno.</summary>
    public static string GetConfigJsonPath(string basePath = null)
    {
        if (string.IsNullOrEmpty(basePath))
        {
            return Path.Combine(Application.streamingAssetsPath, DefaultRelativeConfigPath, FileName);
        }

        return Path.Combine(basePath, FileName);
    }

    /// <summary>
    /// Lee las reglas del JSON. Si falta el archivo o no se puede leer, devuelve las reglas por defecto.
    /// </summary>
    public static TerrainRules LoadRules(string basePath = null)
    {
        string filePath = GetConfigJsonPath(basePath);
        if (!File.Exists(filePath))
        {
            Debug.LogWarning($"[TerrainRulesLoader] No se encontró '{filePath}'. Se usan las reglas por defecto.");
            return TerrainRules.CreateDefault();
        }

        try
        {
            string json = File.ReadAllText(filePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                Debug.LogWarning($"[TerrainRulesLoader] '{filePath}' está vacío. Se usan las reglas por defecto.");
                return TerrainRules.CreateDefault();
            }

            TerrainRules rules = JsonUtility.FromJson<TerrainRules>(json);
            return rules != null ? rules.Sanitized() : TerrainRules.CreateDefault();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[TerrainRulesLoader] Error al leer '{filePath}': {ex.Message}. Se usan las reglas por defecto.");
            return TerrainRules.CreateDefault();
        }
    }

    /// <summary>Vuelve a leer el JSON (p. ej. al reiniciar un nivel durante las pruebas).</summary>
    public static TerrainRules Reload(string basePath = null)
    {
        current = LoadRules(basePath);
        return current;
    }

    /// <summary>Fija reglas concretas (pruebas o calibración en caliente). Null restablece la lectura del JSON.</summary>
    public static void SetCurrent(TerrainRules rules)
    {
        current = rules != null ? rules.Sanitized() : null;
    }

    /// <summary>Guarda las reglas en el JSON para calibrarlas fuera del juego.</summary>
    public static void SaveRules(TerrainRules rules, string basePath = null)
    {
        if (rules == null)
        {
            Debug.LogError("[TerrainRulesLoader] No se pueden guardar reglas nulas.");
            return;
        }

        string filePath = GetConfigJsonPath(basePath);
        string directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(filePath, JsonUtility.ToJson(rules, true));
    }

    // Con "Enter Play Mode" sin recarga de dominio, la caché estática sobreviviría entre partidas.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        current = null;
    }
}
