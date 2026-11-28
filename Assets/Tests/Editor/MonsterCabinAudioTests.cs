using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>S5-10 — Clips de monstruo y cabina: existen, son mono PCM 44.1 kHz y el instalador los deja como one-shot.</summary>
public class MonsterCabinAudioTests
{
    [Test]
    public void DesignClips_ExistAsMonoPcmAudio44k()
    {
        AssertClip(MonsterCabinAudioInstaller.ClipImpactPath, 2.5f);
        AssertClip(MonsterCabinAudioInstaller.ClipSuffocatingPath, 180f);
        AssertClip(MonsterCabinAudioInstaller.ClipDeathPath, 6f);
    }

    [Test]
    public void ConfigureClips_LeavesTheImporterAsSfxOneShot()
    {
        MonsterCabinAudioInstaller.ConfigureClips();   // idempotente: reescribe los mismos valores

        AssertImporter(MonsterCabinAudioInstaller.ClipImpactPath);
        AssertImporter(MonsterCabinAudioInstaller.ClipSuffocatingPath);
        AssertImporter(MonsterCabinAudioInstaller.ClipDeathPath);
    }

    // ── Utilidades ─────────────────────────────────────────────────────────

    private static void AssertClip(string path, float minSeconds)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        Assert.IsNotNull(clip, "Falta " + path);
        Assert.AreEqual(1, clip.channels, path + " debe ser mono");
        Assert.AreEqual(44100, clip.frequency, path + " debe ser 44.1 kHz");
        Assert.Greater(clip.length, minSeconds, path + " dura más de " + minSeconds + " s");
    }

    private static void AssertImporter(string path)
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