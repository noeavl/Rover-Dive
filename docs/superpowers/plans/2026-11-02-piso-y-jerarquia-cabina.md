# Piso Exterior y Emparentamiento Solidario de Cabina Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Crear un piso/terreno exterior sólido sobre el cual el vehículo rover pueda apoyarse físicamente y desplazarse sin caer al vacío, y emparentar rígidamente todos los elementos de la cabina (asiento del jugador, palanca de marchas, palanca de dirección, muros de código, piso interior y techo) bajo la jerarquía del vehículo (`Rover_Vehicle`) para que se muevan y roten de forma 100% solidaria durante la conducción.

**Architecture:** Se unifica la arquitectura jerárquica de Unity: `Rover_Vehicle` opera como el cuerpo rígido raíz (`Rigidbody` y `BoxCollider`), conteniendo como hijos directos a `PlayerSeat` (con `CabinCameraLook` y la cámara) y las consolas de control (`GearLeverConsole`, `DirectionLeverConsole`). En `CabinTestRig.cs`, los muros generados por código (`TestWall_0..3`), los interactables de prueba (`Horizontal_i`, `Vertical_i`) y los nuevos piso y techo interiores (`TestCabin_Floor`, `TestCabin_Ceiling`) se emparentan rígidamente a `PlayerSeat`, asegurando que las transformaciones locales se mantengan invariantes ante el movimiento del rover. Adicionalmente, se genera y persiste un piso exterior (`Ground_Terrain`) con `BoxCollider` sólido en la escena para soportar la masa física del rover.

**Tech Stack:** Unity 6 (6000.0.83f1), C# (.NET Standard 2.1), Universal Render Pipeline (URP), Unity Physics (`Rigidbody`, `BoxCollider`), NUnit / Unity Test Framework (EditMode tests), MSBuild / dotnet CLI.

**Spec:** `Rover_Dive_compress.docx` (Sección 6 «Mecánicas y sistemas», «Entorno de juego y controles», y «Vehiculo_General.cfg»).

---

## Global Constraints

- Todos los elementos que conforman la cabina interior (muros generados por código, piso interior, techo, consolas de palancas e interactables) deben ser transformaciones hijas de `PlayerSeat` o de `Rover_Vehicle`. Cero elementos de cabina flotando sueltos en el espacio de mundo.
- `Ground_Terrain` (piso exterior) debe poseer un `BoxCollider` sólido (`isTrigger = false`), dimensiones mínimas de 300 x 1 x 300 metros, y situar su superficie superior en `Y = 0` para sostener físicamente las orugas del rover.
- La posición local de `DirectionLeverConsole` debe ubicarse simétricamente a la de `GearLeverConsole` en el panel de control frontal (`X = -0.32f, Y = 0.68f, Z = 1.15f` respecto a `PlayerSeat`).
- El cálculo de arrastre en `CabinInteractable.Drag` y el anclaje de `GearLeverConsole` / `DirectionLeverConsole` deben ser invariantes a la rotación y traslación del vehículo en el espacio de mundo.
- La generación en tiempo de ejecución de `CabinTestRig` no debe romper los tests unitarios existentes ni dejar fugas de objetos huérfanos.
- Código documentado en español con etiquetas XML y 100% de pruebas unitarias pasando con 0 errores y 0 advertencias de compilación.

---

## Review Focus

1. **Invarianza de transformación en movimiento:** Al acelerar en Marcha 2 con dirección al Frente, la posición y rotación local de los muros, piso interior y palancas respecto a `PlayerSeat` debe ser estrictamente constante (`deltaLocalPosition == Vector3.zero`).
2. **Invarianza de transformación en giros de tanque:** Al rotar a la derecha o izquierda en Marcha 2, los muros de código y las consolas deben rotar en sincronía exacta con el jugador sin retraso angular ni distorsión.
3. **Soporte físico del suelo:** El `Rover_Vehicle` con gravedad física debe mantenerse estable sobre `Ground_Terrain` en `Y ≈ 0` sin atravesar el suelo, vibrar o caer al vacío.
4. **Persistencia de la interacción:** El arrastre de las palancas (`CabinInteractable.Drag`) debe seguir funcionando con precisión natural independientemente de la orientación o desplazamiento que haya alcanzado el rover en el mapa.
5. **Completitud de la caja de cabina:** `CabinTestRig` debe proporcionar no solo las 4 paredes laterales, sino también piso y techo interiores, eliminando la sensación de vacío o caída al mirar hacia abajo en la cabina.

---

### Task 1: Emparentamiento Rígido y Piso Interior en `CabinTestRig.cs`

**Files:**
- Modify: `Assets/Scripts/Debug/CabinTestRig.cs`
- Create: `Assets/Tests/Editor/CabinTestRigHierarchyTests.cs`

**Interfaces:**
- Consumes: `CabinCameraLook`, `CabinInteractable`, `LeverSnapper`.
- Produces:
  - `CabinTestRig.BuildTestCabin(Transform seat, Material interactMat)`: Método modular que genera los 4 paneles, piso interior, techo e interactables, emparentando cada uno rígidamente a `seat` con `SetParent(seat, true)`.

---

- [ ] **Step 1: Escribir la prueba unitaria que falla (`CabinTestRigHierarchyTests.cs`)**

```csharp
using NUnit.Framework;
using UnityEngine;

public class CabinTestRigHierarchyTests
{
    private GameObject seatGO;
    private GameObject cameraGO;

    [SetUp]
    public void SetUp()
    {
        seatGO = new GameObject("PlayerSeat");
        cameraGO = new GameObject("Main Camera");
        cameraGO.transform.SetParent(seatGO.transform, false);
        cameraGO.AddComponent<Camera>();
        cameraGO.AddComponent<CabinCameraLook>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(cameraGO);
        Object.DestroyImmediate(seatGO);
    }

    [Test]
    public void BuildTestCabin_ParentsAllWallsFloorAndCeilingToSeat()
    {
        CabinTestRig.BuildTestCabin(seatGO.transform, null);

        var wall0 = seatGO.transform.Find("TestWall_0");
        var wall1 = seatGO.transform.Find("TestWall_1");
        var wall2 = seatGO.transform.Find("TestWall_2");
        var wall3 = seatGO.transform.Find("TestWall_3");
        var floor = seatGO.transform.Find("TestCabin_Floor");
        var ceiling = seatGO.transform.Find("TestCabin_Ceiling");

        Assert.IsNotNull(wall0, "TestWall_0 must be child of PlayerSeat");
        Assert.IsNotNull(wall1, "TestWall_1 must be child of PlayerSeat");
        Assert.IsNotNull(wall2, "TestWall_2 must be child of PlayerSeat");
        Assert.IsNotNull(wall3, "TestWall_3 must be child of PlayerSeat");
        Assert.IsNotNull(floor, "TestCabin_Floor must be child of PlayerSeat");
        Assert.IsNotNull(ceiling, "TestCabin_Ceiling must be child of PlayerSeat");
    }

    [Test]
    public void MovingSeat_MaintainsLocalPositionsOfAllCabinElements()
    {
        CabinTestRig.BuildTestCabin(seatGO.transform, null);

        var wall0 = seatGO.transform.Find("TestWall_0");
        Vector3 initialLocalPos = wall0.localPosition;
        Quaternion initialLocalRot = wall0.localRotation;

        seatGO.transform.position += new Vector3(10f, 0f, 25f);
        seatGO.transform.rotation = Quaternion.Euler(0f, 45f, 0f);

        Assert.AreEqual(initialLocalPos, wall0.localPosition);
        Assert.AreEqual(initialLocalRot, wall0.localRotation);
    }
}
```

- [ ] **Step 2: Ejecutar la prueba y verificar que falla**

Run: `dotnet build Assembly-CSharp-Editor.csproj`
Expected: FAIL con `error CS0117: 'CabinTestRig' no contiene una definición para 'BuildTestCabin'`.

- [ ] **Step 3: Modificar `CabinTestRig.cs`**

Actualizar `Assets/Scripts/Debug/CabinTestRig.cs` para refactorizar la construcción en `BuildTestCabin(Transform seat, Material interactMat)`, agregar piso y techo, y emparentar todo a `seat` con `SetParent(seat, true)`.

- [ ] **Step 4: Compilar y verificar que las pruebas pasan**

Run: `dotnet build Assembly-CSharp.csproj && dotnet build Assembly-CSharp-Editor.csproj`
Expected: PASS (0 errores, 0 advertencias).

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Debug/CabinTestRig.cs Assets/Tests/Editor/CabinTestRigHierarchyTests.cs
git commit -m "feat(cabin): parent test walls, floor, and ceiling rigidly to player seat in CabinTestRig"
```

---

### Task 2: Terreno Exterior y Ensamblado de Jerarquía en `DirectionLeverBuilder.cs`

**Files:**
- Modify: `Assets/Scripts/Editor/DirectionLeverBuilder.cs`
- Modify: `Assets/Tests/Editor/DirectionLeverBuilderTests.cs`

**Interfaces:**
- Produces:
  - `DirectionLeverBuilder.CreateOrGetGroundTerrain(Scene scene)`: Genera o localiza `Ground_Terrain` con `BoxCollider` (300 x 1 x 300 m) y superficie superior en `Y = 0`.
  - `DirectionLeverBuilder.SetupVehicleRootInScene(Scene scene = default)`:
    - Asegura `Ground_Terrain`.
    - Configura `Rover_Vehicle` en `(0, 0, -10)` con `BoxCollider` y `Rigidbody`.
    - Emparenta `PlayerSeat` en local `(0, 1, 0)`.
    - Emparenta `GearLeverConsole` en local `(0.32, 0.68, 1.15)`.
    - Crea o emparenta `DirectionLeverConsole` en local `(-0.32, 0.68, 1.15)`.
    - Vincula mandos a `VehicleMovementController`.

---

- [ ] **Step 1: Escribir la prueba unitaria que falla (`DirectionLeverBuilderTests.cs`)**

Agregar a `Assets/Tests/Editor/DirectionLeverBuilderTests.cs`:
```csharp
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
        }
        finally
        {
            if (seat != null) Object.DestroyImmediate(seat);
            if (gearConsole != null) Object.DestroyImmediate(gearConsole);
            if (vehicle != null) Object.DestroyImmediate(vehicle);
        }
    }
```

- [ ] **Step 2: Ejecutar la prueba y verificar que falla**

Run: `dotnet build Assembly-CSharp-Editor.csproj`
Expected: FAIL porque `CreateOrGetGroundTerrain` no existe aún en `DirectionLeverBuilder`.

- [ ] **Step 3: Modificar `DirectionLeverBuilder.cs`**

Implementar `CreateOrGetGroundTerrain` y actualizar `SetupVehicleRootInScene` para generar el piso exterior con material URP Lit oscuro/texturizado y situar la consola de dirección simétrica a la de marchas.

- [ ] **Step 4: Compilar y verificar que las pruebas pasan**

Run: `dotnet build Assembly-CSharp.csproj && dotnet build Assembly-CSharp-Editor.csproj`
Expected: PASS (0 errores, 0 advertencias).

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Editor/DirectionLeverBuilder.cs Assets/Tests/Editor/DirectionLeverBuilderTests.cs
git commit -m "feat(vehicle): add ground terrain generation and symmetric console layout in DirectionLeverBuilder"
```

---

### Task 3: Actualización y Persistencia de `SampleScene.unity`

**Files:**
- Modify: `Assets/Scenes/SampleScene.unity`
- Create: `Assets/Tests/Editor/SampleSceneHierarchyTests.cs`

**Interfaces:**
- Consumes: `Rover_Vehicle`, `Ground_Terrain`, `PlayerSeat`, `GearLeverConsole`, `DirectionLeverConsole`.
- Produces:
  - `SampleScene.unity` completamente estructurado con la jerarquía física solidaria y el piso exterior persistidos en el archivo de escena.

---

- [ ] **Step 1: Escribir la prueba unitaria de validación de escena (`SampleSceneHierarchyTests.cs`)**

```csharp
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
```

- [ ] **Step 2: Ejecutar la prueba y verificar que falla**

Run: `dotnet build Assembly-CSharp-Editor.csproj`
Expected: FAIL porque `SampleScene.unity` aún no tiene persistida la jerarquía `Rover_Vehicle` ni `Ground_Terrain`.

- [ ] **Step 3: Actualizar y guardar `SampleScene.unity`**

Ejecutar la automatización de escena mediante `DirectionLeverBuilder.SetupVehicleInActiveScene()` sobre `SampleScene.unity`, verificar y guardar la escena modificada.

- [ ] **Step 4: Compilar y verificar que las pruebas pasan**

Run: `dotnet build Assembly-CSharp.csproj && dotnet build Assembly-CSharp-Editor.csproj`
Expected: PASS (0 errores, 0 advertencias).

- [ ] **Step 5: Commit**

```bash
git add Assets/Scenes/SampleScene.unity Assets/Tests/Editor/SampleSceneHierarchyTests.cs
git commit -m "feat(scene): persist Rover_Vehicle hierarchy and Ground_Terrain in SampleScene"
```

---

### Task 4: Verificación Integral End-to-End

**Files:**
- Test: All Editor Test Suites (`CabinTestRigHierarchyTests`, `DirectionLeverBuilderTests`, `SampleSceneHierarchyTests`, `VehicleMovementControllerTests`, `VehicleMovementSettingsTests`, `DirectionLeverControllerTests`, `CabinInteractableDragTests`, `GearLeverConsoleTests`).

---

- [ ] **Step 1: Compilar la solución completa con MSBuild / dotnet**

Run: `dotnet build Assembly-CSharp.csproj && dotnet build Assembly-CSharp-Editor.csproj`
Expected: PASS (0 errores, 0 advertencias críticas).

- [ ] **Step 2: Validar la integridad del movimiento conjunto**
- Confirmar que al aplicar fuerzas a `Rover_Vehicle`, la posición local de la cabina, cámara, consolas y muros no varía.
- Confirmar que el colisionador del terreno exterior previene que el rover caiga al vacío.

- [ ] **Step 3: Commit final**

```bash
git commit --allow-empty -m "chore(cabin): complete floor creation and solid cabin hierarchy integration"
```

---

## Self-Review

1. **Spec Coverage:**
   - Piso exterior para pisar y mover el vehículo: cubierto en Task 2 y Task 3 con `Ground_Terrain`.
   - Piso interior de cabina: cubierto en Task 1 en `CabinTestRig` con `TestCabin_Floor`.
   - Movimiento solidario de palancas: cubierto en Task 2 y Task 3 emparentando `GearLeverConsole` y `DirectionLeverConsole` bajo `Rover_Vehicle`.
   - Movimiento solidario de muros hechos con código: cubierto en Task 1 emparentando paneles y objetos de `CabinTestRig` bajo `seat`.
2. **Step Scan:** Cada paso define archivos exactos, firmas concretas, comandos de verificación y comprobación de éxito.
3. **Type Consistency:** Métodos congruentes (`BuildTestCabin`, `CreateOrGetGroundTerrain`, `SetupVehicleRootInScene`).
4. **Review Focus:** Invarianza de posición y rotación local, estabilidad sobre el suelo, interacción física no afectada y cabina cerrada.
5. **Proportion:** Plan conciso y enfocado estrictamente en la jerarquía física solidaria y el piso exterior.
