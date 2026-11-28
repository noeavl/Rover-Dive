using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Sonidos que el monstruo puede disparar (S5-10, GDD 16.6: Reacciones 2, 4 y 5).</summary>
public enum MonsterSoundEvent
{
    /// <summary>Reacción 2: se detiene junto al vehículo.</summary>
    Interact = 0,

    /// <summary>Reacción 4: abolla la cabina.</summary>
    Impact = 1,

    /// <summary>Reacción 5: destruye el vehículo.</summary>
    Death = 2
}

/// <summary>
/// El monstruo del nivel 2 (S5-02, GDD 16.6): objeto «Activo» que recorre el mapa por turnos y elige su
/// objetivo por Atracción. Encadena las decisiones puras de <see cref="MonsterBrain"/> con el cuerpo
/// físico:
/// <list type="bullet">
/// <item><b>Ciclo de «Turno»</b>: espera de 7 a 10 s, ejecuta su desplazamiento y <b>solo cuando este
/// termina</b> sortea una espera nueva dentro del mismo rango.</item>
/// <item><b>Decisión 30/70</b>: 30 % comportamiento aleatorio, 70 % «Acción determinada».</item>
/// <item><b>Selección jerárquica</b> entre los objetos de <see cref="AttractionRegistry"/>.</item>
/// <item><b>Desplazamiento</b> hacia el punto de llegada del plan, sin pathfinding: atraviesa paredes,
/// rocas y hoyos, nunca sale del mapa y nunca cae por un borde (GDD 1.1 §17.2).</item>
/// </list>
/// <para>
/// <b>Lo que esta HU no hace, a propósito.</b> No implementa <see cref="IEnemyReaction"/>: el
/// <see cref="SensorEffectsManager"/> prefiere cualquier implementación no provisional de la escena, así
/// que hacerlo aquí desplazaría en silencio a <see cref="ProvisionalEnemyReaction"/> y cambiaría el
/// comportamiento de los sensores. La Reacción del monstruo y sus 5 acciones frente al vehículo llegan con
/// S5-03 y S5-04. Tampoco lleva <see cref="AttractionBody"/>: el monstruo es «Interesado», no emisor
/// (regla 7 de la HU), y por eso tampoco aparece en su propia lista de objetivos.
/// </para>
/// <para>
/// Todo el tiempo pasa por <see cref="Tick"/>, puro respecto al reloj, y todo el azar por
/// <see cref="Random01"/>: las pruebas EditMode avanzan el turno con el delta que quieran y fijan las
/// tiradas sin Play Mode.
/// </para>
/// <para>
/// <b>Puntos de extensión para las Reacciones 1 a 3 (S5-03).</b> <see cref="ExternalControl"/> congela
/// <see cref="Tick"/> por completo (sin perder el progreso de la espera ni del desplazamiento en curso)
/// mientras <see cref="MonsterVehicleReactionController"/> mueve el mismo <see cref="Rigidbody"/> a mano;
/// y <see cref="ExcludeFromNextDeterminedTurn"/> veda un objeto de ser elegido como objetivo del próximo
/// turno (Escenario 4), consumiéndose una sola vez.
/// </para>
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class MonsterController : MonoBehaviour
{
    /// <summary>En qué parte del «Turno» está el monstruo.</summary>
    public enum TurnPhase
    {
        /// <summary>Esperando a que termine el «Turno» para volver a desplazarse.</summary>
        Waiting,

        /// <summary>Ejecutando el desplazamiento del turno.</summary>
        Moving
    }

    [Header("Configuración")]
    [Tooltip("Capas que cuentan como suelo al sondear la altura del terreno.")]
    [SerializeField] private LayerMask groundLayers = ~0;

    [Tooltip("Límites del mapa si no hay nivel instalado del que deducirlos. Tamaño 0 = sin límites.")]
    [SerializeField] private Bounds mapBoundsOverride;

    [Tooltip("Imprime en consola cada decisión de turno.")]
    [SerializeField] private bool enableMonsterLogs;

    [Header("Telemetría (solo lectura)")]
    [Tooltip("Parte del turno en curso.")]
    [SerializeField] private TurnPhase phase = TurnPhase.Waiting;

    [Tooltip("Segundos que faltan para que termine la espera del turno.")]
    [SerializeField] private float secondsToNextTurn;

    [Tooltip("Segundos que lleva el desplazamiento en curso.")]
    [SerializeField] private float displacementSeconds;

    private readonly List<MonsterTargetSnapshot> targets = new List<MonsterTargetSnapshot>();
    private readonly HashSet<object> excludedFromNextDeterminedTurn = new HashSet<object>();

    private MonsterConfig config;
    private Rigidbody body;
    private Bounds mapBounds;
    private MonsterTurnPlan plan;
    private bool started;
    private bool forcedDeterminedNext;

    /// <summary>Se invoca al abrir cada turno, con el plan recién decidido.</summary>
    public event Action<MonsterTurnPlan> TurnStarted;

    /// <summary>
    /// Sonido de una reacción del monstruo (S5-10). Lo dispara la reacción que corresponda —2, 4 o 5—
    /// y lo escucha <see cref="MonsterSoundBridge"/>, que lo enruta a <see cref="MonsterAudioGateway"/>.
    /// Vive aquí y no en cada reacción para que todas suenen por el mismo punto (Regla 1).
    /// </summary>
    public event Action<MonsterSoundEvent> SoundEvent;

    /// <summary>Dispara <see cref="SoundEvent"/>. Lo llaman las reacciones del monstruo cuando ocurren.</summary>
    public void RaiseSound(MonsterSoundEvent sound) => SoundEvent?.Invoke(sound);

    /// <summary>
    /// Conductas del monstruo. Se cargan del JSON externo si nadie las inyecta antes, de modo que el
    /// equipo las calibre sin recompilar y las pruebas las fijen sin tocar StreamingAssets.
    /// </summary>
    public MonsterConfig Config
    {
        get => config ??= MonsterConfigLoader.LoadConfig();
        set => config = value != null ? value.Sanitized() : null;
    }

    /// <summary>Cuerpo físico del monstruo.</summary>
    public Rigidbody Body => body != null ? body : (body = GetComponent<Rigidbody>());

    /// <summary>
    /// Fuente de azar (0–1). Inyectable para que las pruebas sean deterministas; en el juego es
    /// <see cref="UnityEngine.Random.value"/>. El orden en que se consume está en
    /// <see cref="MonsterBrain.PlanTurn"/>.
    /// </summary>
    public Func<float> Random01 { get; set; } = () => UnityEngine.Random.value;

    /// <summary>True si el monstruo debe existir en el nivel (perfil y amenazas permitidas).</summary>
    public static bool ShouldSpawn(MonsterProfile profile, bool allowsThreats)
    {
        return profile != MonsterProfile.None && allowsThreats;
    }

    /// <summary>Parte del turno en curso.</summary>
    public TurnPhase Phase => phase;

    /// <summary>Segundos que faltan para que termine la espera del turno.</summary>
    public float SecondsToNextTurn => secondsToNextTurn;

    /// <summary>Segundos que lleva el desplazamiento en curso.</summary>
    public float DisplacementSeconds => displacementSeconds;

    /// <summary>Plan del turno en curso.</summary>
    public MonsterTurnPlan CurrentPlan => plan;

    /// <summary>Límites del mapa dentro de los que se mueve. Tamaño 0 = sin límites.</summary>
    public Bounds MapBounds
    {
        get => mapBounds;
        set => mapBounds = value;
    }

    /// <summary>Capas que cuentan como suelo al sondear la altura del terreno.</summary>
    public LayerMask GroundLayers
    {
        get => groundLayers;
        set => groundLayers = value;
    }

    /// <summary>Activa o desactiva los logs del monstruo en consola.</summary>
    public bool EnableMonsterLogs
    {
        get => enableMonsterLogs;
        set => enableMonsterLogs = value;
    }

    /// <summary>
    /// Congela el ciclo de «Turno» por completo mientras es <c>true</c> (S5-03): <see cref="Tick"/> se
    /// vuelve un no-op, sin perder el progreso de la espera ni del desplazamiento en curso, mientras otro
    /// componente (<see cref="MonsterVehicleReactionController"/>) mueve el mismo <see cref="Body"/> a
    /// mano. Al volver a <c>false</c> el turno retoma exactamente donde iba.
    /// </summary>
    public bool ExternalControl { get; set; }

    /// <summary>Posición actual en el mundo, leída del cuerpo físico cuando lo hay.</summary>
    public Vector3 CurrentPosition
    {
        get => body != null ? body.position : transform.position;
        private set
        {
            transform.position = value;
            if (body != null)
            {
                body.position = value;
            }
        }
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        mapBounds = mapBoundsOverride;
        EnforceRigidbodySetup();
    }

    private void Start()
    {
        LevelSession.EnsureInstalled();
        MonsterProfile profile = LevelSession.MonsterProfile;
        if (!ShouldSpawn(profile, LevelSession.AllowsThreats))
        {
            if (enableMonsterLogs)
            {
                Debug.Log("[Monstruo] El nivel instalado no admite monstruo: se queda fuera.");
            }

            gameObject.SetActive(false);
            return;
        }

        if (TryResolveMapBounds(LevelSession.Current, out Bounds levelBounds))
        {
            mapBounds = levelBounds;
        }

        // Si lo colocaron fuera del mapa del nivel, entra antes del primer turno.
        Vector3 inside = MonsterBrain.ClampInsideMap(CurrentPosition, mapBounds, Config.edgeMarginMeters);
        if ((inside - CurrentPosition).sqrMagnitude > 0f)
        {
            Debug.LogWarning($"[Monstruo] Colocado fuera del mapa del nivel; se reubica en {inside}.");
            CurrentPosition = inside;
        }

        BeginWait();
        started = true;
    }

    private void FixedUpdate()
    {
        if (!started)
        {
            return;
        }

        Tick(Time.fixedDeltaTime);
    }

    /// <summary>
    /// Configura el cuerpo físico: mismo modelo que el vehículo (Rigidbody no cinemático), pero sin
    /// gravedad y sin rotación propia. Nunca cae por un borde porque nada tira de él hacia abajo: la
    /// altura la decide el sondeo del terreno. La masa y la amortiguación salen de la configuración
    /// porque son las que convierten los 50 N del GDD en aceleración y velocidad punta.
    /// </summary>
    public void EnforceRigidbodySetup()
    {
        if (body == null)
        {
            body = GetComponent<Rigidbody>();
        }

        if (body == null)
        {
            return;
        }

        MonsterConfig cfg = Config;
        body.isKinematic = false;
        body.useGravity = false;
        body.constraints = RigidbodyConstraints.FreezeRotation;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.mass = cfg.massKg;
        body.linearDamping = cfg.linearDamping;
        body.angularDamping = 0f;
    }

    /// <summary>
    /// Arranca el ciclo de turnos desde cero. Lo llama <see cref="Start"/>; las pruebas lo usan para
    /// empezar con una configuración y unas tiradas propias.
    /// </summary>
    public void Initialize()
    {
        BeginWait();
        started = true;
    }

    /// <summary>
    /// Avanza el reloj del monstruo. Se espera <b>o</b> se desplaza, nunca las dos cosas: a diferencia de
    /// los turnos periódicos de <see cref="AttractionBody"/>, los del monstruo van en serie, así que un
    /// delta enorme no puede consumir dos esperas de golpe. El sobrante de la espera se le regala al
    /// desplazamiento que abre.
    /// </summary>
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f || ExternalControl)
        {
            return;
        }

        if (phase == TurnPhase.Waiting)
        {
            secondsToNextTurn -= deltaTime;
            if (secondsToNextTurn > 0f)
            {
                return;
            }

            float leftover = -secondsToNextTurn;
            secondsToNextTurn = 0f;
            BeginDisplacement();
            if (phase == TurnPhase.Moving && leftover > 0f)
            {
                AdvanceDisplacement(leftover);
            }

            return;
        }

        AdvanceDisplacement(deltaTime);
    }

    /// <summary>
    /// Instantáneas de todos los objetos con Atracción vivos del nivel. Se filtran los destruidos y los
    /// desactivados: <see cref="AttractionRegistry"/> es estático y puede conservar entradas muertas.
    /// También se filtra cualquier snapshot cuya <see cref="MonsterTargetSnapshot.Identity"/> esté vedada
    /// por <see cref="ExcludeFromNextDeterminedTurn"/> (Escenario 4, S5-03).
    /// </summary>
    public IReadOnlyList<MonsterTargetSnapshot> CollectTargets()
    {
        targets.Clear();
        IReadOnlyList<AttractionBody> bodies = AttractionRegistry.All;
        for (int i = 0; i < bodies.Count; i++)
        {
            AttractionBody attraction = bodies[i];
            if (attraction == null || !attraction.isActiveAndEnabled)
            {
                continue;
            }

            MonsterTargetSnapshot snapshot = MonsterTargetSnapshot.From(attraction);
            if (excludedFromNextDeterminedTurn.Count > 0
                && snapshot.Identity != null
                && excludedFromNextDeterminedTurn.Contains(snapshot.Identity))
            {
                continue;
            }

            targets.Add(snapshot);
        }

        return targets;
    }

    /// <summary>
    /// Veda a <paramref name="identity"/> de ser elegido como objetivo de la «Acción determinada» del
    /// próximo turno (Escenario 4, S5-03): <see cref="CollectTargets"/> descarta cualquier
    /// <see cref="MonsterTargetSnapshot"/> cuya <see cref="MonsterTargetSnapshot.Identity"/> coincida. La
    /// exclusión se consume una sola vez, en el siguiente <see cref="BeginDisplacement"/>. Un
    /// <paramref name="identity"/> nulo no hace nada.
    /// </summary>
    public void ExcludeFromNextDeterminedTurn(object identity)
    {
        if (identity != null)
        {
            excludedFromNextDeterminedTurn.Add(identity);
        }
    }

    /// <summary>
    /// Velocidad horizontal (m/s) con la que acercarse al punto de llegada: acelera a <c>F / m</c> hasta
    /// la velocidad punta y frena con esa misma aceleración para no pasarse del rango intermedio. Los
    /// 50 N del GDD empujan y frenan por igual.
    /// </summary>
    public static float SpeedTowards(float currentSpeed, float remaining, float acceleration, float maxSpeed, float deltaTime)
    {
        if (remaining <= 0f || acceleration <= 0f || maxSpeed <= 0f)
        {
            return 0f;
        }

        float stoppable = Mathf.Sqrt(2f * acceleration * remaining);
        float accelerated = Mathf.Max(0f, currentSpeed) + acceleration * Mathf.Max(0f, deltaTime);
        return Mathf.Min(Mathf.Min(accelerated, maxSpeed), stoppable);
    }

    /// <summary>
    /// Velocidad vertical (m/s) que lleva al monstruo a la altura del suelo sondeado. Sin suelo —un hoyo
    /// o un barranco— devuelve 0: el monstruo conserva su altura y lo cruza sin caer (GDD 1.1 §17.2).
    /// </summary>
    public static float VerticalSpeedToGround(float currentY, bool hasGround, float groundY, float groundOffset, float deltaTime)
    {
        if (!hasGround || deltaTime <= 0f)
        {
            return 0f;
        }

        return (groundY + groundOffset - currentY) / deltaTime;
    }

    /// <summary>
    /// Límites del mapa de un nivel instalado, deducidos de la geometría de su terreno. Se resuelven en
    /// tiempo de ejecución porque el nivel se instancia al dar Play desde <c>Resources/Levels</c>: ningún
    /// valor guardado en la escena podría conocerlos.
    /// </summary>
    public static bool TryResolveMapBounds(LevelDefinition level, out Bounds bounds)
    {
        bounds = default;
        if (level == null)
        {
            return false;
        }

        Transform terrain = level.transform.Find(LevelGeometryBuilder.TerrainName);
        Renderer[] renderers = (terrain != null ? terrain : level.transform).GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return false;
        }

        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return true;
    }

    /// <summary>Fuerza una «Acción determinada» inmediata, sin esperar el Turno ni el sorteo 30/70.</summary>
    public void ForceDeterminedTurnNow()
    {
        if (!started)
        {
            return;
        }

        if (phase == TurnPhase.Waiting)
        {
            BeginDisplacement(true);
        }
        else
        {
            forcedDeterminedNext = true;
        }
    }

    /// <summary>Coloca el monstruo en <paramref name="position"/> y anula su velocidad.</summary>
    public void Teleport(Vector3 position)
    {
        CurrentPosition = position;
        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
        }
    }

    /// <summary>Sale del Área de <paramref name="area"/> por el lado más cercano.</summary>
    public void TeleportOutside(AttractionBody area)
    {
        if (area == null)
        {
            return;
        }

        Vector3 center = area.transform.position;
        Vector3 away = CurrentPosition - center;
        away.y = 0f;
        if (away.sqrMagnitude < 1e-6f)
        {
            away = Vector3.forward;
        }

        float radius = area.CurrentRadius + Mathf.Max(0f, Config.edgeMarginMeters);
        Teleport(center + away.normalized * radius);
    }

    private void BeginWait()
    {
        phase = TurnPhase.Waiting;
        displacementSeconds = 0f;
        MonsterConfig cfg = Config;
        secondsToNextTurn = Mathf.Lerp(cfg.turnMinSeconds, cfg.turnMaxSeconds, Mathf.Clamp01(Random01()));
    }

    private void BeginDisplacement(bool forceDetermined = false)
    {
        MonsterConfig cfg = Config;
        IReadOnlyList<MonsterTargetSnapshot> currentTargets = CollectTargets();
        excludedFromNextDeterminedTurn.Clear();

        bool determined = forceDetermined || forcedDeterminedNext;
        forcedDeterminedNext = false;

        plan = MonsterBrain.PlanTurn(
            CurrentPosition,
            currentTargets,
            cfg,
            mapBounds,
            determined ? 1f : Random01(),
            Random01(),
            Random01(),
            Random01(),
            Random01());

        phase = TurnPhase.Moving;
        displacementSeconds = 0f;

        if (enableMonsterLogs)
        {
            string what = plan.Kind == MonsterTurnKind.Wander
                ? "comportamiento aleatorio"
                : $"acción determinada hacia el objetivo {plan.TargetIndex}";
            Debug.Log($"[Monstruo] Turno nuevo: {what}, {plan.Distance:0.0} m hasta {plan.LandingPoint}.");
        }

        TurnStarted?.Invoke(plan);
    }

    private void AdvanceDisplacement(float deltaTime)
    {
        MonsterConfig cfg = Config;
        displacementSeconds += deltaTime;

        Vector3 position = CurrentPosition;

        // Red de seguridad: el plan ya aterriza dentro del mapa, pero si algo empujara al monstruo
        // fuera, vuelve dentro sin caer (Escenario 4: «nunca sale del mapa ni cae por un borde»).
        Vector3 inside = MonsterBrain.ClampInsideMap(position, mapBounds, cfg.edgeMarginMeters);
        if ((inside - position).sqrMagnitude > 0f)
        {
            position = inside;
            CurrentPosition = position;
        }

        Vector3 toLanding = plan.LandingPoint - position;
        toLanding.y = 0f;
        float remaining = toLanding.magnitude;

        bool overshot = plan.HasMovement && Vector3.Dot(toLanding, plan.Direction) <= 0f;
        if (!plan.HasMovement || remaining <= cfg.arrivalToleranceMeters || overshot)
        {
            EndDisplacement(false);
            return;
        }

        if (displacementSeconds >= cfg.maxDisplacementSeconds)
        {
            EndDisplacement(true);
            return;
        }

        if (body == null)
        {
            return;
        }

        float currentSpeed = new Vector2(body.linearVelocity.x, body.linearVelocity.z).magnitude;
        float speed = SpeedTowards(currentSpeed, remaining, cfg.Acceleration, cfg.TerminalSpeed, deltaTime);

        bool hasGround = TerrainGround.TryGetGroundHeight(
            transform, 0f, 0f, groundLayers, TerrainRulesLoader.Current, out float groundY);
        float verticalSpeed = VerticalSpeedToGround(position.y, hasGround, groundY, cfg.groundOffsetMeters, deltaTime);

        Vector3 direction = toLanding / remaining;
        body.linearVelocity = new Vector3(direction.x * speed, verticalSpeed, direction.z * speed);
    }

    private void EndDisplacement(bool timedOut)
    {
        if (body != null)
        {
            Vector3 velocity = body.linearVelocity;
            velocity.x = 0f;
            velocity.z = 0f;
            body.linearVelocity = velocity;
        }

        if (timedOut && enableMonsterLogs)
        {
            Debug.LogWarning($"[Monstruo] El desplazamiento superó los {Config.maxDisplacementSeconds} s y se da por terminado.");
        }

        BeginWait();
    }

    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        if (plan.HasMovement)
        {
            Gizmos.color = plan.Kind == MonsterTurnKind.Determined ? Color.red : Color.cyan;
            Gizmos.DrawLine(CurrentPosition, plan.LandingPoint);
            Gizmos.DrawWireSphere(plan.LandingPoint, 1.5f);
        }

        if (mapBounds.size.sqrMagnitude > 0f)
        {
            Gizmos.color = new Color(1f, 1f, 1f, 0.35f);
            Gizmos.DrawWireCube(
                new Vector3(mapBounds.center.x, CurrentPosition.y, mapBounds.center.z),
                new Vector3(mapBounds.size.x, 0.1f, mapBounds.size.z));
        }
    }
}
