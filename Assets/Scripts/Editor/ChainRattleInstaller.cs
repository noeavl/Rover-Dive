using UnityEditor;
using UnityEngine;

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