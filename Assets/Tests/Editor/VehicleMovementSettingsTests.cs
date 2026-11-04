using NUnit.Framework;
using UnityEngine;
using UnityEditor;

public class VehicleMovementSettingsTests
{
    private VehicleMovementSettings settings;

    private static readonly Marcha[] MarchasValidas =
    {
        Marcha.N, Marcha.Reversa, Marcha.Uno, Marcha.Dos, Marcha.Tres
    };

    private static readonly DireccionPalanca[] DireccionesValidas =
    {
        DireccionPalanca.Ninguna,
        DireccionPalanca.Derecha,
        DireccionPalanca.Izquierda,
        DireccionPalanca.Frente,
        DireccionPalanca.Detras
    };

    [SetUp]
    public void SetUp()
    {
        settings = ScriptableObject.CreateInstance<VehicleMovementSettings>();
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(settings);
    }

    [Test]
    public void DefaultPhysicalParametersMatchGDD()
    {
        Assert.AreEqual(50f, settings.BaseForce, "La fuerza base debe ser 50N");
        Assert.AreEqual(40f, settings.BaseTorque, "El torque base debe ser 40Nm");
        Assert.AreEqual(5.0f, settings.BaseSpeed, 1e-4f, "La velocidad lineal base debe ser 5.0 m/s para Marcha 2");
        Assert.AreEqual(45.0f, settings.BaseTurnSpeed, 1e-4f, "La velocidad de giro base debe ser 45.0 °/s para Marcha 2");
        Assert.AreEqual(12.0f, settings.Acceleration, 1e-4f, "La aceleración lineal debe ser 12.0 m/s²");
        Assert.AreEqual(90.0f, settings.AngularAcceleration, 1e-4f, "La aceleración angular debe ser 90.0 °/s²");
        Assert.AreEqual(20.0f, settings.LateralDamping, 1e-4f, "La amortiguación lateral debe ser 20.0");
    }

    [Test]
    public void SpeedMultipliersMatchGDDParameters()
    {
        Assert.AreEqual(0f, settings.GetSpeedMultiplier(Marcha.N), 1e-4f);
        Assert.AreEqual(0.60f, settings.GetSpeedMultiplier(Marcha.Uno), 1e-4f);
        Assert.AreEqual(1.00f, settings.GetSpeedMultiplier(Marcha.Dos), 1e-4f);
        Assert.AreEqual(1.95f, settings.GetSpeedMultiplier(Marcha.Tres), 1e-4f);
        Assert.AreEqual(0.60f, settings.GetSpeedMultiplier(Marcha.Reversa), 1e-4f);
    }

    [Test]
    public void TurnSpeedMultipliersMatchGDDParameters()
    {
        Assert.AreEqual(0f, settings.GetTurnSpeedMultiplier(Marcha.N), 1e-4f);
        Assert.AreEqual(0f, settings.GetTurnSpeedMultiplier(Marcha.Reversa), 1e-4f);
        Assert.AreEqual(0.60f, settings.GetTurnSpeedMultiplier(Marcha.Uno), 1e-4f);
        Assert.AreEqual(1.00f, settings.GetTurnSpeedMultiplier(Marcha.Dos), 1e-4f);
        Assert.AreEqual(1.95f, settings.GetTurnSpeedMultiplier(Marcha.Tres), 1e-4f);
    }

    [Test]
    public void TurnMultiplierTres_DecoupledFromLinearMultiplier()
    {
        var serializedSettings = new SerializedObject(settings);
        SerializedProperty turnMultiplierTres = serializedSettings.FindProperty("turnMultiplierTres");
        Assert.IsNotNull(turnMultiplierTres, "El campo serializado turnMultiplierTres debe existir");

        turnMultiplierTres.floatValue = 2.5f;
        serializedSettings.ApplyModifiedPropertiesWithoutUndo();

        Assert.AreEqual(112.5f, settings.CalculateTargetAngularSpeed(Marcha.Tres, DireccionPalanca.Derecha), 1e-4f,
            "Cambiar solo turnMultiplierTres debe alterar la velocidad angular de Marcha 3");
        Assert.AreEqual(9.75f, settings.CalculateTargetLinearSpeed(Marcha.Tres, DireccionPalanca.Frente), 1e-4f,
            "La velocidad lineal de Marcha 3 debe permanecer en 9.75 m/s");
    }

    [Test]
    public void MarchaDosFrenteProducesBaseFiftyNewtonsForward()
    {
        Vector3 forward = Vector3.forward;
        Vector3 force = settings.CalculateLinearForce(Marcha.Dos, DireccionPalanca.Frente, forward);
        Assert.AreEqual(forward * 50f, force);
    }

    [Test]
    public void MarchaUnoFrenteProducesThirtyNewtonsForward()
    {
        Vector3 forward = Vector3.forward;
        Vector3 force = settings.CalculateLinearForce(Marcha.Uno, DireccionPalanca.Frente, forward);
        Assert.AreEqual(0f, Vector3.Distance(forward * 30f, force), 1e-4f);
    }

    [Test]
    public void MarchaTresFrenteProducesNinetySevenPointFiveNewtonsForward()
    {
        Vector3 forward = Vector3.forward;
        Vector3 force = settings.CalculateLinearForce(Marcha.Tres, DireccionPalanca.Frente, forward);
        Assert.AreEqual(0f, Vector3.Distance(forward * 97.5f, force), 1e-4f);
    }

    [Test]
    public void MarchaReversaAlwaysProducesThirtyNewtonsBackwardRegardlessOfDirection()
    {
        Vector3 forward = Vector3.forward;
        Vector3 expectedBackward = -forward * 30f;

        Assert.AreEqual(0f, Vector3.Distance(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Ninguna, forward)), 1e-4f);
        Assert.AreEqual(0f, Vector3.Distance(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Frente, forward)), 1e-4f);
        Assert.AreEqual(0f, Vector3.Distance(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Derecha, forward)), 1e-4f);
        Assert.AreEqual(0f, Vector3.Distance(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Izquierda, forward)), 1e-4f);
        Assert.AreEqual(0f, Vector3.Distance(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Detras, forward)), 1e-4f);
    }

    [Test]
    public void MarchaNProducesZeroForceAndZeroTorque()
    {
        Vector3 forward = Vector3.forward;
        Vector3 up = Vector3.up;

        Assert.AreEqual(Vector3.zero, settings.CalculateLinearForce(Marcha.N, DireccionPalanca.Frente, forward));
        Assert.AreEqual(Vector3.zero, settings.CalculateAngularTorque(Marcha.N, DireccionPalanca.Derecha, up));
    }

    [Test]
    public void RotationTorqueScalesWithMarchaMultiplier()
    {
        Vector3 up = Vector3.up;
        Vector3 torqueM1 = settings.CalculateAngularTorque(Marcha.Uno, DireccionPalanca.Derecha, up);
        Vector3 torqueM2 = settings.CalculateAngularTorque(Marcha.Dos, DireccionPalanca.Derecha, up);
        Vector3 torqueM3 = settings.CalculateAngularTorque(Marcha.Tres, DireccionPalanca.Derecha, up);

        Assert.AreEqual(up * (40f * 0.60f), torqueM1);
        Assert.AreEqual(up * 40f, torqueM2);
        Assert.AreEqual(up * (40f * 1.95f), torqueM3);
    }

    [Test]
    public void RotationLeftProducesNegativeTorque()
    {
        Vector3 up = Vector3.up;
        Vector3 torqueLeft = settings.CalculateAngularTorque(Marcha.Dos, DireccionPalanca.Izquierda, up);
        Assert.AreEqual(-up * 40f, torqueLeft);
    }

    [Test]
    public void CalculateTargetLinearSpeed_MarchaDosFrente_ReturnsBaseSpeed()
    {
        float speed = settings.CalculateTargetLinearSpeed(Marcha.Dos, DireccionPalanca.Frente);
        Assert.AreEqual(5.0f, speed, 1e-4f, "Marcha 2 al frente debe retornar exactamente 5.0 m/s");
    }

    [Test]
    public void CalculateTargetLinearSpeed_MarchaUnoFrente_ReturnsThreeMetersPerSecond()
    {
        float speed = settings.CalculateTargetLinearSpeed(Marcha.Uno, DireccionPalanca.Frente);
        Assert.AreEqual(3.0f, speed, 1e-4f, "Marcha 1 al frente debe retornar 3.0 m/s (60% de 5.0)");
    }

    [Test]
    public void CalculateTargetLinearSpeed_MarchaTresFrente_ReturnsNinePointSeventyFive()
    {
        float speed = settings.CalculateTargetLinearSpeed(Marcha.Tres, DireccionPalanca.Frente);
        Assert.AreEqual(9.75f, speed, 1e-4f, "Marcha 3 al frente debe retornar 9.75 m/s (195% de 5.0)");
    }

    [Test]
    public void CalculateTargetLinearSpeed_Detras_WithForwardGears_ReturnsZero()
    {
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.Uno, DireccionPalanca.Detras), 1e-4f, "Marcha 1 detrás no debe aplicar movimiento");
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.Dos, DireccionPalanca.Detras), 1e-4f, "Marcha 2 detrás no debe aplicar movimiento");
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.Tres, DireccionPalanca.Detras), 1e-4f, "Marcha 3 detrás no debe aplicar movimiento");
    }

    [Test]
    public void CalculateTargetLinearSpeed_MarchaReversa_AlwaysReturnsNegativeThreeRegardlessOfDirection()
    {
        float expectedSpeed = -3.0f;
        Assert.AreEqual(expectedSpeed, settings.CalculateTargetLinearSpeed(Marcha.Reversa, DireccionPalanca.Ninguna), 1e-4f, "Reversa con palanca Ninguna debe retornar -3.0 m/s");
        Assert.AreEqual(expectedSpeed, settings.CalculateTargetLinearSpeed(Marcha.Reversa, DireccionPalanca.Frente), 1e-4f, "Reversa con palanca Frente debe retornar -3.0 m/s");
        Assert.AreEqual(expectedSpeed, settings.CalculateTargetLinearSpeed(Marcha.Reversa, DireccionPalanca.Detras), 1e-4f, "Reversa con palanca Detrás debe retornar -3.0 m/s");
        Assert.AreEqual(expectedSpeed, settings.CalculateTargetLinearSpeed(Marcha.Reversa, DireccionPalanca.Derecha), 1e-4f, "Reversa con palanca Derecha debe retornar -3.0 m/s");
        Assert.AreEqual(expectedSpeed, settings.CalculateTargetLinearSpeed(Marcha.Reversa, DireccionPalanca.Izquierda), 1e-4f, "Reversa con palanca Izquierda debe retornar -3.0 m/s");
    }

    [Test]
    public void CalculateTargetLinearSpeed_MarchaN_ReturnsZeroForAllDirections()
    {
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.N, DireccionPalanca.Ninguna), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.N, DireccionPalanca.Frente), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.N, DireccionPalanca.Detras), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.N, DireccionPalanca.Derecha), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.N, DireccionPalanca.Izquierda), 1e-4f);
    }

    [Test]
    public void CalculateTargetLinearSpeed_LateralAndNeutralDirections_ReturnsZero()
    {
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.Dos, DireccionPalanca.Derecha), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.Dos, DireccionPalanca.Izquierda), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.Dos, DireccionPalanca.Ninguna), 1e-4f);
    }

    [Test]
    public void CalcularVelocidades_AplicaPrecedenciaDeMovimientoParaCadaMarchaYDireccion()
    {
        foreach (Marcha marcha in MarchasValidas)
        {
            foreach (DireccionPalanca direccion in DireccionesValidas)
            {
                float velocidadLinealEsperada = marcha switch
                {
                    Marcha.N => 0f,
                    Marcha.Reversa => -3.0f,
                    _ when direccion == DireccionPalanca.Frente => settings.BaseSpeed * settings.GetSpeedMultiplier(marcha),
                    _ => 0f
                };
                float velocidadAngularEsperada = marcha switch
                {
                    Marcha.N or Marcha.Reversa => 0f,
                    _ when direccion == DireccionPalanca.Derecha => settings.BaseTurnSpeed * settings.GetTurnSpeedMultiplier(marcha),
                    _ when direccion == DireccionPalanca.Izquierda => -settings.BaseTurnSpeed * settings.GetTurnSpeedMultiplier(marcha),
                    _ => 0f
                };

                Assert.AreEqual(velocidadLinealEsperada, settings.CalculateTargetLinearSpeed(marcha, direccion), 1e-4f,
                    $"Velocidad lineal inesperada para {marcha}/{direccion}");
                Assert.AreEqual(velocidadAngularEsperada, settings.CalculateTargetAngularSpeed(marcha, direccion), 1e-4f,
                    $"Velocidad angular inesperada para {marcha}/{direccion}");
            }
        }
    }

    [Test]
    public void CalculateTargetAngularSpeed_MarchaDosDerecha_ReturnsBaseTurnSpeed()
    {
        float speed = settings.CalculateTargetAngularSpeed(Marcha.Dos, DireccionPalanca.Derecha);
        Assert.AreEqual(45.0f, speed, 1e-4f, "Marcha 2 a la derecha debe retornar 45.0 °/s");
    }

    [Test]
    public void CalculateTargetAngularSpeed_ScalesWithMarchaMultiplier()
    {
        float speedM1 = settings.CalculateTargetAngularSpeed(Marcha.Uno, DireccionPalanca.Derecha);
        float speedM2 = settings.CalculateTargetAngularSpeed(Marcha.Dos, DireccionPalanca.Derecha);
        float speedM3 = settings.CalculateTargetAngularSpeed(Marcha.Tres, DireccionPalanca.Derecha);

        Assert.AreEqual(27.0f, speedM1, 1e-4f, "Marcha 1 derecha debe retornar 27.0 °/s (60% de 45.0)");
        Assert.AreEqual(45.0f, speedM2, 1e-4f, "Marcha 2 derecha debe retornar 45.0 °/s (100% de 45.0)");
        Assert.AreEqual(87.75f, speedM3, 1e-4f, "Marcha 3 derecha debe retornar 87.75 °/s (195% de 45.0)");
    }

    [Test]
    public void CalculateTargetAngularSpeed_Izquierda_ReturnsNegativeSpeed()
    {
        Assert.AreEqual(-27.0f, settings.CalculateTargetAngularSpeed(Marcha.Uno, DireccionPalanca.Izquierda), 1e-4f, "Marcha 1 izquierda debe retornar -27.0 °/s");
        Assert.AreEqual(-45.0f, settings.CalculateTargetAngularSpeed(Marcha.Dos, DireccionPalanca.Izquierda), 1e-4f, "Marcha 2 izquierda debe retornar -45.0 °/s");
        Assert.AreEqual(-87.75f, settings.CalculateTargetAngularSpeed(Marcha.Tres, DireccionPalanca.Izquierda), 1e-4f, "Marcha 3 izquierda debe retornar -87.75 °/s");
    }

    [Test]
    public void CalculateTargetAngularSpeed_MarchaNAndReversa_ReturnsZero()
    {
        Assert.AreEqual(0f, settings.CalculateTargetAngularSpeed(Marcha.N, DireccionPalanca.Derecha), 1e-4f, "Marcha N no permite rotación angular");
        Assert.AreEqual(0f, settings.CalculateTargetAngularSpeed(Marcha.N, DireccionPalanca.Izquierda), 1e-4f, "Marcha N no permite rotación angular");
        Assert.AreEqual(0f, settings.CalculateTargetAngularSpeed(Marcha.Reversa, DireccionPalanca.Derecha), 1e-4f, "Marcha Reversa no permite rotación angular");
        Assert.AreEqual(0f, settings.CalculateTargetAngularSpeed(Marcha.Reversa, DireccionPalanca.Izquierda), 1e-4f, "Marcha Reversa no permite rotación angular");
    }

    [Test]
    public void CalculateTargetAngularSpeed_FrenteDetrasNinguna_ReturnsZero()
    {
        Assert.AreEqual(0f, settings.CalculateTargetAngularSpeed(Marcha.Dos, DireccionPalanca.Frente), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetAngularSpeed(Marcha.Dos, DireccionPalanca.Detras), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetAngularSpeed(Marcha.Dos, DireccionPalanca.Ninguna), 1e-4f);
    }

    [Test]
    public void Marchas123_WhenDirectionIsNinguna_LinearAndAngularSpeedsAreZero()
    {
        Marcha[] marchas = { Marcha.Uno, Marcha.Dos, Marcha.Tres };
        foreach (var m in marchas)
        {
            Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(m, DireccionPalanca.Ninguna), 1e-4f,
                $"Marcha {m} con dirección Ninguna debe tener velocidad lineal 0");
            Assert.AreEqual(0f, settings.CalculateTargetAngularSpeed(m, DireccionPalanca.Ninguna), 1e-4f,
                $"Marcha {m} con dirección Ninguna debe tener velocidad angular 0");
        }
    }

    [Test]
    public void Calibrations_MatchExactPercentageFormulas()
    {
        // Base: speed = 5.0 m/s, turnSpeed = 45.0 °/s
        // Marcha 3: 195% -> 9.75 m/s avance, 87.75 °/s rotación; Detrás sin efecto
        Assert.AreEqual(9.75f, settings.CalculateTargetLinearSpeed(Marcha.Tres, DireccionPalanca.Frente), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.Tres, DireccionPalanca.Detras), 1e-4f);
        Assert.AreEqual(87.75f, settings.CalculateTargetAngularSpeed(Marcha.Tres, DireccionPalanca.Derecha), 1e-4f);
        Assert.AreEqual(-87.75f, settings.CalculateTargetAngularSpeed(Marcha.Tres, DireccionPalanca.Izquierda), 1e-4f);

        // Marcha 2: 100% -> 5.00 m/s avance, 45.00 °/s rotación; Detrás sin efecto
        Assert.AreEqual(5.00f, settings.CalculateTargetLinearSpeed(Marcha.Dos, DireccionPalanca.Frente), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.Dos, DireccionPalanca.Detras), 1e-4f);
        Assert.AreEqual(45.00f, settings.CalculateTargetAngularSpeed(Marcha.Dos, DireccionPalanca.Derecha), 1e-4f);
        Assert.AreEqual(-45.00f, settings.CalculateTargetAngularSpeed(Marcha.Dos, DireccionPalanca.Izquierda), 1e-4f);

        // Marcha 1: 60% -> 3.00 m/s avance, 27.00 °/s rotación; Detrás sin efecto
        Assert.AreEqual(3.00f, settings.CalculateTargetLinearSpeed(Marcha.Uno, DireccionPalanca.Frente), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.Uno, DireccionPalanca.Detras), 1e-4f);
        Assert.AreEqual(27.00f, settings.CalculateTargetAngularSpeed(Marcha.Uno, DireccionPalanca.Derecha), 1e-4f);
        Assert.AreEqual(-27.00f, settings.CalculateTargetAngularSpeed(Marcha.Uno, DireccionPalanca.Izquierda), 1e-4f);

        // Marcha N: 0% -> 0 m/s, 0 °/s
        Assert.AreEqual(0f, settings.CalculateTargetLinearSpeed(Marcha.N, DireccionPalanca.Frente), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetAngularSpeed(Marcha.N, DireccionPalanca.Derecha), 1e-4f);

        // Marcha R: 60% retroceso -> -3.00 m/s en -z, 0 °/s rotación
        Assert.AreEqual(-3.00f, settings.CalculateTargetLinearSpeed(Marcha.Reversa, DireccionPalanca.Ninguna), 1e-4f);
        Assert.AreEqual(-3.00f, settings.CalculateTargetLinearSpeed(Marcha.Reversa, DireccionPalanca.Frente), 1e-4f);
        Assert.AreEqual(0f, settings.CalculateTargetAngularSpeed(Marcha.Reversa, DireccionPalanca.Derecha), 1e-4f);
    }

    /// <summary>
    /// Ejecuta toda la suite de VehicleMovementSettingsTests en el Editor activo y reporta los resultados en consola.
    /// </summary>
    [MenuItem("Tools/Rover-Dive/Run Vehicle Movement Settings Tests")]
    public static void RunTests()
    {
        var testSuite = new VehicleMovementSettingsTests();
        var methods = typeof(VehicleMovementSettingsTests).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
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
                    Debug.Log($"[VehicleMovementSettingsTests - PASS] {m.Name}");
                    passed++;
                }
                catch (System.Exception ex)
                {
                    try { testSuite.TearDown(); } catch { }
                    Debug.LogError($"[VehicleMovementSettingsTests - FAIL] {m.Name}: {ex.InnerException?.Message ?? ex.Message}");
                    failed++;
                }
            }
        }

        Debug.Log($"[VehicleMovementSettingsTests - SUMMARY] Total: {passed + failed}, Pasadas: {passed}, Fallidas: {failed}");
    }
}
