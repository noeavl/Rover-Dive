using UnityEngine;

/// <summary>Oruga del vehículo (cada una de las dos cadenas laterales).</summary>
public enum FrontTrack
{
    Left,
    Right
}

/// <summary>
/// Detección del Sensor Frente (S3-04, GDD 16.8.3): desde un punto de origen por oruga, en el frente
/// del vehículo, lanza una hitbox baja (cerca del suelo) únicamente hacia adelante. Por su altura no
/// detecta obstáculos elevados y, al no mirar hacia abajo, tampoco huecos ni variaciones del suelo.
/// Ignora los colliders del propio vehículo, los triggers, los que ya se solapan al inicio y las
/// superficies tipo suelo (normal hacia arriba).
/// </summary>
public class FrontTrackDetector : MonoBehaviour
{
    private const float GroundNormalThreshold = 0.7f;

    [Tooltip("Origen de la detección de la oruga izquierda (espacio local del vehículo): frente del vehículo, cerca del suelo.")]
    [SerializeField] private Vector3 leftTrackOrigin = new Vector3(-0.95f, 0.2f, 1.8f);

    [Tooltip("Origen de la detección de la oruga derecha (espacio local del vehículo): frente del vehículo, cerca del suelo.")]
    [SerializeField] private Vector3 rightTrackOrigin = new Vector3(0.95f, 0.2f, 1.8f);

    [Tooltip("Semiextensiones de la hitbox (ancho de la oruga, altura cercana al suelo, grosor).")]
    [SerializeField] private Vector3 hitboxHalfExtents = new Vector3(0.25f, 0.15f, 0.05f);

    [Tooltip("Capas que cuentan como obstáculo.")]
    [SerializeField] private LayerMask obstacleLayers = ~0;

    /// <summary>Semiextensiones de la hitbox en espacio local del vehículo.</summary>
    public Vector3 HitboxHalfExtents
    {
        get => hitboxHalfExtents;
        set => hitboxHalfExtents = value;
    }

    /// <summary>Origen local (espacio del vehículo) de la oruga indicada.</summary>
    public Vector3 GetLocalOrigin(FrontTrack track)
    {
        return track == FrontTrack.Left ? leftTrackOrigin : rightTrackOrigin;
    }

    /// <summary>Configura los orígenes locales de ambas orugas.</summary>
    public void SetLocalOrigins(Vector3 left, Vector3 right)
    {
        leftTrackOrigin = left;
        rightTrackOrigin = right;
    }

    /// <summary>Origen en espacio de mundo de la oruga indicada.</summary>
    public Vector3 GetWorldOrigin(FrontTrack track)
    {
        return transform.TransformPoint(GetLocalOrigin(track));
    }

    /// <summary>
    /// Busca el primer obstáculo frente a <paramref name="track"/> hasta <paramref name="maxDistance"/>
    /// metros. Retorna true y la distancia (desde el frente del vehículo) si encuentra uno.
    /// </summary>
    public bool TryDetectObstacle(FrontTrack track, float maxDistance, out float distance)
    {
        distance = 0f;
        if (!(maxDistance > 0f))
        {
            return false;
        }

        RaycastHit[] hits = Physics.BoxCastAll(
            GetWorldOrigin(track),
            hitboxHalfExtents,
            transform.forward,
            transform.rotation,
            maxDistance,
            obstacleLayers,
            QueryTriggerInteraction.Ignore);

        float nearest = float.PositiveInfinity;
        foreach (RaycastHit hit in hits)
        {
            if (!IsObstacle(hit))
            {
                continue;
            }

            nearest = Mathf.Min(nearest, hit.distance);
        }

        if (float.IsPositiveInfinity(nearest))
        {
            return false;
        }

        distance = nearest;
        return true;
    }

    private bool IsObstacle(RaycastHit hit)
    {
        Collider hitCollider = hit.collider;
        if (hitCollider == null || hitCollider.transform.IsChildOf(transform))
        {
            return false;
        }

        // Colliders ya solapados al inicio del barrido (p. ej. el propio vehículo): no son obstáculos al frente.
        if (hit.distance <= 0f && hit.point == Vector3.zero)
        {
            return false;
        }

        // Suelo o rampas: el sensor no detecta variaciones de nivel del terreno.
        return Vector3.Dot(hit.normal, transform.up) < GroundNormalThreshold;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(leftTrackOrigin, hitboxHalfExtents * 2f);
        Gizmos.DrawWireCube(rightTrackOrigin, hitboxHalfExtents * 2f);
        Gizmos.DrawLine(leftTrackOrigin, leftTrackOrigin + Vector3.forward * 10f);
        Gizmos.DrawLine(rightTrackOrigin, rightTrackOrigin + Vector3.forward * 10f);
    }
}
