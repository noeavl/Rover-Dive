using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// S6-03 — Los dos tintineos de la cadena del foco colgante (GDD § 12, «Chain Rattle Effect»):
/// importación como SFX mono PCM y, en la tarea siguiente, asignación al
/// <see cref="CabinAudioController"/> de la escena. Sigue el patrón de <see cref="ImpactClipInstaller"/>.
/// <para>
/// El clip del diseño llega en un solo archivo de 18.48 s con cinco tintineos separados por silencio; se
/// extrajeron dos de 0.80 s (7.00→7.78 y 16.23→17.03) porque el sonido se dispara por cada balanceo del
/// foco y un one-shot de 18 s con cuatro silencios dentro no es una reacción al movimiento.
/// </para>
/// </summary>
public static class ChainRattleInstaller
{
    /// <summary>Primer tintineo del diseño, recortado y normalizado a −26.0 LUFS.</summary>
    public const string Chain1ClipPath = "Assets/Audio/SFX/chain_rattle_1_effect.wav";

    /// <summary>Segundo tintineo del diseño, recortado y normalizado a −26.0 LUFS.</summary>
    public const string Chain2ClipPath = "Assets/Audio/SFX/chain_rattle_2_effect.wav";

    /// <summary>Volumen del tintineo leve: por encima del motor y por debajo de los avisos.</summary>
    public const float MinVolume = 0.65f;

    /// <summary>Volumen del tintineo con movimiento brusco: por debajo del impacto y de la alarma.</summary>
    public const float MaxVolume = 0.75f;

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Rover-Dive/Audio/Instalar cadena del foco en SampleScene")]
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
    /// Asigna los dos tintineos y su volumen al <see cref="CabinAudioController"/> de
    /// <paramref name="scene"/>. Devuelve null y deja la escena intacta si falta un clip o el controlador;
    /// la fuente se crea al arrancar, así que aquí solo van clips y volúmenes.
    /// </summary>
    public static CabinAudioController InstallInScene(Scene scene)
    {
        AudioClip first = AssetDatabase.LoadAssetAtPath<AudioClip>(Chain1ClipPath);
        AudioClip second = AssetDatabase.LoadAssetAtPath<AudioClip>(Chain2ClipPath);
        if (first == null || second == null)
        {
            Debug.LogError("[ChainRattleInstaller] No se encontraron los clips en " +
                           Chain1ClipPath + " o " + Chain2ClipPath + ".");
            return null;
        }

        CabinAudioController audio = Object.FindFirstObjectByType<CabinAudioController>();
        if (audio == null)
        {
            Debug.LogError("[ChainRattleInstaller] No hay CabinAudioController en la escena.");
            return null;
        }

        var serialized = new SerializedObject(audio);
        Assign(serialized, "chainRattleClip1", first);
        Assign(serialized, "chainRattleClip2", second);

        SerializedProperty min = serialized.FindProperty("chainRattleMinVolume");
        SerializedProperty max = serialized.FindProperty("chainRattleMaxVolume");
        if (min != null && max != null)
        {
            min.floatValue = MinVolume;
            max.floatValue = MaxVolume;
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

        property.objectReferenceValue = clip;
    }

    [MenuItem("Tools/Rover-Dive/Audio/Importar clips de la cadena del foco")]
    public static void ConfigureClips()   // idempotente
    {
        ConfigureClip(Chain1ClipPath);
        ConfigureClip(Chain2ClipPath);
    }

    private static void ConfigureClip(string path)
    {
        AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
        {
            Debug.LogError("ChainRattleInstaller: no se pudo importar " + path);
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
}