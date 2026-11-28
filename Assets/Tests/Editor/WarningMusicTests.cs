using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>S6-02 — La música del aviso crítico: clips del diseño, lazo, importación y enganche.</summary>
public class WarningMusicTests
{
    [Test]
    public void OxygenClip_IsTheTwoMinuteDesignPiece()
    {
        AudioClip clip = LoadDesignClip(WarningMusicInstaller.OxygenClipPath);
        Assert.AreEqual(2, clip.channels, "es música: conserva el estéreo");
        Assert.AreEqual(44100, clip.frequency, "44.1 kHz");
        Assert.Greater(clip.length, 127f, "la pieza de oxígeno dura 2:07.97");
        Assert.Less(clip.length, 129f);
    }

    [Test]
    public void MonsterClip_IsTheShortDesignLoop()
    {
        AudioClip clip = LoadDesignClip(WarningMusicInstaller.MonsterClipPath);
        Assert.AreEqual(2, clip.channels);
        Assert.AreEqual(44100, clip.frequency);
        Assert.Greater(clip.length, 19f, "el crossfade de 60 ms deja 19.14 s");
        Assert.Less(clip.length, 19.2f);
    }

    [Test]
    public void BothClips_StayUnderTheProjectPeakCeiling()
    {
        foreach (string path in new[] { WarningMusicInstaller.OxygenClipPath, WarningMusicInstaller.MonsterClipPath })
        {
            AudioClip clip = LoadDesignClip(path);
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer " + path);
            float peak = 0f;
            foreach (float sample in data) peak = Mathf.Max(peak, Mathf.Abs(sample));
            Assert.Less(peak, 0.9f, "techo del proyecto: −1 dBFS en " + path);
        }
    }

    [Test]
    public void BothClips_LoopWithoutAClick()
    {
        // warning_1 termina en silencio; warning_3 cierra con crossfade: en los dos el salto
        // de empalme debe ser un paso normal de muestra, no un transitorio.
        foreach (string path in new[] { WarningMusicInstaller.OxygenClipPath, WarningMusicInstaller.MonsterClipPath })
        {
            AudioClip clip = LoadDesignClip(path);
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0));
            int ch = clip.channels;
            Assert.Less(Mathf.Abs(data[0] - data[data.Length - ch]), 0.05f,
                "el empalme de " + path + " no puede oírse");
        }
    }

    [Test]
    public void ConfigureClips_LeavesBothImportersReadyForASeamlessLoop()
    {
        WarningMusicInstaller.ConfigureClips();   // idempotente

        foreach (string path in new[] { WarningMusicInstaller.OxygenClipPath, WarningMusicInstaller.MonsterClipPath })
        {
            AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.IsNotNull(importer, "el clip debe existir: " + path);
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType);
            Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat, "PCM: el lazo no lleva hueco de codificador");
            Assert.AreEqual(AudioSampleRateSetting.OverrideSampleRate, s.sampleRateSetting);
            Assert.AreEqual(44100, s.sampleRateOverride);
            Assert.IsTrue(s.preloadAudioData);
            Assert.IsFalse(importer.forceToMono, "la música no se aplana a mono");
        }
    }

    private static AudioClip LoadDesignClip(string path)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        Assert.IsNotNull(clip, "Falta " + path);
        return clip;
    }
}