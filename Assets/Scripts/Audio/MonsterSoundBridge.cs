using UnityEngine;

/// <summary>
/// S5-10 — Puente entre el monstruo y el audio. Escucha <see cref="MonsterController.SoundEvent"/> y lo
/// enruta a <see cref="MonsterAudioGateway"/>, de modo que ninguna reacción conoce al controlador de
/// audio ni suena por su cuenta (Regla 1).
/// <para>
/// Es un componente y no una suscripción en tiempo de edición porque los delegados no se serializan:
/// el instalador añade este componente a la escena y la suscripción ocurre al arrancar.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class MonsterSoundBridge : MonoBehaviour
{
    [Tooltip("Monstruo a escuchar. Vacío: se busca en la escena al arrancar.")]
    [SerializeField] private MonsterController monster;

    /// <summary>Monstruo escuchado (inyectable para pruebas).</summary>
    public MonsterController Monster
    {
        get => monster;
        set
        {
            Unsubscribe();
            monster = value;
            Subscribe();
        }
    }

    private void OnEnable()
    {
        if (monster == null)
        {
            monster = FindFirstObjectByType<MonsterController>();
        }

        Subscribe();
    }

    private void OnDisable() => Unsubscribe();

    private void Subscribe()
    {
        if (monster == null)
        {
            return;
        }

        monster.SoundEvent -= OnMonsterSound;
        monster.SoundEvent += OnMonsterSound;
    }

    private void Unsubscribe()
    {
        if (monster != null)
        {
            monster.SoundEvent -= OnMonsterSound;
        }
    }

    private void OnMonsterSound(MonsterSoundEvent sound)
    {
        switch (sound)
        {
            case MonsterSoundEvent.Interact:
                MonsterAudioGateway.MonsterInteract();
                break;
            case MonsterSoundEvent.Impact:
                MonsterAudioGateway.MonsterImpact();
                break;
            case MonsterSoundEvent.Death:
                MonsterAudioGateway.MonsterDeath();
                break;
        }
    }
}