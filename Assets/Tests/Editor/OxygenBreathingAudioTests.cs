using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

/// <summary>S6-08 — La respiración del oxígeno crítico: clip, instalador y enganche al umbral.</summary>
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
        Assert.That(sceneYaml, Does.Contain("breathingVolume: 0.7"),
            "el fader de la escena debe quedar en 0.70: por encima del ambiente y del motor, por debajo de la alarma");
    }

    // ── Task 2: el estado crítico y su respiración ───────────────────────

    [Test]
    public void CrossingTheThreshold_PlaysTheDesignClipInLoop()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);   // en EditMode AddComponent no ejecuta Awake: se invoca el real y se afirma el singleton
        AssignClip(audio, LoadDesignClip());
        VehicleOxygenController oxygen = NewOxygen();   // 1000 u, umbral 200 u

        oxygen.Tick(1601f);                              // 199.5 u: cruza el umbral

        AudioSource voice = Voice(audio);
        Assert.IsNotNull(voice, "cruzar el umbral debe prender la respiración");
        Assert.IsTrue(voice.isPlaying, "la respiración debe estar sonando al cruzar el umbral");
        Assert.AreEqual(LoadDesignClip(), voice.clip, "debe sonar el clip del diseño");
        Assert.IsTrue(voice.loop, "es un estado sostenido, no un aviso puntual");
        Assert.AreEqual(audio.BreathingVolume, voice.volume, 1e-3f);

        Object.DestroyImmediate(oxygen.gameObject);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void ActiveTwiceWhilePlaying_DoesNotRestartTheLoop()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();
        AssignClip(audio, LoadDesignClip());

        audio.SetCriticalBreathing(true);
        AudioSource voice = Voice(audio);
        voice.time = 1f;                    // semilla: en batchmode el reloj de audio no avanza
        float before = voice.time;

        audio.SetCriticalBreathing(true);   // un observador que consulta el estado cada frame
        Assert.AreEqual(before, voice.time, 1e-3f,
            "repetir SetCriticalBreathing(true) no debe rebobinar el bucle (stutter 60×/s)");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void LeavingTheCriticalState_StopsTheBreathing()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();
        AssignClip(audio, LoadDesignClip());

        audio.SetCriticalBreathing(true);
        Assert.IsTrue(Voice(audio).isPlaying, "la respiración debía estar sonando antes de salir");
        audio.SetCriticalBreathing(false);

        Assert.IsFalse(Voice(audio).isPlaying, "al terminar el estado la respiración se corta");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void ReenteringTheCriticalState_ReusesOneVoice_AndNeverStacks()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();
        AssignClip(audio, LoadDesignClip());

        audio.SetCriticalBreathing(true);
        AudioSource first = Voice(audio);
        audio.SetCriticalBreathing(false);
        audio.SetCriticalBreathing(true);   // reintento / re-entrada rápida al estado

        Assert.AreSame(first, Voice(audio), "una sola voz en serie");
        Assert.AreEqual(1, CountSourcesUsing(audio, LoadDesignClip()), "no se encima otra voz");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void DeathAtZero_CutsTheBreathingBeforeTheDeathHit()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);   // en EditMode AddComponent no ejecuta Awake: se invoca el real y se afirma el singleton
        AssignClip(audio, LoadDesignClip());
        VehicleOxygenController oxygen = NewOxygen();

        oxygen.Tick(1601f);   // entra en crítico y suena
        Assert.IsTrue(Voice(audio).isPlaying, "la respiración debía estar sonando al morir");
        oxygen.Tick(400f);    // 199.5 → 0: muere

        Assert.AreEqual(0f, oxygen.CurrentOxygen, 1e-3f);
        Assert.IsFalse(Voice(audio).isPlaying, "la respiración no debe seguir sonando sobre la muerte");

        Object.DestroyImmediate(oxygen.gameObject);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void WithoutTheDesignClip_FallsBackToThePlaceholder()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();

        Assert.DoesNotThrow(() => audio.SetCriticalBreathing(true));
        AudioSource voice = Voice(audio);
        Assert.IsNotNull(voice.clip, "sin clip instalado sigue sonando el provisional, no silencio");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void ThresholdCrossed_WithoutAudioController_DoesNotThrow()
    {
        ClearSingleton();

        VehicleOxygenController oxygen = NewOxygen();
        Assert.DoesNotThrow(() => oxygen.Tick(1601f), "sin audio en escena la partida sigue corriendo");

        Object.DestroyImmediate(oxygen.gameObject);
    }

    [Test]
    public void Volumes_BreathingBelowTheAlarmAndAboveAmbientAndEngine()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();

        Assert.AreEqual(0.70f, audio.BreathingVolume, 1e-3f);
        Assert.Greater(audio.BreathingVolume, audio.AmbientVolume, "por encima del ambiente");
        Assert.Greater(audio.BreathingVolume, audio.EngineVolume, "por encima del motor");
        Assert.Less(audio.BreathingVolume, ReadVolume(audio, "alarmVolume"), "por debajo de la alarma");
        Assert.Less(audio.BreathingVolume, ReadVolume(audio, "deathVolume"), "por debajo de la muerte");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void BreathingSource_RoutesToTheSfxGroup_LikeTheRestOfTheInterface()
    {
        var root = new GameObject("Audio_S6-08_Test");
        var audio = root.AddComponent<CabinAudioController>();
        AssignClip(audio, LoadDesignClip());

        // El grupo SFX real: sin él la aserción sería null == null y no probaría nada.
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer");
        Assert.IsNotNull(mixer, "falta el mixer del proyecto");
        AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
        Assert.Greater(groups.Length, 0, "el mixer debe tener un grupo SFX");
        AssignSfxGroup(audio, groups[0]);

        audio.SetCriticalBreathing(true);
        AudioSource voice = Voice(audio);
        Assert.AreEqual(groups[0], voice.outputAudioMixerGroup, "la respiración debe ir al grupo SFX");
        Assert.AreEqual(0f, voice.spatialBlend, 1e-3f, "es un sonido de cabina, no del mundo");

        Object.DestroyImmediate(root);
    }

    // ── Utilidades ────────────────────────────────────────────────────────

    /// <summary>Aísla las pruebas: un fallo no debe dejar un `Instance` viejo que haga destruir el siguiente controlador.</summary>
    [TearDown]
    public void TearDown()
    {
        if (CabinAudioController.Instance != null)
            Object.DestroyImmediate(CabinAudioController.Instance.gameObject);
        ClearSingleton();
    }

    /// <summary>
    /// Ejecuta el `Awake` real del controlador: en EditMode `AddComponent` no lo llama, y las pruebas que
    /// pasan por `VehicleOxygenController.UpdateCriticalState()` necesitan el singleton. Afirma el
    /// resultado para que romper `Awake` en el futuro no deje la suite en verde.
    /// </summary>
    private static void EnsureAwake(CabinAudioController controller)
    {
        if (CabinAudioController.Instance != controller)
        {
            typeof(CabinAudioController)
                .GetMethod("Awake", System.Reflection.BindingFlags.Instance |
                                    System.Reflection.BindingFlags.NonPublic)
                .Invoke(controller, null);
        }

        Assert.AreSame(controller, CabinAudioController.Instance,
            "Awake debe publicar el controlador como singleton de audio");
    }

    private static void ClearSingleton() =>
        typeof(CabinAudioController)
            .GetProperty("Instance", System.Reflection.BindingFlags.Public |
                                     System.Reflection.BindingFlags.Static)
            .SetValue(null, null);

    private static AudioClip LoadDesignClip() =>
        AssetDatabase.LoadAssetAtPath<AudioClip>(OxygenBreathingInstaller.ClipPath);

    /// <summary>Tanque de 1000 u con umbral en 200 u y sin incrementos: 1601 s lo dejan en 199.5 u.</summary>
    private static VehicleOxygenController NewOxygen()
    {
        var go = new GameObject("Oxygen_S6-08_Test");
        var oxygen = go.AddComponent<VehicleOxygenController>();
        VehicleStorageConfig config = VehicleStorageConfig.CreateDefault();
        config.oxygenCapacity = 1000f;
        config.oxygenIncrementMinSeconds = 100000f;
        config.oxygenIncrementMaxSeconds = 100000f;
        oxygen.Config = config;
        oxygen.RandomRange = (min, max) => 100000f;
        oxygen.Initialize();
        return oxygen;
    }

    private static void AssignClip(CabinAudioController controller, AudioClip clip)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("breathingClip").objectReferenceValue = clip;
        serialized.ApplyModifiedProperties();
    }

    private static void AssignSfxGroup(CabinAudioController controller, AudioMixerGroup group)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("sfxGroup").objectReferenceValue = group;
        serialized.ApplyModifiedProperties();
    }

    private static AudioSource Voice(CabinAudioController controller) =>
        (AudioSource)typeof(CabinAudioController)
            .GetField("breathingSource", System.Reflection.BindingFlags.Instance |
                                         System.Reflection.BindingFlags.NonPublic)
            .GetValue(controller);

    private static float ReadVolume(CabinAudioController controller, string field) =>
        (float)typeof(CabinAudioController)
            .GetField(field, System.Reflection.BindingFlags.Instance |
                              System.Reflection.BindingFlags.NonPublic)
            .GetValue(controller);

    private static int CountSourcesUsing(CabinAudioController controller, AudioClip clip)
    {
        int count = 0;
        foreach (AudioSource source in controller.GetComponents<AudioSource>())
            if (source.clip == clip) count++;
        return count;
    }
}