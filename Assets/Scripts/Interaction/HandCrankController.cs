using System;
using UnityEngine;

/// <summary>
/// Manivela giratoria del panel trasero (S4-01). Traduce el giro de la rueda en restauración de energía:
/// cada giro completo del eje en sentido antihorario acredita las unidades configuradas (GDD 16.8.1: 74).
///
/// Reparto de responsabilidades, igual que en la palanca de dirección: la geometría del arrastre vive en
/// <see cref="CabinInteractable"/> (modo manivela), el clic y la suspensión de la cámara en CabinCameraLook,
/// y aquí solo la regla de negocio y el sonido.
///
/// La manivela únicamente suma energía: no cambia tasas de consumo, marchas ni efectos de los sensores.
/// </summary>
[RequireComponent(typeof(CabinInteractable))]
public class HandCrankController : MonoBehaviour
{
    /// <summary>Grados de giro del eje que forman un trayecto completo (una vuelta de la manivela).</summary>
    public const float DegreesPerTurn = 360f;

    [Tooltip("Interactuable de la manivela, configurado en modo giro.")]
    [SerializeField] private CabinInteractable crank;

    [Tooltip("Tanque de energía que recibe la restauración. Si queda vacío se resuelve en la escena.")]
    [SerializeField] private VehicleEnergyController energy;

    [Tooltip("Fuente del sonido eléctrico que suena mientras se restaura energía.")]
    [SerializeField] private AudioSource electricLoop;

    [Header("Telemetría")]
    [SerializeField] private float pendingDegrees;
    [SerializeField] private int completedTurns;
    [SerializeField] private float totalRestored;

    private VehicleStorageConfig config;
    private bool isTurning;
    private bool subscribed;

    /// <summary>Progreso acumulado hacia la siguiente vuelta (grados, 0 a 360).</summary>
    public float PendingDegrees => pendingDegrees;

    /// <summary>Vueltas completas acreditadas desde el inicio de la partida.</summary>
    public int CompletedTurns => completedTurns;

    /// <summary>Energía total realmente restaurada por la manivela.</summary>
    public float TotalRestored => totalRestored;

    /// <summary>True mientras el jugador está recorriendo el trayecto en este frame.</summary>
    public bool IsTurning => isTurning;

    /// <summary>
    /// Parámetros de almacenamiento. Se cargan del JSON externo si nadie los inyecta antes,
    /// de modo que los tests puedan fijarlos sin tocar StreamingAssets (como hace SensorBase).
    /// </summary>
    public VehicleStorageConfig Config
    {
        get => config ??= VehicleStorageConfigLoader.LoadConfig();
        set => config = value;
    }

    /// <summary>Tanque de energía que recibe la restauración.</summary>
    public VehicleEnergyController Energy
    {
        get => energy;
        set => energy = value;
    }

    /// <summary>Interactuable de la manivela; al asignarlo se re-suscribe al giro.</summary>
    public CabinInteractable Crank
    {
        get => crank;
        set
        {
            Unsubscribe();
            crank = value;
            Subscribe();
        }
    }

    /// <summary>Fuente del sonido eléctrico de restauración.</summary>
    public AudioSource ElectricLoop
    {
        get => electricLoop;
        set => electricLoop = value;
    }

    /// <summary>
    /// El sonido eléctrico suena mientras se gira para restaurar y cesa en cuanto el tanque se llena,
    /// aunque el jugador siga girando (GDD 16.8.1).
    /// </summary>
    public bool ShouldPlaySound => isTurning && energy != null && !energy.IsFull;

    /// <summary>Cableado por código para el generador del prefab.</summary>
    public void ConfigureCrank(CabinInteractable interactable, AudioSource loopSource)
    {
        Crank = interactable;
        electricLoop = loopSource;
    }

    private void Awake()
    {
        if (crank == null)
            crank = GetComponent<CabinInteractable>();

        if (energy == null)
            energy = FindFirstObjectByType<VehicleEnergyController>();

        if (electricLoop == null)
            electricLoop = GetComponentInChildren<AudioSource>();
    }

    private void OnEnable()
    {
        Subscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();
        isTurning = false;
        ApplyAudio();
    }

    private void Subscribe()
    {
        if (subscribed || crank == null)
            return;

        crank.OnCrankRotated += HandleCrankRotated;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed || crank == null)
            return;

        crank.OnCrankRotated -= HandleCrankRotated;
        subscribed = false;
    }

    private void HandleCrankRotated(float degrees)
    {
        RegisterRotation(degrees);
    }

    /// <summary>
    /// Acumula los grados girados y acredita una tanda de energía por cada trayecto completo.
    /// El sentido horario (grados negativos) descuenta progreso pero nunca penaliza energía ni baja de 0;
    /// soltar el botón a mitad de giro no acredita nada y tampoco pierde lo avanzado.
    /// </summary>
    /// <returns>Energía realmente restaurada en esta llamada.</returns>
    public float RegisterRotation(float degrees)
    {
        if (Mathf.Approximately(degrees, 0f))
            return 0f;

        isTurning = true;

        pendingDegrees = Mathf.Max(0f, pendingDegrees + degrees);

        float restoredNow = 0f;
        while (pendingDegrees >= DegreesPerTurn)
        {
            pendingDegrees -= DegreesPerTurn;
            completedTurns++;

            // Con el tanque lleno RestoreEnergy devuelve 0: la vuelta no tiene ningún otro efecto.
            float restored = energy != null ? energy.RestoreEnergy(Config.energyPerTurn) : 0f;
            restoredNow += restored;
            totalRestored += restored;
        }

        ApplyAudio();
        return restoredNow;
    }

    private void LateUpdate()
    {
        // El giro se declara frame a frame: si este frame no llegó rotación, el jugador soltó o se detuvo.
        ApplyAudio();
        isTurning = false;
    }

    private void ApplyAudio()
    {
        if (electricLoop == null)
            return;

        bool shouldPlay = ShouldPlaySound;
        if (shouldPlay && !electricLoop.isPlaying)
        {
            electricLoop.loop = true;
            electricLoop.Play();
        }
        else if (!shouldPlay && electricLoop.isPlaying)
        {
            electricLoop.Stop();
        }
    }
}
