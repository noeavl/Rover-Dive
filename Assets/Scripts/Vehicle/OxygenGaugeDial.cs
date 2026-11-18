using UnityEngine;

/// <summary>
/// Dial analógico del tanque de oxígeno (S4-04). Misma convención visual que <see cref="EnergyGaugeDial"/>:
/// aguja que gira entre la marca de vacío y la de lleno, sin pantallas ni números.
/// Solo MUESTRA: no lee ni modifica ningún valor del juego. Mientras no exista el oxígeno real (S4-03)
/// se empuja con un valor provisional de prueba que sube y baja de forma continua; el vínculo al valor
/// real se hará después llamando a <see cref="SetLevel"/> y desactivando <see cref="UseProvisionalTestLevel"/>.
/// </summary>
public class OxygenGaugeDial : MonoBehaviour
{
    [Header("Referencias")]
    [Tooltip("Pivote de la aguja. En reposo apunta hacia +Y local del dial y gira sobre su eje Z.")]
    [SerializeField] private Transform needle;

    [Header("Recorrido")]
    [SerializeField] private float emptyAngle = -110f;
    [SerializeField] private float fullAngle = 110f;

    [Header("Suavizado")]
    [Tooltip("Tiempo aproximado (s) que tarda la aguja en alcanzar un nuevo nivel.")]
    [SerializeField] private float smoothTime = 0.5f;

    [Header("Valor provisional de prueba")]
    [Tooltip("Mientras sea true la aguja sube y baja sola. Apagar al enlazar el oxígeno real (S4-03).")]
    [SerializeField] private bool useProvisionalTestLevel = true;

    [Tooltip("Segundos de un ciclo completo lleno → vacío → lleno del valor de prueba.")]
    [SerializeField] private float testPeriod = 24f;

    private float targetFill = 1f;
    private float displayedFill = 1f;
    private float fillVelocity;
    private float testClock;

    public Transform Needle => needle;
    public float EmptyAngle => emptyAngle;
    public float FullAngle => fullAngle;
    public float DisplayedFill => displayedFill;
    public float TargetFill => targetFill;

    public bool UseProvisionalTestLevel
    {
        get => useProvisionalTestLevel;
        set => useProvisionalTestLevel = value;
    }

    /// <summary>Nivel provisional (0 = vacío, 1 = lleno) tras <paramref name="seconds"/> de prueba: coseno suave, continuo.</summary>
    public static float ProvisionalLevel(float seconds, float period)
    {
        if (period <= 0f)
            return 1f;
        return 0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * seconds / period);
    }

    public void Configure(Transform needleTransform)
    {
        needle = needleTransform;
    }

    /// <summary>Fija el nivel objetivo (0 vacío, 1 lleno). Punto de enganche para S4-03.</summary>
    public void SetLevel(float fill)
    {
        targetFill = Mathf.Clamp01(fill);
    }

    /// <summary>Coloca la aguja directamente en el nivel objetivo, sin transición.</summary>
    public void SnapToTarget()
    {
        displayedFill = targetFill;
        fillVelocity = 0f;
        ApplyNeedle();
    }

    /// <summary>Acerca la aguja al nivel objetivo de forma continua.</summary>
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f)
            return;

        if (useProvisionalTestLevel)
        {
            testClock += deltaTime;
            targetFill = ProvisionalLevel(testClock, testPeriod);
        }

        displayedFill = Mathf.Clamp01(
            Mathf.SmoothDamp(displayedFill, targetFill, ref fillVelocity, smoothTime, Mathf.Infinity, deltaTime));
        ApplyNeedle();
    }

    private void ApplyNeedle()
    {
        if (needle == null)
            return;

        // Rotación Z positiva es antihoraria vista de frente; el recorrido se define en sentido horario.
        float angle = Mathf.Lerp(emptyAngle, fullAngle, displayedFill);
        needle.localRotation = Quaternion.Euler(0f, 0f, -angle);
    }

    private void Start()
    {
        if (useProvisionalTestLevel)
            targetFill = ProvisionalLevel(testClock, testPeriod);
        SnapToTarget();
    }

    private void Update()
    {
        Tick(Time.deltaTime);
    }
}
