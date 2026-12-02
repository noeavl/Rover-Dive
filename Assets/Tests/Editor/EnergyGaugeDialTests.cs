using NUnit.Framework;
using UnityEngine;

/// <summary>
/// S3-11: el dial del tanque refleja la energía actual del vehículo de forma continua
/// y nunca la modifica.
/// </summary>
public class EnergyGaugeDialTests
{
    private GameObject root;
    private VehicleEnergyController controller;
    private VehicleEnergySettings settings;
    private EnergyGaugeDial dial;
    private Transform needle;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Vehicle_Test");
        controller = root.AddComponent<VehicleEnergyController>();
        settings = ScriptableObject.CreateInstance<VehicleEnergySettings>();
        controller.Settings = settings;
        controller.Initialize();

        GameObject dialGo = new GameObject("Dial");
        dialGo.transform.SetParent(root.transform, false);
        needle = new GameObject("Needle").transform;
        needle.SetParent(dialGo.transform, false);

        dial = dialGo.AddComponent<EnergyGaugeDial>();
        dial.Configure(controller, needle);
        dial.SnapToCurrentEnergy();
    }

    [TearDown]
    public void TearDown()
    {
        if (settings != null) Object.DestroyImmediate(settings);
        if (root != null) Object.DestroyImmediate(root);
    }

    private void DrainAll()
    {
        // Reversa drena 30 u/s (12 u/s de base × 250 %), así que los 1000 u del tanque se vacían en
        // ~33 s. Se pasan 1000 s para asegurar el vaciado, que topa en 0 (piso de la API pública de S2-03).
        controller.ConsumeStep(Marcha.Reversa, DireccionPalanca.Ninguna, 1000f);
        Assert.AreEqual(0f, controller.CurrentEnergy, 1e-4f);
    }

    private void DrainTo(float target)
    {
        float seconds = (controller.CurrentEnergy - target) / 30f;
        controller.ConsumeStep(Marcha.Reversa, DireccionPalanca.Ninguna, seconds);
        Assert.AreEqual(target, controller.CurrentEnergy, 0.01f);
    }

    // Dirección de la punta de la aguja en el plano del dial (X = derecha del observador, Y = arriba).
    private Vector3 NeedleTip() => needle.localRotation * Vector3.up;

    [TestCase(0f, 0f)]
    [TestCase(250f, 0.25f)]
    [TestCase(500f, 0.5f)]
    [TestCase(1000f, 1f)]
    public void FillFraction_MapsEnergyLinearlyOverCapacity(float energy, float expected)
    {
        Assert.AreEqual(expected, EnergyGaugeDial.FillFraction(energy, 1000f), 1e-5f);
    }

    [Test]
    public void FillFraction_AboveCapacity_ReadsFull()
    {
        Assert.AreEqual(1f, EnergyGaugeDial.FillFraction(1500f, 1000f), 1e-5f);
    }

    [Test]
    public void FillFraction_NegativeEnergy_ReadsEmpty()
    {
        Assert.AreEqual(0f, EnergyGaugeDial.FillFraction(-20f, 1000f), 1e-5f);
    }

    [Test]
    public void FillFraction_ZeroCapacity_ReadsEmptyInsteadOfDividingByZero()
    {
        Assert.AreEqual(0f, EnergyGaugeDial.FillFraction(500f, 0f), 1e-5f);
    }

    [Test]
    public void Snap_WithFullTank_NeedlePointsToFullMarkOnTheRight()
    {
        Assert.AreEqual(1f, dial.DisplayedFill, 1e-5f);
        Assert.Greater(NeedleTip().x, 0.5f, "Lleno debe quedar a la derecha del observador.");
    }

    [Test]
    public void Snap_WithEmptyTank_NeedlePointsToEmptyMarkOnTheLeft()
    {
        DrainAll();
        dial.SnapToCurrentEnergy();

        Assert.AreEqual(0f, dial.DisplayedFill, 1e-5f);
        Assert.Less(NeedleTip().x, -0.5f, "Vacío debe quedar a la izquierda del observador.");
    }

    [Test]
    public void Snap_WithHalfTank_NeedlePointsStraightUp()
    {
        DrainTo(500f);
        dial.SnapToCurrentEnergy();

        Assert.AreEqual(0f, NeedleTip().x, 1e-3f);
        Assert.Greater(NeedleTip().y, 0.99f);
    }

    [Test]
    public void Tick_AfterSuddenEnergyChange_MovesOnlyALittleInOneFrame()
    {
        DrainAll();

        dial.Tick(1f / 60f);

        Assert.Less(dial.DisplayedFill, 1f, "La aguja debe empezar a bajar.");
        Assert.Greater(dial.DisplayedFill, 0.9f, "La aguja no debe saltar de golpe al nuevo valor.");
    }

    [Test]
    public void Tick_RepeatedOverTime_NeverJumpsAndSettlesOnCurrentEnergy()
    {
        DrainAll();

        float previous = dial.DisplayedFill;
        for (int i = 0; i < 600; i++)
        {
            dial.Tick(1f / 60f);
            Assert.LessOrEqual(dial.DisplayedFill, previous + 1e-6f, "La aguja solo debe descender.");
            Assert.Less(previous - dial.DisplayedFill, 0.05f, "Ningún cuadro debe mover la aguja más de un 5 % del recorrido.");
            previous = dial.DisplayedFill;
        }

        Assert.AreEqual(0f, dial.DisplayedFill, 0.005f);
    }

    [Test]
    public void Tick_WhenEnergyRises_NeedleClimbsBack()
    {
        DrainAll();
        dial.SnapToCurrentEnergy();
        controller.Initialize(); // recarga completa

        for (int i = 0; i < 600; i++)
            dial.Tick(1f / 60f);

        Assert.AreEqual(1f, dial.DisplayedFill, 0.005f);
    }

    [Test]
    public void Tick_NeverModifiesVehicleEnergy()
    {
        DrainTo(640f);
        float before = controller.CurrentEnergy;

        for (int i = 0; i < 300; i++)
            dial.Tick(1f / 60f);

        Assert.AreEqual(before, controller.CurrentEnergy, 0f);
    }

    [Test]
    public void Tick_WithoutControllerOrNeedle_DoesNotThrow()
    {
        dial.Configure(null, null);

        Assert.DoesNotThrow(() => dial.Tick(0.1f));
    }
}
