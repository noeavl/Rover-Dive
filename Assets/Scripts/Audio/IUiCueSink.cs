// Assets/Scripts/Audio/IUiCueSink.cs

/// <summary>
/// S5-20 — Contrato de los cuatro avisos de interfaz de los minijuegos. Lo implementa quien los
/// reproduce (CabinAudioController); los minijuegos hablan con esta interfaz y no con el controlador,
/// para que sus pantallas no dependan del audio de la cabina.
/// </summary>
public interface IUiCueSink
{
    /// <summary>Clic sobre un control de la pantalla del minijuego.</summary>
    void PlayUIClick();

    /// <summary>Acierto resuelto: el jingle, solo al resolver.</summary>
    void PlayUISuccess();

    /// <summary>El intento falló.</summary>
    void PlayUIError();

    /// <summary>El minijuego volvió a empezar.</summary>
    void PlayUIReset();
}
