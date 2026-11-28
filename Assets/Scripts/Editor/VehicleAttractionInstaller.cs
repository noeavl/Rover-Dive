using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Convierte el vehículo del jugador en un emisor de Atracción (S5-04, GDD 16.3/16.6): máximo 30,
/// Área circular de 20 m y autorregulación de 1 unidad cada 2 s. Se instala por menú, como el resto
/// de piezas del vehículo, y es idempotente.
/// </summary>
public static class VehicleAttractionInstaller
{
    public const string VehicleName = "Rover_Vehicle";
    public const string ConfigId = "Vehiculo";

    [MenuItem("Tools/Rover-Dive/Install Vehicle Attraction")]
    public static AttractionBody InstallInScene(Scene scene)
    {
        GameObject vehicle = FindVehicle(scene);
        return vehicle != null ? InstallInHierarchy(vehicle) : null;
    }

    /// <summary>Añade o configura el <see cref="AttractionBody"/> del vehículo. Idempotente.</summary>
    public static AttractionBody InstallInHierarchy(GameObject vehicle)
    {
        if (vehicle == null)
        {
            return null;
        }

        AttractionBody body = vehicle.GetComponent<AttractionBody>();
        if (body == null)
        {
            body = vehicle.AddComponent<AttractionBody>();
        }

        body.ConfigId = ConfigId;
        body.Initialize(AttractionConfigLoader.LoadConfig(ConfigId));
        return body;
    }

    private static GameObject FindVehicle(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].name == VehicleName)
            {
                return roots[i];
            }

            Transform nested = roots[i].transform.Find(VehicleName);
            if (nested != null)
            {
                return nested.gameObject;
            }
        }

        VehicleMovementController movement = Object.FindFirstObjectByType<VehicleMovementController>();
        return movement != null ? movement.gameObject : null;
    }
}