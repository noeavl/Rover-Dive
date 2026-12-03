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

    [Header("Límite de terreno (cierre S6)")]
    [Tooltip("Capas que cuentan como suelo firme para detectar el borde que detiene al vehículo.")]
    [SerializeField] private LayerMask terrainLayers = ~0;

    [Tooltip("Holgura (m) por delante de la huella con la que se sondea el borde del terreno firme.")]
    [SerializeField, Min(0f)] private float limitEdgeMargin = TerrainLimit.DefaultEdgeMargin;

    private Rigidbody rb;
    private BoxCollider chasis;
    private Marcha currentMarcha = Marcha.N;
    private DireccionPalanca currentDirection = DireccionPalanca.Ninguna;

    private bool isGearSubscribed = false;
    private bool isDirectionSubscribed = false;

    // Estado de ejecución, no dato de autoría: lo gobierna VehiclePowerController y nunca se serializa,
    // para que una escena o un prefab no puedan quedar guardados con el vehículo apagado.
    private bool propulsionEnabled = true;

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

    /// <summary>
    /// True si el borde del terreno firme detuvo al vehículo en el último <see cref="ApplyMovementStep"/>.
    /// Lo lee el aviso de tope (<see cref="VehicleTerrainGuard"/>) para no mirar el suelo por su cuenta.
    /// </summary>
    public bool BlockedByLimitThisStep { get; private set; }

    /// <summary>Colisionador del chasis, del que sale la huella que se sondea contra el borde del terreno.</summary>
    private BoxCollider Chassis => chasis ??= GetComponent<BoxCollider>();

    /// <summary>
    /// Permite o suprime la propulsión del vehículo sin bloquear las palancas (S4-02 revisado): con
    /// energía 0 el vehículo queda apagado y las palancas de marchas y dirección se pueden seguir
    /// moviendo —decisión de PM—, pero <see cref="ApplyMovementStep"/> resuelve entonces como
    /// <see cref="Marcha.N"/> + <see cref="DireccionPalanca.Ninguna"/>, que anula de golpe la velocidad
    /// lineal y angular conservando la gravedad en Y. La marcha y la dirección seleccionadas no se
    /// modifican, de modo que al volver la energía el vehículo retoma exactamente lo que el jugador
    /// había dejado puesto.
    ///
    /// No se desactiva el componente (como sí hace <see cref="VehicleTerrainGuard"/> al destruirlo por
    /// caída) porque eso detendría <c>FixedUpdate</c> y dejaría la velocidad residual congelada.
    /// Queda un único paso de física de inercia: la energía llega a 0 durante <c>Update</c>, cuando el
    /// <c>FixedUpdate</c> de ese frame ya corrió; el siguiente paso ya anula la velocidad.
    /// </summary>
    public bool PropulsionEnabled
    {
        get => propulsionEnabled;
        set => propulsionEnabled = value;
    }

    // Estado de ejecución, no dato de autoría: lo gobierna VehicleNoClipController y nunca se
    // serializa. Mientras está activo, FixedUpdate no ejecuta el paso motriz: el vehículo lo mueve
    // el controlador de no-clip con el Rigidbody en modo cinemático.
    private bool externalControlActive;

    /// <summary>True mientras un control externo (modo no-clip) gobierna el Rigidbody y el paso motriz no debe correr.</summary>
    public bool ExternalControlActive
    {
        get => externalControlActive;
        set => externalControlActive = value;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        EnforceRigidbodySetup();

        currentMarcha = Marcha.N;
        currentDirection = DireccionPalanca.Ninguna;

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

        // Diagnóstico: tecla 0 activa/desactiva logs de movimiento en consola
        if (UnityEngine.InputSystem.Keyboard.current != null &&
            (UnityEngine.InputSystem.Keyboard.current.digit0Key.wasPressedThisFrame ||
             UnityEngine.InputSystem.Keyboard.current.numpad0Key.wasPressedThisFrame))
        {
            debugMovementLogs = !debugMovementLogs;
            string estado = debugMovementLogs ? "<color=cyan>ACTIVADOS</color>" : "<color=grey>DESACTIVADOS</color>";
            Debug.Log($"[MovDiag] Logs de diagnóstico de movimiento: {estado} (Tecla 0).");
        }
    }

    private void FixedUpdate()
    {
        // El modo no-clip gobierna el Rigidbody: ni el paso motriz ni la detección de movimiento
        // externo deben correr, o pelearían por la pose del vehículo.
        if (externalControlActive) return;

        if (ConsumeExternalSceneMove(ExternalMoveThreshold)) return;
        ApplyMovementStep(Time.fixedDeltaTime);
    }

    // Umbral (m) por encima del cual un cambio del Transform se interpreta como un movimiento externo
    // (arrastre del gizmo en la pestaña Scene), no como la simulación física normal.
    private const float ExternalMoveThreshold = 0.5f;

    // Última pose autoritativa del Transform registrada por el controlador, para distinguir un salto
    // externo del gizmo del movimiento continuo de la física.
    private Vector3 lastBodyPosition;
    private bool hasLastBodyPosition;

    /// <summary>
    /// Detecta un reposicionamiento externo del vehículo (arrastre con el gizmo de la pestaña Scene)
    /// comparando el Transform con la última pose registrada. Si el salto supera <paramref name="threshold"/>,
    /// teletransporta el Rigidbody a la pose del Transform, anula las velocidades y devuelve
    /// <c>true</c> para que el llamador omita el paso motriz de ese frame; la física reanuda después
    /// (la gravedad vuelve a actuar). Devuelve <c>false</c> en el caso normal y en la primera llamada,
    /// que solo establece la línea base.
    /// </summary>
    public bool ConsumeExternalSceneMove(float threshold)
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (rb == null) return false;

        if (!hasLastBodyPosition)
        {
            lastBodyPosition = transform.position;
            hasLastBodyPosition = true;
            return false;
        }

        float gap = Vector3.Distance(transform.position, lastBodyPosition);
        if (gap <= threshold)
        {
            lastBodyPosition = transform.position;
            return false;
        }

        rb.position = transform.position;
        rb.rotation = transform.rotation;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        lastBodyPosition = transform.position;
        return true;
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
    /// Si las palancas no están asignadas o no definen muescas, garantiza Marcha.N y DireccionPalanca.Ninguna.
    /// </summary>
    public void SyncLeverStates()
    {
        if (gearLever != null && gearLever.GearLever != null)
        {
            currentMarcha = GearLeverController.GetMarchaForIndex(gearLever.GearLever.CurrentNotch);
        }
        else
        {
            currentMarcha = Marcha.N;
        }

        if (directionLever != null)
        {
            currentDirection = directionLever.CurrentDirection;
        }
        else
        {
            currentDirection = DireccionPalanca.Ninguna;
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

        // --- CONEXIÓN CON EL AUDIO (HU S2-05) ---
        // Con la energía en 0 la palanca se mueve, pero el motor no debe arrancar: el aviso de marcha
        // solo suena si la propulsión sigue viva.
        if (propulsionEnabled && CabinAudioController.Instance != null)
        {
            CabinAudioController.Instance.SetMarcha(currentMarcha);
        }
        // --------------------------------------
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

    // Diagnóstico temporal: activa con la tecla 0 para imprimir los valores de marcha, dirección y velocidad objetivo.
    private bool debugMovementLogs = false;
    private float debugLogTimer = 0f;
    private const float DebugLogInterval = 0.5f;

    /// <summary>
    /// Ejecuta un paso de simulación motriz según la marcha y dirección seleccionadas,
    /// suavizando el eje activo, preservando la gravedad en Y y amortiguando la velocidad
    /// lateral para un comportamiento de tanque estable.
    /// </summary>
    public void ApplyMovementStep(float fixedDeltaTime)
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (settings == null) settings = Settings;
        if (rb == null || settings == null) return;

        // Con el vehículo apagado por energía 0 (S4-02) se resuelve el paso como si la palanca
        // estuviera en N y la de dirección en reposo. Nunca se retorna antes de tiempo: la rama sin
        // acción es la que anula la velocidad residual.
        Marcha marcha = propulsionEnabled ? currentMarcha : Marcha.N;
        DireccionPalanca direccion = propulsionEnabled ? currentDirection : DireccionPalanca.Ninguna;

        // 1. Obtener velocidades objetivo lineal (longitudinal) y angular (yaw) según la calibración de marcha y dirección
        float targetSpeed = settings.CalculateTargetLinearSpeed(marcha, direccion);
        float targetAngularDeg = settings.CalculateTargetAngularSpeed(marcha, direccion);

        // Diagnóstico: imprime marcha activa, multiplicadores y velocidades objetivo (Tecla 0)
        if (debugMovementLogs)
        {
            debugLogTimer += fixedDeltaTime;
            if (debugLogTimer >= DebugLogInterval)
            {
                debugLogTimer = 0f;
                string power = propulsionEnabled ? string.Empty : " | APAGADO (energía 0)";
                Debug.Log($"[MovDiag] Marcha={marcha} Dir={direccion} | turnMult={settings.GetTurnSpeedMultiplier(marcha):F2} speedMult={settings.GetSpeedMultiplier(marcha):F2} | targetSpeed={targetSpeed:F2} targetAngDeg={targetAngularDeg:F2} | angVel.y={rb.angularVelocity.y * Mathf.Rad2Deg:F2}°/s{power}");
            }
        }

        // Resolver cada paso como una única acción: las velocidades residuales no pueden
        // combinar una orden nueva con la anterior. La componente vertical queda intacta
        // para que la gravedad y las colisiones sigan actuando con normalidad.
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = Vector3.forward;
        }

        Vector3 right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
        if (right.sqrMagnitude < 0.0001f)
        {
            right = Vector3.right;
        }

        float currentY = rb.linearVelocity.y;
        bool hasLinearAction = !Mathf.Approximately(targetSpeed, 0f);
        bool hasTurnAction = !Mathf.Approximately(targetAngularDeg, 0f);

        if (hasLinearAction)
        {
            float currentForward = Vector3.Dot(rb.linearVelocity, forward);
            float currentRight = Vector3.Dot(rb.linearVelocity, right);

            float accelerationStep = settings.Acceleration * fixedDeltaTime;
            float lateralDampingStep = settings.LateralDamping * fixedDeltaTime;
            float newForward = Mathf.MoveTowards(currentForward, targetSpeed, accelerationStep);
            float newRight = Mathf.MoveTowards(currentRight, 0f, lateralDampingStep);

            rb.linearVelocity = forward * newForward + right * newRight + Vector3.up * currentY;

            // Una traslación cancela el yaw residual inmediatamente.
            rb.angularVelocity = Vector3.zero;
        }
        else
        {
            // N y los estados sin traslación frenan progresivamente hacia el reposo.
            // Un giro también debe detener la velocidad lineal antes de suavizar su yaw.
            float currentForwardBrake = Vector3.Dot(rb.linearVelocity, forward);
            float currentRightBrake   = Vector3.Dot(rb.linearVelocity, right);
            float decStep      = settings.Deceleration   * fixedDeltaTime;
            float latDecStep   = settings.LateralDamping * fixedDeltaTime;
            float newFwdBrake  = Mathf.MoveTowards(currentForwardBrake, 0f, decStep);
            float newRightBrake = Mathf.MoveTowards(currentRightBrake, 0f, latDecStep);
            rb.linearVelocity  = forward * newFwdBrake + right * newRightBrake + Vector3.up * currentY;

            if (hasTurnAction)
            {
                float currentYawDeg = rb.angularVelocity.y * Mathf.Rad2Deg;

                // Si la nueva orden angular invierte el sentido de giro, se suprime de inmediato
                // el giro opuesto previo para acelerar en el sentido ordenado.
                if ((targetAngularDeg < 0f && currentYawDeg > 0f) || (targetAngularDeg > 0f && currentYawDeg < 0f))
                {
                    currentYawDeg = 0f;
                }

                float turnAcceleration = settings.GetAngularAcceleration(marcha);
                float newYawSpeed = Mathf.MoveTowards(
                    currentYawDeg,
                    targetAngularDeg,
                    turnAcceleration * fixedDeltaTime);
                rb.angularVelocity = new Vector3(0f, newYawSpeed * Mathf.Deg2Rad, 0f);
            }
            else
            {
                float currentYawDegBrake = rb.angularVelocity.y * Mathf.Rad2Deg;
                float angDecStep = settings.AngularDeceleration * fixedDeltaTime;
                float newYawBrake = Mathf.MoveTowards(currentYawDegBrake, 0f, angDecStep);
                rb.angularVelocity = new Vector3(0f, newYawBrake * Mathf.Deg2Rad, 0f);
            }
        }

        // El borde del terreno firme detiene el paso motriz: si avanzar con la velocidad horizontal actual
        // sacaría la huella del vehículo del suelo firme, se anula la velocidad horizontal y se conserva la
        // gravedad en Y. El giro (rb.angularVelocity) no se toca: sobre el filo todavía puede orientarse
        // para buscar una salida. Corre al final del paso para que las pruebas que llaman a este método lo
        // hereden sin wiring nuevo.
        Vector3 horizontal = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        BlockedByLimitThisStep = TerrainLimit.Blocks(transform, Chassis, horizontal, terrainLayers, limitEdgeMargin);
        if (BlockedByLimitThisStep)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
        }
    }
}
