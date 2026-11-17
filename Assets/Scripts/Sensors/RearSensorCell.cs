using UnityEngine;

/// <summary>
/// Marcador de una casilla del minijuego del Sensor Trasero (S3-08). No tiene lógica propia: la
/// pantalla le asigna el índice de la fila y el texto del número, y <see cref="RearSensorMinigame"/>
/// lo localiza con el raycast del clic para saber qué casilla se pulsó.
/// </summary>
public class RearSensorCell : MonoBehaviour
{
    /// <summary>Posición de la casilla en la fila (0 a <c>RearSensorMinigame.CellCount - 1</c>).</summary>
    public int Index { get; set; }

    /// <summary>Texto que muestra el número de la casilla (1, 2 o 3).</summary>
    public TextMesh Label { get; set; }
}
