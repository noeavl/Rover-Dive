using UnityEngine;

/// <summary>
/// Configuración de parámetros físicos del vehículo y calibración de marchas
/// según Vehiculo_Movimiento.cfg:
/// Marcha 2 = 50 N/s base (100%), Marcha 1 = 60%, Marcha 3 = 195%, Marcha N = 0%, Marcha R = 60% reversa.
/// </summary>
[CreateAssetMenu(fileName = "VehicleMovementSettings", menuName = "Rover-Dive/Vehicle/Movement Settings")]
public class VehicleMovementSettings : ScriptableObject
{
    [Header("Fuerzas Base")]
    [Tooltip("Fuerza lineal base aplicada en Marcha 2 (Newtons).")]
    [SerializeField] private float baseForce = 50f;

    [Tooltip("Torque angular base aplicado en Marcha 2 al rotar sobre su eje (Newton-metros).")]
    [SerializeField] private float baseTorque = 40f;

    [Tooltip("Factor de amortiguación para suprimir la velocidad lateral (control de tanque estricto).")]
    [SerializeField] private float lateralDamping = 15f;

    public float BaseForce => baseForce;
    public float BaseTorque => baseTorque;
    public float LateralDamping => lateralDamping;

    public float GetSpeedMultiplier(Marcha marcha)
    {
        return marcha switch
        {
            Marcha.N => 0f,
            Marcha.Uno => 0.60f,
            Marcha.Dos => 1.00f,
            Marcha.Tres => 1.95f,
            Marcha.Reversa => 0.60f,
            _ => 0f
        };
    }

    public Vector3 CalculateLinearForce(Marcha marcha, DireccionPalanca direccion, Vector3 forward)
    {
        if (marcha == Marcha.Reversa)
        {
            return -forward * (baseForce * GetSpeedMultiplier(Marcha.Reversa));
        }

        if (marcha == Marcha.N)
        {
            return Vector3.zero;
        }

        float mult = GetSpeedMultiplier(marcha);
        return direccion switch
        {
            DireccionPalanca.Frente => forward * (baseForce * mult),
            DireccionPalanca.Detras => -forward * (baseForce * mult),
            _ => Vector3.zero
        };
    }

    public Vector3 CalculateAngularTorque(Marcha marcha, DireccionPalanca direccion, Vector3 up)
    {
        if (marcha == Marcha.Reversa || marcha == Marcha.N)
        {
            return Vector3.zero;
        }

        float mult = GetSpeedMultiplier(marcha);
        return direccion switch
        {
            DireccionPalanca.Derecha => up * (baseTorque * mult),
            DireccionPalanca.Izquierda => -up * (baseTorque * mult),
            _ => Vector3.zero
        };
    }
}
