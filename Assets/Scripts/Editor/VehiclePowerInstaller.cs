using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Instala el <see cref="VehiclePowerController"/> en Rover_Vehicle (S4-02). Es idempotente: si el
/// componente ya existe solo se vuelven a resolver sus referencias, así que se puede ejecutar las veces
/// que haga falta.
///
/// Todo lo que vive en Rover_Vehicle llegó por un instalador de editor como este, nunca editando el
/// YAML de la escena a mano. Hay razón: un merge ya dejó la manivela fuera de la escena una vez
/// (commit «fix(cabina): reinstalar la manivela en SampleScene tras el merge con main»), y un
/// instalador re-ejecutable repara eso en un comando mientras que un parche escrito a mano no.
/// </summary>
public static class VehiclePowerInstaller
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string VehicleName = "Rover_Vehicle";

    [MenuItem("Tools/Rover-Dive/Install Vehicle Power Controller in SampleScene")]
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
    public static VehiclePowerController InstallInScene(Scene scene)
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
            Debug.LogError("[VehiclePowerInstaller] No se encontró " + VehicleName + " en la escena.");
            return null;
        }

        VehiclePowerController power = vehicle.GetComponent<VehiclePowerController>();
        if (power == null)
        {
            power = vehicle.AddComponent<VehiclePowerController>();
            Debug.Log("[VehiclePowerInstaller] VehiclePowerController agregado a " + VehicleName + ".");
        }

        power.ResolveDependencies();
        EditorUtility.SetDirty(power);
        return power;
    }
}
