/// <summary>
/// Por qué quedó destruido el vehículo (S5-04). La causa viaja desde quien lo destruye
/// (<see cref="VehicleTerrainGuard"/>) hasta el flujo de niveles, que la muestra en la pantalla de
/// Game Over. Tras S6-09 el terreno dejó de matar, así que solo quedan las dos causas que el juego
/// sabe provocar: el aplastamiento del monstruo y la asfixia por oxígeno.
/// </summary>
public enum VehicleDestructionCause
{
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
