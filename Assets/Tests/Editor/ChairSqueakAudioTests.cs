using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

/// <summary>S6-04 — El chirrido del sillón al girar la vista: variaciones del clip del diseño, voz, balance y disparo por el giro.</summary>
public class ChairSqueakAudioTests
{
    private const float Dt = 0.0167f;   // 60 fps: el mismo paso al que corre el giro de la cámara

    // ── Task 1: el clip del diseño ────────────────────────────────────────

    [Test]
    public void TheClips_AreThreeTrimmedVariationsOfTheDesignSqueak_InMono44100()
    {
        AssertClip(ChairSqueakInstaller.ChairSqueak1ClipPath, 0.40f);
        AssertClip(ChairSqueakInstaller.ChairSqueak2ClipPath, 0.56f);
        AssertClip(ChairSqueakInstaller.ChairSqueak3ClipPath, 0.49f);
    }

    [Test]
    public void TheClips_StayUnderTheProjectPeakCeiling_AndCarryNoDC()
    {
        foreach (string path in AllPaths())
        {
            AudioClip clip = Load(path);
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer " + path);

            float peak = 0f;
            double sum = 0;
            foreach (float sample in data)
            {
                peak = Mathf.Max(peak, Mathf.Abs(sample));
                sum += sample;
            }

            Assert.Less(peak, 0.71f, "techo del proyecto a −26 LUFS: −3 dBFS en " + path);
            Assert.Less(System.Math.Abs(sum / data.Length), 0.001, "el clip no puede traer DC: " + path);
        }
    }

    [Test]
    public void ConfigureClips_LeavesEveryImporterAsMonoPcmSfx()
    {
        ChairSqueakInstaller.ConfigureClips();   // idempotente: reescribe los mismos valores

        foreach (string path in AllPaths())
        {
            AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.IsNotNull(importer, "el clip debe existir: " + path);

            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType, path);
            Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat, path);
            Assert.AreEqual(AudioSampleRateSetting.OverrideSampleRate, s.sampleRateSetting, path);
            Assert.AreEqual(44100, s.sampleRateOverride, path);
            Assert.IsTrue(s.preloadAudioData, path);
            Assert.IsTrue(importer.forceToMono, path);
            Assert.IsFalse(importer.loadInBackground, path);
        }
    }

    // ── Task 2: la voz del sillón ─────────────────────────────────────────

    [Test]
    public void PlayChairSqueak_PlaysTheDesignClipInItsOwnVoice_AsAOneShot()
    {
        audio.PlayChairSqueak();
        AudioSource voice = Voice();

        Assert.IsNotNull(voice, "el chirrido debe prender su propia voz");
        Assert.AreEqual(Load(ChairSqueakInstaller.ChairSqueak1ClipPath), voice.clip, "suena el clip del diseño");
        Assert.IsFalse(voice.loop, "un chirrido, nunca un bucle (Regla 1)");
        Assert.AreEqual(audio.ChairSqueakVolume, voice.volume, 1e-3f);
        Assert.AreEqual(0f, voice.spatialBlend, 1e-3f, "es un sonido de cabina, no del mundo");
    }

    [Test]
    public void ThreeTurns_RotateTheThreeVariations_AndTheFourthStartsOver()
    {
        AudioClip first = Load(ChairSqueakInstaller.ChairSqueak1ClipPath);
        AudioClip second = Load(ChairSqueakInstaller.ChairSqueak2ClipPath);
        AudioClip third = Load(ChairSqueakInstaller.ChairSqueak3ClipPath);

        audio.PlayChairSqueak();
        Assert.AreEqual(first, Voice().clip, "el primer giro es la variación 1");

        audio.PlayChairSqueak();
        Assert.AreEqual(second, Voice().clip, "el segundo no repite el sonido anterior");

        audio.PlayChairSqueak();
        Assert.AreEqual(third, Voice().clip, "el tercero tampoco");

        audio.PlayChairSqueak();
        Assert.AreEqual(first, Voice().clip, "la rotación vuelve a empezar");
    }

    [Test]
    public void EverySqueakReusesOneVoice_ItNeverStacks()
    {
        audio.PlayChairSqueak();
        AudioSource firstVoice = Voice();
        int voiceCount = audio.GetComponents<AudioSource>().Length;

        audio.PlayChairSqueak();

        Assert.AreSame(firstVoice, Voice(), "un chirrido a la vez: reutiliza la voz");
        Assert.AreEqual(voiceCount, audio.GetComponents<AudioSource>().Length,
            "no se crea una voz por chirrido");
        foreach (string path in AllPaths())
        {
            Assert.LessOrEqual(CountSourcesWithClip(audio, Load(path)), 1);
        }
    }

    [Test]
    public void StopChairSqueak_FadesToSilence_InsteadOfCuttingInPlace()
    {
        audio.PlayChairSqueak();
        audio.StopChairSqueak(0.08f);

        audio.TickChairFade(0.04f);
        Assert.AreEqual(audio.ChairSqueakVolume * 0.5f, Voice().volume, 1e-2f,
            "a mitad del fundido el chirrido va a la mitad");
        Assert.IsTrue(Voice().isPlaying, "todavía suena mientras se funde");

        audio.TickChairFade(0.05f);
        Assert.AreEqual(0f, Voice().volume, 1e-3f, "al terminar el fundido el volumen queda en 0");
        Assert.IsFalse(Voice().isPlaying, "y la voz se apaga: el chirrido termina con el movimiento");
    }

    [Test]
    public void StopChairSqueak_WithoutFade_CutsImmediately()
    {
        audio.PlayChairSqueak();
        audio.StopChairSqueak(0f);

        Assert.IsFalse(Voice().isPlaying, "sin fundido el corte es inmediato");
        Assert.AreEqual(0f, Voice().volume, 1e-3f);
    }

    [Test]
    public void PlayChairSqueak_CancelsAPendingFade()
    {
        audio.PlayChairSqueak();
        audio.StopChairSqueak(0.08f);
        audio.TickChairFade(0.04f);

        audio.PlayChairSqueak();

        Assert.AreEqual(audio.ChairSqueakVolume, Voice().volume, 1e-3f,
            "un giro nuevo manda sobre el fundido de salida en curso");
        Assert.IsTrue(Voice().isPlaying, "y el chirrido vuelve a sonar");
    }

    [Test]
    public void Scenario4_TheSqueakSitsUnderTheEngine_AndTheAlerts()
    {
        Assert.AreEqual(0.45f, audio.ChairSqueakVolume, 1e-3f);
        Assert.Less(audio.ChairSqueakVolume, ReadVolume("cabinVolume"), "por debajo de la cabina");
        Assert.Less(audio.ChairSqueakVolume, audio.EngineVolume, "por debajo del motor");
        Assert.Less(audio.ChairSqueakVolume, audio.ChainRattleMinVolume, "por debajo de la cadena");
        Assert.Less(audio.ChairSqueakVolume, ReadVolume("impactVolume"), "por debajo del impacto");
        Assert.Less(audio.ChairSqueakVolume, audio.AlarmVolume, "sin tapar la alarma");
        Assert.Less(audio.ChairSqueakVolume, audio.MonsterDeathVolume, "sin tapar la muerte");
    }

    [Test]
    public void WithoutTheDesignClips_ItStaysSilent_InsteadOfSynthesizing()
    {
        Assign(audio, "chairSqueakClip1", null);
        Assign(audio, "chairSqueakClip2", null);
        Assign(audio, "chairSqueakClip3", null);

        Assert.DoesNotThrow(() => audio.PlayChairSqueak());
        AudioSource voice = Voice();
        Assert.IsFalse(voice != null && voice.isPlaying,
            "sin clip del diseño no se inventa un sustituto");
    }

    [Test]
    public void ChairSqueakSource_RoutesToTheSfxGroup()
    {
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer");
        Assert.IsNotNull(mixer, "falta el mixer del proyecto");
        AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
        Assert.Greater(groups.Length, 0, "el mixer debe tener un grupo SFX");
        AssignGroup(audio, groups[0]);

        audio.PlayChairSqueak();

        Assert.AreEqual(groups[0], Voice().outputAudioMixerGroup, "el sillón va al grupo SFX");
    }

    [Test]
    public void SampleScene_HasTheThreeVariations_AndTheCalibratedVolume()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");

        for (int i = 0; i < AllPaths().Length; i++)
        {
            string path = AllPaths()[i];
            string guid = AssetDatabase.AssetPathToGUID(path);
            Assert.AreNotEqual(string.Empty, guid, "clip sin .meta: " + path);

            string field = "chairSqueakClip" + (i + 1) + ":";
            Assert.That(sceneYaml, Does.Contain(field + " {fileID: 8300000, guid: " + guid),
                field + " sin asignar en SampleScene");
        }

        Assert.That(sceneYaml, Does.Contain("chairSqueakVolume: 0.45"), "el volumen debe quedar en 0.45");
    }

    // ── Task 3: el disparo por el giro de la vista ────────────────────────

    [Test]
    public void FirstTick_DoesNotSqueak()
    {
        // La vista arranca ya girada 40°: sin la guarda de inicialización, ese primer frame sería un giro.
        float yaw = 40f;
        ChairSqueakAudio squeak = NewSqueak(() => yaw);

        for (int i = 0; i < 15; i++) squeak.Tick(Dt);

        Assert.AreEqual(0, squeak.SqueaksFired, "el yaw de partida no es un giro");
        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void Scenario1_IdleView_StaysSilent()
    {
        float yaw = 0f;
        ChairSqueakAudio squeak = NewSqueak(() => yaw);

        for (int i = 0; i < 300; i++) squeak.Tick(Dt);   // 5 s con la vista quieta

        Assert.AreEqual(0, squeak.SqueaksFired, "sin giro no hay chirrido (Regla 1)");
        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void Scenario1_AViewTurn_MakesTheSeatSqueak()
    {
        var localTurn = new YawScript(18f, 0.30f);      // barrido local: 60 °/s
        ChairSqueakAudio squeak = NewSqueak(localTurn.Read);
        localTurn.Tick(squeak, 100);                    // 1.6 s (barrido + reposo)

        Assert.AreEqual(1, squeak.SqueaksFired, "girar la vista hace chirriar el sillón una vez");
        Assert.IsFalse(Voice().loop, "sigue siendo un one-shot");
        Assert.That(Voice().clip, Is.EqualTo(Load(ChairSqueakInstaller.ChairSqueak1ClipPath)).Or
            .EqualTo(Load(ChairSqueakInstaller.ChairSqueak2ClipPath)).Or
            .EqualTo(Load(ChairSqueakInstaller.ChairSqueak3ClipPath)), "suena una variación del diseño");
        Assert.AreEqual(audio.ChairSqueakVolume, Voice().volume, 1e-3f, "al volumen bajo del sillón");

        var wallTurn = new YawScript(90f, 0.12f);       // giro entre paredes: 750 °/s
        ChairSqueakAudio wall = NewSqueak(wallTurn.Read);
        wallTurn.Tick(wall, 100);

        Assert.AreEqual(1, wall.SqueaksFired, "el giro de 90° entre paredes también chirría");

        Object.DestroyImmediate(squeak.gameObject);
        Object.DestroyImmediate(wall.gameObject);
    }

    [Test]
    public void ReviewFocus2_TinyNudge_StaysSilent()
    {
        // Roce de 1° repartido en 0.3 s = 3.3 °/s: mirar un mando no puede hacer sonar el sillón.
        var nudge = new YawScript(1f, 0.30f);
        ChairSqueakAudio squeak = NewSqueak(nudge.Read);
        nudge.Tick(squeak, 120);

        Assert.AreEqual(0, squeak.SqueaksFired, "el roce mínimo queda bajo el arranque de 8 °/s");
        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void Scenario2_WhenTheViewStops_TheSqueakStops()
    {
        var turn = new YawScript(18f, 0.30f);
        ChairSqueakAudio squeak = NewSqueak(turn.Read);

        turn.Tick(squeak, 40);                          // gira y se detiene
        Assert.AreEqual(1, squeak.SqueaksFired);
        Assert.AreEqual(1, squeak.SqueaksStopped, "al detenerse la vista el chirrido se corta");

        audio.TickChairFade(0.05f);
        audio.TickChairFade(0.05f);
        Assert.IsFalse(Voice().isPlaying, "no queda nada sonando: el chirrido termina con el movimiento");

        int firedBefore = squeak.SqueaksFired;
        for (int i = 0; i < 300; i++) squeak.Tick(Dt);   // 5 s más quieto
        Assert.AreEqual(firedBefore, squeak.SqueaksFired, "quieto no vuelve a sonar: nunca en bucle");

        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void Scenario3_OneSqueakPerTurn_NeverAMechanicalRepeat()
    {
        var yaw = new YawScript(18f, 0.30f);
        ChairSqueakAudio squeak = NewSqueak(yaw.Read);

        yaw.Tick(squeak, 20);            // primer giro
        // 0.30 s de reposo: por encima del rearme, así que el segundo giro es un episodio nuevo
        for (int i = 0; i < 20; i++) squeak.Tick(Dt);
        yaw.Restart();
        yaw.Tick(squeak, 20);

        Assert.AreEqual(2, squeak.SqueaksFired, "dos giros separados son dos chirridos");
        Assert.AreEqual(Load(ChairSqueakInstaller.ChairSqueak2ClipPath), Voice().clip,
            "el segundo giro suena otra variación, no la anterior");

        // Mirar quieto no vuelve a sonar: la repetición la marca la cadencia, no la rotación.
        int before = squeak.SqueaksFired;
        for (int i = 0; i < 120; i++) squeak.Tick(Dt);   // 2 s de reposo
        Assert.AreEqual(before, squeak.SqueaksFired, "sin giro nuevo no hay chirrido nuevo");

        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void ReviewFocus4_RearmIsCountedFromTheStop_NotFromTheClip()
    {
        var yaw = new YawScript(18f, 0.30f);
        ChairSqueakAudio squeak = NewSqueak(yaw.Read);

        yaw.Tick(squeak, 20);                            // primer giro
        Assert.AreEqual(1, squeak.SqueaksFired);

        // 0.10 s de reposo: menos que los 0.15 s de rearme, así que el toque siguiente es el mismo episodio.
        for (int i = 0; i < 6; i++) squeak.Tick(Dt);
        yaw.Restart();
        yaw.Tick(squeak, 20);

        Assert.AreEqual(1, squeak.SqueaksFired, "dos toques encadenados no reinician el chirrido");

        // 0.30 s de reposo: el rearme se cumple y el tercer giro vuelve a chirriar.
        for (int i = 0; i < 18; i++) squeak.Tick(Dt);
        yaw.Restart();
        yaw.Tick(squeak, 20);

        Assert.AreEqual(2, squeak.SqueaksFired, "el chirrido siguiente exige reposo real");

        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void ReviewFocus3_SuspendedView_DoesNotSqueak()
    {
        // Con la vista en una pantalla de sensor el yaw salta al volver: no es el sillón girando.
        float yaw = 0f;
        bool suspended = true;
        ChairSqueakAudio squeak = NewSqueak(() => yaw, () => suspended);

        for (int i = 0; i < 20; i++) squeak.Tick(Dt);
        yaw = 90f;                                        // con la vista en la pantalla el yaw se mueve solo
        for (int i = 0; i < 20; i++) squeak.Tick(Dt);
        Assert.AreEqual(0, squeak.SqueaksFired, "mientras la vista está en la pantalla no chirría");

        suspended = false;                                // vuelve la navegación: el primer frame re-ancla
        yaw = 126f;                                       // el salto de pose llega ya con la navegación de vuelta
        squeak.Tick(Dt);
        Assert.AreEqual(0, squeak.SqueaksFired, "el salto de vuelta se toma como reposo");

        yaw = 144f;                                       // y a partir de ahí, un giro normal sí chirría
        squeak.Tick(Dt);
        Assert.AreEqual(1, squeak.SqueaksFired);

        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void WithoutTheAudioController_TickingTheCamera_DoesNotThrow()
    {
        ClearSingleton();
        var yaw = new YawScript(18f, 0.30f);
        ChairSqueakAudio squeak = NewSqueak(yaw.Read);

        Assert.DoesNotThrow(() => yaw.Tick(squeak, 60), "sin audio en escena la partida sigue corriendo");
        Assert.Greater(squeak.SqueaksFired, 0, "la cámara sigue decidiendo sus chirridos");

        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void SampleScene_HasTheSqueakDriverOnTheCamera()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
        string guid = AssetDatabase.AssetPathToGUID("Assets/Scripts/Audio/ChairSqueakAudio.cs");

        Assert.AreNotEqual(string.Empty, guid, "el componente no tiene .meta");
        Assert.That(sceneYaml, Does.Contain("guid: " + guid),
            "la cámara de SampleScene debe llevar ChairSqueakAudio");
    }

    // ── Utilidades ────────────────────────────────────────────────────────

    private GameObject rig;
    private CabinAudioController audio;

    [SetUp]
    public void SetUp()
    {
        ClearSingleton();
        rig = new GameObject("Audio_S6-04_Test");
        audio = rig.AddComponent<CabinAudioController>();
        // En EditMode AddComponent no ejecuta Awake: sin esto no hay Instance ni fuentes.
        typeof(CabinAudioController)
            .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(audio, null);
        Assign(audio, "chairSqueakClip1", Load(ChairSqueakInstaller.ChairSqueak1ClipPath));
        Assign(audio, "chairSqueakClip2", Load(ChairSqueakInstaller.ChairSqueak2ClipPath));
        Assign(audio, "chairSqueakClip3", Load(ChairSqueakInstaller.ChairSqueak3ClipPath));
    }

    [TearDown]
    public void TearDown()
    {
        ClearSingleton();
        if (rig != null) Object.DestroyImmediate(rig);
    }

    private static string[] AllPaths() => new[]
    {
        ChairSqueakInstaller.ChairSqueak1ClipPath,
        ChairSqueakInstaller.ChairSqueak2ClipPath,
        ChairSqueakInstaller.ChairSqueak3ClipPath
    };

    private static AudioClip Load(string path)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        Assert.IsNotNull(clip, "Falta " + path);
        return clip;
    }

    private static void AssertClip(string path, float expectedLength)
    {
        AudioClip clip = Load(path);
        Assert.AreEqual(1, clip.channels, path + " debe ser mono");
        Assert.AreEqual(44100, clip.frequency, path + " debe ser 44.1 kHz");
        Assert.AreEqual(expectedLength, clip.length, 0.01f, path + " no es el recorte del diseño");
    }

    private static void ClearSingleton() =>
        typeof(CabinAudioController)
            .GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .SetValue(null, null);

    private static void Assign(CabinAudioController controller, string field, AudioClip clip)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty(field).objectReferenceValue = clip;
        serialized.ApplyModifiedProperties();
    }

    private static void AssignGroup(CabinAudioController controller, AudioMixerGroup group)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("sfxGroup").objectReferenceValue = group;
        serialized.ApplyModifiedProperties();
    }

    private static AudioSource Voice() =>
        (AudioSource)typeof(CabinAudioController)
            .GetField("chairSqueakSource", System.Reflection.BindingFlags.Instance |
                                           System.Reflection.BindingFlags.NonPublic)
            .GetValue(CabinAudioController.Instance);

    private static float ReadVolume(string field) =>
        (float)typeof(CabinAudioController)
            .GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(CabinAudioController.Instance);

    private static int CountSourcesWithClip(CabinAudioController controller, AudioClip clip)
    {
        int count = 0;
        foreach (AudioSource source in controller.GetComponents<AudioSource>())
            if (source.clip == clip) count++;
        return count;
    }

    // ── Rig de pruebas del disparo ────────────────────────────────────────

    private static ChairSqueakAudio NewSqueak(System.Func<float> yaw, System.Func<bool> suspended = null)
    {
        var go = new GameObject("Squeak_S6-04_Test");
        ChairSqueakAudio squeak = go.AddComponent<ChairSqueakAudio>();
        squeak.YawSource = yaw;
        squeak.SuspendedSource = suspended;
        return squeak;
    }

    /// <summary>Barrido lineal de <c>degrees</c> grados en <c>seconds</c>, y luego reposo en el yaw final.</summary>
    private sealed class YawScript
    {
        private readonly float degrees, seconds;
        private float baseline, elapsed;

        public YawScript(float degrees, float seconds)
        {
            this.degrees = degrees;
            this.seconds = seconds;
        }

        /// <summary>Empieza un barrido nuevo desde el yaw donde quedó el anterior.</summary>
        public void Restart()
        {
            baseline = Read();
            elapsed = 0f;
        }

        public float Read() => baseline + degrees * Mathf.Clamp01(elapsed / seconds);

        public void Tick(ChairSqueakAudio squeak, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                squeak.Tick(Dt);
                elapsed += Dt;
            }
        }
    }
}