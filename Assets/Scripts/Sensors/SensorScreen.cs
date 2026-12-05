using System.Globalization;
using UnityEngine;

/// <summary>
/// Pantalla de un sensor en la cabina (S3-03, GDD 16.8.4). La retícula de
/// <see cref="CabinCameraLook"/> la resalta al apuntarla y, con un clic, la cámara se acerca a
/// <see cref="FocusPosition"/>. Mientras la vista está en la pantalla, esta inicia un intento del
/// minijuego (<see cref="ISensorMinigame"/> en el mismo GameObject) si el sensor está en reposo;
/// al resolverlo avisa al sensor (<see cref="SensorBase.NotifyMinigameCompleted"/>) y, al salir sin
/// resolverlo, lo abandona sin iniciar escaneo. Salir nunca cancela un escaneo en curso.
/// El GameObject necesita un Collider para que el raycast de la retícula lo detecte.
/// </summary>
[DisallowMultipleComponent]
public class SensorScreen : MonoBehaviour, ICabinFocusTarget
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    /// <summary>
    /// Una pantalla de sensor necesita energía; el manual de papel no (HU del manual del piloto).
    /// Con el vehículo apagado por energía 0 la retícula no la resalta y <see cref="CabinCameraLook"/>
    /// no deja abrirla.
    /// </summary>
    public bool WorksWithoutPower => false;

    /// <summary>Texto que muestra la pantalla con el vehículo apagado por energía 0 (S4-02).</summary>
    public const string OffStateText = "SIN ENERGÍA";

    [Tooltip("Sensor cuya información muestra esta pantalla.")]
    [SerializeField] private SensorType sensorType;

    [Tooltip("Sensores del vehículo. Vacío = se busca en los padres o en la escena.")]
    [SerializeField] private VehicleSensorController sensorController;

    [Tooltip("Estado de energía del vehículo. Vacío = se busca en los padres o en la escena.")]
    [SerializeField] private VehiclePowerController powerController;

    [Tooltip("Distancia (m) frente a la pantalla a la que se coloca la cámara al acercarse.")]
    [SerializeField] private float focusDistance = 0.8f;

    [Tooltip("Color de emisión aplicado a los renderers resaltables mientras la mira apunta la pantalla.")]
    [SerializeField, ColorUsage(false, true)] private Color highlightColor = new Color(0.4f, 1.2f, 1.6f);

    [Tooltip("Renderers que se iluminan al resaltar (vacío = todos los hijos).")]
    [SerializeField] private Renderer[] highlightRenderers;

    [Tooltip("Contorno tipo cell-shading que se dibuja al resaltar. Vacío = se crea automáticamente.")]
    [SerializeField] private OutlineHighlighter outlineHighlighter;

    [Tooltip("Texto opcional donde se muestra el estado del sensor.")]
    [SerializeField] private TextMesh infoLabel;

    private MaterialPropertyBlock block;
    private ISensorMinigame minigame;
    private bool controllerSearchAttempted;
    private bool powerSearchAttempted;
    private bool wasScanning;

    /// <summary>Sensor cuya información muestra esta pantalla.</summary>
    public SensorType SensorType
    {
        get => sensorType;
        set => sensorType = value;
    }

    /// <summary>Controlador de sensores del vehículo (se resuelve solo si queda vacío).</summary>
    public VehicleSensorController SensorController
    {
        get
        {
            ResolveSensorController();
            return sensorController;
        }
        set => sensorController = value;
    }

    /// <summary>Estado de energía del vehículo (se resuelve solo si queda vacío).</summary>
    public VehiclePowerController PowerController
    {
        get
        {
            ResolvePowerController();
            return powerController;
        }
        set => powerController = value;
    }

    /// <summary>
    /// True mientras el vehículo tenga energía. Con el vehículo apagado (S4-02) la pantalla muere: no
    /// se resalta, no se puede abrir, no arranca minijuegos y muestra su estado apagado. Sin
    /// <see cref="VehiclePowerController"/> en escena se asume que hay energía, de modo que la cabina
    /// de pruebas y los tests que no lo montan siguen comportándose igual que antes.
    /// </summary>
    public bool IsPowered
    {
        get
        {
            VehiclePowerController power = PowerController;
            return power == null || !power.IsShutdown;
        }
    }

    /// <summary>Sensor conectado a la pantalla, o null si no hay sensores en el vehículo.</summary>
    public SensorBase Sensor
    {
        get
        {
            VehicleSensorController controller = SensorController;
            return controller != null ? controller.GetSensor(sensorType) : null;
        }
    }

    /// <summary>Minijuego de la pantalla, o null si todavía no tiene uno.</summary>
    public ISensorMinigame Minigame
    {
        get
        {
            if (minigame == null)
            {
                minigame = GetComponent<ISensorMinigame>();
                if (minigame != null)
                {
                    minigame.Solved += HandleMinigameSolved;
                    minigame.Failed += HandleMinigameFailed;
                    MinigameUiAudio.Attach(minigame);
                }
            }

            return minigame;
        }
    }

    /// <summary>True mientras la mira resalta la pantalla.</summary>
    public bool IsHighlighted { get; private set; }

    /// <summary>True mientras la vista está acercada a esta pantalla.</summary>
    public bool IsFocused { get; private set; }

    /// <summary>Distancia (m) frente a la pantalla a la que se coloca la cámara.</summary>
    public float FocusDistance
    {
        get => focusDistance;
        set => focusDistance = Mathf.Max(0f, value);
    }

    /// <summary>Posición de la cámara al acercarse: frente a la cara visible (eje +Z local).</summary>
    public Vector3 FocusPosition => transform.position + transform.forward * focusDistance;

    /// <summary>Rotación de la cámara al acercarse: mirando de frente a la pantalla.</summary>
    public Quaternion FocusRotation => Quaternion.LookRotation(-transform.forward, transform.up);

    /// <summary>
    /// Duración (s) del acercamiento y alejamiento: <see cref="SensorConfig.screenFocusDuration"/>
    /// del sensor (S3-01) o <see cref="SensorConfig.DefaultScreenFocusDuration"/> si no hay.
    /// </summary>
    public float FocusTransitionDuration
    {
        get
        {
            SensorBase sensor = Sensor;
            SensorConfig config = sensor != null ? sensor.Config : null;
            if (config == null || config.screenFocusDuration < 0f)
            {
                return SensorConfig.DefaultScreenFocusDuration;
            }

            return config.screenFocusDuration;
        }
    }

    /// <summary>Texto de estado que muestra la pantalla.</summary>
    public string StatusText { get; private set; } = string.Empty;

    /// <summary>
    /// Configura la pantalla por código (pantallas creadas en runtime). Llamar tras AddComponent.
    /// </summary>
    public void Configure(SensorType type, VehicleSensorController controller, Renderer[] renderersToHighlight, TextMesh label)
    {
        sensorType = type;
        sensorController = controller;
        highlightRenderers = renderersToHighlight;
        infoLabel = label;
        EnableEmissionKeyword();
        RefreshStatus();
    }

    /// <summary>Activa o desactiva el resaltado: contorno cell-shading (Escenario 1).</summary>
    public void SetHighlighted(bool highlighted)
    {
        // Una pantalla muerta no se enciende por apuntarla.
        if (highlighted && !IsPowered)
        {
            highlighted = false;
        }

        IsHighlighted = highlighted;

        // Contorno tipo cell-shading: bordes del mesh, no todo el objeto pintado.
        OutlineHighlighter outline = Outline;
        if (outline != null)
        {
            outline.SetOutline(highlighted);
        }
    }

    /// <summary>Contorno cell-shading de la pantalla. Se crea automáticamente si se deja vacío.</summary>
    public OutlineHighlighter Outline
    {
        get
        {
            if (outlineHighlighter == null)
            {
                outlineHighlighter = GetComponent<OutlineHighlighter>();
                if (outlineHighlighter == null)
                {
                    outlineHighlighter = gameObject.AddComponent<OutlineHighlighter>();
                }
            }
            return outlineHighlighter;
        }
    }

    /// <summary>
    /// La vista se acercó a la pantalla: si el sensor está en reposo empieza un intento del minijuego.
    /// Además, si esta es la pantalla del Sensor Frente o del Trasero, suena el zumbido de luz
    /// fluorescente del diseño (S5-17): es el momento exacto en que el jugador activa o vuelve a revisar
    /// el sensor, y vale igual para los dos (Regla 2 y 4). No cambia nada del minijuego: solo le pone voz.
    /// </summary>
    public void BeginFocus()
    {
        if (!IsPowered)
        {
            return;
        }

        IsFocused = true;
        if (IsHighlighted)
        {
            SetHighlighted(false);
        }

        PlayScreenActivationSound();
        EnsureMinigameAttempt();
        RefreshStatus();
    }

    /// <summary>
    /// Zumbido de encendido de la pantalla (S5-17). Lo tienen el Sensor Frente, el Trasero y el
    /// Izquierdo (topográfico): son las tres pantallas que el jugador mira para «ver» el exterior, y
    /// la lámpara se enciende con la vista. El panel de energía/oxígeno y la interferencia llevan su
    /// propio sonido en otras HUs, así que una pantalla de otro tipo se queda callada. En la cabina sin
    /// <see cref="CabinAudioController"/> (tests, escena de pruebas) no hace nada.
    /// </summary>
    private void PlayScreenActivationSound()
    {
        if (!HasScreenActivationSound)
        {
            return;
        }

        CabinAudioController audio = CabinAudioController.Instance;
        if (audio != null)
        {
            audio.PlayFluorescent();
        }
    }

    /// <summary>
    /// True si esta pantalla lleva el zumbido de luz fluorescente: el Sensor Frente, el Trasero y el
    /// Izquierdo (topográfico). Las demás pantallas tienen su propio sonido en otras HUs.
    /// </summary>
    private bool HasScreenActivationSound =>
        sensorType == SensorType.Frente ||
        sensorType == SensorType.Trasero ||
        sensorType == SensorType.Izquierdo;

    /// <summary>
    /// Radar del sensor topográfico (S5-16, GDD 12): suena cuando el jugador resuelve el minijuego de la
    /// pantalla que explora el terreno. Lo comparten el Sensor Izquierdo, el Trasero y el Frente (R-S3),
    /// que suman este sonido a sus propios avisos de minijuego; la interferencia y el sensor Derecho
    /// llevan su propio sonido en otras HUs, así que una pantalla de otro tipo se queda callada. En la
    /// cabina sin <see cref="CabinAudioController"/> (tests, escena de pruebas) no hace nada: el
    /// minijuego sigue funcionando igual.
    /// </summary>
    private void PlayRadarConfirmation()
    {
        if (!HasRadarConfirmationSound)
        {
            return;
        }

        CabinAudioController audio = CabinAudioController.Instance;
        if (audio != null)
        {
            audio.PlayRadar();
        }
    }

    /// <summary>
    /// True si esta pantalla lleva el radar de confirmación: el Sensor Izquierdo (topográfico lateral), el
    /// Trasero y el Frente, que comparten el mismo sonido al resolver su minijuego. La interferencia y el
    /// sensor Derecho tienen su propio sonido en otras HUs.
    /// </summary>
    private bool HasRadarConfirmationSound =>
        sensorType == SensorType.Izquierdo ||
        sensorType == SensorType.Trasero ||
        sensorType == SensorType.Frente;

    /// <summary>
    /// La vista sale de la pantalla: un intento sin resolver se abandona y no inicia escaneo
    /// (Escenario 5); un escaneo en curso no se toca (Escenario 4). Si esta es la pantalla del Sensor
    /// Frente o del Trasero, el zumbido de luz fluorescente se apaga con un fundido (S5-17): la lámpara
    /// se apaga cuando el jugador deja de mirarla, con la misma duración que el alejamiento de la cámara.
    /// </summary>
    public void EndFocus()
    {
        IsFocused = false;

        StopScreenActivationSound();

        ISensorMinigame current = Minigame;
        if (current != null && current.IsActive)
        {
            current.Abort();
        }

        RefreshStatus();
    }

    /// <summary>
    /// Apaga el zumbido de encendido de la pantalla (S5-17), con un fundido de la misma duración que la
    /// transición de cámara para que el sonido y la imagen se apaguen juntos. Lo tienen el Sensor Frente,
    /// el Trasero y el Izquierdo (topográfico); en una cabina sin <see cref="CabinAudioController"/> no
    /// hace nada.
    /// </summary>
    private void StopScreenActivationSound()
    {
        if (!HasScreenActivationSound)
        {
            return;
        }

        CabinAudioController audio = CabinAudioController.Instance;
        if (audio != null)
        {
            audio.StopFluorescent(FocusTransitionDuration);
        }
    }

    /// <summary>Recalcula el texto de estado a partir del sensor y del minijuego.</summary>
    public void RefreshStatus()
    {
        string status = IsFocused ? DescribeState() : string.Empty;
        if (status == StatusText)
        {
            return;
        }

        StatusText = status;
        if (infoLabel != null)
        {
            infoLabel.text = status;
        }
    }

    private void Awake()
    {
        EnableEmissionKeyword();
        _ = Minigame;
    }

    private void Update()
    {
        // Detectar fin del escaneo del sensor: emitir reset del minijuego (S5-20).
        SensorBase sensor = Sensor;
        bool isScanning = sensor != null && sensor.IsScanActive;
        if (wasScanning && !isScanning)
        {
            ISensorMinigame current = Minigame;
            if (current != null)
            {
                MinigameUiAudio.Sink.PlayUIReset();
            }
        }
        wasScanning = isScanning;

        if (IsFocused)
        {
            EnsureMinigameAttempt();
        }
        else
        {
            ISensorMinigame current = Minigame;
            if (current != null && current.IsActive)
            {
                current.Abort();
            }
        }

        RefreshStatus();
    }

    private void OnDestroy()
    {
        if (minigame != null)
        {
            minigame.Solved -= HandleMinigameSolved;
            minigame.Failed -= HandleMinigameFailed;
            MinigameUiAudio.Detach(minigame);
        }
    }

    private void EnsureMinigameAttempt()
    {
        ISensorMinigame current = Minigame;
        SensorBase sensor = Sensor;
        if (!IsFocused || current == null || sensor == null || !IsPowered)
        {
            return;
        }

        if (!current.IsActive && sensor.CanStartMinigame && sensor.StartsMinigameOnFocus)
        {
            current.Begin();
        }
    }

    /// <summary>Vuelve a evaluar si corresponde iniciar un intento (lo llama Update y las pruebas).</summary>
    public void RefreshAttempt()
    {
        EnsureMinigameAttempt();
    }

    /// <summary>Empieza un intento por orden del jugador (el botón JUGAR). Devuelve false si no procede.</summary>
    public bool StartMinigameAttempt()
    {
        ISensorMinigame current = Minigame;
        SensorBase sensor = Sensor;
        if (!IsFocused || current == null || sensor == null || !IsPowered)
        {
            return false;
        }

        if (current.IsActive || !sensor.CanStartMinigame)
        {
            return false;
        }

        current.Begin();
        return true;
    }

    private void HandleMinigameSolved(float scanParameter)
    {
        if (!IsFocused)
        {
            return;
        }

        SensorBase sensor = Sensor;
        if (sensor != null)
        {
            sensor.NotifyMinigameCompleted(scanParameter);
        }

        PlayRadarConfirmation();

        RefreshStatus();
    }

    private void HandleMinigameFailed()
    {
        SensorBase sensor = Sensor;
        if (sensor != null)
        {
            sensor.NotifyMinigameFailed();
        }

        RefreshStatus();
    }

    private string DescribeState()
    {
        if (!IsPowered)
        {
            return OffStateText;
        }

        SensorBase sensor = Sensor;
        if (sensor == null)
        {
            return "Sin sensor conectado";
        }

        if (sensor.IsScanActive && sensor.ShowsScanCountdown)
        {
            float remaining = Mathf.Max(0f, sensor.TotalScanDuration - sensor.CurrentScanElapsedTime);
            return Format(remaining) + " s";
        }

        if (!IsFocused)
        {
            return string.Empty;
        }

        return string.Empty;
    }

    private void ResolvePowerController()
    {
        if (powerController != null)
        {
            return;
        }

        // Mismo patrón que ResolveSensorController: las cuatro pantallas cuelgan de PlayerSeat, hijo de
        // Rover_Vehicle, así que la búsqueda por padres acierta y el barrido de escena no llega a correr.
        powerController = GetComponentInParent<VehiclePowerController>();
        if (powerController == null && !powerSearchAttempted)
        {
            powerSearchAttempted = true;
            powerController = FindFirstObjectByType<VehiclePowerController>();
        }
    }

    private void ResolveSensorController()
    {
        if (sensorController != null)
        {
            return;
        }

        sensorController = GetComponentInParent<VehicleSensorController>();
        if (sensorController == null && !controllerSearchAttempted)
        {
            controllerSearchAttempted = true;
            sensorController = FindFirstObjectByType<VehicleSensorController>();
        }
    }

    private Renderer[] GetHighlightRenderers()
    {
        if (highlightRenderers == null || highlightRenderers.Length == 0)
        {
            highlightRenderers = GetComponentsInChildren<Renderer>();
        }

        return highlightRenderers;
    }

    /// <summary>La emisión en URP Lit requiere la keyword activa; con color negro no cambia el aspecto.</summary>
    private void EnableEmissionKeyword()
    {
        foreach (Renderer target in GetHighlightRenderers())
        {
            if (target == null)
            {
                continue;
            }

            foreach (Material material in target.sharedMaterials)
            {
                if (material != null)
                {
                    material.EnableKeyword("_EMISSION");
                }
            }
        }
    }

    private static string Format(float value)
    {
        return value.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
