using NUnit.Framework;
using UnityEngine;

public class VehicleEnergyControllerTests
{
    private GameObject go;
    private VehicleEnergyController controller;
    private VehicleEnergySettings settings;

    [SetUp]
    public void SetUp()
    {
        go = new GameObject("EnergyController_Test");
        controller = go.AddComponent<VehicleEnergyController>();
        settings = ScriptableObject.CreateInstance<VehicleEnergySettings>();
        controller.Settings = settings;
        controller.Initialize();
    }

    [TearDown]
    public void TearDown()
    {
        if (settings != null) Object.DestroyImmediate(settings);
        if (go != null) Object.DestroyImmediate(go);
    }

    // ── Scenario 1: Initialization ──────────────────────────────────────
    [Test]
    public void Initialize_SetsEnergyTo1000()
    {
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    // ── Scenario 2: Marcha 1 (40% × 3 = 1.2 u/s) ───────────────────────
    [Test]
    public void ConsumeStep_MarchaUno_Frente_DrainsAt40Percent()
    {
        // 1 second at 40% of 3 u/s = 1.2 u
        controller.ConsumeStep(Marcha.Uno, DireccionPalanca.Frente, 1f);
        Assert.AreEqual(998.8f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_MarchaUno_Derecha_DrainsAt40Percent()
    {
        controller.ConsumeStep(Marcha.Uno, DireccionPalanca.Derecha, 1f);
        Assert.AreEqual(998.8f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_MarchaUno_Izquierda_DrainsAt40Percent()
    {
        controller.ConsumeStep(Marcha.Uno, DireccionPalanca.Izquierda, 1f);
        Assert.AreEqual(998.8f, controller.CurrentEnergy, 1e-4f);
    }

    // ── Scenario 3: Marcha 2 (60% × 3 = 1.8 u/s) ───────────────────────
    [Test]
    public void ConsumeStep_MarchaDos_Frente_DrainsAt60Percent()
    {
        controller.ConsumeStep(Marcha.Dos, DireccionPalanca.Frente, 1f);
        Assert.AreEqual(998.2f, controller.CurrentEnergy, 1e-4f);
    }

    // ── Scenario 4: Marcha 3 (140% × 3 = 4.2 u/s) ──────────────────────
    [Test]
    public void ConsumeStep_MarchaTres_Frente_DrainsAt140Percent()
    {
        controller.ConsumeStep(Marcha.Tres, DireccionPalanca.Frente, 1f);
        Assert.AreEqual(995.8f, controller.CurrentEnergy, 1e-4f);
    }

    // ── Scenario 5: Forward gear selected, no direction action ──────────
    [Test]
    public void ConsumeStep_MarchaUno_Ninguna_NoDrain()
    {
        controller.ConsumeStep(Marcha.Uno, DireccionPalanca.Ninguna, 1f);
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_MarchaDos_Ninguna_NoDrain()
    {
        controller.ConsumeStep(Marcha.Dos, DireccionPalanca.Ninguna, 1f);
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_MarchaTres_Ninguna_NoDrain()
    {
        controller.ConsumeStep(Marcha.Tres, DireccionPalanca.Ninguna, 1f);
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    // Review Focus #1: Detras produces no movement → no drain
    [Test]
    public void ConsumeStep_MarchaUno_Detras_NoDrain()
    {
        controller.ConsumeStep(Marcha.Uno, DireccionPalanca.Detras, 1f);
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_MarchaDos_Detras_NoDrain()
    {
        controller.ConsumeStep(Marcha.Dos, DireccionPalanca.Detras, 1f);
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_MarchaTres_Detras_NoDrain()
    {
        controller.ConsumeStep(Marcha.Tres, DireccionPalanca.Detras, 1f);
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    // ── Scenario 6: Neutral ──────────────────────────────────────────────
    [Test]
    public void ConsumeStep_MarchaN_AnyDirection_NoDrain()
    {
        foreach (DireccionPalanca dir in System.Enum.GetValues(typeof(DireccionPalanca)))
        {
            controller.Initialize();
            controller.ConsumeStep(Marcha.N, dir, 1f);
            Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f, $"N + {dir} debe ser 0 consumo");
        }
    }

    // ── Scenario 7: Reversa (250% × 3 = 7.5 u/s, direction-independent) ─
    [Test]
    public void ConsumeStep_MarchaReversa_Ninguna_DrainsAt250Percent()
    {
        controller.ConsumeStep(Marcha.Reversa, DireccionPalanca.Ninguna, 1f);
        Assert.AreEqual(992.5f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_MarchaReversa_AnyDirection_DrainsAt250Percent()
    {
        foreach (DireccionPalanca dir in System.Enum.GetValues(typeof(DireccionPalanca)))
        {
            controller.Initialize();
            controller.ConsumeStep(Marcha.Reversa, dir, 1f);
            Assert.AreEqual(992.5f, controller.CurrentEnergy, 1e-4f, $"Reversa + {dir} debe drenar 7.5 u");
        }
    }

    // ── Scenario 8: Gear switch — only one multiplier at a time ─────────
    // (Review Focus #2)
    [Test]
    public void ConsumeStep_GearSwitch_DosThenTres_UsesOnlyCurrentMultiplier()
    {
        // One tick at Dos (1.8 u drained), then one tick at Tres (4.2 u drained)
        controller.ConsumeStep(Marcha.Dos, DireccionPalanca.Frente, 1f);
        float afterDos = controller.CurrentEnergy; // 998.2
        controller.ConsumeStep(Marcha.Tres, DireccionPalanca.Frente, 1f);
        // Only Tres applied in second tick: 998.2 - 4.2 = 994.0
        Assert.AreEqual(994.0f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_GearSwitch_TrestoN_StopsDrain()
    {
        // Review Focus #4: N stops drain in the same tick
        controller.ConsumeStep(Marcha.Tres, DireccionPalanca.Frente, 1f); // drains 4.2
        float afterTres = controller.CurrentEnergy;
        controller.ConsumeStep(Marcha.N, DireccionPalanca.Frente, 1f);
        Assert.AreEqual(afterTres, controller.CurrentEnergy, 1e-4f, "N must not drain anything");
    }

    [Test]
    public void ConsumeStep_GearSwitch_DosToReversa_SwitchesMultiplier()
    {
        controller.ConsumeStep(Marcha.Dos, DireccionPalanca.Frente, 1f); // drains 1.8
        float afterDos = controller.CurrentEnergy;
        controller.ConsumeStep(Marcha.Reversa, DireccionPalanca.Ninguna, 1f); // drains 7.5
        Assert.AreEqual(afterDos - 7.5f, controller.CurrentEnergy, 1e-4f);
    }

    // ── Scenario 9: Energy floor ─────────────────────────────────────────
    [Test]
    public void ConsumeStep_EnergyNeverGoesNegative()
    {
        controller.ConsumeStep(Marcha.Reversa, DireccionPalanca.Ninguna, 10000f);
        Assert.AreEqual(0f, controller.CurrentEnergy, 1e-4f);
    }

    // Review Focus #3: tiny remaining energy
    [Test]
    public void ConsumeStep_TinyRemainingEnergy_ClampsExactlyToZero()
    {
        // Set energy almost at zero via reflection/property setter
        // Use a large-enough drain to ensure we'd go negative
        controller.ConsumeStep(Marcha.Tres, DireccionPalanca.Frente, 10000f);
        Assert.AreEqual(0f, controller.CurrentEnergy, 0f, "Energy must be exactly 0, not slightly negative");
        Assert.GreaterOrEqual(controller.CurrentEnergy, 0f, "Energy must never be stored as negative");
    }

    // ── Scenario 10: Framerate-independent ──────────────────────────────
    [Test]
    public void ConsumeStep_SameRateRegardlessOfDeltaTimeStep()
    {
        // 2 seconds at 60 fps (120 × 1/60) vs 2 seconds at 30 fps (60 × 1/30)
        // Both must produce the same total drain for Marcha.Dos + Frente

        controller.Initialize();
        for (int i = 0; i < 120; i++)
            controller.ConsumeStep(Marcha.Dos, DireccionPalanca.Frente, 1f / 60f);
        float energy60fps = controller.CurrentEnergy;

        controller.Initialize();
        for (int i = 0; i < 60; i++)
            controller.ConsumeStep(Marcha.Dos, DireccionPalanca.Frente, 1f / 30f);
        float energy30fps = controller.CurrentEnergy;

        Assert.AreEqual(energy60fps, energy30fps, 0.01f,
            "Total drain over 2s must match regardless of frame count");
    }

    // ── Review Focus #5: null movementController doesn't crash ───────────
    [Test]
    public void Update_NullMovementController_DoesNotThrow()
    {
        // MovementController not assigned → controller.MovementController is null
        // ConsumeStep path is what Update calls, so test the guard directly
        Assert.DoesNotThrow(() =>
            controller.ConsumeStep(Marcha.N, DireccionPalanca.Ninguna, 0.016f));
    }

    // ── Logs & Debug Telemetry Toggle ────────────────────────────────────
    [Test]
    public void ToggleEnergyLogs_FlipsEnableState()
    {
        controller.EnableEnergyLogs = false;
        controller.ToggleEnergyLogs();
        Assert.IsTrue(controller.EnableEnergyLogs, "ToggleEnergyLogs debe cambiar de false a true");

        controller.ToggleEnergyLogs();
        Assert.IsFalse(controller.EnableEnergyLogs, "ToggleEnergyLogs debe cambiar de true a false");
    }

    [Test]
    public void EnableEnergyLogs_PropertyCanBeSetDirectly()
    {
        controller.EnableEnergyLogs = true;
        Assert.IsTrue(controller.EnableEnergyLogs);
        controller.EnableEnergyLogs = false;
        Assert.IsFalse(controller.EnableEnergyLogs);
    }

    // ── S3-02: consumo externo (sensores) sin alterar el consumo por marcha ──
    [Test]
    public void ConsumeExternal_ReducesEnergy_AndReturnsAmountConsumed()
    {
        float consumed = controller.ConsumeExternal(3f);

        Assert.AreEqual(3f, consumed, 1e-4f);
        Assert.AreEqual(997f, controller.CurrentEnergy, 1e-4f);
    }

    [TestCase(0f)]
    [TestCase(-5f)]
    [TestCase(float.NaN)]
    public void ConsumeExternal_NonPositiveAmount_IsIgnored(float amount)
    {
        Assert.AreEqual(0f, controller.ConsumeExternal(amount));
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeExternal_NeverDropsBelowZero()
    {
        float consumed = controller.ConsumeExternal(5000f);

        Assert.AreEqual(1000f, consumed, 1e-4f);
        Assert.AreEqual(0f, controller.CurrentEnergy, 1e-4f);
        Assert.AreEqual(0f, controller.ConsumeExternal(1f));
    }

    [Test]
    public void ConsumeExternal_DoesNotChangeGearConsumption()
    {
        controller.ConsumeExternal(10f);
        controller.ConsumeStep(Marcha.Tres, DireccionPalanca.Frente, 1f);

        // 1000 − 10 (externo) − 4.2 (Marcha 3: 140% × 3 u/s)
        Assert.AreEqual(985.8f, controller.CurrentEnergy, 1e-4f);
    }

    // ── S4-01: restauración manual con la manivela ─────────────────────
    [Test]
    public void RestoreEnergy_AddsTheRequestedAmount()
    {
        controller.ConsumeExternal(200f);

        float restored = controller.RestoreEnergy(74f);

        Assert.AreEqual(74f, restored, 1e-4f);
        Assert.AreEqual(874f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void RestoreEnergy_ClampsAtMaxEnergy()
    {
        controller.ConsumeExternal(30f);

        float restored = controller.RestoreEnergy(74f);

        Assert.AreEqual(30f, restored, 1e-4f, "Solo debe restaurarse lo que cabe en el tanque.");
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f, "La energía nunca pasa del máximo.");
    }

    [Test]
    public void RestoreEnergy_ReturnsZeroWhenTheTankIsFull()
    {
        Assert.IsTrue(controller.IsFull);

        float restored = controller.RestoreEnergy(74f);

        Assert.AreEqual(0f, restored, 1e-4f);
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void RestoreEnergy_IgnoresNonPositiveAmounts()
    {
        controller.ConsumeExternal(200f);

        Assert.AreEqual(0f, controller.RestoreEnergy(0f), 1e-4f);
        Assert.AreEqual(0f, controller.RestoreEnergy(-50f), 1e-4f);
        Assert.AreEqual(800f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void RestoreEnergy_WorksFromAnEmptyTank()
    {
        controller.ConsumeExternal(1000f);
        Assert.AreEqual(0f, controller.CurrentEnergy, 1e-4f);

        float restored = controller.RestoreEnergy(74f);

        Assert.AreEqual(74f, restored, 1e-4f, "Con energía en cero la manivela sigue siendo la vía de recuperación.");
        Assert.AreEqual(74f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void MaxEnergy_MatchesTheInitialCapacity()
    {
        Assert.AreEqual(1000f, controller.MaxEnergy, 1e-4f);
    }

    [Test]
    public void IsFull_IsFalseAfterAnyConsumption()
    {
        Assert.IsTrue(controller.IsFull);
        controller.ConsumeExternal(0.5f);
        Assert.IsFalse(controller.IsFull);
    }
}
