using UnityEngine;

/// <summary>
/// Mapa fijo de la Misión 1 — Tutorial (S4-06, GDD «Contenido»). Diseñado a mano: siempre es
/// el mismo, sin enemigos ni objetos reactivos; el único riesgo es el terreno (el barranco) y el reloj
/// de recursos.
/// <para>
/// Celdas de 12 m. El nivel es totalmente plano: todas las celdas de suelo están al nivel 0, sin rampas,
/// escalones ni bajadas. Leyenda: <c>.</c> barranco (vacío), <c>0</c> suelo (nivel 0), <c>S</c> inicio.
/// Cualquier zona alcanzable conserva una salida (no hay trampas). El camino es único: cada fila de cruce
/// tiene una sola celda de suelo.
/// </para>
/// <para>
/// Recorrido didáctico, de sur a norte:
/// barranco detrás del inicio (Trasero) → roca al frente (Frente) → cruce al borde del barranco
/// (laterales del Izquierdo) → callejón para salir en reversa (Trasero) → pasillo bordeado por la cornisa
/// (lo que se dibuja mata) → dos rutas con rocas → zona final.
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
