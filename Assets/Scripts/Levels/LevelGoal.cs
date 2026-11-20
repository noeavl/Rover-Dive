using UnityEngine;

/// <summary>
/// Meta de un nivel (S4-06): volumen trigger al final del trayecto. Cuando el vehículo entra, avisa a su
/// <see cref="LevelDefinition"/>. Es trigger, así que el sondeo del terreno y los sensores lo ignoran.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class LevelGoal : MonoBehaviour
{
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
