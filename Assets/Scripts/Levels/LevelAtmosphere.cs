using UnityEngine;

/// <summary>
/// Atmósfera de «hay algo afuera» (S4-06, GDD «Contenido») con lo que ya existe: reutiliza el loop de
/// ambiente como una presencia lejana. De vez en cuando el loop, más grave y en 3D, crece desde un punto
/// fuera de la cabina, se desplaza despacio y se apaga. Nunca se acerca a menos de
/// <see cref="MinDistance"/> metros, no sigue al vehículo y no corresponde a nada real: es ambiente, no una
/// señal clara ni un enemigo. Los loops base de cabina y ambiente siguen en <see cref="CabinAudioController"/>.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class LevelAtmosphere : MonoBehaviour
{
    [Tooltip("Loop existente que se usa para la presencia (Assets/Audio/Ambient).")]
    [SerializeField] private AudioClip presenceLoop;

    [Tooltip("Distancia mínima (m) de la presencia al vehículo.")]
    [SerializeField, Min(10f)] private float minDistance = 45f;

    [Tooltip("Distancia máxima (m) de la presencia al vehículo.")]
    [SerializeField, Min(10f)] private float maxDistance = 90f;

    [Tooltip("Pausa mínima y máxima (s) entre presencias.")]
    [SerializeField] private Vector2 pauseRange = new Vector2(25f, 55f);

    [Tooltip("Duración (s) de una presencia completa: crecer, sostener y apagarse.")]
    [SerializeField, Min(1f)] private float presenceDuration = 16f;

    [Tooltip("Volumen máximo de la presencia (bajo: debe intuirse, no oírse con claridad).")]
    [SerializeField, Range(0f, 1f)] private float peakVolume = 0.3f;

    [Tooltip("Tono de la presencia (más grave que el ambiente base).")]
    [SerializeField, Range(0.3f, 1.5f)] private float pitch = 0.65f;

    [Tooltip("Velocidad (m/s) a la que la presencia deriva lateralmente.")]
    [SerializeField, Min(0f)] private float driftSpeed = 2f;

    private AudioSource source;
    private Transform vehicle;
    private float timer;
    private float nextPresenceAt;
    private float presenceStartedAt = -1f;
    private Vector3 driftDirection;

    public float MinDistance => minDistance;

    public float MaxDistance => maxDistance;

    public float PeakVolume => peakVolume;

    public AudioClip PresenceLoop => presenceLoop;

    /// <summary>Configura la atmósfera (lo usa el constructor del prefab).</summary>
    public void Configure(AudioClip clip)
    {
        presenceLoop = clip;
    }

    /// <summary>
    /// Punto de la presencia alrededor de <paramref name="center"/>: <paramref name="angle01"/> elige la
    /// dirección y <paramref name="distance01"/> la distancia entre el mínimo y el máximo.
    /// </summary>
    public Vector3 PresencePosition(Vector3 center, float angle01, float distance01)
    {
        float angle = Mathf.Repeat(angle01, 1f) * Mathf.PI * 2f;
        float distance = Mathf.Lerp(minDistance, Mathf.Max(minDistance, maxDistance), Mathf.Clamp01(distance01));
        return center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * distance + Vector3.up * 2f;
    }

    /// <summary>Volumen de la presencia en el instante <paramref name="t"/> (s) desde que empezó.</summary>
    public float PresenceVolume(float t)
    {
        if (t < 0f || t > presenceDuration)
        {
            return 0f;
        }

        float rise = presenceDuration * 0.35f;
        float fall = presenceDuration * 0.45f;
        float shape = t < rise
            ? t / rise
            : t > presenceDuration - fall
                ? (presenceDuration - t) / fall
                : 1f;
        return peakVolume * Mathf.SmoothStep(0f, 1f, shape);
    }

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = minDistance * 0.5f;
        source.maxDistance = maxDistance * 2f;
        source.dopplerLevel = 0f;
        source.pitch = pitch;
        source.volume = 0f;
        source.clip = presenceLoop;
    }

    private void Start()
    {
        VehicleMovementController movement = FindFirstObjectByType<VehicleMovementController>();
        vehicle = movement != null ? movement.transform : null;
        nextPresenceAt = Random.Range(pauseRange.x * 0.4f, pauseRange.x);
    }

    private void Update()
    {
        if (source == null || source.clip == null || vehicle == null)
        {
            return;
        }

        timer += Time.deltaTime;
        if (presenceStartedAt < 0f)
        {
            if (timer >= nextPresenceAt)
            {
                BeginPresence();
            }

            return;
        }

        float t = timer - presenceStartedAt;
        transform.position += driftDirection * (driftSpeed * Time.deltaTime);

        // Si el vehículo se acerca a la presencia, se aleja: nunca se vuelve una fuente clara.
        Vector3 away = transform.position - vehicle.position;
        away.y = 0f;
        if (away.magnitude < minDistance)
        {
            transform.position = vehicle.position + away.normalized * minDistance + Vector3.up * 2f;
        }

        source.volume = PresenceVolume(t);
        if (t > presenceDuration)
        {
            source.Stop();
            source.volume = 0f;
            presenceStartedAt = -1f;
            nextPresenceAt = timer + Random.Range(pauseRange.x, pauseRange.y);
        }
    }

    private void BeginPresence()
    {
        presenceStartedAt = timer;
        transform.position = PresencePosition(vehicle.position, Random.value, Random.value);
        Vector3 radial = transform.position - vehicle.position;
        radial.y = 0f;
        driftDirection = Vector3.Cross(Vector3.up, radial.normalized) * (Random.value < 0.5f ? -1f : 1f);
        source.time = Random.Range(0f, Mathf.Max(0f, source.clip.length - 0.1f));
        source.Play();
    }
}
