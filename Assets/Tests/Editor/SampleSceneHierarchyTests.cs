using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Verifies the scene hierarchy of SampleScene to ensure Rover_Vehicle is properly
/// set up with Ground_Terrain, Rigidbody, and solidary child components (PlayerSeat,
/// GearLeverConsole, and DirectionLeverConsole).
/// </summary>
public class SampleSceneHierarchyTests
{
    /// <summary>
    /// Tests that opening SampleScene reveals the Rover_Vehicle root holding
    /// PlayerSeat, GearLeverConsole, DirectionLeverConsole as children,
    /// an active non-kinematic Rigidbody, and Ground_Terrain with a solid BoxCollider.
    /// </summary>
    [Test]
    public void SampleScene_ContainsRoverVehicleWithGroundAndParentedChildren()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            var ground = GameObject.Find("Ground_Terrain");

            Assert.IsNotNull(vehicle, "Rover_Vehicle must exist in SampleScene");
            Assert.IsNotNull(ground, "Ground_Terrain must exist in SampleScene");

            var seat = vehicle.transform.Find("PlayerSeat");
            var gear = vehicle.transform.Find("GearLeverConsole");
            var dir = vehicle.transform.Find("DirectionLeverConsole");

            Assert.IsNotNull(seat, "PlayerSeat must be child of Rover_Vehicle");
            Assert.IsNotNull(gear, "GearLeverConsole must be child of Rover_Vehicle");
            Assert.IsNotNull(dir, "DirectionLeverConsole must be child of Rover_Vehicle");

            var rb = vehicle.GetComponent<Rigidbody>();
            Assert.IsNotNull(rb, "Rover_Vehicle must have Rigidbody");
            Assert.IsFalse(rb.isKinematic);

            var col = ground.GetComponent<BoxCollider>();
            Assert.IsNotNull(col, "Ground_Terrain must have BoxCollider");
            Assert.IsFalse(col.isTrigger);
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }
    }

    /// <summary>
    /// Validates that when forces or displacements affect Rover_Vehicle, the local positions
    /// and rotations of PlayerSeat, GearLeverConsole, and DirectionLeverConsole remain strictly invariant.
    /// </summary>
    [Test]
    public void SampleScene_ApplyingForcesToRoverVehicle_PreservesLocalOffsetsOfCabinAndLevers()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(vehicle, "Rover_Vehicle must exist in SampleScene");

            var seat = vehicle.transform.Find("PlayerSeat");
            var gear = vehicle.transform.Find("GearLeverConsole");
            var dir = vehicle.transform.Find("DirectionLeverConsole");

            Assert.IsNotNull(seat, "PlayerSeat must be child of Rover_Vehicle");
            Assert.IsNotNull(gear, "GearLeverConsole must be child of Rover_Vehicle");
            Assert.IsNotNull(dir, "DirectionLeverConsole must be child of Rover_Vehicle");

            Vector3 initialSeatLocal = seat.localPosition;
            Vector3 initialGearLocal = gear.localPosition;
            Vector3 initialDirLocal = dir.localPosition;
            Quaternion initialSeatRot = seat.localRotation;
            Quaternion initialGearRot = gear.localRotation;
            Quaternion initialDirRot = dir.localRotation;

            // Apply displacement and rotation to vehicle root (simulating physical vehicle movement)
            vehicle.transform.position += new Vector3(50f, 2f, 100f);
            vehicle.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            Assert.AreEqual(initialSeatLocal, seat.localPosition, "PlayerSeat local position must remain invariant when vehicle moves");
            Assert.AreEqual(initialGearLocal, gear.localPosition, "GearLeverConsole local position must remain invariant when vehicle moves");
            Assert.AreEqual(initialDirLocal, dir.localPosition, "DirectionLeverConsole local position must remain invariant when vehicle moves");
            Assert.AreEqual(initialSeatRot, seat.localRotation, "PlayerSeat local rotation must remain invariant when vehicle rotates");
            Assert.AreEqual(initialGearRot, gear.localRotation, "GearLeverConsole local rotation must remain invariant when vehicle rotates");
            Assert.AreEqual(initialDirRot, dir.localRotation, "DirectionLeverConsole local rotation must remain invariant when vehicle rotates");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }
    }

    /// <summary>
    /// Validates that Ground_Terrain and Rover_Vehicle colliders are configured to physically
    /// support the vehicle above ground level (Y = 0) preventing it from falling through floor.
    /// </summary>
    [Test]
    public void SampleScene_GroundTerrainAndVehicleCollider_PreventRoverFromFallingThroughFloor()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            var ground = GameObject.Find("Ground_Terrain");
            Assert.IsNotNull(vehicle, "Rover_Vehicle must exist in SampleScene");
            Assert.IsNotNull(ground, "Ground_Terrain must exist in SampleScene");

            var groundCol = ground.GetComponent<BoxCollider>();
            var vehicleCol = vehicle.GetComponent<BoxCollider>();
            Assert.IsNotNull(groundCol, "Ground_Terrain must have BoxCollider");
            Assert.IsNotNull(vehicleCol, "Rover_Vehicle must have BoxCollider");
            Assert.IsFalse(groundCol.isTrigger, "Ground collider must be non-trigger");
            Assert.IsFalse(vehicleCol.isTrigger, "Vehicle collider must be non-trigger");

            float groundTopY = ground.transform.position.y + (ground.transform.lossyScale.y * 0.5f);
            Assert.AreEqual(0f, groundTopY, 1e-4f, "Ground_Terrain top surface must be exactly at Y=0");

            float vehicleBottomY = vehicle.transform.position.y + vehicleCol.center.y - (vehicleCol.size.y * 0.5f);
            Assert.GreaterOrEqual(vehicleBottomY, groundTopY, "Vehicle collider bottom must rest at or above ground top surface");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }
    }
}
