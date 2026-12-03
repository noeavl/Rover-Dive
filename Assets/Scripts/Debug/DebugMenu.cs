using System;

/// <summary>Las cuatro entradas del menú de debug, en orden.</summary>
public enum DebugMenuEntry
{
    Level1,
    Level2,
    Fly,
    Close
}

/// <summary>
/// Lógica del menú de debug (Ctrl+Shift+N): qué entradas tiene, cómo se etiquetan y qué acción
/// dispara cada una. No conoce escenas, UI ni controladores; el host le inyecta los callbacks, así
/// se prueba sin abrir la escena.
/// </summary>
public class DebugMenu
{
    public const string Title = "MODO DEBUG";

    public static readonly DebugMenuEntry[] Entries =
    {
        DebugMenuEntry.Level1, DebugMenuEntry.Level2, DebugMenuEntry.Fly, DebugMenuEntry.Close
    };

    private readonly Action<int> loadMission;
    private readonly Action toggleFly;
    private readonly Func<bool> flyActive;
    private readonly Action close;

    public DebugMenu(Action<int> loadMission, Action toggleFly, Func<bool> flyActive, Action close)
    {
        this.loadMission = loadMission;
        this.toggleFly = toggleFly;
        this.flyActive = flyActive;
        this.close = close;
    }

    /// <summary>Etiqueta visible de una entrada; la del vuelo depende de si ya está activo.</summary>
    public static string EntryLabel(DebugMenuEntry entry, bool flyActive)
    {
        switch (entry)
        {
            case DebugMenuEntry.Level1: return "Nivel 1";
            case DebugMenuEntry.Level2: return "Nivel 2";
            case DebugMenuEntry.Fly: return flyActive ? "Salir del vuelo libre" : "Vuelo libre";
            default: return "Cerrar";
        }
    }

    /// <summary>Dispara la acción de la entrada elegida.</summary>
    public void Select(DebugMenuEntry entry)
    {
        switch (entry)
        {
            case DebugMenuEntry.Level1:
                loadMission?.Invoke(GameFlow.FirstMission);
                break;
            case DebugMenuEntry.Level2:
                loadMission?.Invoke(GameFlow.FinalMission);
                break;
            case DebugMenuEntry.Fly:
                toggleFly?.Invoke();
                break;
            case DebugMenuEntry.Close:
                close?.Invoke();
                break;
        }
    }

    /// <summary>True si el vuelo libre está activo (para la etiqueta del host).</summary>
    public bool IsFlyActive => flyActive != null && flyActive();
}
