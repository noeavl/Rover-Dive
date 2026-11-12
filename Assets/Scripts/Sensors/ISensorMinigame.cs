using System;

/// <summary>
/// Contrato del minijuego de la pantalla de un sensor (S3-03). Los minijuegos concretos
/// (S3-04 Frente, S3-06 Izquierdo, S3-08 Trasero) lo implementan en un MonoBehaviour
/// colocado en la misma pantalla (<see cref="SensorScreen"/>), que decide cuándo empieza
/// un intento y qué hacer al resolverlo o abandonarlo.
/// </summary>
public interface ISensorMinigame
{
    /// <summary>True mientras hay un intento en curso (ni resuelto ni abandonado).</summary>
    bool IsActive { get; }

    /// <summary>
    /// Se emite al resolver el intento en curso. El parámetro es el dato del escaneo que
    /// necesita el sensor (distancia frontal para el Sensor Frente; 0 en los demás).
    /// </summary>
    event Action<float> Solved;

    /// <summary>Empieza un intento nuevo desde cero.</summary>
    void Begin();

    /// <summary>Abandona el intento en curso sin resolverlo (no se inicia ningún escaneo).</summary>
    void Abort();
}
