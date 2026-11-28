using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// S6-08 — Clip de la respiración del estado crítico del oxígeno (GDD § 12, «Falta de Oxígeno»).
/// Configura su importación y lo asigna al <see cref="CabinAudioController"/> de la escena. Sigue el
/// patrón de <c>RadarSoundInstaller</c>: re-ejecutable, nunca edita el YAML a mano.
/// </summary>
public static class OxygenBreathingInstaller
{
    /// <summary>Clip del diseño (GDD § 12, «Breath Effect»).</summary>
    public const string ClipPath = "Assets/Audio/SFX/breathing_effect.wav";

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Rover-Dive/Audio/Importar respiración del oxígeno crítico")]
    public static void ConfigureClip()   // idempotente: reescribe los mismos valores
    {
        AudioImporter importer = AssetImporter.GetAtPath(ClipPath) as AudioImporter;
        if (importer == null)
        {
            Debug.LogError("OxygenBreathingInstaller: no se pudo importar " + ClipPath);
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

    [MenuItem("Tools/Rover-Dive/Audio/Instalar respiración del oxígeno crítico en SampleScene")]
    public static void InstallInSampleScene()
    {
        ConfigureClip();

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (InstallInScene(scene) != null)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    /// <summary>
    /// Asigna el clip de respiración al <see cref="CabinAudioController"/> de <paramref name="scene"/>.
    /// Si el controlador o el campo no existen, registra el error y devuelve <c>null</c> sin lanzar.
    /// </summary>
    public static CabinAudioController InstallInScene(Scene scene)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        if (clip == null)
        {
            Debug.LogError("[OxygenBreathingInstaller] No se encontró el clip en " + ClipPath + ".");
            return null;
        }

        CabinAudioController audio = Object.FindFirstObjectByType<CabinAudioController>();
        if (audio == null)
        {
            Debug.LogError("[OxygenBreathingInstaller] No hay CabinAudioController en la escena.");
            return null;
        }

        var serialized = new SerializedObject(audio);
        SerializedProperty property = serialized.FindProperty("breathingClip");
        if (property == null)
        {
            Debug.LogError("CabinAudioController no declara 'breathingClip'");
            return null;
        }

        if (property.objectReferenceValue != clip)
        {
            property.objectReferenceValue = clip;
        }

        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(audio);
        return audio;
    }
}