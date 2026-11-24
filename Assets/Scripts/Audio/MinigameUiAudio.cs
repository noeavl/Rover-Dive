using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// S5-20 — Puente entre los minijuegos de los sensores y los avisos de interfaz de la cabina.
/// Los minijuegos declaran <c>Clicked</c>, <c>Failed</c>, <c>Restarted</c> y <c>Solved</c>;
/// esta clase los engancha a un <see cref="IUiCueSink"/> (por defecto <see cref="CabinAudioControllerSink"/>)
/// para reproducir los cuatro avisos sin que los minijuegos dependan del audio de la cabina.
/// <para>Attach y Detach son idempotentes: llamar Attach dos veces no duplica suscripciones,
/// y llamar Detach cuando no se está enganchado no hace nada.</para>
/// </summary>
public static class MinigameUiAudio
{
    private static readonly HashSet<ISensorMinigame> Attached = new HashSet<ISensorMinigame>();

    /// <summary>Sink de avisos de interfaz. Sustituible en tests.</summary>
    public static IUiCueSink Sink { get; set; } = new CabinAudioControllerSink();

    /// <summary>Engancha los avisos del minijuego al sink de interfaz. Idempotente.</summary>
    public static void Attach(ISensorMinigame minigame)
    {
        if (minigame == null || !Attached.Add(minigame))
        {
            return;
        }

        minigame.Clicked += HandleClicked;
        minigame.Failed += HandleFailed;
        minigame.Restarted += HandleRestarted;
        minigame.Solved += HandleSolved;
    }

    /// <summary>Desengancha los avisos del minijuego. Idempotente.</summary>
    public static void Detach(ISensorMinigame minigame)
    {
        if (minigame == null || !Attached.Remove(minigame))
        {
            return;
        }

        minigame.Clicked -= HandleClicked;
        minigame.Failed -= HandleFailed;
        minigame.Restarted -= HandleRestarted;
        minigame.Solved -= HandleSolved;
    }

    /// <summary>Restablece el estado estático al reiniciar el dominio (Play Mode → Edit Mode).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Attached.Clear();
        Sink = new CabinAudioControllerSink();
    }

    private static void HandleClicked() => Sink.PlayUIClick();

    private static void HandleFailed() => Sink.PlayUIError();

    private static void HandleRestarted() => Sink.PlayUIReset();

    private static void HandleSolved(float scanParameter) => Sink.PlayUISuccess();

    /// <summary>
    /// Adaptador IUiCueSink que reenvía al <see cref="CabinAudioController.Instance"/> singleton.
    /// Si no hay controlador en escena, no hace nada (el minijuego sigue funcionando).
    /// </summary>
    public sealed class CabinAudioControllerSink : IUiCueSink
    {
        public void PlayUIClick() => CabinAudioController.Instance?.PlayUIClick();
        public void PlayUISuccess() => CabinAudioController.Instance?.PlayUISuccess();
        public void PlayUIError() => CabinAudioController.Instance?.PlayUIError();
        public void PlayUIReset() => CabinAudioController.Instance?.PlayUIReset();
    }
}