using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// S5-10 — Configuración de los clips de monstruo y cabina (GDD 12) y su asignación al
/// <see cref="CabinAudioController"/> de la escena. Sigue el patrón de <c>RadarSoundInstaller</c>.
/// El golpe de muerte (del jugador y del monstruo) se retiró por decisión de producto.
/// </summary>
public static class MonsterCabinAudioInstaller
{
    /// <summary>Clip de impacto metálico del monstruo (GDD 12).</summary>
    public const string ClipImpactPath = "Assets/Audio/SFX/metal_impact_effect.wav";

    /// <summary>Clip de asfixia / proximidad del monstruo (GDD 12).</summary>
    public const string ClipSuffocatingPath = "Assets/Audio/SFX/suffocating_effect.wav";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Rover-Dive/Audio/Importar sonidos monstruo y cabina")]
    public static void ConfigureClips()   // idempotente
    {
        ConfigureClip(ClipImpactPath);
        ConfigureClip(ClipSuffocatingPath);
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
        if (impact == null || suffocating == null)
        {
            Debug.LogError("[MonsterCabinAudioInstaller] No se encontraron los clips en " +
                           ClipImpactPath + " o " + ClipSuffocatingPath + ".");
            return null;
        }

        CabinAudioController audio = Object.FindFirstObjectByType<CabinAudioController>();
        if (audio == null)
        {
            Debug.LogError("[MonsterCabinAudioInstaller] No hay CabinAudioController en la escena.");
            return null;
        }

        var serialized = new SerializedObject(audio);
        // El clip de asfixia pasó a ser la cama de cercanía del monstruo (S5-19): la interacción ya no lo
        // reutiliza, o la misma cama sonaría dos veces con offsets distintos. Se deja vacía para que use
        // el provisional corto de presencia hasta que exista un clip de interacción del diseño.
        Assign(serialized, "monsterInteractClip", null);
        Assign(serialized, "monsterImpactClip", impact);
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