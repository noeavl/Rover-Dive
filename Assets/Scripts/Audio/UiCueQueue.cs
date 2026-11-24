// Assets/Scripts/Audio/UiCueQueue.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// S5-20 — Cola FIFO acotada de los avisos de interfaz de una sola voz.
/// Los avisos se encolan y suenan uno tras otro; nunca se enciman. El tope evita que un jugador
/// encadenando fallos acumule avisos con segundos de retardo: al llenarse se descarta el que entra,
/// nunca se reordenan los que esperan.
/// </summary>
public class UiCueQueue
{
    private readonly Queue<AudioClip> cues = new Queue<AudioClip>();
    private readonly int capacity;

    public UiCueQueue(int capacity = 8)
    {
        this.capacity = Mathf.Max(1, capacity);
    }

    public int Count => cues.Count;

    /// <summary>Encola un aviso. Devuelve false, sin tocar la cola, cuando la cola está llena.</summary>
    public bool TryEnqueue(AudioClip clip)
    {
        if (Count >= capacity)
        {
            return false;
        }

        cues.Enqueue(clip);
        return true;
    }

    /// <summary>Saca el siguiente aviso en orden de llegada. Devuelve null si la cola está vacía.</summary>
    public AudioClip Dequeue()
    {
        if (Count == 0)
        {
            return null;
        }

        return cues.Dequeue();
    }

    /// <summary>Descarta todos los avisos pendientes.</summary>
    public void Clear()
    {
        cues.Clear();
    }
}
