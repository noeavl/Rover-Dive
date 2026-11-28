using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>S6-08 — La respiración del oxígeno crítico: clip del diseño, instalador y enganche al umbral.</summary>
public class OxygenBreathingAudioTests
{
    // ── Task 1: clip e instalador ─────────────────────────────────────────

    [Test]
    public void DesignClip_ExistsAsMonoPcmAudio44k()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(OxygenBreathingInstaller.ClipPath);
        Assert.IsNotNull(clip, "Falta " + OxygenBreathingInstaller.ClipPath);
        Assert.AreEqual(1, clip.channels, "mono");
        Assert.AreEqual(44100, clip.frequency, "44.1 kHz");
        Assert.Greater(clip.length, 8f, "la respiración del diseño dura 8.3 s, no es un tick");
        Assert.Less(clip.length, 9f, "no es una cama de minutos: es el jadeo del estado crítico");
    }

    [Test]
    public void DesignClip_IsNormalizedBelowFullScale()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(OxygenBreathingInstaller.ClipPath);
        var data = new float[clip.samples];
        Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer el clip");

        float peak = 0f;
        for (int i = 0; i < data.Length; i++)
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));

        Assert.Less(peak, 0.9f, "el pico debe quedar por debajo de −1 dBFS");
    }

    [Test]
    public void ConfigureClip_LeavesTheImporterAsLoopReadySfx()
    {
        OxygenBreathingInstaller.ConfigureClip();   // idempotente: reescribe los mismos valores

        AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(OxygenBreathingInstaller.ClipPath);
        Assert.IsNotNull(importer, "el clip debe existir");
        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType);
        Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat);
        Assert.AreEqual(AudioSampleRateSetting.OverrideSampleRate, s.sampleRateSetting);
        Assert.AreEqual(44100, s.sampleRateOverride);
        Assert.IsTrue(s.preloadAudioData);
        Assert.IsTrue(importer.forceToMono);
        Assert.IsFalse(importer.loadInBackground);
    }

    [Test]
    public void SampleScene_HasTheBreathingClipAssignedToTheAudioManager()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
        string guid = AssetDatabase.AssetPathToGUID(OxygenBreathingInstaller.ClipPath);
        Assert.AreNotEqual(string.Empty, guid, OxygenBreathingInstaller.ClipPath);
        Assert.That(sceneYaml, Does.Contain("breathingClip: {fileID: 8300000, guid: " + guid),
            "breathingClip sin asignar en CabinAudioController");
    }
}