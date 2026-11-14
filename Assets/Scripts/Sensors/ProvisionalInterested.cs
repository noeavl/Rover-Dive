using UnityEngine;

/// <summary>
/// «Interesado» provisional (S3-07): cualquier elemento del mundo que puede acumular Reacción
/// hacia un objeto con atracción. Solo modela la Reacción actual y su posición, que es lo que hace
/// falta para verificar la regla del Sensor Izquierdo (+4 % redondeado solo dentro del Área de
/// Atracción). No modela umbrales de acciones, decaimiento ni comportamiento de enemigo: eso es S5.
/// <see cref="ProvisionalEnemyReaction"/> los busca en la escena al aplicar cada escaneo.
/// </summary>
[DisallowMultipleComponent]
public class ProvisionalInterested : MonoBehaviour
{
    [Tooltip("Reacción acumulada de este Interesado hacia el objeto con atracción.")]
    [SerializeField] private int currentReaction = 50;

    /// <summary>Reacción acumulada de este Interesado.</summary>
    public int CurrentReaction => currentReaction;

    /// <summary>Veces que este Interesado recibió un incremento de Reacción.</summary>
    public int ReactionIncreaseCount { get; private set; }

    /// <summary>Fija la Reacción acumulada (pruebas y montaje provisional de escena).</summary>
    public void Configure(int reaction)
    {
        currentReaction = Mathf.Max(0, reaction);
    }

    /// <summary>
    /// Aplica el porcentaje indicado sobre la Reacción actual de este Interesado, redondeado con
    /// <c>Mathf.RoundToInt</c>, y devuelve los puntos sumados (0 si el redondeo da 0).
    /// </summary>
    public int ApplyReactionPercentage(float percentage)
    {
        if (percentage <= 0f)
        {
            return 0;
        }

        int increase = Mathf.RoundToInt(currentReaction * percentage / 100f);
        if (increase <= 0)
        {
            return 0;
        }

        currentReaction += increase;
        ReactionIncreaseCount++;
        return increase;
    }
}
