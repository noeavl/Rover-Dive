using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Estado del trazado de una oruga en el minijuego del Sensor Frente.</summary>
public enum TrackTraceResult
{
    /// <summary>Sin trazado (intento sin empezar o reiniciado).</summary>
    None,

    /// <summary>La línea crece mientras se mantiene el botón.</summary>
    Tracing,

    /// <summary>La línea chocó con un obstáculo: se marca con una X roja.</summary>
    Blocked,

    /// <summary>La línea recorrió toda la distancia sin chocar: se marca con una palomita verde.</summary>
    Clear
}

/// <summary>Trazado de una oruga: largo actual (m) y resultado.</summary>
public sealed class TrackTrace
{
    public TrackTrace(FrontTrack track)
    {
        Track = track;
    }

    /// <summary>Oruga a la que corresponde el trazado.</summary>
    public FrontTrack Track { get; }

    /// <summary>Largo actual de la línea en metros.</summary>
    public float Length { get; internal set; }

    /// <summary>Estado de la línea.</summary>
    public TrackTraceResult Result { get; internal set; }

    internal void Reset()
    {
        Length = 0f;
        Result = TrackTraceResult.None;
    }
}

/// <summary>
/// Minijuego del Sensor Frente (S3-04, GDD 16.8.3): mientras el jugador mantiene pulsado el botón
/// de la pantalla, un indicador de distancia avanza de forma continua (38 m/s) hasta 200 m y se
/// traza una línea por oruga que se detiene en el primer obstáculo (X) o, si recorre toda la
/// distancia sin chocar, recibe una palomita (✓). Al soltar el botón (o al llegar al máximo) el
/// minijuego se resuelve con la distancia alcanzada y la pantalla inicia el escaneo del sensor.
/// El resultado queda visible <see cref="ResultHoldDuration"/> segundos y luego se limpia (S3-05).
/// Ritmo y distancia máxima salen de la configuración del Sensor Frente (S3-01).
/// </summary>
public class FrontSensorMinigame : MonoBehaviour, ISensorMinigame
{
    /// <summary>Duración por defecto (s) de la permanencia del resultado si no hay configuración.</summary>
    public const float DefaultResultHoldDuration = 3f;

    private const float DefaultMaxDistance = 200f;
    private const float DefaultIncrementRate = 38f;
    private const float PointerRayLength = 10f;

    [Tooltip("Detector de obstáculos por oruga del vehículo. Vacío = se busca en el vehículo o en la escena.")]
    [SerializeField] private FrontTrackDetector detector;

    [Tooltip("Collider del botón que se mantiene pulsado.")]
    [SerializeField] private Collider holdButton;

    private readonly TrackTrace leftTrace = new TrackTrace(FrontTrack.Left);
    private readonly TrackTrace rightTrace = new TrackTrace(FrontTrack.Right);
    private SensorConfig config;
    private bool detectorSearchAttempted;
    private float resultHoldRemaining;

    /// <inheritdoc/>
    public event Action<float> Solved;

    /// <inheritdoc/>
    public event Action Clicked;

    /// <inheritdoc/>
    public event Action Failed;

    /// <inheritdoc/>
    public event Action Restarted;

    /// <inheritdoc/>
    public bool IsActive { get; private set; }

    /// <summary>True mientras el jugador mantiene pulsado el botón.</summary>
    public bool IsHolding { get; private set; }

    /// <summary>Valor actual del indicador de distancia (m).</summary>
    public float CurrentDistance { get; private set; }

    /// <summary>Trazado de la oruga izquierda.</summary>
    public TrackTrace LeftTrace => leftTrace;

    /// <summary>Trazado de la oruga derecha.</summary>
    public TrackTrace RightTrace => rightTrace;

    /// <summary>True mientras el resultado del trazado sigue visible tras soltar el botón.</summary>
    public bool IsResultVisible { get; private set; }

    /// <summary>
    /// Duración (s) de la permanencia del resultado: <see cref="SensorConfig.additionalDuration"/>
    /// del Sensor Frente (3 s con su configuración) o <see cref="DefaultResultHoldDuration"/> si no hay.
    /// </summary>
    public float ResultHoldDuration
    {
        get
        {
            SensorConfig current = Config;
            return current != null
                ? Mathf.Max(0f, current.additionalDuration)
                : DefaultResultHoldDuration;
        }
    }

    /// <summary>Configuración usada (por defecto, la del Sensor Frente de la pantalla).</summary>
    public SensorConfig Config
    {
        get
        {
            if (config == null)
            {
                SensorScreen screen = GetComponent<SensorScreen>();
                SensorBase sensor = screen != null ? screen.Sensor : null;
                return sensor != null ? sensor.Config : null;
            }

            return config;
        }
        set => config = value;
    }

    /// <summary>Distancia máxima del indicador (m); 200 m por defecto.</summary>
    public float MaxDistance
    {
        get
        {
            SensorConfig current = Config;
            return current != null && current.maxDistance > 0f ? current.maxDistance : DefaultMaxDistance;
        }
    }

    /// <summary>Ritmo de avance del indicador (m/s); 38 m/s por defecto.</summary>
    public float DistanceIncrementRate
    {
        get
        {
            SensorConfig current = Config;
            return current != null && current.distanceIncrementRate > 0f ? current.distanceIncrementRate : DefaultIncrementRate;
        }
    }

    /// <summary>Detector de obstáculos por oruga (se resuelve solo si queda vacío).</summary>
    public FrontTrackDetector Detector
    {
        get
        {
            ResolveDetector();
            return detector;
        }
        set => detector = value;
    }

    /// <summary>Collider del botón que se mantiene pulsado.</summary>
    public Collider HoldButton
    {
        get => holdButton;
        set => holdButton = value;
    }

    /// <summary>Trazado de la oruga indicada.</summary>
    public TrackTrace GetTrace(FrontTrack track)
    {
        return track == FrontTrack.Left ? leftTrace : rightTrace;
    }

    /// <inheritdoc/>
    public void Begin()
    {
        IsActive = true;
        IsHolding = false;
        IsResultVisible = false;
        resultHoldRemaining = 0f;
        ResetTraces();
    }

    /// <inheritdoc/>
    public void Abort()
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        IsHolding = false;
        IsResultVisible = false;
        resultHoldRemaining = 0f;
        ResetTraces();
    }

    /// <summary>
    /// Empieza a mantener el botón: el indicador arranca en 0 y ambas líneas empiezan a trazarse.
    /// Con un resultado visible, la misma pulsación lo descarta y se consume (S3-05): no inicia el
    /// sostenido, de modo que un clic de descarte no avanza el trazado ni resuelve un escaneo; la
    /// siguiente pulsación empieza el intento nuevo. Retorna false si no hay un intento en curso o
    /// si ya se está manteniendo.
    /// </summary>
    public bool PressButton()
    {
        if (IsResultVisible)
        {
            Clicked?.Invoke();   // la pulsación de cancelación se consume: no empieza a sostener
            CancelResult();
            return true;
        }

        if (!IsActive || IsHolding)
        {
            return false;
        }

        Clicked?.Invoke();
        ResetTraces();
        IsHolding = true;
        leftTrace.Result = TrackTraceResult.Tracing;
        rightTrace.Result = TrackTraceResult.Tracing;
        return true;
    }

    /// <summary>
    /// Descarta el resultado visible o el trazado en curso (S3-05): borra líneas, marcas y
    /// distancia, cancela el escaneo del Sensor Frente sin iniciar otro y deja un intento nuevo
    /// activo listo para la siguiente pulsación. No resuelve ni registra efectos.
    /// Retorna false si no había nada que cancelar.
    /// </summary>
    public bool CancelResult()
    {
        if (!IsResultVisible && !IsHolding)
        {
            return false;
        }

        IsResultVisible = false;
        resultHoldRemaining = 0f;
        IsHolding = false;
        ResetTraces();

        FrontSensor front = ResolveFrontSensor();
        if (front != null)
        {
            front.RequestImmediateCancelAndReset();
        }

        Begin();
        return true;
    }

    /// <summary>
    /// Avanza el indicador mientras se mantiene el botón (incrementos continuos) y actualiza cada
    /// línea hasta su primer obstáculo. Al llegar a la distancia máxima el trazado termina solo.
    /// Con el resultado ya visible, descuenta la permanencia restante.
    /// </summary>
    public void Tick(float deltaTime)
    {
        if (!(deltaTime > 0f))
        {
            return;
        }

        if (IsHolding)
        {
            float max = MaxDistance;
            CurrentDistance = Mathf.Min(max, CurrentDistance + DistanceIncrementRate * deltaTime);
            AdvanceTrace(leftTrace);
            AdvanceTrace(rightTrace);

            if (CurrentDistance >= max)
            {
                FinishTrace();
            }

            return;
        }

        if (IsResultVisible)
        {
            resultHoldRemaining -= deltaTime;
            if (resultHoldRemaining <= 0f)
            {
                CompleteResultHold();
            }
        }
    }

    /// <summary>Suelta el botón: el trazado termina y el minijuego se resuelve con la distancia alcanzada.</summary>
    public void ReleaseButton()
    {
        if (!IsHolding)
        {
            return;
        }

        FinishTrace();
    }

    private SensorScreen cachedScreen;
    private bool screenResolved;

    private bool IsScreenFocused
    {
        get
        {
            if (!screenResolved)
            {
                cachedScreen = GetComponent<SensorScreen>();
                screenResolved = true;
            }
            return cachedScreen == null || cachedScreen.IsFocused;
        }
    }

    private void Update()
    {
        if (!IsActive && !IsResultVisible)
        {
            return;
        }

        if (!IsScreenFocused)
        {
            if (IsResultVisible)
            {
                IsResultVisible = false;
                resultHoldRemaining = 0f;
                ResetTraces();
            }
            Abort();
            return;
        }

        if (IsResultVisible)
        {
            Mouse resultMouse = Mouse.current;
            bool overButton = resultMouse != null
                && resultMouse.leftButton.wasPressedThisFrame
                && IsPointerOverButton(resultMouse.position.ReadValue());
            SensorScreen screen = GetComponent<SensorScreen>();
            bool focused = screen == null || screen.IsFocused;

            if (overButton && focused)
            {
                PressButton();   // cancela el resultado; la pulsación se consume
                return;          // no avanzar: aunque el clic siga pulsado, no debe resolver nada
            }

            Tick(Time.deltaTime);
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            return;
        }

        if (!IsHolding)
        {
            if (mouse.leftButton.wasPressedThisFrame && IsPointerOverButton(mouse.position.ReadValue()))
            {
                PressButton();
                Tick(Time.deltaTime);
            }

            return;
        }

        if (mouse.leftButton.isPressed)
        {
            Tick(Time.deltaTime);
        }
        else
        {
            ReleaseButton();
        }
    }

    private void AdvanceTrace(TrackTrace trace)
    {
        if (trace.Result != TrackTraceResult.Tracing)
        {
            return;
        }

        FrontTrackDetector currentDetector = Detector;
        if (currentDetector != null && currentDetector.TryDetectObstacle(trace.Track, CurrentDistance, out float obstacleDistance))
        {
            trace.Length = obstacleDistance;
            trace.Result = TrackTraceResult.Blocked;
            return;
        }

        trace.Length = CurrentDistance;
    }

    private void FinishTrace()
    {
        IsHolding = false;
        float distance = CurrentDistance;

        if (!(distance > 0f))
        {
            // Un clic sin avance no cuenta: el intento sigue abierto.
            ResetTraces();
            return;
        }

        // Si alguna oruga chocó (bloqueada = X), el intento falla: suena error, no acierto.
        bool anyBlocked = leftTrace.Result == TrackTraceResult.Blocked
                       || rightTrace.Result == TrackTraceResult.Blocked;

        CompleteTrace(leftTrace, distance);
        CompleteTrace(rightTrace, distance);
        IsActive = false;
        IsResultVisible = true;
        resultHoldRemaining = ResultHoldDuration;

        if (anyBlocked)
        {
            Failed?.Invoke();
        }
        else
        {
            Solved?.Invoke(distance);
        }
    }

    /// <summary>
    /// La permanencia del resultado terminó: limpia el trazado y devuelve el Sensor Frente de la
    /// pantalla a reposo, sin iniciar otro escaneo. Es seguro si el escaneo ya terminó por su Tick.
    /// </summary>
    private void CompleteResultHold()
    {
        IsResultVisible = false;
        resultHoldRemaining = 0f;
        ResetTraces();

        FrontSensor front = ResolveFrontSensor();
        if (front != null && front.IsScanActive)
        {
            front.CompleteScan();
        }

        Restarted?.Invoke();
    }

    /// <summary>Sensor Frente de la pantalla a la que pertenece este minijuego (null si no hay).</summary>
    private FrontSensor ResolveFrontSensor()
    {
        SensorScreen screen = GetComponent<SensorScreen>();
        return screen != null ? screen.Sensor as FrontSensor : null;
    }

    private static void CompleteTrace(TrackTrace trace, float distance)
    {
        if (trace.Result != TrackTraceResult.Tracing)
        {
            return;
        }

        trace.Length = distance;
        trace.Result = TrackTraceResult.Clear;
    }

    private void ResetTraces()
    {
        CurrentDistance = 0f;
        leftTrace.Reset();
        rightTrace.Reset();
    }

    private bool IsPointerOverButton(Vector2 screenPosition)
    {
        Camera cam = Camera.main;
        if (cam == null || holdButton == null)
        {
            return false;
        }

        return holdButton.Raycast(cam.ScreenPointToRay(screenPosition), out _, PointerRayLength);
    }

    private void ResolveDetector()
    {
        if (detector != null || detectorSearchAttempted)
        {
            return;
        }

        detectorSearchAttempted = true;
        SensorScreen screen = GetComponent<SensorScreen>();
        VehicleSensorController sensors = screen != null ? screen.SensorController : null;
        if (sensors != null)
        {
            detector = sensors.GetComponentInParent<FrontTrackDetector>();
        }

        if (detector == null)
        {
            detector = GetComponentInParent<FrontTrackDetector>();
        }

        if (detector == null)
        {
            detector = FindFirstObjectByType<FrontTrackDetector>();
        }
    }
}
