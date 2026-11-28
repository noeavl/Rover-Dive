using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

/// <summary>S6-01 — La música del menú: clip del diseño, importación, fuente en bucle y enganche al arranque.</summary>
public class MenuMusicTests
{
    // ── Task 1: el clip y su importación ─────────────────────────────────

    [Test]
    public void DesignClip_IsStereo44kAndTwoMinutesLong()
    {
        AudioClip clip = LoadDesignClip();
        Assert.AreEqual(2, clip.channels, "es música: conserva el estéreo del diseño");
        Assert.AreEqual(44100, clip.frequency, "44.1 kHz");
        Assert.Greater(clip.length, 124f, "el clip del diseño dura 2:04.5");
        Assert.Less(clip.length, 125f);
    }

    [Test]
    public void DesignClip_StaysUnderTheProjectPeakCeiling()
    {
        AudioClip clip = LoadDesignClip();
        var data = new float[clip.samples * clip.channels];
        Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer el clip");

        float peak = 0f;
        foreach (float sample in data) peak = Mathf.Max(peak, Mathf.Abs(sample));

        Assert.Less(peak, 0.9f, "techo del proyecto: −1 dBFS");
    }

    [Test]
    public void DesignClip_LoopsWithoutAClick()
    {
        AudioClip clip = LoadDesignClip();
        var data = new float[clip.samples * clip.channels];
        Assert.IsTrue(clip.GetData(data, 0));

        int channels = clip.channels;
        int window = 4410 * channels; // 100 ms
        double sum = 0;
        for (int i = data.Length - window; i < data.Length; i++) sum += data[i] * data[i];
        float rms = Mathf.Sqrt((float)(sum / window));

        Assert.Less(rms, 0.03f, "el final del clip es silencioso: el empalme no se oye");
        Assert.Less(Mathf.Abs(data[0] - data[data.Length - channels]), 0.05f,
            "el salto entre el último y el primer sample es inaudible");
    }

    [Test]
    public void ConfigureClip_LeavesTheImporterReadyForAPCMSeamlessLoop()
    {
        MenuMusicInstaller.ConfigureClip();   // idempotente: reescribe los mismos valores

        AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(MenuMusicInstaller.ClipPath);
        Assert.IsNotNull(importer, "el clip debe existir");
        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType);
        Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat, "PCM: el bucle no lleva hueco de codificador");
        Assert.AreEqual(AudioSampleRateSetting.OverrideSampleRate, s.sampleRateSetting);
        Assert.AreEqual(44100, s.sampleRateOverride);
        Assert.IsTrue(s.preloadAudioData);
        Assert.IsFalse(importer.forceToMono, "la música no se aplana a mono");
    }

    [Test]
    public void ImportedClipOnDisk_IsAlreadyReadyForAPCMSeamlessLoop()
    {
        string meta = System.IO.File.ReadAllText(MenuMusicInstaller.ClipPath + ".meta");
        StringAssert.Contains("compressionFormat: 0", meta, "PCM en el .meta: el bucle no lleva hueco de codificador");
        StringAssert.Contains("loadType: 0", meta, "DecompressOnLoad");
        StringAssert.Contains("preloadAudioData: 1", meta, "precargado: suena desde el primer frame del menú");
        StringAssert.Contains("forceToMono: 0", meta, "estéreo");
        StringAssert.Contains("sampleRateOverride: 44100", meta, "44.1 kHz");
    }

    // ── Task 2: la fuente de la música de menú ───────────────────────────

    [Test]
    public void Play_StartsTheDesignClipInLoop_OnItsOwnVoice()
    {
        StartMenuMusic music = NewMusic();

        music.Play();

        Assert.IsNotNull(music.Source, "la música debe tener su propia voz");
        Assert.AreEqual(LoadDesignClip(), music.Source.clip, "clip del diseño");
        Assert.IsTrue(music.Source.loop, "en bucle mientras la pantalla está abierta");
        Assert.IsTrue(music.Source.isPlaying, "debe estar sonando");
        Assert.AreEqual(StartMenuMusic.BedVolume, music.Source.volume, 1e-3f, "cama por debajo de los efectos");
        Assert.AreEqual(0f, music.Source.spatialBlend, 1e-3f, "2D: es música de pantalla, no del mundo");
        Object.DestroyImmediate(music.gameObject);
    }

    [Test]
    public void Play_IgnoresTheMenuAudioPause()
    {
        StartMenuMusic music = NewMusic();
        AudioListener.pause = true;   // StartMenuHost.Freeze(true)
        try
        {
            music.Play();

            Assert.IsTrue(music.Source.ignoreListenerPause,
                "el menú congela el AudioListener: sin esto la música quedaría muda");
            Assert.IsTrue(music.Source.isPlaying, "la música suena con el juego congelado");
        }
        finally
        {
            AudioListener.pause = false;
            Object.DestroyImmediate(music.gameObject);
        }
    }

    [Test]
    public void Play_IsRoutedInsideTheMixerMaster()
    {
        StartMenuMusic music = NewMusic();

        music.Play();

        var mixer = Resources.Load<AudioMixer>(StartMenuMusic.MixerPath);
        Assert.IsNotNull(mixer, "el mixer debe estar en Resources: " + StartMenuMusic.MixerPath);
        Assert.IsNotNull(music.Source.outputAudioMixerGroup, "una fuente sin grupo no baja con el master");
        StringAssert.Contains("Master", music.Source.outputAudioMixerGroup.name,
            "la cama musical cuelga del master del mixer");
        CollectionAssert.Contains(mixer.FindMatchingGroups("Master"), music.Source.outputAudioMixerGroup);
        Object.DestroyImmediate(music.gameObject);
    }

    [Test]
    public void BedVolume_StaysBelowTheScreenEffects()
    {
        var audio = new GameObject("CabinAudio_S6-01_Test").AddComponent<CabinAudioController>();
        try
        {
            Assert.Less(StartMenuMusic.BedVolume, audio.UiVolume,
                "Regla 3 / Escenario 4: la cama musical va por debajo de los efectos de la pantalla");
        }
        finally
        {
            Object.DestroyImmediate(audio.gameObject);
        }
    }

    [Test]
    public void Play_Twice_ReusesOneVoice_AndDoesNotRestart()
    {
        StartMenuMusic music = NewMusic();
        music.Play();
        AudioSource first = music.Source;
        first.time = 3f;              // semilla: en batchmode el reloj de audio no avanza

        music.Play();

        Assert.AreSame(first, music.Source, "una sola voz");
        Assert.AreEqual(1, music.gameObject.GetComponents<AudioSource>().Length, "no se encima otra música");
        Assert.GreaterOrEqual(first.time, 3f, "volver a abrir el menú no rebobina el tema");
        Object.DestroyImmediate(music.gameObject);
    }

    [Test]
    public void Cut_StopsAndSilences_SoNothingLeaksIntoTheLevel()
    {
        StartMenuMusic music = NewMusic();
        music.Play();

        music.Cut();

        Assert.IsFalse(music.IsPlaying, "al entrar a la partida la música se corta");
        Assert.AreEqual(0f, music.Source.volume, 1e-3f, "no queda cama musical bajo el nivel");
        Object.DestroyImmediate(music.gameObject);
    }

    [Test]
    public void Cut_BeforePlaying_DoesNotThrow()
    {
        StartMenuMusic music = NewMusic();
        Assert.DoesNotThrow(music.Cut, "sin voz no hay nada que cortar");
        Object.DestroyImmediate(music.gameObject);
    }

    [Test]
    public void WithoutTheDesignClip_StaysSilentAndDoesNotThrow()
    {
        StartMenuMusic music = NewMusic();
        music.ClipResourcePath = "Music/no-existe";

        Assert.DoesNotThrow(music.Play, "sin clip la pantalla sigue");
        Assert.IsFalse(music.IsPlaying, "en silencio, no con un sustituto inventado");
        Object.DestroyImmediate(music.gameObject);
    }

    // ── Task 3: el enganche al arranque y el corte al entrar ─────────────

    [Test]
    public void OpeningTheScreen_StartsTheMenuMusic()
    {
        using (var fixture = new MenuHostFixture())
        {
            fixture.Host.Open(StartMenuScreen.Main);

            Assert.IsTrue(fixture.Host.Music.IsPlaying,
                "Escenario 1: la música suena con la pantalla de arranque abierta");
            Assert.IsTrue(AudioListener.pause, "el menú congela el audio del juego");
            Assert.IsTrue(fixture.Host.Music.Source.ignoreListenerPause, "y la música se oye igual");
        }
    }

    [Test]
    public void StartingAMission_CutsTheMusicBeforeTheLevelUnpauses()
    {
        using (var fixture = new MenuHostFixture())
        {
            fixture.Host.Open(StartMenuScreen.Main);
            fixture.Host.StartMission(1);

            Assert.IsFalse(fixture.Host.Music.IsPlaying, "Escenario 3: al entrar a la partida la música se corta");
            Assert.AreEqual(0f, fixture.Host.Music.Source.volume, 1e-3f,
                "Regla 2: no se mezcla con el ambiente del nivel");
            Assert.IsFalse(AudioListener.pause, "la partida arranca con el audio libre");
            CollectionAssert.AreEqual(new[] { 1 }, fixture.Missions, "y se carga la misión elegida");
        }
    }

    [Test]
    public void ReopeningTheScreen_KeepsOneVoice_AndAfterACut_StartsAgain()
    {
        using (var fixture = new MenuHostFixture())
        {
            fixture.Host.Open(StartMenuScreen.Main);
            AudioSource first = fixture.Host.Music.Source;

            fixture.Host.Open(StartMenuScreen.Credits);
            Assert.AreSame(first, fixture.Host.Music.Source, "una sola voz aunque el menú se abra otra vez");
            Assert.AreEqual(1, fixture.Host.gameObject.GetComponents<AudioSource>().Length);

            fixture.Host.StartMission(GameFlow.FinalMission);
            fixture.Host.Open(StartMenuScreen.Credits);   // créditos al terminar la partida
            Assert.IsTrue(fixture.Host.Music.IsPlaying, "la música vuelve con la pantalla de arranque");
        }
    }

    /// <summary>Host de arranque + flujo con misión inyectada, en un directorio de avance desechable.</summary>
    private sealed class MenuHostFixture : System.IDisposable
    {
        private readonly string dir;

        public readonly GameFlow Flow;
        public readonly StartMenuHost Host;
        public readonly System.Collections.Generic.List<int> Missions =
            new System.Collections.Generic.List<int>();

        public MenuHostFixture()
        {
            dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "rd_s6_01_" + System.Guid.NewGuid().ToString("N"));
            Flow = GameFlow.EnsureExists();
            AwakeIfNeeded(Flow, GameFlow.Instance);
            Flow.Progress = GameProgress.Load(System.IO.Path.Combine(dir, GameProgress.FileName));
            Flow.LoadMission = Missions.Add;
            Host = new GameObject("StartMenu_S6-01_Test").AddComponent<StartMenuHost>();
            AwakeIfNeeded(Host, StartMenuHost.Instance);
        }

        /// <summary>
        /// En EditMode, <c>AddComponent</c> no ejecuta <c>Awake</c>: se invoca el real para que el flujo y el
        /// host se publiquen como singletons, igual que hacen las pruebas de audio del proyecto.
        /// </summary>
        private static void AwakeIfNeeded(UnityEngine.Component target, object published)
        {
            if (ReferenceEquals(published, target))
            {
                return;
            }

            target.GetType()
                .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(target, null);
        }

        public void Dispose()
        {
            AudioListener.pause = false;
            Time.timeScale = 1f;
            if (Host != null) Object.DestroyImmediate(Host.gameObject);
            if (Flow != null) Object.DestroyImmediate(Flow.gameObject);
            if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
        }
    }

    [Test]
    public void AFirstFailedLoad_DoesNotPoisonTheNextAttempt()
    {
        StartMenuMusic music = NewMusic();
        music.ClipResourcePath = "Music/no-existe";
        music.Play();
        Assert.IsFalse(music.IsPlaying, "el primer intento, antes de que Resources esté listo, no suena");

        music.ClipResourcePath = StartMenuMusic.ClipPath;   // ya disponible, como en los primeros frames
        music.Play();

        Assert.IsTrue(music.IsPlaying, "el arranque se reintenta y la música entra");
        Object.DestroyImmediate(music.gameObject);
    }

    [Test]
    public void FirstEntry_DoesNotGiveUpBeforeTheSceneListenerExists()
    {
        AudioListener listener = null;                 // como en BeforeSceneLoad: la escena aún no existe
        StartMenuMusic music = NewMusic();
        music.ListenerSource = () => listener;

        music.Play();

        Assert.IsTrue(music.IsPlaying, "la voz arranca en cuanto hay clip");
        Assert.IsTrue(music.WaitingForAudio,
            "sin oyente en escena el arranque no puede darse por cumplido: nadie la renderizaría");

        var listenerGO = new GameObject("Listener_S6-01_Test");
        listener = listenerGO.AddComponent<AudioListener>();   // la escena termina de cargar
        try
        {
            music.Source.time = 4f;   // semilla: si la voz no se reafirma, este tiempo sobrevive y nunca sonó
            music.Tick(1f);

            Assert.IsFalse(music.WaitingForAudio, "con un oyente en escena el arranque se confirma");
            Assert.IsTrue(music.Source.isPlaying, "y la música suena");
            Assert.Less(music.Source.time, 1f,
                "la voz que arrancó sin oyente se reinicia: si no, el primer menú queda mudo (Escenario 1)");
        }
        finally
        {
            Object.DestroyImmediate(listenerGO);
            Object.DestroyImmediate(music.gameObject);
        }
    }

    [Test]
    public void WithAListenerAlreadyInScene_TheFirstPlayIsConfirmedWithoutWaiting()
    {
        var listenerGO = new GameObject("Listener_S6-01_Test");
        AudioListener listener = listenerGO.AddComponent<AudioListener>();
        StartMenuMusic music = NewMusic();
        music.ListenerSource = () => listener;
        try
        {
            music.Play();

            Assert.IsTrue(music.IsPlaying);
            Assert.IsFalse(music.WaitingForAudio, "con oyente desde el principio no queda nada pendiente");
            Assert.AreEqual(StartMenuMusic.BedVolume, music.Source.volume, 1e-3f);
        }
        finally
        {
            Object.DestroyImmediate(listenerGO);
            Object.DestroyImmediate(music.gameObject);
        }
    }

    private static StartMenuMusic NewMusic()
    {
        return new GameObject("MenuMusic_S6-01_Test").AddComponent<StartMenuMusic>();
    }

    private static AudioClip LoadDesignClip()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(MenuMusicInstaller.ClipPath);
        Assert.IsNotNull(clip, "Falta " + MenuMusicInstaller.ClipPath);
        return clip;
    }
}