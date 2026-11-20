using UnityEngine;

/// <summary>
/// Mapa fijo de la Misión 1 — Tutorial escarpado (S4-06, GDD «Contenido»). Diseñado a mano: siempre es
/// el mismo, sin enemigos ni objetos reactivos; el único riesgo es el terreno y el reloj de recursos.
/// <para>
/// Celdas de 12 m, 13 × 33 (156 × 396 m). Leyenda: <c>.</c> barranco (vacío), <c>0</c>–<c>9</c> suelo a
/// <c>-0.5 × n</c> m, <c>S</c> inicio (nivel 0). El mapa solo baja: los escalones de 0.5 m se cruzan
/// bajando y cualquier zona alcanzable conserva una salida (no hay trampas). Tres salidas en la fila norte
/// (laberinto con varias salidas, no un pasillo). Rutas: 528 m (centro), 576 m (oeste), 588 m (este).
/// </para>
/// <para>
/// Recorrido didáctico, de sur a norte:
/// barranco detrás del inicio (Trasero) → roca al frente (Frente) → cruce en T al borde del barranco
/// (laterales del Izquierdo) → escalones de 0.5 m que no se dibujan → callejón al mismo nivel para salir en
/// reversa (Trasero) → cornisa de 1 m junto al pasillo (lo que se dibuja mata) → dos rutas con rocas y una
/// segunda cornisa → zona final con tres salidas.
/// </para>
/// </summary>
public static class Mision1TutorialLayout
{
    public const string LevelId = "Mision1_Tutorial";
    public const int MissionNumber = 1;
    public const float CellSize = 12f;

    /// <summary>Origen del nivel en el mundo: lejos del suelo de pruebas de SampleScene (300 × 300 m en el origen).</summary>
    public static readonly Vector3 WorldOrigin = new Vector3(1000f, 0f, 0f);

    private static readonly string[] SouthToNorth =
    {
        ".............", // r0  barranco detrás del inicio
        ".....S0......", // r1  inicio
        ".....00......", // r2
        ".....00......", // r3
        ".....00......", // r4  roca al frente del inicio
        ".....00......", // r5
        ".....00......", // r6
        ".00000000000.", // r7  cruce en T al borde del barranco
        ".0.........0.", // r8
        ".0.........0.", // r9
        ".1.........1.", // r10 escalón de 0.5 m
        ".1.........1.", // r11
        ".1111......1.", // r12 callejón oeste al mismo nivel
        ".1.....11111.", // r13
        ".1.....1.....", // r14
        ".2222222.....", // r15 pasillo de unión
        "...2.4.2.....", // r16 cornisa de 1 m en (5,16)
        "...2...3333..", // r17
        "...3......3..", // r18
        ".333......3..", // r19
        ".3........3..", // r20
        ".3.....3333..", // r21 roca en el pasillo oeste
        ".3.....35....", // r22 cornisa de 1 m en (8,22)
        ".4444..3.....", // r23
        "....4..4.....", // r24
        "....44444444.", // r25 las rutas se unen; bolsillo este sin salida
        "..5.5...5..4.", // r26
        "..5.5...5..4.", // r27
        "..55555.5....", // r28
        "......5.5555.", // r29
        "..5...5....5.", // r30
        "..55555....5.", // r31
        "..5...5....5.", // r32 salidas
    };

    private static readonly LevelRock[] Rocks =
    {
        // Centrada en el carril del inicio: el Sensor Frente la marca y se rodea por el carril derecho.
        new LevelRock(5, 4, Vector2.zero, new Vector3(3f, 2f, 3f), 12f),
        // Pasillo oeste de una celda: la roca ocupa la mitad oeste, se pasa por el este.
        new LevelRock(1, 21, new Vector2(-3f, 0f), new Vector3(2.5f, 2f, 2.5f), 20f),
        // Pasillo de unión este-oeste: la roca ocupa la mitad norte, se pasa por el sur.
        new LevelRock(6, 25, new Vector2(0f, 3f), new Vector3(2.5f, 1.8f, 2.5f), -15f),
        // Tramo final de la salida este: la roca ocupa la mitad este, se pasa por el oeste.
        new LevelRock(11, 30, new Vector2(3f, 0f), new Vector3(2.5f, 2.2f, 2.5f), 30f),
    };

    private static readonly LevelLesson[] Lessons =
    {
        new LevelLesson("Leccion_SensorTrasero_Inicio", 5, 1,
            "Barranco 6 m detrás del inicio: la línea del Sensor Trasero se ve desde el primer escaneo."),
        new LevelLesson("Leccion_SensorFrente_Roca", 5, 2,
            "Roca en el carril del inicio (~33 m): el Sensor Frente la marca con X; se rodea por el carril derecho."),
        new LevelLesson("Leccion_SensorIzquierdo_CruceT", 5, 7,
            "Cruce en T con barranco al frente: girar y leer los laterales para elegir brazo."),
        new LevelLesson("Leccion_Escalones", 1, 10,
            "Escalón de 0.5 m: no se dibuja como orilla porque es terreno firme."),
        new LevelLesson("Leccion_SensorTrasero_Callejon", 3, 12,
            "Callejón sin salida al mismo nivel: se sale en reversa leyendo el Sensor Trasero."),
        new LevelLesson("Leccion_Cornisa", 5, 15,
            "Cornisa de 1 m junto al pasillo: el sensor la dibuja y cruzarla destruye el vehículo."),
        new LevelLesson("Leccion_Bifurcacion", 3, 15,
            "Dos rutas al norte (oeste y este): el laberinto tiene varias salidas."),
    };

    /// <summary>Crea el mapa de la Misión 1.</summary>
    public static LevelLayout Create()
    {
        return new LevelLayout(LevelId, CellSize, SouthToNorth, Rocks, Lessons);
    }
}
