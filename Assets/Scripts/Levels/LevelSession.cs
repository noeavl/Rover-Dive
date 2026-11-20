using UnityEngine;

/// <summary>
/// Instala el nivel vigente al dar Play (S4-06, S4-07): instancia el prefab de la misión desde
/// <c>Resources/Levels</c> y coloca el vehículo en su inicio. En el juego es la Misión 1, el tutorial
/// obligatorio; el paso a la Misión 2, la victoria y el reinicio son de S4-08.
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

    /// <summary>Ruta en Resources del prefab de la Misión 2 (S4-07).</summary>
    public const string Mission2ResourcePath = "Levels/" + Mision2PlanoLayout.LevelId;

    private static bool attempted;

    /// <summary>
    /// Misión que se instala al dar Play: 1 (tutorial, la del juego), 2 (para probar el nivel 2 hasta que
    /// S4-08 gestione el paso entre misiones) o 0 (sin nivel: suelo de pruebas de SampleScene con el monstruo
    /// y los Interesados provisionales de S3). En el Editor se elige desde Tools/Rover-Dive/Niveles.
    /// </summary>
    public static int MissionToInstall { get; set; } = 1;

    /// <summary>Atajo: false equivale a <see cref="MissionToInstall"/> = 0.</summary>
    public static bool AutoInstallEnabled
    {
        get => MissionToInstall != 0;
        set => MissionToInstall = value ? (MissionToInstall == 0 ? 1 : MissionToInstall) : 0;
    }

    /// <summary>Ruta en Resources del prefab de <paramref name="mission"/>, o null si no existe.</summary>
    public static string ResourcePathFor(int mission)
    {
        switch (mission)
        {
            case 1: return Mission1ResourcePath;
            case 2: return Mission2ResourcePath;
            default: return null;
        }
    }

    /// <summary>Nivel instalado, o null si la escena se juega sin nivel.</summary>
    public static LevelDefinition Current { get; private set; }

    /// <summary>
    /// False cuando el nivel instalado no admite amenazas (tutorial): no deben existir enemigos ni objetos
    /// reactivos, tampoco los provisionales de prueba.
    /// </summary>
    public static bool AllowsThreats => Current == null || Current.HasThreats;

    /// <summary>
    /// True solo sin nivel instalado: el monstruo y los Interesados provisionales de S3 son herramientas del
    /// suelo de pruebas. Ningún nivel los usa: el tutorial no admite amenazas y el nivel 2 recibe al monstruo
    /// definitivo en S5.
    /// </summary>
    public static bool SpawnsProvisionalThreats => Current == null;

    /// <summary>
    /// Instala la misión elegida (<see cref="MissionToInstall"/>) si aún no se intentó en esta carga de escena. Es idempotente: lo llaman tanto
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

        string resourcePath = ResourcePathFor(MissionToInstall);
        LevelDefinition prefab = resourcePath != null ? Resources.Load<LevelDefinition>(resourcePath) : null;
        if (prefab == null)
        {
            Debug.LogWarning($"[LevelSession] No se encontró el prefab de la Misión {MissionToInstall} " +
                             $"('Resources/{resourcePath}'). Genéralo desde Tools/Rover-Dive/Niveles.");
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
