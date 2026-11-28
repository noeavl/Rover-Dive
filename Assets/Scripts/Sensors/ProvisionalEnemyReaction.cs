using UnityEngine;

/// <summary>
/// Implementación provisional de <see cref="IEnemyReaction"/> para S3-02/S3-07.
/// No modela los umbrales de acciones de los Interesados ni su comportamiento (S5); solo aplica la
/// regla del incremento (porcentaje de la Reacción actual de cada Interesado, redondeado) a los
/// <see cref="ProvisionalInterested"/> de la escena que están dentro del Área de Atracción, y
/// acumula lo aplicado para que el equipo pueda verificarlo.
/// </summary>
public class ProvisionalEnemyReaction : MonoBehaviour, IEnemyReaction
{
    /// <summary>Suma de los incrementos de Reacción recibidos (puntos porcentuales, S3-02).</summary>
    public float TotalReactionAdded { get; private set; }

    /// <summary>Suma de los puntos de Reacción realmente aplicados a los Interesados (S3-07).</summary>
    public int TotalReactionPointsAdded { get; private set; }

    /// <summary>Cantidad de incrementos de Reacción recibidos.</summary>
    public int ReactionIncreaseCount { get; private set; }

    /// <summary>
    /// Interesados que realmente subieron su Reacción en el último incremento: estaban dentro del
    /// Área y su incremento no se redondeó a 0.
    /// </summary>
    public int LastReachedCount { get; private set; }

    /// <summary>Interesados que estaban dentro del Área en el último incremento, hayan subido o no.</summary>
    public int LastInsideAreaCount { get; private set; }

    /// <summary>Último objeto hacia el que se sumó reacción (el vehículo).</summary>
    public GameObject LastSource { get; private set; }

    /// <summary>Radio del Área usado en el último incremento (m).</summary>
    public float LastAttractionAreaRadius { get; private set; }

    /// <summary>Interesados presentes en la escena.</summary>
    public ProvisionalInterested[] FindInterested()
    {
        return FindObjectsByType<ProvisionalInterested>(FindObjectsSortMode.None);
    }

    /// <inheritdoc/>
    public int IncreaseReaction(GameObject source, float percentage, float attractionAreaRadius)
    {
        LastReachedCount = 0;
        LastInsideAreaCount = 0;
        LastAttractionAreaRadius = attractionAreaRadius;

        if (percentage <= 0f)
        {
            return 0;
        }

        LastSource = source;
        TotalReactionAdded += percentage;
        ReactionIncreaseCount++;

        if (source == null || attractionAreaRadius <= 0f)
        {
            return 0;
        }

        // Comparación en distancias al cuadrado: evita la raíz y el borde exacto cuenta como dentro.
        Vector3 center = source.transform.position;
        float squaredRadius = attractionAreaRadius * attractionAreaRadius;
        int applied = 0;

        ProvisionalInterested[] interested = FindInterested();
        for (int i = 0; i < interested.Length; i++)
        {
            ProvisionalInterested target = interested[i];
            if (target == null)
            {
                continue;
            }

            if ((target.transform.position - center).sqrMagnitude > squaredRadius)
            {
                continue;
            }

            LastInsideAreaCount++;

            int gained = target.ApplyReactionPercentage(source, percentage);
            if (gained > 0)
            {
                LastReachedCount++;
                applied += gained;
            }
        }

        TotalReactionPointsAdded += applied;
        return applied;
    }
}
