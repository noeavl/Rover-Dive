using UnityEngine;

/// <summary>
/// Instala el nivel vigente al dar Play (S4-06): instancia el prefab de la misión desde
/// <c>Resources/Levels</c> y coloca el vehículo en su inicio. Por ahora siempre es la Misión 1, el
/// tutorial obligatorio; el paso a la Misión 2, la victoria y el reinicio son de S4-08.
/// <para>
/// Se ejecuta tras cargar la escena y antes de <see cref="CabinTestRig"/>, que lo llama primero para que
/// el foco colgante y los elementos de prueba se creen ya en el inicio del nivel. Con el tutorial activo,
/// <see cref="AllowsThreats"/> es false y no se crean el monstruo ni los Interesados provisionales.
/// </para>
/// </summary>
public static class LevelSession
{
    /// <summary>Ruta en Resources del prefab de la Misión 1.</summary>
    public const string Mission1ResourcePath = "Levels/" + Mision1TutorialLayout.LevelId;

    private static bool attempted;

    /// <summary>
    /// Si es false, la escena se juega sin nivel (suelo de pruebas de SampleScene, con el monstruo y los
    /// Interesados provisionales de S3). En el Editor se cambia desde Tools/Rover-Dive/Niveles.
    /// </summary>
    public static bool AutoInstallEnabled { get; set; } = true;

    /// <summary>Nivel instalado, o null si la escena se juega sin nivel.</summary>
    public static LevelDefinition Current { get; private set; }

    /// <summary>
    /// False cuando el nivel instalado no admite amenazas (tutorial): no deben existir enemigos ni objetos
    /// reactivos, tampoco los provisionales de prueba.
    /// </summary>
    public static bool AllowsThreats => Current == null || Current.HasThreats;

    /// <summary>
    /// Instala la Misión 1 si aún no se intentó en esta carga de escena. Es idempotente: lo llaman tanto
    /// su propio arranque como <see cref="CabinTestRig"/>.
    /// </summary>
    public static LevelDefinition EnsureInstalled()
    {
        if (attempted)
        {
            return Current;
        }

        attempted = true;
        if (!AutoInstallEnabled)
        {
            return null;
        }

        VehicleMovementController vehicle = Object.FindFirstObjectByType<VehicleMovementController>();
        if (vehicle == null)
        {
            return null;
        }

        LevelDefinition existing = Object.FindFirstObjectByType<LevelDefinition>();
        if (existing != null)
        {
            return Install(existing, vehicle.transform);
        }

        LevelDefinition prefab = Resources.Load<LevelDefinition>(Mission1ResourcePath);
        if (prefab == null)
        {
            Debug.LogWarning($"[LevelSession] No se encontró el prefab 'Resources/{Mission1ResourcePath}'. " +
                             "Genera la Misión 1 desde Tools/Rover-Dive/Niveles.");
            return null;
        }

        LevelDefinition level = Object.Instantiate(prefab);
        level.name = prefab.name;
        return Install(level, vehicle.transform);
    }

    /// <summary>Deja <paramref name="level"/> como nivel vigente y coloca el vehículo en su inicio.</summary>
    public static LevelDefinition Install(LevelDefinition level, Transform vehicle)
    {
        Current = level;
        if (level != null)
        {
            level.PlaceAtStart(vehicle);
            Debug.Log($"[LevelSession] {level.DisplayName} instalado.");
        }

        return level;
    }

    /// <summary>Olvida el nivel vigente (pruebas o recarga de escena).</summary>
    public static void Reset()
    {
        Current = null;
        attempted = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        Reset();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        // Al cambiar de escena el nivel anterior se destruye: se permite instalar otro. Si el nivel sigue
        // vivo (p. ej. este aviso llega después de instalarlo en la primera escena), no se toca.
        if (mode == UnityEngine.SceneManagement.LoadSceneMode.Single && Current == null)
        {
            Current = null;
            attempted = false;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallOnPlay()
    {
        EnsureInstalled();
    }
}
