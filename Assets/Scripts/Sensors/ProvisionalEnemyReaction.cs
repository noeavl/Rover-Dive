using UnityEngine;

/// <summary>
/// Implementación provisional de <see cref="IEnemyReaction"/> para S3-02.
/// No modela Interesados individuales ni sus umbrales de acciones (S5); solo acumula la
/// reacción que los sensores suman hacia el vehículo para que el equipo pueda verificarla.
/// </summary>
public class ProvisionalEnemyReaction : MonoBehaviour, IEnemyReaction
{
    /// <summary>Suma de los incrementos de Reacción recibidos (puntos porcentuales).</summary>
    public float TotalReactionAdded { get; private set; }

    /// <summary>Cantidad de incrementos de Reacción recibidos.</summary>
    public int ReactionIncreaseCount { get; private set; }

    /// <summary>Último objeto hacia el que se sumó reacción (el vehículo).</summary>
    public GameObject LastSource { get; private set; }

    /// <inheritdoc/>
    public void IncreaseReaction(GameObject source, float percentage)
    {
        if (percentage <= 0f)
        {
            return;
        }

        LastSource = source;
        TotalReactionAdded += percentage;
        ReactionIncreaseCount++;
    }
}
