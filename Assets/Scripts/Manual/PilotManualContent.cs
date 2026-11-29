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
/// Las siete hojas del manual, en la voz del piloto anterior. Describen los cuatro sensores del
/// GDD 16.8.3 sin repetir sus porcentajes ni umbrales: el tutorial sigue enseñando a usarlos
/// probando. Texto fijo, aprobado con el plan de la HU del 29/11/2026.
/// </summary>
public static class PilotManualContent
{
    public const string CoverTitle = "MANUAL DEL PILOTO";

    public static readonly PilotManualPageText[] Pages =
    {
        new PilotManualPageText(CoverTitle,
            "ROVER DIVE\nCABINA DE OBSERVACIÓN\n\n«No mire afuera.\nMire la pantalla.»\n\n" +
            "Edición para unidades sumergidas.\nPropiedad de la compañía.\nNo retirar.",
            true),

        new PilotManualPageText("ANTES DE OPERAR",
            "Esta cabina no tiene ventanas. Lo que hay fuera solo existe cuando un sensor lo alumbra. " +
            "Cada barrido gasta energía y enciende una luz hacia fuera: algo puede notarla. " +
            "Los sensores no ven, miden. Lo que no miden no aparece en la pantalla, y lo que no aparece puede matarle. " +
            "Compruebe el suelo antes de avanzar y el techo antes de seguir. No es lo mismo.",
            false),

        new PilotManualPageText("SENSOR FRONTAL",
            "Dos líneas rectas, una por oruga, hasta donde aguante la pulsación. Mantenga el botón: la distancia sube sola; " +
            "suelte cuando tenga bastante. Palomita: camino libre. Cruz: algo lo corta. " +
            "No detecta huecos ni desniveles; un suelo que no ve no existe. " +
            "Si una línea se corta y la otra no, rodee por el lado limpio.",
            false),

        new PilotManualPageText("SENSOR IZQUIERDO",
            "Barre el suelo del costado y un tramo corto hacia atrás; nada del frente. " +
            "Una el patrón de tres puntos verdes. Si falla, el patrón cambia solo. " +
            "Devuelve una única línea: el borde del terreno firme. De este lado se puede pisar; del otro, no. " +
            "Mírelo antes de girar o de retroceder pegado a un borde.",
            false),

        new PilotManualPageText("SENSOR DERECHO",
            "Mira alto y lejos: solo lo que está a la altura del techo. Ordene las seis figuras de abajo arriba: " +
            "cuadrados a la izquierda, triángulos a la derecha. Un error cambia el orden. " +
            "Una onda sale al frente y se detiene en lo que golpea: esa silueta es lo que le arrancará la antena. " +
            "Lo que pasa por debajo no aparece; combine este barrido con el frontal.",
            false),

        new PilotManualPageText("SENSOR TRASERO",
            "El abanico más largo y más ancho: suelo y presencia, todo detrás. " +
            "Pulse las casillas en orden: uno, dos, tres. " +
            "Traza el borde del terreno firme y, si algo vivo entra en el abanico, un punto azul lo delata. " +
            "Actualiza en tiempo real mientras dura. Si el punto azul crece, no siga mirando: acelere.",
            false),

        new PilotManualPageText("NOTAS DEL PILOTO ANTERIOR",
            "La compañía dice que el marcador azul es un fallo del sensor. No lo es. " +
            "Si aparece dos veces en el mismo barrido, ya está cerca. " +
            "La reversa se lo lleva encima; úsela solo si el suelo de atrás está confirmado. " +
            "No apague el motor para esconderse: el oxígeno no espera.\n— R.V., unidad 04.",
            false),
    };
}