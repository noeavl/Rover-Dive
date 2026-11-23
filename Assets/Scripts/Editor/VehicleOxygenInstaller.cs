using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Instala el <see cref="VehicleOxygenController"/> en Rover_Vehicle (S4-03). Es idempotente: si el
/// componente ya existe solo se vuelven a resolver sus referencias, así que puede ejecutarse las veces
/// que haga falta.
///
/// Mismo motivo que <see cref="VehiclePowerInstaller"/>: en este proyecto todo lo que vive en
/// Rover_Vehicle entra por un instalador de editor y nunca editando el YAML de la escena a mano, porque
/// un merge ya dejó una vez un mando fuera de la escena y un instalador re-ejecutable lo repara en un
/// comando.
/// </summary>
public static class VehicleOxygenInstaller
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string VehicleName = "Rover_Vehicle";

    [MenuItem("Tools/Rover-Dive/Install Vehicle Oxygen Controller in SampleScene")]
    public static void InstallInSampleScene()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (InstallInScene(scene) != null)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    /// <summary>
    /// Garantiza el componente en Rover_Vehicle de <paramref name="scene"/> y deja sus referencias
    /// resueltas. Devuelve el componente, o null si la escena no tiene vehículo.
    /// </summary>
    public static VehicleOxygenController InstallInScene(Scene scene)
    {
        GameObject vehicle = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == VehicleName)
            {
                vehicle = root;
            }
        }

        if (vehicle == null)
        {
            Debug.LogError("[VehicleOxygenInstaller] No se encontró " + VehicleName + " en la escena.");
            return null;
        }

        VehicleOxygenController oxygen = vehicle.GetComponent<VehicleOxygenController>();
        if (oxygen == null)
        {
            oxygen = vehicle.AddComponent<VehicleOxygenController>();
            Debug.Log("[VehicleOxygenInstaller] VehicleOxygenController agregado a " + VehicleName + ".");
        }

        oxygen.TerrainGuard = vehicle.GetComponent<VehicleTerrainGuard>();
        oxygen.Dial = vehicle.GetComponentInChildren<OxygenGaugeDial>(true);
        EditorUtility.SetDirty(oxygen);
        return oxygen;
    }
}
