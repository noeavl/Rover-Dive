using System;
using UnityEngine;

/// <summary>
/// La Roca (S4-07, GDD 16.7): objeto único del nivel 2, estático, reactivo y con Atracción propia.
/// <list type="bullet">
/// <item>Es un obstáculo infranqueable (<see cref="TerrainObstacle"/>, S4-05): el vehículo choca y el Sensor
/// Frente la marca con X.</item>
/// <item>Es un objeto Reactivo: fijo, no se desplaza aunque el vehículo choque con ella (su
/// <see cref="TerrainObstacle"/> vuelve cinemático cualquier Rigidbody) y el monstruo no tiene collider.</item>
/// <item>Tiene su propia Atracción (<see cref="AttractionBody"/>, configurada en
/// <c>StreamingAssets/Config/Attraction/LaRoca.json</c>, S5-05): máximo base 24 y Área circular de 120 m;
/// cada turno de 9–13 s su máximo sube o baja 10 al azar (recortado a 1–100) y, al cambiar, genera un
/// 300 % más rápido hasta alcanzarlo. Respeta las reglas globales del contrato (S5-01): autorregulación
/// 1 u/2 s y drenaje hasta 1 con un Interesado dentro.</item>
/// <item>Sabe cuándo el vehículo está dentro de su Área (<see cref="VehicleEnteredArea"/>,
/// <see cref="VehicleExitedArea"/>).</item>
/// <item>Ejecuta sus dos acciones frente al monstruo (S5-04): «Soltar frutos» y «Destrucción frutos».</item>
/// </list>
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AttractionBody), typeof(TerrainObstacle))]
public class LaRoca : MonoBehaviour
{
    private AttractionBody attraction;
    private Transform vehicle;
    private MonsterController monster;
    private ProvisionalInterested interested;
    private RockInteractionConfig config;

    /// <summary>True mientras el vehículo está dentro del Área de Atracción de la roca.</summary>
    public bool IsVehicleInArea { get; private set; }

    /// <summary>True desde que «Destrucción frutos» desactivó la roca para el resto del intento.</summary>
    public bool IsDisabled { get; private set; }

    /// <summary>False en el perfil reducido del tutorial: la roca no puede destruir frutos.</summary>
    public bool DestructiveEnabled { get; set; } = true;

    /// <summary>True una vez que la roca rompió sus frutos (Acción 2, GDD 16.7).</summary>
    public bool IsBroken { get; private set; }

    /// <summary>El vehículo entra en el Área de Atracción de la roca.</summary>
    public event Action<LaRoca> VehicleEnteredArea;

    /// <summary>El vehículo sale del Área de Atracción de la roca.</summary>
    public event Action<LaRoca> VehicleExitedArea;

    public AttractionBody Attraction => attraction != null ? attraction : (attraction = GetComponent<AttractionBody>());

    /// <summary>Se invoca al terminar cada turno de la roca (S5-05); S5-06 engancha aquí sus acciones.</summary>
    public event Action<LaRoca> TurnCompleted;

    private void OnEnable()
    {
        if (Attraction != null)
        {
            Attraction.TurnCompleted += HandleTurnCompleted;
        }
    }

    private void OnDisable()
    {
        if (Attraction != null)
        {
            Attraction.TurnCompleted -= HandleTurnCompleted;
        }
    }

    private void HandleTurnCompleted(AttractionBody body)
    {
        TurnCompleted?.Invoke(this);
    }

    /// <summary>Umbrales de las acciones de la roca. Se cargan del JSON si nadie los inyecta.</summary>
    public RockInteractionConfig Config
    {
        get => config ??= RockInteractionConfigLoader.LoadConfig();
        set => config = value != null ? value.Sanitized() : null;
    }

    private void Start()
    {
        VehicleMovementController movement = FindFirstObjectByType<VehicleMovementController>();
        vehicle = movement != null ? movement.transform : null;
        ApplyProfile(LevelSession.MonsterProfile);
    }

    /// <summary>Aplica el perfil del nivel: la roca destructiva solo existe en el perfil completo.</summary>
    public void ApplyProfile(MonsterProfile profile)
    {
        if (profile == MonsterProfile.None)
        {
            gameObject.SetActive(false);
            return;
        }

        DestructiveEnabled = profile == MonsterProfile.Full;
    }

    private void FixedUpdate()
    {
        Tick(Time.fixedDeltaTime);

        if (vehicle != null)
        {
            EvaluateVehicle(vehicle.position);
        }
    }

    /// <summary>Avanza las acciones de la roca frente al monstruo.</summary>
    public void Tick(float deltaTime)
    {
        if (IsDisabled || deltaTime <= 0f)
        {
            return;
        }

        if (monster == null)
        {
            monster = FindFirstObjectByType<MonsterController>();
        }

        if (monster == null)
        {
            return;
        }

        if (interested == null)
        {
            interested = monster.GetComponent<ProvisionalInterested>();
        }

        if (interested == null)
        {
            return;
        }

        bool inside = Attraction != null && Attraction.IsInsideArea(monster.CurrentPosition);
        int reaction = interested.ReactionTo(gameObject);

        // La destrucción se evalúa primero: «soltar frutos» se dispara con la misma reacción (≥5) y expulsa al
        // monstruo del Área, así que si fuera la primera rama la destrucción no ocurriría nunca. Con el umbral
        // de destrucción por encima del de soltar, el orden queda: primero defenderse y luego rendirse.
        if (RockInteractionBrain.ShouldDestroyFruit(inside, !IsDisabled, DestructiveEnabled, reaction, Config))
        {
            TryDestroyFruit(monster);
        }
        else if (RockInteractionBrain.ShouldReleaseFruit(inside, reaction, Config))
        {
            TryReleaseFruit(monster, interested);
        }
    }

    /// <summary>«Soltar frutos»: +Reacción hacia la roca, expulsión y exclusión del turno siguiente.</summary>
    public void TryReleaseFruit(MonsterController monster, ProvisionalInterested interested)
    {
        if (IsDisabled || monster == null || interested == null)
        {
            return;
        }

        int current = interested.ReactionTo(gameObject);
        interested.Configure(gameObject, Mathf.Clamp(current + Config.releaseReactionDelta, 0, 200));
        monster.TeleportOutside(Attraction);
        monster.ExcludeFromNextDeterminedTurn(gameObject);
    }

    /// <summary>«Destrucción frutos»: sonido, roca desactivada y una Acción determinada inmediata.</summary>
    public void TryDestroyFruit(MonsterController monster)
    {
        if (IsDisabled || !DestructiveEnabled || monster == null)
        {
            return;
        }

        IsDisabled = true;
        Attraction.SetDisabled(true);
        Break();
        monster.ForceDeterminedTurnNow();
    }

    /// <summary>
    /// Actualiza si el vehículo en <paramref name="vehiclePosition"/> está dentro del Área y emite los
    /// eventos de entrada y salida. Devuelve true si está dentro.
    /// </summary>
    public bool EvaluateVehicle(Vector3 vehiclePosition)
    {
        bool inside = Attraction != null && Attraction.IsInsideArea(vehiclePosition);
        if (inside != IsVehicleInArea)
        {
            IsVehicleInArea = inside;
            if (inside)
            {
                VehicleEnteredArea?.Invoke(this);
            }
            else
            {
                VehicleExitedArea?.Invoke(this);
            }
        }

        return inside;
    }
    /// <summary>
    /// La roca rompe sus frutos y queda desactivada por el resto de la partida (Acción 2, GDD 16.7).
    /// La ruptura es <b>muda</b> por decisión del PM: la roca no tiene sonido. Idempotente.
    /// </summary>
    public void Break()
    {
        if (IsBroken)
        {
            return;
        }

        IsBroken = true;
    }
}
