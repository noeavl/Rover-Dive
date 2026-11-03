using System.IO;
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
    /// Evita que un merge deje la consola de marchas en las raíces mientras el vehículo aún la
    /// declara como hija; ese estado inconsistente provoca que Unity restaure padres nulos al abrir la escena.
    /// </summary>
    [Test]
    public void SampleScene_SerializedVehicleControlsHaveConsistentParents()
    {
        string sceneYaml = File.ReadAllText("Assets/Scenes/SampleScene.unity");
        const string gearTransformHeader = "--- !u!4 &1400000002\n";
        int start = sceneYaml.IndexOf(gearTransformHeader, System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(start, 0, "Debe existir el Transform serializado de GearLeverConsole");

        int end = sceneYaml.IndexOf("--- ", start + gearTransformHeader.Length, System.StringComparison.Ordinal);
        string gearTransform = end < 0 ? sceneYaml.Substring(start) : sceneYaml.Substring(start, end - start);

        Assert.That(gearTransform, Does.Contain("m_Father: {fileID: 783399355}"),
            "GearLeverConsole debe conservar a Rover_Vehicle como padre serializado.");
        Assert.That(gearTransform, Does.Contain("m_LocalPosition: {x: 0.32, y: 0.68, z: 1.15}"),
            "GearLeverConsole debe conservar su desplazamiento local dentro de la cabina.");
        Assert.That(sceneYaml, Does.Contain("m_TransformParent: {fileID: 783399355}"),
            "La instancia de DirectionLeverConsole debe ser hija de Rover_Vehicle en el archivo de escena.");
    }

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

    /// <summary>
    /// Verifica que Rover_Vehicle posea Rigidbody no cinemático con restricciones de vuelco (FreezeRotationX y Z)
    /// y BoxCollider sólido con el material físico PM_Rover_Vehicle asignado.
    /// </summary>
    [Test]
    public void SampleScene_RoverVehicle_HasRigidbodyAndBoxColliderWithPhysicMaterial()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

            var rb = vehicle.GetComponent<Rigidbody>();
            Assert.IsNotNull(rb, "Rover_Vehicle debe tener un componente Rigidbody");
            Assert.IsFalse(rb.isKinematic, "El Rigidbody de Rover_Vehicle no debe ser cinemático");
            Assert.IsTrue((rb.constraints & RigidbodyConstraints.FreezeRotationX) != 0, "Debe congelar rotación en X");
            Assert.IsTrue((rb.constraints & RigidbodyConstraints.FreezeRotationZ) != 0, "Debe congelar rotación en Z");

            var col = vehicle.GetComponent<BoxCollider>();
            Assert.IsNotNull(col, "Rover_Vehicle debe tener un componente BoxCollider");
            Assert.IsFalse(col.isTrigger, "El BoxCollider de Rover_Vehicle no debe ser disparador (isTrigger = false)");
            Assert.IsNotNull(col.sharedMaterial, "El BoxCollider debe tener asignado un PhysicsMaterial");
            Assert.AreEqual("PM_Rover_Vehicle", col.sharedMaterial.name, "El material físico asignado debe ser PM_Rover_Vehicle");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }
    }

    /// <summary>
    /// Comprueba que tanto GearLeverConsole como DirectionLeverConsole cuenten con la inclinación ergonómica
    /// local de Euler(15f, 0f, 0f) orientada hacia el conductor y disposición simétrica transversal.
    /// </summary>
    [Test]
    public void SampleScene_Consoles_HaveErgonomicTiltRotationOfFifteenDegrees()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

            var gear = vehicle.transform.Find("GearLeverConsole");
            var dir = vehicle.transform.Find("DirectionLeverConsole");

            Assert.IsNotNull(gear, "GearLeverConsole debe ser hijo directo de Rover_Vehicle");
            Assert.IsNotNull(dir, "DirectionLeverConsole debe ser hijo directo de Rover_Vehicle");

            Quaternion expectedRotation = Quaternion.Euler(15f, 0f, 0f);
            Assert.Less(Quaternion.Angle(gear.localRotation, expectedRotation), 0.5f,
                $"GearLeverConsole debe tener rotación local Euler(15, 0, 0). Actual: {gear.localRotation.eulerAngles}");
            Assert.Less(Quaternion.Angle(dir.localRotation, expectedRotation), 0.5f,
                $"DirectionLeverConsole debe tener rotación local Euler(15, 0, 0). Actual: {dir.localRotation.eulerAngles}");

            // Simetría transversal en X
            Assert.AreEqual(0.32f, gear.localPosition.x, 0.05f, "GearLeverConsole debe ubicarse en la derecha (+X)");
            Assert.AreEqual(-0.32f, dir.localPosition.x, 0.05f, "DirectionLeverConsole debe ubicarse en la izquierda (-X)");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }
    }

    /// <summary>
    /// Verifica que VehicleMovementController esté presente en Rover_Vehicle y tenga sus referencias
    /// a GearLever y DirectionLever correctamente enlazadas y accesibles.
    /// </summary>
    [Test]
    public void SampleScene_VehicleMovementController_IsConfiguredWithValidReferences()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

            var movement = vehicle.GetComponent<VehicleMovementController>();
            Assert.IsNotNull(movement, "Rover_Vehicle debe tener el componente VehicleMovementController");

            movement.EnsureLeversFound();
            Assert.IsNotNull(movement.GearLever, "VehicleMovementController debe tener GearLever referenciado");
            Assert.IsNotNull(movement.DirectionLever, "VehicleMovementController debe tener DirectionLever referenciado");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }
    }

    /// <summary>
    /// Verifica la integración de las palancas reales de SampleScene usando únicamente sus APIs públicas:
    /// cambiar la muesca de marcha y la dirección debe actualizar el estado persistente del controlador.
    /// </summary>
    [Test]
    public void SampleScene_PublicLeverApis_UpdateVehicleMovementState()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

            var movement = vehicle.GetComponent<VehicleMovementController>();
            var gear = vehicle.GetComponentInChildren<GearLeverController>(true);
            var direction = vehicle.GetComponentInChildren<DirectionLeverController>(true);
            Assert.IsNotNull(movement, "Rover_Vehicle debe tener VehicleMovementController");
            Assert.IsNotNull(gear, "Rover_Vehicle debe contener GearLeverController");
            Assert.IsNotNull(direction, "Rover_Vehicle debe contener DirectionLeverController");
            Assert.IsNotNull(gear.GearLever, "GearLeverController debe tener LeverSnapper");

            movement.BindLevers(gear, direction);

            var gearInteractable = gear.GetComponent<CabinInteractable>();
            Assert.IsNotNull(gearInteractable, "La palanca de marchas debe tener CabinInteractable");
            Assert.IsNotNull(gear.GearLever.NotchOffsets, "La palanca de marchas debe exponer sus muescas");
            Assert.Greater(gear.GearLever.NotchOffsets.Length, 3,
                "La palanca de marchas debe exponer al menos cuatro muescas");

            gearInteractable.SetOffset(gear.GearLever.NotchOffsets[3]);
            gear.GearLever.SnapOnRelease();
            direction.SetDirection(DireccionPalanca.Frente);

            Assert.AreEqual(Marcha.Dos, movement.CurrentMarcha,
                "La muesca 3 debe persistir como Marcha.Dos en VehicleMovementController");
            Assert.AreEqual(DireccionPalanca.Frente, movement.CurrentDirection,
                "La API pública de dirección debe actualizar VehicleMovementController");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }
    }

    /// <summary>
    /// Valida que con Marcha.Dos y DireccionPalanca.Frente seleccionadas, una llamada a ApplyMovementStep
    /// acelere el vehículo hacia adelante (+Z) sin componente de deriva lateral (X = 0).
    /// </summary>
    [Test]
    public void SampleScene_WhenMarchaDosAndFrente_ApplyMovementStepAcceleratesForward()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

            var movement = vehicle.GetComponent<VehicleMovementController>();
            Assert.IsNotNull(movement, "Rover_Vehicle debe tener VehicleMovementController");

            var rb = vehicle.GetComponent<Rigidbody>();
            Assert.IsNotNull(rb, "Rover_Vehicle debe tener Rigidbody");

            movement.EnsureLeversFound();
            movement.CurrentMarcha = Marcha.Dos;
            movement.CurrentDirection = DireccionPalanca.Frente;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            movement.ApplyMovementStep(0.02f);

            Assert.Greater(rb.linearVelocity.z, 0f, "En Marcha 2 + Frente, el vehículo debe acelerar hacia adelante (+Z)");
            Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "No debe existir deriva lateral en X");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }
    }

    /// <summary>
    /// Valida que con Marcha.R seleccionada, una llamada a ApplyMovementStep acelere el vehículo
    /// hacia atrás (-Z) de manera determinista e inmediata.
    /// </summary>
    [Test]
    public void SampleScene_WhenMarchaReversa_ApplyMovementStepAcceleratesBackward()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

            var movement = vehicle.GetComponent<VehicleMovementController>();
            Assert.IsNotNull(movement, "Rover_Vehicle debe tener VehicleMovementController");

            var rb = vehicle.GetComponent<Rigidbody>();
            Assert.IsNotNull(rb, "Rover_Vehicle debe tener Rigidbody");

            movement.EnsureLeversFound();
            movement.CurrentMarcha = Marcha.Reversa;
            movement.CurrentDirection = DireccionPalanca.Ninguna;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            movement.ApplyMovementStep(0.02f);

            Assert.Less(rb.linearVelocity.z, 0f, "En Marcha R, el vehículo debe acelerar hacia atrás (-Z)");
            Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "No debe existir deriva lateral en X");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }
    }

    /// <summary>
    /// Ejecuta toda la suite de SampleSceneHierarchyTests en el Editor activo y reporta los resultados.
    /// </summary>
    [UnityEditor.MenuItem("Tools/Rover-Dive/Run Sample Scene Hierarchy Tests")]
    public static void RunTests()
    {
        var testSuite = new SampleSceneHierarchyTests();
        var methods = typeof(SampleSceneHierarchyTests).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        int passed = 0;
        int failed = 0;

        foreach (var m in methods)
        {
            if (m.GetCustomAttributes(typeof(TestAttribute), false).Length > 0)
            {
                try
                {
                    m.Invoke(testSuite, null);
                    Debug.Log($"[SampleSceneHierarchyTests - PASS] {m.Name}");
                    passed++;
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"[SampleSceneHierarchyTests - FAIL] {m.Name}: {ex.InnerException?.Message ?? ex.Message}");
                    failed++;
                }
            }
        }

        Debug.Log($"[SampleSceneHierarchyTests - SUMMARY] Total: {passed + failed}, Pasadas: {passed}, Fallidas: {failed}");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
    }
}
