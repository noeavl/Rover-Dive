using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>S5-10 — Clips de monstruo y cabina: existen, son mono PCM 44.1 kHz y el instalador los deja como one-shot.</summary>
public class MonsterCabinAudioTests
{
    [Test]
    public void DesignClips_ExistAsMonoPcmAudio44k()
    {
        AssertClip(MonsterCabinAudioInstaller.ClipImpactPath, 2.5f);
        AssertClip(MonsterCabinAudioInstaller.ClipSuffocatingPath, 180f);
        AssertClip(MonsterCabinAudioInstaller.ClipDeathPath, 6f);
    }

    [Test]
    public void ConfigureClips_LeavesTheImporterAsSfxOneShot()
    {
        MonsterCabinAudioInstaller.ConfigureClips();   // idempotente: reescribe los mismos valores

        AssertImporter(MonsterCabinAudioInstaller.ClipImpactPath);
        AssertImporter(MonsterCabinAudioInstaller.ClipSuffocatingPath);
        AssertImporter(MonsterCabinAudioInstaller.ClipDeathPath);
    }

    // ── Task 2: familia de efectos con fuente propia ────────────────────────

    [Test]
    public void MonsterImpact_UsesOneDedicatedVoice_AboveAmbientBelowDeath()
    {
        var go = new GameObject("Audio_S5-10_Test");
        var c = go.AddComponent<CabinAudioController>();
        AssignClip(c, "monsterImpactClip", Load(MonsterCabinAudioInstaller.ClipImpactPath));

        c.PlayMonsterImpact();
        AudioSource v = Voice(c, "monsterImpactSource");
        Assert.IsNotNull(v, "PlayMonsterImpact debe prender su voz");
        Assert.AreEqual(Load(MonsterCabinAudioInstaller.ClipImpactPath), v.clip, "debe sonar el clip del diseño");
        Assert.IsFalse(v.loop, "es un golpe, nunca un bucle");
        Assert.AreEqual(c.MonsterImpactVolume, v.volume, 1e-3f);

        c.PlayMonsterImpact();
        Assert.AreSame(v, Voice(c, "monsterImpactSource"), "un solo golpe: reutiliza la voz, no encima otra");
        Assert.AreEqual(1, CountSourcesUsing(c, Load(MonsterCabinAudioInstaller.ClipImpactPath)), "no se encima otra voz");

        Object.DestroyImmediate(go);
    }

    [Test]
    public void Volumes_StayBetweenTheAmbienceAndTheCriticalAlerts()
    {
        var go = new GameObject("Audio_S5-10_Test");
        var c = go.AddComponent<CabinAudioController>();

        Assert.Greater(c.MonsterInteractVolume, ReadVolume(c, "ambientVolume"), "interacción por encima del ambiente");
        Assert.Greater(c.MonsterImpactVolume, ReadVolume(c, "ambientVolume"), "golpe por encima del ambiente");
        Assert.Less(c.MonsterInteractVolume, c.MonsterDeathVolume, "interacción por debajo de la muerte");
        Assert.Less(c.MonsterImpactVolume, c.MonsterDeathVolume, "golpe por debajo de la muerte");
        Assert.Less(c.RockBreakVolume, c.MonsterDeathVolume, "roca por debajo de la muerte");

        Object.DestroyImmediate(go);
    }

    [Test]
    public void WithoutClips_TheEffectsDegradeToTheSynthesizedPlaceholder()
    {
        var go = new GameObject("Audio_S5-10_Test");
        var c = go.AddComponent<CabinAudioController>();

        Assert.DoesNotThrow(() => c.PlayMonsterImpact());
        Assert.IsNotNull(Voice(c, "monsterImpactSource"), "sin clip sigue sonando el provisional");

        Object.DestroyImmediate(go);
    }

    [Test]
    public void EveryEffectVoice_RoutesToTheSfxGroup()
    {
        var root = new GameObject("Root");
        var c = NewAudioController(root);
        AssignClip(c, "monsterDeathClip", Load(MonsterCabinAudioInstaller.ClipDeathPath));

        // El grupo SFX del mixer del proyecto: sin él la aserción sería null == null y no probaría nada.
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer");
        Assert.IsNotNull(mixer, "falta el mixer del proyecto");
        AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
        Assert.Greater(groups.Length, 0, "el mixer debe tener un grupo SFX");
        AssignSfxGroup(c, groups[0]);

        c.PlayMonsterDeath();
        AudioSource voice = Voice(c, "monsterDeathSource");
        Assert.IsNotNull(voice, "PlayMonsterDeath debe prender su voz");
        Assert.AreEqual(groups[0], voice.outputAudioMixerGroup, "el efecto debe ir al grupo SFX");
        Assert.AreEqual(0f, voice.spatialBlend, 1e-3f, "es un sonido de cabina, no del mundo");

        Object.DestroyImmediate(root);
    }

    // ── Task 3: un solo punto de disparo ───────────────────────────────────

    [Test]
    public void Gateway_RoutesEveryMonsterSoundToTheController()
    {
        var root = new GameObject("Root");
        var c = NewAudioController(root);
        AssignClip(c, "monsterInteractClip", Load(MonsterCabinAudioInstaller.ClipSuffocatingPath));
        AssignClip(c, "monsterImpactClip", Load(MonsterCabinAudioInstaller.ClipImpactPath));
        AssignClip(c, "monsterDeathClip", Load(MonsterCabinAudioInstaller.ClipDeathPath));

        MonsterAudioGateway.MonsterInteract();
        Assert.IsNotNull(Voice(c, "monsterInteractSource"), "la interacción debe sonar por el gateway");
        MonsterAudioGateway.MonsterImpact();
        Assert.IsNotNull(Voice(c, "monsterImpactSource"), "el golpe debe sonar por el gateway");
        MonsterAudioGateway.MonsterDeath();
        Assert.IsNotNull(Voice(c, "monsterDeathSource"), "la muerte debe sonar por el gateway");
        MonsterAudioGateway.RockBreak();
        Assert.IsNotNull(Voice(c, "rockBreakSource"), "la roca debe sonar por el gateway");

        Assert.AreEqual(4, MonsterAudioGateway.PlayCount, "los cuatro sonidos pasan por el gateway");

        Object.DestroyImmediate(root);
    }

    [Test]
    public void Gateway_WithoutController_DoesNotThrowAndDoesNotCount()
    {
        ClearSingleton();

        Assert.DoesNotThrow(() => MonsterAudioGateway.MonsterImpact());
        Assert.DoesNotThrow(() => MonsterAudioGateway.RockBreak());
        Assert.AreEqual(0, MonsterAudioGateway.PlayCount, "sin controller no se cuenta ningún disparo");
    }

    // ── Task 4: ambiente que respira con la tensión ────────────────────────

    [Test]
    public void Tension_RaisesTheAmbientAndReturnsToCalmSmoothly()
    {
        var go = new GameObject("Audio_S5-10_Test");
        var c = go.AddComponent<CabinAudioController>();
        var ambient = go.AddComponent<AudioSource>();
        ambient.loop = true;
        SetField(c, "ambientSource", ambient);

        c.SetAmbientTension(1f);
        Assert.AreEqual(1f, c.AmbientTension, 1e-3f);
        c.TickAmbientTension(10f);
        Assert.AreEqual(c.AmbientTenseVolume, ambient.volume, 1e-2f, "con el peligro encima el ambiente sube");

        c.SetAmbientTension(0f);
        Assert.AreEqual(0f, c.AmbientTension, 1e-3f);
        c.TickAmbientTension(10f);
        Assert.AreEqual(ReadVolume(c, "ambientVolume"), ambient.volume, 1e-2f, "al alejarse vuelve a la calma");
        Assert.IsTrue(ambient.loop, "el bucle sigue sonando: nunca se rebobina");

        Object.DestroyImmediate(go);
    }

    [Test]
    public void Watcher_DrivesTensionFromProximity()
    {
        var root = new GameObject("Root");
        var c = NewAudioController(root);
        SetField(c, "ambientSource", c.gameObject.AddComponent<AudioSource>());

        var monster = new GameObject("Monster").AddComponent<MonsterController>();
        var vehicle = new GameObject("Vehicle").AddComponent<VehicleMovementController>();
        var watcher = new GameObject("Watcher").AddComponent<MonsterInterferenceWatcher>();
        watcher.Monster = monster;
        watcher.Vehicle = vehicle;
        watcher.InterferenceRadius = 15f;

        monster.transform.position = new Vector3(0f, 0f, 5f);   // dentro del radio
        watcher.Evaluate();
        Assert.Greater(c.AmbientTension, 0.5f, "cerca del monstruo la tensión sube");

        monster.transform.position = new Vector3(0f, 0f, 50f);  // muy lejos
        watcher.Evaluate();
        Assert.AreEqual(0f, c.AmbientTension, 1e-3f, "al alejarse la tensión vuelve a cero");

        Object.DestroyImmediate(root);
        Object.DestroyImmediate(monster.gameObject);
        Object.DestroyImmediate(vehicle.gameObject);
        Object.DestroyImmediate(watcher.gameObject);
    }

    // ── Task 5: enganche de roca y monstruo ────────────────────────────────

    [Test]
    public void RockBreaking_PlaysTheBreakSoundThroughTheGateway()
    {
        var root = new GameObject("Root");
        var c = NewAudioController(root);
        AssignClip(c, "rockBreakClip", Load(MonsterCabinAudioInstaller.ClipImpactPath));

        var roca = new GameObject("Roca").AddComponent<LaRoca>();
        roca.Break();

        Assert.IsTrue(roca.IsBroken, "la roca queda desactivada");
        Assert.IsNotNull(Voice(c, "rockBreakSource"), "la roca suena al romperse");

        roca.Break();   // idempotente: no vuelve a sonar
        Assert.AreEqual(1, MonsterAudioGateway.PlayCount, "la ruptura suena una sola vez");

        Object.DestroyImmediate(root);
        Object.DestroyImmediate(roca.gameObject);
    }

    [Test]
    public void RockBreaking_WithoutController_DoesNotThrow()
    {
        ClearSingleton();
        var roca = new GameObject("Roca").AddComponent<LaRoca>();

        Assert.DoesNotThrow(() => roca.Break());
        Assert.IsTrue(roca.IsBroken, "sin audio la roca igual queda rota");

        Object.DestroyImmediate(roca.gameObject);
    }

    [Test]
    public void Bridge_RoutesMonsterSoundEventToTheGateway()
    {
        var root = new GameObject("Root");
        var c = NewAudioController(root);
        AssignClip(c, "monsterImpactClip", Load(MonsterCabinAudioInstaller.ClipImpactPath));

        var monster = new GameObject("Monster").AddComponent<MonsterController>();
        var bridge = new GameObject("Bridge").AddComponent<MonsterSoundBridge>();
        bridge.Monster = monster;

        monster.RaiseSound(MonsterSoundEvent.Impact);

        Assert.IsNotNull(Voice(c, "monsterImpactSource"), "el evento del monstruo llega al audio");
        Assert.AreEqual(1, MonsterAudioGateway.PlayCount);

        Object.DestroyImmediate(root);
        Object.DestroyImmediate(monster.gameObject);
        Object.DestroyImmediate(bridge.gameObject);
    }

    // ── Task 6: mezcla clara ───────────────────────────────────────────────

    [Test]
    public void Mix_StaysClear_EveryFamilyInItsBand()
    {
        var go = new GameObject("Audio_S5-10_Test");
        var c = go.AddComponent<CabinAudioController>();

        Assert.Less(c.AmbientVolume, c.MonsterInteractVolume, "los efectos por encima del fondo ambiente");
        Assert.Less(c.EngineVolume, c.MonsterImpactVolume, "el golpe por encima del motor");
        Assert.LessOrEqual(c.MonsterDeathVolume, 1f, "nada pasa de 1 en el inspector");
        Assert.Less(c.AmbientTenseVolume, c.MonsterDeathVolume, "ni siquiera el ambiente tenso tapa la derrota");

        float peak = PeakOf(Load(MonsterCabinAudioInstaller.ClipDeathPath));
        Assert.Less(peak, 0.9f, "el clip más fuerte del diseño no satura: techo del proyecto −1 dBTP");

        Object.DestroyImmediate(go);
    }

    [Test]
    public void EveryTenseAmbient_StaysUnderTheEffects()
    {
        var go = new GameObject("Audio_S5-10_Test");
        var c = go.AddComponent<CabinAudioController>();

        Assert.Greater(c.AmbientTenseVolume, c.AmbientVolume, "tenso debe sonar más que en calma");
        Assert.Less(c.AmbientTenseVolume, c.MonsterImpactVolume, "pero sin tapar el golpe");

        Object.DestroyImmediate(go);
    }

    // ── Utilidades de escena ───────────────────────────────────────────────

    [SetUp]
    public void SetUp()
    {
        ClearSingleton();
        MonsterAudioGateway.ResetPlayCount();
    }

    [TearDown]
    public void TearDown()
    {
        ClearSingleton();
        MonsterAudioGateway.ResetPlayCount();
    }

    private static CabinAudioController NewAudioController(GameObject root)
    {
        var go = new GameObject("Audio_S5-10_Test");
        go.transform.SetParent(root.transform, false);
        var controller = go.AddComponent<CabinAudioController>();
        if (CabinAudioController.Instance != controller)
        {
            typeof(CabinAudioController)
                .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(controller, null);
        }
        return controller;
    }

    private static void ClearSingleton()
    {
        typeof(CabinAudioController)
            .GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .SetValue(null, null);
    }

    private static void AssignClip(CabinAudioController controller, string field, AudioClip clip)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty(field).objectReferenceValue = clip;
        serialized.ApplyModifiedProperties();
    }

    private static void AssignSfxGroup(CabinAudioController controller, AudioMixerGroup group)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("sfxGroup").objectReferenceValue = group;
        serialized.ApplyModifiedProperties();
    }

    private static AudioSource Voice(CabinAudioController controller, string field) =>
        (AudioSource)typeof(CabinAudioController)
            .GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(controller);

    private static float ReadVolume(CabinAudioController controller, string field) =>
        (float)typeof(CabinAudioController)
            .GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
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

    private static void SetField(CabinAudioController controller, string field, AudioSource value) =>
        typeof(CabinAudioController)
            .GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(controller, value);

    /// <summary>Pico absoluto del clip (0..1) leído de sus muestras reales.</summary>
    private static float PeakOf(AudioClip clip)
    {
        Assert.IsNotNull(clip, "el clip debe existir para medir su pico");
        var samples = new float[clip.samples * clip.channels];
        clip.GetData(samples, 0);

        float peak = 0f;
        foreach (float sample in samples)
        {
            float magnitude = Mathf.Abs(sample);
            if (magnitude > peak) peak = magnitude;
        }
        return peak;
    }

    // ── Utilidades ─────────────────────────────────────────────────────────

    private static AudioClip Load(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);

    private static void AssertClip(string path, float minSeconds)
    {
        AudioClip clip = Load(path);
        Assert.IsNotNull(clip, "Falta " + path);
        Assert.AreEqual(1, clip.channels, path + " debe ser mono");
        Assert.AreEqual(44100, clip.frequency, path + " debe ser 44.1 kHz");
        Assert.Greater(clip.length, minSeconds, path + " dura más de " + minSeconds + " s");
    }

    private static void AssertImporter(string path)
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