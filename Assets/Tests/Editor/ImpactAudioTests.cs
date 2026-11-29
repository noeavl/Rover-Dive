using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>S6-06 — Los clips definitivos del impacto: alternancia, una voz, balance y escena.</summary>
public class ImpactAudioTests
{
    // ── Task 1: los clips del diseño ───────────────────────────────────────

    [Test]
    public void Impact1_IsTheTrimmedDesignClip_InMono44100()
    {
        AssertClip(ImpactClipInstaller.Impact1ClipPath, 2.75f);
    }

    [Test]
    public void Impact2_IsTheTrimmedDesignClip_InMono44100()
    {
        AssertClip(ImpactClipInstaller.Impact2ClipPath, 2.22f);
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

            Assert.Less(peak, 0.71f, "techo del proyecto a −25 LUFS: −3 dBFS en " + path);
            Assert.Less(System.Math.Abs(sum / data.Length), 0.001, "el clip no puede traer DC: " + path);
        }
    }

    [Test]
    public void ConfigureClips_LeavesBothImportersAsMonoPcmSfx()
    {
        ImpactClipInstaller.ConfigureClips();   // idempotente: reescribe los mismos valores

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

    // ── Task 2: el disparo ─────────────────────────────────────────────────

    [Test]
    public void Scenario1_AnObstacleHit_PlaysTheDesignImpact()
    {
        var vehicle = NewVehicleWithGuard(out VehicleTerrainGuard guard);
        var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rock.AddComponent<TerrainObstacle>();

        Assert.IsTrue(guard.HandleCollision(rock.GetComponent<Collider>()), "la roca es obstáculo");

        AudioSource voice = Voice("impactSource");
        Assert.IsNotNull(voice, "el choque debe prender la voz del impacto");
        Assert.AreEqual(Load(ImpactClipInstaller.Impact1ClipPath), voice.clip, "suena el clip del diseño");
        Assert.IsFalse(voice.loop, "un golpe, nunca un bucle");
        Assert.AreEqual(audio.ImpactVolume, voice.volume, 1e-3f);

        Object.DestroyImmediate(rock);
        Object.DestroyImmediate(vehicle);
    }

    [Test]
    public void Scenario2_TwoHits_AlternateTheTwoClips_AndTheThirdStartsOver()
    {
        AudioClip first = Load(ImpactClipInstaller.Impact1ClipPath);
        AudioClip second = Load(ImpactClipInstaller.Impact2ClipPath);

        audio.PlayImpact();
        Assert.AreEqual(first, Voice("impactSource").clip, "el primer choque es Impact 1");

        audio.PlayImpact();
        Assert.AreEqual(second, Voice("impactSource").clip, "el segundo no repite el mismo clip");

        audio.PlayImpact();
        Assert.AreEqual(first, Voice("impactSource").clip, "la alternancia vuelve a empezar");
    }

    [Test]
    public void Scenario2_EveryHitReusesOneVoice_ItNeverStacks()
    {
        audio.PlayImpact();
        AudioSource firstVoice = Voice("impactSource");

        audio.PlayImpact();

        Assert.AreSame(firstVoice, Voice("impactSource"), "un golpe a la vez: reutiliza la voz");
        Assert.LessOrEqual(CountSourcesWithClip(audio, Load(ImpactClipInstaller.Impact1ClipPath)), 1);
        Assert.LessOrEqual(CountSourcesWithClip(audio, Load(ImpactClipInstaller.Impact2ClipPath)), 1);
        Assert.AreEqual(0f, firstVoice.spatialBlend, 1e-3f, "es un sonido de cabina, no del mundo");
    }

    [Test]
    public void Scenario3_ACollisionThatIsNotAnObstacle_StaysSilent()
    {
        var vehicle = NewVehicleWithGuard(out VehicleTerrainGuard guard);
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);

        Assert.IsFalse(guard.HandleCollision(wall.GetComponent<Collider>()), "una pared no es obstáculo");
        Assert.IsNull(Voice("impactSource"), "solo el choque contra obstáculo suena a impacto");

        Object.DestroyImmediate(wall);
        Object.DestroyImmediate(vehicle);
    }

    [Test]
    public void Scenario3_ATerrainBump_ShakesTheCabin_WithoutTheImpact()
    {
        var cabin = new GameObject("Cabin_S6-06_Test");
        var shake = cabin.AddComponent<CabinShake>();
        shake.Random01 = () => 0.5f;

        shake.Shake(0.2f, 0.05f);
        shake.Tick(0.05f);

        Assert.IsTrue(shake.IsShaking, "la cabina se sacude");
        Assert.IsNull(Voice("impactSource"), "un bache no es un choque: no suena el impacto");
        Object.DestroyImmediate(cabin);
    }

    [Test]
    public void Scenario4_TheImpactSitsAboveTheBed_BelowTheAlerts()
    {
        Assert.AreEqual(0.80f, audio.ImpactVolume, 1e-3f);
        Assert.Greater(audio.ImpactVolume, ReadVolume("ambientVolume"), "por encima del ambiente");
        Assert.Greater(audio.ImpactVolume, ReadVolume("engineVolume"), "por encima del motor");
        Assert.Less(audio.ImpactVolume, audio.AlarmVolume, "sin tapar la alarma");
        Assert.Less(audio.ImpactVolume, audio.MonsterDeathVolume, "sin tapar la muerte");
    }

    [Test]
    public void WithoutClips_ItStaysSilent_InsteadOfSynthesizing()
    {
        Assign(audio, "impactClip", null);
        Assign(audio, "impactClip2", null);

        Assert.DoesNotThrow(() => audio.PlayImpact());
        AudioSource voice = Voice("impactSource");
        Assert.IsFalse(voice != null && voice.isPlaying,
            "sin clips del diseño no se inventa un sustituto");
    }

    [Test]
    public void WithOnlyOneClip_EveryHitPlaysThatClip()
    {
        AudioClip first = Load(ImpactClipInstaller.Impact1ClipPath);
        Assign(audio, "impactClip2", null);

        audio.PlayImpact();
        Assert.AreEqual(first, Voice("impactSource").clip);

        audio.PlayImpact();
        Assert.AreEqual(first, Voice("impactSource").clip, "no alterna hacia el vacío");
    }

    [Test]
    public void WithoutAudioController_TheGuard_DoesNotThrow()
    {
        ClearSingleton();
        var vehicle = NewVehicleWithGuard(out VehicleTerrainGuard guard);
        var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rock.AddComponent<TerrainObstacle>();

        Assert.DoesNotThrow(() => guard.HandleCollision(rock.GetComponent<Collider>()));

        Object.DestroyImmediate(rock);
        Object.DestroyImmediate(vehicle);
    }

    // ── Task 3: la escena ──────────────────────────────────────────────────

    [Test]
    public void SampleScene_AssignsBothImpactClips_AndTheBalancedVolume()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");

        foreach (string path in BothPaths())
        {
            string guid = AssetDatabase.AssetPathToGUID(path);
            Assert.AreNotEqual(string.Empty, guid, "clip sin .meta: " + path);

            string field = path == ImpactClipInstaller.Impact1ClipPath ? "impactClip:" : "impactClip2:";
            Assert.That(sceneYaml, Does.Contain(field + " {fileID: 8300000, guid: " + guid),
                field + " sin asignar en SampleScene");
        }

        Assert.That(sceneYaml, Does.Contain("impactVolume: 0.8"),
            "el impacto debe quedar balanceado a 0.80 en la escena");
    }

    // ── Escenario de pruebas ───────────────────────────────────────────────

    private GameObject rig;
    private CabinAudioController audio;

    [SetUp]
    public void SetUpScene()
    {
        ClearSingleton();
        rig = new GameObject("Audio_S6-06_Test");
        audio = rig.AddComponent<CabinAudioController>();
        // En EditMode AddComponent no ejecuta Awake: sin esto no hay Instance ni fuentes.
        typeof(CabinAudioController)
            .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(audio, null);
        Assign(audio, "impactClip", Load(ImpactClipInstaller.Impact1ClipPath));
        Assign(audio, "impactClip2", Load(ImpactClipInstaller.Impact2ClipPath));
    }

    [TearDown]
    public void TearDownScene()
    {
        ClearSingleton();
        if (rig != null) Object.DestroyImmediate(rig);
    }

    private static GameObject NewVehicleWithGuard(out VehicleTerrainGuard guard)
    {
        var vehicle = new GameObject("Vehicle_S6-06_Test");
        guard = vehicle.AddComponent<VehicleTerrainGuard>();
        return vehicle;
    }

    private static void ClearSingleton()
    {
        typeof(CabinAudioController)
            .GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .SetValue(null, null);
    }

    private static void Assign(CabinAudioController controller, string field, AudioClip clip)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty(field).objectReferenceValue = clip;
        serialized.ApplyModifiedProperties();
    }

    private static AudioSource Voice(string field) =>
        (AudioSource)typeof(CabinAudioController)
            .GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(CabinAudioController.Instance);

    private static float ReadVolume(string field) =>
        (float)typeof(CabinAudioController)
            .GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(CabinAudioController.Instance);

    private static int CountSourcesWithClip(CabinAudioController controller, AudioClip clip)
    {
        int count = 0;
        foreach (AudioSource source in controller.GetComponents<AudioSource>())
        {
            if (source.clip == clip) count++;
        }
        return count;
    }

    // ── Utilidades ─────────────────────────────────────────────────────────

    private static string[] BothPaths() => new[]
    {
        ImpactClipInstaller.Impact1ClipPath,
        ImpactClipInstaller.Impact2ClipPath
    };

    private static AudioClip Load(string path)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        Assert.IsNotNull(clip, "Falta " + path);
        return clip;
    }

    private static void AssertClip(string path, float expectedSeconds)
    {
        AudioClip clip = Load(path);
        Assert.AreEqual(1, clip.channels, path + " debe ser mono");
        Assert.AreEqual(44100, clip.frequency, path + " debe ser 44.1 kHz");
        Assert.AreEqual(expectedSeconds, clip.length, 0.02f, path + " dura " + expectedSeconds + " s");
    }
}