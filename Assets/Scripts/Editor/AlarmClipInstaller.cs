using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// S6-07 — Clip de la alarma del sistema (GDD § 12, «Alarma (Sistema Único)») y del golpe del instante
/// de la muerte. Configura la importación de la alarma y asigna los dos clips al
/// <see cref="CabinAudioController"/> de la escena. Sigue el patrón de <c>OxygenBreathingInstaller</c>:
/// re-ejecutable, nunca edita el YAML a mano.
/// </summary>
public static class AlarmClipInstaller
{
    /// <summary>Clip del diseño (GDD § 12, «Alarm Effect»).</summary>
    public const string ClipPath = "Assets/Audio/SFX/alarm_effect.wav";

    /// <summary>Golpe del instante de la muerte: el mismo archivo que usa la destrucción del vehículo.</summary>
    public const string DeathClipPath = "Assets/Audio/SFX/death_effect.wav";

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Rover-Dive/Audio/Importar alarma del sistema")]
    public static void ConfigureClip()   // idempotente: reescribe los mismos valores
    {
        AudioImporter importer = AssetImporter.GetAtPath(ClipPath) as AudioImporter;
        if (importer == null)
        {
            Debug.LogError("AlarmClipInstaller: no se pudo importar " + ClipPath);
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

    [MenuItem("Tools/Rover-Dive/Audio/Instalar alarma del sistema en SampleScene")]
    public static void InstallInSampleScene()
    {
        ConfigureClip();

        // Re-ejecutarlo con la escena abierta no debe tirar cambios sin guardar del usuario.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogWarning("[AlarmClipInstaller] Instalación cancelada: hay cambios sin guardar en la escena abierta.");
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
    /// Asigna la alarma y el golpe de muerte al <see cref="CabinAudioController"/> de
    /// <paramref name="scene"/>. Si el controlador o alguno de los campos no existen, registra el error y
    /// devuelve <c>null</c> sin lanzar.
    /// </summary>
    public static CabinAudioController InstallInScene(Scene scene)
    {
        AudioClip alarmClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        if (alarmClip == null)
        {
            Debug.LogError("[AlarmClipInstaller] No se encontró el clip en " + ClipPath + ".");
            return null;
        }

        AudioClip deathClip = AssetDatabase.LoadAssetAtPath<AudioClip>(DeathClipPath);

        CabinAudioController audio = Object.FindFirstObjectByType<CabinAudioController>();
        if (audio == null)
        {
            Debug.LogError("[AlarmClipInstaller] No hay CabinAudioController en la escena.");
            return null;
        }

        var serialized = new SerializedObject(audio);
        SerializedProperty alarm = serialized.FindProperty("alarmClip");
        SerializedProperty death = serialized.FindProperty("deathClip");
        if (alarm == null || death == null)
        {
            Debug.LogError("CabinAudioController no declara 'alarmClip' o 'deathClip'");
            return null;
        }

        if (alarm.objectReferenceValue != alarmClip)
        {
            alarm.objectReferenceValue = alarmClip;
        }

        // El golpe de muerte se oye cuando el oxígeno llega a 0; hasta ahora caía al provisional
        // sintetizado porque la escena nunca asignó el clip del diseño.
        if (deathClip != null && death.objectReferenceValue != deathClip)
        {
            death.objectReferenceValue = deathClip;
        }
        else if (deathClip == null)
        {
            Debug.LogWarning("[AlarmClipInstaller] Falta " + DeathClipPath + ": el golpe de muerte sigue en el provisional.");
        }

        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(audio);

        // El vigía de choques va en el mismo GameObject que la guardia (el del Rigidbody del vehículo):
        // ahí llegan todas las colisiones del chasis. Idempotente.
        VehicleTerrainGuard guard = Object.FindFirstObjectByType<VehicleTerrainGuard>();

        if (guard != null && guard.GetComponent<WallCrashAlarmWatcher>() == null)
        {
            guard.gameObject.AddComponent<WallCrashAlarmWatcher>();
        }
        else if (guard == null)
        {
            Debug.LogError("[AlarmClipInstaller] No hay VehicleTerrainGuard en la escena: el vigía de choques no se instaló.");
        }

        return audio;
    }
}