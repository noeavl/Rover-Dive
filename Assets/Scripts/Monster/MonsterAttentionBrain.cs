using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Decisiones puras de la atención del monstruo (GDD 16.3): qué Área de Atracción atiende cuando
/// varias lo cubren. Sin GameObjects ni tiempo, para comprobarla en EditMode.
/// </summary>
public static class MonsterAttentionBrain
{
    /// <summary>
    /// Índice del Área elegida. Conserva <paramref name="previousIndex"/> si sigue en la lista y no
    /// hay que volver a sortear; si no, sortea con <paramref name="roll01"/> (1.0 cae en la última).
    /// Devuelve -1 si no hay candidatas.
    /// </summary>
    public static int PickArea(
        IReadOnlyList<AttractionBody> candidates,
        int previousIndex,
        float roll01,
        bool forceReroll)
    {
        if (candidates == null || candidates.Count == 0)
        {
            return -1;
        }

        if (!forceReroll && previousIndex >= 0 && previousIndex < candidates.Count)
        {
            return previousIndex;
        }

        if (candidates.Count == 1)
        {
            return 0;
        }

        float roll = float.IsNaN(roll01) ? 0f : Mathf.Clamp01(roll01);
        return Mathf.Clamp(Mathf.FloorToInt(roll * candidates.Count), 0, candidates.Count - 1);
    }
}