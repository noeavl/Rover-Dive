using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Composición de la pared trasera (Pared 3, 180°) de la cabina (S4-04): tanque de energía, tanque de
/// oxígeno, manivela de recarga y palanca de vaivén conviven sin taparse. Todas las posiciones son
/// relativas a PlayerSeat (la cara interior de la pared de pruebas está a 3.475 m del asiento, hacia -Z).
/// </summary>
public static class Pared3Layout
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    // Vista desde el asiento mirando la pared trasera, la derecha del observador es -X del vehículo.
    // Ancho útil de la pared: ±3 m. Reparto (x del eje de cada pieza):
    // Se mantiene todo dentro de ±2.5 m: más afuera la cámara de la cabina deforma los bordes.
    //   tanque de energía  -1.15 (acostado, ocupa de -2.49 a +0.78)
    //   manivela           -1.2  (sobre el tanque de energía, a un lado de la pantalla del sensor trasero)
    //   tanque de oxígeno  +1.3  (de pie sobre el terreno, ocupa de +1.05 a +1.55)
    //   palanca de vaivén  +1.2  (sobre el tanque de oxígeno, el recurso que reinicia)
    public static readonly Vector3 EnergySeatOffset = EnergyTankBuilder.SeatOffset;
    public static readonly Vector3 OxygenSeatOffset = new Vector3(1.3f, -0.53f, -3.175f);
    // La rueda de la manivela sale de la pared sobre su husillo (CrankBuilder.WallOffset) para quedar dentro
    // del alcance de la retícula (3 m): su cara queda a ~2.7 m del asiento.
    public static readonly Vector3 CrankSeatOffset = new Vector3(-1.2f, 0.25f, -3.475f + CrankBuilder.WallOffset);
    // La palanca de vaivén (S4-03) va encima del tanque de oxígeno, el recurso que reinicia, y al otro lado
    // de la pantalla del sensor trasero (centrada en x = 0) para que nada la ocluya desde el asiento.
    // Sale de la pared sobre su soporte, igual que la manivela: queda a ~2.76 m del asiento, dentro de los
    // 3 m que alcanza la retícula.
    public static readonly Vector3 SeesawSeatOffset = new Vector3(1.2f, 0.25f, -3.475f + SeesawLeverBuilder.WallOffset);

    [MenuItem("Tools/Rover-Dive/Install Rear Wall (Pared 3) in SampleScene")]
    public static void BuildAndInstallAll()
    {
        EnergyTankBuilder.BuildEnergyTankPrefab();
        OxygenTankBuilder.BuildOxygenTankPrefab();
        CrankBuilder.BuildCrankPrefab();
        SeesawLeverBuilder.BuildSeesawLeverPrefab();

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EnergyTankBuilder.InstallInScene(scene);
        OxygenTankBuilder.InstallInScene(scene);
        CrankInstall(scene);
        SeesawInstall(scene);
        // El apagado por energía 0 (S4-02) y el tanque de oxígeno (S4-03) viven en Rover_Vehicle: se
        // reinstalan junto con la pared para que un merge no pueda dejarlos fuera sin que nadie se entere.
        VehiclePowerInstaller.InstallInScene(scene);
        VehicleOxygenInstaller.InstallInScene(scene);
        EditorSceneManager.SaveScene(scene);
    }

    public static GameObject CrankInstall(Scene scene)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrankBuilder.PrefabPath) ?? CrankBuilder.BuildCrankPrefab();
        return InstallPrefab(scene, prefab, CrankBuilder.CrankName, CrankSeatOffset);
    }

    public static GameObject SeesawInstall(Scene scene)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SeesawLeverBuilder.PrefabPath)
            ?? SeesawLeverBuilder.BuildSeesawLeverPrefab();
        return InstallPrefab(scene, prefab, SeesawLeverBuilder.LeverName, SeesawSeatOffset);
    }

    /// <summary>Instala (reemplazando si existe) un prefab como hijo de Rover_Vehicle en seat + offset.</summary>
    public static GameObject InstallPrefab(Scene scene, GameObject prefab, string instanceName, Vector3 seatOffset)
    {
        GameObject vehicle = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "Rover_Vehicle")
                vehicle = root;
        }
        if (vehicle == null)
        {
            Debug.LogError("[Pared3Layout] No se encontró Rover_Vehicle en la escena.");
            return null;
        }

        Transform existing = vehicle.transform.Find(instanceName);
        if (existing != null)
            Object.DestroyImmediate(existing.gameObject);

        Transform seat = vehicle.transform.Find("PlayerSeat");
        Vector3 seatLocal = seat != null ? seat.localPosition : new Vector3(0f, 1f, 0f);

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        instance.name = instanceName;
        instance.transform.SetParent(vehicle.transform, false);
        instance.transform.localPosition = seatLocal + seatOffset;
        instance.transform.localRotation = Quaternion.identity;
        EditorSceneManager.MarkSceneDirty(scene);
        return instance;
    }
}
