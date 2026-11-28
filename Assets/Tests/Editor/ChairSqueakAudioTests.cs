using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

/// <summary>S6-04 — El chirrido del sillón al girar la vista: clips del diseño, voz, balance y disparo por el giro.</summary>
public class ChairSqueakAudioTests
{
    private const float Dt = 0.0167f;   // 60 fps: el mismo paso al que corre el giro de la cámara

    // ── Task 1: los clips del diseño ──────────────────────────────────────

    [Test]
    public void BothClips_AreTheTrimmedDesignSqueaks_InMono44100()
    {
        AssertClip(ChairSqueakInstaller.ChairSqueak1ClipPath, 0.40f);
        AssertClip(ChairSqueakInstaller.ChairMoanClipPath, 1.24f);
    }

    [Test]
    public void BothClips_StayUnderTheProjectPeakCeiling_AndCarryNoDC()
    {
        foreach (string path in BothPaths())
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
    public void ConfigureClips_LeavesBothImportersAsMonoPcmSfx()
    {
        ChairSqueakInstaller.ConfigureClips();   // idempotente: reescribe los mismos valores

        foreach (string path in BothPaths())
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
    public void TwoTurns_AlternateTheTwoClips_AndTheThirdStartsOver()
    {
        AudioClip first = Load(ChairSqueakInstaller.ChairSqueak1ClipPath);
        AudioClip second = Load(ChairSqueakInstaller.ChairMoanClipPath);

        audio.PlayChairSqueak();
        Assert.AreEqual(first, Voice().clip, "el primer chirrido es el 1");

        audio.PlayChairSqueak();
        Assert.AreEqual(second, Voice().clip, "el segundo no repite el mismo clip");

        audio.PlayChairSqueak();
        Assert.AreEqual(first, Voice().clip, "la alternancia vuelve a empezar");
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
        Assert.LessOrEqual(CountSourcesWithClip(audio, Load(ChairSqueakInstaller.ChairSqueak1ClipPath)), 1);
        Assert.LessOrEqual(CountSourcesWithClip(audio, Load(ChairSqueakInstaller.ChairMoanClipPath)), 1);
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
    public void SampleScene_HasBothClips_AndTheCalibratedVolume()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");

        foreach (string path in BothPaths())
        {
            string guid = AssetDatabase.AssetPathToGUID(path);
            Assert.AreNotEqual(string.Empty, guid, "clip sin .meta: " + path);

            string field = path == ChairSqueakInstaller.ChairSqueak1ClipPath
                ? "chairSqueakClip1:" : "chairSqueakClip2:";
            Assert.That(sceneYaml, Does.Contain(field + " {fileID: 8300000, guid: " + guid),
                field + " sin asignar en SampleScene");
        }

        Assert.That(sceneYaml, Does.Contain("chairSqueakVolume: 0.45"), "el volumen debe quedar en 0.45");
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
        Assign(audio, "chairSqueakClip2", Load(ChairSqueakInstaller.ChairMoanClipPath));
    }

    [TearDown]
    public void TearDown()
    {
        ClearSingleton();
        if (rig != null) Object.DestroyImmediate(rig);
    }

    private static string[] BothPaths() => new[]
    {
        ChairSqueakInstaller.ChairSqueak1ClipPath,
        ChairSqueakInstaller.ChairMoanClipPath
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
}