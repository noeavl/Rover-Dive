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
        int voiceCount = audio.GetComponents<AudioSource>().Length;

        audio.PlayChainRattle(1f);

        Assert.AreSame(firstVoice, Voice(), "un tintineo a la vez: reutiliza la voz");
        Assert.AreEqual(voiceCount, audio.GetComponents<AudioSource>().Length,
            "no se crea una voz por tintineo");
        Assert.IsNotNull(Voice().clip, "la voz de la cadena lleva el clip del diseño, no un PlayOneShot suelto");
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

    // ── Task 3: el disparo por el movimiento del foco ─────────────────────

    [Test]
    public void FirstTick_DoesNotRattle()
    {
        // Arranca muy ladeado: sin la guarda de inicialización los filtros parten de 0, la excursión
        // salta y el pico-sostén dispararía a los 0.2 s (10 ticks). Con la guarda, el arranque es reposo.
        HangingLampRattle rattle = NewRattle(() => 40f);

        for (int i = 0; i < 15; i++) rattle.Tick(Dt);

        Assert.AreEqual(0, rattle.RattlesFired, "la inclinación de partida no es un movimiento");
        Object.DestroyImmediate(rattle.gameObject);
    }

    [Test]
    public void ReviewFocus2_LampLeaningSteady_StaysSilent()
    {
        // El foco puede quedarse ladeado de forma estática (pendiente sostenida): estar ladeado no es mecerse.
        // Un detector que dispare por |ángulo| > umbral fallaría aquí.
        HangingLampRattle rattle = NewRattle(() => 18f);

        for (int i = 0; i < 400; i++) rattle.Tick(Dt);   // 8 s ladeado y quieto

        Assert.AreEqual(0, rattle.RattlesFired, "ladeado y quieto no tintinea: la cadena es reacción al mece");
        Object.DestroyImmediate(rattle.gameObject);
    }

    [Test]
    public void Scenario1_IdleLamp_StaysSilent()
    {
        HangingLampRattle rattle = NewRattle(() => 0f);

        for (int i = 0; i < 250; i++) rattle.Tick(Dt);   // 5 s quieto

        Assert.AreEqual(0, rattle.RattlesFired, "sin movimiento no hay tintineo (Regla 2)");
        Object.DestroyImmediate(rattle.gameObject);
    }

    [Test]
    public void Scenario1_ABrake_MakesTheChainRattle()
    {
        HangingLamp lamp = NewLamp(out Rigidbody vehicle);
        HangingLampRattle rattle = lamp.GetComponent<HangingLampRattle>();

        Cruise(vehicle, lamp, rattle, 5f, 150);
        int before = rattle.RattlesFired;
        vehicle.linearVelocity = Vector3.zero;
        for (int i = 0; i < 100; i++) Advance(lamp, rattle);   // 2 s frenando

        Assert.Greater(rattle.RattlesFired, before, "frenar mece el foco y tintinea la cadena");
        Assert.IsFalse(Voice().loop, "sigue siendo un one-shot");
        Assert.That(Voice().clip, Is.EqualTo(Load(ChainRattleInstaller.Chain1ClipPath)).Or
            .EqualTo(Load(ChainRattleInstaller.Chain2ClipPath)), "suena un clip del diseño");

        DestroyLamp(lamp, vehicle);
    }

    [Test]
    public void Scenario2_LampThatSettles_StopsRattling()
    {
        HangingLamp lamp = NewLamp(out Rigidbody vehicle);
        HangingLampRattle rattle = lamp.GetComponent<HangingLampRattle>();

        Cruise(vehicle, lamp, rattle, 5f, 150);
        vehicle.linearVelocity = Vector3.zero;

        // Deja que el foco se asiente: mientras se mece puede seguir tintineando.
        int quiet = 0;
        for (int i = 0; i < 2000 && quiet < 50; i++)
        {
            int before = rattle.RattlesFired;
            Advance(lamp, rattle);
            quiet = rattle.RattlesFired == before ? quiet + 1 : 0;
        }
        Assert.GreaterOrEqual(quiet, 50, "el foco debe terminar de asentarse");

        int settled = rattle.RattlesFired;
        for (int i = 0; i < 300; i++) Advance(lamp, rattle);   // 6 s más, quieto
        Assert.AreEqual(settled, rattle.RattlesFired,
            "detenido y quieto no vuelve a sonar: es reacción al movimiento, no un bucle");

        DestroyLamp(lamp, vehicle);
    }

    [Test]
    public void Scenario3_SteadyCruise_DoesNotBecomeConstant()
    {
        HangingLamp lamp = NewLamp(out Rigidbody vehicle);
        HangingLampRattle rattle = lamp.GetComponent<HangingLampRattle>();

        Cruise(vehicle, lamp, rattle, 5f, 150);        // llega a 5 m/s y se acomoda
        int afterRamp = rattle.RattlesFired;
        Cruise(vehicle, lamp, rattle, 5f, 500);        // 10 s de crucero sostenido

        Assert.AreEqual(afterRamp, rattle.RattlesFired,
            "a velocidad constante el temblor del motor no puede convertir la cadena en un bucle");

        DestroyLamp(lamp, vehicle);
    }

    [Test]
    public void Scenario3_HarderSwing_RattlesLouder()
    {
        float soft = RattleVolumeForAmplitude(18f);
        float hard = RattleVolumeForAmplitude(32f);

        Assert.Greater(hard, soft, "el tintineo acompaña la intensidad del movimiento");
        Assert.LessOrEqual(hard, audio.ChainRattleMaxVolume + 1e-3f, "sin pasar el techo de la banda");
    }

    [Test]
    public void Cooldown_GatesRattlesCloserThanTheClip()
    {
        float angle = 0f;
        HangingLampRattle rattle = NewRattle(() => angle);

        var fireTimes = new System.Collections.Generic.List<float>();
        float clock = 0f;
        int last = 0;

        // Balanceos encadenados cada 1.4 s durante 10 s (0.6 s fuera del centro, 0.8 s de vuelta):
        // sin cadencia, cada flanco dispararía y dos tintineos se encimarían.
        for (int i = 0; i < 500; i++)
        {
            angle = (i % 70) < 30 ? 20f : 0f;
            rattle.Tick(Dt);
            clock += Dt;
            if (rattle.RattlesFired > last)
            {
                fireTimes.Add(clock);
                last = rattle.RattlesFired;
            }
        }

        Assert.GreaterOrEqual(fireTimes.Count, 3, "la prueba necesita varios tintineos");
        for (int i = 1; i < fireTimes.Count; i++)
        {
            Assert.GreaterOrEqual(fireTimes[i] - fireTimes[i - 1], 0.8f - Dt,
                "la cadencia impide que dos tintineos se encimen");
        }

        Object.DestroyImmediate(rattle.gameObject);
    }

    [Test]
    public void SwingAngle_MeasuresTheLampInsideTheCabin_NotTheTerrain()
    {
        HangingLamp lamp = NewLamp(out Rigidbody vehicle);
        HangingLampRattle rattle = lamp.GetComponent<HangingLampRattle>();

        for (int i = 0; i < 100; i++) Advance(lamp, rattle);
        Assert.Less(lamp.SwingAngle, 2f, "el foco centrado no tiene balanceo");

        Cruise(vehicle, lamp, rattle, 5f, 150);
        float max = 0f;
        vehicle.linearVelocity = Vector3.zero;
        for (int i = 0; i < 60; i++)
        {
            Advance(lamp, rattle);
            max = Mathf.Max(max, lamp.SwingAngle);
        }
        Assert.Greater(max, 5f, "frenando, el foco se adelanta dentro de la cabina");

        DestroyLamp(lamp, vehicle);
    }

    [Test]
    public void WithoutTheAudioController_TickingTheLamp_DoesNotThrow()
    {
        ClearSingleton();
        HangingLamp lamp = NewLamp(out Rigidbody vehicle);
        HangingLampRattle rattle = lamp.GetComponent<HangingLampRattle>();

        Cruise(vehicle, lamp, rattle, 5f, 150);
        vehicle.linearVelocity = Vector3.zero;

        Assert.DoesNotThrow(() =>
        {
            for (int i = 0; i < 100; i++) Advance(lamp, rattle);
        }, "sin audio en escena la partida sigue corriendo");
        Assert.Greater(rattle.RattlesFired, 0, "el foco sigue decidiendo sus tintineos");

        DestroyLamp(lamp, vehicle);
    }

    // ── Escenario de pruebas ──────────────────────────────────────────────

    private GameObject rig;
    private CabinAudioController audio;
    private SimulationMode prevMode;
    private Vector3 prevGravity;

    [SetUp]
    public void SetUp()
    {
        prevMode = Physics.simulationMode;
        prevGravity = Physics.gravity;
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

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
        Physics.simulationMode = prevMode;
        Physics.gravity = prevGravity;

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

    // ── Rig de pruebas (mismo patrón que HangingLampTests) ────────────────

    private static HangingLamp NewLamp(out Rigidbody vehicle)
    {
        var go = new GameObject("Rover_S6-03_Test");
        go.transform.position = new Vector3(0f, 10f, 0f);
        vehicle = go.AddComponent<Rigidbody>();
        vehicle.useGravity = false;
        vehicle.mass = 800f;
        return HangingLamp.CreatePlaceholder(vehicle, go.transform.position + Vector3.up * 2f, 0.5f);
    }

    private static HangingLampRattle NewRattle(System.Func<float> angle)
    {
        var go = new GameObject("Rattle_S6-03_Test");
        HangingLampRattle rattle = go.AddComponent<HangingLampRattle>();
        rattle.SwingAngleSource = angle;
        return rattle;
    }

    private float RattleVolumeForAmplitude(float amplitude)
    {
        float angle = 0f;
        HangingLampRattle rattle = NewRattle(() => angle);
        for (int i = 0; i < 40; i++) rattle.Tick(Dt);
        angle = amplitude;
        for (int i = 0; i < 40; i++) rattle.Tick(Dt);

        Assert.AreEqual(1, rattle.RattlesFired, "la prueba necesita exactamente un tintineo");
        float volume = Voice().volume;
        Object.DestroyImmediate(rattle.gameObject);
        return volume;
    }

    private static void Cruise(Rigidbody vehicle, HangingLamp lamp, HangingLampRattle rattle,
        float metersPerSecond, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            vehicle.linearVelocity = new Vector3(0f, 0f, metersPerSecond);
            vehicle.position += vehicle.linearVelocity * Dt;
            Advance(lamp, rattle);
        }
    }

    private static void Advance(HangingLamp lamp, HangingLampRattle rattle)
    {
        lamp.Tick(Dt);
        Physics.Simulate(Dt);
        rattle.Tick(Dt);
    }

    private static void DestroyLamp(HangingLamp lamp, Rigidbody vehicle)
    {
        if (lamp != null && lamp.LampBody != null) Object.DestroyImmediate(lamp.LampBody.gameObject);
        if (vehicle != null) Object.DestroyImmediate(vehicle.gameObject);
    }
}