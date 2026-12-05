using UnityEngine;

/// <summary>Una casilla de la cuadrícula del Sensor Derecho. El clic se resuelve por su collider.</summary>
public class RightMemoryPad : MonoBehaviour
{
    /// <summary>Índice 0..8 en la cuadrícula (fila por fila desde arriba a la izquierda).</summary>
    public int Index { get; set; }
}