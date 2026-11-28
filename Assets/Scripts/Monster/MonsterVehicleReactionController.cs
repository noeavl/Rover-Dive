using UnityEngine;

/// <summary>
/// Las Reacciones 1 a 3 del monstruo frente al vehículo (S5-03, GDD 16.6): rondar, interactuar y seguir,
/// activadas por el nivel de Reacción que el monstruo acumula hacia el vehículo. Vive en el mismo prefab
/// que <see cref="MonsterController"/> y mueve el mismo <see cref="Rigidbody"/>, congelando el ciclo de
/// «Turno» mientras dura (<see cref="MonsterController.ExternalControl"/>) en vez de cancelarlo.
/// <para>
/// <b>Cómo conoce al vehículo y su Área.</b> Igual patrón que <see cref="LaRoca"/>:
/// <c>FindFirstObjectByType&lt;VehicleMovementController&gt;()</c> para su posición y orientación. El radio
/// vigente del Área sale de <see cref="IEnvironmentAttention.GetAttractionRadius"/>, resuelto por el mismo
/// <see cref="SensorEffectsManager"/> que usan los sensores (<see cref="SensorEffectsManager.Attention"/>),
/// sin tocar <see cref="AttractionRegistry"/> ni duplicar su lógica de resolución.
/// </para>
/// <para>
/// <b>Cómo trackea su Reacción hacia el vehículo.</b> El monstruo lleva un
/// <see cref="ProvisionalInterested"/> más (sin modificarlo): así sigue recibiendo gratis los incrementos
/// por uso de sensores del jugador vía <see cref="ProvisionalEnemyReaction"/>, y esta HU <b>no</b>
/// implementa <see cref="IEnemyReaction"/> en el monstruo, que desplazaría la resolución de
/// <see cref="SensorEffectsManager.ResolveProvider{TPort,TProvisional}"/> para toda la escena.
/// </para>
/// <para>
/// <b>Lo que esta HU no hace.</b> Reacciones 4 y 5 (S5-04), sonidos (S5-10), e integración real en el
/// nivel 2 (S5-07: hoy el vehículo no es un <see cref="AttractionBody"/>, así que la exclusión de turno de
/// <see cref="MonsterController.ExcludeFromNextDeterminedTurn"/> no tiene efecto observable en el juego
/// todavía). Ninguna de las 3 Reacciones daña el vehículo ni la cabina.
/// </para>
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MonsterController))]
[RequireComponent(typeof(ProvisionalInterested))]
public class MonsterVehicleReactionController : MonoBehaviour
{
    /// <summary>En qué parte de una Reacción está el monstruo.</summary>
    public enum ReactionPhase
    {
        /// <summary>Observando su Reacción hacia el vehículo; ninguna Reacción está activa.</summary>
        Idle,

        /// <summary>Ejecutando Rondar, Interacción o Seguir.</summary>
        Active,

        /// <summary>Saliendo del Área de Atracción del vehículo a paso lento.</summary>
        Exiting
    }

    [Header("Configuración")]
    [Tooltip("Vehículo del jugador. Vacío: se busca en la escena al evaluar.")]
    [SerializeField] private VehicleMovementController vehicle;

    [Header("Telemetría (solo lectura)")]
    [SerializeField] private ReactionPhase phase = ReactionPhase.Idle;
    [SerializeField] private MonsterReactionLevel activeLevel = MonsterReactionLevel.None;
    [SerializeField] private float phaseSecondsElapsed;

    private MonsterReactionConfig config;
    private MonsterController monsterController;
    private ProvisionalInterested interested;
    private SensorEffectsManager sensorEffectsManager;

    private int sideSign = 1;
    private Vector3 activeTargetPoint;
    private Vector3 exitDirection;
    private float reactionAccumulator = float.NaN;

    /// <summary>Umbrales y efectos de las 3 Reacciones. Se cargan del JSON externo si nadie las inyecta.</summary>
    public MonsterReactionConfig Config
    {
        get => config ??= MonsterReactionConfigLoader.LoadConfig();
        set => config = value != null ? value.Sanitized() : null;
    }

    /// <summary>Vehículo del jugador (inyectable para pruebas).</summary>
    public VehicleMovementController Vehicle
    {
        get => vehicle;
        set => vehicle = value;
    }

    /// <summary>En qué parte de una Reacción está el monstruo.</summary>
    public ReactionPhase Phase => phase;

    /// <summary>Cuál de las 3 Reacciones está activa; <see cref="MonsterReactionLevel.None"/> en reposo.</summary>
    public MonsterReactionLevel ActiveLevel => activeLevel;

    /// <summary>Segundos transcurridos de la fase activa o de salida en curso.</summary>
    public float PhaseSecondsElapsed => phaseSecondsElapsed;

    /// <summary>Reacción acumulada del monstruo hacia el vehículo, leída de su <see cref="ProvisionalInterested"/>.</summary>
    public int ReactionToVehicle => Interested != null ? Interested.CurrentReaction : 0;

    private ProvisionalInterested Interested => interested != null ? interested : (interested = GetComponent<ProvisionalInterested>());

    private MonsterController Monster => monsterController != null ? monsterController : (monsterController = GetComponent<MonsterController>());

    private void Start()
    {
        if (vehicle == null)
        {
            vehicle = FindFirstObjectByType<VehicleMovementController>();
        }
    }

    private void FixedUpdate()
    {
        Tick(Time.fixedDeltaTime);
    }

    /// <summary>
    /// Avanza el reloj de las Reacciones. Resuelve el vehículo y el puerto de Atención perezosamente (por
    /// si todavía no existen cuando arranca la escena), aplica la subida/bajada pasiva de Reacción, y
    /// conduce la máquina de 3 fases (<see cref="ReactionPhase.Idle"/>, <see cref="ReactionPhase.Active"/>,
    /// <see cref="ReactionPhase.Exiting"/>). Sin vehículo resuelto no hace nada: el monstruo sigue su
    /// ciclo de turnos normal de S5-02.
    /// </summary>
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f)
        {
            return;
        }

        if (vehicle == null)
        {
            vehicle = FindFirstObjectByType<VehicleMovementController>();
        }

        if (vehicle == null)
        {
            return;
        }

        IEnvironmentAttention attention = ResolveAttention();
        float areaRadius = attention != null ? attention.GetAttractionRadius(vehicle.gameObject) : 0f;
        bool insideArea = MonsterVehicleReactionBrain.IsInsideArea(Monster.CurrentPosition, vehicle.transform.position, areaRadius);

        AdvancePassiveReaction(insideArea, deltaTime);

        switch (phase)
        {
            case ReactionPhase.Idle:
                TickIdle(insideArea);
                break;
            case ReactionPhase.Active:
                TickActive(deltaTime);
                break;
            case ReactionPhase.Exiting:
                TickExiting(areaRadius, deltaTime);
                break;
        }
    }

    private void TickIdle(bool insideArea)
    {
        // Sin esta puerta, una Reacción que termina con su Reacción hacia el vehículo todavía dentro de
        // su propio umbral (p. ej. Interacción: +10 planos puede dejarla en el mismo rango) se
        // re-disparía en el instante siguiente. Al terminar, el monstruo ya está, por construcción, fuera
        // del Área (es la condición de salida de Exiting): la siguiente Reacción solo puede activarse
        // cuando vuelva a entrar al Área por su cuenta.
        if (!insideArea)
        {
            return;
        }

        MonsterReactionLevel level = MonsterVehicleReactionBrain.SelectLevel(ReactionToVehicle, Config);
        if (level == MonsterReactionLevel.None)
        {
            return;
        }

        BeginActive(level);
    }

    private void BeginActive(MonsterReactionLevel level)
    {
        activeLevel = level;
        phase = ReactionPhase.Active;
        phaseSecondsElapsed = 0f;
        Monster.ExternalControl = true;

        Vector3 monsterPosition = Monster.CurrentPosition;
        Vector3 vehiclePosition = vehicle.transform.position;
        sideSign = MonsterVehicleReactionBrain.NearestSideSign(monsterPosition, vehiclePosition, vehicle.transform.right);

        if (level == MonsterReactionLevel.Interaction)
        {
            // «Se ubicará... y se quedará completamente quieto»: posicionamiento instantáneo (GDD 16.6).
            activeTargetPoint = MonsterVehicleReactionBrain.SidePoint(vehiclePosition, vehicle.transform.right, sideSign, Config.sideStandoffMeters);
            activeTargetPoint.y = monsterPosition.y;
            SnapTo(activeTargetPoint);
        }
    }

    private void TickActive(float deltaTime)
    {
        phaseSecondsElapsed += deltaTime;
        MonsterConfig monsterConfig = Monster.Config;
        Vector3 vehiclePosition = vehicle.transform.position;

        switch (activeLevel)
        {
            case MonsterReactionLevel.Roaming:
                // El punto se recentra sobre la posición actual del vehículo en cada tick: si se mueve,
                // el monstruo lo sigue rondando en vez de quedarse orbitando un punto fijo.
                activeTargetPoint = MonsterVehicleReactionBrain.SidePoint(vehiclePosition, vehicle.transform.right, sideSign, Config.sideStandoffMeters);
                MoveTowards(activeTargetPoint, monsterConfig, deltaTime);
                break;

            case MonsterReactionLevel.Interaction:
                // Completamente quieto durante toda la fase: ni siquiera se re-centra con el vehículo.
                StopHorizontalVelocity();
                break;

            case MonsterReactionLevel.Following:
                activeTargetPoint = MonsterVehicleReactionBrain.BehindPoint(vehiclePosition, vehicle.transform.forward, Config.followDistanceMeters);
                MoveTowards(activeTargetPoint, monsterConfig, deltaTime);
                break;
        }

        float duration = MonsterVehicleReactionBrain.DurationSeconds(activeLevel, Config);
        if (phaseSecondsElapsed >= duration)
        {
            BeginExiting();
        }
    }

    private void BeginExiting()
    {
        Vector3 vehiclePosition = vehicle.transform.position;
        Vector3 away = Monster.CurrentPosition - vehiclePosition;
        away.y = 0f;
        exitDirection = away.sqrMagnitude >= MonsterVehicleReactionBrain.MinimumPlanarDistance
            ? away.normalized
            : vehicle.transform.right;

        phase = ReactionPhase.Exiting;
        phaseSecondsElapsed = 0f;
    }

    private void TickExiting(float areaRadius, float deltaTime)
    {
        phaseSecondsElapsed += deltaTime;

        MonsterConfig monsterConfig = Monster.Config;
        float exitSpeed = monsterConfig.TerminalSpeed * Config.exitSpeedMultiplier;
        Rigidbody body = Monster.Body;
        if (body != null)
        {
            body.linearVelocity = new Vector3(exitDirection.x * exitSpeed, 0f, exitDirection.z * exitSpeed);
        }

        bool outsideArea = !MonsterVehicleReactionBrain.IsInsideArea(Monster.CurrentPosition, vehicle.transform.position, areaRadius);
        if (outsideArea)
        {
            EndReaction();
        }
    }

    private void EndReaction()
    {
        int delta = MonsterVehicleReactionBrain.ReactionDelta(activeLevel, Config);
        if (delta != 0)
        {
            Interested.Configure(Interested.CurrentReaction + delta);
            reactionAccumulator = Interested.CurrentReaction;
        }

        Monster.ExcludeFromNextDeterminedTurn(vehicle.gameObject);

        StopHorizontalVelocity();
        Monster.ExternalControl = false;
        phase = ReactionPhase.Idle;
        activeLevel = MonsterReactionLevel.None;
        phaseSecondsElapsed = 0f;
    }

    private void MoveTowards(Vector3 target, MonsterConfig monsterConfig, float deltaTime)
    {
        Vector3 position = Monster.CurrentPosition;
        Vector3 toTarget = target - position;
        toTarget.y = 0f;
        float remaining = toTarget.magnitude;

        Rigidbody body = Monster.Body;
        if (body == null)
        {
            return;
        }

        if (remaining < MonsterVehicleReactionBrain.MinimumPlanarDistance)
        {
            StopHorizontalVelocity();
            return;
        }

        float currentSpeed = new Vector2(body.linearVelocity.x, body.linearVelocity.z).magnitude;
        float speed = MonsterController.SpeedTowards(currentSpeed, remaining, monsterConfig.Acceleration, monsterConfig.TerminalSpeed, deltaTime);
        Vector3 direction = toTarget / remaining;
        body.linearVelocity = new Vector3(direction.x * speed, 0f, direction.z * speed);
    }

    private void SnapTo(Vector3 point)
    {
        Rigidbody body = Monster.Body;
        if (body != null)
        {
            body.position = point;
            body.linearVelocity = Vector3.zero;
        }

        transform.position = point;
    }

    private void StopHorizontalVelocity()
    {
        Rigidbody body = Monster.Body;
        if (body == null)
        {
            return;
        }

        Vector3 velocity = body.linearVelocity;
        velocity.x = 0f;
        velocity.z = 0f;
        body.linearVelocity = velocity;
    }

    private void AdvancePassiveReaction(bool insideArea, float deltaTime)
    {
        if (float.IsNaN(reactionAccumulator))
        {
            reactionAccumulator = Interested.CurrentReaction;
        }

        float riseMultiplier = MonsterVehicleReactionBrain.ReactionRiseMultiplier(activeLevel, Config);
        reactionAccumulator = MonsterVehicleReactionBrain.AdvancePassiveReaction(
            reactionAccumulator, Interested.CurrentReaction, insideArea, riseMultiplier, Config, deltaTime);

        int rounded = Mathf.RoundToInt(reactionAccumulator);
        if (rounded != Interested.CurrentReaction)
        {
            Interested.Configure(rounded);
        }
    }

    /// <summary>
    /// Puerto de Atención del entorno ya resuelto por <see cref="SensorEffectsManager"/>: el mismo que
    /// usan los sensores, sin duplicar su lógica de resolución ni tocar <see cref="AttractionRegistry"/>.
    /// </summary>
    private IEnvironmentAttention ResolveAttention()
    {
        if (sensorEffectsManager == null)
        {
            sensorEffectsManager = FindFirstObjectByType<SensorEffectsManager>();
        }

        if (sensorEffectsManager == null)
        {
            return null;
        }

        if (sensorEffectsManager.Attention == null)
        {
            sensorEffectsManager.ResolveDependencies();
        }

        return sensorEffectsManager.Attention;
    }
}
