# Sistema de Movimiento del Vehículo (Tipo Tanque) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implementar el sistema de movimiento físico tipo tanque para el vehículo rover (S2-02) basado en la combinación de la palanca de marchas (aceleración: R, N, 1, 2, 3) y la palanca de dirección (1=derecha, 2=izquierda, 3=frente, 4=detrás), aplicando fuerzas y torques sobre un Rigidbody con colisiones físicas sólidas y sin deslizamiento lateral.

**Architecture:** Se desacopla la lógica de entrada e interacción (`DirectionLeverController`, `GearLeverController`) del cálculo matemático de fuerzas y marchas (`VehicleMovementSettings`) y de la aplicación física en simulación de Unity (`VehicleMovementController`). El vehículo actúa como cuerpo rígido raíz (con `Rigidbody` y `Collider`) que contiene la cabina, el asiento del jugador y las consolas de control, aplicando fuerzas lineales en `transform.forward` y torques angulares en `transform.up` en `FixedUpdate`, cancelando la deriva lateral para garantizar el control estricto de tanque.

**Tech Stack:** Unity 6 (6000.0.83f1), C# (.NET Standard 2.1), Universal Render Pipeline (URP), Unity Physics (`Rigidbody`, `BoxCollider`), NUnit / Unity Test Framework (EditMode tests), MSBuild / dotnet CLI.

**Spec:** `Rover_Dive_compress.docx` (Sección 6 «Mecánicas y sistemas», Sección «Movimiento del Vehículo», y especificación técnica «Vehiculo_Movimiento.cfg» y «Vehiculo_General.cfg»).

---

## Global Constraints

- Mapeo exacto de posiciones de palanca de dirección según GDD: `1 = Derecha`, `2 = Izquierda`, `3 = Frente`, `4 = Detrás`, más `0 = Ninguna/Neutral`.
- Escala de velocidades relativas a Marcha 2 (50 N/s base hacia el frente): Marcha N = 0%, Marcha 1 = 60% (30 N), Marcha 2 = 100% (50 N), Marcha 3 = 195% (97.5 N), Marcha Reversa R = 60% (30 N en -z hacia atrás).
- Marcha Reversa (R) tiene prioridad operativa absoluta: retrocede inmediatamente en -z sin importar la posición de la palanca de dirección.
- Control de tanque estricto: cero strafe lateral; el vehículo únicamente avanza/retrocede sobre su eje Z local y rota sobre su propio eje Y. La deriva de velocidad lateral en X local debe amortiguarse activamente a cero.
- Bloqueo de rotación física en X y Z (`RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ`) para evitar vuelco o cabeceo del vehículo al acelerar, rotar o chocar.
- Colisión física sólida contra obstáculos mediante `Rigidbody` no kinemático y `Collider` no trigger.
- Exclusión explícita de consumo de energía y atracción generada (reservados para la historia S2-03).
- Código documentado en español con etiquetas XML y 100% de pruebas unitarias pasando.

---

## Review Focus

1. **Marcha N con dirección activa:** Si la aceleración está en `Marcha.N` y la palanca de dirección se coloca en Frente (3), Detrás (4), Derecha (1) o Izquierda (2), la fuerza y el torque resultantes deben ser estrictamente cero (`Vector3.zero`).
2. **Prioridad absoluta de Marcha R sobre cualquier dirección:** Si la marcha activa es `Marcha.Reversa`, el vehículo debe aplicar fuerza negativa sobre su eje Z (`-transform.forward * 30f`) y cero torque, ignorando si la palanca de dirección marca Frente (3), Derecha (1), Izquierda (2) o Detrás (4).
3. **Escalamiento proporcional de la rotación:** Al girar a la derecha o izquierda en Marcha 3 (195%), la velocidad angular debe ser 3.25 veces mayor que en Marcha 1 (60%), manteniendo coherencia con la marcha seleccionada.
4. **Supresión de deriva lateral (Anti-strafe):** Ante fuerzas de colisión u oscilaciones que generen velocidad en el eje X local del vehículo, el sistema debe neutralizar la velocidad lateral en cada paso de `FixedUpdate` para preservar el comportamiento de orugas tipo tanque.
5. **Estabilidad física ante colisiones:** Al impactar contra obstáculos del mapa con `BoxCollider`, el vehículo no debe traspasar la geometría ni alterar su orientación vertical (bloqueo estricto de rotaciones en X y Z).

---

### Task 1: Dominio y Controlador de la Palanca de Dirección (`DireccionPalanca.cs` y `DirectionLeverController.cs`)

**Files:**
- Create: `Assets/Scripts/Interaction/DireccionPalanca.cs`
- Create: `Assets/Scripts/Interaction/DirectionLeverController.cs`
- Test: `Assets/Tests/Editor/DirectionLeverControllerTests.cs`

**Interfaces:**
- Consumes: `LeverSnapper` (muescas físicas e índices de selección de `Assets/Scripts/Interaction/LeverSnapper.cs`).
- Produces:
  - `enum DireccionPalanca { Ninguna = 0, Derecha = 1, Izquierda = 2, Frente = 3, Detras = 4 }`
  - `DirectionLeverController`:
    - `public DireccionPalanca CurrentDirection { get; }`
    - `public event Action<DireccionPalanca> OnDirectionChanged;`
    - `public void SetDirection(DireccionPalanca direction);`
    - `public static DireccionPalanca GetDireccionForIndex(int notchIndex);`

---

- [ ] **Step 1: Escribir la prueba unitaria que falla (`DirectionLeverControllerTests.cs`)**

```csharp
using NUnit.Framework;

public class DirectionLeverControllerTests
{
    [Test]
    public void MapsNotchesToDireccionPalancaCorrectly()
    {
        Assert.AreEqual(DireccionPalanca.Ninguna, DirectionLeverController.GetDireccionForIndex(0));
        Assert.AreEqual(DireccionPalanca.Derecha, DirectionLeverController.GetDireccionForIndex(1));
        Assert.AreEqual(DireccionPalanca.Izquierda, DirectionLeverController.GetDireccionForIndex(2));
        Assert.AreEqual(DireccionPalanca.Frente, DirectionLeverController.GetDireccionForIndex(3));
        Assert.AreEqual(DireccionPalanca.Detras, DirectionLeverController.GetDireccionForIndex(4));
    }

    [Test]
    public void ClampsNegativeIndexToNinguna()
    {
        Assert.AreEqual(DireccionPalanca.Ninguna, DirectionLeverController.GetDireccionForIndex(-1));
        Assert.AreEqual(DireccionPalanca.Ninguna, DirectionLeverController.GetDireccionForIndex(-10));
    }

    [Test]
    public void ClampsHighIndexToDetras()
    {
        Assert.AreEqual(DireccionPalanca.Detras, DirectionLeverController.GetDireccionForIndex(5));
        Assert.AreEqual(DireccionPalanca.Detras, DirectionLeverController.GetDireccionForIndex(99));
    }

    [Test]
    public void SetDirectionFiresEventWhenChanged()
    {
        var go = new UnityEngine.GameObject("TestDirectionLever");
        var controller = go.AddComponent<DirectionLeverController>();
        DireccionPalanca reported = DireccionPalanca.Ninguna;
        controller.OnDirectionChanged += d => reported = d;

        controller.SetDirection(DireccionPalanca.Frente);

        Assert.AreEqual(DireccionPalanca.Frente, reported);
        Assert.AreEqual(DireccionPalanca.Frente, controller.CurrentDirection);

        UnityEngine.Object.DestroyImmediate(go);
    }
}
```

- [ ] **Step 2: Ejecutar la prueba y verificar que falla por ausencia de tipos**

Run: `dotnet build Assembly-CSharp-Editor.csproj`
Expected: FAIL con `error CS0246: El nombre del tipo o del espacio de nombres 'DireccionPalanca' no se encontró`.

- [ ] **Step 3: Implementar `DireccionPalanca.cs` y `DirectionLeverController.cs`**

Crear `Assets/Scripts/Interaction/DireccionPalanca.cs`:
```csharp
/// <summary>
/// Posiciones operativas de la palanca de dirección del vehículo según la especificación Vehiculo_Movimiento.cfg:
/// 1 = Derecha, 2 = Izquierda, 3 = Frente, 4 = Detrás; 0 = Ninguna (Neutral/Inactiva).
/// </summary>
public enum DireccionPalanca
{
    Ninguna = 0,
    Derecha = 1,
    Izquierda = 2,
    Frente = 3,
    Detras = 4
}
```

Crear `Assets/Scripts/Interaction/DirectionLeverController.cs`:
```csharp
using System;
using UnityEngine;

/// <summary>
/// Conecta la palanca física de dirección con el sistema motriz del rover.
/// Mapeo de muesca a DireccionPalanca: 0=Ninguna, 1=Derecha, 2=Izquierda, 3=Frente, 4=Detras.
/// </summary>
public class DirectionLeverController : MonoBehaviour
{
    [Tooltip("LeverSnapper de la palanca de dirección.")]
    [SerializeField] private LeverSnapper directionLever;

    private static readonly DireccionPalanca[] IndexToDireccion =
    {
        DireccionPalanca.Ninguna,
        DireccionPalanca.Derecha,
        DireccionPalanca.Izquierda,
        DireccionPalanca.Frente,
        DireccionPalanca.Detras
    };

    private DireccionPalanca currentDirection = DireccionPalanca.Ninguna;

    public DireccionPalanca CurrentDirection => currentDirection;
    public LeverSnapper DirectionLever => directionLever;

    public event Action<DireccionPalanca> OnDirectionChanged;

    private void Awake()
    {
        if (directionLever == null)
            TryGetComponent(out directionLever);
    }

    private void OnEnable()
    {
        if (directionLever != null)
            directionLever.OnLeverChanged += HandleNotchChanged;
    }

    private void OnDisable()
    {
        if (directionLever != null)
            directionLever.OnLeverChanged -= HandleNotchChanged;
    }

    private void HandleNotchChanged(int notchIndex)
    {
        SetDirection(GetDireccionForIndex(notchIndex));
    }

    public void SetDirection(DireccionPalanca direction)
    {
        if (currentDirection == direction) return;
        currentDirection = direction;
        OnDirectionChanged?.Invoke(currentDirection);
    }

    public static DireccionPalanca GetDireccionForIndex(int notchIndex)
    {
        if (notchIndex <= 0) return DireccionPalanca.Ninguna;
        if (notchIndex >= IndexToDireccion.Length) return IndexToDireccion[IndexToDireccion.Length - 1];
        return IndexToDireccion[notchIndex];
    }

    public void ConfigureDirectionLever(LeverSnapper lever)
    {
        if (directionLever != null && isActiveAndEnabled)
            directionLever.OnLeverChanged -= HandleNotchChanged;

        directionLever = lever;

        if (directionLever != null && isActiveAndEnabled)
            directionLever.OnLeverChanged += HandleNotchChanged;
    }
}
```

- [ ] **Step 4: Compilar y ejecutar pruebas de `DirectionLeverControllerTests`**

Run: `dotnet build Assembly-CSharp.csproj && dotnet build Assembly-CSharp-Editor.csproj`
Expected: PASS (0 errores, 0 advertencias críticas).

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Interaction/DireccionPalanca.cs Assets/Scripts/Interaction/DirectionLeverController.cs Assets/Tests/Editor/DirectionLeverControllerTests.cs
git commit -m "feat(interaction): add DireccionPalanca enum and DirectionLeverController with unit tests"
```

---

### Task 2: Configuración de Parámetros Físicos y Multiplicadores (`VehicleMovementSettings.cs`)

**Files:**
- Create: `Assets/Scripts/Vehicle/VehicleMovementSettings.cs`
- Test: `Assets/Tests/Editor/VehicleMovementSettingsTests.cs`

**Interfaces:**
- Consumes: `Marcha` (desde `Assets/Scripts/Audio/CabinAudioController.cs`), `DireccionPalanca`.
- Produces:
  - `VehicleMovementSettings` (`ScriptableObject`):
    - `public float BaseForce { get; }` (50 N)
    - `public float BaseTorque { get; }` (40 Nm)
    - `public float LateralDamping { get; }` (15f factor de supresión de drift)
    - `public float GetSpeedMultiplier(Marcha marcha)`
    - `public Vector3 CalculateLinearForce(Marcha marcha, DireccionPalanca direccion, Vector3 forward)`
    - `public Vector3 CalculateAngularTorque(Marcha marcha, DireccionPalanca direccion, Vector3 up)`

---

- [ ] **Step 1: Escribir la prueba unitaria que falla (`VehicleMovementSettingsTests.cs`)**

```csharp
using NUnit.Framework;
using UnityEngine;

public class VehicleMovementSettingsTests
{
    private VehicleMovementSettings settings;

    [SetUp]
    public void SetUp()
    {
        settings = ScriptableObject.CreateInstance<VehicleMovementSettings>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(settings);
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
        Assert.AreEqual(forward * 30f, force);
    }

    [Test]
    public void MarchaTresFrenteProducesNinetySevenPointFiveNewtonsForward()
    {
        Vector3 forward = Vector3.forward;
        Vector3 force = settings.CalculateLinearForce(Marcha.Tres, DireccionPalanca.Frente, forward);
        Assert.AreEqual(forward * 97.5f, force);
    }

    [Test]
    public void MarchaReversaAlwaysProducesThirtyNewtonsBackwardRegardlessOfDirection()
    {
        Vector3 forward = Vector3.forward;
        Vector3 expectedBackward = -forward * 30f;

        Assert.AreEqual(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Ninguna, forward));
        Assert.AreEqual(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Frente, forward));
        Assert.AreEqual(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Derecha, forward));
        Assert.AreEqual(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Izquierda, forward));
        Assert.AreEqual(expectedBackward, settings.CalculateLinearForce(Marcha.Reversa, DireccionPalanca.Detras, forward));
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
}
```

- [ ] **Step 2: Ejecutar la prueba y verificar que falla por ausencia de `VehicleMovementSettings`**

Run: `dotnet build Assembly-CSharp-Editor.csproj`
Expected: FAIL con `error CS0246: El nombre del tipo o del espacio de nombres 'VehicleMovementSettings' no se encontró`.

- [ ] **Step 3: Implementar `VehicleMovementSettings.cs`**

Crear `Assets/Scripts/Vehicle/VehicleMovementSettings.cs`:
```csharp
using UnityEngine;

/// <summary>
/// Configuración de parámetros físicos del vehículo y calibración de marchas
/// según Vehiculo_Movimiento.cfg:
/// Marcha 2 = 50 N/s base (100%), Marcha 1 = 60%, Marcha 3 = 195%, Marcha N = 0%, Marcha R = 60% reversa.
/// </summary>
[CreateAssetMenu(fileName = "VehicleMovementSettings", menuName = "Rover-Dive/Vehicle/Movement Settings")]
public class VehicleMovementSettings : ScriptableObject
{
    [Header("Fuerzas Base")]
    [Tooltip("Fuerza lineal base aplicada en Marcha 2 (Newtons).")]
    [SerializeField] private float baseForce = 50f;

    [Tooltip("Torque angular base aplicado en Marcha 2 al rotar sobre su eje (Newton-metros).")]
    [SerializeField] private float baseTorque = 40f;

    [Tooltip("Factor de amortiguación para suprimir la velocidad lateral (control de tanque estricto).")]
    [SerializeField] private float lateralDamping = 15f;

    public float BaseForce => baseForce;
    public float BaseTorque => baseTorque;
    public float LateralDamping => lateralDamping;

    public float GetSpeedMultiplier(Marcha marcha)
    {
        return marcha switch
        {
            Marcha.N => 0f,
            Marcha.Uno => 0.60f,
            Marcha.Dos => 1.00f,
            Marcha.Tres => 1.95f,
            Marcha.Reversa => 0.60f,
            _ => 0f
        };
    }

    public Vector3 CalculateLinearForce(Marcha marcha, DireccionPalanca direccion, Vector3 forward)
    {
        if (marcha == Marcha.Reversa)
        {
            return -forward * (baseForce * GetSpeedMultiplier(Marcha.Reversa));
        }

        if (marcha == Marcha.N)
        {
            return Vector3.zero;
        }

        float mult = GetSpeedMultiplier(marcha);
        return direccion switch
        {
            DireccionPalanca.Frente => forward * (baseForce * mult),
            DireccionPalanca.Detras => -forward * (baseForce * mult),
            _ => Vector3.zero
        };
    }

    public Vector3 CalculateAngularTorque(Marcha marcha, DireccionPalanca direccion, Vector3 up)
    {
        if (marcha == Marcha.Reversa || marcha == Marcha.N)
        {
            return Vector3.zero;
        }

        float mult = GetSpeedMultiplier(marcha);
        return direccion switch
        {
            DireccionPalanca.Derecha => up * (baseTorque * mult),
            DireccionPalanca.Izquierda => -up * (baseTorque * mult),
            _ => Vector3.zero
        };
    }
}
```

- [ ] **Step 4: Compilar y verificar que las pruebas pasan**

Run: `dotnet build Assembly-CSharp.csproj && dotnet build Assembly-CSharp-Editor.csproj`
Expected: PASS (0 errores).

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Vehicle/VehicleMovementSettings.cs Assets/Tests/Editor/VehicleMovementSettingsTests.cs
git commit -m "feat(vehicle): implement VehicleMovementSettings with GDD speed ratios and force calculations"
```

---

### Task 3: Controlador Físico de Movimiento Tipo Tanque (`VehicleMovementController.cs`)

**Files:**
- Create: `Assets/Scripts/Vehicle/VehicleMovementController.cs`
- Test: `Assets/Tests/Editor/VehicleMovementControllerTests.cs`

**Interfaces:**
- Consumes: `Rigidbody`, `VehicleMovementSettings`, `GearLeverController`, `DirectionLeverController`.
- Produces:
  - `VehicleMovementController` (`MonoBehaviour`):
    - `public Rigidbody Rigidbody { get; }`
    - `public VehicleMovementSettings Settings { get; set; }`
    - `public Marcha CurrentMarcha { get; set; }`
    - `public DireccionPalanca CurrentDirection { get; set; }`
    - `public void BindLevers(GearLeverController gear, DirectionLeverController direction)`
    - `public void ApplyMovementStep(float fixedDeltaTime)` (método expuesto para pruebas deterministas sin depender del ciclo de físicas del editor)

---

- [ ] **Step 1: Escribir la prueba unitaria que falla (`VehicleMovementControllerTests.cs`)**

```csharp
using NUnit.Framework;
using UnityEngine;

public class VehicleMovementControllerTests
{
    private GameObject roverGO;
    private Rigidbody rb;
    private VehicleMovementController controller;
    private VehicleMovementSettings settings;

    [SetUp]
    public void SetUp()
    {
        roverGO = new GameObject("Rover_TestRoot");
        rb = roverGO.AddComponent<Rigidbody>();
        controller = roverGO.AddComponent<VehicleMovementController>();
        settings = ScriptableObject.CreateInstance<VehicleMovementSettings>();
        controller.Settings = settings;
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(settings);
        Object.DestroyImmediate(roverGO);
    }

    [Test]
    public void AwakeEnforcesRotationConstraintsAndInterpolation()
    {
        controller.EnforceRigidbodySetup();

        Assert.IsTrue((rb.constraints & RigidbodyConstraints.FreezeRotationX) != 0);
        Assert.IsTrue((rb.constraints & RigidbodyConstraints.FreezeRotationZ) != 0);
        Assert.AreEqual(RigidbodyInterpolation.Interpolate, rb.interpolation);
    }

    [Test]
    public void Scenario1_MarchaDosAndFrenteAcceleratesForward()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;

        controller.ApplyMovementStep(0.02f);

        Assert.Greater(rb.linearVelocity.z, 0f);
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f);
    }

    [Test]
    public void Scenario1_MarchaDosAndDerechaAppliesPositiveAngularVelocity()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Derecha;

        controller.ApplyMovementStep(0.02f);

        Assert.Greater(rb.angularVelocity.y, 0f);
        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f);
    }

    [Test]
    public void Scenario2_MarchaReversaMovesBackwardRegardlessOfDirectionLever()
    {
        controller.CurrentMarcha = Marcha.Reversa;
        controller.CurrentDirection = DireccionPalanca.Frente;

        controller.ApplyMovementStep(0.02f);

        Assert.Less(rb.linearVelocity.z, 0f);
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f);
    }

    [Test]
    public void LateralVelocityIsDampedImmediately()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = new Vector3(5f, 0f, 0f); // Velocidad lateral no deseada

        controller.ApplyMovementStep(0.02f);

        Assert.Less(Mathf.Abs(rb.linearVelocity.x), 5f);
    }
}
```

- [ ] **Step 2: Ejecutar la prueba y verificar que falla por ausencia de `VehicleMovementController`**

Run: `dotnet build Assembly-CSharp-Editor.csproj`
Expected: FAIL con `error CS0246: El nombre del tipo o del espacio de nombres 'VehicleMovementController' no se encontró`.

- [ ] **Step 3: Implementar `VehicleMovementController.cs`**

Crear `Assets/Scripts/Vehicle/VehicleMovementController.cs`:
```csharp
using UnityEngine;

/// <summary>
/// Controlador físico de locomoción tipo tanque para el vehículo rover (S2-02).
/// Aplica fuerzas lineales y torques angulares sobre el Rigidbody según la Marcha
/// y la DireccionPalanca seleccionadas, asegurando colisión física y suprimiendo la deriva lateral.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class VehicleMovementController : MonoBehaviour
{
    [Header("Configuración")]
    [Tooltip("Ajustes de fuerzas y multiplicadores de marcha del vehículo.")]
    [SerializeField] private VehicleMovementSettings settings;

    [Header("Mandos Asociados")]
    [Tooltip("Controlador de la palanca de marchas (aceleración).")]
    [SerializeField] private GearLeverController gearLever;

    [Tooltip("Controlador de la palanca de dirección.")]
    [SerializeField] private DirectionLeverController directionLever;

    private Rigidbody rb;
    private Marcha currentMarcha = Marcha.N;
    private DireccionPalanca currentDirection = DireccionPalanca.Ninguna;

    public Rigidbody Rigidbody => rb != null ? rb : (rb = GetComponent<Rigidbody>());

    public VehicleMovementSettings Settings
    {
        get => settings;
        set => settings = value;
    }

    public Marcha CurrentMarcha
    {
        get => currentMarcha;
        set => currentMarcha = value;
    }

    public DireccionPalanca CurrentDirection
    {
        get => currentDirection;
        set => currentDirection = value;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        EnforceRigidbodySetup();

        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<VehicleMovementSettings>();
        }
    }

    private void Start()
    {
        if (gearLever != null && gearLever.GearLever != null)
        {
            currentMarcha = GearLeverController.GetMarchaForIndex(gearLever.GearLever.CurrentNotch);
        }

        if (directionLever != null)
        {
            currentDirection = directionLever.CurrentDirection;
        }
    }

    private void OnEnable()
    {
        SubscribeEvents();
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
    }

    public void BindLevers(GearLeverController gear, DirectionLeverController direction)
    {
        UnsubscribeEvents();
        gearLever = gear;
        directionLever = direction;
        SubscribeEvents();

        if (gearLever != null && gearLever.GearLever != null)
            currentMarcha = GearLeverController.GetMarchaForIndex(gearLever.GearLever.CurrentNotch);
        if (directionLever != null)
            currentDirection = directionLever.CurrentDirection;
    }

    private void SubscribeEvents()
    {
        if (gearLever != null && gearLever.GearLever != null)
            gearLever.GearLever.OnLeverChanged += HandleGearChanged;

        if (directionLever != null)
            directionLever.OnDirectionChanged += HandleDirectionChanged;
    }

    private void UnsubscribeEvents()
    {
        if (gearLever != null && gearLever.GearLever != null)
            gearLever.GearLever.OnLeverChanged -= HandleGearChanged;

        if (directionLever != null)
            directionLever.OnDirectionChanged -= HandleDirectionChanged;
    }

    private void HandleGearChanged(int notchIndex)
    {
        currentMarcha = GearLeverController.GetMarchaForIndex(notchIndex);
    }

    private void HandleDirectionChanged(DireccionPalanca direction)
    {
        currentDirection = direction;
    }

    public void EnforceRigidbodySetup()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.constraints |= RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
    }

    private void FixedUpdate()
    {
        ApplyMovementStep(Time.fixedDeltaTime);
    }

    /// <summary>
    /// Ejecuta un paso de simulación motriz aplicando fuerzas, torques y amortiguación lateral.
    /// </summary>
    public void ApplyMovementStep(float fixedDeltaTime)
    {
        if (rb == null || settings == null) return;

        // 1. Supresión estricta de deriva lateral (Control de Tanque)
        Vector3 localVel = transform.InverseTransformDirection(rb.linearVelocity);
        localVel.x = Mathf.MoveTowards(localVel.x, 0f, settings.LateralDamping * fixedDeltaTime);
        rb.linearVelocity = transform.TransformDirection(localVel);

        // 2. Fuerzas lineales (Avance / Retroceso)
        Vector3 force = settings.CalculateLinearForce(currentMarcha, currentDirection, transform.forward);
        if (force.sqrMagnitude > 1e-4f)
        {
            rb.AddForce(force, ForceMode.Force);
        }

        // 3. Torque angular (Rotación sobre eje propio Y)
        Vector3 torque = settings.CalculateAngularTorque(currentMarcha, currentDirection, transform.up);
        if (torque.sqrMagnitude > 1e-4f)
        {
            rb.AddTorque(torque, ForceMode.Force);
        }
    }
}
```

- [ ] **Step 4: Compilar y verificar que pasan las pruebas unitarias**

Run: `dotnet build Assembly-CSharp.csproj && dotnet build Assembly-CSharp-Editor.csproj`
Expected: PASS (0 errores).

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Vehicle/VehicleMovementController.cs Assets/Tests/Editor/VehicleMovementControllerTests.cs
git commit -m "feat(vehicle): implement VehicleMovementController with tank physics, anti-drift and Rigidbody constraints"
```

---

### Task 4: Constructor de la Palanca de Dirección y Prefab Modular (`DirectionLeverBuilder.cs`)

**Files:**
- Create: `Assets/Scripts/Editor/DirectionLeverBuilder.cs`
- Test: `Assets/Tests/Editor/DirectionLeverBuilderTests.cs`

**Interfaces:**
- Consumes: `DirectionLeverController`, `CabinInteractable`, `LeverSnapper`, `VehicleMovementController`.
- Produces:
  - `DirectionLeverBuilder`:
    - Menu: `Tools/Rover-Dive/Generate Direction Lever Prefab`
    - Menu: `Tools/Rover-Dive/Setup Vehicle Root and Movement in Active Scene`
    - `public static GameObject BuildDirectionLeverHierarchy()`
    - `public static GameObject SetupVehicleRootInScene(Scene scene)`

---

- [ ] **Step 1: Escribir la prueba unitaria que falla (`DirectionLeverBuilderTests.cs`)**

```csharp
using NUnit.Framework;
using UnityEngine;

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
}
```

- [ ] **Step 2: Ejecutar la prueba y verificar que falla por ausencia de `DirectionLeverBuilder`**

Run: `dotnet build Assembly-CSharp-Editor.csproj`
Expected: FAIL con `error CS0246: El nombre del tipo o del espacio de nombres 'DirectionLeverBuilder' no se encontró`.

- [ ] **Step 3: Implementar `DirectionLeverBuilder.cs`**

Crear `Assets/Scripts/Editor/DirectionLeverBuilder.cs`:
```csharp
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generador de la consola de palanca de dirección (DirectionLeverConsole) y ensamblador
/// de la jerarquía motriz del vehículo rover en escena.
/// </summary>
public static class DirectionLeverBuilder
{
    private const string PrefabsDirectory = "Assets/Prefabs";
    private const string PrefabPath = "Assets/Prefabs/DirectionLeverConsole.prefab";
    private const string MaterialsDirectory = "Assets/Materials/Lever";

    private const string MatHousingPath = "Assets/Materials/Lever/M_Lever_Housing.mat";
    private const string MatBezelPath = "Assets/Materials/Lever/M_Lever_Bezel.mat";
    private const string MatHandlePath = "Assets/Materials/Lever/M_Lever_Handle.mat";
    private const string MatSlotPath = "Assets/Materials/Lever/M_Lever_Slot.mat";
    private const string MatLabelsPath = "Assets/Materials/Lever/M_Lever_Labels.mat";

    // 5 Muescas: 0=Ninguna (centro 0.0), 1=Derecha (0.08), 2=Izquierda (-0.08), 3=Frente (0.16), 4=Detrás (-0.16)
    // O riel transversal:
    private static readonly float[] NotchOffsets = { -0.16f, -0.08f, 0.00f, 0.08f, 0.16f };

    [MenuItem("Tools/Rover-Dive/Generate Direction Lever Prefab")]
    public static GameObject BuildDirectionLeverPrefab()
    {
        if (!Directory.Exists(PrefabsDirectory))
        {
            Directory.CreateDirectory(PrefabsDirectory);
            AssetDatabase.Refresh();
        }

        GameObject console = BuildDirectionLeverHierarchy();
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(console, PrefabPath);
        Object.DestroyImmediate(console);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[DirectionLeverBuilder] Prefab generado en '{PrefabPath}'.");
        return savedPrefab;
    }

    [MenuItem("Tools/Rover-Dive/Setup Vehicle Root and Movement in Active Scene")]
    public static void SetupVehicleInActiveScene()
    {
        // 1. Buscar o crear el objeto raíz Rover_Vehicle
        GameObject vehicleRoot = GameObject.Find("Rover_Vehicle");
        if (vehicleRoot == null)
        {
            vehicleRoot = new GameObject("Rover_Vehicle");
            Undo.RegisterCreatedObjectUndo(vehicleRoot, "Create Rover_Vehicle");
        }

        // 2. Configurar Rigidbody
        Rigidbody rb = vehicleRoot.GetComponent<Rigidbody>();
        if (rb == null) rb = vehicleRoot.AddComponent<Rigidbody>();
        rb.mass = 800f;
        rb.linearDamping = 1.5f;
        rb.angularDamping = 3.0f;
        rb.isKinematic = false;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // 3. Configurar BoxCollider físico para colisiones contra obstáculos
        BoxCollider col = vehicleRoot.GetComponent<BoxCollider>();
        if (col == null) col = vehicleRoot.AddComponent<BoxCollider>();
        col.isTrigger = false;
        col.center = new Vector3(0f, 1f, 0f);
        col.size = new Vector3(2.4f, 2.0f, 3.5f);

        // 4. Emparentar PlayerSeat y Consolas bajo Rover_Vehicle si están en la raíz
        GameObject seat = GameObject.Find("PlayerSeat");
        if (seat != null && seat.transform.parent != vehicleRoot.transform)
        {
            Undo.SetTransformParent(seat.transform, vehicleRoot.transform, "Parent PlayerSeat to Vehicle");
        }

        GameObject gearConsole = GameObject.Find("GearLeverConsole");
        if (gearConsole != null && gearConsole.transform.parent != vehicleRoot.transform)
        {
            Undo.SetTransformParent(gearConsole.transform, vehicleRoot.transform, "Parent GearLeverConsole to Vehicle");
        }

        // 5. Configurar VehicleMovementController
        VehicleMovementController movement = vehicleRoot.GetComponent<VehicleMovementController>();
        if (movement == null) movement = vehicleRoot.AddComponent<VehicleMovementController>();

        GearLeverController gearController = Object.FindFirstObjectByType<GearLeverController>();
        DirectionLeverController dirController = Object.FindFirstObjectByType<DirectionLeverController>();

        movement.BindLevers(gearController, dirController);
        movement.EnforceRigidbodySetup();

        Debug.Log("[DirectionLeverBuilder] Rover_Vehicle configurado con éxito en la escena activa.");
    }

    public static GameObject BuildDirectionLeverHierarchy()
    {
        Material matHousing = AssetDatabase.LoadAssetAtPath<Material>(MatHousingPath);
        Material matBezel = AssetDatabase.LoadAssetAtPath<Material>(MatBezelPath);
        Material matHandle = AssetDatabase.LoadAssetAtPath<Material>(MatHandlePath);
        Material matSlot = AssetDatabase.LoadAssetAtPath<Material>(MatSlotPath);

        GameObject root = new GameObject("DirectionLeverConsole");

        // Base Housing
        GameObject baseHousing = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseHousing.name = "Base_Housing";
        baseHousing.transform.SetParent(root.transform, false);
        baseHousing.transform.localPosition = new Vector3(0f, -0.02f, 0f);
        baseHousing.transform.localScale = new Vector3(0.18f, 0.08f, 0.44f);
        if (matHousing != null) baseHousing.GetComponent<Renderer>().sharedMaterial = matHousing;

        // Slot Recess
        GameObject slotRecess = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slotRecess.name = "Slot_Recess";
        slotRecess.transform.SetParent(root.transform, false);
        slotRecess.transform.localPosition = new Vector3(0f, 0.012f, 0f);
        slotRecess.transform.localScale = new Vector3(0.035f, 0.01f, 0.38f);
        if (matSlot != null) slotRecess.GetComponent<Renderer>().sharedMaterial = matSlot;
        SafeDestroyCollider(slotRecess);

        // Moving Lever
        GameObject movingLever = new GameObject("Moving_Direction_Lever");
        movingLever.transform.SetParent(root.transform, false);
        movingLever.transform.localPosition = new Vector3(0f, 0.05f, 0f);

        GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shaft.name = "Lever_Shaft";
        shaft.transform.SetParent(movingLever.transform, false);
        shaft.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        shaft.transform.localScale = new Vector3(0.018f, 0.16f, 0.018f);
        if (matHandle != null) shaft.GetComponent<Renderer>().sharedMaterial = matHandle;
        SafeDestroyCollider(shaft);

        BoxCollider boxCol = movingLever.AddComponent<BoxCollider>();
        boxCol.center = new Vector3(0f, 0.07f, 0f);
        boxCol.size = new Vector3(0.16f, 0.16f, 0.08f);

        CabinInteractable interactable = movingLever.AddComponent<CabinInteractable>();
        SerializedObject soInteractable = new SerializedObject(interactable);
        soInteractable.FindProperty("anchorLocalPosition").vector3Value = new Vector3(0f, 0.05f, 0f);
        soInteractable.FindProperty("dragAxis").vector3Value = Vector3.forward;
        soInteractable.FindProperty("minOffset").floatValue = -0.18f;
        soInteractable.FindProperty("maxOffset").floatValue = 0.18f;
        soInteractable.FindProperty("dragSensitivity").floatValue = 0.002f;
        soInteractable.FindProperty("highlightColor").colorValue = new Color(0.4f, 1.2f, 1.6f, 1f);
        soInteractable.ApplyModifiedPropertiesWithoutUndo();

        LeverSnapper snapper = movingLever.AddComponent<LeverSnapper>();
        SerializedObject soSnapper = new SerializedObject(snapper);
        SerializedProperty notchesProp = soSnapper.FindProperty("notchOffsets");
        notchesProp.arraySize = NotchOffsets.Length;
        for (int i = 0; i < NotchOffsets.Length; i++)
        {
            notchesProp.GetArrayElementAtIndex(i).floatValue = NotchOffsets[i];
        }
        soSnapper.ApplyModifiedPropertiesWithoutUndo();

        DirectionLeverController dirController = movingLever.AddComponent<DirectionLeverController>();
        SerializedObject soDir = new SerializedObject(dirController);
        soDir.FindProperty("directionLever").objectReferenceValue = snapper;
        soDir.ApplyModifiedPropertiesWithoutUndo();

        return root;
    }

    private static void SafeDestroyCollider(GameObject go)
    {
        Collider col = go.GetComponent<Collider>();
        if (col != null)
            Object.DestroyImmediate(col);
    }
}
```

- [ ] **Step 4: Compilar y verificar que las pruebas pasan**

Run: `dotnet build Assembly-CSharp-Editor.csproj`
Expected: PASS (0 errores).

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Editor/DirectionLeverBuilder.cs Assets/Tests/Editor/DirectionLeverBuilderTests.cs
git commit -m "feat(editor): implement DirectionLeverBuilder and scene vehicle setup automation"
```

---

### Task 5: Verificación Integral End-to-End y Criterios de Aceptación

**Files:**
- Test: All Editor Test Suites (`DirectionLeverControllerTests`, `VehicleMovementSettingsTests`, `VehicleMovementControllerTests`, `DirectionLeverBuilderTests`, `GearLeverControllerTests`, `LeverSnapperTests`, `GearLeverConsoleTests`, `CabinInteractableDragTests`).

---

- [ ] **Step 1: Compilar la solución completa con MSBuild / dotnet**

Run: `dotnet build Assembly-CSharp.csproj && dotnet build Assembly-CSharp-Editor.csproj`
Expected: PASS (0 errores, 0 advertencias críticas).

- [ ] **Step 2: Verificar la cobertura completa de los Criterios de Aceptación**
- Escenario 1: Marcha 2 + Dirección Frente (3) -> avance continuo en eje Z sin desviación lateral.
- Escenario 1b: Marcha 2 + Dirección Lados (1 o 2) -> rotación continua tipo tanque sobre eje Y.
- Escenario 2: Marcha Reversa (R) -> retroceso inmediato en eje -Z sin importar la palanca de dirección.
- Restricciones Físicas: `RigidbodyConstraints.FreezeRotationX | FreezeRotationZ`, no strafe, colisión sólida.

- [ ] **Step 3: Commit final de verificación y documentación**

```bash
git commit --allow-empty -m "chore(S2-02): complete vehicle tank movement implementation and acceptance verification"
```

---

## Self-Review

1. **Spec Coverage:**
   - Escenario 1 (Marcha 2 + Frente -> avance en Z; lados 1 y 2 -> rotación sobre eje Y): cubierto en Task 2 y Task 3.
   - Escenario 2 (Marcha R -> retroceso inmediato en -z sin importar palanca de dirección): cubierto en Task 2 y Task 3.
   - Reglas de negocio (Control de tanque sin strafe lateral, velocidades proporcionales): cubierto en Task 2 y Task 3.
   - Rigidbody y Collider físicos configurados: cubierto en Task 3 y Task 4.
   - Decisión abierta (colisión física con obstáculos): resuelta con Rigidbody dinámico y colisionador sólido no-trigger en Task 3 y Task 4.
   - Alcance: Consumo de energía y atracción explícitamente excluidos para S2-03.

2. **Step Scan:** Cada paso define archivos exactos, firmas concretas, comandos de verificación y comprobación de éxito.
3. **Type Consistency:** Nombres uniformes en todos los módulos (`DireccionPalanca`, `DirectionLeverController`, `VehicleMovementSettings`, `VehicleMovementController`, `Marcha`).
4. **Review Focus:** Los 5 puntos críticos (Marcha N, Marcha R prioritaria, escalamiento de rotación, anti-strafe lateral, y estabilidad de colisión) tienen pruebas unitarias asociadas en Task 2 y Task 3.
5. **Proportion:** Plan estructurado y conciso, con especificaciones de firmas y pruebas exactas sin duplicaciones innecesarias.
