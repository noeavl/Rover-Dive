using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Parámetros de las 2 acciones de La Roca sobre el monstruo (S5-06, GDD 16.7). Se leen de
/// <c>StreamingAssets/Config/Attraction/LaRocaAcciones.json</c> para calibrar la interacción sin recompilar
/// (Escenario 6). El radio del Área (120 m) sigue en <c>LaRoca.json</c>, junto al resto de su Atracción.
/// <para>
/// <b>Regla de elección (decisión de equipo, S5-06).</b> La roca actúa al terminar cada uno de sus turnos y,
/// como mucho, una vez por turno. Si el monstruo está dentro de su Área: con al menos
/// <see cref="action1ReactionThreshold"/> de Reacción hacia ella ejecuta la Acción 1; si no, ejecuta la
/// Acción 2 con probabilidad <see cref="action2ChancePerTurn"/>. Sin esa regla la Acción 2 (que solo pide
/// estar dentro) se dispararía siempre antes de que la Reacción llegue a 5 y la Acción 1 nunca ocurriría.
/// </para>
/// </summary>
[Serializable]
public class LaRocaActionsConfig
{
    public const string FileName = "LaRocaAcciones";

    [Header("Acción 1 «Soltar frutos»")]
    [Tooltip("Reacción mínima del monstruo hacia la roca para la Acción 1 (GDD: 5).")]
    public float action1ReactionThreshold = 5f;

    [Tooltip("Puntos de Reacción hacia la roca que gana el monstruo con la Acción 1 (GDD: +120).")]
    public float action1ReactionBonus = 120f;

    [Tooltip("Si tras la Acción 1 la roca queda excluida como objetivo del siguiente turno del monstruo (GDD: sí).")]
    public bool excludeFromNextMonsterTurn = true;

    [Tooltip("Metros por fuera del borde del Área donde queda el monstruo al ser expulsado.")]
    public float expulsionMarginMeters = 2f;

    [Header("Acción 2 «Destrucción de frutos»")]
    [Tooltip("Probabilidad (0–1) de la Acción 2 al terminar un turno con el monstruo dentro y sin Reacción suficiente para la Acción 1.")]
    public float action2ChancePerTurn = 0.5f;

    /// <summary>Valores del GDD 16.7 y de la decisión de equipo.</summary>
    public static LaRocaActionsConfig CreateDefault()
    {
        return new LaRocaActionsConfig();
    }

    /// <summary>Copia con los valores fuera de rango corregidos.</summary>
    public LaRocaActionsConfig Sanitized()
    {
        var copy = (LaRocaActionsConfig)MemberwiseClone();
        copy.action1ReactionThreshold = Mathf.Max(0f, action1ReactionThreshold);
        copy.action1ReactionBonus = Mathf.Max(0f, action1ReactionBonus);
        copy.expulsionMarginMeters = Mathf.Max(0f, expulsionMarginMeters);
        copy.action2ChancePerTurn = Mathf.Clamp01(action2ChancePerTurn);
        return copy;
    }
}

/// <summary>Carga <see cref="LaRocaActionsConfig"/> desde StreamingAssets, con valores por defecto si falta.</summary>
public static class LaRocaActionsConfigLoader
{
    private const string DefaultRelativeConfigPath = "Config/Attraction";

    public static string GetConfigJsonPath(string basePath = null)
    {
        string fileName = LaRocaActionsConfig.FileName + ".json";
        return string.IsNullOrEmpty(basePath)
            ? Path.Combine(Application.streamingAssetsPath, DefaultRelativeConfigPath, fileName)
            : Path.Combine(basePath, fileName);
    }

    public static LaRocaActionsConfig LoadConfig(string basePath = null)
    {
        string filePath = GetConfigJsonPath(basePath);
        if (!File.Exists(filePath))
        {
            Debug.LogWarning($"[LaRocaActionsConfigLoader] No se encontró '{filePath}'. Se usan los valores por defecto.");
            return LaRocaActionsConfig.CreateDefault().Sanitized();
        }

        try
        {
            LaRocaActionsConfig config = JsonUtility.FromJson<LaRocaActionsConfig>(File.ReadAllText(filePath));
            return (config ?? LaRocaActionsConfig.CreateDefault()).Sanitized();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[LaRocaActionsConfigLoader] Error al leer '{filePath}': {ex.Message}. Se usan los valores por defecto.");
            return LaRocaActionsConfig.CreateDefault().Sanitized();
        }
    }

    public static void SaveConfig(LaRocaActionsConfig config, string basePath = null)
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

/// <summary>Las acciones que La Roca puede ejecutar sobre el monstruo al terminar un turno (S5-06).</summary>
public enum LaRocaAction
{
    /// <summary>No hace nada este turno.</summary>
    None,

    /// <summary>Acción 1 «Soltar frutos»: +120 de Reacción, expulsión y exclusión del siguiente turno.</summary>
    DropFruits,

    /// <summary>Acción 2 «Destrucción de frutos»: la roca se desactiva y fuerza una Acción determinada.</summary>
    DestroyFruits
}

/// <summary>Decisiones puras de las acciones de La Roca (S5-06), sin escena ni reloj, para probarlas en EditMode.</summary>
public static class LaRocaActionRules
{
    private const int ExpulsionDirections = 16;

    /// <summary>
    /// Qué acción toca al terminar un turno: ninguna si el monstruo está fuera; Acción 1 si tiene al menos el
    /// umbral de Reacción; si no, Acción 2 cuando <paramref name="roll01"/> cae por debajo de la probabilidad.
    /// </summary>
    public static LaRocaAction Choose(bool monsterInside, float reactionTowardsRock, float roll01, LaRocaActionsConfig config)
    {
        if (!monsterInside || config == null)
        {
            return LaRocaAction.None;
        }

        if (reactionTowardsRock >= config.action1ReactionThreshold)
        {
            return LaRocaAction.DropFruits;
        }

        return roll01 < config.action2ChancePerTurn ? LaRocaAction.DestroyFruits : LaRocaAction.None;
    }

    /// <summary>
    /// Punto donde queda el monstruo expulsado: sobre la recta roca→monstruo, a
    /// <paramref name="radius"/> + <paramref name="margin"/> metros del centro. Si ese punto cae fuera del
    /// mapa, prueba otras direcciones alrededor de la roca y se queda con la primera que esté dentro del mapa
    /// y fuera del Área. Conserva la altura del monstruo.
    /// </summary>
    public static Vector3 ExpulsionPoint(
        Vector3 rockPosition, Vector3 monsterPosition, float radius, float margin, Bounds mapBounds, float edgeMargin)
    {
        Vector3 outward = monsterPosition - rockPosition;
        outward.y = 0f;
        outward = outward.sqrMagnitude < 1e-6f ? Vector3.forward : outward.normalized;
        float distance = radius + margin;

        Vector3 fallback = Vector3.zero;
        for (int i = 0; i < ExpulsionDirections; i++)
        {
            // 0, +1, −1, +2, −2… pasos de 22.5°: primero las direcciones más parecidas a la de salida natural.
            int step = (i + 1) / 2 * (i % 2 == 0 ? -1 : 1);
            Vector3 direction = Quaternion.Euler(0f, step * 360f / ExpulsionDirections, 0f) * outward;
            Vector3 candidate = rockPosition + direction * distance;
            candidate.y = monsterPosition.y;

            Vector3 clamped = MonsterBrain.ClampInsideMap(candidate, mapBounds, edgeMargin);
            clamped.y = monsterPosition.y;
            if (i == 0)
            {
                fallback = clamped;
            }

            Vector3 offset = clamped - rockPosition;
            offset.y = 0f;
            if ((clamped - candidate).sqrMagnitude < 1e-4f && offset.magnitude > radius)
            {
                return clamped;
            }
        }

        return fallback;
    }
}
