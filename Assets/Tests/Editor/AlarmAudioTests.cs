using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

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

    // ── Task 2: la alarma en el controlador ──────────────────────────────

    [Test]
    public void PlayAlarm_PlaysTheDesignClipOnce_OnItsDedicatedVoice()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);
        AssignClip(audio, LoadDesignClip());

        audio.PlayAlarm();

        AudioSource voice = Voice(audio);
        Assert.IsNotNull(voice, "la alarma debe sonar en su fuente dedicada");
        Assert.AreEqual(LoadDesignClip(), voice.clip, "debe sonar el clip del diseño");
        Assert.IsFalse(voice.loop, "aviso puntual: no se repite en bucle");
        Assert.IsTrue(voice.isPlaying, "la alarma debe estar sonando");
        Assert.AreEqual(0.85f, voice.volume, 1e-3f, "volumen del diseño (0.85)");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void PlayAlarm_Twice_ReusesOneVoice_AndNeverStacks()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        AssignClip(audio, LoadDesignClip());

        audio.PlayAlarm();
        AudioSource first = Voice(audio);
        audio.PlayAlarm();

        Assert.AreSame(first, Voice(audio), "una sola voz en serie");
        Assert.AreEqual(1, CountSourcesUsing(audio, LoadDesignClip()), "no se encima otra alarma");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void WithoutTheDesignClip_StaysSilentAndDoesNotThrow()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();

        Assert.DoesNotThrow(() => audio.PlayAlarm(), "sin clip la partida sigue");
        AudioSource voice = Voice(audio);
        Assert.IsTrue(voice == null || !voice.isPlaying,
            "sin clip no suena una alarma sintetizada: esa alarma ya no existe");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void Death_CutsTheAlarmBeforeTheDeathHit()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);
        AssignClip(audio, LoadDesignClip());
        AssignDeathClip(audio, LoadDeathClip());
        VehicleOxygenController oxygen = NewOxygen();

        for (int i = 0; i < 9; i++) oxygen.Tick(10f);   // novena subida: suena la alarma
        Assert.IsTrue(Voice(audio).isPlaying, "la alarma debía estar sonando en el noveno incremento");

        oxygen.Tick(5000f);                             // el tanque llega a 0: muerte
        Assert.IsFalse(Voice(audio).isPlaying, "la alarma no debe seguir sobre el golpe de muerte");
        Assert.IsTrue(DeathVoice(audio).isPlaying, "el golpe de muerte sí debe oírse");

        Object.DestroyImmediate(oxygen.gameObject);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void Death_PlaysTheDesignClipOnAVoiceThatSurvivesTheGameOverPause()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);
        AssignDeathClip(audio, LoadDeathClip());

        audio.PlayDeath();

        AudioSource voice = DeathVoice(audio);
        Assert.IsNotNull(voice, "el golpe de muerte debe tener su propia voz");
        Assert.AreEqual(LoadDeathClip(), voice.clip, "el clip del diseño, no el provisional");
        Assert.IsTrue(voice.isPlaying, "el golpe de muerte debe estar sonando");
        Assert.IsFalse(voice.loop, "es un golpe puntual");
        Assert.AreEqual(1f, voice.volume, 1e-3f, "volumen de la muerte (1.0)");
        Assert.IsTrue(voice.ignoreListenerPause,
            "el menú de fin de partida pausa el AudioListener: el golpe tiene que seguir sonando");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void Volumes_AlarmIsTheLoudestInterfaceWarning_BelowTheDeathFader()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();

        Assert.AreEqual(0.85f, audio.AlarmVolume, 1e-3f);
        Assert.Greater(audio.AlarmVolume, audio.BreathingVolume, "por encima de la respiración");
        Assert.Greater(audio.AlarmVolume, ReadVolume(audio, "interferenceVolume"), "por encima de la estática");
        Assert.Greater(audio.AlarmVolume, audio.RadarVolume, "por encima del radar");
        Assert.Greater(audio.AlarmVolume, audio.UiVolume, "por encima de los avisos de minijuego");
        Assert.Greater(audio.AlarmVolume, ReadVolume(audio, "fluorescentVolume"), "por encima del zumbido");
        Assert.Greater(audio.AlarmVolume, audio.AmbientVolume, "por encima del ambiente");
        Assert.Greater(audio.AlarmVolume, audio.EngineVolume, "por encima del motor");
        Assert.Less(audio.AlarmVolume, ReadVolume(audio, "deathVolume"), "por debajo del golpe de muerte");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void AlarmSource_RoutesToTheSfxGroup_LikeTheRestOfTheInterface()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        AssignClip(audio, LoadDesignClip());

        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/RoverAudioMixer.mixer");
        Assert.IsNotNull(mixer, "falta el mixer del proyecto");
        AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
        Assert.Greater(groups.Length, 0, "el mixer debe tener un grupo SFX");
        AssignSfxGroup(audio, groups[0]);

        audio.PlayAlarm();
        AudioSource voice = Voice(audio);
        Assert.AreEqual(groups[0], voice.outputAudioMixerGroup, "la alarma debe ir al grupo SFX");
        Assert.AreEqual(0f, voice.spatialBlend, 1e-3f, "es un sonido de cabina, no del mundo");

        Object.DestroyImmediate(root);
    }

    // ── Utilidades ───────────────────────────────────────────────────────

    [TearDown]
    public void TearDown()
    {
        if (CabinAudioController.Instance != null)
            Object.DestroyImmediate(CabinAudioController.Instance.gameObject);
        ClearSingleton();
    }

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
        AssetDatabase.LoadAssetAtPath<AudioClip>(AlarmClipInstaller.ClipPath);

    private static AudioClip LoadDeathClip() =>
        AssetDatabase.LoadAssetAtPath<AudioClip>(AlarmClipInstaller.DeathClipPath);

    /// <summary>Tanque de 1000 u con subidas cada 10 s y sin sorpresas: nueve <c>Tick(10f)</c> son nueve incrementos.</summary>
    private static VehicleOxygenController NewOxygen()
    {
        var go = new GameObject("Oxygen_S6-07_Test");
        var oxygen = go.AddComponent<VehicleOxygenController>();
        VehicleStorageConfig config = VehicleStorageConfig.CreateDefault();
        config.oxygenCapacity = 1000f;
        config.oxygenIncrementMinSeconds = 10f;
        config.oxygenIncrementMaxSeconds = 10f;
        oxygen.Config = config;
        oxygen.RandomRange = (min, max) => 10f;
        oxygen.Initialize();
        return oxygen;
    }

    private static void AssignClip(CabinAudioController controller, AudioClip clip) =>
        Assign(controller, "alarmClip", clip);

    private static void AssignDeathClip(CabinAudioController controller, AudioClip clip) =>
        Assign(controller, "deathClip", clip);

    private static void AssignSfxGroup(CabinAudioController controller, AudioMixerGroup group) =>
        Assign(controller, "sfxGroup", group);

    private static void Assign(CabinAudioController controller, string field, Object value)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty(field).objectReferenceValue = value;
        serialized.ApplyModifiedProperties();
    }

    private static AudioSource Voice(CabinAudioController controller) =>
        (AudioSource)typeof(CabinAudioController)
            .GetField("alarmSource", System.Reflection.BindingFlags.Instance |
                                      System.Reflection.BindingFlags.NonPublic)
            .GetValue(controller);

    private static AudioSource DeathVoice(CabinAudioController controller) =>
        (AudioSource)typeof(CabinAudioController)
            .GetField("deathSource", System.Reflection.BindingFlags.Instance |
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