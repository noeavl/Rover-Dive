using UnityEditor;
using UnityEngine;

/// <summary>
/// S6-02 — Los clips de la música del aviso crítico (GDD § 12, «Warning Music»). Configura la
/// importación de los dos audios del diseño para que su lazo empalme sin hueco de codificador y los
/// deja listos para que el instalador de escena los asigne a <see cref="CriticalWarningMusic"/>.
/// Sigue el patrón de <c>OxygenBreathingInstaller</c>: re-ejecutable, nunca edita el YAML a mano.
/// </summary>
public static class WarningMusicInstaller
{
    /// <summary>Warning 1 (GDD § 12): el estado crítico de oxígeno o energía, sostenido.</summary>
    public const string OxygenClipPath = "Assets/Audio/Music/warning_1_loop.wav";

    /// <summary>Warning 3 (GDD § 12): el monstruo muy cerca. Warning 2 comparte enlace con este en el GDD.</summary>
    public const string MonsterClipPath = "Assets/Audio/Music/warning_3_loop.wav";

    [MenuItem("Tools/Rover-Dive/Audio/Importar música de aviso crítico")]
    public static void ConfigureClips()   // idempotente: reescribe los mismos valores
    {
        ConfigureClip(OxygenClipPath);
        ConfigureClip(MonsterClipPath);
    }

    private static void ConfigureClip(string path)
    {
        AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
        {
            Debug.LogError("WarningMusicInstaller: no se pudo importar " + path);
            return;
        }

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.PCM;
        settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
        settings.sampleRateOverride = 44100;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;

        importer.forceToMono = false;
        importer.loadInBackground = false;
        importer.SaveAndReimport();
    }
}