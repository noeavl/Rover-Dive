using UnityEngine;

/// <summary>
/// Puerto de la «reacción del enemigo» (Sistema de Reacción, GDD 16.4): el interés
/// acumulado de cada Interesado hacia un objeto con atracción. En S3-02 lo implementa
/// <see cref="ProvisionalEnemyReaction"/>; el sistema definitivo (S5) solo necesita
/// implementar esta interfaz en un MonoBehaviour para que <see cref="SensorEffectsManager"/>
/// lo use sin cambios en los sensores.
/// </summary>
public interface IEnemyReaction
{
    /// <summary>
    /// Aumenta una vez la Reacción hacia <paramref name="source"/> de los Interesados que
    /// están dentro de su Área de Atracción, en el porcentaje indicado (por ejemplo 4 = +4%).
    /// </summary>
    /// <param name="source">Objeto con atracción hacia el que reaccionan (el vehículo).</param>
    /// <param name="percentage">Incremento en puntos porcentuales; siempre mayor que 0.</param>
    void IncreaseReaction(GameObject source, float percentage);
}
