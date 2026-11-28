using System;

/// <summary>Las dos entradas de la pantalla de Game Over, en el orden del GDD 18.5.</summary>
public enum GameOverEntry
{
    Retry,
    Menu
}

/// <summary>
/// Lógica de la pantalla de Game Over (S5-04, Escenario 5), sin dibujo ni tiempo: qué dice y qué hace cada
/// entrada. Mismo trato que <see cref="PauseMenu"/> —reintentar y volver al menú se delegan— para que se
/// pruebe sin escenas ni GUI.
/// <para>
/// <b>Lo que esta HU no hace.</b> Las tres secuencias de muerte (una por causa) son una HU aparte. Aquí la
/// causa es solo el texto que el jugador lee bajo el título, para que la derrota no llegue sin explicación.
/// </para>
/// </summary>
public class GameOverMenu
{
    public static readonly GameOverEntry[] Entries = { GameOverEntry.Retry, GameOverEntry.Menu };

    public const string Title = "GAME OVER";

    private readonly Action retry;
    private readonly Action toMainMenu;

    /// <summary>Por qué se perdió el intento. Es lo que la pantalla muestra bajo el título.</summary>
    public VehicleDestructionCause Cause { get; }

    public GameOverMenu(VehicleDestructionCause cause, Action retry, Action toMainMenu)
    {
        Cause = cause;
        this.retry = retry;
        this.toMainMenu = toMainMenu;
    }

    /// <summary>Texto de la entrada.</summary>
    public static string EntryLabel(GameOverEntry entry)
    {
        return entry == GameOverEntry.Retry ? "Reintentar" : "Menu";
    }

    /// <summary>Texto de la causa, tal como la HU lo pide («Aplastamiento» para la Reacción 5).</summary>
    public static string CauseLabel(VehicleDestructionCause cause)
    {
        switch (cause)
        {
            case VehicleDestructionCause.Aplastamiento: return "Aplastamiento";
            case VehicleDestructionCause.Asfixia: return "Asfixia";
            default: return "Caída";
        }
    }

    /// <summary>Texto de la causa de este intento.</summary>
    public string CauseText => CauseLabel(Cause);

    /// <summary>Elige una entrada de la pantalla.</summary>
    public void Select(GameOverEntry entry)
    {
        if (entry == GameOverEntry.Retry)
        {
            retry?.Invoke();
        }
        else
        {
            toMainMenu?.Invoke();
        }
    }
}
