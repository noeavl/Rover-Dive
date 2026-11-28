using UnityEngine;

/// <summary>
/// S6-04 — El chirrido del sillón al girar la vista. Lee el yaw real de la cámara
/// (<see cref="CabinCameraLook.ViewYaw"/>) y dispara un chirrido cuando la vista empieza a girar; nunca
/// por temporizador (Regla 1) y nunca en bucle. No toca el giro ni sus límites (Regla 4).
/// <para>
/// La señal no es el yaw sino su <b>velocidad</b> (grados por segundo), con histéresis: arranca a 8 °/s y
/// suelta a 3 °/s. Un roce de mouse mientras se apunta a un mando queda por debajo; un barrido de la vista
/// o el giro de 90° entre paredes quedan muy por encima. La amortiguación de la cámara estira el final del
/// giro, así que el chirrido se apaga con el último movimiento del sillón, no con el último del mouse.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class ChairSqueakAudio : MonoBehaviour
{
    [Tooltip("Cámara a escuchar. Vacío: se busca en el mismo GameObject.")]
    [SerializeField] private CabinCameraLook look;

    [Header("Disparo")]
    [Tooltip("Velocidad (grados/s) a la que la vista empieza a girar de verdad. Medido: un roce de 1° en 0.3 s pica 3.3 °/s.")]
    [SerializeField, Min(0.1f)] private float startDegreesPerSecond = 8f;

    [Tooltip("Por debajo de esta velocidad el giro se da por terminado y el chirrido se corta.")]
    [SerializeField, Min(0f)] private float releaseDegreesPerSecond = 3f;

    [Tooltip("Segundos de reposo real antes de que un giro nuevo cuente como otro episodio.")]
    [SerializeField, Min(0f)] private float rearmSeconds = 0.15f;

    [Header("Corte")]
    [Tooltip("Fundido de salida (s) al detenerse la vista: sin él, cortar en mitad de la señal deja un clic.")]
    [SerializeField, Min(0f)] private float stopFadeSeconds = 0.08f;

    private float previousYaw, quiet;
    private bool initialized, armed, playing;

    /// <summary>Cuántos chirridos ha disparado el giro (lectura para pruebas y calibración).</summary>
    public int SqueaksFired { get; private set; }

    /// <summary>Cuántas veces se cortó el chirrido al detenerse la vista.</summary>
    public int SqueaksStopped { get; private set; }

    /// <summary>Yaw inyectable en pruebas. Vacío: lee <see cref="CabinCameraLook.ViewYaw"/>.</summary>
    public System.Func<float> YawSource { get; set; }

    /// <summary>Suspensión inyectable en pruebas. Vacía: pantalla de sensor o modo no-clip.</summary>
    public System.Func<bool> SuspendedSource { get; set; }

    /// <summary>Vincula la cámara (lo usa el instalador y las pruebas).</summary>
    public void Configure(CabinCameraLook target) => look = target;

    private void Awake()
    {
        if (look == null)
        {
            look = GetComponent<CabinCameraLook>();
        }
    }

    private void Update() => Tick(Time.deltaTime);

    /// <summary>
    /// Un paso del detector. Lo llama <see cref="Update"/>; las pruebas de edición lo invocan a mano.
    /// </summary>
    public void Tick(float dt)
    {
        if (dt <= 0f)
        {
            return;
        }

        // Con la vista en una pantalla o en no-clip el yaw no lo mueve el sillón: se re-ancla al volver,
        // para que el salto de pose no se lea como un giro.
        if (IsSuspended())
        {
            playing = false;
            armed = false;
            initialized = false;
            quiet = 0f;
            return;
        }

        float yaw = CurrentYaw();
        if (!initialized)
        {
            initialized = true;
            armed = true;
            previousYaw = yaw;
            return;
        }

        float speed = Mathf.Abs(Mathf.DeltaAngle(previousYaw, yaw)) / dt;
        previousYaw = yaw;

        if (armed && !playing && speed > startDegreesPerSecond)
        {
            armed = false;
            playing = true;
            quiet = 0f;
            SqueaksFired++;

            CabinAudioController audio = CabinAudioController.Instance;
            if (audio != null)
            {
                audio.PlayChairSqueak();
            }
        }
        else if (playing && speed < releaseDegreesPerSecond)
        {
            playing = false;
            quiet = 0f;
            SqueaksStopped++;

            CabinAudioController audio = CabinAudioController.Instance;
            if (audio != null)
            {
                audio.StopChairSqueak(stopFadeSeconds);
            }
        }

        // El rearme se cuenta desde que la vista se detuvo, no desde que el clip terminó: dos toques
        // encadenados son un solo episodio de giro.
        if (!playing && speed <= releaseDegreesPerSecond)
        {
            quiet += dt;
            if (quiet >= rearmSeconds)
            {
                armed = true;
            }
        }
        else
        {
            quiet = 0f;
        }
    }

    private float CurrentYaw()
    {
        if (YawSource != null)
        {
            return YawSource();
        }

        return look != null ? look.ViewYaw : 0f;
    }

    private bool IsSuspended()
    {
        if (SuspendedSource != null)
        {
            return SuspendedSource();
        }

        return look != null && (look.IsNavigationSuspended || look.NoClipActive);
    }
}