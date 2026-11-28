using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// S6-04 — El chirrido del sillón al girar la vista (GDD § 12, «Old Chair Squeaks Effect»): importación
/// como SFX mono PCM y, en la tarea siguiente, asignación al <see cref="CabinAudioController"/> de la
/// escena. Sigue el patrón de <see cref="ChainRattleInstaller"/>.
/// <para>
/// El Old Chair Squeaks llegó como un montaje de 6.92 s con tres chirridos separados por silencio; se
/// extrajo uno de 0.40 s (0.60→1.00) porque el sonido se dispara por cada giro de la vista y reproducir
/// el montaje entero pondría siete segundos de sonido con dos silencios dentro por cada giro.
/// </para>
/// <para>
/// El «Moaning Chair Effect» del GDD no entra: el PM lo descartó al oírlo. Para que el sillón no suene
/// repetido, del mismo montaje se extraen **tres** variaciones (0.60→1.00, 1.27→1.83 y 5.54→6.03) que
/// rotan giro a giro; la variedad sale del propio clip del diseño, no de un segundo sonido.
/// </para>
/// </summary>
public static class ChairSqueakInstaller
{
    /// <summary>Primera variación del chirrido, recortada y nivelada a −26.0 LUFS (0.60→1.00 del montaje).</summary>
    public const string ChairSqueak1ClipPath = "Assets/Audio/SFX/chair_squeak_1_effect.wav";

    /// <summary>Segunda variación, del mismo montaje (1.27→1.83), más sostenida.</summary>
    public const string ChairSqueak2ClipPath = "Assets/Audio/SFX/chair_squeak_2_effect.wav";

    /// <summary>Tercera variación, del mismo montaje (5.54→6.03), más alta y entrecortada.</summary>
    public const string ChairSqueak3ClipPath = "Assets/Audio/SFX/chair_squeak_3_effect.wav";

    /// <summary>Volumen del sillón: el más bajo de la banda de efectos, por debajo de cabina, motor y avisos.</summary>
    public const float Volume = 0.45f;

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Rover-Dive/Audio/Instalar sillón en SampleScene")]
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
    /// Asigna las tres variaciones y su volumen al <see cref="CabinAudioController"/> de
    /// <paramref name="scene"/>. Devuelve null y deja la escena intacta si falta un clip o el controlador;
    /// la fuente se crea al arrancar, así que aquí solo van clips y volumen.
    /// </summary>
    public static CabinAudioController InstallInScene(Scene scene)
    {
        AudioClip first = AssetDatabase.LoadAssetAtPath<AudioClip>(ChairSqueak1ClipPath);
        AudioClip second = AssetDatabase.LoadAssetAtPath<AudioClip>(ChairSqueak2ClipPath);
        AudioClip third = AssetDatabase.LoadAssetAtPath<AudioClip>(ChairSqueak3ClipPath);
        if (first == null || second == null || third == null)
        {
            Debug.LogError("[ChairSqueakInstaller] Faltan variaciones del chirrido: " +
                           ChairSqueak1ClipPath + ", " + ChairSqueak2ClipPath + " o " + ChairSqueak3ClipPath + ".");
            return null;
        }

        CabinAudioController audio = Object.FindFirstObjectByType<CabinAudioController>();
        if (audio == null)
        {
            Debug.LogError("[ChairSqueakInstaller] No hay CabinAudioController en la escena.");
            return null;
        }

        var serialized = new SerializedObject(audio);
        Assign(serialized, "chairSqueakClip1", first);
        Assign(serialized, "chairSqueakClip2", second);
        Assign(serialized, "chairSqueakClip3", third);

        SerializedProperty volume = serialized.FindProperty("chairSqueakVolume");
        if (volume != null)
        {
            volume.floatValue = Volume;
        }

        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(audio);

        // El disparador vive con la cámara; se añade aquí y no en la escena a mano, para que reinstalar
        // no dependa de acordarse del inspector.
        CabinCameraLook camera = Object.FindFirstObjectByType<CabinCameraLook>();
        if (camera != null && camera.GetComponent<ChairSqueakAudio>() == null)
        {
            camera.gameObject.AddComponent<ChairSqueakAudio>();
            EditorUtility.SetDirty(camera.gameObject);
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

        property.objectReferenceValue = clip;
    }

    [MenuItem("Tools/Rover-Dive/Audio/Importar clips del sillón")]
    public static void ConfigureClips()   // idempotente
    {
        ConfigureClip(ChairSqueak1ClipPath);
        ConfigureClip(ChairSqueak2ClipPath);
        ConfigureClip(ChairSqueak3ClipPath);
    }

    private static void ConfigureClip(string path)
    {
        AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
        {
            Debug.LogError("ChairSqueakInstaller: no se pudo importar " + path);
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