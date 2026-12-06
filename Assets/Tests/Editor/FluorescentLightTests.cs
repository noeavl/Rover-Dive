// Assets/Tests/Editor/FluorescentLightTests.cs
using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-17 — Zumbido de luz fluorescente de las pantallas de los cuatro sensores: Frente, Trasero,
/// Izquierdo (topográfico) y Derecho. El Derecho entró por decisión del PM: debe sonar igual que los demás.
/// Cubre los cuatro escenarios de la HU (suena al activar, suena al revisar sin solaparse, un solo
/// efecto compartido y no tapa el ambiente ni los avisos críticos) mas el apagado por energía 0, que deja
/// la pantalla muda.
///
/// El zumbido se comprueba por el estado de la fuente dedicada del <see cref="CabinAudioController"/>,
/// no por el audio reproducido: en EditMode por lotes no hay dispositivo de salida y una aserción sobre
/// <c>isPlaying</c> sería frágil. Lo que se verifica es el cableado real: qué pantalla dispara, sobre qué
/// fuente, con qué clip, en bucle o no, y a qué volumen relativo.
/// </summary>
public class FluorescentLightTests
{
    private const BindingFlags AnyInstance =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private GameObject root;
    private CabinAudioController audio;

    [SetUp]
    public void SetUp()
    {
        // El singleton es estático y una ejecución anterior (u otra suite) puede haber dejado uno vivo
        // apuntando a un GameObject ya destruido: se limpia antes de crear el de esta prueba.
        ClearSingleton();

        root = new GameObject("FluorescentLightTests_Root");
        audio = NewAudioController("Audio_S5-17_Test");
        AssignClip(LoadDesignClip());
    }

    [TearDown]
    public void TearDown()
    {
        ClearSingleton();
        if (root != null) Object.DestroyImmediate(root);
        root = null;
        audio = null;
    }

    // ── Escenario 1: suena al activar ──────────────────────────────────────

    [Test]
    public void OpeningTheFrontSensor_PlaysTheFluorescentSound()
    {
        SensorScreen front = NewScreen(SensorType.Frente);

        front.BeginFocus();

        AudioSource voice = FluorescentVoice();
        Assert.IsNotNull(voice, "Abrir el Sensor Frente debe prender la voz del zumbido");
        Assert.AreEqual(LoadDesignClip(), voice.clip, "Debe sonar el clip del diseño");
        Assert.IsFalse(voice.loop, "Es un efecto de una sola vez, nunca en bucle");
        Assert.AreEqual(FluorescentVolume(), voice.volume, 1e-3f, "Debe sonar al volumen de interfaz configurado");
    }

    [Test]
    public void OpeningTheRearSensor_PlaysTheSameFluorescentSound()
    {
        SensorScreen rear = NewScreen(SensorType.Trasero);

        rear.BeginFocus();

        AudioSource voice = FluorescentVoice();
        Assert.IsNotNull(voice, "Abrir el Sensor Trasero debe prender la voz del zumbido");
        Assert.AreEqual(LoadDesignClip(), voice.clip, "El Trasero usa el mismo clip que el Frente");
    }

    // ── Escenario 2: suena al revisar, sin solaparse ───────────────────────

    [Test]
    public void RevisitingTheSensor_ReusesOneVoice_InsteadOfOverlapping()
    {
        SensorScreen front = NewScreen(SensorType.Frente);

        front.BeginFocus();
        int voicesAfterFirstActivation = audio.GetComponents<AudioSource>().Length;
        AudioSource firstVoice = FluorescentVoice();

        // El jugador sale y vuelve a entrar mientras el zumbido aún suena.
        front.EndFocus();
        front.BeginFocus();

        Assert.AreEqual(voicesAfterFirstActivation, audio.GetComponents<AudioSource>().Length,
            "Volver a revisar no debe añadir otra voz que se superponga");
        Assert.AreSame(firstVoice, FluorescentVoice(), "Las dos activaciones comparten una única fuente");
        Assert.AreEqual(1, CountSourcesUsing(LoadDesignClip()),
            "Solo una fuente del controlador puede estar usando el zumbido a la vez");
        Assert.IsFalse(FluorescentVoice().loop, "El zumbido no se queda sonando en bucle");
    }

    // ── Al salir, el zumbido se apaga con un fundido ───────────────────────

    [Test]
    public void LeavingTheSensor_FadesTheHumOutInsteadOfLettingItRing()
    {
        SensorScreen front = NewScreen(SensorType.Frente);
        front.BeginFocus();
        Assert.IsFalse(IsFading(), "Entrar no debe dejar un fundido de salida pendiente");

        front.EndFocus();

        Assert.IsTrue(IsFading(), "Salir debe arrancar el fundido de salida, no cortar en seco");
        Assert.IsFalse(FluorescentVoice().loop, "El zumbido sigue siendo un one-shot, no un bucle");
        // El corte definitivo lo hace la corrutina al terminar; aquí solo se comprueba que arrancó.
        Assert.IsNotNull(FluorescentVoice(), "La fuente debe sobrevivir al fundido");
    }

    [Test]
    public void LeavingOneOrientationScreen_DoesNotStopTheHumOfTheOther()
    {
        SensorScreen front = NewScreen(SensorType.Frente);
        SensorScreen lateral = NewScreen(SensorType.Izquierdo);

        front.BeginFocus();
        front.EndFocus();

        // El lateral también lleva este zumbido: salir de él no debe tocar el del frontal.
        lateral.BeginFocus();
        lateral.EndFocus();

        Assert.IsNotNull(FluorescentVoice(), "El zumbido del frontal no desaparece por salir de otra pantalla");
    }

        [Test]
        public void ReenteringDuringTheFadeOut_RestartsTheHum()
        {
            SensorScreen front = NewScreen(SensorType.Frente);

            front.BeginFocus();
            front.EndFocus();               // arranca el fundido de salida
            front.BeginFocus();             // el jugador vuelve a entrar enseguida

            Assert.AreEqual(FluorescentVolume(), FluorescentVoice().volume, 1e-3f,
                "Volver a entrar debe devolver el zumbido a su volumen, no dejarlo a medio fundir");
            Assert.IsFalse(IsFading(), "El fundido de salida anterior debe quedar cancelado");
            Assert.IsTrue(FluorescentVoice().isPlaying, "El zumbido debe estar sonando otra vez");
    }

    // ── Escenario 3: un solo efecto para los dos sensores ──────────────────

    [Test]
    public void BothOrientationSensors_ProduceTheSameSound()
    {
        SensorScreen front = NewScreen(SensorType.Frente);
        SensorScreen rear = NewScreen(SensorType.Trasero);

        front.BeginFocus();
        AudioClip frontClip = FluorescentVoice().clip;
        float frontVolume = FluorescentVoice().volume;
        front.EndFocus();

        rear.BeginFocus();
        AudioSource rearVoice = FluorescentVoice();

        Assert.AreEqual(frontClip, rearVoice.clip, "El mismo clip para los dos sensores");
        Assert.AreEqual(frontVolume, rearVoice.volume, 1e-3f, "El mismo volumen para los dos sensores");
        Assert.AreSame(rearVoice, FluorescentVoice(), "La misma máquina: una sola voz");
    }

    // ── Escenario 4: no tapa lo demás ──────────────────────────────────────

    [Test]
    public void FluorescentVolume_StaysBelowTheCriticalAlerts()
    {
        float alarm = ReadVolume("alarmVolume");
        float fluorescent = FluorescentVolume();

        Assert.Less(fluorescent, alarm, "El zumbido debe quedar por debajo de la alarma de oxígeno");
    }

    [Test]
    public void FluorescentSource_RoutesToTheSfxGroup_LikeTheRestOfTheInterface()
    {
        NewScreen(SensorType.Frente).BeginFocus();

        AudioSource voice = FluorescentVoice();
        Assert.IsNotNull(voice, "La voz debe existir");
        Assert.AreEqual(ReadObject("sfxGroup"), voice.outputAudioMixerGroup, "Debe ir al grupo de efectos de interfaz");
        Assert.AreEqual(0f, voice.spatialBlend, 1e-3f, "Es un sonido de interfaz, no del mundo");
    }

    // ── El apagado por energía 0 deja la pantalla muda ─────────────────────

    [Test]
    public void OpeningTheSensorWithTheVehicleOff_StaysSilent()
    {
        GameObject powerGO = new GameObject("Power_S5-17_Test");
        var power = powerGO.AddComponent<VehiclePowerController>();
        SetShutdown(power, true);

        SensorScreen front = NewScreen(SensorType.Frente);
        front.PowerController = power;

        Assert.IsFalse(front.IsPowered, "Con el vehículo apagado la pantalla está sin energía");
        front.BeginFocus();

        Assert.IsFalse(front.IsFocused, "Una pantalla muerta no se enfoca");
        Assert.IsFalse(HasVoice(), "Una pantalla muerta no enciende el zumbido");

        Object.DestroyImmediate(powerGO);
    }

    // ── El zumbido también suena en el sensor topográfico (lateral) ────────

    [Test]
    public void OpeningTheLateralSensor_PlaysTheSameFluorescentSound()
    {
        SensorScreen lateral = NewScreen(SensorType.Izquierdo);

        lateral.BeginFocus();

        AudioSource voice = FluorescentVoice();
        Assert.IsNotNull(voice, "Abrir el Sensor Izquierdo debe prender la voz del zumbido");
        Assert.AreEqual(LoadDesignClip(), voice.clip, "El lateral usa el mismo clip que el Frente");
        Assert.IsFalse(voice.loop, "Es un efecto de una sola vez, nunca en bucle");
        Assert.AreEqual(FluorescentVolume(), voice.volume, 1e-3f, "Debe sonar al volumen de interfaz configurado");
    }

    [Test]
    public void LeavingTheLateralSensor_FadesTheHumOut()
    {
        SensorScreen lateral = NewScreen(SensorType.Izquierdo);

        lateral.BeginFocus();
        lateral.EndFocus();

        Assert.IsTrue(IsFading(), "Salir del lateral debe arrancar el fundido de salida, no cortar en seco");
    }

    // ── El Sensor Derecho también lleva este sonido (decisión del PM) ──────

    [Test]
    public void OpeningTheRightSensor_PlaysTheSameFluorescentSound()
    {
        // Sustituye a «NonOrientationScreens_StaySilent»: el Derecho ya no es la pantalla muda. El PM pidió
        // que tenga el mismo sonido de enfoque que los demás sensores.
        SensorScreen right = NewScreen(SensorType.Derecho);

        right.BeginFocus();

        AudioSource voice = FluorescentVoice();
        Assert.IsNotNull(voice, "Abrir el Sensor Derecho debe prender la voz del zumbido, como los otros tres");
        Assert.AreEqual(LoadDesignClip(), voice.clip, "El Derecho usa el mismo clip que Frente, Trasero e Izquierdo");
        Assert.IsFalse(voice.loop, "Es un efecto de una sola vez, nunca en bucle");
    }

    // ── El clip del diseño está importado en el proyecto ───────────────────

    [Test]
    public void DesignClip_IsImportedInTheProject()
    {
        AudioClip clip = LoadDesignClip();

        Assert.IsNotNull(clip, "El clip del diseño debe existir en " + FluorescentLightInstaller.ClipPath);
        Assert.Greater(clip.length, 0f, "El clip debe tener duración");
    }

    // ── Utilidades ─────────────────────────────────────────────────────────

    private CabinAudioController NewAudioController(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        CabinAudioController controller = go.AddComponent<CabinAudioController>();

        // AddComponent no siempre ejecuta Awake en modo edición; se invoca de forma determinista.
        // Es idempotente: si Awake ya corrió, Instance ya es este mismo componente.
        if (CabinAudioController.Instance != controller)
        {
            InvokeAwake(controller);
        }

        Assert.AreSame(controller, CabinAudioController.Instance, "El controlador de audio debe ser el singleton de la prueba");
        return controller;
    }

    private SensorScreen NewScreen(SensorType type)
    {
        GameObject go = new GameObject("Sensor_" + type);
        go.transform.SetParent(root.transform, false);
        var screen = go.AddComponent<SensorScreen>();
        screen.Configure(type, null, null, null);
        return screen;
    }

    private bool HasVoice()
    {
        return FluorescentVoice() != null;
    }

    /// <summary>
    /// True mientras hay un fundido de salida en curso. Se lee el campo privado de la corrutina para no
    /// depender de que el motor avance los frames: en EditMode no hay Update que mueva la corrutina.
    /// </summary>
    private bool IsFading()
    {
        return ReadField("fluorescentFadeCo") != null;
    }

    private AudioSource FluorescentVoice()
    {
        return ReadObject("fluorescentSource") as AudioSource;
    }

    private float FluorescentVolume()
    {
        return ReadVolume("fluorescentVolume");
    }

    private float ReadVolume(string field)
    {
        return Convert.ToSingle(ReadField(field));
    }

    private object ReadObject(string field)
    {
        return ReadField(field);
    }

    private object ReadField(string field)
    {
        return typeof(CabinAudioController)
            .GetField(field, AnyInstance)
            .GetValue(audio);
    }

    private void AssignClip(AudioClip clip)
    {
        var serialized = new SerializedObject(audio);
        SerializedProperty property = serialized.FindProperty("fluorescentClip");
        property.objectReferenceValue = clip;
        serialized.ApplyModifiedProperties();
    }

    private static AudioClip LoadDesignClip()
    {
        return AssetDatabase.LoadAssetAtPath<AudioClip>(FluorescentLightInstaller.ClipPath);
    }

    private int CountSourcesUsing(AudioClip clip)
    {
        if (clip == null)
        {
            return 0;
        }

        int count = 0;
        foreach (AudioSource source in audio.GetComponents<AudioSource>())
        {
            if (source.clip == clip)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Deja el singleton en null sin depender de que OnDestroy corra en modo edición.</summary>
    private static void ClearSingleton()
    {
        typeof(CabinAudioController)
            .GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)
            .SetValue(null, null);
    }

    /// <summary>Invoca el Awake privado, que es donde el controlador se registra como singleton.</summary>
    private static void InvokeAwake(CabinAudioController controller)
    {
        MethodInfo awake = typeof(CabinAudioController).GetMethod("Awake", AnyInstance);
        awake.Invoke(controller, null);
    }

    /// <summary>
    /// Fija el apagado del vehículo. <c>isShutdown</c> es estado interno que solo se enciende en Start,
    /// y en modo edición Start no siempre corre: se escribe por reflexión para no depender de eso.
    /// </summary>
    private static void SetShutdown(VehiclePowerController power, bool value)
    {
        typeof(VehiclePowerController)
            .GetField("isShutdown", AnyInstance)
            .SetValue(power, value);
    }
}