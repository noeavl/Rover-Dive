using UnityEngine;

/// <summary>
/// Configuración de parámetros físicos del vehículo y calibración de marchas
/// según Vehiculo_Movimiento.cfg:
/// Marcha 2 = 50 N/s base (100%), Marcha 1 = 60%, Marcha 3 = 195%, Marcha N = 0%, Marcha R = 60% reversa.
/// </summary>
[CreateAssetMenu(fileName = "VehicleMovementSettings", menuName = "Rover-Dive/Vehicle/Movement Settings")]
public class VehicleMovementSettings : ScriptableObject
{
    [Header("Velocidades y Aceleraciones Base")]
    [Tooltip("Velocidad lineal base alcanzada en Marcha 2 (m/s).")]
    [SerializeField] private float baseSpeed = 5.0f;

    [Tooltip("Velocidad angular base alcanzada en Marcha 2 al rotar sobre su eje Y (grados/s).")]
    [SerializeField] private float baseTurnSpeed = 45.0f;

    [Tooltip("Tasa de aceleración lineal para alcanzar la velocidad objetivo (m/s²).")]
    [SerializeField] private float acceleration = 12.0f;

    [Tooltip("Tasa de aceleración angular para alcanzar la rotación objetivo (grados/s²).")]
    [SerializeField] private float angularAcceleration = 90.0f;

    [Header("Fuerzas Base (Compatibilidad)")]
    [Tooltip("Fuerza lineal base aplicada en Marcha 2 (Newtons).")]
    [SerializeField] private float baseForce = 50f;

    [Tooltip("Torque angular base aplicado en Marcha 2 al rotar sobre su eje (Newton-metros).")]
    [SerializeField] private float baseTorque = 40f;

    [Tooltip("Factor de amortiguación para suprimir la velocidad lateral (control de tanque estricto).")]
    [SerializeField] private float lateralDamping = 20.0f;

    public float BaseSpeed => baseSpeed;
    public float BaseTurnSpeed => baseTurnSpeed;
    public float Acceleration => acceleration;
    public float AngularAcceleration => angularAcceleration;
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

    /// <summary>
    /// Calcula la velocidad lineal objetivo (m/s) en el eje longitudinal
    /// según la marcha seleccionada y la dirección de la palanca.
    /// </summary>
    public float CalculateTargetLinearSpeed(Marcha marcha, DireccionPalanca direccion)
    {
        if (marcha == Marcha.Reversa)
        {
            return -baseSpeed * GetSpeedMultiplier(Marcha.Reversa);
        }

        if (marcha == Marcha.N)
        {
            return 0f;
        }

        float mult = GetSpeedMultiplier(marcha);
        return direccion switch
        {
            DireccionPalanca.Frente => baseSpeed * mult,
            DireccionPalanca.Detras => -baseSpeed * mult,
            _ => 0f
        };
    }

    /// <summary>
    /// Calcula la velocidad angular objetivo (°/s) en el eje yaw
    /// según la marcha seleccionada y la dirección de la palanca.
    /// </summary>
    public float CalculateTargetAngularSpeed(Marcha marcha, DireccionPalanca direccion)
    {
        if (marcha == Marcha.Reversa || marcha == Marcha.N)
        {
            return 0f;
        }

        float mult = GetSpeedMultiplier(marcha);
        return direccion switch
        {
            DireccionPalanca.Derecha => baseTurnSpeed * mult,
            DireccionPalanca.Izquierda => -baseTurnSpeed * mult,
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
