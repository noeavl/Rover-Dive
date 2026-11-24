using UnityEngine;

/// <summary>
/// Hace que una luz parpadee de vez en cuando, como si el foco no funcionara bien.
/// La mayoría de las veces es un parpadeo sutil; muy ocasionalmente la luz se apaga
/// por completo medio segundo y vuelve.
/// </summary>
[RequireComponent(typeof(Light))]
public class FlickeringLight : MonoBehaviour
{
    [Tooltip("Intensidad normal de la luz.")]
    [SerializeField] private float normalIntensity = 3f;

    [Tooltip("Intensidad mínima durante el parpadeo sutil.")]
    [SerializeField] private float flickerIntensity = 0.2f;

    [Tooltip("Intervalo mínimo entre parpadeos (segundos).")]
    [SerializeField] private float minInterval = 4f;

    [Tooltip("Intervalo máximo entre parpadeos (segundos).")]
    [SerializeField] private float maxInterval = 12f;

    [Tooltip("Duración del parpadeo sutil (segundos).")]
    [SerializeField] private float flickerDuration = 0.15f;

    [Tooltip("Probabilidad de que un parpadeo sea un apagón completo (0–1).")]
    [Range(0f, 1f)] [SerializeField] private float blackoutChance = 0.08f;

    [Tooltip("Duración del apagón completo (segundos).")]
    [SerializeField] private float blackoutDuration = 0.5f;

    private Light targetLight;
    private float nextFlickerTime;
    private float effectEnd;
    private bool isFlickering;
    private bool isBlackout;

    private void Awake()
    {
        targetLight = GetComponent<Light>();
        normalIntensity = targetLight.intensity;
        ScheduleNext();
    }

    private void Update()
    {
        if (Time.time >= nextFlickerTime && !isFlickering)
        {
            isFlickering = true;
            isBlackout = Random.value < blackoutChance;
            effectEnd = Time.time + (isBlackout ? blackoutDuration : flickerDuration);
        }

        if (isFlickering)
        {
            if (isBlackout)
            {
                // Apagón total: la luz se apaga por completo.
                targetLight.intensity = 0f;
            }
            else
            {
                // Parpadeo sutil: alterna entre normal y mínima.
                float t = effectEnd - Time.time;
                bool on = Mathf.Repeat(t, 0.04f) > 0.02f;
                targetLight.intensity = on ? normalIntensity : flickerIntensity;
            }

            if (Time.time >= effectEnd)
            {
                isFlickering = false;
                isBlackout = false;
                targetLight.intensity = normalIntensity;
                ScheduleNext();
            }
        }
    }

    private void ScheduleNext()
    {
        nextFlickerTime = Time.time + Random.Range(minInterval, maxInterval);
    }
}