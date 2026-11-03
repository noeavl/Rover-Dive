using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Verifica la jerarquía de la escena SampleScene para garantizar que Rover_Vehicle esté
/// correctamente configurado con Ground_Terrain, Rigidbody y componentes hijos solidarios (PlayerSeat,
/// GearLeverConsole y DirectionLeverConsole).
/// </summary>
public class SampleSceneHierarchyTests
{
    /// <summary>
    /// Comprueba que al abrir SampleScene exista la raíz Rover_Vehicle conteniendo
    /// a PlayerSeat, GearLeverConsole y DirectionLeverConsole como hijos,
    /// un Rigidbody activo no cinemático y Ground_Terrain con un BoxCollider sólido.
    /// </summary>
    [Test]
    public void SampleScene_ContainsRoverVehicleWithGroundAndParentedChildren()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            var ground = GameObject.Find("Ground_Terrain");

            Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");
            Assert.IsNotNull(ground, "Ground_Terrain debe existir en SampleScene");

            var seat = vehicle.transform.Find("PlayerSeat");
            var gear = vehicle.transform.Find("GearLeverConsole");
            var dir = vehicle.transform.Find("DirectionLeverConsole");

            Assert.IsNotNull(seat, "PlayerSeat debe ser hijo directo de Rover_Vehicle");
            Assert.IsNotNull(gear, "GearLeverConsole debe ser hijo directo de Rover_Vehicle");
            Assert.IsNotNull(dir, "DirectionLeverConsole debe ser hijo directo de Rover_Vehicle");

            var rb = vehicle.GetComponent<Rigidbody>();
            Assert.IsNotNull(rb, "Rover_Vehicle debe tener un componente Rigidbody");
            Assert.IsFalse(rb.isKinematic, "El Rigidbody de Rover_Vehicle no debe ser cinemático");

            var col = ground.GetComponent<BoxCollider>();
            Assert.IsNotNull(col, "Ground_Terrain debe tener un BoxCollider");
            Assert.IsFalse(col.isTrigger, "El BoxCollider de Ground_Terrain debe ser sólido (isTrigger = false)");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }
    }

    /// <summary>
    /// Valida que cuando fuerzas o desplazamientos afectan a Rover_Vehicle, las posiciones y rotaciones
    /// locales de PlayerSeat, GearLeverConsole y DirectionLeverConsole se mantengan estrictamente invariantes.
    /// </summary>
    [Test]
    public void SampleScene_ApplyingForcesToRoverVehicle_PreservesLocalOffsetsOfCabinAndLevers()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

            var seat = vehicle.transform.Find("PlayerSeat");
            var gear = vehicle.transform.Find("GearLeverConsole");
            var dir = vehicle.transform.Find("DirectionLeverConsole");

            Assert.IsNotNull(seat, "PlayerSeat debe ser hijo directo de Rover_Vehicle");
            Assert.IsNotNull(gear, "GearLeverConsole debe ser hijo directo de Rover_Vehicle");
            Assert.IsNotNull(dir, "DirectionLeverConsole debe ser hijo directo de Rover_Vehicle");

            Vector3 initialSeatLocal = seat.localPosition;
            Vector3 initialGearLocal = gear.localPosition;
            Vector3 initialDirLocal = dir.localPosition;
            Quaternion initialSeatRot = seat.localRotation;
            Quaternion initialGearRot = gear.localRotation;
            Quaternion initialDirRot = dir.localRotation;

            // Aplica desplazamiento y rotación a la raíz del vehículo (simulando movimiento físico)
            vehicle.transform.position += new Vector3(50f, 2f, 100f);
            vehicle.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            Assert.AreEqual(initialSeatLocal, seat.localPosition, "La posición local de PlayerSeat debe permanecer invariante cuando el vehículo se mueve");
            Assert.AreEqual(initialGearLocal, gear.localPosition, "La posición local de GearLeverConsole debe permanecer invariante cuando el vehículo se mueve");
            Assert.AreEqual(initialDirLocal, dir.localPosition, "La posición local de DirectionLeverConsole debe permanecer invariante cuando el vehículo se mueve");
            Assert.AreEqual(initialSeatRot, seat.localRotation, "La rotación local de PlayerSeat debe permanecer invariante cuando el vehículo rota");
            Assert.AreEqual(initialGearRot, gear.localRotation, "La rotación local de GearLeverConsole debe permanecer invariante cuando el vehículo rota");
            Assert.AreEqual(initialDirRot, dir.localRotation, "La rotación local de DirectionLeverConsole debe permanecer invariante cuando el vehículo rota");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }
    }

    /// <summary>
    /// Valida que los colisionadores de Ground_Terrain y Rover_Vehicle estén configurados para sostener
    /// físicamente el vehículo sobre el nivel del suelo (Y = 0), evitando que caiga al vacío.
    /// </summary>
    [Test]
    public void SampleScene_GroundTerrainAndVehicleCollider_PreventRoverFromFallingThroughFloor()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            var ground = GameObject.Find("Ground_Terrain");
            Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");
            Assert.IsNotNull(ground, "Ground_Terrain debe existir en SampleScene");

            var groundCol = ground.GetComponent<BoxCollider>();
            var vehicleCol = vehicle.GetComponent<BoxCollider>();
            Assert.IsNotNull(groundCol, "Ground_Terrain debe tener un BoxCollider");
            Assert.IsNotNull(vehicleCol, "Rover_Vehicle debe tener un BoxCollider");
            Assert.IsFalse(groundCol.isTrigger, "El colisionador de Ground_Terrain debe ser sólido (isTrigger = false)");
            Assert.IsFalse(vehicleCol.isTrigger, "El colisionador de Rover_Vehicle debe ser sólido (isTrigger = false)");

            float groundTopY = ground.transform.position.y + (ground.transform.lossyScale.y * 0.5f);
            Assert.AreEqual(0f, groundTopY, 1e-4f, "La superficie superior de Ground_Terrain debe estar exactamente en Y = 0");

            float vehicleBottomY = vehicle.transform.position.y + vehicleCol.center.y - (vehicleCol.size.y * 0.5f);
            Assert.GreaterOrEqual(vehicleBottomY, groundTopY, "La base del colisionador del vehículo debe apoyarse en o por encima de la superficie superior del suelo");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }
    }
}
