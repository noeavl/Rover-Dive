using System;
using UnityEngine;

/// <summary>
/// Apagado y encendido del vehículo por energía (S4-02, GDD 16.8.1: «Si la Energía llega a cero (0),
/// se deshabilitan por completo todos los sensores y todas las maneras de moverse del vehículo,
/// quedando disponibles únicamente las acciones manuales para restaurar la energía y reiniciar el
/// oxígeno»).
///
/// Es el único componente que sabe que energía 0 significa apagado. Empuja el estado a los sistemas que
/// viven en su mismo GameObject (movimiento, sensores, efectos y audio) y los objetos lejanos o creados
/// en runtime lo consultan: la cámara recibe una bandera neutra y las pantallas preguntan por
/// <see cref="IsShutdown"/>. Ningún sistema existente aprende nada sobre energía.
///
/// La manivela y las palancas no aparecen por ningún lado a propósito: la manivela vive en su propio
/// GameObject y solo depende del arrastre que despacha la cámara, así que sigue girando sola mientras el
/// resto está muerto; las palancas de marchas y dirección también se pueden mover con el vehículo
/// apagado, pero no propulsan ni encienden el motor (decisión de PM sobre S4-02). Esas son las vías de
/// salida que exige la historia, y por eso el apagado nunca puede dejar la partida bloqueada.
/// </summary>
[DisallowMultipleComponent]
public class VehiclePowerController : MonoBehaviour
{
    [Header("Referencias (vacías = se resuelven en este GameObject)")]
    [Tooltip("Tanque de energía que decide el apagado.")]
    [SerializeField] private VehicleEnergyController energyController;

    [Tooltip("Movimiento del vehículo: se le suprime la propulsión durante el apagado.")]
    [SerializeField] private VehicleMovementController movementController;

    [Tooltip("Sensores del vehículo: dejan de funcionar durante el apagado.")]
    [SerializeField] private VehicleSensorController sensorController;

    [Tooltip("Gestor de efectos de los sensores: se le descartan los consumos en curso.")]
    [SerializeField] private SensorEffectsManager effectsManager;

    [Tooltip("Guardia de terreno: un vehículo destruido por caída no revive aunque vuelva la energía.")]
    [SerializeField] private VehicleTerrainGuard terrainGuard;

    [Tooltip("Cámara de la cabina: durante el apagado solo acepta las acciones manuales.")]
    [SerializeField] private CabinCameraLook cameraLook;

    [Header("Telemetría")]
    [SerializeField] private bool isShutdown;

    private bool stateApplied;

    /// <summary>True mientras el vehículo está apagado por falta de energía.</summary>
    public bool IsShutdown => isShutdown;

    /// <summary>Se emite en cada flanco del apagado: true al apagarse, false al volver la energía.</summary>
    public event Action<bool> ShutdownChanged;

    /// <summary>Tanque de energía que decide el apagado.</summary>
    public VehicleEnergyController EnergyController { get => energyController; set => energyController = value; }

    /// <summary>Movimiento del vehículo.</summary>
    public VehicleMovementController MovementController { get => movementController; set => movementController = value; }

    /// <summary>Sensores del vehículo.</summary>
    public VehicleSensorController SensorController { get => sensorController; set => sensorController = value; }

    /// <summary>Gestor de efectos de los sensores.</summary>
    public SensorEffectsManager EffectsManager { get => effectsManager; set => effectsManager = value; }

    /// <summary>Guardia de terreno del vehículo.</summary>
    public VehicleTerrainGuard TerrainGuard { get => terrainGuard; set => terrainGuard = value; }

    /// <summary>Cámara de la cabina.</summary>
    public CabinCameraLook CameraLook { get => cameraLook; set => cameraLook = value; }

    /// <summary>
    /// Umbral del apagado, en un solo sitio: el vehículo se apaga cuando el tanque llega a cero y
    /// revive en cuanto lo supera (GDD 16.8.1). Sin histéresis a propósito: la única vía de restauración
    /// acredita 74 unidades de golpe por vuelta completa de la manivela, muy por encima de lo que
    /// cualquier sistema puede gastar en un frame, así que el estado no puede oscilar. Si algún día
    /// aparece una fuente que devuelva cantidades minúsculas, aquí es donde hay que mirar.
    /// </summary>
    public static bool ResolveShutdown(float energy)
    {
        return energy <= 0f;
    }

    /// <summary>
    /// Un vehículo destruido por caer a un barranco ya no responde a nada: que vuelva la energía no lo
    /// resucita.
    /// </summary>
    public bool CanOperate => terrainGuard == null || !terrainGuard.IsDestroyed;

    /// <summary>
    /// Lee la energía del tanque y aplica el estado que corresponda. Es el punto de entrada único,
    /// idempotente, y el que llama <see cref="LateUpdate"/>. Devuelve el estado resultante.
    /// </summary>
    public bool Evaluate()
    {
        bool shutdown = energyController != null && ResolveShutdown(energyController.CurrentEnergy);
        ApplyState(shutdown);
        return isShutdown;
    }

    /// <summary>
    /// Aplica el apagado o el encendido. Idempotente: los efectos de flanco (cancelar escaneos, soltar
    /// el arrastre, cortar o arrancar el motor) ocurren una sola vez por transición, nunca por frame.
    ///
    /// El orden del apagado importa. Soltar el arrastre en curso va primero porque encajar la palanca
    /// en su muesca dispara <c>OnLeverChanged</c> y, con él, el audio de la marcha: si el motor se
    /// cortara antes, ese encaje volvería a arrancarlo sobre un vehículo muerto. Por eso cortar el
    /// motor es siempre lo último.
    /// </summary>
    public void ApplyState(bool shutdown)
    {
        if (stateApplied && shutdown == isShutdown)
        {
            return;
        }

        stateApplied = true;
        isShutdown = shutdown;

        if (shutdown)
        {
            // 1. Soltar lo que el jugador tuviera agarrado y sacarlo de cualquier pantalla.
            if (cameraLook != null)
            {
                cameraLook.CancelUnpoweredInteraction();
            }

            // 2. Suprimir propulsión y sensores.
            PushState(true);

            // 3. Nada de escaneos a medias ni consumos cobrándose solos.
            if (sensorController != null)
            {
                sensorController.CancelAllScans();
            }

            if (effectsManager != null)
            {
                effectsManager.ClearActiveConsumptions();
            }

            // 4. El motor calla de golpe: es la señal del apagado, sin interfaz nueva. El zumbido de cabina
            //    también es eléctrico y se apaga con él; el ambiente exterior sigue.
            if (CabinAudioController.Instance != null)
            {
                CabinAudioController.Instance.CutEngine();
                CabinAudioController.Instance.CutCabinLoop();
            }
        }
        else
        {
            PushState(false);

            // El motor vuelve con la marcha que el jugador había dejado puesta: mover las palancas durante
            // el apagado no propulsó nada, así que todo retoma con las reglas de siempre.
            if (CanOperate && CabinAudioController.Instance != null)
            {
                CabinAudioController.Instance.SetMarcha(movementController != null ? movementController.CurrentMarcha : Marcha.N);
                CabinAudioController.Instance.ResumeCabinLoop();
            }
        }

        ShutdownChanged?.Invoke(shutdown);
    }

    /// <summary>Resuelve las referencias que no se hayan fijado en el Inspector.</summary>
    public void ResolveDependencies()
    {
        if (energyController == null) energyController = GetComponent<VehicleEnergyController>();
        if (movementController == null) movementController = GetComponent<VehicleMovementController>();
        if (sensorController == null) sensorController = GetComponent<VehicleSensorController>();
        if (effectsManager == null) effectsManager = GetComponent<SensorEffectsManager>();
        if (terrainGuard == null) terrainGuard = GetComponent<VehicleTerrainGuard>();
        if (cameraLook == null) cameraLook = GetComponentInChildren<CabinCameraLook>(true);
    }

    /// <summary>
    /// Empuja las banderas de estado a los sistemas afectados. Son estado de ejecución, no datos de
    /// autoría: no se serializan en ningún lado, de modo que una escena guardada o un merge no pueden
    /// dejar el vehículo apagado al abrirla.
    /// </summary>
    private void PushState(bool shutdown)
    {
        bool powered = !shutdown && CanOperate;

        if (movementController != null)
        {
            movementController.PropulsionEnabled = powered;
        }

        if (sensorController != null)
        {
            sensorController.SensorsEnabled = powered;
        }

        if (cameraLook != null)
        {
            cameraLook.ManualActionsOnly = shutdown;
        }
    }

    private void Awake()
    {
        ResolveDependencies();
    }

    /// <summary>
    /// Fija el estado inicial sin efectos de flanco: al cargar la escena no hay nada que cancelar y el
    /// motor no debe arrancar desde aquí solo porque la palanca venga serializada en una marcha.
    /// </summary>
    private void Start()
    {
        ResolveDependencies();

        isShutdown = energyController != null && ResolveShutdown(energyController.CurrentEnergy);
        stateApplied = true;
        PushState(isShutdown);

        // Si el nivel arranca con el tanque vacío, el zumbido de cabina no debe quedar sonando aunque
        // el AudioManager haya empezado antes que este controlador.
        if (isShutdown && CabinAudioController.Instance != null)
        {
            CabinAudioController.Instance.CutCabinLoop();
        }
    }

    /// <summary>
    /// Se consulta en <c>LateUpdate</c>, después de todos los <c>Update</c> del frame, para ver la
    /// energía ya definitiva: la mutan el consumo por marcha, el consumo de los sensores y la
    /// restauración de la manivela, cada uno en su propio <c>Update</c> y sin orden garantizado entre
    /// ellos. Consultarla aquí evita depender de ese orden y evita reentrar en el bucle de consumos
    /// de <see cref="SensorEffectsManager"/> mientras se está recorriendo.
    /// </summary>
    private void LateUpdate()
    {
        Evaluate();
    }
}
