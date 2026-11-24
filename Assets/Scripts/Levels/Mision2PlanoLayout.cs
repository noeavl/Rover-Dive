using UnityEngine;

/// <summary>
/// Mapa fijo de la Misión 2 — Nivel plano con La Roca (S4-07, GDD «Contenido» y 16.7). Diseñado a mano y
/// siempre igual. Es más plano y abierto que el tutorial porque la prioridad es la interacción con el
/// enemigo (S5): tres grandes zonas de caza sin barrancos, peligros concentrados en dos barrancos que
/// cruzan el mapa y en hoyos y peñascos puntuales.
/// <para>
/// Celdas de 12 m, 17 × 39 (204 × 468 m). Misma leyenda que <see cref="Mision1TutorialLayout"/>: <c>.</c>
/// barranco, <c>0</c>–<c>9</c> suelo a <c>-0.5 × n</c> m, <c>S</c> inicio. Solo dos escalones generales de
/// 0.5 m, siempre bajando hacia la meta. Varios caminos: el barranco 1 se cruza por el oeste o por el este y
/// el barranco 2 por el paso central, junto a La Roca, o por el este. La meta es una sola puerta de cinco
/// celdas al norte.
/// </para>
/// </summary>
public static class Mision2PlanoLayout
{
    public const string LevelId = "Mision2_Plano";
    public const int MissionNumber = 2;
    public const float CellSize = 12f;

    /// <summary>Celda de La Roca: junto al paso central del barranco 2, en la zona de caza central.</summary>
    public static readonly Vector2Int LaRocaCell = new Vector2Int(10, 22);

    /// <summary>Origen del nivel en el mundo: al este de la Misión 1 y lejos del suelo de pruebas.</summary>
    public static readonly Vector3 WorldOrigin = new Vector3(1300f, 0f, 0f);

    private static readonly string[] SouthToNorth =
    {
        ".................", // r0
        "...00000S0000....", // r1  inicio
        "..00000000000000.", // r2
        "..00000000000000.", // r3  zona de caza sur
        ".000000000000000.", // r4
        ".00000000000..00.", // r5  hoyo puntual
        ".00000000000..00.", // r6
        ".000000000000000.", // r7  peñasco
        ".000000000000000.", // r8
        ".111111111111111.", // r9  escalón general de 0.5 m
        ".111111111111111.", // r10
        ".111111111111111.", // r11
        ".111111111111111.", // r12
        ".11...........1..", // r13 barranco 1: pasos oeste (1-2) y este (14)
        ".11...........1..", // r14
        ".111111111111111.", // r15
        ".111111111111111.", // r16 peñasco
        ".111111111111111.", // r17 zona de caza central
        ".111111111111111.", // r18
        ".111..1111111111.", // r19 hoyo puntual
        ".111..1111111111.", // r20
        ".111111111111111.", // r21
        ".111111111111111.", // r22 La Roca en (10,22), junto al paso central
        "........11.....1.", // r23 barranco 2: pasos central (8-9) y este (15)
        "........11.....1.", // r24
        "..22222222222222.", // r25 escalón general de 0.5 m
        "..22222222222222.", // r26
        "..22222222222222.", // r27
        "..22222222222222.", // r28 zona de caza norte
        "..22222222222222.", // r29
        "..2222222..22222.", // r30 hoyo puntual
        "..2222222..22222.", // r31
        "..22222222222222.", // r32 peñasco
        "...2222222222222.", // r33
        "...2222222222222.", // r34 peñasco en la aproximación a la meta
        "....222222222....", // r35
        ".....2222222.....", // r36
        "......22222......", // r37
        "......22222......", // r38 meta: puerta de cinco celdas
    };

    private static readonly LevelRock[] Rocks =
    {
        new LevelRock(5, 7, Vector2.zero, new Vector3(3f, 2f, 3f), 15f),
        new LevelRock(12, 16, Vector2.zero, new Vector3(3f, 2.2f, 3f), -20f),
        new LevelRock(6, 32, Vector2.zero, new Vector3(3f, 2f, 3f), 35f),
        // En el carril de la puerta: ocupa la mitad este, se pasa por el oeste.
        new LevelRock(8, 34, new Vector2(3f, 0f), new Vector3(2.5f, 2f, 2.5f), 10f),
        // La Roca: única, mucho más grande y con silueta propia. Ocupa su celda entera.
        new LevelRock(LaRocaCell.x, LaRocaCell.y, Vector2.zero, new Vector3(7f, 5f, 7f), 20f, LevelRockKind.LaRoca),
    };

    private static readonly LevelLesson[] Marks =
    {
        new LevelLesson("ZonaDeCaza_Sur", 7, 4, "Campo abierto de ~96 m sin barrancos: espacio para el monstruo (S5).", SensorType.Frente),
        new LevelLesson("Barranco1_PasoOeste", 1, 13, "Paso de dos celdas sobre el barranco 1, pegado al borde oeste.", SensorType.Izquierdo),
        new LevelLesson("Barranco1_PasoEste", 14, 13, "Paso de una celda sobre el barranco 1, al este.", SensorType.Derecho),
        new LevelLesson("ZonaDeCaza_Central", 8, 17, "Campo abierto central, dentro del Área de La Roca.", SensorType.Frente),
        new LevelLesson("LaRoca", 10, 22, "La Roca: obstáculo único con Atracción propia (120 m), junto al paso central.", SensorType.Frente),
        new LevelLesson("Barranco2_PasoCentral", 8, 23, "Paso central de dos celdas sobre el barranco 2, junto a La Roca.", SensorType.Trasero),
        new LevelLesson("Barranco2_PasoEste", 15, 23, "Paso alternativo de una celda al este del barranco 2.", SensorType.Izquierdo),
        new LevelLesson("ZonaDeCaza_Norte", 8, 28, "Campo abierto norte antes de la meta.", SensorType.Frente),
    };

    /// <summary>Crea el mapa de la Misión 2.</summary>
    public static LevelLayout Create()
    {
        return new LevelLayout(LevelId, CellSize, SouthToNorth, Rocks, Marks);
    }
}
