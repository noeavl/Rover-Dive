using UnityEngine;

/// <summary>Estado del trazado de una oruga en la pantalla del Sensor Frente.</summary>
public enum TrackTraceResult
{
    /// <summary>Sin trazado (intento sin resolver o reiniciado).</summary>
    None,

    /// <summary>La línea se está trazando (estado intermedio, no se usa en el trazado resuelto).</summary>
    Tracing,

    /// <summary>La línea chocó con un obstáculo: se marca con una X roja.</summary>
    Blocked,

    /// <summary>La línea recorrió toda la distancia sin chocar: se marca con una palomita verde.</summary>
    Clear
}

/// <summary>Trazado de una oruga: largo actual (m) y resultado.</summary>
public sealed class TrackTrace
{
    public TrackTrace(FrontTrack track)
    {
        Track = track;
    }

    /// <summary>Oruga a la que corresponde el trazado.</summary>
    public FrontTrack Track { get; }

    /// <summary>Largo actual de la línea en metros.</summary>
    public float Length { get; internal set; }

    /// <summary>Estado de la línea.</summary>
    public TrackTraceResult Result { get; internal set; }

    internal void Reset()
    {
        Length = 0f;
        Result = TrackTraceResult.None;
    }
}