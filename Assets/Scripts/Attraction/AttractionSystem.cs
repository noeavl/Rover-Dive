using UnityEngine;

/// <summary>
/// Implementación definitiva del puerto <see cref="IEnemyReaction"/> (S5-01): reemplaza a
/// <see cref="ProvisionalEnemyReaction"/> sin que los sensores cambien. <see cref="SensorEffectsManager"/>
/// la prefiere sobre la provisional porque no es provisional; <see cref="AttractionBootstrap"/> la instala al
/// cargar la escena. Su contraparte para <see cref="IEnvironmentAttention"/> es <see cref="AttractionBody"/>.
/// <para>
/// Por cada escaneo suma a cada <see cref="InterestedBody"/> que está dentro del Área del vehículo el
/// porcentaje de <b>su propia</b> Reacción hacia ese objeto (redondeado), igual que la regla provisional.
/// </para>
/// <para>
/// <b>Puente temporal.</b> Los <see cref="ProvisionalInterested"/> que siguen en escena (el monstruo de S5-03
/// y los marcadores de prueba de S3-07) reciben el mismo incremento, para que esas HUs no retrocedan
/// hasta que migren a <see cref="InterestedBody"/>. Sus puntos solo se cuentan en el total cuando el objeto
/// no es además un <see cref="InterestedBody"/>, para no contar dos veces al mismo Interesado.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class AttractionSystem : MonoBehaviour, IEnemyReaction
{
    /// <summary>Interesados que estaban dentro del Área en el último incremento, hayan subido o no.</summary>
    public int LastInsideAreaCount { get; private set; }

    /// <summary>Interesados que realmente subieron su Reacción en el último incremento.</summary>
    public int LastReachedCount { get; private set; }

    /// <summary>Suma de los puntos de Reacción aplicados desde que empezó la escena.</summary>
    public int TotalReactionPointsAdded { get; private set; }

    /// <inheritdoc/>
    public int IncreaseReaction(GameObject source, float percentage, float attractionAreaRadius)
    {
        LastInsideAreaCount = 0;
        LastReachedCount = 0;

        if (percentage <= 0f || source == null || attractionAreaRadius <= 0f)
        {
            return 0;
        }

        Vector3 center = source.transform.position;
        float squaredRadius = attractionAreaRadius * attractionAreaRadius;
        int applied = 0;

        IAttractionEmitter emitter = source.GetComponentInParent<AttractionBody>();
        if (emitter != null)
        {
            foreach (InterestedBody interested in InterestedRegistry.All)
            {
                if (interested == null || !interested.isActiveAndEnabled)
                {
                    continue;
                }

                Vector3 delta = interested.Position - center;
                delta.y = 0f;
                if (delta.sqrMagnitude > squaredRadius)
                {
                    continue;
                }

                LastInsideAreaCount++;
                int gained = interested.AddReactionPercentage(emitter, percentage);
                if (gained > 0)
                {
                    LastReachedCount++;
                    applied += gained;
                }
            }
        }

        applied += ApplyToLegacyInterested(center, squaredRadius, percentage);

        TotalReactionPointsAdded += applied;
        return applied;
    }

    private int ApplyToLegacyInterested(Vector3 center, float squaredRadius, float percentage)
    {
        int applied = 0;
        ProvisionalInterested[] legacy = FindObjectsByType<ProvisionalInterested>(FindObjectsSortMode.None);
        foreach (ProvisionalInterested target in legacy)
        {
            if (target == null || (target.transform.position - center).sqrMagnitude > squaredRadius)
            {
                continue;
            }

            int gained = target.ApplyReactionPercentage(percentage);
            if (target.GetComponent<InterestedBody>() != null)
            {
                continue;
            }

            LastInsideAreaCount++;
            if (gained > 0)
            {
                LastReachedCount++;
                applied += gained;
            }
        }

        return applied;
    }
}
