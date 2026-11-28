using UnityEngine;

/// <summary>
/// S6-03 — El tintineo de la cadena del foco colgante. Lee el balanceo real del foco
/// (<see cref="HangingLamp.SwingAngle"/>) y dispara el sonido de la cadena cuando el foco se mece; nunca
/// por temporizador (Regla 1) y nunca en bucle (Regla 2). No aplica fuerzas: no cambia la física (Regla 4).
/// <para>
/// La señal que dispara no es el ángulo sino su <b>excursión</b>: la diferencia entre una media rápida y
/// una lenta del ángulo. Un foco ladeado y quieto —en una pendiente, o inclinado por la marcha— da
/// excursión cero; el temblor del motor, que oscila pocos grados a 7 Hz, se promedia y tampoco la levanta.
/// Lo que sí la levanta es un cambio real del equilibrio: acelerar, frenar, girar, entrar en pendiente.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class HangingLampRattle : MonoBehaviour
{
    [Tooltip("Foco a escuchar. Vacío: se busca en el mismo GameObject o en los padres.")]
    [SerializeField] private HangingLamp lamp;

    [Header("Disparo")]
    [Tooltip("Excursión (grados) que arma un tintineo. Medido: el crucero sostenido y el foco asentado quedan por debajo.")]
    [SerializeField, Min(0.1f)] private float thresholdDegrees = 9f;

    [Tooltip("Excursión (grados) de un movimiento brusco: a partir de aquí la intensidad es 1.")]
    [SerializeField, Min(0.1f)] private float fullDegrees = 25f;

    [Tooltip("Por debajo de esta excursión se cancela el tintineo en curso: el mece tiene que seguir para disparar.")]
    [SerializeField, Min(0f)] private float releaseDegrees = 4.5f;

    [Tooltip("Segundos que se espera para capturar el pico de la excursión antes de disparar.")]
    [SerializeField, Min(0f)] private float holdSeconds = 0.2f;

    [Tooltip("Cadencia máxima: segundos mínimos entre dos tintineos. Igual a la duración del clip.")]
    [SerializeField, Min(0f)] private float cooldownSeconds = 0.8f;

    [Header("Filtros")]
    [Tooltip("Constante de tiempo de la media rápida (s): sigue el balanceo.")]
    [SerializeField, Min(0.01f)] private float fastSeconds = 0.06f;

    [Tooltip("Constante de tiempo de la media lenta (s): estima el reposo hacia el que vuelve el foco.")]
    [SerializeField, Min(0.01f)] private float slowSeconds = 0.45f;

    private float fast, slow, cooldown, held, peak;
    private bool tracking, initialized;

    /// <summary>Cuántos tintineos ha disparado el foco (lectura para pruebas y calibración).</summary>
    public int RattlesFired { get; private set; }

    /// <summary>Intensidad (0..1) del último tintineo disparado.</summary>
    public float LastIntensity { get; private set; }

    /// <summary>Ángulo de balanceo inyectable en pruebas. Vacío: lee <see cref="HangingLamp.SwingAngle"/>.</summary>
    public System.Func<float> SwingAngleSource { get; set; }

    /// <summary>Vincula el foco (lo usa la fábrica del foco y las pruebas).</summary>
    public void Configure(HangingLamp target) => lamp = target;

    private void Awake()
    {
        if (lamp == null)
        {
            lamp = GetComponent<HangingLamp>();
        }

        if (lamp == null)
        {
            lamp = GetComponentInParent<HangingLamp>();
        }
    }

    private void FixedUpdate() => Tick(Time.fixedDeltaTime);

    /// <summary>
    /// Un paso del detector. Lo llama <see cref="FixedUpdate"/>; las pruebas de edición lo invocan a mano
    /// porque en EditMode no corre el bucle de física.
    /// </summary>
    public void Tick(float dt)
    {
        if (dt <= 0f)
        {
            return;
        }

        float angle = CurrentAngle();
        if (!initialized)
        {
            // La inclinación con la que arranca el foco no es un movimiento: se toma como reposo.
            initialized = true;
            fast = slow = angle;
            return;
        }

        fast = Mathf.Lerp(fast, angle, 1f - Mathf.Exp(-dt / fastSeconds));
        slow = Mathf.Lerp(slow, angle, 1f - Mathf.Exp(-dt / slowSeconds));
        cooldown = Mathf.Max(0f, cooldown - dt);

        float excursion = Mathf.Abs(fast - slow);
        if (excursion < releaseDegrees)
        {
            tracking = false;
        }

        if (!tracking && excursion > thresholdDegrees)
        {
            tracking = true;
            peak = excursion;
            held = 0f;
        }

        if (!tracking)
        {
            return;
        }

        // Se sostiene la excursión para disparar con el pico del balanceo, no con su primer roce.
        peak = Mathf.Max(peak, excursion);
        held += dt;
        if (held < holdSeconds)
        {
            return;
        }

        tracking = false;
        if (cooldown > 0f)
        {
            return;   // la cadencia manda: este movimiento no tintinea
        }

        LastIntensity = Mathf.Clamp01((peak - thresholdDegrees) / Mathf.Max(0.1f, fullDegrees - thresholdDegrees));
        RattlesFired++;
        cooldown = cooldownSeconds;

        CabinAudioController audio = CabinAudioController.Instance;
        if (audio != null)
        {
            audio.PlayChainRattle(LastIntensity);
        }
    }

    private float CurrentAngle()
    {
        if (SwingAngleSource != null)
        {
            return SwingAngleSource();
        }

        return lamp != null ? lamp.SwingAngle : 0f;
    }
}