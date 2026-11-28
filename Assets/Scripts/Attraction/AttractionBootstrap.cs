using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Instala el contrato de Atracción y Reacción al cargar cada escena (S5-01), sin tocar la escena ni el
/// código de los sensores, el movimiento o el monstruo:
/// <list type="bullet">
/// <item>Un <see cref="AttractionSystem"/> (puerto <see cref="IEnemyReaction"/> definitivo).</item>
/// <item>En el vehículo, un <see cref="AttractionBody"/> con <c>Vehiculo.json</c> (máximo 30, Área circular
/// de 20 m: los mismos valores base que ya tenía) y un <see cref="VehicleAttractionGear"/>. Ese cuerpo es el
/// puerto <see cref="IEnvironmentAttention"/> definitivo.</item>
/// <item>En cada monstruo, un <see cref="InterestedBody"/>: así drena la Atracción de las Áreas que pisa y
/// lleva su Reacción individual por objeto.</item>
/// </list>
/// Corre en <c>sceneLoaded</c>, que llega después de <c>Awake</c>/<c>OnEnable</c> y antes de <c>Start</c>: cuando
/// <see cref="SensorEffectsManager"/> resuelve sus puertos en <c>Start</c>, los definitivos ya existen y
/// desplazan a los provisionales. Es idempotente: no duplica nada si se vuelve a ejecutar.
/// </summary>
public static class AttractionBootstrap
{
    /// <summary>Nombre del GameObject que lleva el <see cref="AttractionSystem"/>.</summary>
    public const string SystemObjectName = "AttractionSystem";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void HookSceneLoaded()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Install();
    }

    /// <summary>Instala el sistema, el vehículo y los Interesados que falten en la escena abierta.</summary>
    public static void Install()
    {
        InstallSystem();

        foreach (VehicleMovementController vehicle in Object.FindObjectsByType<VehicleMovementController>(FindObjectsSortMode.None))
        {
            InstallVehicle(vehicle.gameObject);
        }

        foreach (MonsterController monster in Object.FindObjectsByType<MonsterController>(FindObjectsSortMode.None))
        {
            InstallInterested(monster.gameObject);
        }
    }

    /// <summary>Devuelve el <see cref="AttractionSystem"/> de la escena, creándolo si no existe.</summary>
    public static AttractionSystem InstallSystem()
    {
        AttractionSystem system = Object.FindFirstObjectByType<AttractionSystem>();
        return system != null ? system : new GameObject(SystemObjectName).AddComponent<AttractionSystem>();
    }

    /// <summary>Convierte <paramref name="vehicle"/> en objeto con Atracción (si no lo es ya) con su máximo por Marcha.</summary>
    public static AttractionBody InstallVehicle(GameObject vehicle)
    {
        if (vehicle == null)
        {
            return null;
        }

        AttractionBody body = vehicle.GetComponent<AttractionBody>();
        if (body == null)
        {
            body = vehicle.AddComponent<AttractionBody>();
            body.ConfigId = AttractionConfig.VehicleId;
            body.Initialize(AttractionConfigLoader.LoadConfig(AttractionConfig.VehicleId));
        }

        if (vehicle.GetComponent<VehicleAttractionGear>() == null)
        {
            vehicle.AddComponent<VehicleAttractionGear>();
        }

        return body;
    }

    /// <summary>Convierte <paramref name="target"/> en Interesado (si no lo es ya).</summary>
    public static InterestedBody InstallInterested(GameObject target)
    {
        if (target == null)
        {
            return null;
        }

        InterestedBody interested = target.GetComponent<InterestedBody>();
        return interested != null ? interested : target.AddComponent<InterestedBody>();
    }
}
