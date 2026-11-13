using UnityEngine;

/// <summary>
/// Dial analógico del tanque de energía (S3-11).
/// Solo LEE la energía de <see cref="VehicleEnergyController"/> y gira la aguja entre la marca
/// de vacío y la de lleno; nunca modifica valores ni tasas de consumo.
/// El giro se suaviza para que cualquier cambio (drenaje o recarga) se perciba continuo.
/// </summary>
public class EnergyGaugeDial : MonoBehaviour
{
    [Header("Referencias")]
    [Tooltip("Fuente de la energía actual. Si se deja vacío se busca en los padres al iniciar.")]
    [SerializeField] private VehicleEnergyController energyController;

    [Tooltip("Pivote de la aguja. En reposo apunta hacia +Y local del dial y gira sobre su eje Z.")]
    [SerializeField] private Transform needle;

    [Header("Recorrido")]
    [Tooltip("Ángulo de la aguja con el tanque vacío, en grados horarios desde la vertical (visto de frente).")]
    [SerializeField] private float emptyAngle = -110f;

    [Tooltip("Ángulo de la aguja con el tanque lleno, en grados horarios desde la vertical (visto de frente).")]
    [SerializeField] private float fullAngle = 110f;

    [Header("Suavizado")]
    [Tooltip("Tiempo aproximado (s) que tarda la aguja en alcanzar un nuevo nivel.")]
    [SerializeField] private float smoothTime = 0.5f;

    private float displayedFill;
    private float fillVelocity;

    /// <summary>Nivel mostrado actualmente por la aguja (0 = vacío, 1 = lleno).</summary>
    public float DisplayedFill => displayedFill;

    public VehicleEnergyController EnergyController => energyController;
    public Transform Needle => needle;
    public float EmptyAngle => emptyAngle;
    public float FullAngle => fullAngle;

    /// <summary>Fracción de llenado: 0 con energía 0, 1 con la capacidad o más.</summary>
    public static float FillFraction(float energy, float capacity)
    {
        if (capacity <= 0f)
            return 0f;
        return Mathf.Clamp01(energy / capacity);
    }

    public void Configure(VehicleEnergyController controller, Transform needleTransform)
    {
        energyController = controller;
        needle = needleTransform;
    }

    /// <summary>Coloca la aguja directamente en el nivel actual, sin transición.</summary>
    public void SnapToCurrentEnergy()
    {
        displayedFill = TargetFill();
        fillVelocity = 0f;
        ApplyNeedle();
    }

    /// <summary>Acerca la aguja al nivel actual de forma continua.</summary>
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f)
            return;

        displayedFill = Mathf.Clamp01(
            Mathf.SmoothDamp(displayedFill, TargetFill(), ref fillVelocity, smoothTime, Mathf.Infinity, deltaTime));
        ApplyNeedle();
    }

    private float TargetFill()
    {
        if (energyController == null)
            return displayedFill;

        VehicleEnergySettings settings = energyController.Settings;
        float capacity = settings != null ? settings.InitialEnergy : 1000f;
        return FillFraction(energyController.CurrentEnergy, capacity);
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
        if (energyController == null)
            energyController = GetComponentInParent<VehicleEnergyController>();
        SnapToCurrentEnergy();
    }

    private void Update()
    {
        Tick(Time.deltaTime);
    }
}
