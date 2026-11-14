using UnityEngine;

/// <summary>
/// Puerto de la «reacción del enemigo» (Sistema de Reacción, GDD 16.4): el interés
/// acumulado de cada Interesado hacia un objeto con atracción. En S3-02/S3-07 lo implementa
/// <see cref="ProvisionalEnemyReaction"/>; el sistema definitivo (S5) solo necesita
/// implementar esta interfaz en un MonoBehaviour para que <see cref="SensorEffectsManager"/>
/// lo use sin cambios en los sensores.
/// </summary>
public interface IEnemyReaction
{
    /// <summary>
    /// Aumenta una vez la Reacción hacia <paramref name="source"/> de los Interesados que están
    /// dentro de su Área de Atracción, en el porcentaje indicado de la Reacción actual de cada uno
    /// (4 = 4 % de lo que ese Interesado ya tenía), redondeado con <c>Mathf.RoundToInt</c>.
    /// Los Interesados fuera del Área no reciben nada.
    /// </summary>
    /// <param name="source">Objeto con atracción hacia el que reaccionan (el vehículo).</param>
    /// <param name="percentage">Incremento en puntos porcentuales; normalmente mayor que 0.</param>
    /// <param name="attractionAreaRadius">
    /// Radio vigente (m) del Área de Atracción de <paramref name="source"/>, tal como lo informa
    /// <see cref="IEnvironmentAttention.GetAttractionRadius"/>. Con 0 no se alcanza a nadie.
    /// </param>
    /// <returns>
    /// Puntos de Reacción realmente aplicados, sumando todos los Interesados alcanzados:
    /// 0 si el porcentaje no es positivo, si nadie está dentro del Área o si todos los
    /// incrementos se redondean a 0.
    /// </returns>
    int IncreaseReaction(GameObject source, float percentage, float attractionAreaRadius);
}
