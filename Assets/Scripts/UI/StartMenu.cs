using System;
using System.Collections.Generic;

/// <summary>Pantallas del menú de arranque (S5-14).</summary>
public enum StartMenuScreen
{
    Main,
    ConfirmNewGame,
    Load,
    Options,
    Credits
}

/// <summary>Las seis entradas del menú principal, en el orden del GDD 18.1.</summary>
public enum StartMenuEntry
{
    NewGame,
    Continue,
    Load,
    Options,
    Credits,
    Quit
}

/// <summary>
/// Lógica del menú de arranque (S5-14), sin dibujo: qué pantalla se ve y qué hace cada entrada. Solo
/// <i>lee</i> el avance de <see cref="GameProgress"/> (S5-13), salvo "Nueva partida" confirmada, que lo
/// reinicia. Empezar una misión y salir se delegan, así se prueba sin escenas.
/// </summary>
public class StartMenu
{
    public static readonly StartMenuEntry[] Entries =
    {
        StartMenuEntry.NewGame, StartMenuEntry.Continue, StartMenuEntry.Load,
        StartMenuEntry.Options, StartMenuEntry.Credits, StartMenuEntry.Quit
    };

    public const string Title = "ROVER DIVE";

    /// <summary>Quién hizo el juego (pantalla de créditos).</summary>
    public static readonly string[] CreditsLines =
    {
        "ROVER DIVE",
        "",
        "Juan Alfredo Gómez González",
        "Tobías Gabriel Rodríguez Lujan",
        "Aaron Alejandro Martinez Solis",
        "Noé Abel Vargas López",
        "Jonathan Iram Talavera Pardo",
        "",
        "Universidad Tecnológica de Torreón",
        "Integradora II"
    };

    private readonly GameProgress progress;
    private readonly Action<int> startMission;
    private readonly Action quit;

    public StartMenuScreen Screen { get; private set; } = StartMenuScreen.Main;

    public StartMenu(GameProgress progress, Action<int> startMission, Action quit)
    {
        this.progress = progress ?? throw new ArgumentNullException(nameof(progress));
        this.startMission = startMission;
        this.quit = quit;
    }

    public static string EntryLabel(StartMenuEntry entry)
    {
        switch (entry)
        {
            case StartMenuEntry.NewGame: return "Nueva partida";
            case StartMenuEntry.Continue: return "Continuar";
            case StartMenuEntry.Load: return "Cargar";
            case StartMenuEntry.Options: return "Opciones";
            case StartMenuEntry.Credits: return "Créditos";
            default: return "Salir";
        }
    }

    /// <summary>Nombre con el que la pantalla de niveles lista la misión: solo el número, sin subtítulo.</summary>
    public static string MissionTitle(int mission)
    {
        return "Misión " + mission;
    }

    /// <summary>Niveles que ofrece "Cargar": solo los desbloqueados (la misión 2 exige haber pasado la 1).</summary>
    public IReadOnlyList<int> LoadableMissions => progress.UnlockedMissions;

    /// <summary>Abre una pantalla directamente (p. ej. los créditos al terminar la partida).</summary>
    public void Show(StartMenuScreen screen)
    {
        Screen = screen;
    }

    /// <summary>Elige una entrada del menú principal.</summary>
    public void Select(StartMenuEntry entry)
    {
        if (Screen != StartMenuScreen.Main)
        {
            return;
        }

        switch (entry)
        {
            case StartMenuEntry.NewGame:
                Screen = StartMenuScreen.ConfirmNewGame; // avisa antes de borrar
                break;
            case StartMenuEntry.Continue:
                startMission?.Invoke(progress.ContinueMission);
                break;
            case StartMenuEntry.Load:
                Screen = StartMenuScreen.Load;
                break;
            case StartMenuEntry.Options:
                Screen = StartMenuScreen.Options;
                break;
            case StartMenuEntry.Credits:
                Screen = StartMenuScreen.Credits;
                break;
            case StartMenuEntry.Quit:
                quit?.Invoke();
                break;
        }
    }

    /// <summary>Confirma "Nueva partida": borra el avance y empieza en la misión 1.</summary>
    public void ConfirmNewGame()
    {
        if (Screen != StartMenuScreen.ConfirmNewGame)
        {
            return;
        }

        progress.NewGame();
        startMission?.Invoke(GameFlow.FirstMission);
    }

    /// <summary>Entra a un nivel desde "Cargar". Devuelve false si no está desbloqueado.</summary>
    public bool LoadMission(int mission)
    {
        if (Screen != StartMenuScreen.Load || !progress.IsUnlocked(mission))
        {
            return false;
        }

        startMission?.Invoke(mission);
        return true;
    }

    /// <summary>Volver al menú principal (cancelar el borrado, salir de Cargar, Opciones o Créditos).</summary>
    public void Back()
    {
        Screen = StartMenuScreen.Main;
    }
}
