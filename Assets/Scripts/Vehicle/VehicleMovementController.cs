using UnityEngine;

/// <summary>
/// Controlador físico de locomoción tipo tanque para el vehículo rover (S2-02).
/// Aplica fuerzas lineales y torques angulares sobre el Rigidbody según la Marcha
/// y la DireccionPalanca seleccionadas, asegurando colisión física y suprimiendo la deriva lateral.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class VehicleMovementController : MonoBehaviour
{
    [Header("Configuración")]
    [Tooltip("Ajustes de fuerzas y multiplicadores de marcha del vehículo.")]
    [SerializeField] private VehicleMovementSettings settings;

    [Header("Mandos Asociados")]
    [Tooltip("Controlador de la palanca de marchas (aceleración).")]
    [SerializeField] private GearLeverController gearLever;

    [Tooltip("Controlador de la palanca de dirección.")]
    [SerializeField] private DirectionLeverController directionLever;

    private Rigidbody rb;
    private Marcha currentMarcha = Marcha.N;
    private DireccionPalanca currentDirection = DireccionPalanca.Ninguna;

    public Rigidbody Rigidbody => rb != null ? rb : (rb = GetComponent<Rigidbody>());

    public VehicleMovementSettings Settings
    {
        get => settings;
        set => settings = value;
    }

    public Marcha CurrentMarcha
    {
        get => currentMarcha;
        set => currentMarcha = value;
    }

    public DireccionPalanca CurrentDirection
    {
        get => currentDirection;
        set => currentDirection = value;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        EnforceRigidbodySetup();

        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<VehicleMovementSettings>();
        }
    }

    private void Start()
    {
        if (gearLever != null && gearLever.GearLever != null)
        {
            currentMarcha = GearLeverController.GetMarchaForIndex(gearLever.GearLever.CurrentNotch);
        }

        if (directionLever != null)
        {
            currentDirection = directionLever.CurrentDirection;
        }
    }

    private void OnEnable()
    {
        SubscribeEvents();
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
    }

    public void BindLevers(GearLeverController gear, DirectionLeverController direction)
    {
        UnsubscribeEvents();
        gearLever = gear;
        directionLever = direction;
        SubscribeEvents();

        if (gearLever != null && gearLever.GearLever != null)
            currentMarcha = GearLeverController.GetMarchaForIndex(gearLever.GearLever.CurrentNotch);
        if (directionLever != null)
            currentDirection = directionLever.CurrentDirection;
    }

    private void SubscribeEvents()
    {
        if (gearLever != null && gearLever.GearLever != null)
            gearLever.GearLever.OnLeverChanged += HandleGearChanged;

        if (directionLever != null)
            directionLever.OnDirectionChanged += HandleDirectionChanged;
    }

    private void UnsubscribeEvents()
    {
        if (gearLever != null && gearLever.GearLever != null)
            gearLever.GearLever.OnLeverChanged -= HandleGearChanged;

        if (directionLever != null)
            directionLever.OnDirectionChanged -= HandleDirectionChanged;
    }

    private void HandleGearChanged(int notchIndex)
    {
        currentMarcha = GearLeverController.GetMarchaForIndex(notchIndex);
    }

    private void HandleDirectionChanged(DireccionPalanca direction)
    {
        currentDirection = direction;
    }

    public void EnforceRigidbodySetup()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.constraints |= RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
    }

    private void FixedUpdate()
    {
        ApplyMovementStep(Time.fixedDeltaTime);
    }

    /// <summary>
    /// Ejecuta un paso de simulación motriz aplicando fuerzas, torques y amortiguación lateral.
    /// </summary>
    public void ApplyMovementStep(float fixedDeltaTime)
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (rb == null || settings == null) return;

        // 1. Supresión estricta de deriva lateral (Control de Tanque)
        Vector3 localVel = transform.InverseTransformDirection(rb.linearVelocity);
        localVel.x = Mathf.MoveTowards(localVel.x, 0f, settings.LateralDamping * fixedDeltaTime);
        rb.linearVelocity = transform.TransformDirection(localVel);

        // 2. Fuerzas lineales (Avance / Retroceso)
        Vector3 force = settings.CalculateLinearForce(currentMarcha, currentDirection, transform.forward);
        if (force.sqrMagnitude > 1e-4f)
        {
            rb.AddForce(force, ForceMode.Force);
        }

        // 3. Torque angular (Rotación sobre eje propio Y)
        Vector3 torque = settings.CalculateAngularTorque(currentMarcha, currentDirection, transform.up);
        if (torque.sqrMagnitude > 1e-4f)
        {
            rb.AddTorque(torque, ForceMode.Force);
        }
    }
}
