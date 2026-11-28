using UnityEngine;

/// <summary>
/// S5-10 — Punto único de disparo de los sonidos del monstruo y de la roca.
/// <para>
/// El monstruo (S5-03/S5-04) y la roca (S5-06) no llaman a <see cref="CabinAudioController"/>
/// directamente: pasan por aquí. Es la decisión de producto de la HU —todos los sonidos de monstruo y
/// roca se disparan desde un solo lugar— y evita que dos HUs enganchen el mismo evento por su cuenta.
/// </para>
/// <para>
/// Si no hay <see cref="CabinAudioController"/> en la escena (nivel tutorial, escena de pruebas) no hace
/// nada y no lanza: el juego sigue funcionando sin audio.
/// </para>
/// </summary>
public static class MonsterAudioGateway
{
    /// <summary>Disparos que llegaron a un controlador de audio. Telemetría para las pruebas.</summary>
    public static int PlayCount { get; private set; }

    /// <summary>El monstruo se detiene junto al vehículo (Reacción 2).</summary>
    public static void MonsterInteract()
    {
        CabinAudioController audio = CabinAudioController.Instance;
        if (audio == null)
        {
            return;
        }

        audio.PlayMonsterInteract();
        PlayCount++;
    }

    /// <summary>El monstruo abolla la cabina (Reacción 4).</summary>
    public static void MonsterImpact()
    {
        CabinAudioController audio = CabinAudioController.Instance;
        if (audio == null)
        {
            return;
        }

        audio.PlayMonsterImpact();
        PlayCount++;
    }

    /// <summary>El monstruo destruye el vehículo (Reacción 5).</summary>
    public static void MonsterDeath()
    {
        CabinAudioController audio = CabinAudioController.Instance;
        if (audio == null)
        {
            return;
        }

        audio.PlayMonsterDeath();
        PlayCount++;
    }

    /// <summary>La roca se desactiva al destruir sus frutos (Acción 2).</summary>
    public static void RockBreak()
    {
        CabinAudioController audio = CabinAudioController.Instance;
        if (audio == null)
        {
            return;
        }

        audio.PlayRockBreak();
        PlayCount++;
    }

    /// <summary>Pone el contador de telemetría a cero (solo pruebas).</summary>
    public static void ResetPlayCount() => PlayCount = 0;
}