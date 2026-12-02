using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>S5-16 — El radar del sensor topográfico: clip, importación y mezcla.</summary>
public class RadarSoundTests
{
    [Test]
    public void DesignClip_ExistsAsMonoPcmAudio44k()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(RadarSoundInstaller.ClipPath);
        Assert.IsNotNull(clip, "Falta " + RadarSoundInstaller.ClipPath);
        Assert.AreEqual(1, clip.channels, "mono");
        Assert.AreEqual(44100, clip.frequency, "44.1 kHz");
        Assert.Greater(clip.length, 4f, "el radar del diseño dura 5 s, no es un tick");
    }

    [Test]
    public void DesignClip_IsImportedAsInterfaceOneShot()
    {
        AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(RadarSoundInstaller.ClipPath);
        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType);
        Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat);
        Assert.AreEqual(44100, s.sampleRateOverride);
        Assert.IsTrue(s.preloadAudioData);
        Assert.IsTrue(importer.forceToMono);
    }

    [Test]
    public void DesignClip_IsNormalizedBelowFullScale()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(RadarSoundInstaller.ClipPath);
        var data = new float[clip.samples];
        Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer el clip");

        float peak = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        }

        // El diseño llega a -0.0 dBTP: sin normalizar satura la mezcla.
        Assert.Less(peak, 0.9f, "el pico debe quedar por debajo de -1 dBFS");
    }

    [Test]
    public void RadarVolume_StaysBetweenTheAmbienceAndTheCriticalAlerts()
    {
        var go = new GameObject("Audio_S5-16_Test");
        var controller = go.AddComponent<CabinAudioController>();

        Assert.AreEqual(0.7f, controller.RadarVolume, 1e-3f);
        Assert.Greater(controller.RadarVolume, ReadVolume(controller, "ambientVolume"), "por encima del ambiente");
        Assert.Greater(controller.RadarVolume, ReadVolume(controller, "engineVolume"), "por encima del motor");
        Assert.Less(controller.RadarVolume, ReadVolume(controller, "alarmVolume"), "por debajo de la alarma");
        Assert.Less(controller.RadarVolume, ReadVolume(controller, "deathVolume"), "por debajo de la muerte");

        Object.DestroyImmediate(go);
    }

    [Test]
    public void PlayingTheRadar_UsesOneDedicatedVoice_AndNeverLoops()
    {
        var go = new GameObject("Audio_S5-16_Test");
        var controller = go.AddComponent<CabinAudioController>();
        AssignClip(controller, LoadDesignClip());

        controller.PlayRadar();
        AudioSource first = RadarVoice(controller);
        Assert.IsNotNull(first, "PlayRadar debe prender la voz del radar");
        Assert.AreEqual(LoadDesignClip(), first.clip, "debe sonar el clip del diseño");
        Assert.IsFalse(first.loop, "es una confirmación, nunca un bucle");
        Assert.AreEqual(controller.RadarVolume, first.volume, 1e-3f);

        controller.PlayRadar();
        Assert.AreSame(first, RadarVoice(controller), "la segunda resolución reutiliza la misma voz");
        Assert.AreEqual(1, CountSourcesUsing(controller, LoadDesignClip()), "no se encima otra voz");

        Object.DestroyImmediate(go);
    }

    [Test]
    public void RadarSource_RoutesToTheSfxGroup_LikeTheRestOfTheInterface()
    {
        var root = new GameObject("RadarTests_Root");
        var audio = NewAudioController(root);
        AssignClip(audio, LoadDesignClip());

        // El grupo SFX del mixer del proyecto: sin él la aserción sería null == null y no probaría nada.
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer");
        Assert.IsNotNull(mixer, "falta el mixer del proyecto");
        AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
        Assert.Greater(groups.Length, 0, "el mixer debe tener un grupo SFX");
        AssignSfxGroup(audio, groups[0]);

        audio.PlayRadar();
        AudioSource voice = RadarVoice(audio);
        Assert.AreEqual(groups[0], voice.outputAudioMixerGroup, "el radar debe ir al grupo SFX");
        Assert.AreEqual(0f, voice.spatialBlend, 1e-3f, "es un sonido de interfaz, no del mundo");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void SampleScene_HasTheRadarClipAssignedToTheAudioManager()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
        string guid = AssetDatabase.AssetPathToGUID(RadarSoundInstaller.ClipPath);
        Assert.AreNotEqual(string.Empty, guid, RadarSoundInstaller.ClipPath);
        Assert.That(sceneYaml, Does.Contain("guid: " + guid), "radarClip sin asignar en la escena");
    }

    [Test]
    public void ConfigureClip_LeavesTheImporterAsInterfaceOneShot()
    {
        RadarSoundInstaller.ConfigureClip();   // idempotente: reescribe los mismos valores

        AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(RadarSoundInstaller.ClipPath);
        Assert.IsNotNull(importer, "el clip debe existir");
        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType);
        Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat);
        Assert.AreEqual(44100, s.sampleRateOverride);
        Assert.AreEqual(AudioSampleRateSetting.OverrideSampleRate, s.sampleRateSetting);
        Assert.IsFalse(importer.loadInBackground);
        Assert.IsTrue(importer.forceToMono);
    }

    // ── Enganche al resolver el patrón (S5-16, Task 3) ─────────────────────

    [Test]
    public void SolvingTheLateralPattern_PlaysTheRadarSound()
    {
        var root = new GameObject("RadarTests_Root");
        var audio = NewAudioController(root);
        AssignClip(audio, LoadDesignClip());
        SensorScreen lateral = NewScreen(root, SensorType.Izquierdo);
        LeftSensorMinigame minigame = lateral.gameObject.AddComponent<LeftSensorMinigame>();

        lateral.BeginFocus();                       // el jugador mira la pantalla
        minigame.Begin();                           // sin sensor en escena la pantalla no lo abre sola
        minigame.Pattern.SetTargets(0, 4, 8);
        minigame.PointerDown(minigame.GetPointPosition(0));
        minigame.PointerMove(minigame.GetPointPosition(4));
        minigame.PointerMove(minigame.GetPointPosition(8));   // resuelve

        AudioSource voice = RadarVoice(audio);
        Assert.IsNotNull(voice, "resolver el patrón debe prender el radar");
        Assert.AreEqual(LoadDesignClip(), voice.clip, "debe sonar el clip del diseño");
        Assert.IsFalse(voice.loop, "es una confirmación, nunca un bucle");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void SolvingTheRearSequence_PlaysTheSameRadarSound()
    {
        var root = new GameObject("RadarTests_Root");
        var audio = NewAudioController(root);
        AssignClip(audio, LoadDesignClip());
        SensorScreen rear = NewScreen(root, SensorType.Trasero);
        var minigame = rear.gameObject.AddComponent<RearSensorMinigame>();

        rear.BeginFocus();                        // el jugador mira la pantalla
        minigame.Begin();                         // sin sensor en escena la pantalla no lo abre sola
        SelectNumber(minigame, 1);
        SelectNumber(minigame, 2);
        SelectNumber(minigame, 3);                // resuelve

        AudioSource voice = RadarVoice(audio);
        Assert.IsNotNull(voice, "resolver la secuencia del Trasero debe prender el mismo radar que el Izquierdo");
        Assert.AreEqual(LoadDesignClip(), voice.clip, "es el mismo clip del diseño que usa el sensor lateral");
        Assert.IsFalse(voice.loop, "es una confirmación, nunca un bucle");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void SolvingTheFrontPattern_PlaysTheRadarSoundOnce()
    {
        var root = new GameObject("RadarTests_Root");
        var audio = NewAudioController(root);
        AssignClip(audio, LoadDesignClip());
        SensorScreen front = NewScreen(root, SensorType.Frente);
        var minigame = front.gameObject.AddComponent<ProvisionalSensorMinigame>();

        int before = audio.RadarPlayCount;
        front.BeginFocus();
        minigame.Begin();
        minigame.Solve();                          // resuelve

        AudioSource voice = RadarVoice(audio);
        Assert.IsNotNull(voice, "resolver el minijuego del Frente debe prender el radar (R-S3)");
        Assert.AreEqual(LoadDesignClip(), voice.clip, "debe sonar el clip del diseño");
        Assert.IsFalse(voice.loop, "es una confirmación, nunca un bucle");
        Assert.AreEqual(before + 1, audio.RadarPlayCount, "suena una sola vez por escaneo resuelto");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void SolvingTheRearSequence_PlaysTheRadarExactlyOnce()
    {
        var root = new GameObject("RadarTests_Root");
        var audio = NewAudioController(root);
        AssignClip(audio, LoadDesignClip());
        SensorScreen rear = NewScreen(root, SensorType.Trasero);
        var minigame = rear.gameObject.AddComponent<RearSensorMinigame>();

        int before = audio.RadarPlayCount;
        rear.BeginFocus();
        minigame.Begin();
        SelectNumber(minigame, 1);
        SelectNumber(minigame, 2);
        SelectNumber(minigame, 3);                // resuelve

        Assert.AreEqual(before + 1, audio.RadarPlayCount,
            "el Trasero no debe sonar dos veces por compartir la condición del sondeo (R-S3)");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void CancellingThePattern_PlaysNoRadar()
    {
        var root = new GameObject("RadarTests_Root");
        var audio = NewAudioController(root);
        AssignClip(audio, LoadDesignClip());
        SensorScreen lateral = NewScreen(root, SensorType.Izquierdo);
        LeftSensorMinigame minigame = lateral.gameObject.AddComponent<LeftSensorMinigame>();

        lateral.BeginFocus();
        minigame.Begin();                         // sin sensor en escena la pantalla no lo abre sola
        minigame.Pattern.SetTargets(0, 4, 8);
        minigame.PointerDown(minigame.GetPointPosition(0));
        minigame.PointerMove(minigame.GetPointPosition(4));    // a medias
        lateral.EndFocus();                                    // cancela

        Assert.IsNull(RadarVoice(audio), "cancelar no confirmó nada: no suena el radar");
        Assert.IsFalse(minigame.IsActive, "salir abandona el intento");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void SolvingTwice_ReusesOneVoice()
    {
        var root = new GameObject("RadarTests_Root");
        var audio = NewAudioController(root);
        AssignClip(audio, LoadDesignClip());
        SensorScreen lateral = NewScreen(root, SensorType.Izquierdo);
        LeftSensorMinigame minigame = lateral.gameObject.AddComponent<LeftSensorMinigame>();

        lateral.BeginFocus();
        minigame.Begin();                         // sin sensor en escena la pantalla no lo abre sola
        minigame.Pattern.SetTargets(0, 4, 8);
        minigame.PointerDown(minigame.GetPointPosition(0));
        minigame.PointerMove(minigame.GetPointPosition(4));
        minigame.PointerMove(minigame.GetPointPosition(8));
        AudioSource first = RadarVoice(audio);

        // La pantalla no reabre el intento sin un sensor en escena: se reinicia a mano, como haría
        // el jugador al volver a mirar la pantalla con el sensor conectado.
        minigame.Begin();
        minigame.Pattern.SetTargets(0, 4, 8);
        minigame.PointerDown(minigame.GetPointPosition(0));
        minigame.PointerMove(minigame.GetPointPosition(4));
        minigame.PointerMove(minigame.GetPointPosition(8));

        Assert.AreSame(first, RadarVoice(audio), "una sola voz: la segunda resolución reinicia, no encima");
        Assert.AreEqual(1, CountSourcesUsing(audio, LoadDesignClip()));

        Object.DestroyImmediate(root);
    }

    [Test]
    public void WithoutAnAudioController_SolvingStillWorks()
    {
        ClearSingleton();
        var root = new GameObject("RadarTests_Root");
        SensorScreen lateral = NewScreen(root, SensorType.Izquierdo);
        LeftSensorMinigame minigame = lateral.gameObject.AddComponent<LeftSensorMinigame>();

        lateral.BeginFocus();
        minigame.Begin();                         // sin sensor en escena la pantalla no lo abre sola
        minigame.Pattern.SetTargets(0, 4, 8);

        Assert.DoesNotThrow(() =>
        {
            minigame.PointerDown(minigame.GetPointPosition(0));
            minigame.PointerMove(minigame.GetPointPosition(4));
            minigame.PointerMove(minigame.GetPointPosition(8));
        });

        Object.DestroyImmediate(root);
    }

    // ── Utilidades de escena ───────────────────────────────────────────────

    [SetUp]
    public void SetUp()
    {
        // El singleton es estático y otra suite puede haber dejado uno vivo apuntando a un
        // GameObject ya destruido: se limpia antes de cada prueba de esta clase.
        ClearSingleton();
    }

    [TearDown]
    public void TearDown()
    {
        ClearSingleton();
    }

    private static CabinAudioController NewAudioController(GameObject root)
    {
        var go = new GameObject("Audio_S5-16_Test");
        go.transform.SetParent(root.transform, false);
        var controller = go.AddComponent<CabinAudioController>();
        if (CabinAudioController.Instance != controller)
        {
            typeof(CabinAudioController)
                .GetMethod("Awake", System.Reflection.BindingFlags.Instance |
                                  System.Reflection.BindingFlags.NonPublic)
                .Invoke(controller, null);
        }
        return controller;
    }

    private static SensorScreen NewScreen(GameObject root, SensorType type)
    {
        var go = new GameObject("Sensor_" + type);
        go.transform.SetParent(root.transform, false);
        var screen = go.AddComponent<SensorScreen>();
        screen.Configure(type, null, null, null);
        return screen;
    }

    private static void ClearSingleton()
    {
        typeof(CabinAudioController)
            .GetProperty("Instance", System.Reflection.BindingFlags.Public |
                                    System.Reflection.BindingFlags.Static)
            .SetValue(null, null);
    }

    private static void AssignSfxGroup(CabinAudioController controller, AudioMixerGroup group)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("sfxGroup").objectReferenceValue = group;
        serialized.ApplyModifiedProperties();
    }

    // ── Utilidades ─────────────────────────────────────────────────────────

    /// <summary>Pulsa la casilla del Trasero que lleva el número pedido (el acomodo es aleatorio).</summary>
    private static void SelectNumber(RearSensorMinigame minigame, int number)
    {
        for (int i = 0; i < minigame.Cells.Count; i++)
        {
            if (minigame.Cells[i] == number)
            {
                minigame.SelectCell(i);
                return;
            }
        }
    }

    private static AudioClip LoadDesignClip() =>
        AssetDatabase.LoadAssetAtPath<AudioClip>(RadarSoundInstaller.ClipPath);

    private static void AssignClip(CabinAudioController controller, AudioClip clip)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("radarClip").objectReferenceValue = clip;
        serialized.ApplyModifiedProperties();
    }

    private static AudioSource RadarVoice(CabinAudioController controller) =>
        (AudioSource)typeof(CabinAudioController)
            .GetField("radarSource", System.Reflection.BindingFlags.Instance |
                                      System.Reflection.BindingFlags.NonPublic)
            .GetValue(controller);

    private static float ReadVolume(CabinAudioController controller, string field) =>
        (float)typeof(CabinAudioController)
            .GetField(field, System.Reflection.BindingFlags.Instance |
                              System.Reflection.BindingFlags.NonPublic)
            .GetValue(controller);

    private static object ReadObject(CabinAudioController controller, string field) =>
        typeof(CabinAudioController)
            .GetField(field, System.Reflection.BindingFlags.Instance |
                              System.Reflection.BindingFlags.NonPublic)
            .GetValue(controller);

    private static int CountSourcesUsing(CabinAudioController controller, AudioClip clip)
    {
        int count = 0;
        foreach (AudioSource source in controller.GetComponents<AudioSource>())
        {
            if (source.clip == clip) count++;
        }
        return count;
    }
}