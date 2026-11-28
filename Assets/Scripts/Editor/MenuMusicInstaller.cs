using UnityEditor;
using UnityEngine;

/// <summary>
/// S6-01 — Clip de la música de la pantalla de arranque (GDD § 12, «Menu Music»). Deja la importación en
/// PCM 44.1 kHz estéreo con precarga: es música en bucle, y el PCM evita el hueco que el codificador de
/// Vorbis deja en el empalme. Sigue el patrón de <c>AlarmClipInstaller</c>: re-ejecutable, nunca edita el
/// YAML a mano.
/// <para>
/// Aquí no hay instalación en escena a propósito: la pantalla de arranque nace en runtime
/// (<see cref="StartMenuHost"/> se crea con <c>AddComponent</c> antes de cargar la escena), así que el clip
/// se carga desde su carpeta Resources en <see cref="StartMenuMusic"/>.
/// </para>
/// </summary>
public static class MenuMusicInstaller
{
    /// <summary>Clip del diseño (GDD § 12, «Menu Soundtrack»): 2:04.5, del FLAC del diseño a 44.1 kHz.</summary>
    public const string ClipPath = "Assets/Resources/Music/menu_soundtrack.wav";

    [MenuItem("Tools/Rover-Dive/Audio/Importar música del menú")]
    public static void ConfigureClip()   // idempotente: reescribe los mismos valores
    {
        AudioImporter importer = AssetImporter.GetAtPath(ClipPath) as AudioImporter;
        if (importer == null)
        {
            Debug.LogError("MenuMusicInstaller: no se pudo importar " + ClipPath);
            return;
        }

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.PCM;
        settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
        settings.sampleRateOverride = 44100;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;

        // Música: conserva el estéreo del diseño (no es un efecto puntual, que sí se aplana a mono).
        importer.forceToMono = false;
        importer.loadInBackground = false;
        importer.SaveAndReimport();
    }
}