using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Objeto con Atracción (Sistema de Atracción, GDD 16.3): la implementación de <see cref="IAttractionEmitter"/>
/// que comparten el vehículo y La Roca (S5-01). Reglas compartidas (parámetros en
/// <see cref="AttractionSystemConfig"/>):
/// <list type="bullet">
/// <item>Cantidad de Atracción en 1–100 con un máximo propio por objeto.</item>
/// <item>Autorregulación gradual hacia el máximo vigente: ±1 cada 2 s. Los incrementos externos pueden
/// sobrepasar el máximo (nunca 100) y luego la cantidad baja gradualmente hasta él. Si el máximo cambia en
/// marcha (<see cref="SetMax"/>, p. ej. la Marcha del vehículo) la cantidad lo sigue con la misma regla.</item>
/// <item>Drenaje: mientras un <see cref="InterestedBody"/> está dentro del Área la cantidad baja 1 cada 2 s
/// hasta 1; al salir se recupera con la autorregulación.</item>
/// <item>Área de Atracción con geometría propia (por ahora circular) y modificaciones instantáneas.</item>
/// <item>Turnos opcionales (La Roca, GDD 16.7, S5-05): cada 9–13 s el máximo vigente sube o baja 10 al azar
/// (acumulado y recortado a 1–100) y, mientras la cantidad lo alcanza, la generación va un 300 % más rápido.</item>
/// </list>
/// Implementa <see cref="IEnvironmentAttention"/>, el mismo puerto que usan los sensores. Cada llamada se
/// dirige al <see cref="AttractionBody"/> del <c>source</c> que indica el sensor (el vehículo), así que da
/// igual qué cuerpo resuelva <see cref="SensorEffectsManager"/>: nunca suma Atracción a La Roca por un
/// escaneo del vehículo. Se registra en <see cref="AttractionRegistry"/> para que los Interesados perciban
/// quién atrae en cada punto. Los parámetros propios salen de
/// <c>StreamingAssets/Config/Attraction/&lt;configId&gt;.json</c>.
/// </summary>
public class AttractionBody : MonoBehaviour, IAttractionEmitter, IEnvironmentAttention
{
    [Tooltip("Id del JSON de configuración (StreamingAssets/Config/Attraction/<id>.json).")]
    [SerializeField] private string configId = AttractionConfig.LaRocaId;

    private readonly List<AreaModifier> areaModifiers = new List<AreaModifier>();

    private AttractionConfig config;
    private int currentAmount;
    private int baseMax;
    private int turnVariation;
    private int currentMax;
    private float regulationTimer;
    private float turnTimer;
    private float nextTurnIn;
    private bool boosting;
    private bool drained;
    private bool isAttended;
    private float drainCarry;

    /// <summary>Fuente de aleatoriedad de los turnos (0–1). Por defecto, <see cref="UnityEngine.Random.value"/>.</summary>
    public Func<float> Random01 { get; set; } = () => UnityEngine.Random.value;

    /// <summary>
    /// Decide si hay algún Interesado dentro del Área. Por defecto consulta <see cref="InterestedRegistry"/>;
    /// las pruebas lo pueden reemplazar.
    /// </summary>
    public Func<AttractionBody, bool> HasInterestedInside { get; set; } = InterestedRegistry.AnyInside;

    /// <summary>Se invoca cuando cambia el máximo vigente, por turno o por <see cref="SetMax"/> (anterior, nuevo).</summary>
    public event Action<AttractionBody, int, int> MaxChanged;

    /// <summary>
    /// Se invoca al terminar cada turno (S5-05), haya cambiado o no el máximo (p. ej. si ya estaba en 100 y
    /// tocó subir). Es el enganche de las acciones de La Roca sobre el monstruo (S5-06).
    /// </summary>
    public event Action<AttractionBody> TurnCompleted;

    /// <summary>Turnos terminados desde el último <see cref="Initialize"/>.</summary>
    public int TurnCount { get; private set; }

    public string ConfigId
    {
        get => configId;
        set => configId = value;
    }

    public AttractionConfig Config => config;

    /// <inheritdoc/>
    public Vector3 Position => transform.position;

    /// <summary>Cantidad de Atracción actual (1–100).</summary>
    public int CurrentAmount => currentAmount;

    /// <summary>Máximo propio vigente (base ± la variación del turno).</summary>
    public int CurrentMax => currentMax;

    /// <summary>Máximo propio base: el de la configuración o el último fijado con <see cref="SetMax"/>.</summary>
    public int BaseMax => baseMax;

    /// <summary>True mientras la generación va acelerada tras un cambio de máximo por turno.</summary>
    public bool IsBoosting => boosting;

    /// <inheritdoc/>
    public bool IsDrained => drained;

    /// <summary>True mientras un Interesado atiende esta Área (GDD 16.3: drena la Atracción).</summary>
    public bool IsAttended => isAttended;

    /// <summary>Segundos que faltan para el próximo turno.</summary>
    public float SecondsToNextTurn => nextTurnIn - turnTimer;

    /// <summary>Radio vigente (m) del Área de Atracción, con las modificaciones activas.</summary>
    public float CurrentRadius
    {
        get
        {
            if (config == null)
            {
                return 0f;
            }

            float percentage = 0f;
            foreach (AreaModifier modifier in areaModifiers)
            {
                percentage += modifier.Percentage;
            }

            return config.areaRadius * (1f + percentage / 100f);
        }
    }

    private static AttractionSystemConfig Rules => AttractionSystemConfig.Current;

    private void Awake()
    {
        if (config == null)
        {
            Initialize(AttractionConfigLoader.LoadConfig(configId));
        }
    }

    private void OnEnable()
    {
        AttractionRegistry.Register(this);
    }

    private void OnDisable()
    {
        AttractionRegistry.Unregister(this);
    }

    private void Update()
    {
        Tick(Time.deltaTime);
    }

    /// <summary>Aplica una configuración y reinicia la cantidad, el máximo, el drenaje y los turnos.</summary>
    public void Initialize(AttractionConfig newConfig)
    {
        config = (newConfig ?? AttractionConfig.CreateDefault(configId)).Sanitized();
        configId = config.objectId;
        baseMax = Rules.ClampAttraction(config.maxAttraction);
        turnVariation = 0;
        currentMax = baseMax;
        currentAmount = Rules.ClampAttraction(config.initialAttraction);
        regulationTimer = 0f;
        turnTimer = 0f;
        boosting = false;
        drained = false;
        isAttended = false;
        drainCarry = 0f;
        TurnCount = 0;
        areaModifiers.Clear();
        nextTurnIn = NextTurnDuration();
    }

    /// <summary>Avanza los turnos, el drenaje o la autorregulación y las modificaciones de área.</summary>
    public void Tick(float deltaTime)
    {
        if (config == null || deltaTime <= 0f)
        {
            return;
        }

        if (config.turnsEnabled)
        {
            turnTimer += deltaTime;
            while (turnTimer >= nextTurnIn)
            {
                turnTimer -= nextTurnIn;
                AdvanceTurn();
            }
        }

        drained = HasInterestedInside != null && HasInterestedInside(this);

        if (IsAttended || drained)
        {
            Drain(deltaTime);
        }
        else
        {
            Recover(deltaTime);
        }

        for (int i = areaModifiers.Count - 1; i >= 0; i--)
        {
            areaModifiers[i].Remaining -= deltaTime;
            if (areaModifiers[i].Remaining <= 0f)
            {
                areaModifiers.RemoveAt(i);
            }
        }
    }

    /// <summary>Segundos entre pasos de autorregulación (más corto mientras dura el impulso del turno).</summary>
    public float RegulationInterval =>
        Rules.regulationIntervalSeconds / (boosting && config != null ? 1f + config.generationBoostPercentage / 100f : 1f);

    /// <summary>Segundos entre pasos del ciclo vigente: drenaje si hay un Interesado dentro, autorregulación si no.</summary>
    public float StepInterval => drained ? Rules.drainIntervalSeconds : RegulationInterval;

    /// <summary>
    /// Cierra el turno actual (La Roca, GDD 16.7 / S5-05): decide al azar si el máximo vigente sube o baja
    /// exactamente <see cref="AttractionConfig.maxVariation"/> unidades (+10 o −10) y lo recorta al rango global
    /// 1–100. La variación se acumula turno a turno sobre el máximo vigente. Si el máximo cambió y la cantidad
    /// todavía no lo alcanza, la generación se acelera (+300 %) hasta alcanzarlo. Luego sortea la duración del
    /// siguiente turno (9–13 s) y avisa con <see cref="TurnCompleted"/>.
    /// </summary>
    public void AdvanceTurn()
    {
        int direction = Random01() < 0.5f ? -1 : 1;
        int newMax = Rules.ClampAttraction(currentMax + direction * config.maxVariation);
        turnVariation = newMax - baseMax;
        nextTurnIn = NextTurnDuration();
        if (ApplyMax(newMax))
        {
            boosting = currentAmount != currentMax;
        }

        TurnCount++;
        TurnCompleted?.Invoke(this);
    }

    /// <inheritdoc/>
    public void SetMax(int newBaseMax)
    {
        baseMax = Rules.ClampAttraction(newBaseMax);
        ApplyMax(Rules.ClampAttraction(baseMax + turnVariation));
    }

    /// <summary>True si <paramref name="worldPoint"/> está dentro del Área de Atracción (distancia horizontal).</summary>
    public bool IsInsideArea(Vector3 worldPoint)
    {
        Vector3 delta = worldPoint - transform.position;
        delta.y = 0f;
        return delta.magnitude <= CurrentRadius;
    }

    /// <inheritdoc/>
    public int AddAttractionPercentage(float percentage)
    {
        if (config == null || percentage <= 0f)
        {
            return 0;
        }

        int increase = Mathf.RoundToInt(currentAmount * percentage / 100f);
        int next = Mathf.Min(Rules.maxAttraction, currentAmount + increase);
        int applied = next - currentAmount;
        currentAmount = next;
        return applied;
    }

    /// <inheritdoc/>
    public void ModifyArea(float percentage, float duration)
    {
        if (percentage > 0f && duration > 0f)
        {
            areaModifiers.Add(new AreaModifier(percentage, duration));
        }
    }

    /// <inheritdoc/>
    public int IncreaseAttraction(GameObject source, float percentage)
    {
        AttractionBody target = ResolveTarget(source);
        return target != null ? target.AddAttractionPercentage(percentage) : 0;
    }

    /// <inheritdoc/>
    public void ModifyAttractionArea(GameObject source, float percentage, float duration)
    {
        AttractionBody target = ResolveTarget(source);
        if (target != null)
        {
            target.ModifyArea(percentage, duration);
        }
    }

    /// <inheritdoc/>
    public float GetAttractionRadius(GameObject source)
    {
        AttractionBody target = ResolveTarget(source);
        return target != null ? target.CurrentRadius : 0f;
    }

    /// <summary>
    /// Cuerpo al que va dirigida una llamada del puerto <see cref="IEnvironmentAttention"/>: este mismo si
    /// <paramref name="source"/> es <c>null</c> o es este objeto, o el <see cref="AttractionBody"/> del
    /// <paramref name="source"/> (o de sus padres). <c>null</c> si el objeto no tiene Atracción.
    /// </summary>
    public AttractionBody ResolveTarget(GameObject source)
    {
        if (source == null || source == gameObject)
        {
            return this;
        }

        return source.GetComponentInParent<AttractionBody>();
    }

    private bool ApplyMax(int newMax)
    {
        if (newMax == currentMax)
        {
            return false;
        }

        int previous = currentMax;
        currentMax = newMax;
        MaxChanged?.Invoke(this, previous, newMax);
        return true;
    }

    /// <summary>Desactiva el emisor para el resto del intento (GDD 16.7, «Destrucción frutos»).</summary>
    public void SetDisabled(bool disabled)
    {
        enabled = !disabled;
        if (disabled)
        {
            AttractionRegistry.Unregister(this);
        }
    }

    /// <summary>Marca esta Área como atendida por un Interesado (GDD 16.3).</summary>
    public void SetAttended(bool attended)
    {
        if (attended && !isAttended)
        {
            drainCarry = 0f;
        }

        if (!attended)
        {
            drainCarry = 0f;
        }

        isAttended = attended;
    }

    /// <summary>Baja la Cantidad de Atracción hacia 1 al ritmo configurado (GDD 16.3).</summary>
    public void Drain(float deltaTime)
    {
        if (config == null || deltaTime <= 0f)
        {
            return;
        }

        drainCarry += Mathf.Max(0f, config.drainPerSecond) * deltaTime;
        int steps = Mathf.FloorToInt(drainCarry);
        if (steps <= 0)
        {
            return;
        }

        drainCarry -= steps;
        currentAmount = Mathf.Max(AttractionConfig.MinAmount, currentAmount - steps);
        if (currentAmount == AttractionConfig.MinAmount)
        {
            drainCarry = 0f;
        }
    }

    /// <summary>Recupera la Cantidad de Atracción hacia el máximo vigente (1 unidad cada 2 s).</summary>
    public void Recover(float deltaTime)
    {
        if (config == null || deltaTime <= 0f)
        {
            return;
        }

        float interval = RegulationInterval;
        regulationTimer += deltaTime;
        while (regulationTimer >= interval)
        {
            regulationTimer -= interval;
            StepOnce();
            interval = RegulationInterval;
        }
    }

    private void StepOnce()
    {
        AttractionSystemConfig system = Rules;
        if (drained)
        {
            currentAmount = Mathf.Max(system.minAttraction, currentAmount - system.drainStep);
        }
        else if (currentAmount < currentMax)
        {
            currentAmount = Mathf.Min(currentMax, currentAmount + system.regulationStep);
        }
        else if (currentAmount > currentMax)
        {
            currentAmount = Mathf.Max(currentMax, currentAmount - system.regulationStep);
        }

        if (currentAmount == currentMax)
        {
            boosting = false;
        }

        currentAmount = system.ClampAttraction(currentAmount);
    }

    private float NextTurnDuration()
    {
        return config == null ? 0f : Mathf.Lerp(config.turnMinSeconds, config.turnMaxSeconds, Mathf.Clamp01(Random01()));
    }

    private void OnDrawGizmos()
    {
        float radius = config != null ? CurrentRadius : 120f;
        Gizmos.color = new Color(1f, 0.45f, 0.1f, 0.8f);
        const int segments = 64;
        Vector3 center = transform.position + Vector3.up * 0.5f;
        Vector3 previous = center + Vector3.forward * radius;
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector3 point = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
            Gizmos.DrawLine(previous, point);
            previous = point;
        }
    }

    private sealed class AreaModifier
    {
        public AreaModifier(float percentage, float remaining)
        {
            Percentage = percentage;
            Remaining = remaining;
        }

        public float Percentage { get; }

        public float Remaining { get; set; }
    }
}

/// <summary>Objetos con Atracción activos en la escena, para que los Interesados los perciban.</summary>
public static class AttractionRegistry
{
    private static readonly List<AttractionBody> bodies = new List<AttractionBody>();

    public static IReadOnlyList<AttractionBody> All => bodies;

    public static void Register(AttractionBody body)
    {
        if (body != null && !bodies.Contains(body))
        {
            bodies.Add(body);
        }
    }

    public static void Unregister(AttractionBody body)
    {
        bodies.Remove(body);
    }

    /// <summary>Objetos cuya Área de Atracción contiene <paramref name="worldPoint"/>.</summary>
    public static List<AttractionBody> BodiesAt(Vector3 worldPoint)
    {
        var result = new List<AttractionBody>();
        foreach (AttractionBody body in bodies)
        {
            if (body != null && body.isActiveAndEnabled && body.IsInsideArea(worldPoint))
            {
                result.Add(body);
            }
        }

        return result;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        bodies.Clear();
    }
}
