using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>
/// S6-02 — Los clips de la música del aviso crítico (GDD § 12, «Warning Music») y su instalación en la
/// escena. Configura la importación de los dos audios del diseño para que su lazo empalme sin hueco de
/// codificador y añade <see cref="CriticalWarningMusic"/> al mismo GameObject del
/// <see cref="CabinAudioController"/>, con los clips y el grupo del mixer ya asignados.
/// Sigue el patrón de <c>AlarmClipInstaller</c>: re-ejecutable, nunca edita el YAML a mano.
/// </summary>
public static class WarningMusicInstaller
{
    /// <summary>Warning 1 (GDD § 12): el estado crítico de oxígeno o energía, sostenido.</summary>
    public const string OxygenClipPath = "Assets/Audio/Music/warning_1_loop.wav";

    /// <summary>Warning 3 (GDD § 12): el monstruo muy cerca. Warning 2 comparte enlace con este en el GDD.</summary>
    public const string MonsterClipPath = "Assets/Audio/Music/warning_3_loop.wav";

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Rover-Dive/Audio/Importar música de aviso crítico")]
    public static void ConfigureClips()   // idempotente: reescribe los mismos valores
    {
        ConfigureClip(OxygenClipPath);
        ConfigureClip(MonsterClipPath);
    }

    [MenuItem("Tools/Rover-Dive/Audio/Instalar música de aviso crítico en SampleScene")]
    public static void InstallInSampleScene()
    {
        ConfigureClips();

        // Re-ejecutarlo con la escena abierta no debe tirar cambios sin guardar del usuario.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogWarning("[WarningMusicInstaller] Instalación cancelada: hay cambios sin guardar en la escena abierta.");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (InstallInScene(scene) != null)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    /// <summary>
    /// Añade (idempotente) el componente al GameObject del audio de cabina de <paramref name="scene"/> y le
    /// asigna los dos clips y el grupo <c>SFX</c>. Si falta el audio, un clip o el grupo, registra el error
    /// y devuelve <c>null</c> sin lanzar.
    /// </summary>
    public static CriticalWarningMusic InstallInScene(Scene scene)
    {
        AudioClip oxygenClip = AssetDatabase.LoadAssetAtPath<AudioClip>(OxygenClipPath);
        AudioClip monsterClip = AssetDatabase.LoadAssetAtPath<AudioClip>(MonsterClipPath);
        if (oxygenClip == null || monsterClip == null)
        {
            Debug.LogError("[WarningMusicInstaller] Faltan los clips en " + OxygenClipPath + " / " + MonsterClipPath + ".");
            return null;
        }

        CabinAudioController cabin = Object.FindFirstObjectByType<CabinAudioController>();
        if (cabin == null)
        {
            Debug.LogError("[WarningMusicInstaller] No hay CabinAudioController en la escena.");
            return null;
        }

        // El grupo sale del propio audio de cabina: es el mismo `SFX` que ya usan los avisos críticos.
        var cabinSerialized = new SerializedObject(cabin);
        SerializedProperty sfxProperty = cabinSerialized.FindProperty("sfxGroup");
        AudioMixerGroup sfx = sfxProperty != null ? sfxProperty.objectReferenceValue as AudioMixerGroup : null;
        if (sfx == null)
        {
            Debug.LogError("[WarningMusicInstaller] El CabinAudioController no tiene grupo SFX: la música quedaría fuera del mixer.");
            return null;
        }

        CriticalWarningMusic music = cabin.GetComponent<CriticalWarningMusic>();
        if (music == null)
        {
            music = cabin.gameObject.AddComponent<CriticalWarningMusic>();
        }

        var serialized = new SerializedObject(music);
        serialized.FindProperty("oxygenWarningClip").objectReferenceValue = oxygenClip;
        serialized.FindProperty("monsterWarningClip").objectReferenceValue = monsterClip;
        serialized.FindProperty("musicGroup").objectReferenceValue = sfx;
        serialized.ApplyModifiedProperties();

        EditorUtility.SetDirty(music);
        return music;
    }

    private static void ConfigureClip(string path)
    {
        AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
        {
            Debug.LogError("WarningMusicInstaller: no se pudo importar " + path);
            return;
        }

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.PCM;
        settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
        settings.sampleRateOverride = 44100;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;

        importer.forceToMono = false;
        importer.loadInBackground = false;
        importer.SaveAndReimport();
    }
}