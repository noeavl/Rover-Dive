using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>S5-19 — La estática de interferencia: clip del diseño, importación y escena.</summary>
public class InterferenceStaticTests
{
    [Test]
    public void DesignClip_ExistsAsMonoPcmAudio44k()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(InterferenceStaticInstaller.ClipPath);
        Assert.IsNotNull(clip, "Falta " + InterferenceStaticInstaller.ClipPath);
        Assert.AreEqual(1, clip.channels, "mono");
        Assert.AreEqual(44100, clip.frequency, "44.1 kHz");
        Assert.Greater(clip.length, 8f, "la estática del diseño dura 12 s, no es un tick");
    }
}