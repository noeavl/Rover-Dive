using System;
using UnityEngine;

/// <summary>
/// La Roca (S4-07, GDD 16.7): objeto único del nivel 2, estático, reactivo y con Atracción propia.
/// <list type="bullet">
/// <item>Es un obstáculo infranqueable (<see cref="TerrainObstacle"/>, S4-05): el vehículo choca y el Sensor
/// Frente la marca con X.</item>
/// <item>Tiene su propia Atracción (<see cref="AttractionBody"/>, configurada en
/// <c>StreamingAssets/Config/Attraction/LaRoca.json</c>): máximo 24 ±10 por turno de 9–13 s, +300 % de
/// generación al cambiar el máximo y Área circular de 120 m.</item>
/// <item>Sabe cuándo el vehículo está dentro de su Área (<see cref="VehicleEnteredArea"/>,
/// <see cref="VehicleExitedArea"/>), para que el monstruo de S5 la use como señuelo.</item>
/// </list>
/// La interacción roca–monstruo (la parte «reactiva») no existe todavía: llega con S5.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AttractionBody), typeof(TerrainObstacle))]
public class LaRoca : MonoBehaviour
{
    private AttractionBody attraction;
    private Transform vehicle;

    /// <summary>True mientras el vehículo está dentro del Área de Atracción de la roca.</summary>
    public bool IsVehicleInArea { get; private set; }

    /// <summary>
    /// True una vez que la roca rompió sus frutos (Acción 2, GDD 16.7) y quedó desactivada por el resto
    /// de la partida. La mecánica de desactivación vive en la acción que llama a <see cref="Break"/>;
    /// aquí solo se guarda el estado y se dispara el sonido (S5-10, Regla 5).
    /// </summary>
    public bool IsBroken { get; private set; }

    /// <summary>El vehículo entra en el Área de Atracción de la roca.</summary>
    public event Action<LaRoca> VehicleEnteredArea;

    /// <summary>El vehículo sale del Área de Atracción de la roca.</summary>
    public event Action<LaRoca> VehicleExitedArea;

    public AttractionBody Attraction => attraction != null ? attraction : (attraction = GetComponent<AttractionBody>());

    private void Start()
    {
        VehicleMovementController movement = FindFirstObjectByType<VehicleMovementController>();
        vehicle = movement != null ? movement.transform : null;
    }

    private void FixedUpdate()
    {
        if (vehicle != null)
        {
            EvaluateVehicle(vehicle.position);
        }
    }

    /// <summary>
    /// Actualiza si el vehículo en <paramref name="vehiclePosition"/> está dentro del Área y emite los
    /// eventos de entrada y salida. Devuelve true si está dentro.
    /// </summary>
    public bool EvaluateVehicle(Vector3 vehiclePosition)
    {
        bool inside = Attraction != null && Attraction.IsInsideArea(vehiclePosition);
        if (inside != IsVehicleInArea)
        {
            IsVehicleInArea = inside;
            if (inside)
            {
                VehicleEnteredArea?.Invoke(this);
            }
            else
            {
                VehicleExitedArea?.Invoke(this);
            }
        }

        return inside;
    }

    /// <summary>
    /// La roca rompe sus frutos y queda desactivada por el resto de la partida (Acción 2, GDD 16.7).
    /// Suena su ruptura a través de <see cref="MonsterAudioGateway"/> (S5-10, Escenario 4). Idempotente:
    /// la segunda llamada no vuelve a sonar el golpe.
    /// </summary>
    public void Break()
    {
        if (IsBroken)
        {
            return;
        }

        IsBroken = true;
        MonsterAudioGateway.RockBreak();
    }
}
