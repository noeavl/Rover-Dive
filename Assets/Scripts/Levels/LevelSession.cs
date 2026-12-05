using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Instala el nivel vigente en cada carga de escena (S4-06, S4-07, S4-08): instancia el prefab de la misión
/// desde <c>Resources/Levels</c> y coloca el vehículo en su inicio. El juego empieza en la Misión 1, el
/// tutorial obligatorio; <see cref="GameFlow"/> cambia <see cref="MissionToInstall"/> y recarga la escena para
/// pasar a la Misión 2 o para reiniciar un nivel tras una caída.
/// <para>
/// Se ejecuta tras cargar la escena y antes de <see cref="CabinTestRig"/>, que lo llama primero para que
/// el foco colgante y los elementos de prueba se creen ya en el inicio del nivel. Con un nivel instalado no
/// se crean el monstruo ni los Interesados provisionales.
/// </para>
/// </summary>
public static class LevelSession
{
    /// <summary>Ruta en Resources del prefab de la Misión 1.</summary>
    public const string Mission1ResourcePath = "Levels/" + Mision1TutorialLayout.LevelId;

    /// <summary>Ruta en Resources del prefab de la Misión 2 (S4-07).</summary>
    public const string Mission2ResourcePath = "Levels/" + Mision2PlanoLayout.LevelId;

    // Escena (handle) en la que ya se intentó instalar: cada recarga es una escena nueva.
    private static int attemptedSceneHandle = -1;

    private static LevelLayout cachedLayout;
    private static int cachedLayoutMission = -1;

    /// <summary>Se invoca cada vez que se instala un nivel (al empezar, al pasar de misión o al reiniciar).</summary>
    public static event Action<LevelDefinition> Installed;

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

    /// <summary>Layout del nivel vigente, o null si la escena no tiene nivel instalado.</summary>
    public static LevelLayout CurrentLayout
    {
        get
        {
            LevelDefinition level = Current;
            if (level == null)
            {
                return null;
            }

            if (cachedLayoutMission != level.MissionNumber)
            {
                cachedLayout = level.MissionNumber == 2
                    ? Mision2PlanoLayout.Create()
                    : Mision1TutorialLayout.Create();
                cachedLayoutMission = level.MissionNumber;
            }

            return cachedLayout;
        }
    }

    /// <summary>
    /// False cuando el nivel instalado no admite amenazas (tutorial): no deben existir enemigos ni objetos
    /// reactivos, tampoco los provisionales de prueba.
    /// </summary>
    public static bool AllowsThreats => Current == null || Current.HasThreats;

    /// <summary>Perfil del monstruo del nivel vigente (completo si no hay nivel instalado).</summary>
    public static MonsterProfile MonsterProfile => Current != null ? Current.Monster : MonsterProfile.Full;

    /// <summary>
    /// True solo sin nivel instalado: el monstruo y los Interesados provisionales de S3 son herramientas del
    /// suelo de pruebas. Ningún nivel los usa: el tutorial no admite amenazas y el nivel 2 recibe al monstruo
    /// definitivo en S5.
    /// </summary>
    public static bool SpawnsProvisionalThreats => Current == null;

    /// <summary>
    /// Instala la misión elegida (<see cref="MissionToInstall"/>) si aún no se intentó en esta carga de escena.
    /// Es idempotente dentro de una misma carga: lo llaman tanto su propio arranque como
    /// <see cref="CabinTestRig"/>, en cualquier orden.
    /// </summary>
    public static LevelDefinition EnsureInstalled()
    {
        int sceneHandle = SceneManager.GetActiveScene().handle;
        if (attemptedSceneHandle == sceneHandle)
        {
            return Current;
        }

        attemptedSceneHandle = sceneHandle;
        Current = null;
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
            EnsureVehicleAttraction(vehicle);
            LevelGoalWatcher.Attach(level, vehicle);
            MonsterSpawner.Spawn(level);
            ApplyAmbient(level);
            Debug.Log($"[LevelSession] {level.DisplayName} instalado.");
            Installed?.Invoke(level);
        }

        return level;
    }

    /// <summary>
    /// Cambia el loop de ambiente al del nivel instalado. El AudioManager arranca en el primer <c>Start</c>,
    /// así que esta llamada (AfterSceneLoad) llega antes de que suene; si el nivel no trae loop, el
    /// controlador vuelve a su ambiente base.
    /// </summary>
    private static void ApplyAmbient(LevelDefinition level)
    {
        CabinAudioController audio = CabinAudioController.Instance;
        if (audio != null)
        {
            audio.SetAmbientLoop(level != null ? level.AmbientLoop : null);
        }
    }

    /// <summary>Convierte el vehículo en emisor de Atracción al instalar un nivel (S5-04).</summary>
    private static void EnsureVehicleAttraction(Transform vehicle)
    {
        if (vehicle == null)
        {
            return;
        }

        AttractionBody body = vehicle.GetComponent<AttractionBody>();
        if (body == null)
        {
            body = vehicle.gameObject.AddComponent<AttractionBody>();
        }

        body.ConfigId = "Vehiculo";
        body.Initialize(AttractionConfigLoader.LoadConfig("Vehiculo"));
    }

    /// <summary>Olvida el nivel vigente y permite volver a instalar en la escena actual (pruebas).</summary>
    public static void Reset()
    {
        Current = null;
        attemptedSceneHandle = -1;
        cachedLayout = null;
        cachedLayoutMission = -1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        Reset();
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    // Recargas de escena (paso de misión o reinicio por caída): el arranque AfterSceneLoad solo corre
    // con la primera escena.
    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
        {
            EnsureInstalled();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallOnPlay()
    {
        EnsureInstalled();
    }
}
