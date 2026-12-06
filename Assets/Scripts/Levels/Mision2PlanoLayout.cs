using System.Linq;
using UnityEngine;

/// <summary>
/// Mapa fijo de la Misión 2 — planicie abierta con obstáculos (S5-12, GDD «Contenido» y 16.1). Es una planicie
/// amplia a un solo nivel, sin pasillos ni un único camino: el vehículo se mueve en cualquier dirección, solo
/// lo delimitan los bordes del mapa, y la meta —declarada en los datos, celda A10 al norte— se alcanza por la
/// ruta que el jugador elija. Los peñascos están repartidos y separados entre sí (nunca se encadenan
/// en corredores) y La Roca sigue colocada en medio del trayecto.
/// <para>
/// El mapa vive en <c>StreamingAssets/Config/Levels/Mision2_Plano.json</c> (dimensiones, obstáculos, límites,
/// La Roca y lecciones): se ajusta sin recompilar y es idéntico en cada partida. Leyenda de las filas, igual
/// que <see cref="Mision1TutorialLayout"/>: <c>.</c> vacío (límite del mapa), <c>0</c> suelo, <c>S</c>
/// inicio. Tras editar el JSON hay que regenerar el prefab (Tools/Rover-Dive/Niveles).
/// </para>
/// </summary>
public static class Mision2PlanoLayout
{
    public const string LevelId = "Mision2_Plano";

    private static LevelLayoutConfig config;

    public static LevelLayoutConfig Config => config ??= LevelLayoutLoader.LoadMision2Config();

    public static int MissionNumber => Config.missionNumber;

    /// <summary>Perfil del monstruo de este nivel.</summary>
    public static MonsterProfile Monster => MonsterProfile.Full;

    public static float CellSize => Config.cellSize;

    /// <summary>Origen del nivel en el mundo: al este de la Misión 1 y lejos del suelo de pruebas.</summary>
    public static Vector3 WorldOrigin => Config.worldOrigin;

    /// <summary>Celda de La Roca, tomada del JSON (la única roca marcada con <see cref="LevelRock.original"/>).</summary>
    public static Vector2Int LaRocaCell
    {
        get
        {
            // Todas las rocas del nivel miden lo mismo desde el ajuste del PM, así que el tamaño ya no distingue
            // a La Roca: la marca `original` del JSON es la que la identifica.
            LevelRock laRoca = Config.rocks.First(r => r.kind == LevelRockKind.LaRoca && r.original);
            return new Vector2Int(laRoca.col, laRoca.row);
        }
    }

    /// <summary>Crea el mapa de la Misión 2 desde el JSON.</summary>
    public static LevelLayout Create() => LevelLayoutLoader.LoadMision2();
}
