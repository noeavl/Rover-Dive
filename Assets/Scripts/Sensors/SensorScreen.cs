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

    [Tooltip("Sensor cuya información muestra esta pantalla.")]
    [SerializeField] private SensorType sensorType;

    [Tooltip("Sensores del vehículo. Vacío = se busca en los padres o en la escena.")]
    [SerializeField] private VehicleSensorController sensorController;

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
    /// </summary>
    public void BeginFocus()
    {
        IsFocused = true;
        if (IsHighlighted)
        {
            SetHighlighted(false);
        }

        EnsureMinigameAttempt();
        RefreshStatus();
    }

    /// <summary>
    /// La vista sale de la pantalla: un intento sin resolver se abandona y no inicia escaneo
    /// (Escenario 5); un escaneo en curso no se toca (Escenario 4).
    /// </summary>
    public void EndFocus()
    {
        IsFocused = false;

        ISensorMinigame current = Minigame;
        if (current != null && current.IsActive)
        {
            current.Abort();
        }

        RefreshStatus();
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
        if (!IsFocused || current == null || sensor == null)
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
