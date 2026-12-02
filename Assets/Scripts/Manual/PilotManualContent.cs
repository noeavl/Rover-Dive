/// <summary>
/// Texto de una hoja del manual del piloto. El cuerpo va en prosa: el ajuste de línea lo hace
/// <see cref="ManualText"/> al construir la hoja. Las hojas de nivel llevan <see cref="Diagram"/>
/// en vez de cuerpo: solo título y dibujo.
/// </summary>
public readonly struct PilotManualPageText
{
    public PilotManualPageText(
        string title, string body, bool isCover, ManualDiagramLevel diagram = ManualDiagramLevel.None)
    {
        Title = title;
        Body = body;
        IsCover = isCover;
        Diagram = diagram;
    }

    public string Title { get; }
    public string Body { get; }
    public bool IsCover { get; }

    /// <summary>Nivel que dibuja la hoja, o <see cref="ManualDiagramLevel.None"/> si no lleva diagrama.</summary>
    public ManualDiagramLevel Diagram { get; }
}

/// <summary>
/// Las cuatro hojas del manual: la portada, la hoja de instrucciones y los dos diagramas de nivel,
/// escritas como las dejó el piloto anterior (R.V., unidad 04). El texto es el que fijó el PM el
/// 29/11/2026, sencillo y sin cifras del GDD; se apretó la redacción lo justo para que quepa en una
/// sola hoja legible. El sensor derecho no existe todavía y la hoja lo dice.
/// </summary>
public static class PilotManualContent
{
    public const string CoverTitle = "MANUAL DEL PILOTO";

    /// <summary>Hoja que lleva la huella de sangre en la esquina inferior derecha: la de instrucciones.</summary>
    public const int HandprintPageIndex = 1;

    public static readonly PilotManualPageText[] Pages =
    {
        new PilotManualPageText(CoverTitle,
            "- R.V U04",
            true),

        new PilotManualPageText("EL ROVER",
            "Frente: clasifica seis figuras; luego ves el cono. Lo pintado se puede pisar.\n" +
            "Izquierda: une los tres puntos verdes; lo pintado es suelo firme.\n" +
            "Derecha: no funcional.\n" +
            "Atrás: pulsa 1, 2, 3. Lo pintado llega al borde. El punto azul es peligro, no terreno.\n" +
            "Marchas: 1, 2 o 3 para avanzar; la otra palanca elige la dirección. N no mueve. R retrocede.\n" +
            "Energía: gira la manivela al revés para recargar. Sin carga no hay motor ni pantallas.\n" +
            "Oxígeno: baja la palanca al tope. No se repone.\n" +
            "Aviso: los escaneos y las marchas altas atraen cosas; la reversa, más.\n" +
            "Objetivo: diamante.\n" +
            "Evita el contacto si encuentras algo.",
            false),

        new PilotManualPageText("Nivel 1", string.Empty, false, ManualDiagramLevel.Level1),
        new PilotManualPageText("Nivel 2", string.Empty, false, ManualDiagramLevel.Level2),
    };
}
