using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Tanque de oxígeno del vehículo (S4-03, GDD 16.8.1). Es la cuenta regresiva sin retorno de la partida:
/// el oxígeno arranca en 1500 unidades, baja a 0.5 unidades por segundo y ese ritmo se incrementa un 30 %
/// cada 10–15 segundos. A la novena subida consecutiva suena la alarma del sistema (un aviso puntual de
/// 4.25 s, el clip del diseño); por debajo del 20 % de la capacidad hay estado crítico perceptible; al
/// llegar a 0 el jugador muere.
///
/// A diferencia de la energía, <b>lo consumido no se recupera jamás</b>: no existe ningún espejo de
/// <see cref="VehicleEnergyController.RestoreEnergy"/>, a propósito. La única defensa del jugador es
/// <see cref="ResetDrain"/>, que devuelve el ritmo y el conteo a su valor inicial sin devolver ni una
/// unidad, y que acciona la palanca de vaivén de la pared trasera (<see cref="SeesawLeverController"/>).
///
/// <b>No se apaga con el vehículo.</b> El GDD suspende sensores y movimiento cuando la energía llega a 0,
/// no los procesos vitales: este componente corre su propio <c>Update</c> y nunca consulta a
/// <see cref="VehiclePowerController"/>. Si alguien lo «arregla» acoplándolo al apagado, el jugador
/// podría sobrevivir indefinidamente quedándose sin energía.
///
/// Toda la regla vive en <see cref="Tick"/>, que es puro respecto al tiempo: las pruebas lo llaman con el
/// delta que quieran, sin Play Mode.
/// </summary>
[DisallowMultipleComponent]
public class VehicleOxygenController : MonoBehaviour
{
    [Header("Referencias (vacías = se resuelven solas)")]
    [Tooltip("Dial del tanque de oxígeno de la pared trasera. Recibe el nivel real (S4-04).")]
    [SerializeField] private OxygenGaugeDial dial;

    [Tooltip("Guardia de terreno: un vehículo ya destruido por caída no se vuelve a matar.")]
    [SerializeField] private VehicleTerrainGuard terrainGuard;

    [Header("Telemetría")]
    [SerializeField] private float currentOxygen;
    [SerializeField] private float currentDrainRate;
    [SerializeField] private int consecutiveIncrements;
    [SerializeField] private float secondsToNextIncrement;
    [SerializeField] private bool isCritical;
    [SerializeField] private bool isDead;

    [Header("Debug")]
    [Tooltip("Activa los logs de oxígeno en consola (alternar con la tecla 8).")]
    [SerializeField] private bool enableOxygenLogs = false;

    [Tooltip("Intervalo en segundos entre reportes periódicos del nivel de oxígeno.")]
    [SerializeField] private float logInterval = 5f;

    private VehicleStorageConfig config;
    private bool initialized;
    private bool alarmFired;
    private float logTimer;
    private float dialSearchCooldown;

    /// <summary>Oxígeno restante en unidades.</summary>
    public float CurrentOxygen => currentOxygen;

    /// <summary>Capacidad del tanque (GDD 16.8.1: 1500 unidades).</summary>
    public float MaxOxygen => Config.oxygenCapacity;

    /// <summary>Unidades por segundo que se están consumiendo ahora mismo.</summary>
    public float CurrentDrainRate => currentDrainRate;

    /// <summary>Incrementos del ritmo encadenados desde el último reinicio con la palanca.</summary>
    public int ConsecutiveIncrements => consecutiveIncrements;

    /// <summary>Segundos que faltan para el siguiente incremento del ritmo.</summary>
    public float SecondsToNextIncrement => secondsToNextIncrement;

    /// <summary>Nivel del tanque entre 0 (vacío) y 1 (lleno). Es lo que muestra el dial de la pared.</summary>
    public float Fill => MaxOxygen > 0f ? Mathf.Clamp01(currentOxygen / MaxOxygen) : 0f;

    /// <summary>True mientras el oxígeno está por debajo del umbral crítico (20 % de la capacidad).</summary>
    public bool IsCritical => isCritical;

    /// <summary>True cuando el tanque está vacío.</summary>
    public bool IsDepleted => currentOxygen <= 0f;

    /// <summary>True desde que el jugador murió por asfixia. El tanque deja de drenar.</summary>
    public bool IsDead => isDead;

    // Estado de ejecución, no dato de autoría: lo gobierna VehicleNoClipController y nunca se
    // serializa. Mientras está activo, Update no avanza el drenaje (modo no-clip).
    private bool consumptionPaused;

    /// <summary>True mientras el drenaje de oxígeno está en pausa (modo no-clip).</summary>
    public bool ConsumptionPaused
    {
        get => consumptionPaused;
        set => consumptionPaused = value;
    }

    /// <summary>True si la alarma ya sonó en el ciclo actual (se limpia con <see cref="ResetDrain"/>).</summary>
    public bool AlarmFired => alarmFired;

    /// <summary>
    /// Se invoca una sola vez cuando el oxígeno llega a 0 (GDD 16.8.1: «el jugador muere»). A dónde lleva
    /// el juego al jugador después lo decide el flujo de niveles (S4-08), igual que con
    /// <see cref="VehicleTerrainGuard.Destroyed"/>.
    /// </summary>
    public event Action<VehicleOxygenController> Died;

    /// <summary>Se invoca en cada subida del ritmo, con el número de subida consecutiva.</summary>
    public event Action<int> RateIncreased;

    /// <summary>Se invoca al disparar la alarma de peligro crítico, con su duración en segundos.</summary>
    public event Action<float> AlarmTriggered;

    /// <summary>Se invoca en cada flanco del estado crítico.</summary>
    public event Action<bool> CriticalChanged;

    /// <summary>Se invoca cada vez que la palanca de vaivén completa su recorrido.</summary>
    public event Action DrainReset;

    /// <summary>
    /// Parámetros del tanque. Se cargan del JSON externo si nadie los inyecta antes, de modo que el
    /// equipo los calibre sin recompilar y las pruebas los fijen sin tocar StreamingAssets
    /// (mismo trato que en <see cref="HandCrankController"/>).
    /// </summary>
    public VehicleStorageConfig Config
    {
        get => config ??= VehicleStorageConfigLoader.LoadConfig();
        set
        {
            config = value;
            initialized = false;
        }
    }

    /// <summary>Dial que muestra el nivel real del tanque.</summary>
    public OxygenGaugeDial Dial { get => dial; set => dial = value; }

    /// <summary>Guardia de terreno del vehículo.</summary>
    public VehicleTerrainGuard TerrainGuard { get => terrainGuard; set => terrainGuard = value; }

    /// <summary>
    /// Sorteo del intervalo entre incrementos. Inyectable para que las pruebas sean deterministas;
    /// en el juego es <see cref="UnityEngine.Random.Range(float, float)"/>.
    /// </summary>
    public Func<float, float, float> RandomRange { get; set; } = UnityEngine.Random.Range;

    /// <summary>Activa o desactiva los logs de oxígeno en consola.</summary>
    public bool EnableOxygenLogs { get => enableOxygenLogs; set => enableOxygenLogs = value; }

    /// <summary>Deja el tanque como al empezar la partida: lleno, al ritmo inicial y sin incrementos.</summary>
    public void Initialize()
    {
        currentOxygen = Config.oxygenCapacity;
        currentDrainRate = Config.oxygenInitialDrainRate;
        consecutiveIncrements = 0;
        alarmFired = false;
        isCritical = false;
        isDead = false;
        logTimer = 0f;
        secondsToNextIncrement = DrawInterval();
        initialized = true;
    }

    /// <summary>
    /// Avanza el tanque <paramref name="deltaTime"/> segundos: drena, resuelve los incrementos que toquen,
    /// actualiza el estado crítico y, si llegó a 0, mata al jugador. Idempotente una vez muerto.
    /// </summary>
    public void Tick(float deltaTime)
    {
        if (!initialized)
        {
            Initialize();
        }

        if (deltaTime <= 0f || isDead)
        {
            return;
        }

        currentOxygen = Mathf.Max(0f, currentOxygen - currentDrainRate * deltaTime);

        // El bucle (y no un simple if) cubre un deltaTime mayor que el intervalo sorteado: un parón del
        // editor no debe regalar incrementos. El sobrante se arrastra al siguiente intervalo.
        secondsToNextIncrement -= deltaTime;
        while (secondsToNextIncrement <= 0f && !IsDepleted)
        {
            ApplyIncrement();
        }

        UpdateCriticalState();

        if (IsDepleted)
        {
            Die();
        }
    }

    /// <summary>
    /// Reinicio del incremento (GDD 16.8.1): el ritmo vuelve a su valor inicial, el conteo consecutivo a
    /// cero y el intervalo se vuelve a sortear. <b>No devuelve oxígeno:</b> lo consumido está consumido.
    /// Es la única acción que el jugador tiene contra el tanque, y funciona también con el vehículo
    /// apagado por energía 0 porque la palanca es una acción manual (S4-02).
    /// </summary>
    public void ResetDrain()
    {
        if (!initialized)
        {
            Initialize();
            return;
        }

        if (isDead)
        {
            return;
        }

        currentDrainRate = Config.oxygenInitialDrainRate;
        consecutiveIncrements = 0;
        alarmFired = false;
        secondsToNextIncrement = DrawInterval();

        if (enableOxygenLogs)
        {
            Debug.Log($"[VehicleOxygen] ⟲ Ritmo reiniciado a {currentDrainRate:F2} u/s | Oxígeno: {currentOxygen:F1}/{MaxOxygen:F0} (no se devuelve lo consumido).");
        }

        DrainReset?.Invoke();
    }

    private void ApplyIncrement()
    {
        currentDrainRate *= Config.OxygenIncrementFactor;
        consecutiveIncrements++;
        secondsToNextIncrement += DrawInterval();

        if (enableOxygenLogs)
        {
            Debug.Log($"[VehicleOxygen] ▲ Subida #{consecutiveIncrements} (+{Config.oxygenIncrementPercent:0}%) | Ritmo: {currentDrainRate:F3} u/s | Siguiente en {secondsToNextIncrement:F1} s.");
        }

        RateIncreased?.Invoke(consecutiveIncrements);

        // La alarma suena una sola vez por ciclo: a la novena subida consecutiva. Tras ella el incremento
        // sigue su curso y no vuelve a avisar hasta que la palanca reinicie el conteo (decisión de PM).
        if (!alarmFired && consecutiveIncrements >= Config.oxygenAlarmIncrementCount)
        {
            alarmFired = true;
            float seconds = Config.oxygenAlarmSeconds;

            if (CabinAudioController.Instance != null)
            {
                CabinAudioController.Instance.PlayAlarm();
            }

            if (enableOxygenLogs)
            {
                Debug.LogWarning($"[VehicleOxygen] ⚠ ALARMA: {consecutiveIncrements} subidas consecutivas sin reinicio.");
            }

            AlarmTriggered?.Invoke(seconds);
        }
    }

    /// <summary>
    /// Estado crítico del 20 % (mesa de sonido del diseño). Como el oxígeno no se recupera nunca, una vez
    /// cruzado el umbral ya no se vuelve atrás: el flanco solo puede ocurrir una vez por partida.
    /// </summary>
    private void UpdateCriticalState()
    {
        bool critical = currentOxygen < Config.OxygenCriticalUnits;
        if (critical == isCritical)
        {
            return;
        }

        isCritical = critical;

        if (CabinAudioController.Instance != null)
        {
            CabinAudioController.Instance.SetCriticalBreathing(critical);
        }

        if (enableOxygenLogs && critical)
        {
            Debug.LogWarning($"[VehicleOxygen] ⚠ ESTADO CRÍTICO: oxígeno por debajo de {Config.OxygenCriticalUnits:F0} unidades ({Config.oxygenCriticalPercent:0}%).");
        }

        CriticalChanged?.Invoke(critical);
    }

    /// <summary>
    /// Muerte por asfixia. El corte de control es el mismo que el de la caída por un barranco
    /// (<see cref="VehicleTerrainGuard"/>): marcha a N, propulsión y cámara muertas, el cuerpo quieto y el
    /// audio del nivel desvaneciéndose. Si el vehículo ya estaba destruido por caída no se repite nada:
    /// el jugador ya había perdido, solo se anuncia el hecho a quien escuche <see cref="Died"/>.
    /// </summary>
    private void Die()
    {
        if (isDead)
        {
            return;
        }

        isDead = true;

        CabinAudioController audioController = CabinAudioController.Instance;
        if (audioController != null)
        {
            audioController.StopAlarm();
            audioController.SetCriticalBreathing(false);
        }

        if (terrainGuard == null || !terrainGuard.IsDestroyed)
        {
            EndControl();
            PlayDeathFeedback();
        }

        if (enableOxygenLogs)
        {
            Debug.LogWarning("[VehicleOxygen] ☠ Oxígeno agotado: el jugador muere.");
        }

        Died?.Invoke(this);
    }

    private void EndControl()
    {
        VehicleMovementController movement = GetComponent<VehicleMovementController>();
        if (movement != null)
        {
            movement.CurrentMarcha = Marcha.N;
            movement.CurrentDirection = DireccionPalanca.Ninguna;
            movement.enabled = false;
        }

        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null && !body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }

        CabinCameraLook look = GetComponentInChildren<CabinCameraLook>(true);
        if (look != null)
        {
            look.enabled = false;
        }
    }

    private void PlayDeathFeedback()
    {
        CabinAudioController audioController = CabinAudioController.Instance;
        if (audioController == null)
        {
            return;
        }

        audioController.SetMarcha(Marcha.N);
        audioController.PlayDeath();
        audioController.FadeOutLevel();
    }

    /// <summary>Sortea el siguiente intervalo entre incrementos, con un suelo que impide bucles infinitos.</summary>
    private float DrawInterval()
    {
        float min = Config.oxygenIncrementMinSeconds;
        float max = Mathf.Max(min, Config.oxygenIncrementMaxSeconds);
        Func<float, float, float> draw = RandomRange ?? UnityEngine.Random.Range;
        return Mathf.Max(0.01f, draw(min, max));
    }

    private void Awake()
    {
        if (terrainGuard == null)
        {
            terrainGuard = GetComponent<VehicleTerrainGuard>();
        }

        Initialize();
    }

    private void Start()
    {
        ResolveDial();
    }

    private void Update()
    {
        CheckLogToggleInput();

        // Modo no-clip: el drenaje de oxígeno queda en pausa; el tanque no baja.
        if (consumptionPaused) return;

        Tick(Time.deltaTime);
        EmitPeriodicLog(Time.deltaTime);
        PushLevelToDial(Time.deltaTime);
    }

    /// <summary>
    /// Empuja el nivel real al dial de la pared trasera y apaga su valor provisional de prueba (S4-04
    /// dejó <see cref="OxygenGaugeDial.SetLevel"/> esperando justo esto). Si el dial todavía no existe,
    /// el nivel sigue expuesto en <see cref="Fill"/> y se reintenta la búsqueda cada segundo, de modo que
    /// engancha solo en cuanto aparezca.
    /// </summary>
    private void PushLevelToDial(float deltaTime)
    {
        if (dial == null)
        {
            dialSearchCooldown -= deltaTime;
            if (dialSearchCooldown > 0f)
            {
                return;
            }

            ResolveDial();
            if (dial == null)
            {
                return;
            }
        }

        SyncDial();
    }

    /// <summary>
    /// Apaga el valor provisional de prueba del dial y le pasa el nivel real (S4-04 dejó
    /// <see cref="OxygenGaugeDial.SetLevel"/> esperando exactamente esto). Sin dial no hace nada: el
    /// nivel sigue expuesto en <see cref="Fill"/>.
    /// </summary>
    public void SyncDial()
    {
        if (dial == null)
        {
            return;
        }

        dial.UseProvisionalTestLevel = false;
        dial.SetLevel(Fill);
    }

    private void ResolveDial()
    {
        dialSearchCooldown = 1f;

        if (dial != null)
        {
            return;
        }

        dial = GetComponentInChildren<OxygenGaugeDial>(true);
        if (dial == null)
        {
            dial = FindFirstObjectByType<OxygenGaugeDial>();
        }

        if (dial != null)
        {
            dial.UseProvisionalTestLevel = false;
            dial.SetLevel(Fill);
            dial.SnapToTarget();
        }
    }

    private void CheckLogToggleInput()
    {
        if (Keyboard.current == null)
        {
            return;
        }

        bool pressed8 = (Keyboard.current.digit8Key != null && Keyboard.current.digit8Key.wasPressedThisFrame)
                     || (Keyboard.current.numpad8Key != null && Keyboard.current.numpad8Key.wasPressedThisFrame);

        if (pressed8)
        {
            enableOxygenLogs = !enableOxygenLogs;
            string estado = enableOxygenLogs ? "<color=green>ACTIVADOS</color>" : "<color=red>DESACTIVADOS</color>";
            Debug.Log($"[VehicleOxygen] Logs de oxígeno: {estado} (Tecla 8).");
        }
    }

    private void EmitPeriodicLog(float deltaTime)
    {
        if (!enableOxygenLogs || isDead)
        {
            logTimer = 0f;
            return;
        }

        logTimer += deltaTime;
        if (logTimer < logInterval)
        {
            return;
        }

        logTimer = 0f;
        Debug.Log($"[VehicleOxygen] O₂ {currentOxygen:F1}/{MaxOxygen:F0} ({Fill:P0}) | Ritmo: {currentDrainRate:F3} u/s | Subidas: {consecutiveIncrements} | Siguiente en {secondsToNextIncrement:F1} s.");
    }
}
