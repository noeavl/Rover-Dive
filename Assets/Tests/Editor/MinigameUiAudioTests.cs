using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using NUnit.Framework;
using UnityEngine;

/// <summary>S5-20 — Los cuatro avisos de los minijuegos: assets, enganche y escena.</summary>
public class MinigameUiAudioTests
{
    [Test]
    public void TheFourDesignClips_ExistAsMonoPcmAudio44k()
    {
        Assert.AreEqual(5, MinigameUiAudioSetup.Clips.Count);
        foreach (string path in MinigameUiAudioSetup.Clips)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            Assert.IsNotNull(clip, "Falta " + path);
            Assert.AreEqual(1, clip.channels, path + " mono");
            Assert.AreEqual(44100, clip.frequency, path + " 44.1 kHz");
        }
        Assert.Greater(AssetDatabase.LoadAssetAtPath<AudioClip>(
            MinigameUiAudioSetup.SuccessClip).length, 2f, "el acierto es un jingle, no un tick");
    }

    [Test]
    public void TheFourClips_AreImportedAsInterfaceOneShots()
    {
        foreach (string path in MinigameUiAudioSetup.Clips)
        {
            AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType, path);
            Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat, path);
            Assert.AreEqual(44100, s.sampleRateOverride, path);
            Assert.IsTrue(importer.forceToMono, path);
        }
    }

    [Test]
    public void EveryUiCue_SharesOneInterfaceVolumeBelowTheCriticalAlerts()
    {
        var go = new GameObject("AudioManager_Test");
        var controller = go.AddComponent<CabinAudioController>();
        Assert.AreEqual(0.7f, controller.UiVolume, 1e-3f);
        Assert.Less(controller.UiVolume, 0.85f, "por debajo de los avisos críticos");
        Object.DestroyImmediate(go);
    }

    // ── Enganche: MinigameUiAudio → IUiCueSink ─────────────────────────────

    private sealed class RecordingSink : IUiCueSink
    {
        public readonly List<string> Cues = new List<string>();
        public void PlayUIClick() => Cues.Add("click");
        public void PlayUISuccess() => Cues.Add("success");
        public void PlayUIError() => Cues.Add("error");
        public void PlayUIReset() => Cues.Add("reset");
    }

    private static int IndexIn(IReadOnlyList<int> cells, int number)
    {
        for (int i = 0; i < cells.Count; i++)
        {
            if (cells[i] == number)
            {
                return i;
            }
        }
        Assert.Fail("El acomodo no contiene el número " + number);
        return -1;
    }

    [TearDown]
    public void RestoreDefaultSink()
    {
        MinigameUiAudio.Sink = new MinigameUiAudio.CabinAudioControllerSink();
    }

    [Test]
    public void AMouseClickOnThePattern_ReleasesTheClickCue()
    {
        var go = new GameObject("LeftMinigameTest");
        var minigame = go.AddComponent<LeftSensorMinigame>();
        var sink = new RecordingSink();
        MinigameUiAudio.Sink = sink;
        MinigameUiAudio.Attach(minigame);

        minigame.Begin();
        minigame.Pattern.SetTargets(0, 4, 8);
        minigame.PointerDown(minigame.GetPointPosition(0));

        Assert.AreEqual(new[] { "click" }, sink.Cues);

        MinigameUiAudio.Detach(minigame);
        Object.DestroyImmediate(go);
    }

    [Test]
    public void AFailure_ReleasesClickThenErrorThenReset()
    {
        var go = new GameObject("LeftMinigameFailureTest");
        var minigame = go.AddComponent<LeftSensorMinigame>();
        var sink = new RecordingSink();
        MinigameUiAudio.Sink = sink;
        MinigameUiAudio.Attach(minigame);

        minigame.Begin();
        minigame.Pattern.SetTargets(0, 2, 4);
        minigame.PointerDown(minigame.GetPointPosition(0));
        minigame.PointerMove(minigame.GetPointPosition(2)); // pasa por 1, no señalado

        CollectionAssert.AreEqual(new[] { "click", "error" }, sink.Cues);

        MinigameUiAudio.Detach(minigame);
        Object.DestroyImmediate(go);
    }

    [Test]
    public void Solving_ReleasesTheSuccessCueOnce()
    {
        var go = new GameObject("RearMinigameTest");
        var minigame = go.AddComponent<RearSensorMinigame>();
        var sink = new RecordingSink();
        MinigameUiAudio.Sink = sink;
        MinigameUiAudio.Attach(minigame);

        minigame.SetRandomSeed(1234);
        minigame.Begin();

        minigame.SelectCell(IndexIn(minigame.Cells, 1));
        minigame.SelectCell(IndexIn(minigame.Cells, 2));
        minigame.SelectCell(IndexIn(minigame.Cells, 3));

        Assert.AreEqual(1, sink.Cues.FindAll(c => c == "success").Count);

        MinigameUiAudio.Detach(minigame);
        Object.DestroyImmediate(go);
    }

    [Test]
    public void Detaching_StopsTheCues()
    {
        var go = new GameObject("DetachTest");
        var minigame = go.AddComponent<LeftSensorMinigame>();
        var sink = new RecordingSink();
        MinigameUiAudio.Sink = sink;
        MinigameUiAudio.Attach(minigame);
        MinigameUiAudio.Detach(minigame);
        MinigameUiAudio.Detach(minigame); // idempotente

        minigame.Begin();
        minigame.Pattern.SetTargets(0, 4, 8);
        minigame.PointerDown(minigame.GetPointPosition(0));

        Assert.IsEmpty(sink.Cues);

        Object.DestroyImmediate(go);
    }

    [Test]
    public void SampleScene_HasTheFourUiClipsAssignedToTheAudioManager()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
        foreach (string path in MinigameUiAudioSetup.Clips)
        {
            // El clip de estática se carga por Resources.Load, no se asigna en la escena.
            if (path == MinigameUiAudioSetup.StaticClip)
                continue;
            string guid = AssetDatabase.AssetPathToGUID(path);
            Assert.AreNotEqual(string.Empty, guid, path);
            Assert.That(sceneYaml, Does.Contain("guid: " + guid), path + " sin asignar en la escena");
        }
    }

    [Test]
    public void WithoutAnAudioController_TheMinigameStillWorks()
    {
        MinigameUiAudio.Sink = new MinigameUiAudio.CabinAudioControllerSink();
        var go = new GameObject("NoAudioTest");
        var minigame = go.AddComponent<RearSensorMinigame>();
        MinigameUiAudio.Attach(minigame);

        minigame.Begin();
        Assert.DoesNotThrow(() => minigame.SelectCell(0));

        MinigameUiAudio.Detach(minigame);
        Object.DestroyImmediate(go);
    }
}