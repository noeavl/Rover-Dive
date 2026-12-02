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

        string deathGuid = AssetDatabase.AssetPathToGUID(AlarmClipInstaller.DeathClipPath);
        Assert.AreNotEqual(string.Empty, deathGuid, AlarmClipInstaller.DeathClipPath);
        Assert.That(scene, Does.Contain("deathClip: {fileID: 8300000, guid: " + deathGuid),
            "deathClip sin asignar: el golpe de muerte volvería al provisional sintetizado");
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

        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer");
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

    // ── Task 3: choques repetidos contra la misma pared ──────────────────

    [Test]
    public void ThirdHitOnTheSameWall_SoundsTheAlarmOnce()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);
        AssignClip(audio, LoadDesignClip());
        WallCrashAlarmWatcher watcher = NewWatcher();
        Collider wall = NewWall("Pared_Test");

        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 10f), "un choque no avisa");
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 11f), "dos choques no avisan");
        Assert.IsTrue(watcher.RegisterHit(wall, Vector3.forward, 3f, 12f), "el tercero dispara la alarma");

        Assert.IsTrue(Voice(audio).isPlaying, "la alarma debe estar sonando");
        Assert.AreEqual(LoadDesignClip(), Voice(audio).clip, "el mismo clip del diseño");
        Assert.AreEqual(0, watcher.Streak, "tras avisar, la cuenta vuelve a cero");

        Object.DestroyImmediate(watcher.gameObject);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void ThreeHitsOnDifferentWalls_DoNotSound()
    {
        WallCrashAlarmWatcher watcher = NewWatcher();
        Assert.IsFalse(watcher.RegisterHit(NewWall("A"), Vector3.forward, 3f, 10f));
        Assert.IsFalse(watcher.RegisterHit(NewWall("B"), Vector3.forward, 3f, 11f));
        Assert.IsFalse(watcher.RegisterHit(NewWall("C"), Vector3.forward, 3f, 12f), "no es la misma pared");
        Object.DestroyImmediate(watcher.gameObject);
    }

    [Test]
    public void ThreeHitsSpreadBeyondTheWindow_DoNotSound()
    {
        WallCrashAlarmWatcher watcher = NewWatcher();
        Collider wall = NewWall("Pared_Test");
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 0f));
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 1f));
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 20f), "20 s después ya no es una ráfaga");
        Object.DestroyImmediate(watcher.gameObject);
    }

    [Test]
    public void AfterTheBurst_ThreeMoreHitsSoundAgain()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);
        AssignClip(audio, LoadDesignClip());
        WallCrashAlarmWatcher watcher = NewWatcher();
        Collider wall = NewWall("Pared_Test");

        for (int i = 0; i < 3; i++) watcher.RegisterHit(wall, Vector3.forward, 3f, 10f + i);
        audio.StopAlarm();
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 20f), "tras sonar, la cuenta vuelve a cero");
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 21f));
        Assert.IsTrue(watcher.RegisterHit(wall, Vector3.forward, 3f, 22f), "tres choques más vuelven a avisar");

        Object.DestroyImmediate(watcher.gameObject);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void FloorRampsAndOtherBodies_AreNotWallHits()
    {
        WallCrashAlarmWatcher watcher = NewWatcher();
        Collider floor = NewWall("Suelo_Test");
        Collider monster = new GameObject("Monstruo_Test").AddComponent<BoxCollider>();
        monster.gameObject.AddComponent<Rigidbody>();

        for (int i = 0; i < 3; i++)
        {
            Assert.IsFalse(watcher.RegisterHit(floor, Vector3.up, 3f, 10f + i), "el suelo no es una pared");
            Assert.IsFalse(watcher.RegisterHit(monster, Vector3.forward, 3f, 10f + i), "el monstruo no es una pared");
        }

        Object.DestroyImmediate(monster.gameObject);
        Object.DestroyImmediate(watcher.gameObject);
    }

    [Test]
    public void DestroyedVehicle_CutsTheAlarm()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);
        AssignClip(audio, LoadDesignClip());
        VehicleTerrainGuard guard = NewGuard();
        var watcherGo = new GameObject("Watcher_S6-07_Test");
        WallCrashAlarmWatcher watcher = watcherGo.AddComponent<WallCrashAlarmWatcher>();
        watcher.Bind(guard);

        audio.PlayAlarm();
        Assert.IsTrue(Voice(audio).isPlaying, "la alarma debía estar sonando");
        guard.Destroy(VehicleDestructionCause.Aplastamiento);

        Assert.IsFalse(Voice(audio).isPlaying, "la alarma no puede seguir sobre la destrucción");
        Object.DestroyImmediate(guard.gameObject);
        Object.DestroyImmediate(watcherGo);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void ThreeHitsSpreadAcrossMoreThanTheWindow_FromTheFirstOne_DoNotSound()
    {
        WallCrashAlarmWatcher watcher = NewWatcher();
        Collider wall = NewWall("Pared_Test");
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 0f));
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 7.9f));
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 15.8f),
            "la ventana se cuenta desde el primer choque de la ráfaga, no desde el último: 0, 7.9 y 15.8 no caben en 8 s");
        Object.DestroyImmediate(watcher.gameObject);
    }

    [Test]
    public void SlowTouch_IsNotAWallHit()
    {
        WallCrashAlarmWatcher watcher = NewWatcher();
        Collider wall = NewWall("Pared_Test");
        for (int i = 0; i < 3; i++)
        {
            Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 0.1f, 10f + i), "un roce lento no es un choque");
        }

        Object.DestroyImmediate(watcher.gameObject);
    }

    [Test]
    public void RepeatingTheBurstRightAfterTheAlarm_DoesNotChainIt()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);
        AssignClip(audio, LoadDesignClip());
        WallCrashAlarmWatcher watcher = NewWatcher();
        Collider wall = NewWall("Pared_Test");

        for (int i = 0; i < 3; i++) watcher.RegisterHit(wall, Vector3.forward, 3f, 10f + i);   // suena a los 12 s
        audio.StopAlarm();                                                                    // el clip dura 4.25 s
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 13f), "13 s: todavía en rearme");
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 14f));
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 15f), "el aviso no puede encadenarse");
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 18f), "18 s: la ráfaga empieza de cero");
        Assert.IsFalse(watcher.RegisterHit(wall, Vector3.forward, 3f, 19f));
        Assert.IsTrue(watcher.RegisterHit(wall, Vector3.forward, 3f, 20f), "tras el rearme, tres choques más avisan");

        Object.DestroyImmediate(watcher.gameObject);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void DestroyingTheVehicle_CutsTheAlarm_WithoutTheWatcher()
    {
        var root = new GameObject("Audio_S6-07_Test");
        var audio = root.AddComponent<CabinAudioController>();
        EnsureAwake(audio);
        AssignClip(audio, LoadDesignClip());
        VehicleTerrainGuard guard = NewGuard();

        audio.PlayAlarm();
        Assert.IsTrue(Voice(audio).isPlaying, "la alarma debía estar sonando");
        guard.Destroy(VehicleDestructionCause.Aplastamiento);

        Assert.IsFalse(Voice(audio).isPlaying,
            "el corte tiene que estar en la ruta de destrucción, no depender de que el vigía esté instalado");
        Object.DestroyImmediate(guard.gameObject);
        Object.DestroyImmediate(root);
    }

    [Test]
    public void WithoutAudioController_DoesNotThrow()
    {
        ClearSingleton();
        WallCrashAlarmWatcher watcher = NewWatcher();
        Collider wall = NewWall("Pared_Test");

        Assert.DoesNotThrow(() =>
        {
            for (int i = 0; i < 3; i++) watcher.RegisterHit(wall, Vector3.forward, 3f, 10f + i);
        }, "sin audio en escena la partida sigue corriendo");

        Object.DestroyImmediate(watcher.gameObject);
    }

    [Test]
    public void SampleScene_HasTheWallCrashWatcherInstalled()
    {
        string scene = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
        string guid = AssetDatabase.AssetPathToGUID("Assets/Scripts/Audio/WallCrashAlarmWatcher.cs");
        Assert.AreNotEqual(string.Empty, guid);
        Assert.That(scene, Does.Contain("guid: " + guid), "el vigía debe estar en la escena, no solo en las pruebas");
        Assert.That(scene, Does.Contain("hitsToWarn: 3"), "los valores con los que se calibró la HU");
        Assert.That(scene, Does.Contain("burstWindowSeconds: 8"), "ventana de ráfaga");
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

    private static Collider NewWall(string name)
    {
        var go = new GameObject(name);
        go.AddComponent<BoxCollider>();
        return go.GetComponent<Collider>();
    }

    private static VehicleTerrainGuard NewGuard()
    {
        var go = new GameObject("Guard_S6-07_Test");
        go.AddComponent<Rigidbody>();
        return go.AddComponent<VehicleTerrainGuard>();
    }

    private static WallCrashAlarmWatcher NewWatcher()
    {
        var go = new GameObject("Watcher_S6-07_Test");
        return go.AddComponent<WallCrashAlarmWatcher>();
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