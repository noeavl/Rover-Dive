using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

public class SampleSceneHierarchyTests
{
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
}
