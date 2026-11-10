using System.Linq;
using NUnit.Framework;

/// <summary>
/// Comprueba que la herramienta de verificación S3-01 realmente pasa todas sus
/// comprobaciones. Si alguna regla del plan se rompe, este test falla y el mensaje
/// incluye el nombre y el detalle de cada comprobación fallida.
/// </summary>
public class SensorVerificationTests
{
    [Test]
    public void RunAll_AllChecksPass()
    {
        var checks = SensorVerification.RunAll();

        Assert.GreaterOrEqual(
            checks.Count,
            13,
            "La verificación S3-01 debe cubrir al menos 13 comprobaciones de aceptación.");

        var failures = checks
            .Where(check => !check.Passed)
            .Select(check => check.Name + ": " + check.Details)
            .ToArray();

        Assert.That(
            failures,
            Is.Empty,
            "Comprobaciones fallidas: " + string.Join(" | ", failures));
    }
}
