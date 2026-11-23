using UnityEngine;

/// <summary>
/// Palanca de vaivén de la pared trasera (S4-03). Reinicia el ritmo de bajada del oxígeno cuando el
/// jugador completa su recorrido: con el mando sujeto, llevarlo al tope de <b>arriba</b> y después al de
/// <b>abajo</b>, concluyendo el movimiento abajo (GDD 16.8.1). Soltar a mitad no reinicia nada y pierde
/// el progreso del gesto.
///
/// Mismo reparto de responsabilidades que la manivela (S4-01): la geometría del arrastre vive en
/// <see cref="CabinInteractable"/> (riel de un eje), el clic y la suspensión de la cámara en
/// <see cref="CabinCameraLook"/>, y aquí solo el gesto y el sonido. La palanca no sabe cuánto baja el
/// oxígeno ni cuánto se acelera: únicamente llama a <see cref="VehicleOxygenController.ResetDrain"/>.
///
/// La palanca se queda donde el jugador la deja, como la de marchas. Por eso el siguiente reinicio exige
/// de verdad subir y bajar: no hay forma de encadenar reinicios tirando siempre hacia abajo.
/// </summary>
[RequireComponent(typeof(CabinInteractable))]
public class SeesawLeverController : MonoBehaviour
{
    /// <summary>Fracción del recorrido a partir de la cual se considera alcanzado el tope de arriba.</summary>
    public const float DefaultTopThreshold = 0.95f;

    /// <summary>Fracción del recorrido por debajo de la cual se considera alcanzado el tope de abajo.</summary>
    public const float DefaultBottomThreshold = 0.05f;

    [Tooltip("Interactuable de la palanca, configurado como riel vertical de un eje.")]
    [SerializeField] private CabinInteractable lever;

    [Tooltip("Tanque de oxígeno que recibe el reinicio. Si queda vacío se resuelve en la escena.")]
    [SerializeField] private VehicleOxygenController oxygen;

    [Tooltip("Chasquido mecánico del recorrido completado.")]
    [SerializeField] private AudioSource clack;

    [Header("Recorrido")]
    [SerializeField, Range(0.5f, 1f)] private float topThreshold = DefaultTopThreshold;
    [SerializeField, Range(0f, 0.5f)] private float bottomThreshold = DefaultBottomThreshold;

    [Header("Telemetría")]
    [SerializeField] private bool reachedTop;
    [SerializeField] private int completedStrokes;
    [SerializeField] private float lastSample;

    private bool subscribed;

    /// <summary>True cuando el gesto en curso ya tocó el tope de arriba y solo le falta bajar.</summary>
    public bool ReachedTop => reachedTop;

    /// <summary>Recorridos completos realizados desde el inicio de la partida.</summary>
    public int CompletedStrokes => completedStrokes;

    /// <summary>Última posición muestreada dentro del recorrido (0 abajo, 1 arriba).</summary>
    public float LastSample => lastSample;

    /// <summary>True mientras el jugador tiene la palanca sujeta.</summary>
    public bool IsHeld => lever != null && lever.IsDragged;

    /// <summary>Tanque de oxígeno al que se le reinicia el ritmo.</summary>
    public VehicleOxygenController Oxygen { get => oxygen; set => oxygen = value; }

    /// <summary>Chasquido del recorrido completado.</summary>
    public AudioSource Clack { get => clack; set => clack = value; }

    /// <summary>Interactuable de la palanca; al asignarlo se re-suscribe a su agarre.</summary>
    public CabinInteractable Lever
    {
        get => lever;
        set
        {
            Unsubscribe();
            lever = value;
            Subscribe();
        }
    }

    /// <summary>Cableado por código para el generador del prefab.</summary>
    public void ConfigureLever(CabinInteractable interactable, AudioSource clackSource)
    {
        Lever = interactable;
        clack = clackSource;
    }

    /// <summary>
    /// El jugador acaba de agarrar la palanca: el gesto empieza de cero, venga la palanca de donde venga.
    /// </summary>
    public void BeginStroke()
    {
        reachedTop = false;
    }

    /// <summary>
    /// Muestrea la posición de la palanca dentro de su recorrido (0 abajo, 1 arriba) y devuelve true en
    /// el instante exacto en que el vaivén se completa (tope de arriba y después tope de abajo).
    /// Al completarse se exige volver a subir para poder reiniciar otra vez.
    /// </summary>
    public bool SampleStroke(float normalized)
    {
        lastSample = Mathf.Clamp01(normalized);

        if (lastSample >= topThreshold)
        {
            reachedTop = true;
            return false;
        }

        if (!reachedTop || lastSample > bottomThreshold)
        {
            return false;
        }

        reachedTop = false;
        completedStrokes++;

        if (oxygen != null)
        {
            oxygen.ResetDrain();
        }

        PlayClack();
        return true;
    }

    /// <summary>
    /// El jugador soltó el botón. Si el recorrido no estaba completo no ocurre nada: el ritmo y la cuenta
    /// de incrementos quedan igual y el progreso del gesto se pierde (Escenario 5).
    /// </summary>
    public void EndStroke()
    {
        reachedTop = false;
    }

    /// <summary>
    /// Chasquido del recorrido completado. Sin clip asignado usa el golpe metálico provisional del
    /// terreno, que es exactamente el ruido de un mando mecánico encajando; el clip definitivo entra
    /// por el AudioSource sin tocar código.
    /// </summary>
    private void PlayClack()
    {
        if (clack == null)
        {
            return;
        }

        AudioClip clip = clack.clip != null ? clack.clip : TerrainAudioPlaceholders.Impact;
        if (clip != null)
        {
            clack.PlayOneShot(clip, 0.6f);
        }
    }

    private void Awake()
    {
        if (lever == null)
        {
            lever = GetComponent<CabinInteractable>();
        }

        if (oxygen == null)
        {
            oxygen = FindFirstObjectByType<VehicleOxygenController>();
        }

        if (clack == null)
        {
            clack = GetComponentInChildren<AudioSource>();
        }
    }

    private void OnEnable()
    {
        Subscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();
        reachedTop = false;
    }

    private void Subscribe()
    {
        if (subscribed || lever == null)
        {
            return;
        }

        lever.DragBegan += BeginStroke;
        lever.DragEnded += EndStroke;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed || lever == null)
        {
            return;
        }

        lever.DragBegan -= BeginStroke;
        lever.DragEnded -= EndStroke;
        subscribed = false;
    }

    /// <summary>
    /// Solo se muestrea mientras el mando está sujeto: el recorrido es un gesto de clic + arrastre
    /// (GDD 16.8.1, «libertad de velocidad con el ratón»), no una posición que valga por sí misma.
    /// </summary>
    private void Update()
    {
        if (lever == null || !lever.IsDragged)
        {
            return;
        }

        SampleStroke(lever.NormalizedOffset);
    }
}
