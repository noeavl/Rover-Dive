using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>S6-07 — La alarma del sistema: clip del diseño, instalador y disparo.</summary>
public class AlarmAudioTests
{
    // ── Task 1: clip e instalador ────────────────────────────────────────

    [Test]
    public void DesignClip_IsMonoPcm44k_AndPunctual()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AlarmClipInstaller.ClipPath);
        Assert.IsNotNull(clip, "Falta " + AlarmClipInstaller.ClipPath);
        Assert.AreEqual(1, clip.channels, "mono");
        Assert.AreEqual(44100, clip.frequency, "44.1 kHz");
        Assert.Greater(clip.length, 4.0f, "el clip del diseño dura 4.25 s");
        Assert.Less(clip.length, 4.5f, "es un aviso puntual, no una cama de minutos");
    }

    [Test]
    public void DesignClip_IsNormalizedBelowFullScale()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AlarmClipInstaller.ClipPath);
        var data = new float[clip.samples];
        Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer el clip");

        float peak = 0f;
        foreach (float sample in data) peak = Mathf.Max(peak, Mathf.Abs(sample));

        Assert.Less(peak, 0.9f, "el pico debe quedar por debajo de −1 dBFS");
    }

    [Test]
    public void ConfigureClip_LeavesTheImporterAsOneShotReady()
    {
        AlarmClipInstaller.ConfigureClip();   // idempotente: reescribe los mismos valores

        AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(AlarmClipInstaller.ClipPath);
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
    public void SampleScene_HasTheAlarmClipAssignedAtTheDesignVolume()
    {
        string scene = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
        string guid = AssetDatabase.AssetPathToGUID(AlarmClipInstaller.ClipPath);
        Assert.AreNotEqual(string.Empty, guid, AlarmClipInstaller.ClipPath);
        Assert.That(scene, Does.Contain("alarmClip: {fileID: 8300000, guid: " + guid),
            "alarmClip sin asignar en CabinAudioController");
        Assert.That(scene, Does.Contain("alarmVolume: 0.85"),
            "el fader de la alarma se queda en 0.85: es el aviso más alto");
    }
}