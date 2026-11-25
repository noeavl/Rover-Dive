using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// S5-19 — Configuración del clip de estática de interferencia (GDD 12, «Interferencia / Fallo»).
/// Reutiliza el mismo clip que la UI (<c>Assets/Audio/UI/ui_static.wav</c>): es el ruido de radio
/// quebrada que avisa que las pantallas dejaron de ser confiables.
/// </summary>
public static class InterferenceStaticInstaller
{
    /// <summary>Clip del diseño (GDD 12, «Interferencia / Fallo»). Es el mismo de la UI.</summary>
    public const string ClipPath = "Assets/Audio/UI/ui_static.wav";

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Rover-Dive/Audio/Importar estática de interferencia")]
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

    [MenuItem("Tools/Rover-Dive/Audio/Instalar estática de interferencia")]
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

    /// <summary>Asigna el clip de estática al <see cref="CabinAudioController"/> de <paramref name="scene"/>.</summary>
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
        SerializedProperty property = serialized.FindProperty("staticInterferenceClip");
        if (property == null)
        {
            Debug.LogError("[InterferenceStaticInstaller] CabinAudioController no declara 'staticInterferenceClip'.");
            return null;
        }

        if (property.objectReferenceValue != clip)
        {
            property.objectReferenceValue = clip;
            serialized.ApplyModifiedProperties();
            Debug.Log("[InterferenceStaticInstaller] Clip de estática asignado al CabinAudioController.");
        }

        // El watcher de cercanía (provisional, S5-19) debe vivir en la escena o la estática nunca suena.
        // Se cuelga del mismo GameObject que el CabinAudioController (el AudioManager).
        if (audio.GetComponent<MonsterInterferenceWatcher>() == null)
        {
            audio.gameObject.AddComponent<MonsterInterferenceWatcher>();
            Debug.Log("[InterferenceStaticInstaller] MonsterInterferenceWatcher instalado en el AudioManager.");
        }

        EditorUtility.SetDirty(audio);
        return audio;
    }
}