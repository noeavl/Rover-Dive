using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

/// <summary>Ambiente propio del nivel 2: clip, importación, empalme, cambio en el AudioManager y prefab.</summary>
public class LevelAmbientTests
{
    // ── El clip del diseño ────────────────────────────────────────────────

    [Test]
    public void Level2Clip_ExistsAsStereoPcmAudio44k()
    {
        AudioClip clip = LoadClip();
        Assert.AreEqual(2, clip.channels, "el ambiente del nivel es estéreo, como el base");
        Assert.AreEqual(44100, clip.frequency, "44.1 kHz");
        Assert.Greater(clip.length, 36f, "el clip del diseño dura 36.17 s: es una cama, no un tic");
        Assert.Less(clip.length, 36.3f);
    }

    [Test]
    public void Level2Clip_StaysUnderTheProjectPeakCeiling()
    {
        AudioClip clip = LoadClip();
        var data = new float[clip.samples * clip.channels];
        Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer el clip");
        float peak = 0f;
        foreach (float sample in data) peak = Mathf.Max(peak, Mathf.Abs(sample));
        Assert.Less(peak, 0.9f, "techo del proyecto: −1 dBFS");
    }

    [Test]
    public void Level2Clip_LoopsWithoutAClick()
    {
        // El archivo terminaba en mitad del contenido en el canal izquierdo (salto 3550 contra un p99 de
        // 75): viene cerrado con un crossfade circular de 60 ms y su empalme ya es un paso normal.
        AudioClip clip = LoadClip();
        var data = new float[clip.samples * clip.channels];
        Assert.IsTrue(clip.GetData(data, 0));
        int ch = clip.channels;
        Assert.Less(Mathf.Abs(data[0] - data[data.Length - ch]), 0.05f,
            "el empalme del bucle no puede oírse");
    }

    [Test]
    public void Level2Importer_IsReadyForASeamlessLoop()
    {
        LevelAmbientInstaller.ConfigureClip();   // idempotente

        AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(LevelAmbientInstaller.Level2ClipPath);
        Assert.IsNotNull(importer, "el clip debe existir: " + LevelAmbientInstaller.Level2ClipPath);
        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType);
        Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat, "PCM: el lazo no lleva hueco de codificador");
        Assert.AreEqual(AudioSampleRateSetting.OverrideSampleRate, s.sampleRateSetting);
        Assert.AreEqual(44100, s.sampleRateOverride);
        Assert.IsTrue(s.preloadAudioData);
        Assert.IsFalse(importer.forceToMono, "el ambiente no se aplana a mono");
    }

    // ── El cambio de ambiente en el AudioManager ──────────────────────────

    [Test]
    public void SetAmbientLoop_SwapsTheClip_AndNullReturnsToTheBase()
    {
        var go = new GameObject("Audio_Nivel2_Test");
        var audio = go.AddComponent<CabinAudioController>();
        AssignClip(audio, "ambientLoop", LoadClip("ambient_1_loop"));
        AssignSource(audio);
        InvokeAwake(audio);

        audio.StartLevelAudio();
        AudioSource source = audio.AmbientSource;
        Assert.IsNotNull(source, "el nivel debe arrancar con su fuente de ambiente");
        Assert.AreEqual(audio.AmbientLoop, source.clip, "arranca con el clip base");

        AudioClip level2 = LoadClip();
        audio.SetAmbientLoop(level2);
        Assert.AreEqual(level2, audio.AmbientLoop, "el nivel 2 manda su propio loop");
        Assert.AreEqual(level2, source.clip, "la fuente ya arrancada cambia de clip");

        audio.SetAmbientLoop(null);
        Assert.AreEqual(LoadClip("ambient_1_loop"), audio.AmbientLoop,
            "sin loop propio, vuelve al ambiente base del AudioManager");

        ClearSingleton();
        Object.DestroyImmediate(go);
    }

    [Test]
    public void PrefabOfMission2_CarriesTheLevelAmbientLoop()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Mision2PlanoBuilder.PrefabPath);
        Assert.IsNotNull(prefab, "falta el prefab de la Misión 2: genéralo desde Tools/Rover-Dive/Niveles");

        LevelDefinition level = prefab.GetComponent<LevelDefinition>();
        Assert.IsNotNull(level, "el prefab debe traer su LevelDefinition");
        Assert.AreEqual(LoadClip(), level.AmbientLoop, "el prefab no lleva el ambiente del nivel 2");

        // El mismo loop es la presencia lejana del nivel: misma cama, más grave y en 3D.
        LevelAtmosphere atmosphere = prefab.GetComponentInChildren<LevelAtmosphere>(true);
        Assert.IsNotNull(atmosphere, "el prefab debe traer su LevelAtmosphere");
        Assert.AreEqual(LoadClip(), atmosphere.PresenceLoop,
            "la presencia lejana debe ser el mismo ambiente del nivel");
    }

    // ── La mezcla de la cama ──────────────────────────────────────────────

    [Test]
    public void SampleScene_SerializesTheAmbientFaderAtTheDocumentedMixValue()
    {
        // La escena venía a 0.35 desde el audio base (S1-05): 2.4 dB bajo la tabla de niveles, y el loop
        // del nivel 2 quedaba lejos detrás del motor. Aquí se ancla el valor para que no vuelva a derivar.
        string scene = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
        Assert.That(scene, Does.Contain("ambientVolume: 0.42"),
            "el fader del ambiente debe quedar en 0.42: por encima del 0.35 viejo y por debajo de la cabina");
    }

    [Test]
    public void RaisingTheBed_StaysInsideTheSonyEnvelope()
    {
        // Regla Sony ASWG-R001: programa −24 LUFS ±2 y techo −1 dBTP. La cama no toca el clip, así que el
        // techo sigue intacto; aquí se comprueba que el clip no lleva picos cerca de 0 dBFS.
        AudioClip clip = LoadClip();
        var data = new float[clip.samples * clip.channels];
        Assert.IsTrue(clip.GetData(data, 0));
        float peak = 0f;
        foreach (float sample in data) peak = Mathf.Max(peak, Mathf.Abs(sample));
        Assert.Less(peak, 0.89f, "con el fader subido el clip sigue por debajo de −1 dBTP");
    }

    // ── Utilidades ────────────────────────────────────────────────────────

    private static AudioClip LoadClip() =>
        AssetDatabase.LoadAssetAtPath<AudioClip>(LevelAmbientInstaller.Level2ClipPath);

    private static AudioClip LoadClip(string name) =>
        AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ambient/" + name + ".wav");

    private static void AssignClip(CabinAudioController controller, string field, AudioClip clip)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty(field).objectReferenceValue = clip;
        serialized.ApplyModifiedProperties();
    }

    private static void AssignSource(CabinAudioController controller)
    {
        var source = controller.gameObject.AddComponent<AudioSource>();
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("ambientSource").objectReferenceValue = source;
        serialized.ApplyModifiedProperties();
    }

    private static void InvokeAwake(CabinAudioController controller) =>
        typeof(CabinAudioController)
            .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(controller, null);

    private static void ClearSingleton() =>
        typeof(CabinAudioController)
            .GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .SetValue(null, null);
}