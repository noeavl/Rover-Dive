# Palancas sin flechas, menú de debug y energía — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Quitar los cuatro discos amarillos de la palanca de dirección, abrir un menú de debug con Ctrl+Shift+N (Nivel 1, Nivel 2, vuelo libre y cerrar), silenciar la música de aviso cuando baja la energía, dejar mover las palancas con energía 0 sin que la máquina avance ni el motor arranque, y modelar el montaje donde la palanca de marchas se agarra a la consola, sin tocar lo demás que ya está modelado.

**Architecture:** Los builders de editor siguen siendo la fuente de los prefabs: se quitan los badges del builder y se regeneran prefab y escena. Un `DebugMenuHost` persistente (mismo patrón IMGUI que `PauseMenuHost`) es el único dueño de Ctrl+Shift+N; delega el cambio de nivel en `GameFlow.LoadMission` y el vuelo en `VehicleNoClipController.ToggleNoClip`, que deja de leer la tecla. `CriticalWarningMusic` deja de leer energía. Las palancas de marchas y dirección pasan a `WorksWithoutPower`, mientras `PropulsionEnabled = false` sigue suprimiendo el avance y el audio del motor. El montaje de la palanca de marchas se construye con primitivas y materiales existentes alrededor de su punto de agarre en la consola; el vástago, el mango, el puntero y los materiales actuales quedan igual.

**Tech Stack:** Unity 6000.0.83f1, Input System nuevo (`Keyboard.current`), NUnit EditMode, IMGUI (`MenuGui`).

**Spec:** Esta conversación. Decisiones tomadas (revisar): (a) las «flechas amarillas» son los cuatro discos `Badge_3_Frente`, `Badge_4_Detras`, `Badge_1_Derecha`, `Badge_2_Izquierda` y se quitan completos; (b) el menú congela la partida mientras está abierto y ofrece Nivel 1, Nivel 2, Vuelo libre y Cerrar; (c) el aviso musical deja de dispararse por energía pero sigue para oxígeno crítico y monstruo cercano; (d) con energía 0 las palancas se mueven pero no propulsan ni encienden el motor; (e) el foco colgante ya se apaga bien y no se toca; (f) la palanca de marchas parece salir de la nada sobre la ranura: se le modela el montaje/base en su punto de agarre con la consola, usando primitivas y materiales ya existentes. Lo que ya está modelado se queda como está: no se cambia el vástago, el mango, el puntero ni los materiales de la palanca.

## Global Constraints

- Unity 6000.0.83f1; un solo Editor/instancia por proyecto. Cerrar el Editor antes de una corrida batchmode y no borrar `Temp/UnityLockfile`.
- Nada de `-quit` en `-runTests`; sí en `-executeMethod`.
- Estado de ejecución no serializado (menú, vuelo, propulsión): nunca se guarda en escena/prefab.
- Prefabs y escena se regeneran desde los builders, no se editan a mano.
- Commits con rutas explícitas; nunca `git add -A`. `Logs/` no se commitea.
- Tests existentes de otras suites no se relajan: se reescriben solo cuando el requerimiento cambió (energía 0 y badges) y se conserva la cobertura equivalente.
- **Desviación autorizada del GDD 16.8.1:** el GDD dice «únicamente acciones manuales» con energía 0; el PM pidió que las palancas de marchas y dirección también se puedan mover, sin propulsar ni encender el motor. Los sensores y las pantallas siguen muertos. No extender esta excepción a nada más.
- **Solo assets existentes:** el montaje se construye con `GameObject.CreatePrimitive` y los materiales ya presentes `M_Lever_Housing` y `M_Lever_Bezel`. No se importan modelos, texturas ni materiales nuevos, y no se altera ninguna pieza existente de la palanca.

## Review Focus

1. **Menú abierto y cerrado repetidamente** → `Time.timeScale` vuelve a 1, el cursor vuelve al juego y la cámara retoma el control; no queda el juego congelado ni el cursor suelto. (Test en Task 3.)
2. **Menú abierto durante el vuelo libre** → el `VehicleNoClipController` se suspende mientras el menú está abierto y se reanuda al cerrar; elegir «Vuelo libre» entra o sale del modo sin pelear con el menú. (Test en Task 3.)
3. **Energía exactamente 0** → mover marchas/dirección sigue funcionando, pero el vehículo no gana velocidad ni giro y el motor no vuelve a sonar. (Tests en Task 5.)
4. **Quitar los badges** → el prefab y la escena no conservan discos, flechas ni colisionadores huérfanos, y la palanca sigue arrastrándose. (Tests en Task 1.)
5. **Aviso musical sin energía** → oxígeno crítico y monstruo cercano siguen sonando, la muerte por asfixia sigue cortando la música y la energía baja queda en silencio. (Tests en Task 4.)
6. **Montaje de la palanca de marchas** → la palanca se ve agarrada a la consola en su punto de apoyo (base, buje y collar), no saliendo de la nada sobre la ranura, sin tapar el puntero ni mover piezas existentes. (Test en Task 6.)

---

### Task 1: Quitar los cuatro badges cardinales de la palanca de dirección

**Files:**
- Modify: `Assets/Scripts/Editor/DirectionLeverBuilder.cs` (constantes 37-40, bloque 672-676, método 852-873)
- Modify: `Assets/Prefabs/DirectionLeverConsole.prefab` (regenerado por el builder)
- Modify: `Assets/Scenes/SampleScene.unity` (sincronizada por el builder)
- Test: `Assets/Tests/Editor/DirectionLeverBuilderTests.cs:423-474,502-528`
- Test: `Assets/Tests/Editor/SampleSceneHierarchyTests.cs:502-545`

**Interfaces:**
- Consumes: `DirectionLeverBuilder.BuildDirectionLeverPrefab()` y `DirectionLeverBuilder.SynchronizeSampleScene()`.
- Produces: desaparecen las constantes `BadgeFrontName`, `BadgeBackName`, `BadgeRightName`, `BadgeLeftName` y los hijos `Badge_3_Frente`, `Badge_4_Detras`, `Badge_1_Derecha`, `Badge_2_Izquierda`. `M_Lever_YellowBadge` se conserva porque lo usa `Joystick_Trigger`.

- [ ] **Step 1: Escribir los tests que fallan (esperan ausencia)**

En `DirectionLeverBuilderTests`, reemplazar `BuildDirectionLeverHierarchy_CreatesFourCardinalBadgesWithArrows` por:

```csharp
[Test]
public void BuildDirectionLeverHierarchy_HasNoCardinalBadges()
{
    GameObject console = null;
    try
    {
        console = DirectionLeverBuilder.BuildDirectionLeverHierarchy();
        foreach (string badge in new[] { "Badge_3_Frente", "Badge_4_Detras", "Badge_1_Derecha", "Badge_2_Izquierda" })
        {
            Assert.IsNull(console.transform.Find(badge),
                $"'{badge}' ya no debe existir: la palanca no lleva discos ni flechas amarillas");
        }
    }
    finally
    {
        if (console != null) Object.DestroyImmediate(console);
    }
}
```

En `BuildDirectionLeverPrefab_GeneratesAndSavesPrefab`, sustituir las cuatro aserciones `IsNotNull` de los badges (524-527) por `Assert.IsNull(loaded.transform.Find("Badge_3_Frente"), ...)` y sus tres hermanas con el mismo texto.

En `SampleSceneHierarchyTests`, renombrar `SampleScene_DirectionLeverConsole_HasFourCardinalBadgesWithNoColliders` a `SampleScene_DirectionLeverConsole_HasNoCardinalBadges` y sustituir el bloque `foreach` por:

```csharp
string[] badgeNames = { "Badge_3_Frente", "Badge_4_Detras", "Badge_1_Derecha", "Badge_2_Izquierda" };
foreach (string badgeName in badgeNames)
{
    Assert.IsNull(dir.Find(badgeName),
        $"DirectionLeverConsole ya no debe tener el disco amarillo '{badgeName}'");
}
```

- [ ] **Step 2: Correr los tests y verificar que fallan**

```bash
UNITY="/Applications/Unity/Unity.app/Contents/MacOS/Unity"
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testFilter "DirectionLeverBuilderTests|SampleSceneHierarchyTests" \
  -testResults Logs/badges-red.xml
python3 ~/.hermes/skills/software-development/unity-headless-tests/scripts/parse-unity-test-results.py Logs/badges-red.xml
```

Expected: FAIL en las aserciones de ausencia; los badges siguen en la jerarquía/prefab/escena.

- [ ] **Step 3: Implementar la eliminación**

En `DirectionLeverBuilder.cs`:
- Borrar las constantes `Badge*Name` (37-40).
- Borrar el bloque `// 4. Badges / Marcas cardinales...` (672-676).
- Borrar el método `CreateCardinalBadge` (852-873).
- No tocar `matYellowBadge`: sigue asignándose a `Joystick_Trigger` (732).

Verificar que no quedan referencias de producción (los literales de los tests nuevos sí aparecen):

```bash
grep -rn "BadgeFrontName\|Badge_3_Frente" Assets/Scripts
```

- [ ] **Step 4: Regenerar prefab y escena desde el builder**

Con el Editor cerrado:

```bash
UNITY="/Applications/Unity/Unity.app/Contents/MacOS/Unity"
"$UNITY" -batchmode -projectPath . -executeMethod DirectionLeverBuilder.BuildDirectionLeverPrefab \
  -quit -logFile Logs/build-direction-lever.log
grep "Prefab generado" Logs/build-direction-lever.log
"$UNITY" -batchmode -projectPath . -executeMethod DirectionLeverBuilder.SynchronizeSampleScene \
  -quit -logFile Logs/sync-sample-scene.log
grep "sincronizada y guardada" Logs/sync-sample-scene.log
grep -c "Badge_3_Frente" Assets/Prefabs/DirectionLeverConsole.prefab Assets/Scenes/SampleScene.unity
```

Expected: ambas líneas de log aparecen; `grep -c` devuelve `0` para los dos archivos.

- [ ] **Step 5: Correr los tests y verificar que pasan**

```bash
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testFilter "DirectionLeverBuilderTests|SampleSceneHierarchyTests" \
  -testResults Logs/badges-green.xml
python3 ~/.hermes/skills/software-development/unity-headless-tests/scripts/parse-unity-test-results.py Logs/badges-green.xml
```

Expected: PASS; ningún test existente de la palanca se rompe.

- [ ] **Step 6: Revisar churn y commitear**

```bash
python3 ~/.hermes/skills/software-development/unity-headless-tests/scripts/unity-asset-churn-report.py \
  Assets/Prefabs/DirectionLeverConsole.prefab Assets/Scenes/SampleScene.unity
git add Assets/Scripts/Editor/DirectionLeverBuilder.cs \
        Assets/Tests/Editor/DirectionLeverBuilderTests.cs \
        Assets/Tests/Editor/SampleSceneHierarchyTests.cs \
        Assets/Prefabs/DirectionLeverConsole.prefab Assets/Scenes/SampleScene.unity
git commit -m "feat(cabina): la palanca de dirección pierde los discos amarillos"
```

El veredicto esperado es REAL: además del churn de fileIDs, desaparecen cuatro `GameObject` con sus flechas. Si el reporte dice CHURN puro y `grep -c "Badge_3_Frente" Assets/Prefabs/DirectionLeverConsole.prefab` sigue en 1, la regeneración no corrió: repetir Step 4, no commitear el prefab viejo. No usar `git checkout --` sobre estos assets dentro de esta tarea: el objetivo es justamente que el badge desaparezca.

---

### Task 2: Lógica pura del menú de debug

**Files:**
- Create: `Assets/Scripts/Debug/DebugMenu.cs`
- Test: `Assets/Tests/Editor/DebugMenuTests.cs`

**Interfaces:**
- Produces: `enum DebugMenuEntry { Level1, Level2, Fly, Close }`; `DebugMenu(Action<int> loadMission, Action toggleFly, Func<bool> flyActive, Action close)`; `static DebugMenuEntry[] Entries`; `const string Title = "DEBUG"`; `static string EntryLabel(DebugMenuEntry entry, bool flyActive)`; `void Select(DebugMenuEntry entry)`.
- `EntryLabel` devuelve `"Nivel 1"`, `"Nivel 2"`, `flyActive ? "Salir del vuelo libre" : "Vuelo libre"`, `"Cerrar"`.
- `Select(Level1)` llama `loadMission(1)`; `Select(Level2)` llama `loadMission(2)`; `Select(Fly)` llama `toggleFly()`; `Select(Close)` llama `close()`. Cada selección dispara exactamente una acción.

- [ ] **Step 1: Escribir el test que falla**

```csharp
public class DebugMenuTests
{
    private List<int> missions;
    private int flies;
    private int closes;
    private DebugMenu menu;

    [SetUp]
    public void SetUp()
    {
        missions = new List<int>();
        flies = closes = 0;
        menu = new DebugMenu(missions.Add, () => flies++, () => flies > 0, () => closes++);
    }

    [Test]
    public void Scenario1_EntriesAndLabels()
    {
        CollectionAssert.AreEqual(new[] { "Nivel 1", "Nivel 2", "Vuelo libre", "Cerrar" },
            DebugMenu.Entries.Select(e => DebugMenu.EntryLabel(e, false)).ToArray());
        Assert.AreEqual("Salir del vuelo libre", DebugMenu.EntryLabel(DebugMenuEntry.Fly, true));
    }

    [Test]
    public void Scenario2_LevelsLoadThatMissionAndNothingElse()
    {
        menu.Select(DebugMenuEntry.Level1);
        menu.Select(DebugMenuEntry.Level2);
        CollectionAssert.AreEqual(new[] { 1, 2 }, missions);
        Assert.AreEqual(0, flies);
        Assert.AreEqual(0, closes);
    }

    [Test]
    public void Scenario3_FlyTogglesAndCloseCloses()
    {
        menu.Select(DebugMenuEntry.Fly);
        Assert.AreEqual(1, flies);
        menu.Select(DebugMenuEntry.Close);
        Assert.AreEqual(1, closes);
    }
}
```

- [ ] **Step 2: Correr y verificar que falla**

```bash
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testFilter "DebugMenuTests" -testResults Logs/debug-menu-red.xml
```

Expected: FAIL de compilación/`DebugMenu` no existe.

- [ ] **Step 3: Implementar `DebugMenu`**

Clase sin MonoBehaviour, sin dibujo: guarda los callbacks en el constructor y resuelve las etiquetas en `EntryLabel`. No conoce `GameFlow` ni `VehicleNoClipController`; solo enteros y acciones.

- [ ] **Step 4: Correr y verificar que pasa**

```bash
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testFilter "DebugMenuTests" -testResults Logs/debug-menu-green.xml
```

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Debug/DebugMenu.cs Assets/Tests/Editor/DebugMenuTests.cs
git commit -m "feat(debug): lógica del menú de niveles y vuelo libre"
```

---

### Task 3: `DebugMenuHost` y traspaso de Ctrl+Shift+N

**Files:**
- Create: `Assets/Scripts/Debug/DebugMenuHost.cs`
- Modify: `Assets/Scripts/Vehicle/VehicleNoClipController.cs:Update` y `HandleToggleInput` (144-157)
- Modify: `Assets/Scripts/UI/PauseMenuHost.cs:94-99`
- Modify: `Assets/Scripts/Editor/VehicleNoClipInstaller.cs:11` (solo el comentario)
- Test: `Assets/Tests/Editor/DebugMenuHostTests.cs`

**Interfaces:**
- Produces: `DebugMenuHost.Instance`, `bool IsOpen`, `void Toggle()`, `void Open()`, `void Close()`, `static bool CanOpen(GameFlowPhase phase, bool pauseOpen, bool startMenuOpen)`.
- `CanOpen` es true solo con `phase == Playing || phase == Idle`, `!pauseOpen` y `!startMenuOpen`.
- `VehicleNoClipController` conserva `IsActive`, `EnterNoClip()`, `ExitNoClip()`, `ToggleNoClip()`; deja de leer Ctrl+Shift+N y su `Update` solo atiende el mouse cuando `IsActive`.

- [ ] **Step 1: Escribir los tests que fallan**

```csharp
[Test]
public void CanOpen_OnlyWhilePlayingOrIdle_AndWithoutOtherMenus()
{
    Assert.IsTrue(DebugMenuHost.CanOpen(GameFlowPhase.Playing, false, false));
    Assert.IsTrue(DebugMenuHost.CanOpen(GameFlowPhase.Idle, false, false));
    Assert.IsFalse(DebugMenuHost.CanOpen(GameFlowPhase.Playing, true, false));
    Assert.IsFalse(DebugMenuHost.CanOpen(GameFlowPhase.Playing, false, true));
    foreach (GameFlowPhase p in new[] { GameFlowPhase.Celebrating, GameFlowPhase.CrashPerceiving,
                 GameFlowPhase.Defeated, GameFlowPhase.LevelCleared, GameFlowPhase.FadingOut,
                 GameFlowPhase.Loading, GameFlowPhase.FadingIn, GameFlowPhase.Finished })
        Assert.IsFalse(DebugMenuHost.CanOpen(p, false, false), p.ToString());
}

[Test]
public void OpenAndClose_FreezeAndRestoreTheGame()
{
    var go = new GameObject("DebugMenuHost_Test");
    var host = go.AddComponent<DebugMenuHost>();
    try
    {
        host.Open();
        Assert.IsTrue(host.IsOpen);
        Assert.AreEqual(0f, Time.timeScale, "el menú congela la partida");
        host.Close();
        Assert.IsFalse(host.IsOpen);
        Assert.AreEqual(1f, Time.timeScale, "cerrar devuelve el tiempo al juego");
    }
    finally { UnityEngine.Object.DestroyImmediate(go); }
}
```

Añadir también `Open_disables_the_no_clip_component_while_visible`: crear un GameObject con `Rigidbody`, `BoxCollider` y `VehicleNoClipController`, `EnterNoClip()`, `host.Open()`, assert `noClip.enabled == false`; `host.Close()`, assert `enabled == true` y `IsActive` sigue true. Destruir todo en `finally`.

- [ ] **Step 2: Correr y verificar que falla**

```bash
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testFilter "DebugMenuHostTests" -testResults Logs/debug-host-red.xml
```

- [ ] **Step 3: Implementar `DebugMenuHost`**

MonoBehaviour global con el patrón de `PauseMenuHost`:

```csharp
[DisallowMultipleComponent]
public class DebugMenuHost : MonoBehaviour
{
    public static DebugMenuHost Instance { get; private set; }
    public bool IsOpen { get; private set; }

    // Update: if (ctrl && shift && n.wasPressedThisFrame) Toggle();
    // Toggle: if (IsOpen) Close();
    //         else if (CanOpen(Phase(), PauseMenuHost.Instance?.IsOpen ?? false,
    //                          StartMenuHost.Instance?.IsOpen ?? false)) Open();
    // Open:  if (IsOpen) return;
    //        menu = new DebugMenu(LoadMission, ToggleFly, () => IsFlying, Close);
    //        IsOpen = true; Freeze(true); soltar cursor;
    //        desactivar CabinCameraLook habilitados;
    //        noClip = FindFirstObjectByType<VehicleNoClipController>();
    //        if (noClip != null) noClip.enabled = false;
    // Close: if (!IsOpen) return;
    //        IsOpen = false; Freeze(false); reactivar CabinCameraLook;
    //        if (noClip != null) noClip.enabled = true;
    // LoadMission(int m): Close(); GameFlow.EnsureExists().LoadMission?.Invoke(m);
    // ToggleFly(): Close(); noClip.ToggleNoClip();
    // IsFlying: FindFirstObjectByType<VehicleNoClipController>()?.IsActive ?? false
    // OnGUI: MenuGui.Background(); título; una fila por entrada con MenuGui.Button;
    //        pie tenue: "Ctrl+Shift+N para cerrar".
}
```

`Freeze(bool)` replica el de `PauseMenuHost` (`Time.timeScale`, `AudioListener.pause`). `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` limpia `Instance`; `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` crea el host con `DontDestroyOnLoad` solo en Play. `OnDestroy` cierra si estaba abierto. No usar Escape: la pausa ya lo usa. En `PauseMenuHost.CanPauseNow()` añadir `&& !(DebugMenuHost.Instance != null && DebugMenuHost.Instance.IsOpen)` para que Esc no abra la pausa encima.

En el test del no-clip, el vehículo de prueba es mínimo (`Rigidbody` + `BoxCollider` + `VehicleNoClipController`); llamar `EnterNoClip()` antes de `host.Open()` y destruir el GameObject en `finally`, cerrando el host primero para no dejar `Time.timeScale = 0`.

- [ ] **Step 4: Quitar la tecla del no-clip**

En `VehicleNoClipController`: borrar `HandleToggleInput()` y la llamada en `Update`. `Update` queda:

```csharp
private void Update()
{
    if (!isActive) return;
    HandleMouseLook();
}
```

Actualizar el comentario de clase y el de `VehicleNoClipInstaller` para decir que el vuelo se elige desde el menú de debug (Ctrl+Shift+N abre el menú).

- [ ] **Step 5: Correr los tests del host y del no-clip**

```bash
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testFilter "DebugMenuHostTests|VehicleNoClipControllerTests|CabinInteriorOcclusionTests" \
  -testResults Logs/debug-host-green.xml
```

Expected: PASS; los tests del vuelo siguen verdes porque llaman a `EnterNoClip`/`ExitNoClip` directamente.

- [ ] **Step 6: Commit**

```bash
git add Assets/Scripts/Debug/DebugMenuHost.cs Assets/Tests/Editor/DebugMenuHostTests.cs \
        Assets/Scripts/Vehicle/VehicleNoClipController.cs Assets/Scripts/UI/PauseMenuHost.cs \
        Assets/Scripts/Editor/VehicleNoClipInstaller.cs
git commit -m "feat(debug): Ctrl+Shift+N abre el menú de niveles y vuelo libre"
```

---

### Task 4: La música de aviso deja de dispararse por energía

**Files:**
- Modify: `Assets/Scripts/Audio/CriticalWarningMusic.cs` (constante 44-48, campo/propiedad de energía, `IsResourceCritical`, `ResolveControllers`)
- Test: `Assets/Tests/Editor/WarningMusicTests.cs:193-211,314-331,381-422`
- Nota: la referencia `energy:` que quedó serializada en `CriticalWarningMusic` dentro de `SampleScene.unity` se deja; Unity la descarta al desaparecer el campo y no se edita el YAML a mano.

**Interfaces:**
- `IsResourceCritical()` queda: false si el oxígeno murió; true solo si `oxygen.IsCritical`; false en cualquier otro caso. La energía no participa.
- Desaparecen `DefaultEnergyCriticalPercent`, `energyCriticalPercent`, `Energy` y la búsqueda de `VehicleEnergyController`.

- [ ] **Step 1: Reescribir el test para que falle con el comportamiento actual**

Sustituir `EnergyBelowTwentyPercent_CountsAsCritical` por:

```csharp
[Test]
public void LowEnergy_DoesNotPlayTheWarningMusic()
{
    using (var rig = new WarningRig())
    {
        rig.Energy.ConsumeExternal(801f);            // 1000 → 199 u = 19.9 %
        rig.Music.Poll();
        rig.Music.Tick(1f);

        Assert.AreEqual(CriticalWarningMusic.Track.None, rig.Music.ActiveTrack,
            "la energía baja ya no enciende la canción de aviso");
        Assert.IsFalse(rig.Music.OxygenSource != null && rig.Music.OxygenSource.isPlaying);
    }
}
```

Dejar por ahora la asignación `Music.Energy = Energy` en `WarningRig` para que el test falle contra el código actual.

- [ ] **Step 2: Correr y verificar que falla**

```bash
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testFilter "WarningMusicTests" -testResults Logs/warning-energy-red.xml
```

Expected: FAIL en `LowEnergy_DoesNotPlayTheWarningMusic` (Track.Resource).

- [ ] **Step 3: Quitar la energía del componente y de la prueba**

En `CriticalWarningMusic`: borrar el umbral, el campo `energy`, la propiedad `Energy` y el bloque de energía de `IsResourceCritical` y de `ResolveControllers`. Actualizar el comentario de clase (solo oxígeno y monstruo).

En `WarningMusicTests`: borrar la asignación `Music.Energy = Energy`, el campo `Energy` del `WarningRig` (y su creación/dispose) y el test `EnergyBelowTheThreshold_WithThePlayerAlreadyDead_StaysSilent`, cuyo sujeto (la energía como disparador) ya no existe; la muerte por asfixia sigue cubierta por `DeathWhileCritical_CutsTheMusic`.

- [ ] **Step 4: Correr todo el fixture y verificar que pasa**

```bash
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testFilter "WarningMusicTests" -testResults Logs/warning-energy-green.xml
```

Expected: PASS; siguen verdes oxígeno crítico, monstruo, muerte y fin de partida.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Audio/CriticalWarningMusic.cs Assets/Tests/Editor/WarningMusicTests.cs
git commit -m "fix(audio): la energía baja ya no dispara la música de aviso"
```

---

### Task 5: Palancas movibles con energía 0, sin avance ni motor

**Files:**
- Modify: `Assets/Scripts/Editor/GearLeverBuilder.cs` (tras crear el `CabinInteractable` del `Moving_Lever`)
- Modify: `Assets/Scripts/Editor/DirectionLeverBuilder.cs` (tras crear el `CabinInteractable` de `Moving_Direction_Lever` y en `SetupVehicleRootInScene`)
- Modify: `Assets/Scripts/Vehicle/VehicleMovementController.cs:320-333` (`HandleGearChanged`) y comentarios de `PropulsionEnabled`
- Modify: `Assets/Scripts/Vehicle/VehiclePowerController.cs` (comentarios de clase y de `ApplyState`)
- Modify: `Assets/Scripts/Camera/CabinCameraLook.cs` (comentarios de `ManualActionsOnly`, `CancelUnpoweredInteraction` y `BeginDrag`)
- Modify: `Assets/Prefabs/GearLeverConsole.prefab`, `Assets/Prefabs/DirectionLeverConsole.prefab`, `Assets/Scenes/SampleScene.unity` (regenerados/sincronizados)
- Test: `Assets/Tests/Editor/VehiclePowerControllerTests.cs:75-135,205-214,462-551`
- Test: `Assets/Tests/Editor/DirectionLeverBuilderTests.cs` (test de componentes)
- Test: `Assets/Tests/Editor/SampleSceneHierarchyTests.cs` (palancas en escena)

**Interfaces:**
- `CabinInteractable.WorksWithoutPower` es true en las palancas de marchas y dirección; `VehicleMovementController.PropulsionEnabled` sigue siendo la única bandera que suprime el avance.
- `HandleGearChanged(int notchIndex)` sigue actualizando `CurrentMarcha`, pero solo llama `CabinAudioController.SetMarcha` si `propulsionEnabled` es true.
- No se añade API pública nueva; los tests leen `engineRunning` por reflexión.

- [ ] **Step 1: Escribir/reescribir los tests que fallan**

En `VehiclePowerControllerTests.SetUp`, añadir los campos `private GameObject directionGO;` y `private CabinInteractable directionLever;`, marcar el mando de prueba como acción manual y crear la palanca de dirección:

```csharp
gearLever.SetWorksWithoutPower(true);
directionGO = new GameObject("DirectionLever_Test");
directionGO.transform.SetParent(vehicleGO.transform, false);
directionGO.AddComponent<BoxCollider>();
directionLever = directionGO.AddComponent<CabinInteractable>();
directionLever.ConfigurePivotDrag(Vector3.right, Vector3.forward,
    new Vector2(-0.18f, -0.18f), new Vector2(0.18f, 0.18f));
directionLever.SetWorksWithoutPower(true);
```

Reescribir las aserciones que el requerimiento invierte. Borrar los tests viejos `TheCrankIsAManualActionThatWorksWithoutPower`, `ManualActionsOnly_RejectsTheLeversAndTheScreens`, `Shutdown_CancelsADragAlreadyInProgressOnTheGearLever`, `Shutdown_SnapsTheCancelledLeverIntoItsNearestNotch` y `Shutdown_SettlesTheCancelledLeverBeforeAnnouncingTheShutdown`; su cobertura se reparte entre los tests siguientes:

```csharp
[Test]
public void TheCrankAndTheLeversWorkWithoutPower()
{
    Assert.IsTrue(crank.WorksWithoutPower);
    Assert.IsTrue(gearLever.WorksWithoutPower, "marchas se mueve con energía 0, aunque no propulse");
    Assert.IsTrue(directionLever.WorksWithoutPower, "dirección se mueve con energía 0, aunque no gire");
}

[Test]
public void ManualActionsOnly_KeepsTheGearLeverHoverableAndDraggable()
{
    Drain();
    CabinCameraLook.ResolvePointerTarget(gearGO.GetComponent<Collider>(), true,
        out CabinInteractable gear, out SensorScreen screen);
    Assert.AreSame(gearLever, gear);
    Assert.IsNull(screen);
    Assert.IsTrue(look.BeginDrag(gearLever));
}

[Test]
public void ManualActionsOnly_KeepsTheDirectionLeverHoverableAndDraggable()
{
    Drain();
    CabinCameraLook.ResolvePointerTarget(directionGO.GetComponent<Collider>(), true,
        out CabinInteractable direction, out SensorScreen screen);
    Assert.AreSame(directionLever, direction);
    Assert.IsNull(screen);
    Assert.IsTrue(look.BeginDrag(directionLever));
}
```

Reemplazar los tests que asumían cancelación:

```csharp
[Test]
public void Shutdown_KeepsADragInProgressOnTheGearLever()
{
    Assert.IsTrue(look.BeginDrag(gearLever));
    Drain();
    Assert.AreSame(gearLever, look.DraggedInteractable, "el apagado no suelta la palanca");
}

[Test]
public void Shutdown_LeavesAHeldLeverWhereThePlayerLeftIt()
{
    gearLever.SetOffset(0.15f);
    Assert.IsTrue(look.BeginDrag(gearLever));
    Drain();
    Assert.AreEqual(0.15f, gearLever.CurrentOffset, Tolerance);
}

[Test]
public void Shutdown_DoesNotFireALeverChangeWhileThePlayerHoldsTheLever()
{
    var order = new List<string>();
    gearSnapper.OnLeverChanged += _ => order.Add("lever");
    power.ShutdownChanged += _ => order.Add("shutdown");
    Assert.IsTrue(look.BeginDrag(gearLever));
    Drain();
    CollectionAssert.AreEqual(new[] { "shutdown" }, order);
}
```

Y añadir el test que demuestra que mover la palanca no propulsa ni enciende el motor. El fixture necesita `using System.Reflection;`, esta constante y este helper privado:

```csharp
private const BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;

private static void InvokeHandleGearChanged(VehicleMovementController target, int notchIndex)
{
    typeof(VehicleMovementController).GetMethod("HandleGearChanged", NonPublicInstance)
        .Invoke(target, new object[] { notchIndex });
}
```

```csharp
[Test]
public void Shutdown_GearChangeAfterShutdown_DoesNotMoveNorRestartTheEngine()
{
    if (CabinAudioController.Instance != null)
        Object.DestroyImmediate(CabinAudioController.Instance.gameObject);

    var audioGO = new GameObject("Audio_S4-02_Test");
    AudioClip clip = AudioClip.Create("engine", 4410, 1, 44100, false);
    try
    {
        var audio = audioGO.AddComponent<CabinAudioController>();
        var source = audioGO.AddComponent<AudioSource>();
        typeof(CabinAudioController).GetField("engineSource", NonPublicInstance).SetValue(audio, source);
        typeof(CabinAudioController).GetField("engineLoop", NonPublicInstance).SetValue(audio, clip);
        typeof(CabinAudioController).GetMethod("Awake", NonPublicInstance).Invoke(audio, null);

        Drain();
        InvokeHandleGearChanged(movement, 3);          // índice 3 = Marcha.Dos
        Assert.AreEqual(Marcha.Dos, movement.CurrentMarcha);
        Assert.IsFalse((bool)typeof(CabinAudioController)
            .GetField("engineRunning", NonPublicInstance).GetValue(audio),
            "el motor no puede arrancar sobre un vehículo con energía 0");

        for (int i = 0; i < 60; i++) movement.ApplyMovementStep(0.02f);
        Assert.AreEqual(0f, Horizontal(movement.Rigidbody.linearVelocity).magnitude, Tolerance);
    }
    finally
    {
        Object.DestroyImmediate(audioGO);
        Object.DestroyImmediate(clip);
    }
}
```

En `DirectionLeverBuilderTests.BuildDirectionLeverHierarchyHasRequiredComponents`, añadir:
`Assert.IsTrue(interactable.WorksWithoutPower, "La dirección se mueve con energía 0 (sin propulsar).");`

En `SampleSceneHierarchyTests`, añadir `SampleScene_GearAndDirectionLeversWorkWithoutPower`: abrir la escena y afirmar que los `CabinInteractable` de `GearLeverConsole/Moving_Lever` y `DirectionLeverConsole/Moving_Direction_Lever` tienen `WorksWithoutPower == true`.

- [ ] **Step 2: Correr y verificar que fallan**

```bash
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testFilter "VehiclePowerControllerTests|DirectionLeverBuilderTests|SampleSceneHierarchyTests" \
  -testResults Logs/levers-power-red.xml
```

Expected: FAIL en `WorksWithoutPower` y en los tests de arrastre/motor.

- [ ] **Step 3: Implementar**

En `GearLeverBuilder.BuildConsoleHierarchy`, después de configurar el `CabinInteractable` del `Moving_Lever`, llamar `interactable.SetWorksWithoutPower(true)`.

En `DirectionLeverBuilder`:
- en `BuildDirectionLeverHierarchy`, tras configurar el interactuable de `Moving_Direction_Lever`, `interactable.SetWorksWithoutPower(true)`;
- en `SetupVehicleRootInScene`, llamar `gearInteractable.SetWorksWithoutPower(true)` y `dirInteractable.SetWorksWithoutPower(true)`, seguido de `EditorUtility.SetDirty(...)` en ambos, para persistirlo en la instancia de escena (la consola de marchas es un GameObject plano, no un prefab vinculado).

En `VehicleMovementController.HandleGearChanged`, envolver el audio:

```csharp
if (propulsionEnabled && CabinAudioController.Instance != null)
    CabinAudioController.Instance.SetMarcha(currentMarcha);
```

Actualizar los comentarios de `ManualActionsOnly`, `CancelUnpoweredInteraction`, `BeginDrag`, `PropulsionEnabled` y `VehiclePowerController` para decir: con energía 0 las palancas se mueven pero no propulsan ni encienden el motor; las pantallas siguen muertas.

- [ ] **Step 4: Regenerar prefabs y escena**

```bash
UNITY="/Applications/Unity/Unity.app/Contents/MacOS/Unity"
"$UNITY" -batchmode -projectPath . -executeMethod GearLeverBuilder.BuildGearLeverPrefab \
  -quit -logFile Logs/build-gear-lever.log
"$UNITY" -batchmode -projectPath . -executeMethod DirectionLeverBuilder.BuildDirectionLeverPrefab \
  -quit -logFile Logs/build-direction-lever.log
"$UNITY" -batchmode -projectPath . -executeMethod DirectionLeverBuilder.SynchronizeSampleScene \
  -quit -logFile Logs/sync-sample-scene.log
grep -h "generado\|sincronizada" Logs/build-gear-lever.log Logs/build-direction-lever.log Logs/sync-sample-scene.log
```

Verificar en la escena que `worksWithoutPower: 1` aparece en los dos interactuables:

```bash
grep -n "worksWithoutPower: 1" Assets/Scenes/SampleScene.unity
```

Expected: al menos dos coincidencias (marchas y dirección).

- [ ] **Step 5: Correr los tests y verificar que pasan**

```bash
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testFilter "VehiclePowerControllerTests|DirectionLeverBuilderTests|SampleSceneHierarchyTests" \
  -testResults Logs/levers-power-green.xml
python3 ~/.hermes/skills/software-development/unity-headless-tests/scripts/parse-unity-test-results.py Logs/levers-power-green.xml
```

Expected: PASS. El test del motor falla sin el guard de `propulsionEnabled` (el motor queda `engineRunning = true`).

- [ ] **Step 6: Churn, suite completa y commit**

```bash
python3 ~/.hermes/skills/software-development/unity-headless-tests/scripts/unity-asset-churn-report.py \
  Assets/Prefabs/GearLeverConsole.prefab Assets/Prefabs/DirectionLeverConsole.prefab Assets/Scenes/SampleScene.unity
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testResults Logs/full-editmode.xml
python3 ~/.hermes/skills/software-development/unity-headless-tests/scripts/parse-unity-test-results.py Logs/full-editmode.xml
```

Comparar los nombres de tests fallidos contra el baseline (deben ser solo los rojos preexistentes; ningún nombre nuevo). Commit con rutas explícitas:

```bash
git add Assets/Scripts/Editor/GearLeverBuilder.cs Assets/Scripts/Editor/DirectionLeverBuilder.cs \
        Assets/Scripts/Vehicle/VehicleMovementController.cs Assets/Scripts/Vehicle/VehiclePowerController.cs \
        Assets/Scripts/Camera/CabinCameraLook.cs \
        Assets/Tests/Editor/VehiclePowerControllerTests.cs \
        Assets/Tests/Editor/DirectionLeverBuilderTests.cs \
        Assets/Tests/Editor/SampleSceneHierarchyTests.cs \
        Assets/Prefabs/GearLeverConsole.prefab Assets/Prefabs/DirectionLeverConsole.prefab \
        Assets/Scenes/SampleScene.unity
git commit -m "feat(cabina): las palancas responden con energía 0 sin propulsar"
```

---

### Task 6: Montaje de la palanca de marchas en la ranura

**Files:**
- Modify: `Assets/Scripts/Editor/GearLeverBuilder.cs` (nuevo `EnsureLeverMount`)
- Modify: `Assets/Scripts/Editor/DirectionLeverBuilder.cs` (`SetupVehicleRootInScene` llama al montaje sobre la instancia de escena)
- Modify: `Assets/Prefabs/GearLeverConsole.prefab` (regenerado con el montaje)
- Modify: `Assets/Scenes/SampleScene.unity` (sincronizada con el montaje)
- Test: `Assets/Tests/Editor/GearLeverMountTests.cs`
- Test: `Assets/Tests/Editor/SampleSceneHierarchyTests.cs` (escena y prefab)

**Interfaces:**
- Produce: `GearLeverBuilder.EnsureLeverMount(Transform movingLever) -> void`. Idempotente: si ya existe `Lever_Mount`, retorna. Crea bajo `movingLever` un grupo `Lever_Mount` con:
  - `Mount_Base`: cubo 0.040 × 0.014 × 0.040, local y = -0.030, `M_Lever_Housing`.
  - `Mount_Sleeve`: cilindro diámetro 0.034, alto 0.026, local y = -0.008, `M_Lever_Housing`.
  - `Mount_Collar`: cilindro diámetro 0.038, alto 0.008, local y = 0.006, `M_Lever_Bezel`.
  - `Mount_Bolt_FL/FR/RL/RR`: cilindros 0.010 × 0.004 × 0.010 en x/z = ±0.015, y = -0.026, `M_Lever_Bezel`.
- El montaje cuelga de `Moving_Lever`, así que acompaña a la palanca y rodea el vástago en todo su recorrido; la ranura y las placas existentes de la consola quedan intactas.
- No se toca `Lever_Shaft`, `Lever_Handle`, `Position_Pointer`, `Slot_Recess` ni sus materiales.
- Materiales: `M_Lever_Housing` y `M_Lever_Bezel`; ningún asset nuevo.

- [ ] **Step 1: Escribir los tests que fallan**

En `GearLeverMountTests`:

```csharp
[Test]
public void EnsureLeverMount_IsIdempotent()
{
    var moving = new GameObject("Moving_Lever");
    try
    {
        GearLeverBuilder.EnsureLeverMount(moving.transform);
        GearLeverBuilder.EnsureLeverMount(moving.transform);
        Assert.AreEqual(1, moving.GetComponentsInChildren<Transform>().Count(t => t.name == "Lever_Mount"));
    }
    finally
    {
        Object.DestroyImmediate(moving);
    }
}

[Test]
public void BuildConsoleHierarchy_HasLeverMountAtTheSlot()
{
    GameObject console = null;
    try
    {
        console = GearLeverBuilder.BuildConsoleHierarchy();
        Transform moving = console.transform.Find("Moving_Lever");
        Transform mount = moving.Find("Lever_Mount");
        Assert.IsNotNull(mount, "la palanca necesita su montaje en la ranura");
        Assert.IsNotNull(mount.Find("Mount_Base"));
        Assert.IsNotNull(mount.Find("Mount_Sleeve"));
        Assert.IsNotNull(mount.Find("Mount_Collar"));
        Assert.AreEqual(0, mount.GetComponentsInChildren<Collider>().Length, "el montaje no debe bloquear el arrastre");
        Assert.AreEqual("M_Lever_Housing", mount.Find("Mount_Sleeve").GetComponent<Renderer>().sharedMaterial.name);
        Assert.AreEqual("M_Lever_Bezel", mount.Find("Mount_Collar").GetComponent<Renderer>().sharedMaterial.name);

        float baseTop = moving.localPosition.y + mount.Find("Mount_Base").localPosition.y + 0.007f;
        Assert.That(baseTop, Is.InRange(0.020f, 0.035f),
            "la base del montaje debe apoyarse en la ranura/bezel, no flotar");
        Assert.AreEqual(-0.025f, moving.Find("Position_Pointer").localPosition.x, 1e-4f,
            "el montaje no mueve el puntero existente");
    }
    finally
    {
        if (console != null) Object.DestroyImmediate(console);
    }
}
```

En `SampleSceneHierarchyTests`, añadir `SampleScene_GearLeverConsoleHasLeverMount`, que abra la escena y afirme que `GearLeverConsole/Moving_Lever/Lever_Mount` existe con `Mount_Base`, `Mount_Sleeve` y `Mount_Collar`, sin `Collider`, y que `Position_Pointer.localPosition.x` sigue en -0.025.

En `Prefabs_DirectionLeverConsoleAndGearLeverConsole_AreConsistentAndSavedOnDisk`, añadir:
`Assert.IsNotNull(gearMoving.Find("Lever_Mount"), "GearLeverConsole.prefab debe contener el montaje Lever_Mount");`

- [ ] **Step 2: Correr y verificar que fallan**

```bash
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testFilter "GearLeverMountTests|SampleSceneHierarchyTests" \
  -testResults Logs/lever-mount-red.xml
```

Expected: FAIL; no existe `EnsureLeverMount` ni `Lever_Mount`.

- [ ] **Step 3: Implementar el montaje**

En `GearLeverBuilder`:

```csharp
public static void EnsureLeverMount(Transform movingLever)
{
    if (movingLever == null || movingLever.Find("Lever_Mount") != null) return;

    Material housing = AssetDatabase.LoadAssetAtPath<Material>(MatHousingPath);
    Material bezel = AssetDatabase.LoadAssetAtPath<Material>(MatBezelPath);

    GameObject mount = new GameObject("Lever_Mount");
    mount.transform.SetParent(movingLever, false);
    mount.transform.localPosition = Vector3.zero;
    mount.transform.localRotation = Quaternion.identity;

    CreateSubPlate(mount.transform, "Mount_Base", new Vector3(0f, -0.030f, 0f), new Vector3(0.040f, 0.014f, 0.040f), housing);
    CreateMountCylinder(mount.transform, "Mount_Sleeve", new Vector3(0f, -0.008f, 0f), 0.034f, 0.026f, housing);
    CreateMountCylinder(mount.transform, "Mount_Collar", new Vector3(0f, 0.006f, 0f), 0.038f, 0.008f, bezel);
    CreateMountCylinder(mount.transform, "Mount_Bolt_FL", new Vector3(-0.015f, -0.026f, 0.015f), 0.010f, 0.004f, bezel);
    CreateMountCylinder(mount.transform, "Mount_Bolt_FR", new Vector3(0.015f, -0.026f, 0.015f), 0.010f, 0.004f, bezel);
    CreateMountCylinder(mount.transform, "Mount_Bolt_RL", new Vector3(-0.015f, -0.026f, -0.015f), 0.010f, 0.004f, bezel);
    CreateMountCylinder(mount.transform, "Mount_Bolt_RR", new Vector3(0.015f, -0.026f, -0.015f), 0.010f, 0.004f, bezel);
}
```

`CreateMountCylinder(parent, name, localPos, diameter, height, mat)` crea un `PrimitiveType.Cylinder`, escala `(diameter, height, diameter)` y le destruye el `Collider` con `SafeDestroyCollider`.

Llamarlo:
- en `BuildConsoleHierarchy`, después de crear `Moving_Lever` (tras el vástago, línea 209);
- en `DirectionLeverBuilder.SetupVehicleRootInScene`, dentro del bloque `if (gearMoving != null)`, `GearLeverBuilder.EnsureLeverMount(gearMoving)`. Hace falta porque `GearLeverConsole` en `SampleScene` es un GameObject plano y no hereda los cambios del prefab.

No mover ni tocar `Position_Pointer`, `Lever_Shaft`, `Lever_Handle` ni sus materiales.

- [ ] **Step 4: Regenerar prefab y escena**

```bash
UNITY="/Applications/Unity/Unity.app/Contents/MacOS/Unity"
"$UNITY" -batchmode -projectPath . -executeMethod GearLeverBuilder.BuildGearLeverPrefab \
  -quit -logFile Logs/build-gear-lever-mount.log
"$UNITY" -batchmode -projectPath . -executeMethod DirectionLeverBuilder.SynchronizeSampleScene \
  -quit -logFile Logs/sync-lever-mount.log
grep -h "generado\|sincronizada" Logs/build-gear-lever-mount.log Logs/sync-lever-mount.log
grep -c "Lever_Mount" Assets/Prefabs/GearLeverConsole.prefab Assets/Scenes/SampleScene.unity
```

Expected: logs correctos y al menos una coincidencia de `Lever_Mount` en prefab y escena.

- [ ] **Step 5: Correr los tests y verificar que pasan**

```bash
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testFilter "GearLeverMountTests|DirectionLeverBuilderTests|SampleSceneHierarchyTests" \
  -testResults Logs/lever-mount-green.xml
python3 ~/.hermes/skills/software-development/unity-headless-tests/scripts/parse-unity-test-results.py Logs/lever-mount-green.xml
```

Expected: PASS; el montaje rodea el vástago, no tiene Collider, el puntero no se movió y las pruebas existentes de las palancas siguen verdes.

- [ ] **Step 6: Churn y commit**

```bash
python3 ~/.hermes/skills/software-development/unity-headless-tests/scripts/unity-asset-churn-report.py \
  Assets/Prefabs/GearLeverConsole.prefab Assets/Scenes/SampleScene.unity
git add Assets/Scripts/Editor/GearLeverBuilder.cs \
        Assets/Scripts/Editor/DirectionLeverBuilder.cs \
        Assets/Tests/Editor/GearLeverMountTests.cs \
        Assets/Tests/Editor/SampleSceneHierarchyTests.cs \
        Assets/Prefabs/GearLeverConsole.prefab Assets/Scenes/SampleScene.unity
git commit -m "feat(cabina): montaje de la palanca de marchas en la ranura"
```

---

## Nota de ejecución

La Editor de Unity del usuario está abierta con el proyecto. Las corridas batchmode fallan si el lockfile está presente: pedirle que cierre el Editor (y el Hub) antes de los pasos de regeneración/tests, o ejecutarlos desde el Test Runner del Editor. No borrar el lockfile a la fuerza.