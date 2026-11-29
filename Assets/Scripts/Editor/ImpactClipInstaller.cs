using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// S6-06 — Los dos clips de Impacto del diseño (GDD § 12, «Choque / Impacto»): importación y asignación
/// al <see cref="CabinAudioController"/> de la escena. Sigue el patrón de
/// <see cref="MonsterCabinAudioInstaller"/>.
/// </summary>
public static class ImpactClipInstaller
{
    /// <summary>Clip «Impact 1 Effect» del diseño, recortado y normalizado a −25.0 LUFS.</summary>
    public const string Impact1ClipPath = "Assets/Audio/SFX/impact_1_effect.wav";

    /// <summary>Clip «Impact 2 Effect» del diseño, recortado y normalizado a −25.0 LUFS.</summary>
    public const string Impact2ClipPath = "Assets/Audio/SFX/impact_2_effect.wav";

    /// <summary>Volumen del impacto en la fuente: la banda de efectos, bajo los avisos críticos.</summary>
    public const float ImpactVolume = 0.8f;

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Rover-Dive/Audio/Importar clips de impacto del terreno")]
    public static void ConfigureClips()   // idempotente
    {
        ConfigureClip(Impact1ClipPath);
        ConfigureClip(Impact2ClipPath);
    }

    private static void ConfigureClip(string path)
    {
        AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
        {
            Debug.LogError("ImpactClipInstaller: no se pudo importar " + path);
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

    [MenuItem("Tools/Rover-Dive/Audio/Instalar clips de impacto en SampleScene")]
    public static void InstallInSampleScene()
    {
        ConfigureClips();

        // Re-ejecutable: no puede tirar cambios sin guardar del editor.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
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
    /// Asigna los dos clips de Impacto y su volumen al <see cref="CabinAudioController"/> de
    /// <paramref name="scene"/>. Devuelve null y deja la escena intacta si falta un clip o el
    /// controlador; la fuente del impacto se crea al arrancar, así que aquí solo van clips y volumen.
    /// </summary>
    public static CabinAudioController InstallInScene(Scene scene)
    {
        AudioClip first = AssetDatabase.LoadAssetAtPath<AudioClip>(Impact1ClipPath);
        AudioClip second = AssetDatabase.LoadAssetAtPath<AudioClip>(Impact2ClipPath);
        if (first == null || second == null)
        {
            Debug.LogError("[ImpactClipInstaller] No se encontraron los clips en " +
                           Impact1ClipPath + " o " + Impact2ClipPath + ".");
            return null;
        }

        CabinAudioController audio = Object.FindFirstObjectByType<CabinAudioController>();
        if (audio == null)
        {
            Debug.LogError("[ImpactClipInstaller] No hay CabinAudioController en la escena.");
            return null;
        }

        var serialized = new SerializedObject(audio);
        Assign(serialized, "impactClip", first);
        Assign(serialized, "impactClip2", second);

        SerializedProperty volume = serialized.FindProperty("impactVolume");
        if (volume != null)
        {
            volume.floatValue = ImpactVolume;
        }

        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(audio);
        return audio;
    }

    /// <summary>Asigna <paramref name="clip"/> a la propiedad <paramref name="name"/> si existe; si no, lo registra y degrada.</summary>
    private static void Assign(SerializedObject serialized, string name, AudioClip clip)
    {
        SerializedProperty property = serialized.FindProperty(name);
        if (property == null)
        {
            Debug.LogError("CabinAudioController no declara '" + name + "'");
            return;
        }

        if (property.objectReferenceValue != clip)
        {
            property.objectReferenceValue = clip;
        }
    }
}