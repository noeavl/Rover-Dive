using UnityEngine;

/// <summary>
/// Apaga el foco colgante por completo cuando el tanque de energía llega a 0 y lo vuelve a encender
/// cuando la manivela devuelve energía. Escucha <see cref="VehiclePowerController.ShutdownChanged"/> y
/// manda el estado a todos los <see cref="FlickeringLight"/> del cuerpo del foco. No decide el apagado:
/// solo lo refleja, igual que las pantallas preguntan por <see cref="VehiclePowerController.IsShutdown"/>.
/// </summary>
[DisallowMultipleComponent]
public class LampPower : MonoBehaviour
{
    [SerializeField] private VehiclePowerController power;

    private FlickeringLight[] lights;

    /// <summary>Conecta el foco al controlador de energía del vehículo (lo llama el creador del foco).</summary>
    public void Configure(VehiclePowerController controller)
    {
        Unsubscribe();
        power = controller;
        CacheLights();
        ResolvePower();
        Subscribe();
        Apply();
    }

    private void Awake()
    {
        CacheLights();
        ResolvePower();
        Subscribe();
    }

    private void Start()
    {
        // El primer Apply va en Start para que los FlickeringLight ya hayan capturado su intensidad
        // normal en sus propios Awake, aunque el vehículo arranque con el tanque vacío.
        CacheLights();
        Apply();
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }

    private void CacheLights()
    {
        lights = GetComponentsInChildren<FlickeringLight>(true);
    }

    private void ResolvePower()
    {
        if (power == null)
        {
            power = GetComponentInParent<VehiclePowerController>();
        }

        if (power == null)
        {
            power = FindFirstObjectByType<VehiclePowerController>();
        }
    }

    private void Subscribe()
    {
        if (power == null)
        {
            return;
        }

        power.ShutdownChanged -= HandleShutdownChanged;
        power.ShutdownChanged += HandleShutdownChanged;
    }

    private void Unsubscribe()
    {
        if (power != null)
        {
            power.ShutdownChanged -= HandleShutdownChanged;
        }
    }

    private void Apply()
    {
        bool shutdown = power != null && power.IsShutdown;
        if (lights == null)
        {
            return;
        }

        foreach (FlickeringLight light in lights)
        {
            if (light != null)
            {
                light.SetPowered(!shutdown);
            }
        }
    }

    private void HandleShutdownChanged(bool shutdown)
    {
        if (lights == null)
        {
            CacheLights();
        }

        foreach (FlickeringLight light in lights)
        {
            if (light != null)
            {
                light.SetPowered(!shutdown);
            }
        }
    }
}