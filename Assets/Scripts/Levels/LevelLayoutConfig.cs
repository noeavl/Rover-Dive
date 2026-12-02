using System;
using UnityEngine;

/// <summary>
/// Configuración serializable de un mapa de nivel para cargar desde JSON (S5-11).
/// Se guarda en <c>StreamingAssets/Config/Levels/</c> y se lee con <see cref="LevelLayoutLoader"/>.
/// </summary>
[Serializable]
public class LevelLayoutConfig
{
    /// <summary>Identificador único del nivel (p. ej. "Mision1_Tutorial").</summary>
    public string id;

    /// <summary>Número de misión (1, 2, ...).</summary>
    public int missionNumber;

    /// <summary>Nombre visible del nivel (para menús, depuración).</summary>
    public string displayName;

    /// <summary>Lado (m) de cada celda cuadrada.</summary>
    public float cellSize;

    /// <summary>Origen del nivel en coordenadas del mundo (posición de la celda 0,0 en el suelo).</summary>
    public Vector3 worldOrigin;

    /// <summary>
    /// Filas del mapa de sur (índice 0) a norte. Cada carácter:
    /// <c>.</c> = barranco (vacío), <c>0</c>–<c>9</c> = nivel de altura,
    /// <c>S</c> = inicio (nivel 0).
    /// </summary>
    public string[] rows;

    /// <summary>
    /// Celda de la meta (número de columna, base 1 en el croquis, aquí base 0) o -1 si la meta se
    /// deduce de la última fila. La Misión 1 termina en un bolsillo interior (J1), no en el borde norte,
    /// así que la meta se declara explícitamente.
    /// </summary>
    public int goalCol = -1;

    /// <summary>Fila de la meta (base 0, sur = 0) o -1 si la meta se deduce de la última fila.</summary>
    public int goalRow = -1;

    /// <summary>Rocas colocadas a mano en celdas del mapa.</summary>
    public LevelRock[] rocks;

    /// <summary>Rampas de 1 m que el vehículo puede subir (S5-11).</summary>
    public LevelRamp[] ramps;

    /// <summary>Puntos de lección/diagnóstico del mapa.</summary>
    public LevelLesson[] lessons;
}
