using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

/// <summary>S6-02 — La música del monstruo: clip del diseño, lazo, importación y enganche.</summary>
public class WarningMusicTests
{
    // ── Task 1: clip del diseño e importación ─────────────────────────────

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
    public void MonsterClip_StaysUnderTheProjectPeakCeiling()
    {
        AudioClip clip = LoadDesignClip(WarningMusicInstaller.MonsterClipPath);
        var data = new float[clip.samples * clip.channels];
        Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer el clip");
        float peak = 0f;
        foreach (float sample in data) peak = Mathf.Max(peak, Mathf.Abs(sample));
        Assert.Less(peak, 0.9f, "techo del proyecto: −1 dBFS");
    }

    [Test]
    public void MonsterClip_LoopsWithoutAClick()
    {
        // warning_3 cierra con crossfade: el salto de empalme debe ser un paso normal de muestra.
        AudioClip clip = LoadDesignClip(WarningMusicInstaller.MonsterClipPath);
        var data = new float[clip.samples * clip.channels];
        Assert.IsTrue(clip.GetData(data, 0));
        int ch = clip.channels;
        Assert.Less(Mathf.Abs(data[0] - data[data.Length - ch]), 0.05f,
            "el empalme del lazo no puede oírse");
    }

    [Test]
    public void ConfigureClips_LeavesTheImporterReadyForASeamlessLoop()
    {
        WarningMusicInstaller.ConfigureClips();   // idempotente

        AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(WarningMusicInstaller.MonsterClipPath);
        Assert.IsNotNull(importer, "el clip debe existir: " + WarningMusicInstaller.MonsterClipPath);
        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType);
        Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat, "PCM: el lazo no lleva hueco de codificador");
        Assert.AreEqual(AudioSampleRateSetting.OverrideSampleRate, s.sampleRateSetting);
        Assert.AreEqual(44100, s.sampleRateOverride);
        Assert.IsTrue(s.preloadAudioData);
        Assert.IsFalse(importer.forceToMono, "la música no se aplana a mono");
    }

    // ── Task 2: el componente y sus transiciones ──────────────────────────

    [Test]
    public void OxygenCritical_DoesNotPlayAnyWarningMusic()
    {
        // Decisión de producto: la música bajo el oxígeno bajo se retiró. El aviso puntual (alarma) sigue;
        // aquí se fija que este componente no enciende ninguna pista por oxígeno crítico.
        using (var rig = new WarningRig())
        {
            rig.Oxygen.Tick(1601f);                      // 199.5 u: crítico
            Assert.IsTrue(rig.Oxygen.IsCritical, "precondición: el oxígeno está crítico");

            rig.Music.Poll();
            rig.Music.Tick(1f);

            Assert.AreEqual(CriticalWarningMusic.Track.None, rig.Music.ActiveTrack,
                "el oxígeno crítico ya no enciende música");
            Assert.IsNull(rig.Music.MonsterSource, "sin monstruo cerca no se crea ninguna voz");
        }
    }

    [Test]
    public void MonsterClose_PlaysTheMonsterWarningInLoop()
    {
        using (var rig = new WarningRig())
        {
            rig.Music.SetMonsterClose(true);
            rig.Music.Tick(1f);

            AudioSource voice = rig.Music.MonsterSource;
            Assert.IsNotNull(voice, "entrar en cercanía debe prender una voz");
            Assert.AreEqual(LoadDesignClip(WarningMusicInstaller.MonsterClipPath), voice.clip);
            Assert.IsTrue(voice.loop, "es música sostenida, no un aviso puntual");
            Assert.IsTrue(voice.isPlaying);
            Assert.AreEqual(CriticalWarningMusic.DefaultWarningVolume, voice.volume, 1e-3f);
            Assert.AreEqual(CriticalWarningMusic.Track.Monster, rig.Music.ActiveTrack);
        }
    }

    [Test]
    public void RepeatingTheSameState_DoesNotRestartTheLoop()
    {
        using (var rig = new WarningRig())
        {
            rig.Music.SetMonsterClose(true);
            rig.Music.Tick(1f);
            rig.Music.MonsterSource.time = 3f;           // semilla: en batchmode el reloj no avanza
            float before = rig.Music.MonsterSource.time;

            rig.Music.SetMonsterClose(true);
            rig.Music.SetMonsterClose(true);
            rig.Music.Tick(1f);

            Assert.AreEqual(before, rig.Music.MonsterSource.time, 1e-3f,
                "el estado se consulta por frame: repetirlo no puede rebobinar el lazo");
        }
    }

    [Test]
    public void LeavingTheState_FadesOutAndStops()
    {
        using (var rig = new WarningRig())
        {
            rig.Music.SetMonsterClose(true);
            rig.Music.Tick(1f);
            AudioSource voice = rig.Music.MonsterSource;

            rig.Music.SetMonsterClose(false);
            rig.Music.Tick(1.2f);                        // fadeOutSeconds

            Assert.IsFalse(voice.isPlaying, "al salir del estado la música baja y se corta");
            Assert.AreEqual(0f, voice.volume, 1e-3f, "no queda cama bajo el ambiente normal");
            Assert.AreEqual(CriticalWarningMusic.Track.None, rig.Music.ActiveTrack);
        }
    }

    [Test]
    public void MonsterProximity_HasHysteresis_SoItDoesNotFlutter()
    {
        using (var rig = new WarningRig())
        {
            rig.Cabin.SetAmbientTension(0.55f);          // bajo el umbral de entrada (0.60)
            rig.Music.Poll();
            Assert.AreEqual(CriticalWarningMusic.Track.None, rig.Music.ActiveTrack);

            rig.Cabin.SetAmbientTension(0.60f);          // el borde exacto cuenta
            rig.Music.Poll();
            Assert.AreEqual(CriticalWarningMusic.Track.Monster, rig.Music.ActiveTrack);

            rig.Cabin.SetAmbientTension(0.52f);          // sigue por encima de la liberación (0.50)
            rig.Music.Poll();
            Assert.AreEqual(CriticalWarningMusic.Track.Monster, rig.Music.ActiveTrack,
                "oscilar en el borde no debe apagar y encender la música");

            rig.Cabin.SetAmbientTension(0.50f);
            rig.Music.Poll();
            Assert.AreEqual(CriticalWarningMusic.Track.None, rig.Music.ActiveTrack);
        }
    }

    [Test]
    public void Volumes_AreBelowTheAlarmAndTheEffects_AndAboveAmbientAndEngine()
    {
        using (var rig = new WarningRig())
        {
            float v = rig.Music.WarningVolume;
            Assert.AreEqual(0.65f, v, 1e-3f);
            Assert.Greater(v, rig.Cabin.AmbientVolume, "por encima del ambiente");
            Assert.Greater(v, rig.Cabin.EngineVolume, "por encima del motor");
            Assert.Less(v, rig.Cabin.BreathingVolume, "por debajo de los efectos (respiración)");
            Assert.Less(v, rig.Cabin.UiVolume, "por debajo de la interfaz");
            Assert.Less(v, rig.Cabin.AlarmVolume, "por debajo de la alarma puntual");
        }
    }

    [Test]
    public void Voice_RoutesToTheSfxGroup()
    {
        using (var rig = new WarningRig())
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer");
            Assert.IsNotNull(mixer, "falta el mixer del proyecto");
            AudioMixerGroup sfx = mixer.FindMatchingGroups("SFX")[0];
            rig.Music.MusicGroup = sfx;

            rig.Music.SetMonsterClose(true);
            rig.Music.Tick(1f);

            Assert.AreEqual(sfx, rig.Music.MonsterSource.outputAudioMixerGroup,
                "una fuente sin grupo no baja con el master");
        }
    }

    [Test]
    public void WithoutClip_StaysSilentAndDoesNotThrow()
    {
        using (var rig = new WarningRig(assignClip: false))
        {
            Assert.DoesNotThrow(() => rig.Music.SetMonsterClose(true));
            rig.Music.Tick(2f);
            Assert.IsFalse(rig.Music.MonsterSource != null && rig.Music.MonsterSource.isPlaying,
                "sin clip instalado: silencio, no un sustituto inventado");
        }
    }

    [Test]
    public void Poll_WithoutControllersOrAudio_DoesNotThrow()
    {
        if (CabinAudioController.Instance != null)
            Object.DestroyImmediate(CabinAudioController.Instance.gameObject);

        var music = new GameObject("WarningMusic_S6-02_Test").AddComponent<CriticalWarningMusic>();
        Assert.DoesNotThrow(music.Poll, "sin vehículo, monstruo ni audio la partida sigue");
        Object.DestroyImmediate(music.gameObject);
    }

    // ── Task 3: instalación en la escena ──────────────────────────────────

    [Test]
    public void SampleScene_InstallsTheMonsterMusicWithItsClipAndGroup()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");

        string scriptGuid = AssetDatabase.AssetPathToGUID("Assets/Scripts/Audio/CriticalWarningMusic.cs");
        Assert.AreNotEqual(string.Empty, scriptGuid,
            "componente sin .meta: el GUID cambiaría en el siguiente clon");
        StringAssert.Contains(scriptGuid, sceneYaml,
            "el componente debe estar instalado en la escena, no solo en las pruebas");

        string clipGuid = AssetDatabase.AssetPathToGUID(WarningMusicInstaller.MonsterClipPath);
        Assert.That(sceneYaml, Does.Contain("monsterWarningClip: {fileID: 8300000, guid: " + clipGuid),
            "monsterWarningClip sin asignar en la escena");

        Assert.That(sceneYaml, Does.Not.Contain("oxygenWarningClip:"),
            "el campo de la música de oxígeno ya no existe: la escena no debe conservarlo");

        Assert.That(sceneYaml, Does.Contain("musicGroup:"), "la fuente de música debe quedar dentro del mixer");
    }

    // ── Revisión final: fin de partida ───────────────────────────────────

    [Test]
    public void EndOfTheRun_StopsTheMusic()
    {
        using (var rig = new WarningRig())
        {
            rig.Music.SetMonsterClose(true);
            rig.Music.Tick(1f);
            Assert.IsTrue(rig.Music.MonsterSource.isPlaying);

            GameFlow flow = GameFlow.EnsureExists();
            try
            {
                // En EditMode AddComponent no ejecuta Awake: sin esto `GameFlow.Instance` queda nulo
                // y el componente no puede ver la fase.
                if (!ReferenceEquals(GameFlow.Instance, flow))
                {
                    typeof(GameFlow)
                        .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        .Invoke(flow, null);
                }
                Assert.AreSame(flow, GameFlow.Instance);

                typeof(GameFlow).GetProperty("Phase").SetValue(flow, GameFlowPhase.Celebrating);

                rig.Music.Poll();
                rig.Music.Tick(1.2f);

                Assert.AreEqual(CriticalWarningMusic.Track.None, rig.Music.ActiveTrack);
                Assert.IsFalse(rig.Music.MonsterSource.isPlaying,
                    "la urgencia no puede sonar sobre el jingle de nivel superado ni sobre el estruendo");
            }
            finally
            {
                Object.DestroyImmediate(flow.gameObject);
            }
        }
    }

    // ── Utilidades ────────────────────────────────────────────────────────

    private static AudioClip LoadDesignClip(string path)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        Assert.IsNotNull(clip, "Falta " + path);
        return clip;
    }

    /// <summary>Componente + audio de cabina + tanque de oxígeno, todo en GameObjects desechables.</summary>
    private sealed class WarningRig : System.IDisposable
    {
        public readonly CabinAudioController Cabin;
        public readonly CriticalWarningMusic Music;
        public readonly VehicleOxygenController Oxygen;

        public WarningRig(bool assignClip = true)
        {
            var root = new GameObject("Audio_S6-02_Test");
            Cabin = root.AddComponent<CabinAudioController>();
            typeof(CabinAudioController)
                .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(Cabin, null);                      // en EditMode AddComponent no ejecuta Awake

            Music = root.AddComponent<CriticalWarningMusic>();
            Music.MusicGroup = AssetDatabase
                .LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer")
                .FindMatchingGroups("SFX")[0];
            if (assignClip)
            {
                Assign(Music, "monsterWarningClip", LoadDesignClip(WarningMusicInstaller.MonsterClipPath));
            }

            var oxygenGo = new GameObject("Oxygen_S6-02_Test");
            Oxygen = oxygenGo.AddComponent<VehicleOxygenController>();
            VehicleStorageConfig config = VehicleStorageConfig.CreateDefault();
            config.oxygenCapacity = 1000f;
            config.oxygenIncrementMinSeconds = 100000f;
            config.oxygenIncrementMaxSeconds = 100000f;
            Oxygen.Config = config;
            Oxygen.RandomRange = (min, max) => 100000f;
            Oxygen.Initialize();
        }

        public void Dispose()
        {
            if (CabinAudioController.Instance != null) Object.DestroyImmediate(CabinAudioController.Instance.gameObject);
            if (Oxygen != null) Object.DestroyImmediate(Oxygen.gameObject);
        }

        private static void Assign(Object target, string field, AudioClip clip)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = clip;
            serialized.ApplyModifiedProperties();
        }
    }
}