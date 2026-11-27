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

    /// <summary>Rocas colocadas a mano en celdas del mapa.</summary>
    public LevelRock[] rocks;

    /// <summary>Rampas de 1 m que el vehículo puede subir (S5-11).</summary>
    public LevelRamp[] ramps;

    /// <summary>Puntos de lección/diagnóstico del mapa.</summary>
    public LevelLesson[] lessons;

    /// <summary>
    /// Monstruo del nivel (S5-07). Sin esta sección (o con <c>enabled</c> en false) el nivel no tiene
    /// monstruo: el tutorial no la declara. Lo instancia <see cref="LevelThreatsInstaller"/> al instalar el nivel.
    /// </summary>
    public LevelMonsterSpawn monster;

    /// <summary>
    /// Puntos de Atracción naturales del escenario (S5-07, GDD 16.1): objetos fijos, sin collider ni silueta,
    /// que emiten Atracción para que el monstruo se desplace por el mapa aunque el vehículo baje la suya.
    /// </summary>
    public LevelAttractionPoint[] attractionPoints;
}

/// <summary>Dónde aparece el monstruo de un nivel (S5-07).</summary>
[Serializable]
public class LevelMonsterSpawn
{
    [Tooltip("False = el nivel no tiene monstruo.")]
    public bool enabled;

    [Tooltip("Columna de la celda de aparición.")]
    public int col;

    [Tooltip("Fila de la celda de aparición (0 = sur).")]
    public int row;

    [Tooltip("Desplazamiento (m) dentro de la celda: x = este, y = norte.")]
    public Vector2 offset;
}

/// <summary>Punto de Atracción natural del escenario (S5-07, GDD 16.1).</summary>
[Serializable]
public class LevelAttractionPoint
{
    [Tooltip("Nombre del punto (solo para depurar).")]
    public string id;

    [Tooltip("Columna de la celda.")]
    public int col;

    [Tooltip("Fila de la celda (0 = sur).")]
    public int row;

    [Tooltip("Desplazamiento (m) dentro de la celda: x = este, y = norte.")]
    public Vector2 offset;

    [Tooltip("Máximo propio de Atracción del punto (1–100). Sin turnos: se queda en ese máximo salvo drenaje.")]
    public int maxAttraction = 18;

    [Tooltip("Radio (m) de su Área circular de Atracción.")]
    public float areaRadius = 60f;
}
