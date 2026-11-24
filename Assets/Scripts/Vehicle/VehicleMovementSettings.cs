using UnityEngine;

/// <summary>
/// Configuración de parámetros físicos del vehículo y calibración de marchas:
/// Marcha 2 = velocidad normal base (51.2% lineal, 80% rotación), Marcha 1 = 25%, Marcha 3 = 84% lineal hacia delante (221.184% rotación), Marcha N = 0%, Marcha R = 50% reversa.
/// Multiplicadores de rotación: Marcha 1 = 25% → 11.25 °/s, Marcha 2 = 80% → 36.00 °/s, Marcha 3 = 221.184% → 99.5328 °/s.
/// </summary>
[CreateAssetMenu(fileName = "VehicleMovementSettings", menuName = "Rover-Dive/Vehicle/Movement Settings")]
public class VehicleMovementSettings : ScriptableObject
{
    private enum MovimientoObjetivo
    {
        Ninguno,
        Avance,
        Retroceso,
        GiroDerecha,
        GiroIzquierda
    }

    [Header("Velocidades y Aceleraciones Base")]
    [Tooltip("Velocidad lineal base alcanzada en Marcha 2 (m/s).")]
    [SerializeField] private float baseSpeed = 5.0f;

    [Tooltip("Velocidad angular base alcanzada en Marcha 2 al rotar sobre su eje Y (grados/s).")]
    [SerializeField] private float baseTurnSpeed = 45.0f;

    [Tooltip("Tasa de aceleración lineal para alcanzar la velocidad objetivo (m/s²).")]
    [SerializeField] private float acceleration = 12.0f;

    [Tooltip("Tasa de aceleración angular para alcanzar la rotación objetivo (grados/s²).")]
    [SerializeField] private float angularAcceleration = 90.0f;

    [Tooltip("Tasa de desaceleración lineal al frenar o soltar la palanca (m/s²).")]
    [SerializeField] private float deceleration = 12.0f;

    [Tooltip("Tasa de desaceleración angular al soltar el giro (°/s²).")]
    [SerializeField] private float angularDeceleration = 90.0f;

    [Header("Fuerzas Base (Compatibilidad)")]
    [Tooltip("Fuerza lineal base aplicada en Marcha 2 (Newtons).")]
    [SerializeField] private float baseForce = 50f;

    [Tooltip("Torque angular base aplicado en Marcha 2 al rotar sobre su eje (Newton-metros).")]
    [SerializeField] private float baseTorque = 40f;

    [Tooltip("Factor de amortiguación para suprimir la velocidad lateral (control de tanque estricto).")]
    [SerializeField] private float lateralDamping = 20.0f;

    [Header("Multiplicadores de Velocidad Lineal por Marcha")]
    [Tooltip("Multiplicador de velocidad lineal en Marcha 1 (25%).")]
    [SerializeField] private float speedMultiplierUno = 0.25f;

    [Tooltip("Multiplicador de velocidad lineal en Marcha 2 (51.2%, 20% más lenta que su valor actual).")]
    [SerializeField] private float speedMultiplierDos = 0.512f;

    [Tooltip("Multiplicador de velocidad lineal hacia delante en Marcha 3 (84%, 30% más lento que su velocidad anterior).")]
    [SerializeField] private float speedMultiplierTres = 0.84f;

    [Tooltip("Multiplicador de velocidad lineal en Marcha Reversa (50%).")]
    [SerializeField] private float speedMultiplierReversa = 0.50f;

    [Header("Multiplicadores de Rotación por Marcha")]
    [Tooltip("Multiplicador de velocidad angular en Marcha 1 (25%).")]
    [SerializeField] private float turnMultiplierUno = 0.25f;

    [Tooltip("Multiplicador de velocidad angular en Marcha 2 (80%).")]
    [SerializeField] private float turnMultiplierDos = 0.80f;

    [Tooltip("Multiplicador de velocidad angular en Marcha 3 (221.184%, equivalente a 1/2 de su velocidad angular anterior).")]
    [SerializeField] private float turnMultiplierTres = 2.21184f;

    [Tooltip("Aceleración angular específica de Marcha 3 al girar (grados/s²).")]
    [SerializeField] private float turnAccelerationTres = 600.0f;

    public float BaseSpeed => baseSpeed;
    public float BaseTurnSpeed => baseTurnSpeed;
    public float Acceleration => acceleration;
    public float AngularAcceleration => angularAcceleration;
    public float Deceleration => deceleration;
    public float AngularDeceleration => angularDeceleration;
    public float BaseForce => baseForce;
    public float BaseTorque => baseTorque;
    public float LateralDamping => lateralDamping;
    public float TurnAccelerationTres => turnAccelerationTres;

    public float GetSpeedMultiplier(Marcha marcha)
    {
        return marcha switch
        {
            Marcha.N => 0f,
            Marcha.Uno => speedMultiplierUno,
            Marcha.Dos => speedMultiplierDos,
            Marcha.Tres => speedMultiplierTres,
            Marcha.Reversa => speedMultiplierReversa,
            _ => 0f
        };
    }

    public float GetTurnSpeedMultiplier(Marcha marcha)
    {
        return marcha switch
        {
            Marcha.N => 0f,
            Marcha.Uno => turnMultiplierUno,
            Marcha.Dos => turnMultiplierDos,
            Marcha.Tres => turnMultiplierTres,
            Marcha.Reversa => 0f,
            _ => 0f
        };
    }

    public float GetAngularAcceleration(Marcha marcha)
    {
        return marcha switch
        {
            Marcha.Tres => turnAccelerationTres,
            _ => angularAcceleration
        };
    }

    /// <summary>
    /// Calcula la velocidad lineal objetivo (m/s) en el eje longitudinal
    /// según la marcha seleccionada y la dirección de la palanca.
    /// </summary>
    public float CalculateTargetLinearSpeed(Marcha marcha, DireccionPalanca direccion)
    {
        float mult = GetSpeedMultiplier(marcha);
        return ResolveMovement(marcha, direccion) switch
        {
            MovimientoObjetivo.Avance => baseSpeed * mult,
            MovimientoObjetivo.Retroceso => -baseSpeed * mult,
            _ => 0f
        };
    }

    /// <summary>
    /// Calcula la velocidad angular objetivo (°/s) en el eje yaw
    /// según la marcha seleccionada y la dirección de la palanca.
    /// </summary>
    public float CalculateTargetAngularSpeed(Marcha marcha, DireccionPalanca direccion)
    {
        float mult = GetTurnSpeedMultiplier(marcha);
        return ResolveMovement(marcha, direccion) switch
        {
            MovimientoObjetivo.GiroDerecha => baseTurnSpeed * mult,
            MovimientoObjetivo.GiroIzquierda => -baseTurnSpeed * mult,
            _ => 0f
        };
    }

    public Vector3 CalculateLinearForce(Marcha marcha, DireccionPalanca direccion, Vector3 forward)
    {
        float mult = GetSpeedMultiplier(marcha);
        return ResolveMovement(marcha, direccion) switch
        {
            MovimientoObjetivo.Avance => forward * (baseForce * mult),
            MovimientoObjetivo.Retroceso => -forward * (baseForce * mult),
            _ => Vector3.zero
        };
    }

    public Vector3 CalculateAngularTorque(Marcha marcha, DireccionPalanca direccion, Vector3 up)
    {
        float mult = GetTurnSpeedMultiplier(marcha);
        return ResolveMovement(marcha, direccion) switch
        {
            MovimientoObjetivo.GiroDerecha => up * (baseTorque * mult),
            MovimientoObjetivo.GiroIzquierda => -up * (baseTorque * mult),
            _ => Vector3.zero
        };
    }

    private MovimientoObjetivo ResolveMovement(Marcha marcha, DireccionPalanca direccion)
    {
        if (marcha == Marcha.N)
        {
            return MovimientoObjetivo.Ninguno;
        }

        if (marcha == Marcha.Reversa)
        {
            return MovimientoObjetivo.Retroceso;
        }

        return direccion switch
        {
            DireccionPalanca.Frente => MovimientoObjetivo.Avance,
            DireccionPalanca.Detras => MovimientoObjetivo.Ninguno,
            DireccionPalanca.Derecha => MovimientoObjetivo.GiroDerecha,
            DireccionPalanca.Izquierda => MovimientoObjetivo.GiroIzquierda,
            _ => MovimientoObjetivo.Ninguno
        };
    }
}
