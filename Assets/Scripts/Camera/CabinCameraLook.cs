using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Navegación perimetral de la cabina (4 paredes: 0°, 90°, 180°, 270°). Un cursor/retícula flotante se mueve con el mouse:
/// en la zona central (15%–85% del ancho) la cámara hace una inspección local amortiguada (Yaw ±18°, Pitch ±15°);
/// mantener el cursor en un borde lateral ~1/3 s gira 90° a la pared adyacente, con enfriamiento posterior.
/// No hay giro libre de 360° ni respuesta al teclado. Durante un drag (S1-04) cámara, cursor y hover quedan congelados.
/// El cursor del sistema queda bloqueado y oculto; la retícula se dibuja en OnGUI.
/// Pantallas de sensores (S3-03): la retícula resalta una <see cref="SensorScreen"/> y un clic acerca la vista a ella,
/// libera el cursor para el minijuego y suspende la navegación entre paredes hasta pulsar el botón inferior de salida.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CabinCameraLook : MonoBehaviour
{
    private const int WallCount = 4;

    [Header("Cursor")]
    [Tooltip("Píxeles de pantalla que avanza el cursor por píxel de movimiento del mouse a 1080p.")]
    [SerializeField] private float cursorSensitivity = 2f;

    [Header("Inspección local (zona central)")]
    [SerializeField, Range(0f, 90f)] private float maxLocalYaw = 18f;
    [SerializeField, Range(0f, 89f)] private float maxLocalPitch = 15f;

    [Tooltip("Pitch máximo hacia arriba (grados), para poder mirar el foco colgante del techo.")]
    [SerializeField, Range(0f, 89f)] private float maxLookUpPitch = 80f;

    [Tooltip("Tiempo de suavizado (s) de la inspección local; mayor = más amortiguada.")]
    [SerializeField] private float inspectSmoothTime = 0.15f;

    [Header("Giro entre paredes")]
    [Tooltip("Fracción del ancho de pantalla, en cada lado, que cuenta como borde lateral.")]
    [SerializeField, Range(0.01f, 0.4f)] private float edgeFraction = 0.10f;

    [Tooltip("Segundos de presión sostenida en el borde para confirmar el giro.")]
    [SerializeField] private float edgeHoldTime = 0.33f;

    [Tooltip("Duración aproximada (s) del giro de 90°.")]
    [SerializeField] private float turnSmoothTime = 0.12f;

    [Tooltip("Enfriamiento (s) tras iniciar un giro, durante el cual no se aceptan otros ni se mueve el cursor.")]
    [SerializeField] private float turnCooldown = 0.5f;

    [Header("Guías visuales")]
    [Tooltip("Dibuja las zonas de borde, la franja de inspección y el progreso del giro (ayuda de pruebas).")]
    [SerializeField] private bool showGuides = true;

    [Header("Interacción")]
    [Tooltip("Distancia máxima (metros) a la que la retícula detecta objetos interactuables.")]
    [SerializeField] private float maxInteractDistance = 3f;

    private const float ExitBarMaxWidth = 760f;
    private const float ExitBarWidthFraction = 0.62f;
    private const float ExitBarHeight = 44f;
    private const float ExitBarBottomMargin = 28f;

    // Tono del contorno de la cabina (el mismo de MenuGui.Highlight): la barra se enciende con él.
    private static readonly Color ExitBarHoverColor = new Color(0.55f, 0.95f, 1f, 1f);

    private Camera cam;
    private Vector2 cursor;            // Píxeles de pantalla, origen abajo-izquierda.
    private int wall;                  // Índice de pared activa (0 = Frente, 1 = Derecha, ...).
    private float baseYaw;             // Yaw animado hacia wall * 90.
    private float baseYawVelocity;
    private Vector2 localOffset;       // x = yaw local, y = pitch local (positivo = mirando abajo).
    private Vector2 localOffsetVelocity;
    private float edgeTimer;
    private int edgeDirection;
    private float cooldownLeft;
    private CabinInteractable hovered;
    private CabinInteractable dragged;

    // Modo instrumento (S3-03): la cámara solo sigue la transición/pose del instrumento; la retícula,
    // la inspección local, el giro entre paredes, el hover y el drag quedan suspendidos.
    private ICabinFocusTarget hoveredTarget;
    private ICabinFocusTarget focusedTarget;
    private ScreenFocusPhase focusPhase;
    private float focusProgress;       // 0..1 de la transición en curso.
    private float focusDuration;
    private Vector3 transitionFromPosition;
    private Quaternion transitionFromRotation;
    private Vector3 homeLocalPosition;
    private bool homeCached;

    // Estado de ejecución, no dato de autoría: lo gobierna VehiclePowerController y nunca se serializa.
    private bool manualActionsOnly;

    /// <summary>
    /// Con el vehículo apagado por energía 0 (S4-02 revisado) solo responden las acciones manuales de la
    /// pared trasera y las palancas: la retícula resalta y arrastra interactuables marcados con
    /// <see cref="CabinInteractable.WorksWithoutPower"/> —la manivela, la palanca de vaivén y las
    /// palancas de marchas y dirección (que se mueven sin propulsar ni encender el motor)— y ninguna
    /// pantalla de sensor se resalta ni se puede abrir. La cámara sigue girando entre paredes con
    /// normalidad: el jugador tiene que poder darse la vuelta hasta la manivela.
    /// </summary>
    public bool ManualActionsOnly
    {
        get => manualActionsOnly;
        set => manualActionsOnly = value;
    }

    // Estado de ejecución, no dato de autoría: lo gobierna VehicleNoClipController y nunca se
    // serializa. Mientras está activo, Update/OnGUI no navegan entre paredes ni dibujan la retícula:
    // el controlador de no-clip maneja el ratón y la pose de la cámara.
    private bool noClipActive;

    /// <summary>True mientras el modo no-clip controla la cámara y la navegación de cabina queda suspendida.</summary>
    public bool NoClipActive
    {
        get => noClipActive;
        set => noClipActive = value;
    }

    /// <summary>Fase actual del modo instrumento.</summary>
    public ScreenFocusPhase FocusPhase => focusPhase;

    /// <summary>True mientras la vista se acerca, está o se aleja de un instrumento de la cabina.</summary>
    public bool IsAtScreen => focusPhase != ScreenFocusPhase.None;

    /// <summary>True mientras la navegación entre paredes, la inspección local y el hover están suspendidos.</summary>
    public bool IsNavigationSuspended => IsAtScreen;

    /// <summary>True mientras el cursor del sistema está liberado para operar el minijuego o el manual.</summary>
    public bool IsCursorReleased => focusPhase == ScreenFocusPhase.Entering || focusPhase == ScreenFocusPhase.Focused;

    /// <summary>True mientras el botón inferior de salida está visible.</summary>
    public bool IsExitButtonVisible => IsCursorReleased;

    /// <summary>Instrumento al que está acercada (o se acerca/aleja) la vista.</summary>
    public ICabinFocusTarget FocusedTarget => focusedTarget;

    /// <summary>Pantalla de sensor a la que está acercada la vista, o null si es otro instrumento.</summary>
    public SensorScreen FocusedScreen => focusedTarget as SensorScreen;

    /// <summary>Instrumento resaltado por la retícula.</summary>
    public ICabinFocusTarget HoveredTarget => hoveredTarget;

    /// <summary>Pantalla de sensor resaltada por la retícula, o null si es otro instrumento.</summary>
    public SensorScreen HoveredScreen => hoveredTarget as SensorScreen;

    /// <summary>Interactuable resaltado por la retícula.</summary>
    public CabinInteractable HoveredInteractable => hovered;

    /// <summary>Interactuable que el jugador está arrastrando, o null si no hay arrastre en curso.</summary>
    public CabinInteractable DraggedInteractable => dragged;

    /// <summary>Índice de la pared activa (0 = Frente, 1 = Derecha, 2 = Atrás, 3 = Izquierda).</summary>
    public int CurrentWall => wall;

    /// <summary>
    /// Yaw actual del sillón en grados: el giro acumulado entre paredes más la inspección local. Es solo
    /// lectura —no toca el control ni sus límites (S6-04, Regla 4)— y existe para que el sonido del
    /// sillón siga el giro real de la vista. Se leen los dos campos que ya mueve <see cref="UpdateRotation"/>,
    /// no la rotación del transform: así la entrada y la salida de una pantalla de sensor no cuentan como giro.
    /// </summary>
    public float ViewYaw => baseYaw + localOffset.x;

    /// <summary>Posición de la retícula en píxeles de pantalla (origen abajo-izquierda).</summary>
    public Vector2 CursorPosition => cursor;

    private void Awake()
    {
        EnsureCamera();
        CacheHomePose();
        wall = Mathf.RoundToInt(transform.localEulerAngles.y / 90f) % WallCount;
        baseYaw = wall * 90f;
        cursor = ScreenCenter();
    }

    private void CacheHomePose()
    {
        if (homeCached)
            return;

        homeLocalPosition = transform.localPosition;
        homeCached = true;
    }

    private void Start()
    {
        EnsureCamera();
        cursor = ScreenCenter();
    }

    private void EnsureCamera()
    {
        if (cam == null)
            cam = GetComponent<Camera>();
        if (cam == null)
            cam = Camera.main;
        if (cam != null && !cam.enabled)
            cam.enabled = true;
    }

    private void OnEnable()
    {
        EnsureCamera();
        if (!IsCursorReleased)
            LockCursor();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        // Vuelve a bloquear el cursor al recuperar el foco (p. ej. tras pulsar Esc en el Editor),
        // salvo que el jugador esté operando una pantalla de sensor con el cursor liberado.
        if (hasFocus && !IsCursorReleased)
            LockCursor();
    }

    private void Update()
    {
        EnsureCamera();

        // Modo no-clip: el controlador externo mueve el vehículo y la cámara; la navegación de
        // cabina (cursor, giro entre paredes, hover, drag) queda suspendida por completo.
        if (noClipActive)
            return;

        // Modo pantalla (S3-03): la cámara solo sigue la transición/pose de la pantalla; la retícula,
        // la inspección local, el giro entre paredes, el hover y el drag quedan suspendidos.
        if (IsAtScreen)
        {
            AdvanceScreenFocus(Time.deltaTime);
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        // Si el cursor se desbloqueó (por pulsar Esc o hacer clic fuera de Game View en el Editor),
        // hacer clic dentro de la vista vuelve a bloquear el cursor y capturar el control.
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (mouse.leftButton.wasPressedThisFrame)
            {
                LockCursor();
                return;
            }
        }

        // Permitir desbloquear el cursor limpiamente con Escape para interactuar con la interfaz del Editor
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            UnlockCursor();
            return;
        }

        // Solo se inicia un drag sobre el objeto resaltado por la retícula; todo se suspende hasta soltar.
        // Un clic sobre un instrumento resaltado (pantalla de sensor o manual) acerca la vista a él (S3-03).
        if (dragged == null && mouse.leftButton.wasPressedThisFrame)
        {
            if (hovered != null)
            {
                BeginDrag(hovered);
            }
            else if (hoveredTarget != null)
            {
                EnterFocus(hoveredTarget);
                return;
            }
        }

        if (dragged != null)
        {
            if (mouse.leftButton.isPressed)
            {
                dragged.Drag(mouse.delta.ReadValue(), cam);
                return; // Cámara, cursor y hover congelados durante el drag.
            }
            dragged.GetComponent<LeverSnapper>()?.SnapOnRelease();
            dragged.NotifyDragEnded();
            dragged = null; // Soltó el clic: la cámara responde de inmediato en este mismo frame.
        }

        if (cooldownLeft > 0f)
        {
            cooldownLeft -= Time.deltaTime;
            // Tras el giro el cursor vuelve suavemente a la zona neutra de la nueva pared.
            cursor = Vector2.Lerp(cursor, ScreenCenter(), 1f - Mathf.Exp(-12f * Time.deltaTime));
        }
        else
        {
            MoveCursor(mouse.delta.ReadValue());
            UpdateEdgeTurn();
        }

        UpdateRotation();
        UpdateHover();
    }

    private void MoveCursor(Vector2 delta)
    {
        if (delta.sqrMagnitude < 1e-5f)
            return;

        // Escalar la sensibilidad con respecto a una resolución de referencia (1080p)
        // para que en resoluciones altas (QHD 2560x1440, 4K) el movimiento sea ágil y consistente
        float referenceHeight = 1080f;
        float resolutionFactor = Mathf.Max(0.5f, Screen.height / referenceHeight);
        float effectiveSensitivity = cursorSensitivity * resolutionFactor * SensitivitySettings.Multiplier;

        cursor += delta * effectiveSensitivity;
        cursor.x = Mathf.Clamp(cursor.x, 0f, Screen.width);
        cursor.y = Mathf.Clamp(cursor.y, 0f, Screen.height);
    }

    // Presión sostenida en un borde lateral; un roce breve reinicia el temporizador sin girar.
    private void UpdateEdgeTurn()
    {
        if (Screen.width <= 0)
            return;

        float x = cursor.x / Screen.width;
        int direction = x <= edgeFraction ? -1 : x >= 1f - edgeFraction ? 1 : 0;

        if (direction == 0 || direction != edgeDirection)
            edgeTimer = 0f;
        edgeDirection = direction;

        if (direction == 0)
            return;

        edgeTimer += Time.deltaTime;
        if (edgeTimer < edgeHoldTime)
            return;

        wall = (wall + direction + WallCount) % WallCount;
        edgeTimer = 0f;
        edgeDirection = 0;
        cooldownLeft = turnCooldown;

        // Tras confirmar el giro de 90°, devolver el cursor a la zona neutra central para evitar giros continuos involuntarios
        cursor.x = Screen.width * 0.5f;
    }

    private void UpdateRotation()
    {
        // Franja central (edgeFraction..1-edgeFraction) mapeada a -1..1; fuera de ella se satura.
        float x = cursor.x / Screen.width;
        float nx = Mathf.Clamp((x - 0.5f) / (0.5f - edgeFraction), -1f, 1f);
        float ny = Mathf.Clamp((cursor.y / Screen.height - 0.5f) * 2f, -1f, 1f);

        // Cursor arriba = mirar arriba = pitch negativo (convención de Unity).
        float pitchRange = ny > 0f ? maxLookUpPitch : maxLocalPitch;
        Vector2 target = new Vector2(nx * maxLocalYaw, -ny * pitchRange);
        localOffset = Vector2.SmoothDamp(localOffset, target, ref localOffsetVelocity, inspectSmoothTime);

        // wall * 90 puede estar "detrás" del yaw actual (p. ej. 270 → 0); SmoothDampAngle toma el camino corto.
        baseYaw = Mathf.SmoothDampAngle(baseYaw, wall * 90f, ref baseYawVelocity, turnSmoothTime);

        transform.localRotation = Quaternion.Euler(localOffset.y, baseYaw + localOffset.x, 0f);
    }

    // El raycast sale de la retícula; si una pared u obstáculo se interpone, no hay resaltado.
    private void UpdateHover()
    {
        if (cam == null)
            return;

        Ray ray = cam.ScreenPointToRay(cursor);
        CabinInteractable target = null;
        ICabinFocusTarget instrumentTarget = null;
        if (Physics.Raycast(ray, out RaycastHit hit, maxInteractDistance))
            ResolvePointerTarget(hit.collider, manualActionsOnly, out target, out instrumentTarget);

        if (target != hovered)
        {
            if (hovered != null)
                hovered.SetHighlighted(false);

            hovered = target;

            if (hovered != null)
                hovered.SetHighlighted(true);
        }

        SetHoveredTarget(instrumentTarget);
    }

    /// <summary>
    /// Objeto bajo la retícula a partir del collider alcanzado por el raycast: un interactuable
    /// (palancas, manivela...) tiene prioridad; si no lo hay, el instrumento al que apunta
    /// (pantalla de sensor o manual del piloto).
    /// </summary>
    public static void ResolvePointerTarget(Collider hitCollider, out CabinInteractable interactable, out SensorScreen screen)
    {
        ResolvePointerTarget(hitCollider, false, out interactable, out ICabinFocusTarget target);
        screen = target as SensorScreen;
    }

    /// <summary>
    /// Igual que la sobrecarga de tres argumentos, pero con el filtro del apagado por energía 0 (S4-02):
    /// cuando <paramref name="manualActionsOnly"/> es true, solo se resuelve un interactuable que sea
    /// acción manual y un instrumento que funcione sin energía (el papel), de modo que marchas,
    /// dirección y pantallas ni siquiera se resaltan bajo la mira.
    /// </summary>
    public static void ResolvePointerTarget(Collider hitCollider, bool manualActionsOnly, out CabinInteractable interactable, out SensorScreen screen)
    {
        ResolvePointerTarget(hitCollider, manualActionsOnly, out interactable, out ICabinFocusTarget target);
        screen = target as SensorScreen;
    }

    /// <summary>
    /// Resuelve el instrumento (<see cref="ICabinFocusTarget"/>) que hay bajo el collider. Un
    /// interactuable arrastrable sigue teniendo prioridad: si lo hay, el instrumento queda nulo.
    /// </summary>
    public static void ResolvePointerTarget(Collider hitCollider, bool manualActionsOnly, out CabinInteractable interactable, out ICabinFocusTarget target)
    {
        interactable = null;
        target = null;
        if (hitCollider == null)
            return;

        interactable = hitCollider.GetComponentInParent<CabinInteractable>();

        if (manualActionsOnly)
        {
            if (interactable != null && !interactable.WorksWithoutPower)
                interactable = null;

            if (interactable == null)
            {
                ICabinFocusTarget paper = hitCollider.GetComponentInParent<ICabinFocusTarget>();
                target = paper != null && paper.WorksWithoutPower ? paper : null;
            }

            return;
        }

        if (interactable == null)
            target = hitCollider.GetComponentInParent<ICabinFocusTarget>();

        // Una pantalla sin energía no se resalta ni se enfoca jamás: la comprobación no depende de
        // que el controlador de energía haya llegado a marcar manualActionsOnly.
        if (target is SensorScreen screen && !screen.IsPowered)
            target = null;
    }

    /// <summary>
    /// Suelta de golpe toda interacción que el apagado por energía 0 deja sin sentido (S4-02): el
    /// arrastre en curso de un mando que necesita energía, el resaltado colgado y la pantalla de sensor
    /// en la que estuviera el jugador.
    ///
    /// Hace falta porque <see cref="Update"/> retorna antes de <see cref="UpdateHover"/> mientras hay un
    /// arrastre o se está en una pantalla: las acciones manuales y las palancas siguen su curso, y quien
    /// estuviera dentro de una pantalla se sale con el cursor liberado en vez de quedarse frente a una
    /// pantalla muerta. Solo se sueltan los mandos que necesitan energía; el arrastre de una palanca
    /// <see cref="CabinInteractable.WorksWithoutPower"/> no se cancela.
    ///
    /// Al volver no hace falta ninguna traba extra: iniciar un arrastre exige
    /// <c>wasPressedThisFrame</c>, así que el botón que siga pulsado no vuelve a enganchar nada.
    /// </summary>
    public void CancelUnpoweredInteraction()
    {
        if (dragged != null && !dragged.WorksWithoutPower)
        {
            dragged.GetComponent<LeverSnapper>()?.SnapOnRelease();
            dragged.NotifyDragEnded();
            dragged = null;
        }

        if (hovered != null && !hovered.WorksWithoutPower)
        {
            hovered.SetHighlighted(false);
            hovered = null;
        }

        SetHoveredTarget(null);

        // El papel (manual del piloto) sigue abierto con la cabina apagada; las pantallas de sensor, no.
        if (IsAtScreen && (focusedTarget == null || !focusedTarget.WorksWithoutPower))
            ExitScreenFocus();
    }

    private void SetHoveredTarget(ICabinFocusTarget instrument)
    {
        if (instrument == hoveredTarget)
            return;

        if (hoveredTarget != null)
            hoveredTarget.SetHighlighted(false);

        hoveredTarget = instrument;

        if (hoveredTarget != null)
            hoveredTarget.SetHighlighted(true);
    }

    /// <summary>
    /// Toma posesión de un mando resaltado para arrastrarlo. Con el vehículo apagado por energía 0
    /// (S4-02 revisado) solo se puede agarrar una acción manual o una palanca: la manivela, la palanca de
    /// vaivén y las de marchas y dirección siguen respondiendo (estas últimas sin propulsar); el resto
    /// del equipo eléctrico no. Devuelve false si no se tomó el mando.
    /// </summary>
    public bool BeginDrag(CabinInteractable interactable)
    {
        if (interactable == null || dragged != null || IsAtScreen)
            return false;

        if (manualActionsOnly && !interactable.WorksWithoutPower)
            return false;

        dragged = interactable;
        dragged.NotifyDragBegan();
        return true;
    }

    /// <summary>
    /// Acerca la vista a un instrumento de la cabina (Escenario 2): inicia la transición suavizada,
    /// libera el cursor y suspende la navegación entre paredes (Escenario 3). Retorna false si ya se
    /// está en un instrumento, si hay un drag en curso, si el instrumento es nulo o si la cabina está
    /// apagada y el instrumento necesita energía.
    /// </summary>
    public bool EnterFocus(ICabinFocusTarget instrument)
    {
        if (instrument == null || IsAtScreen || dragged != null)
            return false;

        // Segunda línea de defensa: una pantalla sin energía no se abre aunque la bandera de acciones
        // manuales no haya llegado (referencia perdida o estado a medio aplicar).
        if (instrument is SensorScreen unpoweredScreen && !unpoweredScreen.IsPowered)
            return false;

        if (manualActionsOnly && !instrument.WorksWithoutPower)
            return false;

        EnsureCamera();
        CacheHomePose();

        if (hovered != null)
        {
            hovered.SetHighlighted(false);
            hovered = null;
        }

        SetHoveredTarget(null);
        edgeTimer = 0f;
        edgeDirection = 0;

        focusedTarget = instrument;
        focusPhase = ScreenFocusPhase.Entering;
        focusProgress = 0f;
        focusDuration = Mathf.Max(0f, instrument.FocusTransitionDuration);
        transitionFromPosition = transform.localPosition;
        transitionFromRotation = transform.localRotation;

        instrument.BeginFocus();
        UnlockCursor();
        AdvanceScreenFocus(0f);
        return true;
    }

    /// <summary>Acerca la vista a la pantalla de un sensor (API de S3-03, se conserva).</summary>
    public bool EnterScreenFocus(SensorScreen screen) => EnterFocus(screen);

    /// <summary>
    /// Botón inferior de salida (Escenario 4): la vista vuelve suavemente a la pared activa, la mira
    /// regresa al centro y el escaneo en curso continúa. Un minijuego sin resolver se abandona sin
    /// iniciar escaneo (Escenario 5). Retorna false si no se está acercado a una pantalla.
    /// </summary>
    public bool ExitScreenFocus()
    {
        if (focusPhase != ScreenFocusPhase.Entering && focusPhase != ScreenFocusPhase.Focused)
            return false;

        if (focusedTarget != null)
            focusedTarget.EndFocus();

        focusPhase = ScreenFocusPhase.Exiting;
        focusProgress = 0f;
        transitionFromPosition = transform.localPosition;
        transitionFromRotation = transform.localRotation;

        // La mira vuelve al centro y la inspección local se reinicia: al terminar la transición la
        // navegación retoma exactamente la pose de la pared, sin saltos.
        cursor = ScreenCenter();
        localOffset = Vector2.zero;
        localOffsetVelocity = Vector2.zero;
        baseYaw = wall * 90f;
        baseYawVelocity = 0f;
        LockCursor();

        AdvanceScreenFocus(0f);
        return true;
    }

    /// <summary>
    /// Avanza la transición del modo pantalla y aplica la pose de la cámara. Mientras la vista está
    /// en la pantalla (fase Focused) la pose queda fija aunque el mouse se mueva.
    /// </summary>
    public void AdvanceScreenFocus(float deltaTime)
    {
        if (!IsAtScreen)
            return;

        if (focusedTarget == null && focusPhase != ScreenFocusPhase.Exiting)
        {
            // La pantalla desapareció: volver a la pared.
            focusPhase = ScreenFocusPhase.Exiting;
            focusProgress = 0f;
            transitionFromPosition = transform.localPosition;
            transitionFromRotation = transform.localRotation;
        }

        if (focusPhase != ScreenFocusPhase.Focused)
        {
            focusProgress = focusDuration > 0f
                ? Mathf.Clamp01(focusProgress + Mathf.Max(0f, deltaTime) / focusDuration)
                : 1f;
        }

        ApplyScreenFocusPose();

        if (focusProgress < 1f)
            return;

        if (focusPhase == ScreenFocusPhase.Entering)
            focusPhase = ScreenFocusPhase.Focused;
        else if (focusPhase == ScreenFocusPhase.Exiting)
            CompleteScreenExit();
    }

    private void ApplyScreenFocusPose()
    {
        float t = Mathf.SmoothStep(0f, 1f, focusProgress);
        Vector3 targetPosition;
        Quaternion targetRotation;

        if (focusPhase == ScreenFocusPhase.Exiting || focusedTarget == null)
        {
            targetPosition = homeLocalPosition;
            targetRotation = WallLocalRotation();
        }
        else
        {
            Transform parent = transform.parent;
            targetPosition = parent != null ? parent.InverseTransformPoint(focusedTarget.FocusPosition) : focusedTarget.FocusPosition;
            targetRotation = parent != null
                ? Quaternion.Inverse(parent.rotation) * focusedTarget.FocusRotation
                : focusedTarget.FocusRotation;
        }

        transform.localPosition = Vector3.Lerp(transitionFromPosition, targetPosition, t);
        transform.localRotation = Quaternion.Slerp(transitionFromRotation, targetRotation, t);
    }

    private void CompleteScreenExit()
    {
        focusPhase = ScreenFocusPhase.None;
        focusedTarget = null;
        focusProgress = 0f;
        transform.localPosition = homeLocalPosition;
        transform.localRotation = WallLocalRotation();
        cursor = ScreenCenter();
        LockCursor();
    }

    private Quaternion WallLocalRotation()
    {
        return Quaternion.Euler(0f, wall * 90f, 0f);
    }

    /// <summary>
    /// Devuelve la cámara a la pose de la pared activa y bloquea el cursor. Lo llama
    /// <see cref="VehicleNoClipController"/> al salir del modo no-clip, después de que el controlador
    /// externo haya movido y rotado la cámara libremente.
    /// </summary>
    public void ResetToWallPose()
    {
        CacheHomePose();
        localOffset = Vector2.zero;
        localOffsetVelocity = Vector2.zero;
        baseYaw = wall * 90f;
        baseYawVelocity = 0f;
        edgeTimer = 0f;
        edgeDirection = 0;
        cooldownLeft = 0f;
        transform.localPosition = homeLocalPosition;
        transform.localRotation = WallLocalRotation();
        cursor = ScreenCenter();
        LockCursor();
    }

    private static Vector2 ScreenCenter()
    {
        return new Vector2(Screen.width / 2f, Screen.height / 2f);
    }

    private static void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private static void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }



    // Dibuja las guías (si están activas) y la retícula (un punto blanco) en la posición del cursor flotante.
    // En una pantalla de sensor no hay retícula (el cursor del sistema está libre) y se dibuja el botón de salida.
    private void OnGUI()
    {
        // En no-clip no se dibuja retícula ni guías: la vista es libre.
        if (noClipActive)
            return;

        if (IsAtScreen)
        {
            DrawScreenFocusGui();
            return;
        }

        if (showGuides)
            DrawGuides();

        const float size = 4f;
        Rect dot = new Rect(cursor.x - size / 2f, Screen.height - cursor.y - size / 2f, size, size);
        GUI.DrawTexture(dot, Texture2D.whiteTexture);
    }

    // Dibuja las guías visuales del borde lateral (líneas separadoras, muy sutiles).
    private void DrawGuides()
    {
        float w = Screen.width, h = Screen.height, edge = w * edgeFraction;
        Color old = GUI.color;

        // Líneas que separan el borde de la franja central de inspección.
        GUI.color = new Color(1f, 1f, 1f, 0.12f);
        GUI.DrawTexture(new Rect(edge, 0f, 1f, h), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(w - edge, 0f, 1f, h), Texture2D.whiteTexture);

        GUI.color = old;
    }

    // Barra inferior de desconexión, siempre visible mientras la vista está en una pantalla (Regla 4).
    // Es una barra rectangular ancha y sin texto, como la del monitor de la referencia: se entiende sola
    // y no le roba espacio a la pantalla del sensor.
    private void DrawScreenFocusGui()
    {
        if (!IsExitButtonVisible)
            return;

        float width = Mathf.Min(ExitBarMaxWidth, Screen.width * ExitBarWidthFraction);
        var bar = new Rect(
            (Screen.width - width) / 2f,
            Screen.height - ExitBarBottomMargin - ExitBarHeight,
            width,
            ExitBarHeight);

        bool hover = bar.Contains(Event.current.mousePosition);
        Color old = GUI.color;

        // Cuerpo: negro casi opaco, igual que el resto de la interfaz del juego.
        GUI.color = new Color(0f, 0f, 0f, hover ? 0.88f : 0.74f);
        GUI.DrawTexture(bar, Texture2D.whiteTexture);

        // Contorno de 1 px: es lo que convierte el rectángulo en botón sin escribir una sola palabra.
        // En reposo apenas se ve; con el mouse encima toma el cian del contorno de la cabina.
        GUI.color = hover ? ExitBarHoverColor : new Color(1f, 1f, 1f, 0.20f);
        GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width, 1f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(bar.x, bar.yMax - 1f, bar.width, 1f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(bar.x, bar.y, 1f, bar.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(bar.xMax - 1f, bar.y, 1f, bar.height), Texture2D.whiteTexture);
        GUI.color = old;

        // El clic se captura sobre toda la barra, sin botón dibujado encima.
        if (GUI.Button(bar, GUIContent.none, GUIStyle.none))
            ExitScreenFocus();
    }
}

/// <summary>Fases del modo pantalla de sensor de <see cref="CabinCameraLook"/> (S3-03).</summary>
public enum ScreenFocusPhase
{
    /// <summary>Navegación normal entre paredes.</summary>
    None,

    /// <summary>La vista se acerca a la pantalla.</summary>
    Entering,

    /// <summary>La vista está fija en la pantalla y el cursor libre para el minijuego.</summary>
    Focused,

    /// <summary>La vista vuelve a la pared activa.</summary>
    Exiting
}
