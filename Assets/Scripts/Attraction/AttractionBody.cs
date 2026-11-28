using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Objeto con Atracción (Sistema de Atracción, GDD 16.3), con las reglas compartidas:
/// <list type="bullet">
/// <item>Cantidad de Atracción en 1–100 con un máximo propio por objeto.</item>
/// <item>Autorregulación gradual hacia el máximo actual: ±1 cada 2 s. Los incrementos externos pueden
/// sobrepasar el máximo (nunca 100) y luego la cantidad baja gradualmente hasta él.</item>
/// <item>Área de Atracción con geometría propia (por ahora circular) y modificaciones instantáneas.</item>
/// <item>Turnos opcionales (La Roca, GDD 16.7): cada 9–13 s el máximo varía ±10 sobre su base y, mientras la
/// cantidad lo alcanza, la generación va un 300 % más rápido.</item>
/// </list>
/// Implementa <see cref="IEnvironmentAttention"/>, el mismo puerto que usan los sensores, y se registra en
/// <see cref="AttractionRegistry"/> para que el monstruo (S5) pueda percibir quién atrae en cada punto.
/// Los parámetros salen de <c>StreamingAssets/Config/Attraction/&lt;configId&gt;.json</c>.
/// </summary>
public class AttractionBody : MonoBehaviour, IEnvironmentAttention
{
    [Tooltip("Id del JSON de configuración (StreamingAssets/Config/Attraction/<id>.json).")]
    [SerializeField] private string configId = AttractionConfig.LaRocaId;

    private readonly List<AreaModifier> areaModifiers = new List<AreaModifier>();

    private AttractionConfig config;
    private int currentAmount;
    private int currentMax;
    private float regulationTimer;
    private float turnTimer;
    private float nextTurnIn;
    private bool boosting;
    private bool isAttended;
    private float drainCarry;

    /// <summary>Fuente de aleatoriedad de los turnos (0–1). Por defecto, <see cref="UnityEngine.Random.value"/>.</summary>
    public Func<float> Random01 { get; set; } = () => UnityEngine.Random.value;

    /// <summary>Se invoca cuando un turno cambia el máximo propio (máximo anterior, nuevo).</summary>
    public event Action<AttractionBody, int, int> MaxChanged;

    public string ConfigId
    {
        get => configId;
        set => configId = value;
    }

    public AttractionConfig Config => config;

    /// <summary>Cantidad de Atracción actual (1–100).</summary>
    public int CurrentAmount => currentAmount;

    /// <summary>Máximo propio vigente (base ± la variación del turno).</summary>
    public int CurrentMax => currentMax;

    /// <summary>Máximo propio base de la configuración.</summary>
    public int BaseMax => config != null ? config.maxAttraction : 0;

    /// <summary>True mientras la generación va acelerada tras un cambio de máximo.</summary>
    public bool IsBoosting => boosting;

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

    /// <summary>Aplica una configuración y reinicia la cantidad, el máximo y los turnos.</summary>
    public void Initialize(AttractionConfig newConfig)
    {
        config = (newConfig ?? AttractionConfig.CreateDefault(configId)).Sanitized();
        configId = config.objectId;
        currentMax = config.maxAttraction;
        currentAmount = config.initialAttraction;
        regulationTimer = 0f;
        turnTimer = 0f;
        boosting = false;
        areaModifiers.Clear();
        nextTurnIn = NextTurnDuration();
    }

    /// <summary>Avanza la autorregulación, los turnos y las modificaciones de área.</summary>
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

        if (IsAttended)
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
        config == null
            ? 2f
            : config.regulationIntervalSeconds / (boosting ? 1f + config.generationBoostPercentage / 100f : 1f);

    /// <summary>Cierra el turno actual: elige un nuevo máximo (base ± variación) y la duración del siguiente.</summary>
    public void AdvanceTurn()
    {
        int variation = Mathf.RoundToInt(Mathf.Lerp(-config.maxVariation, config.maxVariation, Mathf.Clamp01(Random01())));
        int newMax = Mathf.Clamp(config.maxAttraction + variation, AttractionConfig.MinAmount, AttractionConfig.MaxAmount);
        nextTurnIn = NextTurnDuration();
        if (newMax == currentMax)
        {
            return;
        }

        int previous = currentMax;
        currentMax = newMax;
        boosting = currentAmount != currentMax;
        MaxChanged?.Invoke(this, previous, newMax);
    }

    /// <summary>True si <paramref name="worldPoint"/> está dentro del Área de Atracción (distancia horizontal).</summary>
    public bool IsInsideArea(Vector3 worldPoint)
    {
        Vector3 delta = worldPoint - transform.position;
        delta.y = 0f;
        return delta.magnitude <= CurrentRadius;
    }

    /// <inheritdoc/>
    public int IncreaseAttraction(GameObject source, float percentage)
    {
        if (config == null || percentage <= 0f)
        {
            return 0;
        }

        int increase = Mathf.RoundToInt(currentAmount * percentage / 100f);
        int next = Mathf.Min(AttractionConfig.MaxAmount, currentAmount + increase);
        int applied = next - currentAmount;
        currentAmount = next;
        return applied;
    }

    /// <inheritdoc/>
    public void ModifyAttractionArea(GameObject source, float percentage, float duration)
    {
        if (percentage > 0f && duration > 0f)
        {
            areaModifiers.Add(new AreaModifier(percentage, duration));
        }
    }

    /// <inheritdoc/>
    public float GetAttractionRadius(GameObject source)
    {
        return CurrentRadius;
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

    /// <summary>Recupera la Cantidad de Atracción hacia el máximo actual (1 unidad cada 2 s).</summary>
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
            RegulateOnce();
            interval = RegulationInterval;
        }
    }

    private void RegulateOnce()
    {
        if (currentAmount < currentMax)
        {
            currentAmount = Mathf.Min(currentMax, currentAmount + config.regulationStep);
        }
        else if (currentAmount > currentMax)
        {
            currentAmount = Mathf.Max(currentMax, currentAmount - config.regulationStep);
        }

        if (currentAmount == currentMax)
        {
            boosting = false;
        }

        currentAmount = Mathf.Clamp(currentAmount, AttractionConfig.MinAmount, AttractionConfig.MaxAmount);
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

/// <summary>Objetos con Atracción activos en la escena, para que el monstruo (S5) los perciba.</summary>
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
