using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Instala el <see cref="VehicleNoClipController"/> en Rover_Vehicle. Es idempotente: si el
/// componente ya existe solo se vuelven a resolver sus referencias, así que se puede ejecutar las
/// veces que haga falta (mismo patrón que <see cref="VehiclePowerInstaller"/>).
///
/// El modo no-clip se activa en Play Mode desde el menú de debug (<b>Ctrl + Shift + N</b>, opción
/// «Vuelo libre»).
/// </summary>
public static class VehicleNoClipInstaller
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string VehicleName = "Rover_Vehicle";

    [MenuItem("Tools/Rover-Dive/Install Vehicle NoClip Controller in SampleScene")]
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
    public static VehicleNoClipController InstallInScene(Scene scene)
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
            Debug.LogError("[VehicleNoClipInstaller] No se encontró " + VehicleName + " en la escena.");
            return null;
        }

        VehicleNoClipController noClip = vehicle.GetComponent<VehicleNoClipController>();
        if (noClip == null)
        {
            noClip = vehicle.AddComponent<VehicleNoClipController>();
            Debug.Log("[VehicleNoClipInstaller] VehicleNoClipController agregado a " + VehicleName + ".");
        }

        noClip.ResolveDependencies();
        EditorUtility.SetDirty(noClip);
        return noClip;
    }
}