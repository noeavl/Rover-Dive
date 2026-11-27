using System;
using UnityEngine;

/// <summary>
/// La Roca (S4-07, GDD 16.7): objeto único del nivel 2, estático, reactivo y con Atracción propia.
/// <list type="bullet">
/// <item>Es un obstáculo infranqueable (<see cref="TerrainObstacle"/>, S4-05): el vehículo choca y el Sensor
/// Frente la marca con X.</item>
/// <item>Es un objeto Reactivo: fijo, no se desplaza aunque el vehículo choque con ella (su
/// <see cref="TerrainObstacle"/> vuelve cinemático cualquier Rigidbody) y el monstruo no tiene collider.</item>
/// <item>Tiene su propia Atracción (<see cref="AttractionBody"/>, configurada en
/// <c>StreamingAssets/Config/Attraction/LaRoca.json</c>, S5-05): máximo base 24 y Área circular de 120 m;
/// cada turno de 9–13 s su máximo sube o baja 10 al azar (recortado a 1–100) y, al cambiar, genera un
/// 300 % más rápido hasta alcanzarlo. Respeta las reglas globales del contrato (S5-01): autorregulación
/// 1 u/2 s y drenaje hasta 1 con un Interesado dentro.</item>
/// <item>Sabe cuándo el vehículo está dentro de su Área (<see cref="VehicleEnteredArea"/>,
/// <see cref="VehicleExitedArea"/>), para que el monstruo de S5 la use como señuelo.</item>
/// </list>
/// Las acciones de la roca sobre el monstruo llegan con S5-06, enganchadas a <see cref="TurnCompleted"/>.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AttractionBody), typeof(TerrainObstacle))]
public class LaRoca : MonoBehaviour
{
    private AttractionBody attraction;
    private Transform vehicle;

    /// <summary>True mientras el vehículo está dentro del Área de Atracción de la roca.</summary>
    public bool IsVehicleInArea { get; private set; }

    /// <summary>El vehículo entra en el Área de Atracción de la roca.</summary>
    public event Action<LaRoca> VehicleEnteredArea;

    /// <summary>El vehículo sale del Área de Atracción de la roca.</summary>
    public event Action<LaRoca> VehicleExitedArea;

    public AttractionBody Attraction => attraction != null ? attraction : (attraction = GetComponent<AttractionBody>());

    /// <summary>Se invoca al terminar cada turno de la roca (S5-05); S5-06 engancha aquí sus acciones.</summary>
    public event Action<LaRoca> TurnCompleted;

    private void OnEnable()
    {
        if (Attraction != null)
        {
            Attraction.TurnCompleted += HandleTurnCompleted;
        }
    }

    private void OnDisable()
    {
        if (Attraction != null)
        {
            Attraction.TurnCompleted -= HandleTurnCompleted;
        }
    }

    private void HandleTurnCompleted(AttractionBody body)
    {
        TurnCompleted?.Invoke(this);
    }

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
}
