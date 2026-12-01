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
            Assert.AreEqual(new Vector2(0f, 0.08f), snapper.PlanarNotchOffsets[3]);
            Assert.AreEqual(new Vector2(0f, -0.08f), snapper.PlanarNotchOffsets[4]);

            Assert.IsNotNull(movingLever.Find(DirectionLeverBuilder.JoystickGripName) ?? movingLever.Find("Lever_Grip"),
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
            // La caja abarca la cabina: si es más pequeña, al chocar la cabina se ve dentro del obstáculo.
            Assert.AreEqual(new Vector3(3.68f, 2.0f, 4.28f), col.size);
            Assert.IsTrue(col.size.x >= CabinInteriorInfo.HalfWidth * 2f, "La cabina no puede sobresalir de lado");
            Assert.IsTrue(col.size.z >= CabinInteriorInfo.FrontZ * 2f, "La cabina no puede sobresalir de frente");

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
            Assert.AreEqual(345f, dirConsole.localEulerAngles.x, 0.1f, "DirectionLeverConsole debe tener rotación local de -15 grados en X (inclinada hacia el conductor)");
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
    /// Verifica que BuildDirectionLeverHierarchy cree el fuelle de goma escalonado (Bellows_Boot)
    /// con múltiples pliegues/anillos concéntricos apilados con material M_Lever_Boot y sin colisionadores.
    /// </summary>
    [Test]
    public void BuildDirectionLeverHierarchy_CreatesBellowsBootWithCorrugatedRings()
    {
        GameObject console = null;
        try
        {
            console = DirectionLeverBuilder.BuildDirectionLeverHierarchy();
            Assert.IsNotNull(console, "La consola no debe ser nula");

            var bellows = console.transform.Find(DirectionLeverBuilder.BellowsBootName);
            Assert.IsNotNull(bellows, "DirectionLeverConsole debe contener el fuelle de goma Bellows_Boot");
            Assert.GreaterOrEqual(bellows.childCount, 4, "Bellows_Boot debe tener al menos 4 anillos concéntricos escalonados");

            for (int i = 0; i < bellows.childCount; i++)
            {
                Transform ring = bellows.GetChild(i);
                Assert.IsNull(ring.GetComponent<Collider>(), $"El anillo '{ring.name}' de Bellows_Boot no debe tener Collider");

                var rend = ring.GetComponent<Renderer>();
                Assert.IsNotNull(rend, $"El anillo '{ring.name}' debe tener componente Renderer");
                Assert.IsNotNull(rend.sharedMaterial, $"El anillo '{ring.name}' debe tener material asignado");
                Assert.AreEqual("M_Lever_Boot", rend.sharedMaterial.name, $"El anillo '{ring.name}' debe tener material M_Lever_Boot");
            }
        }
        finally
        {
            if (console != null) Object.DestroyImmediate(console);
        }
    }

    /// <summary>
    /// Verifica que Moving_Direction_Lever contenga el joystick ergonómico industrial completo:
    /// Boot_Neck, Joystick_Shaft (y alias Lever_Shaft), Joystick_Grip (y alias Lever_Grip),
    /// Joystick_Trigger frontal, Joystick_Head y botones concéntricos Button_Accent y Button_Core,
    /// con materiales correctos y sin colisionadores parásitos.
    /// </summary>
    [Test]
    public void BuildDirectionLeverHierarchy_CreatesErgonomicHandleWithButton()
    {
        GameObject console = null;
        try
        {
            console = DirectionLeverBuilder.BuildDirectionLeverHierarchy();
            var movingLever = console.transform.Find("Moving_Direction_Lever");
            Assert.IsNotNull(movingLever, "Moving_Direction_Lever debe existir");

            // 1. Boot_Neck
            var bootNeck = movingLever.Find(DirectionLeverBuilder.BootNeckName);
            Assert.IsNotNull(bootNeck, "Moving_Direction_Lever debe contener Boot_Neck");
            Assert.IsNull(bootNeck.GetComponent<Collider>(), "Boot_Neck no debe poseer Collider");
            var neckRend = bootNeck.GetComponent<Renderer>();
            Assert.IsNotNull(neckRend, "Boot_Neck debe tener Renderer");
            Assert.AreEqual("M_Lever_Boot", neckRend.sharedMaterial.name, "Boot_Neck debe usar material M_Lever_Boot");

            // 2. Joystick_Shaft y alias Lever_Shaft
            var shaft = movingLever.Find(DirectionLeverBuilder.JoystickShaftName);
            Assert.IsNotNull(shaft, "Moving_Direction_Lever debe contener Joystick_Shaft");
            Assert.IsNull(shaft.GetComponent<Collider>(), "Joystick_Shaft no debe poseer Collider");
            var shaftRend = shaft.GetComponent<Renderer>();
            Assert.IsNotNull(shaftRend, "Joystick_Shaft debe tener Renderer");
            Assert.AreEqual("M_Lever_Handle", shaftRend.sharedMaterial.name, "Joystick_Shaft debe usar material M_Lever_Handle");
            var legacyShaft = movingLever.Find("Lever_Shaft");
            Assert.IsNotNull(legacyShaft, "Debe existir el alias Lever_Shaft para retrocompatibilidad");

            // 3. Joystick_Grip y alias Lever_Grip
            var grip = movingLever.Find(DirectionLeverBuilder.JoystickGripName);
            Assert.IsNotNull(grip, "Moving_Direction_Lever debe contener Joystick_Grip");
            Assert.IsNull(grip.GetComponent<Collider>(), "Joystick_Grip no debe poseer Collider");
            var gripRend = grip.GetComponent<Renderer>();
            Assert.IsNotNull(gripRend, "Joystick_Grip debe tener Renderer");
            Assert.AreEqual("M_Lever_Housing", gripRend.sharedMaterial.name, "Joystick_Grip debe usar material M_Lever_Housing");
            var legacyGrip = movingLever.Find("Lever_Grip");
            Assert.IsNotNull(legacyGrip, "Debe existir el alias Lever_Grip para retrocompatibilidad");

            // 4. Joystick_Trigger
            var trigger = movingLever.Find(DirectionLeverBuilder.JoystickTriggerName);
            Assert.IsNotNull(trigger, "Moving_Direction_Lever debe contener Joystick_Trigger");
            Assert.IsNull(trigger.GetComponent<Collider>(), "Joystick_Trigger no debe poseer Collider");
            var triggerRend = trigger.GetComponent<Renderer>();
            Assert.IsNotNull(triggerRend, "Joystick_Trigger debe tener Renderer");
            Assert.AreEqual("M_Lever_YellowBadge", triggerRend.sharedMaterial.name, "Joystick_Trigger debe usar material M_Lever_YellowBadge");

            // 5. Joystick_Head
            var head = movingLever.Find(DirectionLeverBuilder.JoystickHeadName);
            Assert.IsNotNull(head, "Moving_Direction_Lever debe contener Joystick_Head");
            Assert.IsNull(head.GetComponent<Collider>(), "Joystick_Head no debe poseer Collider");
            var headRend = head.GetComponent<Renderer>();
            Assert.IsNotNull(headRend, "Joystick_Head debe tener Renderer");
            Assert.AreEqual("M_Lever_Housing", headRend.sharedMaterial.name, "Joystick_Head debe usar material M_Lever_Housing");

            // 6. Button_Accent y Button_Core
            var buttonAccent = movingLever.Find(DirectionLeverBuilder.ButtonAccentName);
            Assert.IsNotNull(buttonAccent, "Moving_Direction_Lever debe contener Button_Accent");
            Assert.IsNull(buttonAccent.GetComponent<Collider>(), "Button_Accent no debe poseer Collider");
            var btnRend = buttonAccent.GetComponent<Renderer>();
            Assert.IsNotNull(btnRend, "Button_Accent debe tener componente Renderer");
            Assert.AreEqual("M_Lever_Bezel", btnRend.sharedMaterial.name, "Button_Accent debe usar material M_Lever_Bezel");

            var buttonCore = movingLever.Find(DirectionLeverBuilder.ButtonCoreName);
            Assert.IsNotNull(buttonCore, "Moving_Direction_Lever debe contener Button_Core");
            Assert.IsNull(buttonCore.GetComponent<Collider>(), "Button_Core no debe poseer Collider");
            var coreRend = buttonCore.GetComponent<Renderer>();
            Assert.IsNotNull(coreRend, "Button_Core debe tener componente Renderer");
            Assert.AreEqual("M_Lever_Housing", coreRend.sharedMaterial.name, "Button_Core debe usar material M_Lever_Housing");
        }
        finally
        {
            if (console != null) Object.DestroyImmediate(console);
        }
    }

    /// <summary>
    /// Verifica que todas las partes geométricas de Moving_Direction_Lever tengan solapamiento
    /// físico positivo continuo sin espacios vacíos ni piezas flotando en el aire.
    /// </summary>
    [Test]
    public void BuildDirectionLeverHierarchy_PartsHaveContinuousPhysicalOverlapWithoutAirGaps()
    {
        GameObject console = null;
        try
        {
            console = DirectionLeverBuilder.BuildDirectionLeverHierarchy();
            var movingLever = console.transform.Find("Moving_Direction_Lever");
            Assert.IsNotNull(movingLever, "Moving_Direction_Lever debe existir");

            var bootNeck = movingLever.Find(DirectionLeverBuilder.BootNeckName);
            var shaft = movingLever.Find(DirectionLeverBuilder.JoystickShaftName);
            var grip = movingLever.Find(DirectionLeverBuilder.JoystickGripName);
            var trigger = movingLever.Find(DirectionLeverBuilder.JoystickTriggerName);
            var head = movingLever.Find(DirectionLeverBuilder.JoystickHeadName);
            var buttonAccent = movingLever.Find(DirectionLeverBuilder.ButtonAccentName);
            var buttonCore = movingLever.Find(DirectionLeverBuilder.ButtonCoreName);

            // Continuidad y solapamiento vertical entre piezas consecutivas:
            float bootNeckTop = bootNeck.localPosition.y + bootNeck.localScale.y;
            float shaftBottom = shaft.localPosition.y - shaft.localScale.y;
            Assert.Greater(bootNeckTop, shaftBottom, "Boot_Neck debe solapar positivamente con Joystick_Shaft (sin holgura)");

            float shaftTop = shaft.localPosition.y + shaft.localScale.y;
            float gripBottom = grip.localPosition.y - grip.localScale.y;
            Assert.Greater(shaftTop, gripBottom, "Joystick_Shaft debe solapar positivamente con Joystick_Grip");

            float gripTop = grip.localPosition.y + grip.localScale.y;
            float headBottom = head.localPosition.y - head.localScale.y;
            Assert.Greater(gripTop, headBottom, "Joystick_Grip debe solapar positivamente con Joystick_Head");

            float headTop = head.localPosition.y + head.localScale.y;
            float accentBottom = buttonAccent.localPosition.y - buttonAccent.localScale.y;
            Assert.Greater(headTop, accentBottom, "Joystick_Head debe solapar positivamente con Button_Accent");

            // Concentricidad del botón superior:
            Assert.AreEqual(buttonAccent.localPosition.x, buttonCore.localPosition.x, 1e-4f, "Button_Core debe estar centrado en X con Button_Accent");
            Assert.AreEqual(buttonAccent.localPosition.z, buttonCore.localPosition.z, 1e-4f, "Button_Core debe estar centrado en Z con Button_Accent");
            Assert.GreaterOrEqual(buttonCore.localPosition.y, buttonAccent.localPosition.y, "Button_Core debe proyectarse ligeramente sobre Button_Accent");

            // Ubicación del gatillo frontal amarillo dentro del perfil del mango:
            Assert.Less(trigger.localPosition.z, grip.localPosition.z, "Joystick_Trigger debe mirar al conductor (-Z) desde Joystick_Grip (S4-04: mango girado 180°).");
            Assert.GreaterOrEqual(trigger.localPosition.y, gripBottom, "Joystick_Trigger debe coincidir en altura con Joystick_Grip");
            Assert.LessOrEqual(trigger.localPosition.y, gripTop, "Joystick_Trigger no debe exceder la altura de Joystick_Grip");

            // Intersección geométrica 3D directa entre centros contiguos:
            float distNeckShaft = Vector3.Distance(bootNeck.localPosition, shaft.localPosition);
            Assert.Less(distNeckShaft, bootNeck.localScale.y + shaft.localScale.y, "Boot_Neck y Shaft deben intersectarse físicamente en 3D");

            float distShaftGrip = Vector3.Distance(shaft.localPosition, grip.localPosition);
            Assert.Less(distShaftGrip, shaft.localScale.y + grip.localScale.y, "Shaft y Grip deben intersectarse físicamente en 3D");

            float distGripHead = Vector3.Distance(grip.localPosition, head.localPosition);
            Assert.Less(distGripHead, grip.localScale.y + head.localScale.y, "Grip y Head deben intersectarse físicamente en 3D");

            float distHeadAccent = Vector3.Distance(head.localPosition, buttonAccent.localPosition);
            Assert.Less(distHeadAccent, head.localScale.y + buttonAccent.localScale.y, "Head y Button_Accent deben intersectarse físicamente en 3D");
        }
        finally
        {
            if (console != null) Object.DestroyImmediate(console);
        }
    }

    /// <summary>
    /// Verifica que DirectionLeverConsole contenga los 4 badges cardinales amarillos con flechas
    /// en las 4 direcciones correspondientes (3 Frente en +Z, 4 Detras en -Z, 1 Derecha en +X, 2 Izquierda en -X).
    /// </summary>
    [Test]
    public void BuildDirectionLeverHierarchy_CreatesFourCardinalBadgesWithArrows()
    {
        GameObject console = null;
        try
        {
            console = DirectionLeverBuilder.BuildDirectionLeverHierarchy();
            Assert.IsNotNull(console, "La consola no debe ser nula");

            var badgeFront = console.transform.Find(DirectionLeverBuilder.BadgeFrontName);
            Assert.IsNotNull(badgeFront, "Badge_3_Frente debe existir en DirectionLeverConsole");
            Assert.Greater(badgeFront.localPosition.z, 0.05f, "Badge_3_Frente debe situarse en +Z");
            Assert.IsNull(badgeFront.GetComponent<Collider>(), "Badge_3_Frente no debe poseer Collider");

            var badgeBack = console.transform.Find(DirectionLeverBuilder.BadgeBackName);
            Assert.IsNotNull(badgeBack, "Badge_4_Detras debe existir en DirectionLeverConsole");
            Assert.Less(badgeBack.localPosition.z, -0.05f, "Badge_4_Detras debe situarse en -Z");
            Assert.IsNull(badgeBack.GetComponent<Collider>(), "Badge_4_Detras no debe poseer Collider");

            var badgeRight = console.transform.Find(DirectionLeverBuilder.BadgeRightName);
            Assert.IsNotNull(badgeRight, "Badge_1_Derecha debe existir en DirectionLeverConsole");
            Assert.Greater(badgeRight.localPosition.x, 0.05f, "Badge_1_Derecha debe situarse en +X");
            Assert.IsNull(badgeRight.GetComponent<Collider>(), "Badge_1_Derecha no debe poseer Collider");

            var badgeLeft = console.transform.Find(DirectionLeverBuilder.BadgeLeftName);
            Assert.IsNotNull(badgeLeft, "Badge_2_Izquierda debe existir en DirectionLeverConsole");
            Assert.Less(badgeLeft.localPosition.x, -0.05f, "Badge_2_Izquierda debe situarse en -X");
            Assert.IsNull(badgeLeft.GetComponent<Collider>(), "Badge_2_Izquierda no debe poseer Collider");

            Transform[] badges = { badgeFront, badgeBack, badgeRight, badgeLeft };
            foreach (var b in badges)
            {
                var rend = b.GetComponent<Renderer>();
                Assert.IsNotNull(rend, $"Badge '{b.name}' debe poseer un Renderer");
                Assert.IsNotNull(rend.sharedMaterial, $"Badge '{b.name}' debe poseer un sharedMaterial");
                Assert.AreEqual("M_Lever_YellowBadge", rend.sharedMaterial.name, $"Badge '{b.name}' debe usar M_Lever_YellowBadge");

                // Verificar que tenga flecha direccional decorativa
                var arrow = b.Find("Arrow");
                Assert.IsNotNull(arrow, $"Badge '{b.name}' debe poseer flecha direccional");
                Assert.IsNull(arrow.GetComponent<Collider>(), $"La flecha de '{b.name}' no debe tener Collider");
            }
        }
        finally
        {
            if (console != null) Object.DestroyImmediate(console);
        }
    }

    /// <summary>
    /// Verifica que el BoxCollider de interacción de Moving_Direction_Lever esté centrado y dimensionado
    /// para abarcar ergonómicamente el cabezal del joystick y permitir clic y arrastre fluido.
    /// </summary>
    [Test]
    public void BuildDirectionLeverHierarchy_OptimizesInteractionBoxCollider()
    {
        GameObject console = null;
        try
        {
            console = DirectionLeverBuilder.BuildDirectionLeverHierarchy();
            var movingLever = console.transform.Find("Moving_Direction_Lever");
            var col = movingLever.GetComponent<BoxCollider>();

            Assert.IsNotNull(col, "Moving_Direction_Lever debe tener BoxCollider de interacción");
            Assert.GreaterOrEqual(col.center.y, 0.10f, "El centro del BoxCollider debe estar elevado hacia el cabezal del joystick");
            Assert.GreaterOrEqual(col.size.y, 0.15f, "La altura del BoxCollider debe abarcar empuñadura y cabezal");
            Assert.GreaterOrEqual(col.size.x, 0.10f, "El ancho X del BoxCollider debe permitir selección fluida");
            Assert.GreaterOrEqual(col.size.z, 0.10f, "La profundidad Z del BoxCollider debe permitir selección fluida");
        }
        finally
        {
            if (console != null) Object.DestroyImmediate(console);
        }
    }

    /// <summary>
    /// Verifica que BuildDirectionLeverPrefab genere y guarde el asset DirectionLeverConsole.prefab
    /// conteniendo el fuelle, la palanca móvil y los 4 badges cardinales.
    /// </summary>
    [Test]
    public void BuildDirectionLeverPrefab_GeneratesAndSavesPrefab()
    {
        GameObject prefab = DirectionLeverBuilder.BuildDirectionLeverPrefab();
        Assert.IsNotNull(prefab, "BuildDirectionLeverPrefab debe retornar el prefab generado");

        GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/DirectionLeverConsole.prefab");
        Assert.IsNotNull(loaded, "El prefab debe existir en Assets/Prefabs/DirectionLeverConsole.prefab");
        Assert.IsNotNull(loaded.transform.Find(DirectionLeverBuilder.BellowsBootName), "El prefab guardado debe contener Bellows_Boot");
        var movingLever = loaded.transform.Find("Moving_Direction_Lever");
        Assert.IsNotNull(movingLever, "El prefab guardado debe contener Moving_Direction_Lever");
        Assert.IsNotNull(movingLever.Find(DirectionLeverBuilder.BootNeckName), "Moving_Direction_Lever debe contener Boot_Neck");
        Assert.IsNotNull(movingLever.Find(DirectionLeverBuilder.JoystickShaftName), "Moving_Direction_Lever debe contener Joystick_Shaft");
        Assert.IsNotNull(movingLever.Find(DirectionLeverBuilder.JoystickGripName), "Moving_Direction_Lever debe contener Joystick_Grip");
        Assert.IsNotNull(movingLever.Find(DirectionLeverBuilder.JoystickTriggerName), "Moving_Direction_Lever debe contener Joystick_Trigger");
        Assert.IsNotNull(movingLever.Find(DirectionLeverBuilder.JoystickHeadName), "Moving_Direction_Lever debe contener Joystick_Head");
        Assert.IsNotNull(movingLever.Find(DirectionLeverBuilder.ButtonAccentName), "Moving_Direction_Lever debe contener Button_Accent");
        Assert.IsNotNull(movingLever.Find(DirectionLeverBuilder.ButtonCoreName), "Moving_Direction_Lever debe contener Button_Core");
        Assert.IsNotNull(loaded.transform.Find(DirectionLeverBuilder.BadgeFrontName), "El prefab guardado debe contener Badge_3_Frente");
        Assert.IsNotNull(loaded.transform.Find(DirectionLeverBuilder.BadgeBackName), "El prefab guardado debe contener Badge_4_Detras");
        Assert.IsNotNull(loaded.transform.Find(DirectionLeverBuilder.BadgeRightName), "El prefab guardado debe contener Badge_1_Derecha");
        Assert.IsNotNull(loaded.transform.Find(DirectionLeverBuilder.BadgeLeftName), "El prefab guardado debe contener Badge_2_Izquierda");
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

    /// <summary>
    /// Verifica que SynchronizeSampleScene respete las guardas de seguridad y no arroje excepciones
    /// de tipo InvalidOperationException durante Play Mode o en el ciclo de vida del editor.
    /// </summary>
    [Test]
    public void SynchronizeSampleScene_WhenInPlayMode_DoesNotThrowException()
    {
        Assert.DoesNotThrow(() =>
        {
            DirectionLeverBuilder.SynchronizeSampleScene();
        }, "SynchronizeSampleScene no debe arrojar excepciones de operación inválida de escena.");
    }
}
