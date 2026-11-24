using System;
using UnityEngine;

/// <summary>
/// Tipo de rampa del nivel (S5-11). Permite desniveles transitables de 1 m que el vehículo puede subir.
/// </summary>
[Serializable]
public struct LevelRamp
{
    /// <summary>Columna (x) de la celda donde empieza la rampa.</summary>
    public int col;

    /// <summary>Fila (y, sur→norte) de la celda donde empieza la rampa.</summary>
    public int row;

    /// <summary>Dirección en la que sube la rampa (desde la celda de origen hacia la vecina).</summary>
    public RampDirection direction;

    /// <summary>Niveles que sube la rampa (1 = 1 m = 2 escalones de 0.5 m).</summary>
    public int riseLevels;

    public LevelRamp(int col, int row, RampDirection direction)
    {
        this.col = col;
        this.row = row;
        this.direction = direction;
        this.riseLevels = 1;
    }

    public LevelRamp(int col, int row, RampDirection direction, int riseLevels)
    {
        this.col = col;
        this.row = row;
        this.direction = direction;
        this.riseLevels = riseLevels;
    }
}

/// <summary>
/// Dirección de una rampa respecto a la celda de origen (S5-11).
/// </summary>
public enum RampDirection
{
    /// <summary>Hacia el norte (+Z).</summary>
    North = 0,

    /// <summary>Hacia el este (+X).</summary>
    East = 1,

    /// <summary>Hacia el sur (-Z).</summary>
    South = 2,

    /// <summary>Hacia el oeste (-X).</summary>
    West = 3
}
