// Assets/Tests/Editor/CabinShakeTests.cs
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-04, Escenario 7 — «El interior de la cabina se sacude físicamente (cámara y elementos reaccionan al
/// impacto)». La sacudida vive en la raíz de la cabina, así que mover ese transform mueve a la vez la
/// cámara y todo lo que cuelga de ella. Aquí se comprueba que la sacudida ocurre, que decae y que la pose
/// de reposo vuelve exacta: una sacudida que dejase deriva movería la cabina del vehículo para siempre.
/// </summary>
public class CabinShakeTests
{
    private GameObject seat;
    private CabinShake shake;

    [SetUp]
    public void SetUp()
    {
        seat = new GameObject("PlayerSeat_S5-04_Test");
        seat.transform.localPosition = new Vector3(0.2f, 1.3f, -0.4f);
        seat.transform.localRotation = Quaternion.Euler(0f, 25f, 0f);
        shake = seat.AddComponent<CabinShake>();

        // Azar fijo: la sacudida no debe depender de la tirada para empezar, decaer y restituirse.
        float roll = 0f;
        shake.Random01 = () =>
        {
            roll = roll > 0.5f ? 0.1f : 0.9f;
            return roll;
        };
    }

    [TearDown]
    public void TearDown()
    {
        if (seat != null)
        {
            Object.DestroyImmediate(seat);
        }
    }

    [Test]
    public void AHitMovesTheCabinInterior()
    {
        Vector3 rest = seat.transform.localPosition;

        shake.Shake(0.5f, 0.1f);
        shake.Tick(0.02f);

        Assert.IsTrue(shake.IsShaking, "Tras el golpe la cabina debe estar sacudiéndose");
        Assert.AreNotEqual(
            rest, seat.transform.localPosition, "El interior de la cabina debe moverse con el impacto");
    }

    [Test]
    public void TheShakeDecaysAndRestoresTheRestPoseExactly()
    {
        Vector3 rest = seat.transform.localPosition;
        Quaternion restRotation = seat.transform.localRotation;

        shake.Shake(0.4f, 0.12f);
        for (int i = 0; i < 40; i++)
        {
            shake.Tick(0.02f);
        }

        Assert.IsFalse(shake.IsShaking, "Pasada la duración la sacudida debe haber terminado");
        Assert.AreEqual(rest.x, seat.transform.localPosition.x, 1e-5f, "La cabina no puede quedar desplazada");
        Assert.AreEqual(rest.y, seat.transform.localPosition.y, 1e-5f);
        Assert.AreEqual(rest.z, seat.transform.localPosition.z, 1e-5f);
        Assert.AreEqual(
            0f, Quaternion.Angle(restRotation, seat.transform.localRotation), 1e-3f,
            "La cabina no puede quedar girada");
    }

    [Test]
    public void TheAmplitudeShrinksAsTheShakeRunsOut()
    {
        Vector3 rest = seat.transform.localPosition;
        shake.Shake(1f, 0.2f);

        shake.Tick(0.05f);
        float early = (seat.transform.localPosition - rest).magnitude;

        for (int i = 0; i < 17; i++)
        {
            shake.Tick(0.05f);
        }

        float late = (seat.transform.localPosition - rest).magnitude;
        Assert.Less(late, early, "La sacudida debe ir apagándose, no mantenerse plana");
    }

    [Test]
    public void ASecondHitDoesNotStackTheDisplacement()
    {
        Vector3 rest = seat.transform.localPosition;

        shake.Shake(0.4f, 0.1f);
        shake.Tick(0.05f);
        shake.Shake(0.4f, 0.1f); // el monstruo vuelve a golpear a mitad de la anterior
        for (int i = 0; i < 40; i++)
        {
            shake.Tick(0.02f);
        }

        Assert.AreEqual(rest.x, seat.transform.localPosition.x, 1e-5f, "La pose de reposo es una sola");
        Assert.AreEqual(rest.y, seat.transform.localPosition.y, 1e-5f);
        Assert.AreEqual(rest.z, seat.transform.localPosition.z, 1e-5f);
    }

    [Test]
    public void AShakeWithoutDurationOrAmplitudeDoesNothing()
    {
        Vector3 rest = seat.transform.localPosition;

        shake.Shake(0f, 0.1f);
        shake.Shake(0.4f, 0f);
        shake.Tick(0.02f);

        Assert.IsFalse(shake.IsShaking);
        Assert.AreEqual(rest, seat.transform.localPosition);
    }

    [Test]
    public void StoppingTheShakeReturnsTheCabinHomeAtOnce()
    {
        Vector3 rest = seat.transform.localPosition;

        shake.Shake(2f, 0.2f);
        shake.Tick(0.1f);
        shake.StopShake();

        Assert.IsFalse(shake.IsShaking);
        Assert.AreEqual(rest.x, seat.transform.localPosition.x, 1e-5f);
        Assert.AreEqual(rest.y, seat.transform.localPosition.y, 1e-5f);
        Assert.AreEqual(rest.z, seat.transform.localPosition.z, 1e-5f);
    }
}
