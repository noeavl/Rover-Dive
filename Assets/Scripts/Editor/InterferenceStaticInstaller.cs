using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// S5-19 — Configuración del sonido de cercanía del monstruo (GDD 12, «Interferencia / Fallo») y su
/// asignación al <see cref="CabinAudioController"/>. Sustituye a la estática de radio por la respiración
/// asfixiante del monstruo: la misma cama de 3 minutos que el diseño provee para la asfixia, sonando en
/// bucle mientras el monstruo ronda la cabina.
/// </summary>
public static class InterferenceStaticInstaller
{
    /// <summary>Clip del diseño (GDD 12, «Interferencia / Fallo»): respiración asfixiante, 3:05.</summary>
    public const string ClipPath = "Assets/Audio/SFX/suffocating_effect.wav";

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Rover-Dive/Audio/Importar respiración de cercanía")]
    public static void ConfigureClip()   // idempotente
    {
        AudioImporter importer = AssetImporter.GetAtPath(ClipPath) as AudioImporter;
        if (importer == null)
        {
            Debug.LogError("InterferenceStaticInstaller: no se pudo importar " + ClipPath);
            return;
        }

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.PCM;
        settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
        settings.sampleRateOverride = 44100;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;

        importer.forceToMono = true;
        importer.loadInBackground = false;
        importer.SaveAndReimport();
    }

    [MenuItem("Tools/Rover-Dive/Audio/Instalar respiración de cercanía en SampleScene")]
    public static void InstallInSampleScene()
    {
        ConfigureClip();

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (InstallInScene(scene) != null)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    /// <summary>
    /// Asigna la respiración de cercanía al <see cref="CabinAudioController"/> de <paramref name="scene"/> y
    /// deja el radio del watcher en la calibración por defecto (8 m).
    /// </summary>
    public static CabinAudioController InstallInScene(Scene scene)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        if (clip == null)
        {
            Debug.LogError("[InterferenceStaticInstaller] No se encontró el clip en " + ClipPath + ".");
            return null;
        }

        CabinAudioController audio = Object.FindFirstObjectByType<CabinAudioController>();
        if (audio == null)
        {
            Debug.LogError("[InterferenceStaticInstaller] No hay CabinAudioController en la escena.");
            return null;
        }

        var serialized = new SerializedObject(audio);
        SerializedProperty property = serialized.FindProperty("interferenceClip");
        if (property == null)
        {
            Debug.LogError("[InterferenceStaticInstaller] CabinAudioController no declara 'interferenceClip'.");
            return null;
        }

        if (property.objectReferenceValue != clip)
        {
            property.objectReferenceValue = clip;
        }

        // El volumen también va serializado en la escena: el valor por defecto del campo no aplica al
        // componente ya guardado (venía a 0.75 de la estática anterior).
        SerializedProperty volume = serialized.FindProperty("interferenceVolume");
        if (volume != null && !Mathf.Approximately(volume.floatValue, CabinAudioController.DefaultInterferenceVolume))
        {
            volume.floatValue = CabinAudioController.DefaultInterferenceVolume;
        }

        serialized.ApplyModifiedProperties();
        Debug.Log("[InterferenceStaticInstaller] Respiración de cercanía asignada al CabinAudioController.");

        // El watcher de cercanía (provisional, S5-19) debe vivir en la escena o el sonido nunca suena.
        // Se cuelga del mismo GameObject que el CabinAudioController (el AudioManager).
        if (audio.GetComponent<MonsterInterferenceWatcher>() == null)
        {
            audio.gameObject.AddComponent<MonsterInterferenceWatcher>();
            Debug.Log("[InterferenceStaticInstaller] MonsterInterferenceWatcher instalado en el AudioManager.");
        }

        // El radio va serializado en la escena: los valores por defecto del campo no aplican al
        // componente ya guardado, así que el instalador los pone a la calibración vigente.
        MonsterInterferenceWatcher watcher = audio.GetComponent<MonsterInterferenceWatcher>();
        var watcherSerialized = new SerializedObject(watcher);
        SerializedProperty radius = watcherSerialized.FindProperty("interferenceRadius");
        if (radius != null && !Mathf.Approximately(radius.floatValue, MonsterInterferenceWatcher.DefaultRadius))
        {
            radius.floatValue = MonsterInterferenceWatcher.DefaultRadius;
            watcherSerialized.ApplyModifiedProperties();
            Debug.Log("[InterferenceStaticInstaller] Radio de cercanía calibrado a " +
                      MonsterInterferenceWatcher.DefaultRadius + " m.");
        }

        EditorUtility.SetDirty(audio);
        return audio;
    }
}