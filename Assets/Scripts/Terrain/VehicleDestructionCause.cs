/// <summary>
/// Por qué quedó destruido el vehículo (S5-04). La causa viaja desde quien lo destruye
/// (<see cref="VehicleTerrainGuard"/>) hasta el flujo de niveles, que la muestra en la pantalla de
/// Game Over. El GDD 1.1 §16.6 y §16.8.1 contemplan tres finales para el intento; aquí viven los dos
/// que el juego ya sabe provocar.
/// </summary>
public enum VehicleDestructionCause
{
    /// <summary>Caída por un barranco (S4-05): el vehículo cruzó el filo del terreno firme.</summary>
    Caida,

    /// <summary>
    /// Aplastamiento por el monstruo (S5-04, Reacción 5 «Destruir vehículo»): solo ocurre después de
    /// que la Reacción 4 abolló la cabina.
    /// </summary>
    Aplastamiento,

    /// <summary>
    /// Asfixia (S6-07): el oxígeno llegó a 0 sin que el vehículo se destruyera. También termina la
    /// partida y abre la pantalla de fin de intento.
    /// </summary>
    Asfixia
}
