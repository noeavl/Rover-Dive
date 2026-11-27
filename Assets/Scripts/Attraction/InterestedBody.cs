using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Objeto Interesado (receptor, GDD 16.3 y 16.4): la implementación de <see cref="IInterested"/> (S5-01).
/// <list type="bullet">
/// <item><b>Atención única.</b> Cada tick mira qué Áreas de <see cref="AttractionRegistry"/> lo contienen.
/// Atiende una sola; si hay varias elige al azar, y vuelve a elegir al azar entre las activas cada vez que
/// entra en contacto con un Área nueva o pierde la que atendía.</item>
/// <item><b>Reacción individual.</b> Guarda una Reacción separada (0–200) por cada objeto con Atracción.</item>
/// <item><b>Decaimiento.</b> Fuera del Área de un objeto, su Reacción hacia él baja de forma continua a 1/4
/// de la velocidad del drenaje de Atracción (0.125 u/s con los valores del GDD).</item>
/// </list>
/// Su sola presencia dentro de un Área drena la Atracción de ese objeto (<see cref="AttractionBody"/> lo
/// consulta en <see cref="InterestedRegistry"/>). La subida de Reacción no es de este contrato: la ponen los
/// sensores (<see cref="AttractionSystem"/>) y la conducta de cada Interesado (monstruo, S5-02…S5-04).
/// </summary>
[DisallowMultipleComponent]
public class InterestedBody : MonoBehaviour, IInterested
{
    private readonly Dictionary<IAttractionEmitter, float> reactions = new Dictionary<IAttractionEmitter, float>();
    private readonly List<IAttractionEmitter> activeAreas = new List<IAttractionEmitter>();
    private readonly List<IAttractionEmitter> scratch = new List<IAttractionEmitter>();

    /// <summary>Fuente de aleatoriedad (0–1) para elegir Área. Por defecto, <see cref="UnityEngine.Random.value"/>.</summary>
    public Func<float> Random01 { get; set; } = () => UnityEngine.Random.value;

    /// <summary>Se invoca cuando cambia el Área atendida (nuevo emisor, o <c>null</c> si ya no atiende ninguna).</summary>
    public event Action<InterestedBody, IAttractionEmitter> AttentionChanged;

    /// <inheritdoc/>
    public Vector3 Position => transform.position;

    /// <inheritdoc/>
    public IAttractionEmitter AttendedEmitter { get; private set; }

    /// <summary>Áreas que contienen al Interesado en el último tick.</summary>
    public IReadOnlyList<IAttractionEmitter> ActiveAreas => activeAreas;

    /// <summary>Objetos hacia los que el Interesado tiene una Reacción registrada.</summary>
    public IEnumerable<IAttractionEmitter> KnownEmitters => reactions.Keys;

    private static AttractionSystemConfig Rules => AttractionSystemConfig.Current;

    private void OnEnable()
    {
        InterestedRegistry.Register(this);
    }

    private void OnDisable()
    {
        InterestedRegistry.Unregister(this);
    }

    private void Update()
    {
        Tick(Time.deltaTime);
    }

    /// <summary>Actualiza la atención con las Áreas de la escena y decae la Reacción fuera de ellas.</summary>
    public void Tick(float deltaTime)
    {
        RefreshAttention(AttractionRegistry.BodiesAt(Position));
        DecayReactions(deltaTime);
    }

    /// <summary>
    /// Aplica la regla de atención única con las Áreas que contienen ahora al Interesado: conserva la atendida
    /// mientras siga activa y no aparezca ninguna nueva; si aparece una nueva o la atendida deja de estar
    /// activa, elige al azar entre todas las activas.
    /// </summary>
    public void RefreshAttention(IEnumerable<IAttractionEmitter> areasNow)
    {
        scratch.Clear();
        bool newcomer = false;
        if (areasNow != null)
        {
            foreach (IAttractionEmitter area in areasNow)
            {
                if (IsAlive(area) && !IsOwn(area) && !scratch.Contains(area))
                {
                    scratch.Add(area);
                    newcomer |= !activeAreas.Contains(area);
                }
            }
        }

        activeAreas.Clear();
        activeAreas.AddRange(scratch);

        IAttractionEmitter attended = AttendedEmitter;
        if (activeAreas.Count == 0)
        {
            attended = null;
        }
        else if (newcomer || attended == null || !activeAreas.Contains(attended))
        {
            int index = Mathf.Min(activeAreas.Count - 1, Mathf.FloorToInt(Mathf.Clamp01(Random01()) * activeAreas.Count));
            attended = activeAreas[index];
        }

        if (!ReferenceEquals(attended, AttendedEmitter))
        {
            AttendedEmitter = attended;
            AttentionChanged?.Invoke(this, attended);
        }
    }

    /// <summary>
    /// Baja la Reacción hacia cada objeto cuya Área no contiene al Interesado, a
    /// <see cref="AttractionSystemConfig.ReactionDecayPerSecond"/>. Dentro del Área no la toca.
    /// </summary>
    public void DecayReactions(float deltaTime)
    {
        if (deltaTime <= 0f || reactions.Count == 0)
        {
            return;
        }

        AttractionSystemConfig system = Rules;
        float decay = system.ReactionDecayPerSecond * deltaTime;

        scratch.Clear();
        scratch.AddRange(reactions.Keys);
        foreach (IAttractionEmitter emitter in scratch)
        {
            if (!IsAlive(emitter))
            {
                reactions.Remove(emitter);
                continue;
            }

            if (!activeAreas.Contains(emitter))
            {
                reactions[emitter] = Mathf.Max(system.minReaction, reactions[emitter] - decay);
            }
        }
    }

    /// <inheritdoc/>
    public float GetReaction(IAttractionEmitter emitter)
    {
        if (emitter == null)
        {
            return 0f;
        }

        return reactions.TryGetValue(emitter, out float value) ? value : Rules.initialReaction;
    }

    /// <summary>Fija la Reacción hacia <paramref name="emitter"/> (pruebas y calibración), recortada a 0–200.</summary>
    public void SetReaction(IAttractionEmitter emitter, float value)
    {
        if (emitter != null)
        {
            reactions[emitter] = Rules.ClampReaction(value);
        }
    }

    /// <inheritdoc/>
    public float AddReaction(IAttractionEmitter emitter, float amount)
    {
        if (emitter == null)
        {
            return 0f;
        }

        float current = GetReaction(emitter);
        float next = Rules.ClampReaction(current + amount);
        reactions[emitter] = next;
        return next - current;
    }

    /// <inheritdoc/>
    public int AddReactionPercentage(IAttractionEmitter emitter, float percentage)
    {
        if (emitter == null || percentage <= 0f)
        {
            return 0;
        }

        int increase = Mathf.RoundToInt(GetReaction(emitter) * percentage / 100f);
        return increase > 0 ? Mathf.RoundToInt(AddReaction(emitter, increase)) : 0;
    }

    private bool IsOwn(IAttractionEmitter emitter)
    {
        return emitter is Component component && component.gameObject == gameObject;
    }

    private static bool IsAlive(IAttractionEmitter emitter)
    {
        // Un MonoBehaviour destruido sigue siendo != null como interfaz: se compara como Object de Unity.
        return emitter != null && (!(emitter is Object unityObject) || unityObject != null);
    }
}

/// <summary>Interesados activos en la escena, para que los objetos con Atracción sepan si deben drenarse.</summary>
public static class InterestedRegistry
{
    private static readonly List<InterestedBody> interested = new List<InterestedBody>();

    public static IReadOnlyList<InterestedBody> All => interested;

    public static void Register(InterestedBody body)
    {
        if (body != null && !interested.Contains(body))
        {
            interested.Add(body);
        }
    }

    public static void Unregister(InterestedBody body)
    {
        interested.Remove(body);
    }

    /// <summary>True si algún Interesado activo (que no sea el propio objeto) está dentro del Área de <paramref name="emitter"/>.</summary>
    public static bool AnyInside(AttractionBody emitter)
    {
        if (emitter == null)
        {
            return false;
        }

        foreach (InterestedBody body in interested)
        {
            if (body != null && body.isActiveAndEnabled && body.gameObject != emitter.gameObject &&
                emitter.IsInsideArea(body.Position))
            {
                return true;
            }
        }

        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        interested.Clear();
    }
}
