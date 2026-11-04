using NUnit.Framework;
using UnityEngine;
using UnityEditor;

/// <summary>
/// Pruebas unitarias para el controlador físico de locomoción VehicleMovementController (S2-02).
/// Valida los 6 Escenarios de Aceptación, el modelo cinemático-dinámico, escalado de marchas 1, 2 y 3,
/// amortiguación lateral de tanque, preservación de gravedad vertical y enlace reactivo de palancas de mando.
/// </summary>
public class VehicleMovementControllerTests
{
    private GameObject roverGO;
    private Rigidbody rb;
    private VehicleMovementController controller;
    private VehicleMovementSettings settings;
    private SimulationMode prevSimulationMode;

    [SetUp]
    public void SetUp()
    {
        prevSimulationMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;

        roverGO = new GameObject("Rover_TestRoot");
        rb = roverGO.AddComponent<Rigidbody>();
        controller = roverGO.AddComponent<VehicleMovementController>();
        settings = ScriptableObject.CreateInstance<VehicleMovementSettings>();
        controller.Settings = settings;
        controller.EnforceRigidbodySetup();
        rb.useGravity = false;
    }

    [TearDown]
    public void TearDown()
    {
        Physics.simulationMode = prevSimulationMode;

        if (settings != null) Object.DestroyImmediate(settings);
        if (roverGO != null) Object.DestroyImmediate(roverGO);
    }

    #region 6 Escenarios de Aceptación (S2-02)

    /// <summary>
    /// Escenario 1 (Avance): Dado que la palanca de aceleración está en Marcha 2,
    /// cuando la palanca de dirección se coloca en la posición Frente (3),
    /// entonces el vehículo debe desplazarse continuamente hacia adelante utilizando
    /// su eje local Z positivo (+Z a ~5.0 m/s). No debe girar ni hacer strafe lateral.
    /// </summary>
    [Test]
    public void Scenario1_Avance_MarchaDosAndFrente_MovesContinuouslyForwardPositiveZ()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;
        Vector3 initialPos = roverGO.transform.position;

        // Simular aceleración progresiva hasta alcanzar régimen estacionario (50 pasos de 0.02s = 1.0s)
        for (int i = 0; i < 50; i++)
        {
            controller.ApplyMovementStep(0.02f);
            Physics.Simulate(0.02f);
        }

        // Velocidad lineal estacionaria en +Z debe alcanzar ~5.0 m/s
        Assert.AreEqual(5.0f, rb.linearVelocity.z, 0.01f, "Marcha 2 + Frente debe alcanzar ~5.0 m/s en +Z");
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "No debe haber strafe lateral en X");
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "No debe girar sobre el eje Y");

        // Desplazamiento continuo hacia adelante en +Z
        Assert.Greater(roverGO.transform.position.z, initialPos.z + 1.0f, "El vehículo debe desplazarse continuamente hacia adelante en +Z");
        Assert.AreEqual(initialPos.x, roverGO.transform.position.x, 1e-4f, "No debe haber desviación lateral en posición X");
    }

    /// <summary>
    /// Escenario 2 (Giro Derecha): Dado que la palanca de aceleración está en Marcha 2,
    /// cuando la palanca de dirección se coloca en la posición Derecha (1),
    /// entonces el vehículo debe rotar continuamente sobre su eje Y hacia la derecha
    /// (+45°/s) sin avanzar, sin retroceder y sin strafe lateral.
    /// </summary>
    [Test]
    public void Scenario2_GiroDerecha_MarchaDosAndDerecha_RotatesRightOnYWithoutLinearMovement()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Derecha;
        Vector3 initialPos = roverGO.transform.position;

        // Simular hasta régimen estacionario
        for (int i = 0; i < 50; i++)
        {
            controller.ApplyMovementStep(0.02f);
            Physics.Simulate(0.02f);
        }

        // Rotación continua a +45°/s (en radianes/s)
        float expectedAngularRad = 45.0f * Mathf.Deg2Rad;
        Assert.AreEqual(expectedAngularRad, rb.angularVelocity.y, 0.01f, "Marcha 2 + Derecha debe rotar a +45°/s en Y");
        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f, "No debe avanzar ni retroceder linealmente en Z");
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "No debe haber strafe lateral en X");

        // La posición lineal debe permanecer fija
        Assert.AreEqual(initialPos.x, roverGO.transform.position.x, 1e-4f, "La posición X debe permanecer invariable");
        Assert.AreEqual(initialPos.z, roverGO.transform.position.z, 1e-4f, "La posición Z debe permanecer invariable");
        Assert.Greater(roverGO.transform.eulerAngles.y, 0f, "La orientación Y debe haber rotado en sentido horario");
    }

    /// <summary>
    /// Escenario 3 (Giro Izquierda): Dado que la palanca de aceleración está en Marcha 2,
    /// cuando la palanca de dirección se coloca en la posición Izquierda (2),
    /// entonces el vehículo debe rotar continuamente sobre su eje Y hacia la izquierda
    /// (-45°/s) sin avanzar, sin retroceder y sin strafe lateral.
    /// </summary>
    [Test]
    public void Scenario3_GiroIzquierda_MarchaDosAndIzquierda_RotatesLeftOnYWithoutLinearMovement()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Izquierda;
        Vector3 initialPos = roverGO.transform.position;

        // Simular hasta régimen estacionario
        for (int i = 0; i < 50; i++)
        {
            controller.ApplyMovementStep(0.02f);
            Physics.Simulate(0.02f);
        }

        // Rotación continua a -45°/s (en radianes/s)
        float expectedAngularRad = -45.0f * Mathf.Deg2Rad;
        Assert.AreEqual(expectedAngularRad, rb.angularVelocity.y, 0.01f, "Marcha 2 + Izquierda debe rotar a -45°/s en Y");
        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f, "No debe avanzar ni retroceder linealmente en Z");
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "No debe haber strafe lateral en X");

        // La posición lineal debe permanecer fija
        Assert.AreEqual(initialPos.x, roverGO.transform.position.x, 1e-4f, "La posición X debe permanecer invariable");
        Assert.AreEqual(initialPos.z, roverGO.transform.position.z, 1e-4f, "La posición Z debe permanecer invariable");
    }

    /// <summary>
    /// Escenario 4 (Detrás sin efecto): Dado que la palanca de aceleración está en Marcha 2,
    /// cuando la palanca de dirección se coloca en la posición Detrás (4),
    /// entonces el vehículo no debe moverse. El retroceso solo aplica con marcha R.
    /// </summary>
    [Test]
    public void Scenario4_Detras_MarchaDos_RemainsImmobile()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Detras;
        Vector3 initialPos = roverGO.transform.position;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        for (int i = 0; i < 50; i++)
        {
            controller.ApplyMovementStep(0.02f);
            Physics.Simulate(0.02f);
        }

        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f, "Marcha 2 + Detrás no debe aplicar velocidad lineal");
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "No debe haber strafe lateral en X");
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "No debe girar sobre el eje Y");
        Assert.AreEqual(initialPos.z, roverGO.transform.position.z, 1e-4f, "La posición Z debe permanecer invariable");
        Assert.AreEqual(initialPos.x, roverGO.transform.position.x, 1e-4f, "No debe haber desviación lateral en posición X");
    }

    /// <summary>
    /// Escenario 5 (Neutral): Dado que la palanca de aceleración está en N,
    /// cuando el jugador mueve la palanca de dirección a cualquier posición (1, 2, 3, 4, 0),
    /// entonces el vehículo debe permanecer completamente inmóvil
    /// (velocidad lineal = 0, velocidad angular = 0).
    /// </summary>
    [Test]
    public void Scenario5_Neutral_MarchaNAndAnyDirection_RemainsCompletelyImmobile()
    {
        controller.CurrentMarcha = Marcha.N;

        DireccionPalanca[] todasLasDirecciones = new[]
        {
            DireccionPalanca.Ninguna,
            DireccionPalanca.Derecha,
            DireccionPalanca.Izquierda,
            DireccionPalanca.Frente,
            DireccionPalanca.Detras
        };

        foreach (var dir in todasLasDirecciones)
        {
            controller.CurrentDirection = dir;

            // Inyectar velocidades residuales previas para verificar que N las cancela completamente
            rb.linearVelocity = new Vector3(3.0f, 0f, 4.0f);
            rb.angularVelocity = new Vector3(0f, 2.0f, 0f);

            controller.ApplyMovementStep(0.02f);
            Physics.Simulate(0.02f);

            Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, $"En N con dirección {dir}, velocidad lineal X debe ser 0");
            Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f, $"En N con dirección {dir}, velocidad lineal Z debe ser 0");
            Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, $"En N con dirección {dir}, velocidad angular Y debe ser 0");
            Assert.AreEqual(0f, rb.angularVelocity.sqrMagnitude, 1e-4f, $"En N con dirección {dir}, velocidad angular total debe ser 0");
        }
    }

    /// <summary>
    /// Escenario 6 (Marcha Reversa): Dado que el jugador activa la marcha R,
    /// cuando la palanca entra en dicha posición, entonces el vehículo debe comenzar
    /// a retroceder inmediatamente en -Z (~-3.0 m/s), y la palanca de dirección
    /// debe quedar ignorada hasta abandonar la marcha R.
    /// </summary>
    [Test]
    public void Scenario6_MarchaReversa_IgnoresDirectionLeverAndImmediatelyMovesNegativeZ()
    {
        controller.CurrentMarcha = Marcha.Reversa;

        DireccionPalanca[] todasLasDirecciones = new[]
        {
            DireccionPalanca.Frente,
            DireccionPalanca.Detras,
            DireccionPalanca.Derecha,
            DireccionPalanca.Izquierda,
            DireccionPalanca.Ninguna
        };

        foreach (var dir in todasLasDirecciones)
        {
            controller.CurrentDirection = dir;

            // 1. Verificar inicio inmediato desde reposo
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            controller.ApplyMovementStep(0.02f);
            Physics.Simulate(0.02f);

            Assert.Less(rb.linearVelocity.z, 0f, $"En Reversa con dirección {dir}, debe comenzar a retroceder inmediatamente en -Z en el primer paso");
            Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, $"En Reversa con dirección {dir}, no debe haber strafe lateral");
            Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, $"En Reversa con dirección {dir}, la palanca de dirección debe ser ignorada (sin rotación Y)");

            // 2. Simular hasta régimen estacionario
            for (int i = 0; i < 40; i++)
            {
                controller.ApplyMovementStep(0.02f);
                Physics.Simulate(0.02f);
            }

            Assert.AreEqual(-3.0f, rb.linearVelocity.z, 0.01f, $"En Reversa con dirección {dir}, debe converger a ~-3.0 m/s (-5.0 * 0.60)");
            Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f);
            Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f);
        }

        // 3. Verificar que si el vehículo tenía velocidad de avance residual previa (+4 m/s),
        // entrar a Marcha Reversa suprime de inmediato el avance y comienza a retroceder en el primer paso
        rb.linearVelocity = new Vector3(0f, 0f, 4.0f);
        controller.CurrentDirection = DireccionPalanca.Frente;

        controller.ApplyMovementStep(0.02f);

        Assert.Less(rb.linearVelocity.z, 0f, "Marcha Reversa debe reemplazar de inmediato la velocidad de avance residual y comenzar a retroceder");
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f);
    }

    #endregion

    #region Pruebas Adicionales: Escalado de Marchas 1, 2 y 3

    [Test]
    public void SpeedScaling_Marchas123_ScalesLinearSpeedCorrectly()
    {
        // Base Speed = 5.0 m/s
        // Marcha 1 = 60%  -> 3.0 m/s (Frente), 0 m/s (Detrás)
        // Marcha 2 = 100% -> 5.0 m/s (Frente), 0 m/s (Detrás)
        // Marcha 3 = 195% -> 9.75 m/s (Frente), 0 m/s (Detrás)

        Assert.AreEqual(3.0f, settings.CalculateTargetLinearSpeed(Marcha.Uno, DireccionPalanca.Frente), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.Uno, DireccionPalanca.Detras), 1e-4f);

        Assert.AreEqual(5.0f, settings.CalculateTargetLinearSpeed(Marcha.Dos, DireccionPalanca.Frente), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.Dos, DireccionPalanca.Detras), 1e-4f);

        Assert.AreEqual(9.75f, settings.CalculateTargetLinearSpeed(Marcha.Tres, DireccionPalanca.Frente), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.Tres, DireccionPalanca.Detras), 1e-4f);

        // Validar convergencia física en el controlador para cada marcha
        (Marcha marcha, float expectedSpeed)[] testCases = new[]
        {
            (Marcha.Uno, 3.0f),
            (Marcha.Dos, 5.0f),
            (Marcha.Tres, 9.75f)
        };

        foreach (var (marcha, expectedSpeed) in testCases)
        {
            controller.CurrentMarcha = marcha;
            controller.CurrentDirection = DireccionPalanca.Frente;
            rb.linearVelocity = Vector3.zero;

            for (int i = 0; i < 60; i++)
            {
                controller.ApplyMovementStep(0.02f);
            }

            Assert.AreEqual(expectedSpeed, rb.linearVelocity.z, 0.01f, $"Marcha {marcha} debe converger a {expectedSpeed} m/s");
        }
    }

    [Test]
    public void SpeedScaling_Marchas123_ScalesAngularSpeedCorrectly()
    {
        // Base Turn Speed = 45.0 °/s
        // Marcha 1 = 60%  -> 27.0 °/s (Derecha), -27.0 °/s (Izquierda)
        // Marcha 2 = 100% -> 45.0 °/s (Derecha), -45.0 °/s (Izquierda)
        // Marcha 3 = 195% -> 87.75 °/s (Derecha), -87.75 °/s (Izquierda)
        // Las expectativas se calculan con GetTurnSpeedMultiplier para que la prueba
        // falle si el controlador deja de usar el multiplicador de rotación.

        float expectedUno = settings.BaseTurnSpeed * settings.GetTurnSpeedMultiplier(Marcha.Uno);
        float expectedDos = settings.BaseTurnSpeed * settings.GetTurnSpeedMultiplier(Marcha.Dos);
        float expectedTres = settings.BaseTurnSpeed * settings.GetTurnSpeedMultiplier(Marcha.Tres);

        Assert.AreEqual(27.0f, expectedUno, 1e-4f);
        Assert.AreEqual(45.0f, expectedDos, 1e-4f);
        Assert.AreEqual(87.75f, expectedTres, 1e-4f);

        Assert.AreEqual(expectedUno, settings.CalculateTargetAngularSpeed(Marcha.Uno, DireccionPalanca.Derecha), 1e-4f);
        Assert.AreEqual(-expectedUno, settings.CalculateTargetAngularSpeed(Marcha.Uno, DireccionPalanca.Izquierda), 1e-4f);

        Assert.AreEqual(expectedDos, settings.CalculateTargetAngularSpeed(Marcha.Dos, DireccionPalanca.Derecha), 1e-4f);
        Assert.AreEqual(-expectedDos, settings.CalculateTargetAngularSpeed(Marcha.Dos, DireccionPalanca.Izquierda), 1e-4f);

        Assert.AreEqual(expectedTres, settings.CalculateTargetAngularSpeed(Marcha.Tres, DireccionPalanca.Derecha), 1e-4f);
        Assert.AreEqual(-expectedTres, settings.CalculateTargetAngularSpeed(Marcha.Tres, DireccionPalanca.Izquierda), 1e-4f);

        // Validar convergencia física en el controlador para cada marcha
        (Marcha marcha, float expectedDeg)[] testCases = new[]
        {
            (Marcha.Uno, expectedUno),
            (Marcha.Dos, expectedDos),
            (Marcha.Tres, expectedTres)
        };

        foreach (var (marcha, expectedDeg) in testCases)
        {
            controller.CurrentMarcha = marcha;
            controller.CurrentDirection = DireccionPalanca.Derecha;
            rb.angularVelocity = Vector3.zero;

            for (int i = 0; i < 60; i++)
            {
                controller.ApplyMovementStep(0.02f);
            }

            float expectedRad = expectedDeg * Mathf.Deg2Rad;
            Assert.AreEqual(expectedRad, rb.angularVelocity.y, 0.01f, $"Marcha {marcha} debe converger a {expectedDeg} °/s");
        }
    }

    [Test]
    public void TurnSpeedScaling_IndependentFromLinearSpeedMultiplier()
    {
        // Alterar SOLO el multiplicador de rotación de Marcha 3 a 100%.
        // La rotación debe converger a 45 °/s mientras la velocidad lineal
        // de Marcha 3 permanece en 9.75 m/s (195%).
        var serializedSettings = new SerializedObject(settings);
        SerializedProperty turnMultiplierTres = serializedSettings.FindProperty("turnMultiplierTres");
        Assert.IsNotNull(turnMultiplierTres, "Debe existir la propiedad serializada turnMultiplierTres");
        turnMultiplierTres.floatValue = 1.0f;
        serializedSettings.ApplyModifiedPropertiesWithoutUndo();

        controller.CurrentMarcha = Marcha.Tres;
        controller.CurrentDirection = DireccionPalanca.Derecha;
        rb.angularVelocity = Vector3.zero;

        for (int i = 0; i < 60; i++)
        {
            controller.ApplyMovementStep(0.02f);
        }

        Assert.AreEqual(45.0f * Mathf.Deg2Rad, rb.angularVelocity.y, 0.01f,
            "Con turnMultiplierTres = 1.0, Marcha 3 debe rotar a 45 °/s");

        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = Vector3.zero;

        for (int i = 0; i < 60; i++)
        {
            controller.ApplyMovementStep(0.02f);
        }

        Assert.AreEqual(9.75f, rb.linearVelocity.z, 0.01f,
            "Cambiar el multiplicador de rotación no debe alterar la velocidad lineal de Marcha 3 (9.75 m/s)");
    }

    [Test]
    public void TankControl_LateralDriftDampedToZero_PreservesForwardVelocity()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;

        // Establecer velocidad de régimen hacia adelante con perturbación lateral significativa
        rb.linearVelocity = new Vector3(4.0f, 0f, 5.0f);

        // Aplicar varios pasos de amortiguación lateral
        for (int i = 0; i < 20; i++)
        {
            controller.ApplyMovementStep(0.02f);
        }

        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "La deriva lateral X debe amortiguarse a 0");
        Assert.AreEqual(5.0f, rb.linearVelocity.z, 0.01f, "La velocidad longitudinal hacia adelante Z debe preservarse en 5.0 m/s");
    }

    [Test]
    public void TankControl_PreservesNaturalVerticalGravity_InAllStates()
    {
        float gravityY = -9.81f;

        (Marcha m, DireccionPalanca d)[] states = new[]
        {
            (Marcha.Dos, DireccionPalanca.Frente),
            (Marcha.Dos, DireccionPalanca.Detras),
            (Marcha.Dos, DireccionPalanca.Derecha),
            (Marcha.Dos, DireccionPalanca.Izquierda),
            (Marcha.N, DireccionPalanca.Frente),
            (Marcha.Reversa, DireccionPalanca.Frente)
        };

        foreach (var (marcha, dir) in states)
        {
            controller.CurrentMarcha = marcha;
            controller.CurrentDirection = dir;
            rb.linearVelocity = new Vector3(0f, gravityY, 0f);

            controller.ApplyMovementStep(0.02f);

            Assert.AreEqual(gravityY, rb.linearVelocity.y, 1e-4f, $"En marcha {marcha} y dirección {dir}, la gravedad en Y debe preservarse");
        }
    }

    #endregion

    [Test]
    public void AwakeEnforcesRotationConstraintsAndInterpolation()
    {
        controller.EnforceRigidbodySetup();

        Assert.IsTrue((rb.constraints & RigidbodyConstraints.FreezeRotationX) != 0, "Debe congelar la rotación en X");
        Assert.IsTrue((rb.constraints & RigidbodyConstraints.FreezeRotationZ) != 0, "Debe congelar la rotación en Z");
        Assert.AreEqual(RigidbodyInterpolation.Interpolate, rb.interpolation, "Debe activar interpolación física");
        Assert.AreEqual(CollisionDetectionMode.ContinuousDynamic, rb.collisionDetectionMode, "Debe usar detección de colisiones continua dinámica");
        Assert.IsFalse(rb.isKinematic, "El Rigidbody no debe ser cinemático");
    }

    [Test]
    public void EnforceRigidbodySetup_AssignsPhysicMaterialToBoxCollider()
    {
        var boxCol = roverGO.AddComponent<BoxCollider>();
        controller.EnforceRigidbodySetup();

        Assert.IsNotNull(boxCol.sharedMaterial, "El BoxCollider debe tener asignado un PhysicMaterial");
        Assert.AreEqual("PM_Rover_Vehicle", boxCol.sharedMaterial.name, "El material asignado debe ser PM_Rover_Vehicle");
    }

    [Test]
    public void Scenario1_MarchaDosAndFrenteAcceleratesForward()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Greater(rb.linearVelocity.z, 0f, "Marcha Dos + Frente debe acelerar hacia adelante (+Z)");
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "No debe haber deriva en el eje lateral X");
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "No debe haber rotación angular en Y");
    }

    [Test]
    public void Scenario1_MarchaDosAndDetrasRemainsImmobile()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Detras;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f, "Marcha Dos + Detrás no debe aplicar movimiento lineal");
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "No debe haber deriva en el eje lateral X");
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "No debe haber rotación angular en Y");
    }

    [Test]
    public void Scenario1_MarchaDosAndDerechaAppliesPositiveAngularVelocity()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Derecha;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Greater(rb.angularVelocity.y, 0f, "Marcha Dos + Derecha debe producir velocidad angular positiva en Y (giro horario)");
        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f, "La velocidad lineal longitudinal Z debe ser 0 durante el giro");
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "La velocidad lineal lateral X debe ser 0 durante el giro");
    }

    [Test]
    public void Scenario1_MarchaDosAndIzquierdaAppliesNegativeAngularVelocity()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Izquierda;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Less(rb.angularVelocity.y, 0f, "Marcha Dos + Izquierda debe producir velocidad angular negativa en Y (giro antihorario)");
        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f, "La velocidad lineal longitudinal Z debe ser 0 durante el giro");
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "La velocidad lineal lateral X debe ser 0 durante el giro");
    }

    [Test]
    public void Scenario2_MarchaReversaMovesBackwardRegardlessOfDirectionLever()
    {
        controller.CurrentMarcha = Marcha.Reversa;
        controller.CurrentDirection = DireccionPalanca.Frente;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Less(rb.linearVelocity.z, 0f, "Marcha Reversa debe retroceder hacia -Z incluso si la dirección indica Frente");
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "En reversa no debe aplicarse torque angular");
    }

    [Test]
    public void MarchaNProducesZeroLinearForceAndZeroTorque()
    {
        controller.CurrentMarcha = Marcha.N;
        controller.CurrentDirection = DireccionPalanca.Frente;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.AreEqual(0f, rb.linearVelocity.sqrMagnitude, 1e-4f, "En Neutro (N) la velocidad lineal debe ser cero");
        Assert.AreEqual(0f, rb.angularVelocity.sqrMagnitude, 1e-4f, "En Neutro (N) la velocidad angular debe ser cero");
    }

    [Test]
    public void MarchaNStopsResidualPlanarAndAngularVelocityImmediately()
    {
        controller.CurrentMarcha = Marcha.N;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = new Vector3(3f, -2f, 4f);
        rb.angularVelocity = new Vector3(0f, 2f, 0f);

        controller.ApplyMovementStep(0.02f);

        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f);
        Assert.AreEqual(-2f, rb.linearVelocity.y, 1e-4f);
        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f);
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f);
    }

    [Test]
    public void MarchaReversaReplacesResidualForwardVelocityImmediately()
    {
        controller.CurrentMarcha = Marcha.Reversa;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = new Vector3(0f, -1f, 4f);

        controller.ApplyMovementStep(0.02f);

        Assert.Less(rb.linearVelocity.z, 0f);
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f);
        Assert.AreEqual(-1f, rb.linearVelocity.y, 1e-4f);
    }

    [Test]
    public void ChangingFromForwardToTurnClearsResidualLinearVelocity()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Derecha;
        rb.linearVelocity = new Vector3(2f, -1f, 4f);

        controller.ApplyMovementStep(0.02f);

        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f);
        Assert.AreEqual(-1f, rb.linearVelocity.y, 1e-4f);
        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f);
        Assert.Greater(rb.angularVelocity.y, 0f);
    }

    [Test]
    public void ChangingFromTurnToForwardClearsResidualAngularVelocity()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.angularVelocity = new Vector3(0f, 2f, 0f);

        controller.ApplyMovementStep(0.02f);

        Assert.Greater(rb.linearVelocity.z, 0f);
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f);
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f);
    }

    [Test]
    public void TranslationUsesAccelerationAndFixedDeltaTimeToApproachTarget()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = Vector3.zero;

        controller.ApplyMovementStep(0.02f);

        Assert.AreEqual(0.24f, rb.linearVelocity.z, 1e-4f,
            "La traslación debe avanzar con Acceleration * fixedDeltaTime, no saltar a la velocidad objetivo");
    }

    [Test]
    public void TurnUsesAngularAccelerationAndFixedDeltaTimeToApproachTarget()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Derecha;
        rb.angularVelocity = Vector3.zero;

        controller.ApplyMovementStep(0.02f);

        Assert.AreEqual(1.8f * Mathf.Deg2Rad, rb.angularVelocity.y, 1e-4f,
            "El giro debe avanzar con AngularAcceleration * fixedDeltaTime, no saltar a la velocidad objetivo");
    }

    [Test]
    public void TranslationUsesLocalAxesAndPreservesWorldVerticalVelocity()
    {
        roverGO.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;
        Vector3 forward = roverGO.transform.forward;
        Vector3 right = roverGO.transform.right;
        rb.linearVelocity = forward * 1f + right * 2f + Vector3.up * -3f;

        controller.ApplyMovementStep(0.02f);

        Assert.AreEqual(1.24f, Vector3.Dot(rb.linearVelocity, forward), 1e-4f,
            "La aceleración debe aplicarse sobre el forward local");
        Assert.AreEqual(1.6f, Vector3.Dot(rb.linearVelocity, right), 1e-4f,
            "La velocidad lateral debe amortiguarse con LateralDamping * fixedDeltaTime");
        Assert.AreEqual(-3f, rb.linearVelocity.y, 1e-4f,
            "La componente vertical mundial debe preservarse");
    }

    [Test]
    public void PreservesVerticalVelocity_WhenApplyingLocomotion()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;

        float expectedYVelocity = -9.81f;
        rb.linearVelocity = new Vector3(0f, expectedYVelocity, 0f);

        controller.ApplyMovementStep(0.02f);

        Assert.AreEqual(expectedYVelocity, rb.linearVelocity.y, 1e-4f, "La velocidad vertical Y no debe ser alterada por la locomoción");
        Assert.Greater(rb.linearVelocity.z, 0f, "La velocidad longitudinal Z debe incrementarse hacia adelante");
    }

    [Test]
    public void LateralVelocityIsDampedImmediately()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = new Vector3(5f, 0f, 0f);

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Less(Mathf.Abs(rb.linearVelocity.x), 5f, "La velocidad lateral X debe amortiguarse inmediatamente");
    }

    [Test]
    public void BindLevers_SyncsMarchaAndDirection()
    {
        var gearGO = new GameObject("GearLeverGO");
        var interactable = gearGO.AddComponent<CabinInteractable>();
        interactable.ConfigureDrag(Vector3.forward, -0.2f, 0.2f, 0f);
        var gearSnapper = gearGO.AddComponent<LeverSnapper>();
        gearSnapper.ConfigureNotches(new float[] { -0.2f, -0.1f, 0f, 0.1f, 0.2f });
        var gearCtrl = gearGO.AddComponent<GearLeverController>();
        gearCtrl.ConfigureGearLever(gearSnapper);

        var dirGO = new GameObject("DirLeverGO");
        var dirCtrl = dirGO.AddComponent<DirectionLeverController>();

        interactable.SetOffset(0.1f);
        gearSnapper.SnapOnRelease(); // Notch 3 = Marcha.Dos
        dirCtrl.SetDirection(DireccionPalanca.Frente);

        controller.BindLevers(gearCtrl, dirCtrl);

        Assert.AreEqual(Marcha.Dos, controller.CurrentMarcha, "La marcha inicial debe sincronizarse con la palanca");
        Assert.AreEqual(DireccionPalanca.Frente, controller.CurrentDirection, "La dirección inicial debe sincronizarse con la palanca");

        dirCtrl.SetDirection(DireccionPalanca.Derecha);
        Assert.AreEqual(DireccionPalanca.Derecha, controller.CurrentDirection, "El evento de cambio de dirección debe actualizar el controlador");

        interactable.SetOffset(0.2f);
        gearSnapper.SnapOnRelease(); // Notch 4 = Marcha.Tres
        Assert.AreEqual(Marcha.Tres, controller.CurrentMarcha, "El evento de cambio de marcha debe actualizar el controlador");

        Object.DestroyImmediate(gearGO);
        Object.DestroyImmediate(dirGO);
    }

    [Test]
    public void AutoDiscovery_FindsLeversInChildren()
    {
        var gearGO = new GameObject("GearLeverGO");
        gearGO.transform.SetParent(roverGO.transform);
        var gearSnapper = gearGO.AddComponent<LeverSnapper>();
        gearSnapper.ConfigureNotches(new float[] { -0.2f, -0.1f, 0f, 0.1f, 0.2f });
        var gearCtrl = gearGO.AddComponent<GearLeverController>();
        gearCtrl.ConfigureGearLever(gearSnapper);

        var dirGO = new GameObject("DirLeverGO");
        dirGO.transform.SetParent(roverGO.transform);
        var dirCtrl = dirGO.AddComponent<DirectionLeverController>();

        controller.EnsureLeversFound();

        Assert.IsNotNull(controller.GearLever, "Debe descubrir automáticamente el GearLeverController en los hijos");
        Assert.IsNotNull(controller.DirectionLever, "Debe descubrir automáticamente el DirectionLeverController en los hijos");
    }

    [Test]
    public void SimulatedGroundMotion_AdvancesAndReversesWithoutSticking()
    {
        var groundGO = GameObject.CreatePrimitive(PrimitiveType.Plane);
        groundGO.transform.position = new Vector3(0f, -0.5f, 0f);
        groundGO.transform.localScale = new Vector3(5f, 1f, 5f);

        var boxCol = roverGO.AddComponent<BoxCollider>();
        boxCol.size = new Vector3(2f, 1f, 3f);
        boxCol.center = Vector3.zero;
        roverGO.transform.position = new Vector3(0f, 0.5f, 0f);

        controller.EnforceRigidbodySetup();
        rb.useGravity = true;

        // Simular 5 pasos para asentar sobre el suelo
        for (int i = 0; i < 5; i++)
        {
            Physics.Simulate(0.02f);
        }

        float initialZ = roverGO.transform.position.z;

        // Marcha Dos + Frente
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;

        for (int i = 0; i < 10; i++)
        {
            controller.ApplyMovementStep(0.02f);
            Physics.Simulate(0.02f);
        }

        Assert.Greater(roverGO.transform.position.z, initialZ, "El vehículo debe avanzar sobre el suelo sin atascarse por fricción");

        // Marcha Reversa
        float advancedZ = roverGO.transform.position.z;
        controller.CurrentMarcha = Marcha.Reversa;

        // Simular suficientes pasos para desacelerar el avance previo y acelerar en retroceso (inercia suave)
        for (int i = 0; i < 30; i++)
        {
            controller.ApplyMovementStep(0.02f);
            Physics.Simulate(0.02f);
        }

        Assert.Less(roverGO.transform.position.z, advancedZ, "El vehículo debe retroceder sobre el suelo al colocar Reversa");

        Object.DestroyImmediate(groundGO);
    }

    #region Pruebas de Arranque en Marcha Neutral (N) y Calibración de Velocidades

    [Test]
    public void Startup_AlwaysInitializesInNeutral_Immobile()
    {
        var gearGO = new GameObject("GearLeverGO");
        var interactable = gearGO.AddComponent<CabinInteractable>();
        interactable.ConfigureDrag(Vector3.forward, -0.18f, 0.18f, -0.08f);
        var gearSnapper = gearGO.AddComponent<LeverSnapper>();
        gearSnapper.ConfigureNotches(new float[] { -0.16f, -0.08f, 0f, 0.08f, 0.16f });
        var gearCtrl = gearGO.AddComponent<GearLeverController>();
        gearCtrl.ConfigureGearLever(gearSnapper);

        var dirGO = new GameObject("DirLeverGO");
        var dirCtrl = dirGO.AddComponent<DirectionLeverController>();

        // Al inicio, la muesca más cercana debe ser N (-0.08f, índice 1)
        Assert.AreEqual(1, gearSnapper.CurrentNotch, "LeverSnapper debe evaluar inmediatamente la muesca 1 (-0.08f = N)");
        Assert.AreEqual(Marcha.N, GearLeverController.GetMarchaForIndex(gearSnapper.CurrentNotch), "La palanca de marchas debe reportar Marcha.N");

        controller.BindLevers(gearCtrl, dirCtrl);

        Assert.AreEqual(Marcha.N, controller.CurrentMarcha, "El vehículo SIEMPRE debe iniciar en Marcha Neutral (N)");
        Assert.AreEqual(DireccionPalanca.Ninguna, controller.CurrentDirection, "La dirección inicial debe ser Ninguna (reposo)");

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.AreEqual(Vector3.zero, rb.linearVelocity, "El vehículo debe permanecer totalmente inmóvil en el arranque lineal");
        Assert.AreEqual(Vector3.zero, rb.angularVelocity, "El vehículo debe permanecer totalmente inmóvil en el arranque angular");

        Object.DestroyImmediate(gearGO);
        Object.DestroyImmediate(dirGO);
    }

    [Test]
    public void Startup_WhenLeversUnassignedOrNotchesEmpty_DefaultsSafelyToNeutral()
    {
        controller.BindLevers(null, null);
        controller.SyncLeverStates();

        Assert.AreEqual(Marcha.N, controller.CurrentMarcha, "Sin palanca de cambios asignada, debe permanecer en Marcha.N de forma segura");
        Assert.AreEqual(DireccionPalanca.Ninguna, controller.CurrentDirection, "Sin palanca de dirección asignada, debe permanecer en DireccionPalanca.Ninguna");

        controller.ApplyMovementStep(0.02f);
        Assert.AreEqual(0f, rb.linearVelocity.sqrMagnitude, 1e-4f);
        Assert.AreEqual(0f, rb.angularVelocity.sqrMagnitude, 1e-4f);
    }

    [Test]
    public void Marchas123_WhenDirectionLeverAtRest_RemainCompletelyImmobile()
    {
        Marcha[] marchas = { Marcha.Uno, Marcha.Dos, Marcha.Tres };

        foreach (var marcha in marchas)
        {
            controller.CurrentMarcha = marcha;
            controller.CurrentDirection = DireccionPalanca.Ninguna;

            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            for (int i = 0; i < 20; i++)
            {
                controller.ApplyMovementStep(0.02f);
                Physics.Simulate(0.02f);
            }

            Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, $"En {marcha} con dirección en reposo no debe haber strafe");
            Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f, $"En {marcha} con dirección en reposo no debe haber avance ni retroceso");
            Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, $"En {marcha} con dirección en reposo no debe haber rotación");
        }
    }

    [Test]
    public void CalibrateGearSpeeds_AllMarchas_VerifySpeedAndRotationConvergence()
    {
        // 1. Marcha 3: 195% velocidad base
        // Avance: 9.75 m/s, Rotación: 87.75 °/s
        controller.CurrentMarcha = Marcha.Tres;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = Vector3.zero;
        for (int i = 0; i < 60; i++) controller.ApplyMovementStep(0.02f);
        Assert.AreEqual(9.75f, rb.linearVelocity.z, 0.01f, "Marcha 3 Avance debe alcanzar 9.75 m/s");

        controller.CurrentDirection = DireccionPalanca.Derecha;
        rb.angularVelocity = Vector3.zero;
        for (int i = 0; i < 60; i++) controller.ApplyMovementStep(0.02f);
        Assert.AreEqual(87.75f * Mathf.Deg2Rad, rb.angularVelocity.y, 0.01f, "Marcha 3 Giro Derecha debe alcanzar 87.75 °/s");

        controller.CurrentDirection = DireccionPalanca.Izquierda;
        rb.angularVelocity = Vector3.zero;
        for (int i = 0; i < 60; i++) controller.ApplyMovementStep(0.02f);
        Assert.AreEqual(-87.75f * Mathf.Deg2Rad, rb.angularVelocity.y, 0.01f, "Marcha 3 Giro Izquierda debe alcanzar -87.75 °/s");

        // 2. Marcha 2: 100% velocidad base
        // Avance: 5.00 m/s, Rotación: 45.00 °/s
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = Vector3.zero;
        for (int i = 0; i < 60; i++) controller.ApplyMovementStep(0.02f);
        Assert.AreEqual(5.00f, rb.linearVelocity.z, 0.01f, "Marcha 2 Avance debe alcanzar 5.00 m/s");

        controller.CurrentDirection = DireccionPalanca.Derecha;
        rb.angularVelocity = Vector3.zero;
        for (int i = 0; i < 60; i++) controller.ApplyMovementStep(0.02f);
        Assert.AreEqual(45.00f * Mathf.Deg2Rad, rb.angularVelocity.y, 0.01f, "Marcha 2 Giro Derecha debe alcanzar 45.00 °/s");

        // 3. Marcha 1: 60% velocidad base
        // Avance: 3.00 m/s, Rotación: 27.00 °/s
        controller.CurrentMarcha = Marcha.Uno;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = Vector3.zero;
        for (int i = 0; i < 60; i++) controller.ApplyMovementStep(0.02f);
        Assert.AreEqual(3.00f, rb.linearVelocity.z, 0.01f, "Marcha 1 Avance debe alcanzar 3.00 m/s");

        controller.CurrentDirection = DireccionPalanca.Derecha;
        rb.angularVelocity = Vector3.zero;
        for (int i = 0; i < 60; i++) controller.ApplyMovementStep(0.02f);
        Assert.AreEqual(27.00f * Mathf.Deg2Rad, rb.angularVelocity.y, 0.01f, "Marcha 1 Giro Derecha debe alcanzar 27.00 °/s");

        // 4. Marcha N: 0% velocidad (0 m/s, 0 °/s)
        controller.CurrentMarcha = Marcha.N;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = new Vector3(2f, 0f, 5f);
        rb.angularVelocity = new Vector3(0f, 1f, 0f);
        controller.ApplyMovementStep(0.02f);
        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f, "Marcha N debe suprimir el avance inmediatamente");
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "Marcha N debe suprimir la rotación inmediatamente");

        controller.CurrentDirection = DireccionPalanca.Derecha;
        controller.ApplyMovementStep(0.02f);
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "Marcha N no permite rotación angular alguna");

        // 5. Marcha R: 60% hacia atrás (-3.00 m/s), 0 °/s rotación
        controller.CurrentMarcha = Marcha.Reversa;
        controller.CurrentDirection = DireccionPalanca.Derecha;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        for (int i = 0; i < 50; i++) controller.ApplyMovementStep(0.02f);
        Assert.AreEqual(-3.00f, rb.linearVelocity.z, 0.01f, "Marcha R debe retroceder a -3.00 m/s ignorando dirección Derecha");
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "Marcha R no debe rotar sobre Y");
    }

    #endregion

    /// <summary>
    /// Ejecuta toda la suite de VehicleMovementControllerTests en el Editor activo y reporta los resultados en consola.
    /// </summary>
    [MenuItem("Tools/Rover-Dive/Run Vehicle Movement Controller Tests")]
    public static void RunTests()
    {
        var testSuite = new VehicleMovementControllerTests();
        var methods = typeof(VehicleMovementControllerTests).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        int passed = 0;
        int failed = 0;

        foreach (var m in methods)
        {
            if (m.GetCustomAttributes(typeof(TestAttribute), false).Length > 0)
            {
                try
                {
                    testSuite.SetUp();
                    m.Invoke(testSuite, null);
                    testSuite.TearDown();
                    Debug.Log($"[VehicleMovementControllerTests - PASS] {m.Name}");
                    passed++;
                }
                catch (System.Exception ex)
                {
                    try { testSuite.TearDown(); } catch { }
                    Debug.LogError($"[VehicleMovementControllerTests - FAIL] {m.Name}: {ex.InnerException?.Message ?? ex.Message}");
                    failed++;
                }
            }
        }

        Debug.Log($"[VehicleMovementControllerTests - SUMMARY] Total: {passed + failed}, Pasadas: {passed}, Fallidas: {failed}");
    }
}
