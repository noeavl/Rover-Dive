using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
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
            // Fin de prueba en SampleScene
        }
    }

    /// <summary>
    /// El apagado por energía 0 (S4-02) vive en un componente de Rover_Vehicle. Un merge ya dejó una
    /// vez la manivela fuera de la escena, así que aquí se comprueba que el componente sigue puesto y
    /// con sus referencias resueltas; si falla, se repara con
    /// <c>Tools/Rover-Dive/Install Vehicle Power Controller in SampleScene</c>.
    /// </summary>
    [Test]
    public void SampleScene_RoverVehicleHasVehiclePowerControllerWired()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

        var vehicle = GameObject.Find("Rover_Vehicle");
        Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

        var power = vehicle.GetComponent<VehiclePowerController>();
        Assert.IsNotNull(power, "Rover_Vehicle debe llevar VehiclePowerController (S4-02)");
        Assert.IsNotNull(power.EnergyController, "VehiclePowerController necesita el tanque de energía");
        Assert.IsNotNull(power.MovementController, "VehiclePowerController necesita el movimiento del vehículo");
        Assert.IsNotNull(power.SensorController, "VehiclePowerController necesita los sensores");
        Assert.IsNotNull(power.CameraLook, "VehiclePowerController necesita la cámara de la cabina");
    }

    /// <summary>
    /// S5-04: el daño de cabina de la Reacción 4 del monstruo vive en Rover_Vehicle (el qué) y en
    /// PlayerSeat (la abolladura y la sacudida, que acompañan a la cabina). Si falla, se repara con
    /// <c>Tools/Rover-Dive/Install Cabin Damage (dent + shake) in SampleScene</c>.
    /// </summary>
    [Test]
    public void SampleScene_RoverVehicleHasCabinDamageWired()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

        var vehicle = GameObject.Find("Rover_Vehicle");
        Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

        var damage = vehicle.GetComponent<VehicleCabinDamage>();
        Assert.IsNotNull(damage, "Rover_Vehicle debe llevar VehicleCabinDamage (S5-04)");
        Assert.IsNotNull(damage.Guard, "Sin el guardia de terreno no hay forma de destruir el vehículo");
        Assert.IsNotNull(damage.Dent, "La abolladura del mamparo debe estar en la cabina");
        Assert.IsNotNull(damage.Shake, "La sacudida del interior debe estar en la cabina");

        var seat = GameObject.Find("PlayerSeat");
        Assert.IsNotNull(seat, "PlayerSeat debe existir en SampleScene");
        Assert.IsNotNull(
            seat.GetComponent<CabinDent>(), "La abolladura va en la raíz de la cabina, no en el vehículo");
        Assert.IsNotNull(
            seat.GetComponent<CabinShake>(), "La sacudida va en la raíz de la cabina, para mover también lo que cuelga");
    }

    /// <summary>
    /// S4-03: Rover_Vehicle lleva el tanque de oxígeno con su dial enganchado; si falla, se repara con
    /// <c>Tools/Rover-Dive/Install Vehicle Oxygen Controller in SampleScene</c>.
    /// </summary>
    [Test]
    public void SampleScene_RoverVehicleHasVehicleOxygenControllerWired()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

        var vehicle = GameObject.Find("Rover_Vehicle");
        Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

        var oxygen = vehicle.GetComponent<VehicleOxygenController>();
        Assert.IsNotNull(oxygen, "Rover_Vehicle debe llevar VehicleOxygenController (S4-03)");
        Assert.IsNotNull(oxygen.Dial, "El tanque de oxígeno necesita el dial de la pared trasera (S4-04)");
        Assert.AreEqual(1500f, oxygen.MaxOxygen, 1e-3f, "La capacidad del tanque es la del GDD");
    }

    /// <summary>
    /// S4-03: la palanca de vaivén está instalada en la pared trasera, al alcance de la retícula y
    /// marcada como acción manual, de modo que siga viva con el vehículo apagado (S4-02). Si falla, se
    /// repara con <c>Tools/Rover-Dive/Install Rear Wall (Pared 3) in SampleScene</c>.
    /// </summary>
    [Test]
    public void SampleScene_SeesawLeverIsInstalledOnTheRearWallAsAManualAction()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

        var vehicle = GameObject.Find("Rover_Vehicle");
        Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

        Transform lever = vehicle.transform.Find("SeesawLever");
        Assert.IsNotNull(lever, "La palanca de vaivén debe colgar de Rover_Vehicle (S4-03)");

        var seesaw = lever.GetComponentInChildren<SeesawLeverController>(true);
        Assert.IsNotNull(seesaw, "La palanca necesita su controlador de recorrido");
        Assert.IsNotNull(seesaw.Lever, "El controlador necesita el interactuable de la empuñadura");
        Assert.IsTrue(seesaw.Lever.WorksWithoutPower,
            "La palanca es una acción manual: debe seguir disponible con energía cero (S4-02)");
        Assert.IsNotNull(seesaw.Lever.GetComponent<Collider>(),
            "La empuñadura necesita un collider para que la retícula la detecte");

        Transform seat = vehicle.transform.Find("PlayerSeat");
        Assert.IsNotNull(seat, "PlayerSeat debe existir para medir el alcance de la retícula");
        float distance = Vector3.Distance(seat.position, seesaw.Lever.transform.position);
        Assert.Less(distance, 3f,
            $"La palanca debe quedar dentro de los 3 m que alcanza la retícula (está a {distance:F2} m)");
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
            // Fin de prueba en SampleScene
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
            // Fin de prueba en SampleScene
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
            // Fin de prueba en SampleScene
        }
    }

    /// <summary>
    /// Comprueba que tanto GearLeverConsole como DirectionLeverConsole cuenten con la inclinación ergonómica
    /// inclinada 15° hacia el conductor (la marcha además girada 180° para que la R quede al fondo) y disposición simétrica transversal.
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

            Quaternion expectedRotation = Quaternion.Euler(-15f, 0f, 0f);
            Assert.Less(Quaternion.Angle(gear.localRotation, GearLeverBuilder.ConsoleRotation), 0.5f,
                $"GearLeverConsole debe estar girada 180° (R al fondo) e inclinada hacia el conductor. Actual: {gear.localRotation.eulerAngles}");
            Vector3 gearTop = gear.localRotation * Vector3.up;
            Assert.Less(gearTop.z, -0.2f, "La cara superior de la marcha debe mirar al conductor (-Z).");
            Vector3 dirTop = dir.localRotation * Vector3.up;
            Assert.Less(dirTop.z, -0.2f, "La cara superior del joystick debe mirar al conductor (-Z).");
            Assert.Less(Quaternion.Angle(dir.localRotation, expectedRotation), 0.5f,
                $"DirectionLeverConsole debe tener rotación local Euler(-15, 0, 0). Actual: {dir.localRotation.eulerAngles}");

            // Simetría transversal en X
            Assert.AreEqual(0.32f, gear.localPosition.x, 0.05f, "GearLeverConsole debe ubicarse en la derecha (+X)");
            Assert.AreEqual(-0.32f, dir.localPosition.x, 0.05f, "DirectionLeverConsole debe ubicarse en la izquierda (-X)");
        }
        finally
        {
            // Fin de prueba en SampleScene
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
            // Fin de prueba en SampleScene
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
            // Fin de prueba en SampleScene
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
            // Fin de prueba en SampleScene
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
            // Fin de prueba en SampleScene
        }
    }

    /// <summary>
    /// Comprueba que DirectionLeverConsole en SampleScene cuente con el fuelle corrugado (Bellows_Boot)
    /// compuesto por 5 anillos concéntricos cónicos (Boot_Ring_0..4) y sin colisionadores que bloqueen raycasts.
    /// </summary>
    [Test]
    public void SampleScene_DirectionLeverConsole_HasBellowsBootWithFiveRingsAndNoCollider()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

            var dir = vehicle.transform.Find("DirectionLeverConsole");
            Assert.IsNotNull(dir, "DirectionLeverConsole debe existir bajo Rover_Vehicle");

            var boot = dir.Find(DirectionLeverBuilder.BellowsBootName);
            Assert.IsNotNull(boot, "DirectionLeverConsole debe contener el objeto Bellows_Boot");
            Assert.IsNull(boot.GetComponent<Collider>(), "Bellows_Boot no debe tener Collider que interfiera con raycasts");

            for (int i = 0; i < 5; i++)
            {
                var ring = boot.Find($"Boot_Ring_{i}");
                Assert.IsNotNull(ring, $"Debe existir Boot_Ring_{i} dentro del fuelle Bellows_Boot");
                Assert.IsNull(ring.GetComponent<Collider>(), $"Boot_Ring_{i} no debe tener Collider");
                var rend = ring.GetComponent<Renderer>();
                Assert.IsNotNull(rend, $"Boot_Ring_{i} debe poseer Renderer");
                Assert.IsNotNull(rend.sharedMaterial, $"Boot_Ring_{i} debe tener material asignado");
            }
        }
        finally
        {
            // Fin de prueba en SampleScene
        }
    }

    /// <summary>
    /// Comprueba que DirectionLeverConsole en SampleScene ya no tenga los discos amarillos cardinales:
    /// la palanca perdió las flechas de alta visibilidad y conserva solo su geometría funcional.
    /// </summary>
    [Test]
    public void SampleScene_DirectionLeverConsole_HasNoCardinalBadges()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

            var dir = vehicle.transform.Find("DirectionLeverConsole");
            Assert.IsNotNull(dir, "DirectionLeverConsole debe existir bajo Rover_Vehicle");

            string[] badgeNames = { "Badge_3_Frente", "Badge_4_Detras", "Badge_1_Derecha", "Badge_2_Izquierda" };
            foreach (string badgeName in badgeNames)
            {
                Assert.IsNull(dir.Find(badgeName),
                    $"DirectionLeverConsole ya no debe tener el disco amarillo '{badgeName}'");
            }
        }
        finally
        {
            // Fin de prueba en SampleScene
        }
    }

    /// <summary>
    /// Comprueba que las palancas de marchas y dirección sigan disponibles con energía 0 (S4-02
    /// revisado): se mueven, pero no propulsan ni encienden el motor.
    /// </summary>
    [Test]
    public void SampleScene_GearAndDirectionLeversWorkWithoutPower()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

        var vehicle = GameObject.Find("Rover_Vehicle");
        Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

        Transform gear = vehicle.transform.Find("GearLeverConsole/Moving_Lever");
        Assert.IsNotNull(gear, "GearLeverConsole/Moving_Lever debe existir");
        var gearInteractable = gear.GetComponent<CabinInteractable>();
        Assert.IsNotNull(gearInteractable);
        Assert.IsTrue(gearInteractable.WorksWithoutPower,
            "La palanca de marchas se mueve con energía 0, aunque no propulse.");

        Transform direction = vehicle.transform.Find("DirectionLeverConsole/Moving_Direction_Lever");
        Assert.IsNotNull(direction, "DirectionLeverConsole/Moving_Direction_Lever debe existir");
        var directionInteractable = direction.GetComponent<CabinInteractable>();
        Assert.IsNotNull(directionInteractable);
        Assert.IsTrue(directionInteractable.WorksWithoutPower,
            "La palanca de dirección se mueve con energía 0, aunque no gire.");
    }

    /// <summary>
    /// Comprueba que Moving_Direction_Lever en SampleScene posea los componentes anatómicos del joystick
    /// (Joystick_Shaft, Joystick_Grip, Joystick_Head, Button_Accent), el BoxCollider optimizado de interacción
    /// y los scripts CabinInteractable, LeverSnapper (planar) y DirectionLeverController.
    /// </summary>
    [Test]
    public void SampleScene_MovingDirectionLever_HasErgonomicJoystickComponentsAndAccent()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

            var dir = vehicle.transform.Find("DirectionLeverConsole");
            Assert.IsNotNull(dir, "DirectionLeverConsole debe existir bajo Rover_Vehicle");

            var movingLever = dir.Find("Moving_Direction_Lever");
            Assert.IsNotNull(movingLever, "DirectionLeverConsole debe contener Moving_Direction_Lever");

            var shaft = movingLever.Find(DirectionLeverBuilder.JoystickShaftName);
            var grip = movingLever.Find(DirectionLeverBuilder.JoystickGripName);
            var head = movingLever.Find(DirectionLeverBuilder.JoystickHeadName);
            var button = movingLever.Find(DirectionLeverBuilder.ButtonAccentName);
            var bootNeck = movingLever.Find(DirectionLeverBuilder.BootNeckName);
            var trigger = movingLever.Find(DirectionLeverBuilder.JoystickTriggerName);
            var buttonCore = movingLever.Find(DirectionLeverBuilder.ButtonCoreName);

            Assert.IsNotNull(shaft, "Moving_Direction_Lever debe contener Joystick_Shaft");
            Assert.IsNotNull(grip, "Moving_Direction_Lever debe contener Joystick_Grip");
            Assert.IsNotNull(head, "Moving_Direction_Lever debe contener Joystick_Head");
            Assert.IsNotNull(button, "Moving_Direction_Lever debe contener Button_Accent");
            Assert.IsNotNull(bootNeck, "Moving_Direction_Lever debe contener Boot_Neck");
            Assert.IsNotNull(trigger, "Moving_Direction_Lever debe contener Joystick_Trigger");
            Assert.IsNotNull(buttonCore, "Moving_Direction_Lever debe contener Button_Core");

            var buttonRend = button.GetComponent<Renderer>();
            Assert.IsNotNull(buttonRend, "Button_Accent debe tener Renderer");
            Assert.IsNotNull(buttonRend.sharedMaterial, "Button_Accent debe tener material de acento asignado");

            var col = movingLever.GetComponent<BoxCollider>();
            Assert.IsNotNull(col, "Moving_Direction_Lever debe tener BoxCollider de interacción");
            Assert.AreEqual(0.14f, col.center.y, 0.05f, "El centro Y del BoxCollider debe situarse a la altura de la empuñadura (~0.14m)");

            var interactable = movingLever.GetComponent<CabinInteractable>();
            var snapper = movingLever.GetComponent<LeverSnapper>();
            var controller = movingLever.GetComponent<DirectionLeverController>();

            Assert.IsNotNull(interactable, "Moving_Direction_Lever debe tener CabinInteractable");
            Assert.IsNotNull(snapper, "Moving_Direction_Lever debe tener LeverSnapper");
            Assert.IsNotNull(controller, "Moving_Direction_Lever debe tener DirectionLeverController");
            Assert.IsTrue(interactable.UsesPlanarDrag, "CabinInteractable debe estar configurado con UsesPlanarDrag = true");
            Assert.IsTrue(interactable.UsesPivotDrag, "CabinInteractable debe estar configurado con UsesPivotDrag = true");
            Assert.AreEqual(new Vector3(0f, 0.05f, 0f), movingLever.localPosition, "Moving_Direction_Lever debe estar en reposo en su anclaje");
            Assert.Less(Quaternion.Angle(movingLever.localRotation, Quaternion.identity), 0.1f, "Moving_Direction_Lever debe estar vertical en reposo");
            Assert.IsNotNull(snapper.PlanarNotchOffsets, "LeverSnapper debe definir muescas planares");
            Assert.AreEqual(5, snapper.PlanarNotchOffsets.Length, "LeverSnapper debe definir exactamente 5 muescas planares");
        }
        finally
        {
            // Fin de prueba en SampleScene
        }
    }

    /// <summary>
    /// Comprueba que GearLeverConsole en SampleScene inicie en la posición física y offset de Neutral (-0.08f),
    /// y que VehicleMovementController empiece en Marcha.N sin movimiento longitudinal o angular.
    /// </summary>
    [Test]
    public void SampleScene_GearLeverConsole_StartsInNeutralPositionAndOffset()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

            var gearConsole = vehicle.transform.Find("GearLeverConsole");
            Assert.IsNotNull(gearConsole, "GearLeverConsole debe ser hijo de Rover_Vehicle");

            var movingLever = gearConsole.Find("Moving_Lever");
            Assert.IsNotNull(movingLever, "GearLeverConsole debe contener Moving_Lever");

            var interactable = movingLever.GetComponent<CabinInteractable>();
            Assert.IsNotNull(interactable, "Moving_Lever debe contener CabinInteractable");
            Assert.AreEqual(-0.08f, interactable.CurrentOffset, 1e-4f, "La palanca de marchas debe iniciar en offset -0.08f (Neutral)");
            Assert.AreEqual(-0.08f, movingLever.localPosition.z, 1e-4f, "Moving_Lever debe ubicarse en Z = -0.08f (Neutral)");

            var movement = vehicle.GetComponent<VehicleMovementController>();
            Assert.IsNotNull(movement, "Rover_Vehicle debe contener VehicleMovementController");
            movement.EnsureLeversFound();
            Assert.AreEqual(Marcha.N, movement.CurrentMarcha, "El vehículo debe iniciar en Marcha Neutral (N)");
        }
        finally
        {
            // Fin de prueba en SampleScene
        }
    }

    /// <summary>
    /// Comprueba que los prefabs de consola guardados en disco contengan la jerarquía requerida,
    /// con DirectionLeverConsole configurado en modo pivote angular y GearLeverConsole calibrado en Neutral.
    /// </summary>
    [Test]
    public void Prefabs_DirectionLeverConsoleAndGearLeverConsole_AreConsistentAndSavedOnDisk()
    {
        var dirPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/DirectionLeverConsole.prefab");
        Assert.IsNotNull(dirPrefab, "El prefab DirectionLeverConsole.prefab debe existir en Assets/Prefabs");

        var dirMoving = dirPrefab.transform.Find("Moving_Direction_Lever");
        Assert.IsNotNull(dirMoving, "DirectionLeverConsole prefab debe contener Moving_Direction_Lever");

        var dirInteractable = dirMoving.GetComponent<CabinInteractable>();
        Assert.IsNotNull(dirInteractable, "DirectionLeverConsole prefab debe tener CabinInteractable");
        Assert.IsTrue(dirInteractable.UsesPivotDrag, "DirectionLeverConsole prefab debe tener pivotDrag activado");
        Assert.IsTrue(dirInteractable.UsesPlanarDrag, "DirectionLeverConsole prefab debe tener planarDrag activado");
        Assert.IsNotNull(dirMoving.Find(DirectionLeverBuilder.BootNeckName), "Debe tener Boot_Neck");
        Assert.IsNotNull(dirMoving.Find(DirectionLeverBuilder.JoystickTriggerName), "Debe tener Joystick_Trigger");
        Assert.IsNotNull(dirMoving.Find(DirectionLeverBuilder.ButtonCoreName), "Debe tener Button_Core");

        var gearPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/GearLeverConsole.prefab");
        Assert.IsNotNull(gearPrefab, "El prefab GearLeverConsole.prefab debe existir en Assets/Prefabs");

        var gearMoving = gearPrefab.transform.Find("Moving_Lever");
        Assert.IsNotNull(gearMoving, "GearLeverConsole prefab debe contener Moving_Lever");

        var gearInteractable = gearMoving.GetComponent<CabinInteractable>();
        Assert.IsNotNull(gearInteractable, "GearLeverConsole prefab debe tener CabinInteractable");
        Assert.AreEqual(-0.08f, gearInteractable.CurrentOffset, 1e-4f, "GearLeverConsole prefab debe tener initialOffset = -0.08f (Neutral)");
        Assert.AreEqual(-0.08f, gearMoving.localPosition.z, 1e-4f, "GearLeverConsole prefab Moving_Lever debe iniciar en Z = -0.08f");
        Assert.IsNotNull(gearMoving.Find("Lever_Mount"), "GearLeverConsole.prefab debe contener el montaje Lever_Mount");
    }

    /// <summary>
    /// Comprueba que la palanca de marchas en SampleScene tenga su montaje en la ranura (base, buje y
    /// collar) sin colisionadores y sin haber movido el puntero existente.
    /// </summary>
    [Test]
    public void SampleScene_GearLeverConsoleHasLeverMount()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

        var vehicle = GameObject.Find("Rover_Vehicle");
        Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

        Transform moving = vehicle.transform.Find("GearLeverConsole/Moving_Lever");
        Assert.IsNotNull(moving, "GearLeverConsole/Moving_Lever debe existir");

        Transform mount = moving.Find("Lever_Mount");
        Assert.IsNotNull(mount, "La palanca de marchas debe tener su montaje en la ranura");
        Assert.IsNotNull(mount.Find("Mount_Base"));
        Assert.IsNotNull(mount.Find("Mount_Sleeve"));
        Assert.IsNotNull(mount.Find("Mount_Collar"));
        Assert.AreEqual(0, mount.GetComponentsInChildren<Collider>().Length);

        Assert.AreEqual(-0.025f, moving.Find("Position_Pointer").localPosition.x, 1e-4f,
            "El montaje no debe mover el puntero existente");
    }

    /// <summary>
    /// Comprueba que en SampleScene, Rover_Vehicle tenga sus referencias directas en VehicleMovementController
    /// hacia las instancias en escena de GearLeverController y DirectionLeverController, así como el material
    /// antifricción PM_Rover_Vehicle asignado en colisionador y controlador.
    /// </summary>
    [Test]
    public void SampleScene_RoverVehicle_HasDirectlyWiredLeverReferences()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

            var movement = vehicle.GetComponent<VehicleMovementController>();
            Assert.IsNotNull(movement, "Rover_Vehicle debe tener VehicleMovementController");

            var gearConsole = vehicle.transform.Find("GearLeverConsole");
            var dirConsole = vehicle.transform.Find("DirectionLeverConsole");
            Assert.IsNotNull(gearConsole, "GearLeverConsole debe ser hijo de Rover_Vehicle");
            Assert.IsNotNull(dirConsole, "DirectionLeverConsole debe ser hijo de Rover_Vehicle");

            var expectedGear = gearConsole.GetComponentInChildren<GearLeverController>(true);
            var expectedDir = dirConsole.GetComponentInChildren<DirectionLeverController>(true);

            Assert.IsNotNull(expectedGear, "GearLeverController debe existir bajo GearLeverConsole");
            Assert.IsNotNull(expectedDir, "DirectionLeverController debe existir bajo DirectionLeverConsole");

            Assert.AreEqual(expectedGear, movement.GearLever, "VehicleMovementController.GearLever debe estar cableado a GearLeverConsole");
            Assert.AreEqual(expectedDir, movement.DirectionLever, "VehicleMovementController.DirectionLever debe estar cableado a DirectionLeverConsole");

            var col = vehicle.GetComponent<BoxCollider>();
            Assert.IsNotNull(col, "Rover_Vehicle debe tener BoxCollider");
            Assert.IsNotNull(col.sharedMaterial, "BoxCollider debe poseer PhysicsMaterial asignado");
            Assert.AreEqual("PM_Rover_Vehicle", col.sharedMaterial.name, "El material físico debe ser PM_Rover_Vehicle");
            Assert.IsNotNull(movement.VehiclePhysicMaterial, "VehicleMovementController debe poseer VehiclePhysicMaterial asignado");
            Assert.AreEqual("PM_Rover_Vehicle", movement.VehiclePhysicMaterial.name, "El material físico en movement debe ser PM_Rover_Vehicle");
        }
        finally
        {
            // Fin de prueba en SampleScene
        }
    }

    /// <summary>
    /// Escenario 1 E2E en SampleScene: Marcha 2 + Frente -> Desplazamiento continuo hacia adelante (+Z) a velocidad nominal (~5.0 m/s),
    /// sin deriva lateral (X = 0) y sin rotación angular (Y = 0).
    /// </summary>
    [Test]
    public void SampleScene_Scenario1_Avance_MarchaDosAndFrente_MovesContinuouslyForwardPositiveZ()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            var movement = vehicle.GetComponent<VehicleMovementController>();
            var gear = vehicle.GetComponentInChildren<GearLeverController>(true);
            var direction = vehicle.GetComponentInChildren<DirectionLeverController>(true);
            var rb = vehicle.GetComponent<Rigidbody>();

            movement.BindLevers(gear, direction);
            var gearInteractable = gear.GetComponent<CabinInteractable>();
            gearInteractable.SetOffset(gear.GearLever.NotchOffsets[3]);
            gear.GearLever.SnapOnRelease();
            direction.SetDirection(DireccionPalanca.Frente);

            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            for (int i = 0; i < 50; i++)
            {
                movement.ApplyMovementStep(0.02f);
            }

            Assert.AreEqual(Marcha.Dos, movement.CurrentMarcha);
            Assert.AreEqual(DireccionPalanca.Frente, movement.CurrentDirection);
            Assert.Greater(rb.linearVelocity.z, 3.5f, "En Marcha 2 + Frente debe acelerar continuamente hacia adelante alcanzando régimen nominal");
            Assert.AreEqual(0f, rb.linearVelocity.x, 0.01f, "No debe existir deriva lateral en X");
            Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "No debe existir rotación angular sobre Y al avanzar recto");
        }
        finally
        {
            // Fin de prueba en SampleScene
        }
    }

    /// <summary>
    /// Escenario 2 E2E en SampleScene: Marcha 2 + Derecha -> Rotación continua sobre eje Y en sentido horario (+Y a ~45°/s),
    /// traslación longitudinal Z = 0 y deriva lateral X = 0 (control de tanque puro).
    /// </summary>
    [Test]
    public void SampleScene_Scenario2_GiroDerecha_MarchaDosAndDerecha_RotatesRightWithoutTranslation()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            var movement = vehicle.GetComponent<VehicleMovementController>();
            var gear = vehicle.GetComponentInChildren<GearLeverController>(true);
            var direction = vehicle.GetComponentInChildren<DirectionLeverController>(true);
            var rb = vehicle.GetComponent<Rigidbody>();

            movement.BindLevers(gear, direction);
            var gearInteractable = gear.GetComponent<CabinInteractable>();
            gearInteractable.SetOffset(gear.GearLever.NotchOffsets[3]);
            gear.GearLever.SnapOnRelease();
            direction.SetDirection(DireccionPalanca.Derecha);

            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            for (int i = 0; i < 50; i++)
            {
                movement.ApplyMovementStep(0.02f);
            }

            Assert.AreEqual(Marcha.Dos, movement.CurrentMarcha);
            Assert.AreEqual(DireccionPalanca.Derecha, movement.CurrentDirection);
            Assert.Greater(rb.angularVelocity.y, 0.5f, "En Marcha 2 + Derecha debe rotar continuamente hacia la derecha (+Y ~ 0.628 rad/s)");
            Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f, "Giro en sitio: no debe existir desplazamiento en Z");
            Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "Giro en sitio: no debe existir strafe en X");
        }
        finally
        {
            // Fin de prueba en SampleScene
        }
    }

    /// <summary>
    /// Escenario 3 E2E en SampleScene: Marcha 2 + Izquierda -> Rotación continua sobre eje Y en sentido antihorario (-Y a ~ -45°/s),
    /// traslación longitudinal Z = 0 y deriva lateral X = 0 (control de tanque puro).
    /// </summary>
    [Test]
    public void SampleScene_Scenario3_GiroIzquierda_MarchaDosAndIzquierda_RotatesLeftWithoutTranslation()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            var movement = vehicle.GetComponent<VehicleMovementController>();
            var gear = vehicle.GetComponentInChildren<GearLeverController>(true);
            var direction = vehicle.GetComponentInChildren<DirectionLeverController>(true);
            var rb = vehicle.GetComponent<Rigidbody>();

            movement.BindLevers(gear, direction);
            var gearInteractable = gear.GetComponent<CabinInteractable>();
            gearInteractable.SetOffset(gear.GearLever.NotchOffsets[3]);
            gear.GearLever.SnapOnRelease();
            direction.SetDirection(DireccionPalanca.Izquierda);

            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            for (int i = 0; i < 50; i++)
            {
                movement.ApplyMovementStep(0.02f);
            }

            Assert.AreEqual(Marcha.Dos, movement.CurrentMarcha);
            Assert.AreEqual(DireccionPalanca.Izquierda, movement.CurrentDirection);
            Assert.Less(rb.angularVelocity.y, -0.5f, "En Marcha 2 + Izquierda debe rotar continuamente hacia la izquierda (-Y ~ -0.628 rad/s)");
            Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f, "Giro en sitio: no debe existir desplazamiento en Z");
            Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "Giro en sitio: no debe existir strafe en X");
        }
        finally
        {
            // Fin de prueba en SampleScene
        }
    }

    /// <summary>
    /// Escenario 4 E2E en SampleScene: Marcha 2 + Detrás -> sin movimiento.
    /// El retroceso solo aplica con marcha R.
    /// </summary>
    [Test]
    public void SampleScene_Scenario4_Detras_MarchaDos_RemainsImmobile()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            var movement = vehicle.GetComponent<VehicleMovementController>();
            var gear = vehicle.GetComponentInChildren<GearLeverController>(true);
            var direction = vehicle.GetComponentInChildren<DirectionLeverController>(true);
            var rb = vehicle.GetComponent<Rigidbody>();

            movement.BindLevers(gear, direction);
            var gearInteractable = gear.GetComponent<CabinInteractable>();
            gearInteractable.SetOffset(gear.GearLever.NotchOffsets[3]);
            gear.GearLever.SnapOnRelease();
            direction.SetDirection(DireccionPalanca.Detras);

            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            for (int i = 0; i < 50; i++)
            {
                movement.ApplyMovementStep(0.02f);
            }

            Assert.AreEqual(Marcha.Dos, movement.CurrentMarcha);
            Assert.AreEqual(DireccionPalanca.Detras, movement.CurrentDirection);
            Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f, "En Marcha 2 + Detrás no debe aplicar movimiento lineal");
            Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "No debe existir deriva lateral en X");
            Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "No debe existir rotación angular sobre Y");
        }
        finally
        {
            // Fin de prueba en SampleScene
        }
    }

    /// <summary>
    /// Escenario 5 E2E en SampleScene: Marcha N (Neutro) + Cualquier dirección -> El vehículo permanece completamente inmóvil,
    /// y cualquier velocidad residual previa se cancela de forma inmediata (0 lineal, 0 angular).
    /// </summary>
    [Test]
    public void SampleScene_Scenario5_Neutral_MarchaNAndAnyDirection_RoverRemainsCompletelyImmobile()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            var movement = vehicle.GetComponent<VehicleMovementController>();
            var gear = vehicle.GetComponentInChildren<GearLeverController>(true);
            var direction = vehicle.GetComponentInChildren<DirectionLeverController>(true);
            var rb = vehicle.GetComponent<Rigidbody>();

            movement.BindLevers(gear, direction);
            var gearInteractable = gear.GetComponent<CabinInteractable>();
            gearInteractable.SetOffset(gear.GearLever.NotchOffsets[1]);
            gear.GearLever.SnapOnRelease();

            DireccionPalanca[] allDirections =
            {
                DireccionPalanca.Ninguna,
                DireccionPalanca.Frente,
                DireccionPalanca.Detras,
                DireccionPalanca.Derecha,
                DireccionPalanca.Izquierda
            };

            foreach (var dir in allDirections)
            {
                direction.SetDirection(dir);
                rb.linearVelocity = new Vector3(3f, 0f, 6f);
                rb.angularVelocity = new Vector3(0f, 2f, 0f);

                // En el primer paso debe reducirse gradualmente
                movement.ApplyMovementStep(0.02f);

                Assert.AreEqual(Marcha.N, movement.CurrentMarcha);
                Assert.Less(rb.linearVelocity.x, 3f);
                Assert.Less(rb.linearVelocity.z, 6f);
                Assert.Less(rb.angularVelocity.y, 2f);

                // Simular hasta disipar completamente inercia (75 pasos * 0.02s = 1.5s)
                for (int i = 0; i < 75; i++)
                {
                    movement.ApplyMovementStep(0.02f);
                }

                Assert.AreEqual(0f, rb.linearVelocity.x, 0.01f, $"En Marcha N con {dir}, la velocidad en X debe converger a 0");
                Assert.AreEqual(0f, rb.linearVelocity.z, 0.01f, $"En Marcha N con {dir}, la velocidad en Z debe converger a 0");
                Assert.AreEqual(0f, rb.angularVelocity.y, 0.01f, $"En Marcha N con {dir}, la velocidad angular en Y debe converger a 0");
            }
        }
        finally
        {
            // Fin de prueba en SampleScene
        }
    }

    /// <summary>
    /// Escenario 6 E2E en SampleScene: Marcha Reversa (R) -> Ignora completamente la palanca de dirección en todas sus orientaciones,
    /// suprime cualquier velocidad previa de avance inmediatamente y retrocede en -Z hacia la velocidad nominal (-3.0 m/s) sin inducir giros.
    /// </summary>
    [Test]
    public void SampleScene_Scenario6_MarchaReversa_IgnoresDirectionLeverAndImmediatelyMovesNegativeZ()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        try
        {
            var vehicle = GameObject.Find("Rover_Vehicle");
            var movement = vehicle.GetComponent<VehicleMovementController>();
            var gear = vehicle.GetComponentInChildren<GearLeverController>(true);
            var direction = vehicle.GetComponentInChildren<DirectionLeverController>(true);
            var rb = vehicle.GetComponent<Rigidbody>();

            movement.BindLevers(gear, direction);
            var gearInteractable = gear.GetComponent<CabinInteractable>();
            gearInteractable.SetOffset(gear.GearLever.NotchOffsets[0]);
            gear.GearLever.SnapOnRelease();

            DireccionPalanca[] allDirections =
            {
                DireccionPalanca.Ninguna,
                DireccionPalanca.Frente,
                DireccionPalanca.Derecha,
                DireccionPalanca.Izquierda,
                DireccionPalanca.Detras
            };

            foreach (var dir in allDirections)
            {
                direction.SetDirection(dir);
                rb.linearVelocity = new Vector3(0f, 0f, 5f); // inercia previa positiva
                rb.angularVelocity = new Vector3(0f, 1.5f, 0f);

                // Primer paso: debe reducir la velocidad de avance de forma suave
                movement.ApplyMovementStep(0.02f);
                Assert.Less(rb.linearVelocity.z, 5f, $"En Reversa con dirección {dir}, debe reducir gradualmente la velocidad de avance residual");
                Assert.AreEqual(0f, rb.linearVelocity.x, 0.01f, "No debe existir strafe en X");
                Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "No debe existir rotación angular en Marcha Reversa");

                // Converger hacia régimen (-2.5 m/s)
                for (int i = 0; i < 40; i++)
                {
                    movement.ApplyMovementStep(0.02f);
                }

                Assert.AreEqual(-2.5f, rb.linearVelocity.z, 0.05f, "Debe alcanzar la velocidad nominal de retroceso (-2.5 m/s)");
                Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "La palanca de dirección debe ser completamente ignorada sin generar giro");
            }
        }
        finally
        {
            // Fin de prueba en SampleScene
        }
    }

    /// <summary>
    /// Comprueba que Rover_Vehicle en SampleScene tenga el escáner del Sensor Frente montado y el del
    /// Trasero calibrado con un alcance redondo de 50 m, igual que el Frente y el Izquierdo: 50 m justo
    /// atrás y 50 m en todo el abanico de 70°, sin curva elíptica.
    /// </summary>
    [Test]
    public void SampleScene_RoverVehicleHasTheCalibratedRearTerrainScanner()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

        var vehicle = GameObject.Find("Rover_Vehicle");
        Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

        var front = vehicle.GetComponent<FrontTerrainScanner>();
        Assert.IsNotNull(front, "Rover_Vehicle necesita el escáner del Sensor Frente");
        Assert.AreEqual(50f, front.LateralRange, 1e-3f);
        Assert.AreEqual(30f, front.CoverageHalfAngle, 1e-3f);

        var rear = vehicle.GetComponent<RearTerrainScanner>();
        Assert.IsNotNull(rear, "Rover_Vehicle necesita el escáner del Sensor Trasero");
        Assert.AreEqual(50f, rear.LateralRange, 1e-3f, "El Trasero alcanza 50 m a los lados");
        Assert.AreEqual(50f, rear.RearRange, 1e-3f, "Y 50 m justo atrás: la cobertura es redonda");
        Assert.AreEqual(70f, rear.CoverageHalfAngle, 1e-3f);
        Assert.AreEqual(50f, rear.CoverageRadius(180f), 1e-3f);
        Assert.AreEqual(50f, rear.CoverageRadius(110f), 1e-3f, "En el borde del abanico, los mismos 50 m");
        Assert.IsTrue(rear.IsConfigured);

        var lateral = vehicle.GetComponent<LateralTerrainScanner>();
        Assert.IsNotNull(lateral, "Rover_Vehicle necesita el escáner del Sensor Izquierdo");
        var detector = vehicle.GetComponent<FrontTrackDetector>();
        Assert.IsNotNull(detector, "Rover_Vehicle necesita el detector de orugas del Frente");

        // Los pasos quedan serializados en la escena: 2.5° en los dos escáneres nuevos, 5° en el
        // Izquierdo (sin cambios) y 0.25 m en el sondeo de oruga del Frente.
        Assert.AreEqual(2.5f, new SerializedObject(front).FindProperty("angleStep").floatValue, 1e-4f,
            "El paso angular del Frente debe quedar serializado en 2.5°");
        Assert.AreEqual(2.5f, new SerializedObject(rear).FindProperty("angleStep").floatValue, 1e-4f,
            "El paso angular del Trasero debe quedar serializado en 2.5°");
        Assert.AreEqual(5f, new SerializedObject(lateral).FindProperty("angleStep").floatValue, 1e-4f,
            "El Izquierdo conserva su paso angular de 5°");
        Assert.AreEqual(0.25f, new SerializedObject(detector).FindProperty("radialStep").floatValue, 1e-4f,
            "El sondeo de oruga del Frente debe quedar serializado en 0.25 m");
    }

    /// <summary>
    /// La caja de colisión del vehículo debe abarcar la cabina. Las paredes de la cabina son triggers,
    /// así que si la caja es más pequeña la cabina sobresale y, al chocar, se ve metida en el obstáculo.
    /// </summary>
    [Test]
    public void SampleScene_RoverVehicleColliderEnclosesTheCabin()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        var vehicle = GameObject.Find("Rover_Vehicle");
        Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");
        var box = vehicle.GetComponent<BoxCollider>();
        Assert.IsNotNull(box, "El vehículo necesita su caja de colisión");
        Assert.GreaterOrEqual(box.size.x, CabinInteriorInfo.HalfWidth * 2f,
            "La cabina no puede sobresalir de lado");
        Assert.GreaterOrEqual(box.size.z, CabinInteriorInfo.FrontZ * 2f,
            "La cabina no puede sobresalir de frente ni de atrás");
        Assert.AreEqual(1f, box.center.y, 0.01f, "La caja cubre del piso al techo");
    }

    /// <summary>
    /// S6-07: la cabina definitiva (<see cref="CabinInteriorInfo.RootName"/>) cuelga de PlayerSeat y la
    /// estructura provisional de <see cref="CabinTestRig"/> (TestWall_*, TestCabin_Floor/Ceiling) ya no se
    /// guarda en la escena. Si falla, se repara con
    /// <c>Tools/Rover-Dive/Install Cabin Interior in SampleScene</c>.
    /// </summary>
    [Test]
    public void SampleScene_HasInstalledCabinAndNoTestShell()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

        var seat = GameObject.Find("PlayerSeat");
        Assert.IsNotNull(seat, "PlayerSeat debe existir en SampleScene");
        Assert.IsNotNull(seat.transform.Find(CabinInteriorInfo.RootName),
            "La cabina definitiva debe colgar de PlayerSeat (S6-07)");

        foreach (Transform child in seat.transform)
        {
            Assert.IsFalse(child.name.StartsWith("TestWall_"),
                $"La escena no debe guardar la pared de pruebas '{child.name}'.");
        }
        Assert.IsNull(seat.transform.Find("TestCabin_Floor"), "La escena no debe guardar el piso de pruebas.");
        Assert.IsNull(seat.transform.Find("TestCabin_Ceiling"), "La escena no debe guardar el techo de pruebas.");
    }

    /// <summary>
    /// Ejecuta todas las suites de pruebas del proyecto bajo demanda desde el menú de Unity.
    /// No se ejecuta automáticamente en domain reload para no interrumpir el flujo interactivo ni modificar la escena activa.
    /// </summary>
    [UnityEditor.MenuItem("Tools/Rover-Dive/Run All Project Suites")]
    public static void RunAllProjectSuites()
    {
        DirectionLeverBuilder.BuildDirectionLeverPrefab();
        GearLeverBuilder.BuildGearLeverPrefab();
        DirectionLeverBuilder.SynchronizeSampleScene();

        System.Type[] suiteTypes = new[]
        {
            typeof(VehicleMovementControllerTests),
            typeof(VehicleMovementSettingsTests),
            typeof(DirectionLeverBuilderTests),
            typeof(DirectionLeverControllerTests),
            typeof(GearLeverControllerTests),
            typeof(GearLeverConsoleTests),
            typeof(CabinInteractableDragTests),
            typeof(LeverSnapperTests),
            typeof(SampleSceneHierarchyTests)
        };

        int totalPassed = 0;
        int totalFailed = 0;

        foreach (var type in suiteTypes)
        {
            var suite = System.Activator.CreateInstance(type);
            var setUpMethods = type.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Where(m => m.GetCustomAttributes(typeof(SetUpAttribute), false).Length > 0).ToArray();
            var tearDownMethods = type.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Where(m => m.GetCustomAttributes(typeof(TearDownAttribute), false).Length > 0).ToArray();
            var testMethods = type.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                .Where(m => m.GetCustomAttributes(typeof(TestAttribute), false).Length > 0).ToArray();

            int suitePassed = 0;
            int suiteFailed = 0;

            foreach (var test in testMethods)
            {
                try
                {
                    foreach (var s in setUpMethods) s.Invoke(suite, null);
                    test.Invoke(suite, null);
                    suitePassed++;
                    Debug.Log($"[{type.Name} - PASS] {test.Name}");
                }
                catch (System.Exception ex)
                {
                    suiteFailed++;
                    var inner = ex.InnerException ?? ex;
                    Debug.LogError($"[{type.Name} - FAIL] {test.Name}: {inner.Message}\n{inner.StackTrace}");
                }
                finally
                {
                    try
                    {
                        foreach (var t in tearDownMethods) t.Invoke(suite, null);
                    }
                    catch (System.Exception ex)
                    {
                        Debug.LogWarning($"[{type.Name} - TearDown Warning] {ex.InnerException?.Message ?? ex.Message}");
                    }
                }
            }

            Debug.Log($"[{type.Name} - SUMMARY] Total: {suitePassed + suiteFailed}, Pasadas: {suitePassed}, Fallidas: {suiteFailed}");
            totalPassed += suitePassed;
            totalFailed += suiteFailed;
        }

        Debug.Log($"[ALL SUITES - GRAND SUMMARY] Total: {totalPassed + totalFailed}, Pasadas: {totalPassed}, Fallidas: {totalFailed}");
        if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPlaying && !EditorApplication.isPaused)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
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
