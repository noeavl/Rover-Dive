using UnityEngine;

/// <summary>
/// Puerto de la «atención del entorno» (Sistema de Atracción, GDD 16.3): cuánto llama un
/// objeto la atención de los elementos del mundo y el Área de Atracción en la que lo hace.
/// En S3-02 lo implementa <see cref="ProvisionalEnvironmentAttention"/>; el sistema
/// definitivo (S4) solo necesita implementar esta interfaz en un MonoBehaviour para que
/// <see cref="SensorEffectsManager"/> lo use sin cambios en los sensores.
/// </summary>
public interface IEnvironmentAttention
{
    /// <summary>
    /// Aumenta una vez la Cantidad de Atracción del objeto en el porcentaje indicado
    /// (2 = 2 % de la cantidad actual), redondeado con Mathf.RoundToInt.
    /// Devuelve el incremento aplicado en puntos. No modifica el máximo propio del objeto;
    /// la cantidad actual puede superarlo.
    /// </summary>
    /// <param name="source">Objeto con atracción afectado (el vehículo).</param>
    /// <param name="percentage">Incremento en puntos porcentuales; normalmente mayor que 0.</param>
    /// <returns>
    /// Incremento aplicado en puntos: 0 si el porcentaje no es positivo o si el redondeo da 0.
    /// </returns>
    int IncreaseAttraction(GameObject source, float percentage);

    /// <summary>
    /// Modifica de forma instantánea el Área de Atracción del objeto en el porcentaje
    /// indicado (por ejemplo 80 = +80%) durante la duración indicada.
    /// </summary>
    /// <param name="source">Objeto con atracción afectado (el vehículo).</param>
    /// <param name="percentage">Modificación en puntos porcentuales; siempre mayor que 0.</param>
    /// <param name="duration">Duración de la modificación en segundos.</param>
    void ModifyAttractionArea(GameObject source, float percentage, float duration);

    /// <summary>
    /// Radio vigente (m) del Área de Atracción del objeto, ya con las modificaciones activas de
    /// <see cref="ModifyAttractionArea"/> aplicadas. Al expirar una modificación el radio vuelve
    /// solo a su valor normal. Es el radio con el que se decide qué «Interesados» quedan dentro
    /// del Área (S3-07).
    /// </summary>
    /// <param name="source">Objeto con atracción consultado (el vehículo).</param>
    /// <returns>Radio en metros; 0 si el objeto no tiene Área de Atracción.</returns>
    float GetAttractionRadius(GameObject source);
}
