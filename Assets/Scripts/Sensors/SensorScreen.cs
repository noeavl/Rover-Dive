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
public class SensorScreen : MonoBehaviour
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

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

    [Tooltip("Texto opcional donde se muestra el estado del sensor.")]
    [SerializeField] private TextMesh infoLabel;

    private MaterialPropertyBlock block;
    private ISensorMinigame minigame;
    private bool controllerSearchAttempted;
    private bool powerSearchAttempted;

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

    /// <summary>Activa o desactiva el resaltado por emisión (Escenario 1).</summary>
    public void SetHighlighted(bool highlighted)
    {
        // Una pantalla muerta no se enciende por apuntarla.
        if (highlighted && !IsPowered)
        {
            highlighted = false;
        }

        IsHighlighted = highlighted;

        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }

        block.SetColor(EmissionColorId, highlighted ? highlightColor : Color.black);

        foreach (Renderer target in GetHighlightRenderers())
        {
            if (target != null)
            {
                target.SetPropertyBlock(block);
            }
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
    /// Zumbido de encendido de la pantalla (S5-17). Solo lo tienen el Sensor Frente y el Trasero: el
    /// topográfico, el panel de energía/oxígeno y la interferencia llevan su propio sonido en otras HUs,
    /// así que una pantalla de otro tipo se queda callada. En la cabina sin <see cref="CabinAudioController"/>
    /// (tests, escena de pruebas) no hace nada.
    /// </summary>
    private void PlayScreenActivationSound()
    {
        if (sensorType != SensorType.Frente && sensorType != SensorType.Trasero)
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
    /// transición de cámara para que el sonido y la imagen se apaguen juntos. Solo el Sensor Frente y el
    /// Trasero tienen este sonido; en una cabina sin <see cref="CabinAudioController"/> no hace nada.
    /// </summary>
    private void StopScreenActivationSound()
    {
        if (sensorType != SensorType.Frente && sensorType != SensorType.Trasero)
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
        string status = "SENSOR " + sensorType.ToString().ToUpperInvariant() + "\n" + DescribeState();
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
        if (IsFocused)
        {
            EnsureMinigameAttempt();
        }

        RefreshStatus();
    }

    private void OnDestroy()
    {
        if (minigame != null)
        {
            minigame.Solved -= HandleMinigameSolved;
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

        if (!current.IsActive && !sensor.IsScanActive)
        {
            current.Begin();
        }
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

        if (sensor.IsScanActive)
        {
            return "Escaneando " + Format(sensor.CurrentScanElapsedTime) + " / " + Format(sensor.TotalScanDuration) + " s";
        }

        if (!IsFocused)
        {
            return "En reposo";
        }

        ISensorMinigame current = Minigame;
        if (current == null)
        {
            return "Sin minijuego";
        }

        return current.IsActive ? "Minijuego en curso" : "En reposo";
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
