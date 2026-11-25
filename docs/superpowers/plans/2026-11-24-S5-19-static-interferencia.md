# S5-19 — La estática de interferencia: cuando el monstruo te quita los ojos

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que la estática de la UI (`ui_static.wav`) suene en bucle mientras el monstruo está cerca de la cabina y corte en cuanto se aleja, por encima del ambiente y del motor y por debajo de los avisos críticos.

**Architecture:** Un `AudioSource` dedicado y en bucle dentro de `CabinAudioController` (mismo patrón que el zumbido fluorescente y el radar: fuente propia, no `PlayOneShot`), gobernado por `SetInterference(bool)`. Un `MonsterInterferenceWatcher` lee la distancia monstruo↔vehículo y llama a `SetInterference`; es el único punto que decide "cerca". El clip se cablea en la escena con un instalador `[MenuItem]` re-ejecutable, nunca editando el YAML a mano.

**Tech Stack:** Unity 6000.0.83f1, C#, `AudioSource`/`AudioMixerGroup` (grupo `SFX` de `RoverAudioMixer.mixer`), NUnit EditMode.

**Spec:** `~/Documents/rover-dive/user-stories/s5.md` § S5-19 (líneas 2190–2290). GDD Sección 12 («Interferencia / Fallo»): «Cuando el monstruo interfiere o está cerca de la cabina.»

## Global Constraints

- Stack Audio; Épica M-05; Sprint S5; 1 SP; Asignado Noé; Revisor Tobias. Rama `feature/S5-19-static-interferencia` (base `main`).
- **Máximo 2 SP por HU** (SCRUM.md). Esta HU es 1 SP: no crece.
- **La HU es autosuficiente**: los IDs de otras HUs solo viven en `Bloqueada por` / `Desbloquea a` / `Alcance (Fuera)`; nunca en el cuerpo.
- **No ensuciar con historial de otras tareas**: solo dependencias reales.
- **Regla 1 (negocio):** el clip acompaña a la interferencia y dura lo que dura el evento, no más.
- **Regla 2:** la estática no sustituye al aviso crítico ni a la alarma.
- **Regla 3:** su volumen va por encima del ambiente y del motor mientras dura.
- **Regla 4:** esta HU no cambia cuándo ni cómo interfiere el monstruo; solo le pone sonido.
- **Clip:** `Assets/Audio/UI/ui_static.wav` (mono, 44.1 kHz, PCM, 12.0 s). Es el mismo archivo que usa la UI; **no** se toca `NoSignalScreenView` (esa es la estática de la pantalla «SIN SEÑAL», otra cosa).
- **Instalador re-ejecutable, no YAML a mano** (un merge ya dejó una vez un mando fuera de la escena).
- **`.meta` obligatorio** en todo archivo nuevo (`.cs`, `.wav`); `git status` limpio antes de stagear.
- **Pruebas EditMode por cableado, no por audio audible** (en batchmode no hay dispositivo de salida): se verifica qué fuente, qué clip, `loop`, volumen relativo y grupo del mixer.

## Review Focus

Estas cinco clases de entrada/fallo las implica la historia pero ningún test las cubre aún; cada una se ancla a la tarea que dueña el código, con el estilo de pasos de esa tarea.

1. **Monstruo presente pero sin vehículo en escena** (p. ej. nivel tutorial): no debe sonar estática ni lanzar excepción. → Task 3.
2. **Sin `CabinAudioController` en escena** (tests, escena de pruebas): el watcher no debe romper el juego. → Task 3.
3. **Monstruo justo en el borde del radio**: el borde exacto cuenta como «cerca» (mismo criterio que `ProvisionalEnemyReaction`: «el borde exacto cuenta como dentro»). → Task 3.
4. **La interferencia termina con la estática sonando**: la estática corta, no se queda sonando ni hace fade largo. → Task 2.
5. **Reentrada rápida en el radio (jitter en el borde)**: no se encima otra voz; una sola fuente en serie. → Task 2.

---

### Task 1: Clip del diseño + instalador de escena

**Files:**
- Create: `Assets/Scripts/Editor/InterferenceStaticInstaller.cs`
- Create: `Assets/Scripts/Editor/InterferenceStaticInstaller.cs.meta`
- Test: `Assets/Tests/Editor/InterferenceStaticTests.cs`

**Interfaces:**
- Consumes: `CabinAudioController` (campo serializado `staticInterferenceClip`, aún sin declarar — Task 2 lo declara; el instalador lo busca por nombre y falla con log claro si no está).
- Produces: `InterferenceStaticInstaller.ClipPath` (const `string` = `"Assets/Audio/UI/ui_static.wav"`); `public static CabinAudioController InstallInScene(Scene scene)`; `public static void ConfigureClip()`; `[MenuItem("Tools/Rover-Dive/Audio/Instalar estática de interferencia")] public static void InstallInSampleScene()`.

- [ ] **Step 1: Escribe el test que falla (formato del clip + asignación en escena)**

```csharp
[Test]
public void DesignClip_ExistsAsMonoPcmAudio44k()
{
    AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(InterferenceStaticInstaller.ClipPath);
    Assert.IsNotNull(clip, "Falta " + InterferenceStaticInstaller.ClipPath);
    Assert.AreEqual(1, clip.channels, "mono");
    Assert.AreEqual(44100, clip.frequency, "44.1 kHz");
    Assert.Greater(clip.length, 8f, "la estática del diseño dura 12 s, no es un tick");
}

[Test]
public void SampleScene_HasTheStaticClipAssignedToTheAudioManager()
{
    string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
    string guid = AssetDatabase.AssetPathToGUID(InterferenceStaticInstaller.ClipPath);
    Assert.AreNotEqual(string.Empty, guid, InterferenceStaticInstaller.ClipPath);
    Assert.That(sceneYaml, Does.Contain("guid: " + guid), "staticInterferenceClip sin asignar en la escena");
}
```

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "InterferenceStaticTests"`
Expected: FAIL — `InterferenceStaticInstaller` no existe (error de compilación) o `staticInterferenceClip` sin asignar.

- [ ] **Step 3: Implementa `InterferenceStaticInstaller` siguiendo el patrón de `RadarSoundInstaller`**

`ConfigureClip()`: idempotente, deja `loadType = DecompressOnLoad`, `compressionFormat = PCM`, `sampleRateSetting = OverrideSampleRate`, `sampleRateOverride = 44100`, `preloadAudioData = true`, `forceToMono = true`, `loadInBackground = false`, `SaveAndReimport()`.
`InstallInScene(Scene)`: carga el clip, hace `FindFirstObjectByType<CabinAudioController>()`, y con `SerializedObject` asigna `FindProperty("staticInterferenceClip").objectReferenceValue = clip`; `ApplyModifiedProperties()`; `EditorUtility.SetDirty(audio)`. Devuelve el controller o `null` con `Debug.LogError` si falta el clip o el controller.
`InstallInSampleScene()`: `ConfigureClip()`, abre `Assets/Scenes/SampleScene.unity`, llama `InstallInScene`, `MarkSceneDirty` + `SaveScene`.

- [ ] **Step 4: Corre el test y verifica que pasa**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "InterferenceStaticTests"`
Expected: PASS (los dos tests de Task 1).

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Editor/InterferenceStaticInstaller.cs Assets/Scripts/Editor/InterferenceStaticInstaller.cs.meta Assets/Tests/Editor/InterferenceStaticTests.cs Assets/Tests/Editor/InterferenceStaticTests.cs.meta
git commit -m "feat(S5-19): clip de estática + instalador de escena"
```

---

### Task 2: `CabinAudioController.SetInterference(bool)` — fuente dedicada en bucle

**Files:**
- Modify: `Assets/Scripts/Audio/CabinAudioController.cs`
- Test: `Assets/Tests/Editor/InterferenceStaticTests.cs`

**Interfaces:**
- Consumes: `staticInterferenceClip` (AudioClip, asignado por Task 1), `sfxGroup` (AudioMixerGroup).
- Produces: `public void SetInterference(bool active)`; `public float InterferenceVolume => interferenceVolume;` (default `0.75f`); campos privados `AudioSource interferenceSource`, `Coroutine interferenceFadeCo`, `AudioClip staticInterferenceClip`, `float interferenceVolume = 0.75f`.

- [ ] **Step 1: Escribe los tests que fallan (bucle, corte, una voz, volumen, grupo)**

```csharp
[Test]
public void InterferenceActive_PlaysTheDesignClipInLoop_AboveEngineAndBelowAlerts()
{
    var go = new GameObject("Audio_S5-19_Test");
    var c = go.AddComponent<CabinAudioController>();
    AssignStaticClip(c, LoadDesignClip());

    c.SetInterference(true);
    AudioSource v = InterferenceVoice(c);
    Assert.IsNotNull(v, "activar debe prender la voz de la estática");
    Assert.AreEqual(LoadDesignClip(), v.clip, "debe sonar el clip del diseño");
    Assert.IsTrue(v.loop, "la estática es un bucle mientras dura la interferencia");
    Assert.AreEqual(c.InterferenceVolume, v.volume, 1e-3f);
    Assert.Greater(c.InterferenceVolume, ReadVolume(c, "engineVolume"), "por encima del motor");
    Assert.Greater(c.InterferenceVolume, ReadVolume(c, "ambientVolume"), "por encima del ambiente");
    Assert.Less(c.InterferenceVolume, ReadVolume(c, "alarmVolume"), "por debajo de la alarma");
    Assert.Less(c.InterferenceVolume, ReadVolume(c, "deathVolume"), "por debajo de la muerte");
    Object.DestroyImmediate(go);
}

[Test]
public void InterferenceEnds_StopsTheStatic_InsteadOfRinging()
{
    var go = new GameObject("Audio_S5-19_Test");
    var c = go.AddComponent<CabinAudioController>();
    AssignStaticClip(c, LoadDesignClip());

    c.SetInterference(true);
    c.SetInterference(false);
    AudioSource v = InterferenceVoice(c);
    Assert.IsFalse(v.isPlaying, "al terminar la interferencia la estática corta");
    Object.DestroyImmediate(go);
}

[Test]
public void ReenteringTheRadius_ReusesOneVoice_AndNeverStacks()
{
    var go = new GameObject("Audio_S5-19_Test");
    var c = go.AddComponent<CabinAudioController>();
    AssignStaticClip(c, LoadDesignClip());

    c.SetInterference(true);
    AudioSource first = InterferenceVoice(c);
    c.SetInterference(false);
    c.SetInterference(true);   // reentrada rápida (jitter en el borde)
    Assert.AreSame(first, InterferenceVoice(c), "una sola voz en serie");
    Assert.AreEqual(1, CountSourcesUsing(c, LoadDesignClip()), "no se encima otra voz");
    Object.DestroyImmediate(go);
}

[Test]
public void InterferenceSource_RoutesToTheSfxGroup_LikeTheRestOfTheInterface()
{
    var root = new GameObject("Root");
    var c = NewAudioController(root);
    AssignStaticClip(c, LoadDesignClip());
    var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/RoverAudioMixer.mixer");
    AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
    AssignSfxGroup(c, groups[0]);

    c.SetInterference(true);
    AudioSource v = InterferenceVoice(c);
    Assert.AreEqual(groups[0], v.outputAudioMixerGroup, "debe ir al grupo SFX");
    Assert.AreEqual(0f, v.spatialBlend, 1e-3f, "es un sonido de interfaz, no del mundo");
    Object.DestroyImmediate(root);
}
```

- [ ] **Step 2: Corre los tests y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "InterferenceStaticTests"`
Expected: FAIL — `SetInterference` / `InterferenceVolume` no existen.

- [ ] **Step 3: Implementa en `CabinAudioController`**

Añade el bloque `[Header("Estática de interferencia (S5-19)")]` con `staticInterferenceClip`, `interferenceSource`, `interferenceVolume = 0.75f`, `interferenceFadeCo`. `SetInterference(bool active)`: si `active` y hay clip → `EnsureInterferenceSource()`, `Stop()` previo, `clip`, `loop = true`, `volume = interferenceVolume`, `Play()`; si `!active` y la fuente existe → `Stop()` (corte en seco, Regla 1: dura lo que dura el evento). `EnsureInterferenceSource()` idempotente, `SetupSource(..., sfxGroup, false)` y luego `loop = true`. `InterferenceVolume` getter público. No uses `PlayOneShot` (mezcla voces y no se puede cortar).

- [ ] **Step 4: Corre los tests y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "InterferenceStaticTests"`
Expected: PASS (tests de Task 1 + Task 2).

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Audio/CabinAudioController.cs Assets/Tests/Editor/InterferenceStaticTests.cs Assets/Tests/Editor/InterferenceStaticTests.cs.meta
git commit -m "feat(S5-19): SetInterference en CabinAudioController (bucle dedicado)"
```

---

### Task 3: `MonsterInterferenceWatcher` — el gancho de cercanía

**Files:**
- Create: `Assets/Scripts/Monster/MonsterInterferenceWatcher.cs`
- Create: `Assets/Scripts/Monster/MonsterInterferenceWatcher.cs.meta`
- Test: `Assets/Tests/Editor/InterferenceStaticTests.cs`

**Interfaces:**
- Consumes: `CabinAudioController.Instance?.SetInterference(bool)`; `MonsterController.CurrentPosition` (Vector3); `VehicleMovementController` ( MonoBehaviour, se resuelve por `FindFirstObjectByType`).
- Produces: `public void Evaluate()`; `public static bool IsWithinCabin(Vector3 monster, Vector3 vehicle, float radius)`; campo serializado `float interferenceRadius = 15f`; `public float InterferenceRadius { get; set; }`.

- [ ] **Step 1: Escribe los tests que fallan (los 3 Review Focus de Task 3)**

```csharp
[Test]
public void MonsterInsideRadius_TurnsTheStaticOn()
{
    var root = new GameObject("Root");
    var c = NewAudioController(root);
    AssignStaticClip(c, LoadDesignClip());
    var w = NewWatcher(root, monster: new Vector3(5f, 0f, 0f), vehicle: Vector3.zero, radius: 15f);
    w.Evaluate();
    Assert.IsTrue(InterferenceVoice(c).isPlaying, "monstruo dentro del radio → estática");
    Object.DestroyImmediate(root);
}

[Test]
public void MonsterOutsideRadius_TurnsTheStaticOff()
{
    var root = new GameObject("Root");
    var c = NewAudioController(root);
    AssignStaticClip(c, LoadDesignClip());
    var w = NewWatcher(root, monster: new Vector3(50f, 0f, 0f), vehicle: Vector3.zero, radius: 15f);
    w.Evaluate();
    Assert.IsFalse(HasVoice(c), "monstruo fuera del radio → sin estática");
    Object.DestroyImmediate(root);
}

[Test]
public void MonsterExactlyAtTheRadius_CountsAsNear()
{
    Assert.IsTrue(MonsterInterferenceWatcher.IsWithinCabin(
        new Vector3(15f, 0f, 0f), Vector3.zero, 15f), "el borde exacto cuenta como dentro");
}

[Test]
public void NoMonsterInScene_StaysSilent_AndDoesNotThrow()
{
    var root = new GameObject("Root");
    NewAudioController(root);   // hay audio, pero no hay monstruo
    var w = NewWatcher(root, monster: null, vehicle: Vector3.zero, radius: 15f);
    Assert.DoesNotThrow(w.Evaluate);
    Object.DestroyImmediate(root);
}

[Test]
public void NoAudioController_EvaluateDoesNotThrow()
{
    ClearSingleton();
    var root = new GameObject("Root");
    var w = NewWatcher(root, monster: new Vector3(1f, 0f, 0f), vehicle: Vector3.zero, radius: 15f);
    Assert.DoesNotThrow(w.Evaluate);
    Object.DestroyImmediate(root);
}
```

- [ ] **Step 2: Corre los tests y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "InterferenceStaticTests"`
Expected: FAIL — `MonsterInterferenceWatcher` no existe.

- [ ] **Step 3: Implementa `MonsterInterferenceWatcher`**

`IsWithinCabin(monster, vehicle, radius)`: compara distancias al cuadrado (evita la raíz); `<= radius²` cuenta como dentro (borde exacto = dentro). `Evaluate()`: resuelve `MonsterController` y `VehicleMovementController` por `FindFirstObjectByType` si no están asignados; si falta cualquiera de los dos → `CabinAudioController.Instance?.SetInterference(false)` y regresa (Review Focus 1 y 2); si ambos existen → `SetInterference(IsWithinCabin(monster.CurrentPosition, vehicle.transform.position, interferenceRadius))`. `Update()` llama `Evaluate()`. `interferenceRadius` serializado con default `15f` (valor provisional de calibración; el radio definitivo es de la lógica de interferencia, fuera de alcance).

- [ ] **Step 4: Corre los tests y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "InterferenceStaticTests"`
Expected: PASS (toda la clase).

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Monster/MonsterInterferenceWatcher.cs Assets/Scripts/Monster/MonsterInterferenceWatcher.cs.meta Assets/Tests/Editor/InterferenceStaticTests.cs Assets/Tests/Editor/InterferenceStaticTests.cs.meta
git commit -m "feat(S5-19): watcher de cercanía que dispara la estática"
```

---

## Nota de decisión (el disparador que la HU da por hecho no existe)

La HU asume «el juego ya avisa cuándo el monstruo interfiere o está cerca de la cabina». **Ese aviso no existe en el código**: el único evento del monstruo es `MonsterController.TurnStarted` (al abrir turno), `MonsterController` explícitamente no implementa `IEnemyReaction`, y las Reacciones 1–5 (S5-03/S5-04) aún no existen. La HU pone «la lógica de interferencia y de cercanía» **fuera de alcance**.

Decisión tomada (el PM no respondió la consulta a tiempo; se documenta para que la ratifique o la cambie): **Opción A** — el `MonsterInterferenceWatcher` deriva la cercanía de forma **solo lectura** (distancia monstruo↔vehículo) y llama a `SetInterference`. **Es lógica provisional, no la interferencia real**: no crea lógica de interferencia nueva ni toca `MonsterController`; cuando llegue S5-03/S5-04 con el aviso real, ese aviso reemplaza a este watcher sin tocar el audio (se borra el watcher y se engancha el audio al evento definitivo). Alternativas descartadas: (B) un `InterferenceWatcher` con evento propio cruza a «lógica de cercanía»; (C) enganchar al marcador del Sensor Trasero ata la estática a un solo sensor y a que el jugador mire esa pantalla.

## Fuera de alcance

- Los sonidos del monstruo (caminar, abollar, interacción, muerte): S5-10.
- Los sonidos de las pantallas de sensores y de los minijuegos: S5-16/17/18/20.
- La lógica de interferencia y de cercanía del monstruo (Reacciones 1–5): S5-03/S5-04.
- La mezcla final del juego.
- `NoSignalScreenView` (estática de la pantalla «SIN SEÑAL»): es otro sonido, no se toca.

## Verificación

- `InterferenceStaticTests`: toda la clase en verde (EditMode).
- Suite EditMode completa: comparar contra el merge-base (`git archive` + misma suite) y atribuir cualquier rojo preexistente antes de darlo por propio.
- `git status` limpio tras el run (el batchmode re-serializa `.mat`/`.prefab`/`.unity`; restaurar con `git checkout -- <paths>` y stagear solo lo de la HU).