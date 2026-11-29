/// <summary>
/// Texto de una hoja del manual del piloto. El cuerpo va en prosa: el ajuste de línea lo hace
/// <see cref="ManualText"/> al construir la hoja.
/// </summary>
public readonly struct PilotManualPageText
{
    public PilotManualPageText(string title, string body, bool isCover)
    {
        Title = title;
        Body = body;
        IsCover = isCover;
    }

    public string Title { get; }
    public string Body { get; }
    public bool IsCover { get; }
}

/// <summary>
/// Las dos hojas del manual: la portada y la hoja de instrucciones, escritas como las dejó el piloto
/// anterior (R.V., unidad 04). El texto es el que fijó el PM el 29/11/2026, sencillo y sin cifras del
/// GDD; se apretó la redacción lo justo para que quepa en una sola hoja legible. El sensor derecho no
/// existe todavía y la hoja lo dice.
/// </summary>
public static class PilotManualContent
{
    public const string CoverTitle = "MANUAL DEL PILOTO";

    /// <summary>Hoja que lleva la huella de sangre en la esquina inferior derecha: la de instrucciones.</summary>
    public const int HandprintPageIndex = 1;

    public static readonly PilotManualPageText[] Pages =
    {
        new PilotManualPageText(CoverTitle,
            "ROVER DIVE\nCABINA DE OBSERVACIÓN\n\n«No mire afuera.\nMire la pantalla.»\n\n" +
            "Si encuentra esto, la unidad ya no es mía.\n— R.V., unidad 04.",
            true),

        new PilotManualPageText("EL ROVER",
            "Frente: mantén pulsado para escanear más lejos. Una cruz es un obstáculo.\n" +
            "Izquierda: une los tres puntos verdes; la línea marca el suelo firme.\n" +
            "Derecha: no funcional.\n" +
            "Atrás: pulsa 1, 2, 3. La línea marca el borde. El punto azul no es terreno: es peligro.\n" +
            "Marchas: 1, 2 o 3 para avanzar; la otra palanca elige la dirección. N no mueve. R retrocede.\n" +
            "Energía: gira la manivela al revés para recargar. Sin carga no hay motor ni pantallas.\n" +
            "Oxígeno: baja la palanca al tope. No se repone.\n" +
            "Aviso: los escaneos y las marchas altas atraen cosas; la reversa, más.\n" +
            "Objetivo: diamante.\n" +
            "Evita el contacto si encuentras algo.",
            false),
    };
}