using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DirectionLeverBuilderTests
{
    [Test]
    public void BuildDirectionLeverHierarchyHasRequiredComponents()
    {
        GameObject console = null;
        try
        {
            console = DirectionLeverBuilder.BuildDirectionLeverHierarchy();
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
        }
        finally
        {
            if (console != null)
                Object.DestroyImmediate(console);
        }
    }

    [Test]
    public void BuildDirectionLeverHierarchyNotchOffsetsMatchDireccionPalancaEnum()
    {
        GameObject console = null;
        try
        {
            console = DirectionLeverBuilder.BuildDirectionLeverHierarchy();
            var movingLever = console.transform.Find("Moving_Direction_Lever");
            var snapper = movingLever.GetComponent<LeverSnapper>();

            float[] notches = snapper.NotchOffsets;
            Assert.AreEqual(5, notches.Length);

            // Verificar valores de offset exactos por índice
            Assert.AreEqual(0.00f, notches[0], 1e-4f, "Index 0 must be 0.00f (Ninguna/reposo)");
            Assert.AreEqual(0.08f, notches[1], 1e-4f, "Index 1 must be 0.08f (Derecha)");
            Assert.AreEqual(-0.08f, notches[2], 1e-4f, "Index 2 must be -0.08f (Izquierda)");
            Assert.AreEqual(0.16f, notches[3], 1e-4f, "Index 3 must be 0.16f (Frente)");
            Assert.AreEqual(-0.16f, notches[4], 1e-4f, "Index 4 must be -0.16f (Detras)");

            // Verificar mapeo con DirectionLeverController.GetDireccionForIndex
            Assert.AreEqual(DireccionPalanca.Ninguna, DirectionLeverController.GetDireccionForIndex(0));
            Assert.AreEqual(DireccionPalanca.Derecha, DirectionLeverController.GetDireccionForIndex(1));
            Assert.AreEqual(DireccionPalanca.Izquierda, DirectionLeverController.GetDireccionForIndex(2));
            Assert.AreEqual(DireccionPalanca.Frente, DirectionLeverController.GetDireccionForIndex(3));
            Assert.AreEqual(DireccionPalanca.Detras, DirectionLeverController.GetDireccionForIndex(4));

            // Verificar que FindNearestNotch en reposo (0.0f) devuelve Ninguna (índice 0)
            Assert.AreEqual(0, LeverSnapper.FindNearestNotch(0.00f, notches));
            Assert.AreEqual(DireccionPalanca.Ninguna, DirectionLeverController.GetDireccionForIndex(LeverSnapper.FindNearestNotch(0.00f, notches)));

            // Verificar que arrastrar hacia la derecha (0.08f) devuelve Derecha (índice 1)
            Assert.AreEqual(1, LeverSnapper.FindNearestNotch(0.08f, notches));
            Assert.AreEqual(DireccionPalanca.Derecha, DirectionLeverController.GetDireccionForIndex(LeverSnapper.FindNearestNotch(0.08f, notches)));

            // Verificar que arrastrar hacia la izquierda (-0.08f) devuelve Izquierda (índice 2)
            Assert.AreEqual(2, LeverSnapper.FindNearestNotch(-0.08f, notches));
            Assert.AreEqual(DireccionPalanca.Izquierda, DirectionLeverController.GetDireccionForIndex(LeverSnapper.FindNearestNotch(-0.08f, notches)));

            // Verificar que arrastrar al frente (0.16f) devuelve Frente (índice 3)
            Assert.AreEqual(3, LeverSnapper.FindNearestNotch(0.16f, notches));
            Assert.AreEqual(DireccionPalanca.Frente, DirectionLeverController.GetDireccionForIndex(LeverSnapper.FindNearestNotch(0.16f, notches)));

            // Verificar que arrastrar hacia atrás (-0.16f) devuelve Detras (índice 4)
            Assert.AreEqual(4, LeverSnapper.FindNearestNotch(-0.16f, notches));
            Assert.AreEqual(DireccionPalanca.Detras, DirectionLeverController.GetDireccionForIndex(LeverSnapper.FindNearestNotch(-0.16f, notches)));
        }
        finally
        {
            if (console != null)
                Object.DestroyImmediate(console);
        }
    }

    [Test]
    public void BuildDirectionLeverHierarchyUsesPlanarCrossMovement()
    {
        GameObject console = null;
        try
        {
            console = DirectionLeverBuilder.BuildDirectionLeverHierarchy();
            var movingLever = console.transform.Find("Moving_Direction_Lever");
            var interactable = movingLever.GetComponent<CabinInteractable>();
            var snapper = movingLever.GetComponent<LeverSnapper>();

            Assert.IsTrue(interactable.UsesPlanarDrag,
                "La palanca de dirección debe poder moverse en dos ejes locales");
            Assert.IsNotNull(snapper.PlanarNotchOffsets,
                "La palanca de dirección debe tener muescas 2D");
            Assert.AreEqual(5, snapper.PlanarNotchOffsets.Length);
            Assert.AreEqual(new Vector2(0f, 0f), snapper.PlanarNotchOffsets[0]);
            Assert.AreEqual(new Vector2(0.08f, 0f), snapper.PlanarNotchOffsets[1]);
            Assert.AreEqual(new Vector2(-0.08f, 0f), snapper.PlanarNotchOffsets[2]);
            Assert.AreEqual(new Vector2(0f, 0.16f), snapper.PlanarNotchOffsets[3]);
            Assert.AreEqual(new Vector2(0f, -0.16f), snapper.PlanarNotchOffsets[4]);

            Assert.IsNotNull(movingLever.Find("Lever_Grip"),
                "La palanca debe tener un agarre visible separado del vástago");
        }
        finally
        {
            if (console != null)
                Object.DestroyImmediate(console);
        }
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
            var terrain = GameObject.Find("Ground_Terrain");
            if (terrain != null) Object.DestroyImmediate(terrain);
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
            var terrain = GameObject.Find("Ground_Terrain");
            if (terrain != null) Object.DestroyImmediate(terrain);
            if (seat != null) Object.DestroyImmediate(seat);
            if (gearConsole != null) Object.DestroyImmediate(gearConsole);
            if (dirConsole != null) Object.DestroyImmediate(dirConsole);
            if (vehicle != null) Object.DestroyImmediate(vehicle);
        }
    }

    [Test]
    public void SetupVehicleRootInSceneCreatesGroundTerrainWithSolidCollider()
    {
        GameObject vehicle = null;
        GameObject terrain = null;
        try
        {
            vehicle = DirectionLeverBuilder.SetupVehicleRootInScene();
            terrain = GameObject.Find("Ground_Terrain");

            Assert.IsNotNull(terrain, "Ground_Terrain must be created");
            var col = terrain.GetComponent<BoxCollider>();
            Assert.IsNotNull(col, "Ground_Terrain must have BoxCollider");
            Assert.IsFalse(col.isTrigger, "Ground_Terrain collider must be solid");
            Assert.GreaterOrEqual(terrain.transform.localScale.x, 100f);
            Assert.GreaterOrEqual(terrain.transform.localScale.z, 100f);
        }
        finally
        {
            if (terrain != null) Object.DestroyImmediate(terrain);
            if (vehicle != null) Object.DestroyImmediate(vehicle);
        }
    }

    [Test]
    public void SetupVehicleRootInScenePlacesDirectionLeverSymmetricallyToGearLever()
    {
        var seat = new GameObject("PlayerSeat");
        var gearConsole = new GameObject("GearLeverConsole");
        gearConsole.transform.localPosition = new Vector3(0.32f, 0.68f, -8.85f);

        GameObject vehicle = null;
        try
        {
            vehicle = DirectionLeverBuilder.SetupVehicleRootInScene();
            var dirConsole = vehicle.transform.Find("DirectionLeverConsole");

            Assert.IsNotNull(dirConsole, "DirectionLeverConsole must be child of vehicle");
            Assert.AreEqual(-0.32f, dirConsole.localPosition.x, 0.05f);
            Assert.AreEqual(new Vector3(-0.32f, 0.68f, 1.15f), dirConsole.localPosition, "DirectionLeverConsole debe estar en localPosition (-0.32, 0.68, 1.15)");
            Assert.AreEqual(15f, dirConsole.localEulerAngles.x, 0.1f, "DirectionLeverConsole debe tener rotación local de 15 grados en X");
        }
        finally
        {
            var terrain = GameObject.Find("Ground_Terrain");
            if (terrain != null) Object.DestroyImmediate(terrain);
            if (seat != null) Object.DestroyImmediate(seat);
            if (gearConsole != null) Object.DestroyImmediate(gearConsole);
            if (vehicle != null) Object.DestroyImmediate(vehicle);
        }
    }

    /// <summary>
    /// Verifica que BuildDirectionLeverHierarchy cree el objeto Markings_Panel con su placa
    /// base Panel_Base (con material M_Lever_Labels) y los 5 ticks físicos 3D sin colisionadores.
    /// </summary>
    [Test]
    public void BuildDirectionLeverHierarchy_CreatesMarkingsPanelWithPanelBaseAndFiveTicks()
    {
        GameObject console = null;
        try
        {
            console = DirectionLeverBuilder.BuildDirectionLeverHierarchy();
            Assert.IsNotNull(console, "La consola no debe ser nula");

            var markingsPanel = console.transform.Find(DirectionLeverBuilder.MarkingsPanelName);
            Assert.IsNotNull(markingsPanel, "DirectionLeverConsole debe contener el panel de marcas Markings_Panel");

            var panelBase = markingsPanel.Find(DirectionLeverBuilder.PanelBaseName);
            Assert.IsNotNull(panelBase, "Markings_Panel debe contener la placa base Panel_Base");
            Assert.IsNull(panelBase.GetComponent<Collider>(), "Panel_Base no debe tener Collider para no interferir con interacción");

            var baseRend = panelBase.GetComponent<Renderer>();
            Assert.IsNotNull(baseRend, "Panel_Base debe poseer un componente Renderer");
            Assert.IsNotNull(baseRend.sharedMaterial, "Panel_Base debe tener un material asignado");
            Assert.AreEqual("M_Lever_Labels", baseRend.sharedMaterial.name, "Panel_Base debe tener asignado M_Lever_Labels");

            // Muescas esperadas según la especificación:
            // Tick_3 -> Frente (0.16f)
            // Tick_1 -> Derecha (0.08f)
            // Tick_0 -> Centro / Reposo (0.00f)
            // Tick_2 -> Izquierda (-0.08f)
            // Tick_4 -> Detras (-0.16f)
            string[] expectedTickNames = DirectionLeverBuilder.DirectionTickNames;
            Assert.AreEqual(5, expectedTickNames.Length, "Deben definirse 5 nombres de ticks de dirección");

            var tick3 = markingsPanel.Find("Tick_3");
            Assert.IsNotNull(tick3, "Tick_3 (Frente) debe existir en Markings_Panel");
            Assert.AreEqual(0.16f, tick3.localPosition.z, 1e-4f, "Tick_3 debe estar en Z = 0.16f (Frente)");
            Assert.IsNull(tick3.GetComponent<Collider>(), "Tick_3 no debe tener Collider");

            var tick1 = markingsPanel.Find("Tick_1");
            Assert.IsNotNull(tick1, "Tick_1 (Derecha) debe existir en Markings_Panel");
            Assert.AreEqual(0.08f, tick1.localPosition.z, 1e-4f, "Tick_1 debe estar en Z = 0.08f (Derecha)");
            Assert.IsNull(tick1.GetComponent<Collider>(), "Tick_1 no debe tener Collider");

            var tick0 = markingsPanel.Find("Tick_0");
            Assert.IsNotNull(tick0, "Tick_0 (Centro / Reposo) debe existir en Markings_Panel");
            Assert.AreEqual(0.00f, tick0.localPosition.z, 1e-4f, "Tick_0 debe estar en Z = 0.00f (Centro/Reposo)");
            Assert.IsNull(tick0.GetComponent<Collider>(), "Tick_0 no debe tener Collider");

            var tick2 = markingsPanel.Find("Tick_2");
            Assert.IsNotNull(tick2, "Tick_2 (Izquierda) debe existir en Markings_Panel");
            Assert.AreEqual(-0.08f, tick2.localPosition.z, 1e-4f, "Tick_2 debe estar en Z = -0.08f (Izquierda)");
            Assert.IsNull(tick2.GetComponent<Collider>(), "Tick_2 no debe tener Collider");

            var tick4 = markingsPanel.Find("Tick_4");
            Assert.IsNotNull(tick4, "Tick_4 (Detras) debe existir en Markings_Panel");
            Assert.AreEqual(-0.16f, tick4.localPosition.z, 1e-4f, "Tick_4 debe estar en Z = -0.16f (Detras)");
            Assert.IsNull(tick4.GetComponent<Collider>(), "Tick_4 no debe tener Collider");
        }
        finally
        {
            if (console != null) Object.DestroyImmediate(console);
        }
    }

    /// <summary>
    /// Verifica que Moving_Direction_Lever contenga el objeto Position_Pointer orientado hacia
    /// el panel de marcas y sin colisionador físico.
    /// </summary>
    [Test]
    public void BuildDirectionLeverHierarchy_CreatesPositionPointerOnMovingLever()
    {
        GameObject console = null;
        try
        {
            console = DirectionLeverBuilder.BuildDirectionLeverHierarchy();
            var movingLever = console.transform.Find("Moving_Direction_Lever");
            Assert.IsNotNull(movingLever, "Moving_Direction_Lever debe existir");

            var pointer = movingLever.Find(DirectionLeverBuilder.PositionPointerName);
            Assert.IsNotNull(pointer, "Moving_Direction_Lever debe poseer Position_Pointer");
            Assert.IsNull(pointer.GetComponent<Collider>(), "Position_Pointer no debe poseer Collider");

            var rend = pointer.GetComponent<Renderer>();
            Assert.IsNotNull(rend, "Position_Pointer debe tener Renderer");
            Assert.IsNotNull(rend.sharedMaterial, "Position_Pointer debe tener sharedMaterial");

            var markingsPanel = console.transform.Find(DirectionLeverBuilder.MarkingsPanelName);
            Assert.IsNotNull(markingsPanel, "Markings_Panel debe existir");
            Assert.AreEqual(Mathf.Sign(markingsPanel.localPosition.x), Mathf.Sign(pointer.localPosition.x),
                "Position_Pointer debe estar orientado lateralmente hacia Markings_Panel");
        }
        finally
        {
            if (console != null) Object.DestroyImmediate(console);
        }
    }

    /// <summary>
    /// Verifica que SetupVehicleRootInScene asigne el PhysicsMaterial PM_Rover_Vehicle
    /// al BoxCollider del GameObject raíz Rover_Vehicle.
    /// </summary>
    [Test]
    public void SetupVehicleRootInScene_AssignsPhysicMaterialToBoxCollider()
    {
        GameObject vehicle = null;
        try
        {
            vehicle = DirectionLeverBuilder.SetupVehicleRootInScene();
            var col = vehicle.GetComponent<BoxCollider>();
            Assert.IsNotNull(col, "Rover_Vehicle debe poseer BoxCollider");
            Assert.IsNotNull(col.sharedMaterial, "BoxCollider debe tener sharedMaterial asignado");
            Assert.AreEqual("PM_Rover_Vehicle", col.sharedMaterial.name, "El material físico asignado debe llamarse PM_Rover_Vehicle");
        }
        finally
        {
            var terrain = GameObject.Find("Ground_Terrain");
            if (terrain != null) Object.DestroyImmediate(terrain);
            if (vehicle != null) Object.DestroyImmediate(vehicle);
        }
    }

    [Test]
    public void CreateOrGetGroundTerrainCreatesSolidGroundWithTopAtZero()
    {
        GameObject terrain = null;
        try
        {
            terrain = DirectionLeverBuilder.CreateOrGetGroundTerrain();
            Assert.IsNotNull(terrain, "Ground_Terrain must be created");
            Assert.AreEqual("Ground_Terrain", terrain.name);

            var col = terrain.GetComponent<BoxCollider>();
            Assert.IsNotNull(col, "Ground_Terrain must have BoxCollider");
            Assert.IsFalse(col.isTrigger, "Collider must be solid");

            Assert.GreaterOrEqual(terrain.transform.localScale.x, 300f);
            Assert.GreaterOrEqual(terrain.transform.localScale.z, 300f);

            float topY = terrain.transform.position.y + (terrain.transform.localScale.y * 0.5f);
            Assert.AreEqual(0f, topY, 1e-4f, "Top surface of Ground_Terrain must be at Y = 0");
        }
        finally
        {
            if (terrain != null) Object.DestroyImmediate(terrain);
        }
    }

    /// <summary>
    /// Verifica que CreateOrGetGroundTerrain configure el material con la textura de cuadrícula
    /// repetida (tiling) para permitir visualizar el desplazamiento del jugador y vehículo.
    /// </summary>
    [Test]
    public void CreateOrGetGroundTerrain_AssignsGridTextureWithTiling()
    {
        GameObject terrain = null;
        try
        {
            terrain = DirectionLeverBuilder.CreateOrGetGroundTerrain();
            var rend = terrain.GetComponent<Renderer>();
            Assert.IsNotNull(rend, "Ground_Terrain debe tener un componente Renderer");
            Assert.IsNotNull(rend.sharedMaterial, "Ground_Terrain debe tener un sharedMaterial asignado");

            Material mat = rend.sharedMaterial;
            Texture mainTex = mat.mainTexture != null ? mat.mainTexture : mat.GetTexture("_BaseMap");
            Assert.IsNotNull(mainTex, "El material de Ground_Terrain debe tener la textura de cuadrícula asignada");
            Assert.AreEqual("T_Ground_Grid", mainTex.name);

            Vector2 scale = mat.mainTextureScale;
            Assert.GreaterOrEqual(scale.x, 100f, "La textura de cuadrícula debe repetirse en X a lo largo del terreno");
            Assert.GreaterOrEqual(scale.y, 100f, "La textura de cuadrícula debe repetirse en Y a lo largo del terreno");
        }
        finally
        {
            if (terrain != null) Object.DestroyImmediate(terrain);
        }
    }
}
