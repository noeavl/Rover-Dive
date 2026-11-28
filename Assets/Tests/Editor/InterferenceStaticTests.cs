using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

/// <summary>S5-19 — La estática de interferencia: clip, mezcla, enganche y escena.</summary>
public class InterferenceStaticTests
{
    private const BindingFlags AnyInstance =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    // ── Task 1: clip del diseño ────────────────────────────────────────────

    [Test]
    public void DesignClip_ExistsAsMonoPcmAudio44k()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(InterferenceStaticInstaller.ClipPath);
        Assert.IsNotNull(clip, "Falta " + InterferenceStaticInstaller.ClipPath);
        Assert.AreEqual(1, clip.channels, "mono");
        Assert.AreEqual(44100, clip.frequency, "44.1 kHz");
        Assert.Greater(clip.length, 8f, "la estática del diseño dura 12 s, no es un tick");
    }

    // ── Task 2: SetInterference — fuente dedicada en bucle ─────────────────

    [Test]
    public void InterferenceActive_PlaysTheDesignClipInLoop_AboveEngineAndBelowAlerts()
    {
        var go = new GameObject("Audio_S5-19_Test");
        var c = go.AddComponent<CabinAudioController>();
        AssignStaticClip(c, LoadDesignClip());

        c.SetInterference(true);
        AudioSource v = InterferenceVoice(c);
        Assert.IsNotNull(v, "activar debe prender la voz de la estática");
        Assert.AreEqual(LoadDesignClip(), v.clip, "debe sonar el clip del diseño");
        Assert.IsTrue(v.loop, "la estática es un bucle mientras dura la interferencia");
        Assert.AreEqual(c.InterferenceVolume, v.volume, 1e-3f);
        Assert.Greater(c.InterferenceVolume, ReadVolume(c, "engineVolume"), "por encima del motor");
        Assert.Greater(c.InterferenceVolume, ReadVolume(c, "ambientVolume"), "por encima del ambiente");
        Assert.Less(c.InterferenceVolume, ReadVolume(c, "alarmVolume"), "por debajo de la alarma");
        Assert.Less(c.InterferenceVolume, ReadVolume(c, "deathVolume"), "por debajo de la muerte");
        Object.DestroyImmediate(go);
    }

    [Test]
    public void InterferenceEnds_StopsTheStatic_InsteadOfRinging()
    {
        var go = new GameObject("Audio_S5-19_Test");
        var c = go.AddComponent<CabinAudioController>();
        AssignStaticClip(c, LoadDesignClip());

        c.SetInterference(true);
        c.SetInterference(false);
        AudioSource v = InterferenceVoice(c);
        Assert.IsFalse(v.isPlaying, "al terminar la interferencia la estática corta");
        Object.DestroyImmediate(go);
    }

    [Test]
    public void ReenteringTheRadius_ReusesOneVoice_AndNeverStacks()
    {
        var go = new GameObject("Audio_S5-19_Test");
        var c = go.AddComponent<CabinAudioController>();
        AssignStaticClip(c, LoadDesignClip());

        c.SetInterference(true);
        AudioSource first = InterferenceVoice(c);
        c.SetInterference(false);
        c.SetInterference(true);   // reentrada rápida (jitter en el borde)
        Assert.AreSame(first, InterferenceVoice(c), "una sola voz en serie");
        Assert.AreEqual(1, CountSourcesUsing(c, LoadDesignClip()), "no se encima otra voz");
        Object.DestroyImmediate(go);
    }

    [Test]
    public void CallingActiveTwiceWhilePlaying_DoesNotRestartTheLoop()
    {
        var go = new GameObject("Audio_S5-19_Test");
        var c = go.AddComponent<CabinAudioController>();
        AssignStaticClip(c, LoadDesignClip());

        c.SetInterference(true);
        AudioSource v = InterferenceVoice(c);
        // Se fija una posición de reproducción no nula: en batchmode el reloj de audio no avanza, así
        // que sin esto el test sería vacuo (0 == 0). Con el guard, la 2ª llamada no la rebobina.
        v.time = 1f;
        float timeBefore = v.time;
        c.SetInterference(true);   // el watcher llama esto cada frame mientras está cerca
        Assert.AreEqual(timeBefore, v.time, 1e-3f,
            "SetInterference(true) repetido no debe rebobinar el clip a 0 (stutter 60x/s)");
        Object.DestroyImmediate(go);
    }

    [Test]
    public void InterferenceSource_RoutesToTheSfxGroup_LikeTheRestOfTheInterface()
    {
        var root = new GameObject("Root");
        var c = NewAudioController(root);
        AssignStaticClip(c, LoadDesignClip());
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer");
        Assert.IsNotNull(mixer, "falta el mixer del proyecto");
        AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
        Assert.Greater(groups.Length, 0, "el mixer debe tener un grupo SFX");
        AssignSfxGroup(c, groups[0]);

        c.SetInterference(true);
        AudioSource v = InterferenceVoice(c);
        Assert.AreEqual(groups[0], v.outputAudioMixerGroup, "debe ir al grupo SFX");
        Assert.AreEqual(0f, v.spatialBlend, 1e-3f, "es un sonido de interfaz, no del mundo");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void SampleScene_HasTheStaticClipAssignedToTheAudioManager()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
        string guid = AssetDatabase.AssetPathToGUID(InterferenceStaticInstaller.ClipPath);
        Assert.AreNotEqual(string.Empty, guid, InterferenceStaticInstaller.ClipPath);
        Assert.That(sceneYaml, Does.Contain("staticInterferenceClip:"), "staticInterferenceClip sin serializar en la escena");
        Assert.That(sceneYaml, Does.Contain("guid: " + guid), "staticInterferenceClip sin asignar en la escena");
    }

    [Test]
    public void SampleScene_HasTheInterferenceWatcherInstalled()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
        string guid = AssetDatabase.AssetPathToGUID("Assets/Scripts/Monster/MonsterInterferenceWatcher.cs");
        Assert.AreNotEqual(string.Empty, guid, "falta el .meta del watcher");
        Assert.That(sceneYaml, Does.Contain("guid: " + guid),
            "MonsterInterferenceWatcher sin instalar en la escena: la estática nunca sonaría");
    }

    // ── Task 3: MonsterInterferenceWatcher — gancho de cercanía ────────────

    [Test]
    public void MonsterInsideRadius_TurnsTheStaticOn()
    {
        var root = new GameObject("Root");
        var c = NewAudioController(root);
        AssignStaticClip(c, LoadDesignClip());
        var w = NewWatcher(root, new Vector3(5f, 0f, 0f), Vector3.zero, 15f);

        w.Evaluate();

        Assert.IsTrue(InterferenceVoice(c).isPlaying, "monstruo dentro del radio → estática");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void MonsterOutsideRadius_TurnsTheStaticOff()
    {
        var root = new GameObject("Root");
        var c = NewAudioController(root);
        AssignStaticClip(c, LoadDesignClip());
        var w = NewWatcher(root, new Vector3(50f, 0f, 0f), Vector3.zero, 15f);

        w.Evaluate();

        Assert.IsFalse(HasVoice(c), "monstruo fuera del radio → sin estática");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void MonsterExactlyAtTheRadius_CountsAsNear()
    {
        Assert.IsTrue(MonsterInterferenceWatcher.IsWithinCabin(
            new Vector3(15f, 0f, 0f), Vector3.zero, 15f), "el borde exacto cuenta como dentro");
    }

    [Test]
    public void NoMonsterInScene_StaysSilent_AndDoesNotThrow()
    {
        var root = new GameObject("Root");
        NewAudioController(root);   // hay audio, pero no hay monstruo
        var w = NewWatcher(root, null, Vector3.zero, 15f);

        Assert.DoesNotThrow(w.Evaluate);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void MonsterPresent_NoVehicle_StaysSilent_AndDoesNotThrow()
    {
        var root = new GameObject("Root");
        NewAudioController(root);   // hay audio y hay monstruo, pero no hay vehículo (tutorial)
        var w = NewWatcher(root, new Vector3(1f, 0f, 0f), null, 15f);

        Assert.DoesNotThrow(w.Evaluate);
        Assert.IsFalse(HasVoice(CabinAudioController.Instance),
            "sin vehículo no hay cercanía que valga: la estática se queda muda");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void NoAudioController_EvaluateDoesNotThrow()
    {
        ClearSingleton();
        var root = new GameObject("Root");
        var w = NewWatcher(root, new Vector3(1f, 0f, 0f), Vector3.zero, 15f);

        Assert.DoesNotThrow(w.Evaluate);
        Object.DestroyImmediate(root);
    }

    // ── Utilidades ─────────────────────────────────────────────────────────

    private static CabinAudioController NewAudioController(GameObject root)
    {
        var go = new GameObject("Audio_S5-19_Test");
        go.transform.SetParent(root.transform, false);
        var controller = go.AddComponent<CabinAudioController>();
        if (CabinAudioController.Instance != controller)
        {
            InvokeAwake(controller);
        }
        return controller;
    }

    private static void InvokeAwake(CabinAudioController controller)
    {
        MethodInfo awake = typeof(CabinAudioController).GetMethod("Awake", AnyInstance);
        awake.Invoke(controller, null);
    }

    private static void ClearSingleton()
    {
        typeof(CabinAudioController)
            .GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)
            .SetValue(null, null);
    }

    private static AudioClip LoadDesignClip() =>
        AssetDatabase.LoadAssetAtPath<AudioClip>(InterferenceStaticInstaller.ClipPath);

    private static void AssignStaticClip(CabinAudioController controller, AudioClip clip)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("staticInterferenceClip").objectReferenceValue = clip;
        serialized.ApplyModifiedProperties();
    }

    private static void AssignSfxGroup(CabinAudioController controller, AudioMixerGroup group)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("sfxGroup").objectReferenceValue = group;
        serialized.ApplyModifiedProperties();
    }

    private static AudioSource InterferenceVoice(CabinAudioController controller) =>
        (AudioSource)typeof(CabinAudioController)
            .GetField("interferenceSource", AnyInstance)
            .GetValue(controller);

    private static bool HasVoice(CabinAudioController controller)
    {
        AudioSource v = InterferenceVoice(controller);
        return v != null && v.isPlaying;
    }

    private static MonsterInterferenceWatcher NewWatcher(
        GameObject root, Vector3? monster, Vector3? vehicle, float radius)
    {
        var go = new GameObject("Watcher_S5-19_Test");
        go.transform.SetParent(root.transform, false);
        var watcher = go.AddComponent<MonsterInterferenceWatcher>();
        watcher.InterferenceRadius = radius;

        if (monster.HasValue)
        {
            var monsterGO = new GameObject("Monster_Test");
            monsterGO.transform.SetParent(root.transform, false);
            monsterGO.transform.position = monster.Value;
            monsterGO.AddComponent<Rigidbody>();
            watcher.Monster = monsterGO.AddComponent<MonsterController>();
        }

        if (vehicle.HasValue)
        {
            var vehicleGO = new GameObject("Vehicle_Test");
            vehicleGO.transform.SetParent(root.transform, false);
            vehicleGO.transform.position = vehicle.Value;
            vehicleGO.AddComponent<Rigidbody>();
            watcher.Vehicle = vehicleGO.AddComponent<VehicleMovementController>();
        }

        return watcher;
    }

    private static float ReadVolume(CabinAudioController controller, string field) =>
        (float)typeof(CabinAudioController)
            .GetField(field, AnyInstance)
            .GetValue(controller);

    private static int CountSourcesUsing(CabinAudioController controller, AudioClip clip)
    {
        int count = 0;
        foreach (AudioSource source in controller.GetComponents<AudioSource>())
        {
            if (source.clip == clip) count++;
        }
        return count;
    }
}