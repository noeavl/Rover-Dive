using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Instala el daño de cabina de la Reacción 4 del monstruo (S5-04): <see cref="VehicleCabinDamage"/> en
/// Rover_Vehicle y <see cref="CabinDent"/> + <see cref="CabinShake"/> en PlayerSeat, la raíz de la cabina.
/// Es idempotente: si ya están, solo se vuelven a resolver las referencias.
///
/// Todo lo que vive en Rover_Vehicle llegó por un instalador de editor como este, nunca editando el YAML
/// de la escena a mano: un merge ya dejó una vez la manivela fuera de la escena, y un instalador
/// re-ejecutable repara eso en un comando mientras que un parche a mano no.
/// </summary>
public static class CabinDamageInstaller
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string VehicleName = "Rover_Vehicle";
    private const string SeatName = "PlayerSeat";

    [MenuItem("Tools/Rover-Dive/Install Cabin Damage (dent + shake) in SampleScene")]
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
    /// Garantiza los tres componentes en <paramref name="scene"/> y deja las referencias resueltas.
    /// Devuelve el <see cref="VehicleCabinDamage"/>, o null si la escena no tiene vehículo.
    /// </summary>
    public static VehicleCabinDamage InstallInScene(Scene scene)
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
            Debug.LogError("[CabinDamageInstaller] No se encontró " + VehicleName + " en la escena.");
            return null;
        }

        Transform seat = FindSeat(vehicle.transform);
        if (seat == null)
        {
            Debug.LogError("[CabinDamageInstaller] No se encontró " + SeatName + " bajo " + VehicleName + ".");
            return null;
        }

        if (seat.GetComponent<CabinDent>() == null)
        {
            seat.gameObject.AddComponent<CabinDent>();
            Debug.Log("[CabinDamageInstaller] CabinDent agregado a " + SeatName + ".");
        }

        if (seat.GetComponent<CabinShake>() == null)
        {
            seat.gameObject.AddComponent<CabinShake>();
            Debug.Log("[CabinDamageInstaller] CabinShake agregado a " + SeatName + ".");
        }

        VehicleCabinDamage damage = vehicle.GetComponent<VehicleCabinDamage>();
        if (damage == null)
        {
            damage = vehicle.AddComponent<VehicleCabinDamage>();
            Debug.Log("[CabinDamageInstaller] VehicleCabinDamage agregado a " + VehicleName + ".");
        }

        damage.ResolveDependencies();
        EditorUtility.SetDirty(damage);
        EditorUtility.SetDirty(seat.gameObject);
        return damage;
    }

    /// <summary>El asiento del jugador bajo <paramref name="vehicle"/>, mire a la profundidad que mire.</summary>
    public static Transform FindSeat(Transform vehicle)
    {
        foreach (Transform candidate in vehicle.GetComponentsInChildren<Transform>(true))
        {
            if (candidate.name == SeatName)
            {
                return candidate;
            }
        }

        return null;
    }
}
