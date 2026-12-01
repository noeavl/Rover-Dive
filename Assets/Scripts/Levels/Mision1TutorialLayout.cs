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

    private static LevelLayoutConfig config;

    public static LevelLayoutConfig Config => config ??= LevelLayoutLoader.LoadConfig();

    public static int MissionNumber => Config.missionNumber;

    /// <summary>Perfil del monstruo de este nivel: el tutorial no tiene monstruo.</summary>
    public static MonsterProfile Monster => MonsterProfile.None;

    public static float CellSize => Config.cellSize;

    public static Vector3 WorldOrigin => Config.worldOrigin;

    /// <summary>Crea el mapa de la Misión 1 desde el JSON.</summary>
    public static LevelLayout Create() => LevelLayoutLoader.LoadTutorial();
}
