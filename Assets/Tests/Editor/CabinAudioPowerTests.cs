using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// El zumbido de cabina (cabin_loop) es equipo eléctrico: con energía 0 se corta y con la manivela
/// vuelve. El ambiente exterior no se toca.
/// </summary>
public class CabinAudioPowerTests
{
    private GameObject vehicle;
    private GameObject audioGO;
    private VehicleEnergyController energy;
    private VehicleEnergySettings energySettings;
    private VehiclePowerController power;
    private CabinAudioController audio;
    private AudioSource cabinSource;
    private AudioClip cabinClip;

    private const BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [SetUp]
    public void SetUp()
    {
        vehicle = new GameObject("Vehicle_CabinAudio_Test");
        energy = vehicle.AddComponent<VehicleEnergyController>();
        energySettings = ScriptableObject.CreateInstance<VehicleEnergySettings>();
        energy.Settings = energySettings;
        energy.Initialize();

        power = vehicle.AddComponent<VehiclePowerController>();
        power.EnergyController = energy;
        power.ResolveDependencies();

        audioGO = new GameObject("Audio_CabinAudio_Test");
        cabinSource = audioGO.AddComponent<AudioSource>();
        cabinClip = AudioClip.Create("cabin_loop", 4410, 1, 44100, false);
        audio = audioGO.AddComponent<CabinAudioController>();
        typeof(CabinAudioController).GetField("cabinSource", NonPublicInstance).SetValue(audio, cabinSource);
        typeof(CabinAudioController).GetField("cabinLoop", NonPublicInstance).SetValue(audio, cabinClip);
        typeof(CabinAudioController).GetField("levelStarted", NonPublicInstance).SetValue(audio, true);
        typeof(CabinAudioController).GetMethod("Awake", NonPublicInstance).Invoke(audio, null);

        cabinSource.clip = cabinClip;
        cabinSource.loop = true;
        cabinSource.volume = 0.5f;
        cabinSource.Play();
    }

    [TearDown]
    public void TearDown()
    {
        if (audioGO != null) Object.DestroyImmediate(audioGO);
        if (cabinClip != null) Object.DestroyImmediate(cabinClip);
        if (vehicle != null) Object.DestroyImmediate(vehicle);
        if (energySettings != null) Object.DestroyImmediate(energySettings);
    }

    [Test]
    public void EmptyTank_CutsTheCabinLoop()
    {
        energy.ConsumeExternal(energy.MaxEnergy);
        power.Evaluate();

        Assert.IsTrue(power.IsShutdown);
        Assert.IsFalse(cabinSource.isPlaying, "cabin_loop no debe sonar sin energía.");
        Assert.AreEqual(0f, cabinSource.volume, 1e-4f);
    }

    [Test]
    public void EnergyReturns_ResumesTheCabinLoop()
    {
        energy.ConsumeExternal(energy.MaxEnergy);
        power.Evaluate();
        Assert.IsFalse(cabinSource.isPlaying);

        energy.RestoreEnergy(74f);
        power.Evaluate();

        Assert.IsFalse(power.IsShutdown);
        Assert.IsTrue(cabinSource.isPlaying, "cabin_loop debe volver con la manivela.");
    }
}