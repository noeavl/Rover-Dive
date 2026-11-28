using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Atención única del monstruo (S5-04, GDD 16.3/16.4): resuelve las Áreas de Atracción que lo cubren,
/// elige una sola, la marca como atendida y es el <b>único dueño</b> de la subida/bajada pasiva de
/// Reacción. <see cref="MonsterVehicleReactionController"/> solo lee el contador resultante.
/// <para>
/// Al entrar en otra Área mientras ya estaba cubierto, vuelve a sortear la atención. Al quedar sin
/// Áreas, libera la anterior. Los emisores que no atiende decaen a 1/4 del ritmo de drenaje.
/// </para>
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MonsterController))]
[RequireComponent(typeof(ProvisionalInterested))]
public class MonsterAttentionController : MonoBehaviour
{
    private readonly HashSet<AttractionBody> lastCandidates = new HashSet<AttractionBody>();
    private readonly HashSet<GameObject> knownEmitters = new HashSet<GameObject>();

    private MonsterController monster;
    private ProvisionalInterested interested;
    private AttractionBody attended;
    private MonsterReactionConfig config;

    /// <summary>Selección inyectable para pruebas; si es null, usa <see cref="MonsterAttentionBrain"/>.</summary>
    public Func<IReadOnlyList<AttractionBody>, int> ChooseIndex { get; set; }

    /// <summary>Fuente de azar (0–1) para el sorteo de Área.</summary>
    public Func<float> Random01 { get; set; } = () => UnityEngine.Random.value;

    /// <summary>Área atendida ahora mismo, o null.</summary>
    public AttractionBody Attended => attended;

    /// <summary>Umbrales y ritmos pasivos. Se cargan del JSON si nadie los inyecta.</summary>
    public MonsterReactionConfig Config
    {
        get => config ??= MonsterReactionConfigLoader.LoadConfig();
        set => config = value != null ? value.Sanitized() : null;
    }

    private MonsterController Monster => monster != null ? monster : (monster = GetComponent<MonsterController>());

    private ProvisionalInterested Interested => interested != null ? interested : (interested = GetComponent<ProvisionalInterested>());

    private void FixedUpdate()
    {
        Tick(Time.fixedDeltaTime);
    }

    /// <summary>Reacción actual (0–200) hacia <paramref name="emitter"/>.</summary>
    public int ReactionTo(GameObject emitter)
    {
        return Interested != null ? Interested.ReactionTo(emitter) : 0;
    }

    /// <summary>True si el emisor es el Área atendida.</summary>
    public bool IsAttending(GameObject emitter)
    {
        return Interested != null && Interested.IsAttending(emitter);
    }

    /// <summary>Avanza la atención y la Reacción pasiva.</summary>
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f || Monster == null || Interested == null)
        {
            return;
        }

        IReadOnlyList<AttractionBody> all = AttractionRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] != null)
            {
                knownEmitters.Add(all[i].gameObject);
            }
        }

        List<AttractionBody> candidates = AttractionRegistry.BodiesAt(Monster.CurrentPosition);
        bool changed = candidates.Count != lastCandidates.Count;
        if (!changed)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                if (!lastCandidates.Contains(candidates[i]))
                {
                    changed = true;
                    break;
                }
            }
        }

        if (candidates.Count == 0)
        {
            Release();
            lastCandidates.Clear();
            return;
        }

        int previousIndex = attended != null ? candidates.IndexOf(attended) : -1;
        int index = ChooseIndex != null
            ? Mathf.Clamp(ChooseIndex(candidates), 0, candidates.Count - 1)
            : MonsterAttentionBrain.PickArea(candidates, previousIndex, Random01(), changed);

        AttractionBody next = candidates[index];
        if (next != attended)
        {
            if (attended != null)
            {
                attended.SetAttended(false);
                Interested.SetAttending(attended.gameObject, false);
            }

            attended = next;
            attended.SetAttended(true);
            Interested.SetAttending(attended.gameObject, true);
        }

        lastCandidates.Clear();
        for (int i = 0; i < candidates.Count; i++)
        {
            lastCandidates.Add(candidates[i]);
        }

        MonsterReactionConfig cfg = Config;
        float rise = cfg != null ? cfg.passiveRisePerSecond : 0.25f;
        float decay = cfg != null ? cfg.passiveDecayPerSecond : 0.125f;

        Interested.AdvancePassive(attended.gameObject, true, rise, decay, deltaTime);
        foreach (GameObject emitter in knownEmitters)
        {
            if (emitter != null && emitter != attended.gameObject)
            {
                Interested.AdvancePassive(emitter, false, rise, decay, deltaTime);
            }
        }
    }

    /// <summary>Libera el Área atendida sin borrar la Reacción acumulada.</summary>
    public void Release()
    {
        if (attended != null)
        {
            attended.SetAttended(false);
            if (Interested != null)
            {
                Interested.SetAttending(attended.gameObject, false);
            }
        }

        attended = null;
    }
}