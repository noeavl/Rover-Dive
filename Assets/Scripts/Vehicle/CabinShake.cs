using UnityEngine;

/// <summary>
/// Sacudida física del interior de la cabina (S5-04, Escenario 7). Va en la raíz de la cabina
/// (<c>PlayerSeat</c>), no en la cámara, por dos razones:
/// <list type="bullet">
/// <item><b>La cámara ya tiene dueño.</b> <see cref="CabinCameraLook"/> escribe su propio
/// <c>transform.localPosition</c> al enfocar una pantalla y al volver a casa. Durante la Reacción 4 el
/// jugador sigue conduciendo, así que la cámara no se puede desactivar como hace
/// <see cref="VehicleTerrainGuard"/> al destruir el vehículo.</item>
/// <item><b>El GDD pide más que la cámara.</b> «Sacudiendo físicamente el interior de la cabina»
/// (GDD 16.6): moviendo el asiento se mueven a la vez la cámara y todo lo que cuelga de ella —paredes,
/// consolas, pantallas y tanques—, que es justo lo que el jugador debe sentir.</item>
/// </list>
/// <para>
/// Todo el tiempo pasa por <see cref="Tick"/> y todo el azar por <see cref="Random01"/>, igual que
/// <see cref="MonsterController"/>: las pruebas EditMode avanzan la sacudida con el delta que quieran y
/// comprueban que al terminar la pose de reposo vuelve exacta.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class CabinShake : MonoBehaviour
{
    /// <summary>Duración (s) por defecto del golpe de la Reacción 4.</summary>
    public const float DefaultDurationSeconds = 0.9f;

    /// <summary>Amplitud (m) por defecto del golpe de la Reacción 4.</summary>
    public const float DefaultMagnitudeMeters = 0.12f;

    /// <summary>Grados de balanceo por cada metro de amplitud.</summary>
    public const float DegreesPerMeter = 12f;

    [Header("Telemetría (solo lectura)")]
    [SerializeField] private float secondsRemaining;
    [SerializeField] private float totalSeconds;
    [SerializeField] private float magnitude;

    private bool resting;
    private Vector3 restPosition;
    private Quaternion restRotation;

    /// <summary>True mientras la cabina se está sacudiendo.</summary>
    public bool IsShaking => secondsRemaining > 0f;

    /// <summary>Segundos que le quedan a la sacudida en curso.</summary>
    public float SecondsRemaining => secondsRemaining;

    /// <summary>
    /// Fuente de azar (0–1). Inyectable para que las pruebas sean deterministas; en el juego es
    /// <see cref="UnityEngine.Random.value"/>.
    /// </summary>
    public System.Func<float> Random01 { get; set; } = () => UnityEngine.Random.value;

    private void LateUpdate()
    {
        Tick(Time.deltaTime);
    }

    private void OnDisable()
    {
        RestorePose();
    }

    /// <summary>
    /// Empieza una sacudida de <paramref name="duration"/> segundos y <paramref name="magnitude"/> metros
    /// de amplitud inicial. Una sacudida nueva reemplaza a la que hubiera en curso sin acumular
    /// desplazamiento: la pose de reposo se captura una sola vez, al empezar la primera.
    /// </summary>
    public void Shake(float duration, float shakeMagnitude)
    {
        if (duration <= 0f || shakeMagnitude <= 0f)
        {
            return;
        }

        CaptureRestPose();
        totalSeconds = duration;
        secondsRemaining = duration;
        magnitude = shakeMagnitude;
    }

    /// <summary>Sacudida con los valores por defecto del golpe de la Reacción 4.</summary>
    public void Shake()
    {
        Shake(DefaultDurationSeconds, DefaultMagnitudeMeters);
    }

    /// <summary>
    /// Avanza la sacudida <paramref name="deltaTime"/> segundos. La amplitud decae linealmente hasta cero y,
    /// al agotarse, la pose de reposo se restituye exacta (ni deriva ni resto acumulado).
    /// </summary>
    public void Tick(float deltaTime)
    {
        if (secondsRemaining <= 0f || deltaTime <= 0f)
        {
            return;
        }

        secondsRemaining -= deltaTime;
        if (secondsRemaining <= 0f)
        {
            secondsRemaining = 0f;
            RestorePose();
            return;
        }

        float strength = magnitude * Mathf.Clamp01(secondsRemaining / Mathf.Max(totalSeconds, 1e-4f));
        Vector3 offset = new Vector3(Signed(), Signed(), Signed()) * strength;
        transform.localPosition = restPosition + offset;
        transform.localRotation = restRotation * Quaternion.Euler(
            Signed() * strength * DegreesPerMeter,
            Signed() * strength * DegreesPerMeter,
            Signed() * strength * DegreesPerMeter);
    }

    /// <summary>Corta la sacudida en curso y devuelve la cabina a su pose de reposo.</summary>
    public void StopShake()
    {
        secondsRemaining = 0f;
        RestorePose();
    }

    private void CaptureRestPose()
    {
        if (resting)
        {
            return;
        }

        resting = true;
        restPosition = transform.localPosition;
        restRotation = transform.localRotation;
    }

    private void RestorePose()
    {
        if (!resting)
        {
            return;
        }

        transform.localPosition = restPosition;
        transform.localRotation = restRotation;
        resting = false;
    }

    /// <summary>Una tirada de azar llevada al rango [-1, 1].</summary>
    private float Signed()
    {
        return Mathf.Clamp01(Random01()) * 2f - 1f;
    }
}
