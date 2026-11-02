using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DirectionLeverBuilderTests
{
    [Test]
    public void BuildDirectionLeverHierarchyHasRequiredComponents()
    {
        GameObject console = DirectionLeverBuilder.BuildDirectionLeverHierarchy();
        Assert.IsNotNull(console);

        var movingLever = console.transform.Find("Moving_Direction_Lever");
        Assert.IsNotNull(movingLever, "Moving_Direction_Lever child must exist");

        var interactable = movingLever.GetComponent<CabinInteractable>();
        Assert.IsNotNull(interactable, "Must have CabinInteractable");

        var snapper = movingLever.GetComponent<LeverSnapper>();
        Assert.IsNotNull(snapper, "Must have LeverSnapper");
        Assert.AreEqual(5, snapper.NotchOffsets.Length, "Must have 5 notches: None, Right, Left, Front, Back");

        var controller = movingLever.GetComponent<DirectionLeverController>();
        Assert.IsNotNull(controller, "Must have DirectionLeverController");

        Object.DestroyImmediate(console);
    }

    [Test]
    public void SetupVehicleRootInSceneConfiguresComponentsAndRigidbody()
    {
        GameObject vehicle = DirectionLeverBuilder.SetupVehicleRootInScene();
        try
        {
            Assert.IsNotNull(vehicle);
            Assert.AreEqual("Rover_Vehicle", vehicle.name);

            var rb = vehicle.GetComponent<Rigidbody>();
            Assert.IsNotNull(rb, "Must have Rigidbody");
            Assert.AreEqual(800f, rb.mass);
            Assert.AreEqual(1.5f, rb.linearDamping);
            Assert.AreEqual(3.0f, rb.angularDamping);
            Assert.IsFalse(rb.isKinematic);
            Assert.IsTrue((rb.constraints & RigidbodyConstraints.FreezeRotationX) != 0);
            Assert.IsTrue((rb.constraints & RigidbodyConstraints.FreezeRotationZ) != 0);
            Assert.AreEqual(RigidbodyInterpolation.Interpolate, rb.interpolation);

            var col = vehicle.GetComponent<BoxCollider>();
            Assert.IsNotNull(col, "Must have BoxCollider");
            Assert.IsFalse(col.isTrigger);
            Assert.AreEqual(new Vector3(0f, 1f, 0f), col.center);
            Assert.AreEqual(new Vector3(2.4f, 2.0f, 3.5f), col.size);

            var movement = vehicle.GetComponent<VehicleMovementController>();
            Assert.IsNotNull(movement, "Must have VehicleMovementController");
        }
        finally
        {
            if (vehicle != null) Object.DestroyImmediate(vehicle);
        }
    }

    [Test]
    public void SetupVehicleRootInSceneParentsExistingSeatAndConsoles()
    {
        var seat = new GameObject("PlayerSeat");
        var gearConsole = new GameObject("GearLeverConsole");
        var dirConsole = new GameObject("DirectionLeverConsole");

        GameObject vehicle = null;
        try
        {
            vehicle = DirectionLeverBuilder.SetupVehicleRootInScene();
            Assert.AreEqual(vehicle.transform, seat.transform.parent);
            Assert.AreEqual(vehicle.transform, gearConsole.transform.parent);
            Assert.AreEqual(vehicle.transform, dirConsole.transform.parent);
        }
        finally
        {
            if (seat != null) Object.DestroyImmediate(seat);
            if (gearConsole != null) Object.DestroyImmediate(gearConsole);
            if (dirConsole != null) Object.DestroyImmediate(dirConsole);
            if (vehicle != null) Object.DestroyImmediate(vehicle);
        }
    }
}
