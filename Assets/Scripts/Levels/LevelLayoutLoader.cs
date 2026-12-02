using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Carga la configuración del mapa de un nivel desde JSON en StreamingAssets.
/// Sigue el patrón de <see cref="TerrainRulesLoader"/> / <see cref="SensorConfigLoader"/>.
/// Un nivel roto debe fallar (excepción), no caer a un mapa por defecto.
/// </summary>
public static class LevelLayoutLoader
{
    private const string DefaultRelativeConfigPath = "Config/Levels";
    private const string TutorialFileName = "Mision1_Tutorial.json";
    private const string Mision2FileName = "Mision2_Plano.json";

    /// <summary>
    /// Retorna la ruta completa al archivo JSON de configuración del tutorial.
    /// Si <paramref name="basePath"/> es nulo o vacío, utiliza la ruta estándar de StreamingAssets.
    /// </summary>
    public static string GetConfigJsonPath(string basePath = null) => GetConfigJsonPath(TutorialFileName, basePath);

    /// <summary>Ruta completa al JSON de <paramref name="fileName"/> (p. ej. "Mision2_Plano.json").</summary>
    public static string GetConfigJsonPath(string fileName, string basePath)
    {
        if (string.IsNullOrEmpty(basePath))
        {
            return Path.Combine(Application.streamingAssetsPath, DefaultRelativeConfigPath, fileName);
        }

        return Path.Combine(basePath, fileName);
    }

    /// <summary>
    /// Lee la configuración del JSON. Lanza <see cref="InvalidOperationException"/> si falta el archivo
    /// o el contenido es inválido (filas vacías o longitudes desiguales).
    /// </summary>
    public static LevelLayoutConfig LoadConfig(string basePath = null) => LoadConfig(TutorialFileName, basePath);

    /// <summary>Configuración de la Misión 2 (planicie abierta, S5-12) desde su JSON.</summary>
    public static LevelLayoutConfig LoadMision2Config(string basePath = null) => LoadConfig(Mision2FileName, basePath);

    /// <summary>Crea el <see cref="LevelLayout"/> de la Misión 2 a partir de su JSON.</summary>
    public static LevelLayout LoadMision2(string basePath = null) => ToLayout(LoadMision2Config(basePath));

    /// <summary>Lee y valida el JSON <paramref name="fileName"/>; falla si falta o es inválido.</summary>
    public static LevelLayoutConfig LoadConfig(string fileName, string basePath)
    {
        string filePath = GetConfigJsonPath(fileName, basePath);

        if (!File.Exists(filePath))
        {
            throw new InvalidOperationException($"[LevelLayoutLoader] Config file not found at '{filePath}'.");
        }

        string json = File.ReadAllText(filePath);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException($"[LevelLayoutLoader] Config file at '{filePath}' is empty.");
        }

        LevelLayoutConfig config = JsonUtility.FromJson<LevelLayoutConfig>(json);
        if (config == null)
        {
            throw new InvalidOperationException($"[LevelLayoutLoader] Failed to deserialize config from '{filePath}'.");
        }

        ValidateConfig(config, filePath);
        return config;
    }

    /// <summary>
    /// Crea el <see cref="LevelLayout"/> del tutorial a partir del JSON.
    /// Orden canónico del constructor: (id, cellSize, rows, rocks, lessons, ramps).
    /// </summary>
    public static LevelLayout LoadTutorial(string basePath = null)
    {
        return ToLayout(LoadConfig(basePath));
    }

    private static LevelLayout ToLayout(LevelLayoutConfig config)
    {
        // La meta se declara con las dos coordenadas o con ninguna (y entonces se deduce de la última fila).
        // Media meta —una sola de las dos— es un nivel roto: no se cae en silencio a la fila del norte.
        bool hasGoalCol = config.goalCol >= 0;
        bool hasGoalRow = config.goalRow >= 0;
        if (hasGoalCol != hasGoalRow)
        {
            throw new InvalidOperationException(
                $"[LevelLayoutLoader] Config '{config.id}' declares only one of goalCol ({config.goalCol}) / " +
                $"goalRow ({config.goalRow}); a goal needs both, or neither to fall back to the north edge.");
        }

        Vector2Int? goal = hasGoalCol ? new Vector2Int(config.goalCol, config.goalRow) : (Vector2Int?)null;

        return new LevelLayout(
            config.id,
            config.cellSize,
            config.rows,
            config.rocks,
            config.lessons,
            config.ramps,
            goal
        );
    }

    private static void ValidateConfig(LevelLayoutConfig config, string filePath)
    {
        if (config.rows == null || config.rows.Length == 0)
        {
            throw new InvalidOperationException($"[LevelLayoutLoader] Config at '{filePath}' has no rows.");
        }

        int width = config.rows[0].Length;
        for (int r = 0; r < config.rows.Length; r++)
        {
            if (config.rows[r].Length != width)
            {
                throw new InvalidOperationException($"[LevelLayoutLoader] Row {r} in '{filePath}' has length {config.rows[r].Length}, expected {width}.");
            }
        }

        // Ensure there's a start cell
        bool hasStart = false;
        foreach (string row in config.rows)
        {
            if (row.Contains('S'))
            {
                hasStart = true;
                break;
            }
        }

        if (!hasStart)
        {
            throw new InvalidOperationException($"[LevelLayoutLoader] Config at '{filePath}' has no start cell ('S').");
        }

        // Initialize arrays to empty if null (for JSON compatibility)
        config.rocks ??= Array.Empty<LevelRock>();
        config.ramps ??= Array.Empty<LevelRamp>();
        config.lessons ??= Array.Empty<LevelLesson>();
    }
}
