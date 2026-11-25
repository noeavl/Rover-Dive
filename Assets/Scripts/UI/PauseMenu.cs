using System;

/// <summary>Pantallas del menú de pausa (S5-15).</summary>
public enum PauseMenuScreen
{
    Main,
    Options
}

/// <summary>Las cuatro entradas del menú de pausa, en el orden del GDD 18.5.</summary>
public enum PauseMenuEntry
{
    Resume,
    Restart,
    Options,
    Menu
}

/// <summary>
/// Lógica del menú de pausa (S5-15), sin dibujo ni tiempo: qué pantalla se ve y qué hace cada entrada.
/// Reanudar, reiniciar y volver al menú se delegan, así se prueba sin escenas. Opciones es el mismo
/// componente que el del arranque (<see cref="MenuGui.OptionsPanel"/>); aquí solo se sabe que se abrió y
/// que <see cref="Back"/> regresa a la pausa.
/// </summary>
public class PauseMenu
{
    public static readonly PauseMenuEntry[] Entries =
    {
        PauseMenuEntry.Resume, PauseMenuEntry.Restart, PauseMenuEntry.Options, PauseMenuEntry.Menu
    };

    public const string Title = "PAUSA";

    private readonly Action resume;
    private readonly Action restart;
    private readonly Action toMainMenu;

    public PauseMenuScreen Screen { get; private set; } = PauseMenuScreen.Main;

    public PauseMenu(Action resume, Action restart, Action toMainMenu)
    {
        this.resume = resume;
        this.restart = restart;
        this.toMainMenu = toMainMenu;
    }

    public static string EntryLabel(PauseMenuEntry entry)
    {
        switch (entry)
        {
            case PauseMenuEntry.Resume: return "Reanudar";
            case PauseMenuEntry.Restart: return "Reiniciar nivel";
            case PauseMenuEntry.Options: return "Opciones";
            default: return "Menu";
        }
    }

    /// <summary>
    /// ¿Se puede pausar en esta fase? Solo con la partida en marcha (o el suelo de pruebas sin nivel) y sin el
    /// menú de arranque encima: durante la señal de meta, el accidente o los fundidos no hay nada que pausar.
    /// </summary>
    public static bool CanPause(GameFlowPhase phase, bool startMenuOpen)
    {
        return !startMenuOpen && (phase == GameFlowPhase.Playing || phase == GameFlowPhase.Idle);
    }

    /// <summary>Elige una entrada del menú de pausa.</summary>
    public void Select(PauseMenuEntry entry)
    {
        if (Screen != PauseMenuScreen.Main)
        {
            return;
        }

        switch (entry)
        {
            case PauseMenuEntry.Resume:
                resume?.Invoke();
                break;
            case PauseMenuEntry.Restart:
                restart?.Invoke();
                break;
            case PauseMenuEntry.Options:
                Screen = PauseMenuScreen.Options;
                break;
            case PauseMenuEntry.Menu:
                toMainMenu?.Invoke();
                break;
        }
    }

    /// <summary>Volver de Opciones al menú de pausa.</summary>
    public void Back()
    {
        Screen = PauseMenuScreen.Main;
    }
}
