using UnityEngine;

/// <summary>
/// Meta de un nivel (S4-06): volumen trigger al final del trayecto. Cuando el vehículo entra, avisa a su
/// <see cref="LevelDefinition"/>. Es trigger, así que el sondeo del terreno y los sensores lo ignoran.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class LevelGoal : MonoBehaviour
{
    /// <summary>Radio (m) en horizontal dentro del cual la meta queda alcanzada (GDD 17.3).</summary>
    public const float DefaultVictoryRadius = 20f;

    [Tooltip("Radio (m) de llegada alrededor de la meta. Solo cuenta la distancia horizontal: el diamante flota.")]
    [SerializeField] private float victoryRadius = DefaultVictoryRadius;

    private BoxCollider volume;

    private BoxCollider Volume
    {
        get
        {
            if (volume == null)
            {
                volume = GetComponent<BoxCollider>();
                if (!volume.isTrigger)
                {
                    volume.isTrigger = true;
                }
            }

            return volume;
        }
    }

    /// <summary>Configura el volumen de la meta en el espacio local.</summary>
    public void ConfigureVolume(Vector3 size, Vector3 center)
    {
        Volume.isTrigger = true;
        Volume.size = size;
        Volume.center = center;
    }

    /// <summary>True si <paramref name="worldPoint"/> está dentro del volumen de la meta.</summary>
    public bool Contains(Vector3 worldPoint)
    {
        Vector3 local = transform.InverseTransformPoint(worldPoint) - Volume.center;
        Vector3 half = Volume.size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    /// <summary>Radio (m) de llegada. Un valor no configurado cae al del diseño.</summary>
    public float VictoryRadius => victoryRadius > 0f ? victoryRadius : DefaultVictoryRadius;

    /// <summary>Fija el radio de llegada (GDD 17.3: ~20 m alrededor de la meta).</summary>
    public void ConfigureVictoryRadius(float radius)
    {
        victoryRadius = Mathf.Max(0.01f, radius);
    }

    /// <summary>
    /// True si <paramref name="worldPoint"/> está a menos de <see cref="VictoryRadius"/> de la meta **en
    /// horizontal**. La altura no cuenta: el diamante oscila y no mueve el punto de llegada.
    /// </summary>
    public bool IsReachedBy(Vector3 worldPoint)
    {
        float dx = worldPoint.x - transform.position.x;
        float dz = worldPoint.z - transform.position.z;
        return dx * dx + dz * dz <= VictoryRadius * VictoryRadius;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == null || other.GetComponentInParent<VehicleMovementController>() == null)
        {
            return;
        }

        LevelDefinition level = GetComponentInParent<LevelDefinition>();
        if (level != null)
        {
            level.NotifyGoalReached(this);
        }
    }
}
