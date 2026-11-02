using NUnit.Framework;
using UnityEngine;

public class VehicleMovementSettingsTests
{
    private VehicleMovementSettings settings;

    [SetUp]
    public void SetUp()
    {
        settings = ScriptableObject.CreateInstance<VehicleMovementSettings>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(settings);
    }

    [Test]
    public void DefaultPhysicalParametersMatchGDD()
    {
        Assert.AreEqual(50f, settings.BaseForce);
        Assert.AreEqual(40f, settings.BaseTorque);
        Assert.AreEqual(15f, settings.LateralDamping);
    }

    [Test]
    public void SpeedMultipliersMatchGDDParameters()
    {
        Assert.AreEqual(0f, settings.GetSpeedMultiplier(Marcha.N), 1e-4f);
        Assert.AreEqual(0.60f, settings.GetSpeedMultiplier(Marcha.Uno), 1e-4f);
        Assert.AreEqual(1.00f, settings.GetSpeedMultiplier(Marcha.Dos), 1e-4f);
        Assert.AreEqual(1.95f, settings.GetSpeedMultiplier(Marcha.Tres), 1e-4f);
        Assert.AreEqual(0.60f, settings.GetSpeedMultiplier(Marcha.Reversa), 1e-4f);
    }

    [Test]
    public void MarchaDosFrenteProducesBaseFiftyNewtonsForward()
    {
        Vector3 forward = Vector3.forward;
        Vector3 force = settings.CalculateLinearForce(Marcha.Dos, DireccionPalanca.Frente, forward);
        Assert.AreEqual(forward * 50f, force);
    }

    [Test]
    public void MarchaUnoFrenteProducesThirtyNewtonsForward()
    {
        Vector3 forward = Vector3.forward;
        Vector3 force = settings.CalculateLinearForce(Marcha.Uno, DireccionPalanca.Frente, forward);
        Assert.AreEqual(forward * 30f, force);
    }

    [Test]
    public void MarchaTresFrenteProducesNinetySevenPointFiveNewtonsForward()
    {
        Vector3 forward = Vector3.forward;
        Vector3 force = settings.CalculateLinearForce(Marcha.Tres, DireccionPalanca.Frente, forward);
        Assert.AreEqual(forward * 97.5f, force);
    }

    [Test]
    public void MarchaReversaAlwaysProducesThirtyNewtonsBackwardRegardlessOfDirection()
    {
        Vector3 forward = Vector3.forward;
        Vector3 expectedBackward = -forward * 30f;

        Assert.AreEqual(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Ninguna, forward));
        Assert.AreEqual(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Frente, forward));
        Assert.AreEqual(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Derecha, forward));
        Assert.AreEqual(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Izquierda, forward));
        Assert.AreEqual(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Detras, forward));
    }

    [Test]
    public void MarchaNProducesZeroForceAndZeroTorque()
    {
        Vector3 forward = Vector3.forward;
        Vector3 up = Vector3.up;

        Assert.AreEqual(Vector3.zero, settings.CalculateLinearForce(Marcha.N, DireccionPalanca.Frente, forward));
        Assert.AreEqual(Vector3.zero, settings.CalculateAngularTorque(Marcha.N, DireccionPalanca.Derecha, up));
    }

    [Test]
    public void RotationTorqueScalesWithMarchaMultiplier()
    {
        Vector3 up = Vector3.up;
        Vector3 torqueM1 = settings.CalculateAngularTorque(Marcha.Uno, DireccionPalanca.Derecha, up);
        Vector3 torqueM2 = settings.CalculateAngularTorque(Marcha.Dos, DireccionPalanca.Derecha, up);
        Vector3 torqueM3 = settings.CalculateAngularTorque(Marcha.Tres, DireccionPalanca.Derecha, up);

        Assert.AreEqual(up * (40f * 0.60f), torqueM1);
        Assert.AreEqual(up * 40f, torqueM2);
        Assert.AreEqual(up * (40f * 1.95f), torqueM3);
    }

    [Test]
    public void RotationLeftProducesNegativeTorque()
    {
        Vector3 up = Vector3.up;
        Vector3 torqueLeft = settings.CalculateAngularTorque(Marcha.Dos, DireccionPalanca.Izquierda, up);
        Assert.AreEqual(-up * 40f, torqueLeft);
    }
}
