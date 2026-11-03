using UnityEngine;

/// <summary>
/// Controlador físico de locomoción tipo tanque para el vehículo rover (S2-02).
/// Aplica un modelo cinemático-dinámico suave sobre el Rigidbody según la Marcha
/// y la DireccionPalanca seleccionadas, preservando la gravedad natural en Y,
/// eliminando la deriva lateral en X y asignando el material físico antifricción.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class VehicleMovementController : MonoBehaviour
{
    [Header("Configuración")]
    [Tooltip("Ajustes de velocidades, aceleraciones y multiplicadores de marcha del vehículo.")]
    [SerializeField] private VehicleMovementSettings settings;

    [Tooltip("Material físico antifricción asignado al colisionador del chasis.")]
    [SerializeField] private PhysicsMaterial vehiclePhysicMaterial;

    [Header("Mandos Asociados")]
    [Tooltip("Controlador de la palanca de marchas (aceleración).")]
    [SerializeField] private GearLeverController gearLever;

    [Tooltip("Controlador de la palanca de dirección.")]
    [SerializeField] private DirectionLeverController directionLever;

    private Rigidbody rb;
    private Marcha currentMarcha = Marcha.N;
    private DireccionPalanca currentDirection = DireccionPalanca.Ninguna;

    private bool isGearSubscribed = false;
    private bool isDirectionSubscribed = false;

    public Rigidbody Rigidbody => rb != null ? rb : (rb = GetComponent<Rigidbody>());

    public VehicleMovementSettings Settings
    {
        get => settings != null ? settings : (settings = ScriptableObject.CreateInstance<VehicleMovementSettings>());
        set => settings = value;
    }

    public PhysicsMaterial VehiclePhysicMaterial
    {
        get => vehiclePhysicMaterial;
        set => vehiclePhysicMaterial = value;
    }

    public GearLeverController GearLever
    {
        get => gearLever;
        set => gearLever = value;
    }

    public DirectionLeverController DirectionLever
    {
        get => directionLever;
        set => directionLever = value;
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
        EnsureLeversFound();
        SubscribeEvents();
        SyncLeverStates();
    }

    private void OnEnable()
    {
        EnsureLeversFound();
        SubscribeEvents();
        SyncLeverStates();
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
    }

    private void Update()
    {
        if (!isGearSubscribed && gearLever != null && gearLever.GearLever != null)
        {
            gearLever.GearLever.OnLeverChanged -= HandleGearChanged;
            gearLever.GearLever.OnLeverChanged += HandleGearChanged;
            isGearSubscribed = true;
            currentMarcha = GearLeverController.GetMarchaForIndex(gearLever.GearLever.CurrentNotch);
        }
    }

    private void FixedUpdate()
    {
        ApplyMovementStep(Time.fixedDeltaTime);
    }

    /// <summary>
    /// Vincula explícitamente los controladores de palancas y sincroniza sus estados iniciales.
    /// </summary>
    public void BindLevers(GearLeverController gear, DirectionLeverController direction)
    {
        UnsubscribeEvents();
        gearLever = gear;
        directionLever = direction;
        SubscribeEvents();
        SyncLeverStates();
    }

    /// <summary>
    /// Localiza automáticamente los controladores de palanca en la jerarquía del vehículo o en la escena.
    /// </summary>
    public void EnsureLeversFound()
    {
        if (gearLever == null)
        {
            gearLever = GetComponentInChildren<GearLeverController>(true);
            if (gearLever == null)
            {
                gearLever = Object.FindFirstObjectByType<GearLeverController>();
            }
        }

        if (directionLever == null)
        {
            directionLever = GetComponentInChildren<DirectionLeverController>(true);
            if (directionLever == null)
            {
                directionLever = Object.FindFirstObjectByType<DirectionLeverController>();
            }
        }
    }

    /// <summary>
    /// Sincroniza la marcha y dirección actuales según el estado reportado por las palancas.
    /// </summary>
    public void SyncLeverStates()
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

    private void SubscribeEvents()
    {
        if (gearLever != null && gearLever.GearLever != null)
        {
            gearLever.GearLever.OnLeverChanged -= HandleGearChanged;
            gearLever.GearLever.OnLeverChanged += HandleGearChanged;
            isGearSubscribed = true;
        }

        if (directionLever != null)
        {
            directionLever.OnDirectionChanged -= HandleDirectionChanged;
            directionLever.OnDirectionChanged += HandleDirectionChanged;
            isDirectionSubscribed = true;
        }
    }

    private void UnsubscribeEvents()
    {
        if (gearLever != null && gearLever.GearLever != null && isGearSubscribed)
        {
            gearLever.GearLever.OnLeverChanged -= HandleGearChanged;
            isGearSubscribed = false;
        }

        if (directionLever != null && isDirectionSubscribed)
        {
            directionLever.OnDirectionChanged -= HandleDirectionChanged;
            isDirectionSubscribed = false;
        }
    }

    private void HandleGearChanged(int notchIndex)
    {
        currentMarcha = GearLeverController.GetMarchaForIndex(notchIndex);
    }

    private void HandleDirectionChanged(DireccionPalanca direction)
    {
        currentDirection = direction;
    }

    /// <summary>
    /// Configura las restricciones, interpolación y detección continua del Rigidbody,
    /// y asigna el material físico antifricción al BoxCollider si está presente.
    /// </summary>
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

        BoxCollider boxCol = GetComponent<BoxCollider>();
        if (boxCol != null)
        {
            if (vehiclePhysicMaterial == null)
            {
#if UNITY_EDITOR
                vehiclePhysicMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Materials/Physics/PM_Rover_Vehicle.physicMaterial");
#endif
            }

            if (vehiclePhysicMaterial != null)
            {
                boxCol.sharedMaterial = vehiclePhysicMaterial;
            }
        }
    }

    /// <summary>
    /// Ejecuta un paso de simulación motriz aplicando velocidades directas sobre el Rigidbody
    /// según la marcha y dirección seleccionadas, preservando la gravedad en Y y amortiguando
    /// la velocidad lateral en X para un comportamiento de tanque estable.
    /// </summary>
    public void ApplyMovementStep(float fixedDeltaTime)
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (settings == null) settings = Settings;
        if (rb == null || settings == null) return;

        // 1. Obtener velocidades objetivo lineal (longitudinal) y angular (yaw) según la calibración de marcha y dirección
        float targetSpeed = settings.CalculateTargetLinearSpeed(currentMarcha, currentDirection);
        float targetAngularDeg = settings.CalculateTargetAngularSpeed(currentMarcha, currentDirection);

        // 2. Descomposición de la velocidad lineal actual
        float currentFwd = Vector3.Dot(rb.linearVelocity, transform.forward);
        float currentLat = Vector3.Dot(rb.linearVelocity, transform.right);
        float currentY = rb.linearVelocity.y; // Se preserva intacta para que la gravedad actúe con naturalidad

        // 3. Suavizado de velocidad longitudinal y supresión de deriva lateral de tanque
        float newFwd = Mathf.MoveTowards(currentFwd, targetSpeed, settings.Acceleration * fixedDeltaTime);
        float newLat = Mathf.MoveTowards(currentLat, 0f, settings.LateralDamping * fixedDeltaTime);

        // 4. Asignación directa de la nueva velocidad lineal conservando la componente vertical
        rb.linearVelocity = transform.forward * newFwd + transform.right * newLat + Vector3.up * currentY;

        // 5. Suavizado de la velocidad angular en el eje Yaw (rotación sobre Y en grados/s convertida a radianes/s)
        float currentYawDeg = rb.angularVelocity.y * Mathf.Rad2Deg;
        float newYawSpeed = Mathf.MoveTowards(currentYawDeg, targetAngularDeg, settings.AngularAcceleration * fixedDeltaTime);
        rb.angularVelocity = new Vector3(0f, newYawSpeed * Mathf.Deg2Rad, 0f);
    }
}
