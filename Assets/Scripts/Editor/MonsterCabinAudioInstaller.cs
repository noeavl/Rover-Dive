using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// S5-10 — Configuración de los clips de monstruo y cabina (GDD 12) y su asignación al
/// <see cref="CabinAudioController"/> de la escena. Sigue el patrón de <c>RadarSoundInstaller</c>.
/// </summary>
public static class MonsterCabinAudioInstaller
{
    /// <summary>Clip de impacto metálico del monstruo (GDD 12).</summary>
    public const string ClipImpactPath = "Assets/Audio/SFX/metal_impact_effect.wav";

    /// <summary>Clip de asfixia / proximidad del monstruo (GDD 12).</summary>
    public const string ClipSuffocatingPath = "Assets/Audio/SFX/suffocating_effect.wav";

    /// <summary>Clip de muerte (GDD 12).</summary>
    public const string ClipDeathPath = "Assets/Audio/SFX/death_effect.wav";

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Rover-Dive/Audio/Importar sonidos monstruo y cabina")]
    public static void ConfigureClips()   // idempotente
    {
        ConfigureClip(ClipImpactPath);
        ConfigureClip(ClipSuffocatingPath);
        ConfigureClip(ClipDeathPath);
    }

    private static void ConfigureClip(string path)
    {
        AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
        {
            Debug.LogError("MonsterCabinAudioInstaller: no se pudo importar " + path);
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

    [MenuItem("Tools/Rover-Dive/Audio/Instalar sonidos monstruo y cabina en SampleScene")]
    public static void InstallInSampleScene()
    {
        ConfigureClips();

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (InstallInScene(scene) != null)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    /// <summary>
    /// Asigna los clips de monstruo y roca al <see cref="CabinAudioController"/> de <paramref name="scene"/>.
    /// Los campos <c>monsterInteractClip</c> y <c>rockBreakClip</c> aún no existen (Task 2 los declara):
    /// si un <c>FindProperty</c> es null se registra el error y se degrada sin lanzar.
    /// </summary>
    public static CabinAudioController InstallInScene(Scene scene)
    {
        AudioClip impact = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipImpactPath);
        AudioClip suffocating = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipSuffocatingPath);
        AudioClip death = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipDeathPath);
        if (impact == null || suffocating == null || death == null)
        {
            Debug.LogError("[MonsterCabinAudioInstaller] No se encontraron los clips en " +
                           ClipImpactPath + ", " + ClipSuffocatingPath + " o " + ClipDeathPath + ".");
            return null;
        }

        CabinAudioController audio = Object.FindFirstObjectByType<CabinAudioController>();
        if (audio == null)
        {
            Debug.LogError("[MonsterCabinAudioInstaller] No hay CabinAudioController en la escena.");
            return null;
        }

        var serialized = new SerializedObject(audio);
        Assign(serialized, "monsterInteractClip", suffocating);
        Assign(serialized, "monsterImpactClip", impact);
        Assign(serialized, "monsterDeathClip", death);
        Assign(serialized, "rockBreakClip", impact);
        serialized.ApplyModifiedProperties();

        EditorUtility.SetDirty(audio);

        // S5-10: el puente que enruta los sonidos del monstruo al gateway. Va en el AudioManager, junto
        // al controlador, y se suscribe al arrancar (los delegados no se serializan).
        if (audio.GetComponent<MonsterSoundBridge>() == null)
        {
            audio.gameObject.AddComponent<MonsterSoundBridge>();
            Debug.Log("[MonsterCabinAudioInstaller] MonsterSoundBridge instalado en el AudioManager.");
        }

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