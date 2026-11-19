using UnityEngine;

/// <summary>
/// Roca obstructora (S4-05): peñasco infranqueable. El vehículo choca contra su collider y queda detenido
/// frente a ella sin atravesarla ni caerse; puede retroceder o rodearla. El choque dispara el sonido de
/// Impacto (<see cref="VehicleTerrainGuard"/>) y no suma Atracción ni Reacción (decisión de PM: el ruido
/// que atrae amenazas llega en S5).
/// <para>
/// La roca es estática: si alguien le añade un Rigidbody dinámico se vuelve cinemático para que el
/// vehículo no pueda empujarla. Su cara superior cuenta como suelo firme para el sondeo del terreno.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class TerrainObstacle : MonoBehaviour
{
    private void Awake()
    {
        EnsureImmovable();
    }

    private void Reset()
    {
        EnsureImmovable();
    }

    /// <summary>Asegura que la roca no se mueva al chocar: sin cuerpo dinámico.</summary>
    public void EnsureImmovable()
    {
        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null && !body.isKinematic)
        {
            body.isKinematic = true;
        }
    }

    /// <summary>True si <paramref name="collider"/> pertenece a una roca obstructora.</summary>
    public static bool IsObstacle(Collider collider)
    {
        return collider != null && collider.GetComponentInParent<TerrainObstacle>() != null;
    }
}
