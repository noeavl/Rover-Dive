using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

/// <summary>S6-03 — El tintineo de la cadena del foco colgante: clips del diseño, voz, balance y disparo por física.</summary>
public class ChainRattleAudioTests
{
    private const float Dt = 0.02f;

    // ── Task 1: los clips del diseño ──────────────────────────────────────

    [Test]
    public void BothClips_AreTheTrimmedDesignRattles_InMono44100()
    {
        AssertClip(ChainRattleInstaller.Chain1ClipPath);
        AssertClip(ChainRattleInstaller.Chain2ClipPath);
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
        ChainRattleInstaller.ConfigureClips();   // idempotente: reescribe los mismos valores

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

    // ── Task 2: la voz de la cadena ───────────────────────────────────────

    [Test]
    public void PlayChainRattle_PlaysTheDesignClipInItsOwnVoice_AsAOneShot()
    {
        audio.PlayChainRattle(1f);
        AudioSource voice = Voice();

        Assert.IsNotNull(voice, "el tintineo debe prender su propia voz");
        Assert.AreEqual(Load(ChainRattleInstaller.Chain1ClipPath), voice.clip, "suena el clip del diseño");
        Assert.IsFalse(voice.loop, "un tintineo, nunca un bucle (Regla 2)");
        Assert.AreEqual(audio.ChainRattleMaxVolume, voice.volume, 1e-3f);
        Assert.AreEqual(0f, voice.spatialBlend, 1e-3f, "es un sonido de cabina, no del mundo");
    }

    [Test]
    public void TwoRattles_AlternateTheTwoClips_AndTheThirdStartsOver()
    {
        AudioClip first = Load(ChainRattleInstaller.Chain1ClipPath);
        AudioClip second = Load(ChainRattleInstaller.Chain2ClipPath);

        audio.PlayChainRattle(1f);
        Assert.AreEqual(first, Voice().clip, "el primer tintineo es el 1");

        audio.PlayChainRattle(1f);
        Assert.AreEqual(second, Voice().clip, "el segundo no repite el mismo clip");

        audio.PlayChainRattle(1f);
        Assert.AreEqual(first, Voice().clip, "la alternancia vuelve a empezar");
    }

    [Test]
    public void EveryRattleReusesOneVoice_ItNeverStacks()
    {
        audio.PlayChainRattle(1f);
        AudioSource firstVoice = Voice();

        audio.PlayChainRattle(1f);

        Assert.AreSame(firstVoice, Voice(), "un tintineo a la vez: reutiliza la voz");
        Assert.LessOrEqual(CountSourcesWithClip(audio, Load(ChainRattleInstaller.Chain1ClipPath)), 1);
        Assert.LessOrEqual(CountSourcesWithClip(audio, Load(ChainRattleInstaller.Chain2ClipPath)), 1);
    }

    [Test]
    public void Intensity_MapsBetweenTheCalibratedVolumes()
    {
        audio.PlayChainRattle(0f);
        Assert.AreEqual(audio.ChainRattleMinVolume, Voice().volume, 1e-3f, "un roce suena al mínimo");

        audio.PlayChainRattle(1f);
        Assert.AreEqual(audio.ChainRattleMaxVolume, Voice().volume, 1e-3f, "un movimiento brusco al máximo");

        audio.PlayChainRattle(0.5f);
        Assert.AreEqual((audio.ChainRattleMinVolume + audio.ChainRattleMaxVolume) / 2f, Voice().volume, 1e-3f);

        audio.PlayChainRattle(5f);
        Assert.AreEqual(audio.ChainRattleMaxVolume, Voice().volume, 1e-3f, "la intensidad se recorta a 1");

        audio.PlayChainRattle(-3f);
        Assert.AreEqual(audio.ChainRattleMinVolume, Voice().volume, 1e-3f, "y a 0 por abajo");
    }

    [Test]
    public void Scenario4_TheChainSitsAboveTheEngine_BelowTheAlerts()
    {
        Assert.AreEqual(0.65f, audio.ChainRattleMinVolume, 1e-3f);
        Assert.AreEqual(0.75f, audio.ChainRattleMaxVolume, 1e-3f);
        Assert.Greater(audio.ChainRattleMinVolume, audio.EngineVolume, "por encima del motor");
        Assert.Greater(audio.ChainRattleMinVolume, audio.AmbientVolume, "por encima del ambiente");
        Assert.Less(audio.ChainRattleMaxVolume, audio.AlarmVolume, "sin tapar la alarma");
        Assert.Less(audio.ChainRattleMaxVolume, audio.MonsterDeathVolume, "sin tapar la muerte");
        Assert.Less(audio.ChainRattleMaxVolume, ReadVolume("impactVolume"), "por debajo del impacto");
    }

    [Test]
    public void WithoutTheDesignClips_ItStaysSilent_InsteadOfSynthesizing()
    {
        Assign(audio, "chainRattleClip1", null);
        Assign(audio, "chainRattleClip2", null);

        Assert.DoesNotThrow(() => audio.PlayChainRattle(1f));
        AudioSource voice = Voice();
        Assert.IsFalse(voice != null && voice.isPlaying,
            "sin clip del diseño no se inventa un sustituto");
    }

    [Test]
    public void ChainRattleSource_RoutesToTheSfxGroup()
    {
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer");
        Assert.IsNotNull(mixer, "falta el mixer del proyecto");
        AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
        Assert.Greater(groups.Length, 0, "el mixer debe tener un grupo SFX");
        AssignGroup(audio, groups[0]);

        audio.PlayChainRattle(1f);

        Assert.AreEqual(groups[0], Voice().outputAudioMixerGroup, "la cadena va al grupo SFX");
    }

    [Test]
    public void SampleScene_HasBothClips_AndTheCalibratedVolumes()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");

        foreach (string path in BothPaths())
        {
            string guid = AssetDatabase.AssetPathToGUID(path);
            Assert.AreNotEqual(string.Empty, guid, "clip sin .meta: " + path);

            string field = path == ChainRattleInstaller.Chain1ClipPath ? "chainRattleClip1:" : "chainRattleClip2:";
            Assert.That(sceneYaml, Does.Contain(field + " {fileID: 8300000, guid: " + guid),
                field + " sin asignar en SampleScene");
        }

        Assert.That(sceneYaml, Does.Contain("chainRattleMinVolume: 0.65"), "el mínimo debe quedar en 0.65");
        Assert.That(sceneYaml, Does.Contain("chainRattleMaxVolume: 0.75"), "el máximo debe quedar en 0.75");
    }

    // ── Escenario de pruebas ──────────────────────────────────────────────

    private GameObject rig;
    private CabinAudioController audio;

    [SetUp]
    public void SetUp()
    {
        ClearSingleton();
        rig = new GameObject("Audio_S6-03_Test");
        audio = rig.AddComponent<CabinAudioController>();
        // En EditMode AddComponent no ejecuta Awake: sin esto no hay Instance ni fuentes.
        typeof(CabinAudioController)
            .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(audio, null);
        Assign(audio, "chainRattleClip1", Load(ChainRattleInstaller.Chain1ClipPath));
        Assign(audio, "chainRattleClip2", Load(ChainRattleInstaller.Chain2ClipPath));
    }

    [TearDown]
    public void TearDown()
    {
        ClearSingleton();
        if (rig != null) Object.DestroyImmediate(rig);
    }

    // ── Utilidades ────────────────────────────────────────────────────────

    private static string[] BothPaths() => new[]
    {
        ChainRattleInstaller.Chain1ClipPath,
        ChainRattleInstaller.Chain2ClipPath
    };

    private static AudioClip Load(string path)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        Assert.IsNotNull(clip, "Falta " + path);
        return clip;
    }

    private static void AssertClip(string path)
    {
        AudioClip clip = Load(path);
        Assert.AreEqual(1, clip.channels, path + " debe ser mono");
        Assert.AreEqual(44100, clip.frequency, path + " debe ser 44.1 kHz");
        Assert.AreEqual(0.80f, clip.length, 0.01f, path + " es un tintineo de 0.80 s, no el clip de 18 s");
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
            .GetField("chainRattleSource", System.Reflection.BindingFlags.Instance |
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