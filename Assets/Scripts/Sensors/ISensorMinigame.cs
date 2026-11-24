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

    /// <summary>Se emite al pulsar un control de la pantalla (un punto del patrón, una casilla o el botón).</summary>
    event Action Clicked;

    /// <summary>Se emite cuando el intento en curso falla.</summary>
    event Action Failed;

    /// <summary>Se emite cuando el minijuego vuelve a empezar tras un fallo.</summary>
    event Action Restarted;

    /// <summary>Empieza un intento nuevo desde cero.</summary>
    void Begin();

    /// <summary>Abandona el intento en curso sin resolverlo (no se inicia ningún escaneo).</summary>
    void Abort();
}
