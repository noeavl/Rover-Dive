using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>S5-16 — Configuración del clip de radar del sensor topográfico (GDD 12).</summary>
public static class RadarSoundInstaller
{
    /// <summary>Clip del diseño (GDD 12, «Sensor Topográfico (Lateral)»).</summary>
    public const string ClipPath = "Assets/Audio/UI/radar.wav";

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Rover-Dive/Audio/Importar radar del sensor topográfico")]
    public static void ConfigureClip()   // idempotente
    {
        AudioImporter importer = AssetImporter.GetAtPath(ClipPath) as AudioImporter;
        if (importer == null)
        {
            Debug.LogError("RadarSoundInstaller: no se pudo importar " + ClipPath);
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

    [MenuItem("Tools/Rover-Dive/Audio/Instalar radar del sensor topográfico en SampleScene")]
    public static void InstallInSampleScene()
    {
        ConfigureClip();

        var scene = UnityEditor.SceneManagement.EditorSceneManager
            .OpenScene(ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
        if (InstallInScene(scene) != null)
        {
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }
    }

    /// <summary>Como <see cref="InstallInSampleScene"/>, pero reporta si la escena quedó con el clip.</summary>
    public static bool ApplyClip()
    {
        ConfigureClip();

        var scene = UnityEditor.SceneManagement.EditorSceneManager
            .OpenScene(ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
        CabinAudioController audio = InstallInScene(scene);
        if (audio == null)
        {
            return false;
        }

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        return true;
    }

    /// <summary>Asigna el clip de radar al <see cref="CabinAudioController"/> de <paramref name="scene"/>.</summary>
    public static CabinAudioController InstallInScene(Scene scene)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        if (clip == null)
        {
            Debug.LogError("[RadarSoundInstaller] No se encontró el clip en " + ClipPath + ".");
            return null;
        }

        CabinAudioController audio = Object.FindFirstObjectByType<CabinAudioController>();
        if (audio == null)
        {
            Debug.LogError("[RadarSoundInstaller] No hay CabinAudioController en la escena.");
            return null;
        }

        var serialized = new SerializedObject(audio);
        SerializedProperty property = serialized.FindProperty("radarClip");
        if (property == null)
        {
            Debug.LogError("[RadarSoundInstaller] CabinAudioController no declara 'radarClip'.");
            return null;
        }

        if (property.objectReferenceValue != clip)
        {
            property.objectReferenceValue = clip;
            serialized.ApplyModifiedProperties();
            Debug.Log("[RadarSoundInstaller] Clip de radar asignado al CabinAudioController.");
        }

        EditorUtility.SetDirty(audio);
        return audio;
    }
}