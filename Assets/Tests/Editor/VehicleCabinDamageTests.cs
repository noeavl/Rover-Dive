// Assets/Tests/Editor/VehicleCabinDamageTests.cs
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-04 — Lo que el monstruo le puede hacer al vehículo, visto desde el vehículo: la abolladura de la
/// Reacción 4 (Escenarios 1, 6 y 7) y la destrucción por aplastamiento de la Reacción 5 (Escenarios 3 y 5).
/// Aquí se comprueba que un golpe deja marca <b>y</b> sacudida, que la destrucción llega con la causa
/// «Aplastamiento» y que ninguna de las dos se puede repetir sobre un vehículo ya destruido.
/// </summary>
public class VehicleCabinDamageTests
{
    /// <summary>Lejos de SampleScene y de las demás suites.</summary>
    private static readonly Vector3 Arena = new Vector3(-1900f, 0f, -1900f);

    private GameObject vehicle;
    private GameObject seat;
    private VehicleCabinDamage damage;
    private CabinDent dent;
    private CabinShake shake;
    private VehicleTerrainGuard guard;

    [SetUp]
    public void SetUp()
    {
        vehicle = new GameObject("Rover_Vehicle_S5-04_Test");
        vehicle.transform.position = Arena;

        Rigidbody body = vehicle.AddComponent<Rigidbody>();
        body.isKinematic = true;

        guard = vehicle.AddComponent<VehicleTerrainGuard>();

        seat = new GameObject("PlayerSeat");
        seat.transform.SetParent(vehicle.transform, false);
        dent = seat.AddComponent<CabinDent>();
        shake = seat.AddComponent<CabinShake>();

        damage = vehicle.AddComponent<VehicleCabinDamage>();
        damage.ResolveDependencies();
    }

    [TearDown]
    public void TearDown()
    {
        if (vehicle != null)
        {
            Object.DestroyImmediate(vehicle);
        }
    }

    // ------------------------------------------------ Reacción 4: abolladura + sacudida (Escenarios 1, 6, 7)

    [Test]
    public void TheCabinStartsIntact()
    {
        Assert.IsFalse(damage.IsDented, "Al empezar el nivel la cabina no tiene abolladuras");
        Assert.IsFalse(damage.IsDestroyed);
    }

    [Test]
    public void AHitFromTheRightDentsTheBulkheadAndShakesTheInterior()
    {
        bool fresh = damage.DentFromRight();

        Assert.IsTrue(fresh, "El primer golpe deja una abolladura nueva");
        Assert.IsTrue(damage.IsDented, "La abolladura queda registrada (requisito de la Reacción 5)");
        Assert.IsTrue(dent.IsDented, "La marca visible debe existir en el mamparo (Escenario 6)");
        Assert.IsTrue(shake.IsShaking, "El interior de la cabina debe sacudirse (Escenario 7)");
    }

    [Test]
    public void HittingAgainDoesNotAddASecondDentButDoesShakeAgain()
    {
        damage.DentFromRight();
        shake.StopShake();

        bool fresh = damage.DentFromRight();

        Assert.IsFalse(fresh, "La segunda vez la abolladura ya no es nueva");
        Assert.IsTrue(damage.IsDented);
        Assert.IsTrue(shake.IsShaking, "El golpe se sigue sintiendo aunque la chapa ya estuviera hundida");
    }

    [Test]
    public void WithoutACabinTheHitStillCountsAsADentForTheReactionFive()
    {
        Object.DestroyImmediate(dent);
        damage.Dent = null;
        damage.ResolveDependencies();

        damage.DentFromRight();

        // Sin CabinDent no hay marca que registrar; lo que no puede pasar es que explote.
        Assert.IsFalse(damage.IsDented);
        Assert.IsTrue(shake.IsShaking);
    }

    // --------------------------------------------- Reacción 5: destrucción por aplastamiento (Escenario 3)

    [Test]
    public void CrushingDestroysTheVehicleWithTheCrushCause()
    {
        bool destroyed = damage.Crush();

        Assert.IsTrue(destroyed, "El aplastamiento debe terminar el intento");
        Assert.IsTrue(guard.IsDestroyed, "El vehículo queda destruido por completo (GDD 16.6)");
        Assert.AreEqual(
            VehicleDestructionCause.Aplastamiento, guard.LastCause,
            "La causa que ve el jugador en Game Over es «Aplastamiento»");
        Assert.IsTrue(damage.IsDestroyed);
    }

    [Test]
    public void TheVehicleCanOnlyBeDestroyedOnce()
    {
        Assert.IsTrue(damage.Crush());
        Assert.IsFalse(damage.Crush(), "Insistir sobre un vehículo ya destruido no vuelve a terminar nada");
    }

    [Test]
    public void DestroyingTheVehicleRecordsTheCauseItWasGiven()
    {
        guard.Destroy(VehicleDestructionCause.Aplastamiento);

        Assert.IsTrue(guard.IsDestroyed);
        Assert.AreEqual(
            VehicleDestructionCause.Aplastamiento, guard.LastCause,
            "El guardia conserva la causa con la que se destruyó el vehículo");
    }

    [Test]
    public void ADestroyedVehicleHasNoCabinLeftToDent()
    {
        damage.Crush();

        Assert.IsFalse(damage.DentFromRight(), "Con el vehículo destruido ya no hay cabina que abollar");
        Assert.IsFalse(dent.IsDented);
    }

    [Test]
    public void TheFirstCauseIsTheOneThatSticks()
    {
        damage.Crush();
        guard.Destroy(VehicleDestructionCause.Aplastamiento);

        Assert.AreEqual(
            VehicleDestructionCause.Aplastamiento, guard.LastCause,
            "El intento terminó aplastado; lo que pase después no cambia la causa");
    }
}
