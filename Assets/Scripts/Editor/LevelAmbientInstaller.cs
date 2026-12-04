using UnityEditor;
using UnityEngine;

/// <summary>
/// Ambiente propio del nivel 2 (GDD § 12): importa <c>ambient_loop_2.wav</c> como loop PCM estéreo 44.1 kHz
/// con datos precargados, para que el empalme no lleve hueco de codificador. El clip no se asigna a la
/// escena: lo lleva el prefab de la Misión 2, que a su vez lo pasa al AudioManager al instalar el nivel.
/// Sigue el patrón de los demás instaladores de audio: re-ejecutable.
/// </summary>
public static class LevelAmbientInstaller
{
    /// <summary>Loop de ambiente del nivel 2.</summary>
    public const string Level2ClipPath = "Assets/Audio/Ambient/ambient_loop_2.wav";

    [MenuItem("Tools/Rover-Dive/Audio/Importar ambiente del nivel 2")]
    public static void ConfigureClip()   // idempotente: reescribe los mismos valores
    {
        AudioImporter importer = AssetImporter.GetAtPath(Level2ClipPath) as AudioImporter;
        if (importer == null)
        {
            Debug.LogError("LevelAmbientInstaller: no se pudo importar " + Level2ClipPath);
            return;
        }

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.PCM;
        settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
        settings.sampleRateOverride = 44100;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;

        importer.forceToMono = false;   // el ambiente es estéreo
        importer.loadInBackground = false;
        importer.SaveAndReimport();
    }
}