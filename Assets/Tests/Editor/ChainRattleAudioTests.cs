using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

/// <summary>S6-03 — El tintineo de la cadena del foco colgante: clips del diseño, voz, balance y disparo por física.</summary>
public class ChainRattleAudioTests
{
    private const float Dt = 0.02f;

    // ── Task 1: los clips del diseño ──────────────────────────────────────

    [Test]
    public void BothClips_AreTheTrimmedDesignRattles_InMono44100()
    {
        AssertClip(ChainRattleInstaller.Chain1ClipPath);
        AssertClip(ChainRattleInstaller.Chain2ClipPath);
    }

    [Test]
    public void BothClips_StayUnderTheProjectPeakCeiling_AndCarryNoDC()
    {
        foreach (string path in BothPaths())
        {
            AudioClip clip = Load(path);
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer " + path);

            float peak = 0f;
            double sum = 0;
            foreach (float sample in data)
            {
                peak = Mathf.Max(peak, Mathf.Abs(sample));
                sum += sample;
            }

            Assert.Less(peak, 0.71f, "techo del proyecto a −26 LUFS: −3 dBFS en " + path);
            Assert.Less(System.Math.Abs(sum / data.Length), 0.001, "el clip no puede traer DC: " + path);
        }
    }

    [Test]
    public void ConfigureClips_LeavesBothImportersAsMonoPcmSfx()
    {
        ChainRattleInstaller.ConfigureClips();   // idempotente: reescribe los mismos valores

        foreach (string path in BothPaths())
        {
            AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.IsNotNull(importer, "el clip debe existir: " + path);

            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType, path);
            Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat, path);
            Assert.AreEqual(AudioSampleRateSetting.OverrideSampleRate, s.sampleRateSetting, path);
            Assert.AreEqual(44100, s.sampleRateOverride, path);
            Assert.IsTrue(s.preloadAudioData, path);
            Assert.IsTrue(importer.forceToMono, path);
            Assert.IsFalse(importer.loadInBackground, path);
        }
    }

    // ── Utilidades ────────────────────────────────────────────────────────

    private static string[] BothPaths() => new[]
    {
        ChainRattleInstaller.Chain1ClipPath,
        ChainRattleInstaller.Chain2ClipPath
    };

    private static AudioClip Load(string path)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        Assert.IsNotNull(clip, "Falta " + path);
        return clip;
    }

    private static void AssertClip(string path)
    {
        AudioClip clip = Load(path);
        Assert.AreEqual(1, clip.channels, path + " debe ser mono");
        Assert.AreEqual(44100, clip.frequency, path + " debe ser 44.1 kHz");
        Assert.AreEqual(0.80f, clip.length, 0.01f, path + " es un tintineo de 0.80 s, no el clip de 18 s");
    }
}