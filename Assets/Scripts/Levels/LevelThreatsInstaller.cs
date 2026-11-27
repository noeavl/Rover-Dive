using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Integra las amenazas en el nivel instalado (S5-07): al instalarse un nivel que admite amenazas, coloca
/// lo que declara su JSON (<c>StreamingAssets/Config/Levels/&lt;nivel&gt;.json</c>):
/// <list type="bullet">
/// <item><b>Monstruo</b> (sección <c>monster</c>): instancia <c>Resources/Monsters/Monstruo</c> en su celda, con
/// sus turnos (S5-02), sus Reacciones (S5-03) y su <see cref="InterestedBody"/> (S5-01). Su
/// <see cref="RearSensorMonster"/> es el que delata el marcador azul del Sensor Trasero.</item>
/// <item><b>Puntos de Atracción naturales</b> (sección <c>attractionPoints</c>, GDD 16.1): emisores fijos,
/// sin collider ni silueta, que compiten con el vehículo por la atención del monstruo.</item>
/// </list>
/// La Roca no se toca: ya viene en el prefab del nivel (S4-07) con su Atracción (S5-05) y sus acciones (S5-06).
/// El tutorial no admite amenazas y su JSON no declara ninguna, así que nunca recibe al monstruo. Todo se lee
/// en runtime: se calibra editando el JSON, sin recompilar ni regenerar el prefab del nivel.
/// </summary>
public static class LevelThreatsInstaller
{
    /// <summary>Ruta del prefab del monstruo dentro de <c>Resources</c>.</summary>
    public const string MonsterResourcePath = "Monsters/Monstruo";

    /// <summary>Nombre del monstruo instanciado en el nivel.</summary>
    public const string MonsterObjectName = "Monstruo";

    /// <summary>Nombre del contenedor de los puntos de Atracción naturales, hijo de la raíz del nivel.</summary>
    public const string AttractionPointsRootName = "PuntosAtraccion";

    /// <summary>Prefijo del id de configuración de cada punto natural.</summary>
    public const string AttractionPointIdPrefix = "PuntoNatural_";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void HookInstalled()
    {
        LevelSession.Installed -= HandleInstalled;
        LevelSession.Installed += HandleInstalled;
    }

    private static void HandleInstalled(LevelDefinition level)
    {
        Install(level);
    }

    /// <summary>Configuración (JSON) del nivel según su número de misión; <c>null</c> si no se conoce.</summary>
    public static LevelLayoutConfig ConfigFor(LevelDefinition level)
    {
        if (level == null)
        {
            return null;
        }

        switch (level.MissionNumber)
        {
            case 1: return Mision1TutorialLayout.Config;
            case 2: return Mision2PlanoLayout.Config;
            default: return null;
        }
    }

    /// <summary>Instala las amenazas del nivel con la configuración de su JSON. Devuelve el monstruo, si lo hay.</summary>
    public static MonsterController Install(LevelDefinition level)
    {
        return Install(level, ConfigFor(level));
    }

    /// <summary>
    /// Instala las amenazas que declara <paramref name="config"/> en <paramref name="level"/>. Es idempotente:
    /// no duplica el monstruo ni los puntos si se llama de nuevo. Sin amenazas admitidas no hace nada.
    /// </summary>
    public static MonsterController Install(LevelDefinition level, LevelLayoutConfig config)
    {
        if (level == null || config == null || !level.HasThreats)
        {
            return null;
        }

        LevelLayout layout = LevelLayoutLoader.ToLayout(config);
        InstallAttractionPoints(level, layout, config.attractionPoints);
        return InstallMonster(level, layout, config.monster);
    }

    /// <summary>Posición en el mundo de una celda del nivel, con un desplazamiento (m) dentro de ella.</summary>
    public static Vector3 WorldPosition(LevelDefinition level, LevelLayout layout, int col, int row, Vector2 offset)
    {
        Vector3 local = layout.CellCenter(new Vector2Int(col, row)) + new Vector3(offset.x, 0f, offset.y);
        return level.transform.TransformPoint(local);
    }

    private static List<AttractionBody> InstallAttractionPoints(LevelDefinition level, LevelLayout layout, LevelAttractionPoint[] points)
    {
        var bodies = new List<AttractionBody>();
        if (points == null || points.Length == 0 || level.transform.Find(AttractionPointsRootName) != null)
        {
            return bodies;
        }

        var root = new GameObject(AttractionPointsRootName).transform;
        root.SetParent(level.transform, false);

        foreach (LevelAttractionPoint point in points)
        {
            if (point == null)
            {
                continue;
            }

            var go = new GameObject(AttractionPointIdPrefix + point.id);
            go.transform.SetParent(root, false);
            go.transform.position = WorldPosition(level, layout, point.col, point.row, point.offset);
            go.isStatic = true;

            AttractionBody body = go.AddComponent<AttractionBody>();
            body.ConfigId = AttractionPointIdPrefix + point.id;
            body.Initialize(ToAttractionConfig(point));
            AttractionRegistry.Register(body);
            bodies.Add(body);
        }

        return bodies;
    }

    /// <summary>Configuración de Atracción de un punto natural: máximo y radio del JSON, sin turnos.</summary>
    public static AttractionConfig ToAttractionConfig(LevelAttractionPoint point)
    {
        AttractionConfig config = AttractionConfig.CreateDefault(AttractionPointIdPrefix + point.id);
        config.maxAttraction = point.maxAttraction;
        config.initialAttraction = point.maxAttraction;
        config.areaShape = "Circle";
        config.areaRadius = point.areaRadius;
        config.turnsEnabled = false;
        config.maxVariation = 0;
        config.generationBoostPercentage = 0f;
        return config;
    }

    private static MonsterController InstallMonster(LevelDefinition level, LevelLayout layout, LevelMonsterSpawn spawn)
    {
        if (spawn == null || !spawn.enabled)
        {
            return null;
        }

        MonsterController existing = Object.FindFirstObjectByType<MonsterController>();
        if (existing != null)
        {
            AttractionBootstrap.InstallInterested(existing.gameObject);
            return existing;
        }

        GameObject prefab = Resources.Load<GameObject>(MonsterResourcePath);
        if (prefab == null)
        {
            Debug.LogWarning($"[LevelThreatsInstaller] No se encontró 'Resources/{MonsterResourcePath}'. " +
                             "Genéralo con Tools/Rover-Dive/Generate Monster Prefab.");
            return null;
        }

        Vector3 position = WorldPosition(level, layout, spawn.col, spawn.row, spawn.offset);
        GameObject monster = Object.Instantiate(prefab, position, Quaternion.identity);
        monster.name = MonsterObjectName;
        AttractionBootstrap.InstallInterested(monster);

        MonsterController controller = monster.GetComponent<MonsterController>();
        if (controller != null && MonsterController.TryResolveMapBounds(level, out Bounds bounds))
        {
            controller.MapBounds = bounds;
        }

        Debug.Log($"[LevelThreatsInstaller] Monstruo colocado en {position} ({level.DisplayName}).");
        return controller;
    }
}
