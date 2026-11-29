using System;

/// <summary>
/// El cierre del nivel que no es el último (GDD 17.3, corregido por P14): sobre el final interno —motor
/// apagándose y fundido a negro— aparecen **dos botones**, «Siguiente nivel» y «Menu». No hay título ni
/// mensaje de «Nivel completado»: el diseño lo borró y el PM lo confirmó.
/// <para>
/// Es solo datos y etiquetas, sin Unity, para poder probar las dos salidas sin escenas ni GUI.
/// </para>
/// </summary>
public sealed class LevelCompleteMenu
{
    /// <summary>Texto del botón que continúa la partida.</summary>
    public const string NextLabel = "Siguiente nivel";

    /// <summary>Texto del botón que vuelve al menú principal.</summary>
    public const string MenuLabel = "Menu";

    /// <summary>Los dos botones de la pantalla, en el orden del diseño.</summary>
    public static readonly LevelCompleteEntry[] Entries =
    {
        LevelCompleteEntry.SiguienteNivel,
        LevelCompleteEntry.Menu
    };

    private readonly Action next;
    private readonly Action menu;

    /// <summary>Misión recién completada.</summary>
    public int Mission { get; }

    public LevelCompleteMenu(int mission, Action next, Action menu)
    {
        Mission = mission;
        this.next = next;
        this.menu = menu;
    }

    /// <summary>Etiqueta visible de <paramref name="entry"/>.</summary>
    public static string EntryLabel(LevelCompleteEntry entry)
    {
        return entry == LevelCompleteEntry.SiguienteNivel ? NextLabel : MenuLabel;
    }

    /// <summary>Ejecuta la salida elegida.</summary>
    public void Select(LevelCompleteEntry entry)
    {
        if (entry == LevelCompleteEntry.SiguienteNivel)
        {
            next?.Invoke();
        }
        else
        {
            menu?.Invoke();
        }
    }
}

/// <summary>Las dos salidas del cierre de nivel.</summary>
public enum LevelCompleteEntry
{
    /// <summary>Carga el nivel siguiente.</summary>
    SiguienteNivel,

    /// <summary>Abandona la partida y vuelve al menú principal.</summary>
    Menu
}