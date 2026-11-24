# S5-20 — Los cuatro avisos de los minijuegos: clic, acierto, error y reinicio — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que los minijuegos de los sensores suenen: un clic al pulsar un control, un acierto al resolver, un error al fallar y un reinicio cuando el minijuego vuelve a empezar, los cuatro con el mismo volumen de interfaz y sin encimarse nunca.

**Architecture:** Los minijuegos ya deciden sus resultados (`PatternStrokeOutcome`, `CellSelectionOutcome`, `Solved`) pero no anuncian el clic, el fallo ni el reinicio. `ISensorMinigame` gana tres eventos (`Clicked`, `Failed`, `Restarted`) que cada minijuego dispara donde ya toma esa decisión, sin cambiar ninguna regla. `MinigameUiAudio` traduce esos eventos (más el `Solved` existente) a cuatro avisos y los entrega por el puerto `IUiCueSink`; `SensorScreen` lo engancha al resolver su minijuego, igual que ya engancha `Solved`. `CabinAudioController` es el único dueño del audio: cuatro clips, un `uiVolume` por debajo de la alarma crítica y **una sola voz en serie** (`UiCueQueue`) que reproduce un aviso a la vez, así el error y el reinicio se oyen por separado.

**Tech Stack:** Unity 6 (6000.0.83f1) · C# · NUnit (EditMode) · `AudioSource`/`AudioMixerGroup` · ffmpeg para convertir los clips · `unity` CLI 1.0.0 para la suite.

**Spec:** HU S5-20 (Épica M-05) en `~/Documents/rover-dive/user-stories/s5.md`; GDD Sección 12 citado en `~/Documents/rover-dive/concept-definition.md:923` (los cuatro enlaces del diseño). Rama `feature/S5-20-avisos-minijuegos-sensores`, base `main`.

## Global Constraints

- Unity 6000.0.83f1. No se agregan paquetes ni se toca `Packages/manifest.json`.
- Los cuatro clips son los del diseño, convertidos a **mono, 44.1 kHz, PCM de 16 bits**. Importados con `loadType = DecompressOnLoad`, `compressionFormat = PCM`, `preloadAudioData = true`, `forceToMono = true`. No se recortan, ni se aceleran, ni se les cambia el tono.
- Volumen único `uiVolume = 0.7`, por debajo de la alarma crítica (`alarmVolume = 0.85`), del impacto (`0.9`) y de la muerte (`1.0`). Los cuatro comparten ese único valor: no hay volumen por aviso.
- **Una sola voz, en serie.** Los avisos se encolan y suenan uno tras otro; nunca se enciman. Todos pasan por el `sfxGroup` y por un `AudioSource` 2D (`spatialBlend = 0`).
- Ningún clip queda en bucle (`loop = false`) ni se repite solo: un evento = un aviso.
- **Esta HU no cambia las reglas, la duración ni la cancelación de los minijuegos.** Los eventos son observables: no alteran ningún `return`, contador ni orden de llamadas existente.
- No se toca el audio de otras pantallas (radar, fluorescente, pozo, estática), ni la música, ni el aviso crítico, ni la mezcla final.
- Todo lo que llega a `SampleScene` entra por un `[MenuItem]` re-ejecutable, nunca editando el YAML a mano (misma razón que `VehiclePowerInstaller`).
- El Editor debe estar **cerrado** para la suite (`unity editors running`). El CLI instalado es `unity` 1.0.0: `unity test-runner` ya no existe, el comando es `unity test --mode EditMode`.

## Decisiones de producto

| Pregunta | Decisión |
|---|---|
| ¿Cuándo suena el acierto? | **Solo al resolver** (evento `Solved`). El clip es un jingle de 2.23 s; por paso correcto encadenaría ~7 s en el patrón del Izquierdo y taparía los avisos siguientes. Decidido por PM. |
| Clic y resultado en el mismo frame | **Una sola voz en serie.** Suena el clic (0.12 s) y el resultado entra enseguida; nunca se cortan ni se superponen. Decidido por PM. |
| ¿El Sensor Frente tiene error? | No: su trazado bloqueado marca X pero el intento **se resuelve** igual (S3-05). Su reinicio es el descarte del resultado (`CancelResult`), que ya abre un intento nuevo. El error lo ejercen Izquierdo y Trasero. |
| ¿Encolar o cortar? | Encolar (FIFO). Con corte, el reinicio (0.098 s) nacería en el mismo frame que el error (0.144 s) y lo dejaría inaudible: el Criterio 3 pide oírlos por separado. |
| Jugador encadenando fallos | Tope de 8 avisos; al llenarse se descarta **el que entra**, nunca se reordenan los que esperan. |
| ¿Dónde viven los clips? | `Assets/Audio/UI/`. Son 2D (`spatialBlend = 0`), no van en `Assets/Audio/SFX/` con los loops 3D. |

## Review Focus

1. **Clic sobre el vacío de la pantalla.** Fuera de todo punto, de la fila o del botón: no suena nada. Tests: `APressOnEmptyGrid_RaisesNoCue` (Izquierdo), `SelectingOutsideTheThreeCells_RaisesNoClick` (Trasero).
2. **Salir de la pantalla no es fallar.** `EndFocus` → `Abort` abandona sin resolver: sin error ni reinicio. Tests: `LeavingTheScreenWithoutSolving_RaisesNoCue` (Izquierdo), `Aborting_RaisesNoFailureOrReset` (provisional).
3. **Dos fallos seguidos no se pisan.** error, reinicio, error, reinicio en ese orden. Tests: `TwoFailuresInARow_RaiseErrorThenResetTwice`, `WhenTheQueueIsFull_TheIncomingCueIsDroppedAndTheOrderHolds`.
4. **Cola llena.** El que entra se descarta y el orden de los que esperan no cambia. Test: `WhenTheQueueIsFull_TheIncomingCueIsDroppedAndTheOrderHolds`.
5. **Sin `CabinAudioController` en escena** (tests): el enganche no lanza y el minijuego funciona. Test: `WithoutAnAudioController_TheMinigameStillWorks`.
6. **Un evento, un aviso.** Resolver no dispara dos veces aunque el clic caiga en el mismo frame. Tests: `Solving_ReleasesTheSuccessCueOnce` (Trasero), `SolvingOnce_RaisesExactlyOneSuccessCue` (Frente).

---

## File Structure

```
Assets/Audio/UI/ui_click.wav / ui_success.wav / ui_error.wav / ui_reset.wav   (nuevos)
Assets/Scripts/Audio/UiCueQueue.cs            (nuevo: cola FIFO acotada, una voz)
Assets/Scripts/Audio/IUiCueSink.cs            (nuevo: puerto de los cuatro avisos)
Assets/Scripts/Audio/MinigameUiAudio.cs       (nuevo: eventos → avisos, Attach/Detach idempotentes)
Assets/Scripts/Audio/CabinAudioController.cs  (modifica: 4 clips, uiVolume, uiSource, TickUiCues)
Assets/Scripts/Sensors/ISensorMinigame.cs     (modifica: Clicked, Failed, Restarted)
Assets/Scripts/Sensors/{Left,Rear,Front,Provisional}SensorMinigame.cs  (modifican: disparan los eventos)
Assets/Scripts/Sensors/SensorScreen.cs        (modifica: engancha y desengancha MinigameUiAudio)
Assets/Scripts/Editor/MinigameUiAudioSetup.cs (nuevo: [MenuItem] importación + [MenuItem] escena)
Assets/Tests/Editor/UiCueQueueTests.cs        (nuevo)
Assets/Tests/Editor/MinigameUiAudioTests.cs   (nuevo: clips, volumen, enganche, escena)
Assets/Tests/Editor/{Left,Rear,Front}SensorMinigameTests.cs  (modifican)
Assets/Tests/Editor/ProvisionalSensorMinigameTests.cs        (nuevo)
Assets/Scenes/SampleScene.unity               (vía instalador: los 4 clips en AudioManager)
```

---

## Task 1: Los cuatro clips del diseño, importados como interfaz

**Files:** Create `Assets/Audio/UI/*.wav` (+ `.meta` de Unity) · Create `Assets/Scripts/Editor/MinigameUiAudioSetup.cs` · Test `Assets/Tests/Editor/MinigameUiAudioTests.cs`

**Interfaces:**
- Consumes: `~/Downloads/{ui_click_effect.mp3, ui_success_effect.wav, ui_error_effect.flac, ui_reset_effect.mp3}`.
- Produces: `MinigameUiAudioSetup.Clips` — `IReadOnlyList<string>` con las cuatro rutas; `MinigameUiAudioSetup.{ClickClip,SuccessClip,ErrorClip,ResetClip}` — `string` const; `ConfigureClips()` — `void` idempotente.

- [ ] **Step 1: Copiar y convertir los cuatro clips**

  ```bash
  cd "/Users/noeabelvargaslopez/Rover Dive" && mkdir -p Assets/Audio/UI
  FF=ffmpeg   # si no está en el PATH: ~/.hermes/tools/ffmpeg-9.0.1-darwin-arm64/ffmpeg
  for pair in "ui_click_effect.mp3 ui_click" "ui_success_effect.wav ui_success" \
              "ui_error_effect.flac ui_error" "ui_reset_effect.mp3 ui_reset"; do
    set -- $pair
    $FF -y -v error -i ~/Downloads/$1 -ac 1 -ar 44100 -c:a pcm_s16le Assets/Audio/UI/$2.wav
  done
  for f in Assets/Audio/UI/*.wav; do echo -n "$f "; afinfo "$f" | grep -i duration; done
  ```

  Esperado: cuatro líneas con `0.12 s`, `2.23 s`, `0.14 s`, `0.10 s`, todas `1 ch, 44100 Hz, Int16`.

- [ ] **Step 2: Escribir el test que falla** — `Assets/Tests/Editor/MinigameUiAudioTests.cs`, clase `MinigameUiAudioTests`

  ```csharp
  [Test]
  public void TheFourDesignClips_ExistAsMonoPcmAudio44k()
  {
      Assert.AreEqual(4, MinigameUiAudioSetup.Clips.Count);
      foreach (string path in MinigameUiAudioSetup.Clips)
      {
          AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
          Assert.IsNotNull(clip, "Falta " + path);
          Assert.AreEqual(1, clip.channels, path + " mono");
          Assert.AreEqual(44100, clip.frequency, path + " 44.1 kHz");
      }
      Assert.Greater(AssetDatabase.LoadAssetAtPath<AudioClip>(
          MinigameUiAudioSetup.SuccessClip).length, 2f, "el acierto es un jingle, no un tick");
  }

  [Test]
  public void TheFourClips_AreImportedAsInterfaceOneShots()
  {
      foreach (string path in MinigameUiAudioSetup.Clips)
      {
          AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
          AudioImporterSampleSettings s = importer.defaultSampleSettings;
          Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType, path);
          Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat, path);
          Assert.AreEqual(44100, s.sampleRateOverride, path);
          Assert.IsTrue(s.preloadAudioData, path);
          Assert.IsTrue(importer.forceToMono, path);
      }
  }
  ```

- [ ] **Step 3: Correr el test para verificar que falla** (Editor cerrado)

  `unity test --mode EditMode --filter "MinigameUiAudioTests" -o Logs/s5-20-clips.xml`
  Esperado: **FAIL** — no compila, `MinigameUiAudioSetup` no existe.

- [ ] **Step 4: Escribir `MinigameUiAudioSetup`**

  `Assets/Scripts/Editor/MinigameUiAudioSetup.cs`: `public static class` con las cuatro rutas como `public const string` (`Assets/Audio/UI/ui_click.wav`, `ui_success.wav`, `ui_error.wav`, `ui_reset.wav`), `Clips` como `List<string>` expuesto de solo lectura, y:

  ```csharp
  [MenuItem("Tools/Rover-Dive/Audio/Importar avisos de minijuegos")]
  public static void ConfigureClips()   // idempotente
  ```

  Cuerpo: por cada ruta, `AssetImporter.GetAtPath(path) as AudioImporter`; si es `null`, `Debug.LogError` y continuar. Ajustar `defaultSampleSettings` (`loadType = DecompressOnLoad`, `compressionFormat = PCM`, `sampleRateSetting = OverrideSampleRate`, `sampleRateOverride = 44100`, y **`preloadAudioData = true` dentro de SampleSettings**), más `forceToMono = true` en el importador; cerrar con `SaveAndReimport()`, que es lo que escribe el `.meta` y materializa los GUID del Task 6.

  > **Ojo con la API de Unity 6:** `AudioImporter.preloadAudioData` está **obsoleto y es error (CS0619)**, no warning: tumba la compilación del proyecto entero. `preloadAudioData` y `loadInBackground` viven ahora en `AudioImporterSampleSettings`; `forceToMono` sigue en `AudioImporter`. Verificado compilando el proyecto.

- [ ] **Step 5: Correr el instalador y comprobar los `.meta`**

  ```bash
  "/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . \
    -executeMethod MinigameUiAudioSetup.ConfigureClips -quit -logFile Logs/s5-20-import.log
  ls Assets/Audio/UI   # esperado: 8 archivos, cuatro .wav y cuatro .wav.meta
  ```

- [ ] **Step 6: Correr el test para verificar que pasa** — mismo comando del Step 3. Esperado: **PASS** los dos.

- [ ] **Step 7: Commit**

  ```bash
  git add Assets/Audio/UI Assets/Scripts/Editor/MinigameUiAudioSetup.cs* \
          Assets/Tests/Editor/MinigameUiAudioTests.cs*
  git commit -m "feat(S5-20): importar los cuatro avisos de interfaz del diseño"
  ```

---

## Task 2: Una sola voz en serie (`UiCueQueue`)

**Files:** Create `Assets/Scripts/Audio/UiCueQueue.cs` · Test `Assets/Tests/Editor/UiCueQueueTests.cs`

**Interfaces:**
- Consumes: nada.
- Produces: `UiCueQueue(int capacity = 8)`; `int Count { get; }`; `bool TryEnqueue(AudioClip)` — `false` si está llena; `AudioClip Dequeue()` — `null` si vacía; `void Clear()`.

- [ ] **Step 1: Escribir los tests que fallan** — `UiCueQueueTests`, con un helper `AudioClip Clip(string name) => AudioClip.Create(name, 64, 1, 44100, false);` (el clip es una referencia; la cola nunca lo reproduce)

  - `Dequeue_ReturnsTheClipsInTheOrderTheyWereEnqueued` — encola `click`, `error`, `reset`; `Count == 3`; `Dequeue()` devuelve `AreSame` en ese orden; acaba en 0. Comenta el orden del diseño: primero el error, después el reinicio.
  - `Dequeue_OnAnEmptyQueue_ReturnsNull` — `Assert.IsNull(new UiCueQueue().Dequeue())`.
  - `WhenTheQueueIsFull_TheIncomingCueIsDroppedAndTheOrderHolds` — `new UiCueQueue(2)`; dos `TryEnqueue` verdaderos, el tercero `IsFalse` con «la cola está llena»; `Count` sigue en 2; `Dequeue` devuelve el primero y el segundo.
  - `Clear_DropsEverythingPending` — encola uno, `Clear()`, `Count == 0`, `Dequeue()` nulo.

- [ ] **Step 2: Correr los tests para verificar que fallan**

  `unity test --mode EditMode --filter "UiCueQueueTests" -o Logs/s5-20-queue.xml`
  Esperado: **FAIL** — no compila, `UiCueQueue` no existe.

- [ ] **Step 3: Implementar `UiCueQueue`**

  `Queue<AudioClip>` privada; el tope se guarda en el constructor con `Mathf.Max(1, capacity)`; `TryEnqueue` devuelve `false` **sin tocar la cola** cuando `Count >= capacity`; `Dequeue` devuelve `null` si `Count == 0`; `Clear()` vacía. El tope evita que un jugador encadenando fallos acumule avisos con segundos de retardo; al llenarse se descarta el que entra, nunca se reordenan los que esperan.

- [ ] **Step 4: Correr los tests para verificar que pasan** — mismo comando. Esperado: **PASS** los cuatro.

- [ ] **Step 5: Commit**

  ```bash
  git add Assets/Scripts/Audio/UiCueQueue.cs* Assets/Tests/Editor/UiCueQueueTests.cs*
  git commit -m "feat(S5-20): cola de avisos de interfaz de una sola voz"
  ```

---

## Task 3: `CabinAudioController` reproduce los cuatro avisos

**Files:** Create `Assets/Scripts/Audio/IUiCueSink.cs` · Modify `Assets/Scripts/Audio/CabinAudioController.cs` (campos tras `victoryVolume`, línea 78; `EnsureUiSource` junto a `EnsureLifeSupportSources`, línea 296) · Test `Assets/Tests/Editor/MinigameUiAudioTests.cs`

**Interfaces:**
- Consumes: `UiCueQueue` (Task 2), los clips (Task 1).
- Produces: `interface IUiCueSink { void PlayUIClick(); void PlayUISuccess(); void PlayUIError(); void PlayUIReset(); }`; `CabinAudioController : MonoBehaviour, IUiCueSink`; `float UiVolume { get; }`; `void TickUiCues()` — saca el siguiente aviso si la voz está libre; lo llaman `Update()` y los tests.

- [ ] **Step 1: Escribir el test que falla**

  ```csharp
  [Test]
  public void EveryUiCue_SharesOneInterfaceVolumeBelowTheCriticalAlerts()
  {
      var go = new GameObject("AudioManager_Test");
      var controller = go.AddComponent<CabinAudioController>();
      Assert.AreEqual(0.7f, controller.UiVolume, 1e-3f);
      Assert.Less(controller.UiVolume, 0.85f, "por debajo de los avisos críticos");
      Object.DestroyImmediate(go);
  }
  ```

- [ ] **Step 2: Correr el test para verificar que falla**

  `unity test --mode EditMode --filter "MinigameUiAudioTests" -o Logs/s5-20-controller.xml`
  Esperado: **FAIL** — no compila, `UiVolume` no existe.

- [ ] **Step 3: Escribir `IUiCueSink` y los avisos en `CabinAudioController`**

  `Assets/Scripts/Audio/IUiCueSink.cs`: la interfaz de cuatro métodos de las Interfaces (pública: la usan `MinigameUiAudio` y sus tests). En `CabinAudioController`: cambiar la declaración a `public class CabinAudioController : MonoBehaviour, IUiCueSink`.

  Campos tras `victoryVolume` (línea 78):

  ```csharp
  [Header("Avisos de minijuegos (S5-20)")]
  [SerializeField] private AudioClip uiClickClip;    // clic sobre un control de la pantalla
  [SerializeField] private AudioClip uiSuccessClip;  // jingle de 2.23 s: solo al resolver
  [SerializeField] private AudioClip uiErrorClip;    // el intento falló
  [SerializeField] private AudioClip uiResetClip;    // el minijuego volvió a empezar
  [SerializeField, Range(0f, 1f)] private float uiVolume = 0.7f;
  private AudioSource uiSource;
  private readonly UiCueQueue uiCues = new UiCueQueue();
  ```

  Métodos públicos junto a `PlayVictory()`: `PlayUIClick()`, `PlayUISuccess()`, `PlayUIError()`, `PlayUIReset()`, cada uno una línea que llama a `EnqueueUiCue(<su clip>)`. Más `public float UiVolume => uiVolume;`.

  `TickUiCues()`: si `uiSource == null || uiSource.isPlaying || uiCues.Count == 0` no hace nada; si no, `uiSource.clip = uiCues.Dequeue()`, `loop = false`, `volume = uiVolume`, `Play()`.

  `EnqueueUiCue(AudioClip clip)`: `null` → return; `EnsureUiSource()`; `if (uiCues.TryEnqueue(clip)) TickUiCues();`.

  `EnsureUiSource()`: si `uiSource == null`, `gameObject.AddComponent<AudioSource>()`; después `SetupSource(uiSource, sfxGroup, loop: false)`. Se crea en runtime como la alarma y la respiración, para no editar el YAML de la escena; es idempotente.

  `private void Update() { TickUiCues(); }` — `CabinAudioController` no tenía `Update` hasta ahora; es el único método nuevo del ciclo de vida y solo arrastra la cola.

  > `TickUiCues` se llama desde `EnqueueUiCue` para que el primer aviso suene en el mismo frame; `Update` solo arrastra la cola cuando la voz se libera. El orden se prueba en `UiCueQueueTests` y aquí no se duplica.

- [ ] **Step 4: Correr el test para verificar que pasa** — mismo comando. Esperado: **PASS**.

- [ ] **Step 5: Commit**

  ```bash
  git add Assets/Scripts/Audio/IUiCueSink.cs* Assets/Scripts/Audio/CabinAudioController.cs \
          Assets/Tests/Editor/MinigameUiAudioTests.cs
  git commit -m "feat(S5-20): CabinAudioController reproduce los cuatro avisos de interfaz"
  ```

---

## Task 4: Los minijuegos anuncian clic, error y reinicio

**Files:** Modify `ISensorMinigame.cs:9-25` · `LeftSensorMinigame.cs:36,104-117,194-211` · `RearSensorMinigame.cs:39,91-118` · `FrontSensorMinigame.cs:76,204-228,230-256` · `ProvisionalSensorMinigame.cs:35,57-66,82-85` · Tests: `LeftSensorMinigameTests.cs`, `RearSensorMinigameTests.cs`, `FrontSensorMinigameTests.cs`, nuevo `ProvisionalSensorMinigameTests.cs`

**Interfaces:**
- Consumes: `Solved` (ya existe en los cuatro).
- Produces: `event Action Clicked` (pulsó un control), `event Action Failed` (el intento falló), `event Action Restarted` (volvió a empezar).

- [ ] **Step 1: Escribir los tests que fallan**

  `LeftSensorMinigameTests` no trae `using System.Collections.Generic;` (Frente y Trasero sí): añadirlo, porque estos tests usan `List<string>`. En los tres archivos existentes, cada test suscribe los eventos a un `List<string> cues` y compara `cues` con un arreglo:

  - `LeftSensorMinigameTests`
    - `ASuccessfulStroke_RaisesClickedOnceAndNoFailure` — `Begin`, `SetTargets(0,4,8)`, `PointerDown(Point(0))`, `PointerMove(Point(4))`, `PointerMove(Point(8))` → `new[] { "click" }`.
    - `AFailure_RaisesErrorThenReset` — `SetTargets(0,2,4)`, `PointerDown(Point(0))`, `PointerMove(Point(2))` (pasa por el 1) → `new[] { "error", "reset" }`, «primero el error, después el reinicio».
    - `APressOnEmptyGrid_RaisesNoCue` — `PointerDown(new Vector2(9f, 9f))` → `IsEmpty`.
    - `LeavingTheScreenWithoutSolving_RaisesNoCue` — `leftScreen.BeginFocus()`, un clic, `cues.Clear()`, `leftScreen.EndFocus()` → `IsEmpty`; además `IsFalse(minigame.IsActive)`.
    - `TwoFailuresInARow_RaiseErrorThenResetTwice` — falla, `PointerUp()`, `SetTargets` otra vez, falla → `new[] { "error", "reset", "error", "reset" }`.
  - `RearSensorMinigameTests`
    - `SelectingOutsideTheThreeCells_RaisesNoClick` — `SelectCell(99)` → `Ignored` y `IsEmpty`.
    - `AWrongCell_RaisesClickThenErrorThenReset` — `SelectCell(IndexOf(2))` con el 1 esperado → `new[] { "click", "error", "reset" }`.
    - `SolvingOnce_RaisesExactlyOneSuccessCue` — `Begin()` y `Solve()` (helper existente) → un solo `"success"` y ningún `"error"`.
  - `FrontSensorMinigameTests`
    - `PressingTheButton_RaisesOneClick_AndCancellingRaisesReset` — `PressButton()` → `new[] { "click" }`; `Tick(0.5f)`, `ReleaseButton()`, `cues.Clear()`, `CancelResult()` → `new[] { "reset" }`.
    - `SolvingOnce_RaisesExactlyOneSuccessCue` — `PressButton`, `Tick(0.5f)`, `ReleaseButton()` → exactamente un `"success"`, y `IsFalse(cues.Contains("reset"))`.
  - `ProvisionalSensorMinigameTests` (nuevo): `Solving_RaisesSolvedOnce_AndTheMinigameStops` (dos `Solve()`, un solo `Solved`, `IsFalse(IsActive)`) y `Aborting_RaisesNoFailureOrReset` (`IsEmpty`).

- [ ] **Step 2: Correr los tests para verificar que fallan**

  `unity test --mode EditMode --filter "LeftSensorMinigameTests|FrontSensorMinigameTests|RearSensorMinigameTests|ProvisionalSensorMinigameTests" -o Logs/s5-20-minigames.xml`
  Esperado: **FAIL** — no compila, `Clicked`/`Failed`/`Restarted` no existen.

- [ ] **Step 3: Declarar los eventos en `ISensorMinigame`**

  Tras `event Action<float> Solved;`:

  ```csharp
  event Action Clicked;    // el jugador pulsó un control de la pantalla
  event Action Failed;     // el intento en curso falló
  event Action Restarted;  // el minijuego volvió a empezar
  ```

- [ ] **Step 4: Disparar en `LeftSensorMinigame`**

  Declarar los tres `public event Action` junto a `Solved` (línea 36). En `PointerDown` (línea 104): si `FindPointAt` devuelve `-1`, `return PatternStrokeOutcome.Ignored` sin sonar; si no, `Clicked?.Invoke();` y `return Handle(pattern.BeginStroke(point));`.

  En `Handle` (línea 194), sin tocar la lógica: en la rama `Solved` no se añade nada (el acierto sale de `Solved`); en la rama `Failed`, `Failed?.Invoke();` antes de `GenerateNewPattern();` y `Restarted?.Invoke();` después.

  > `Begin()` no dispara `Restarted`: el arranque de un intento no es un reinicio. El reinicio es la vuelta al principio tras un fallo.

- [ ] **Step 5: Disparar en `RearSensorMinigame`**

  Declarar los tres eventos junto a `Solved` (línea 39). En `SelectCell` (línea 91), después de la guarda `!IsActive || index < 0 || index >= CellCount` y antes de comparar el número: `Clicked?.Invoke();`. En la rama del fallo: `Failed?.Invoke();` antes de `GenerateArrangement();` y `Restarted?.Invoke();` después.

- [ ] **Step 6: Disparar en `FrontSensorMinigame` y `ProvisionalSensorMinigame`**

  Frente: declarar los tres eventos junto a `Solved` (línea 76) y `Clicked?.Invoke();` en las dos ramas de `PressButton` que devuelven `true` (líneas 204-228). En `CancelResult`, después de `Begin();` (línea 248), `Restarted?.Invoke();`. **No dispara `Failed`**: no hay estado de fallo, el trazado bloqueado se resuelve igual (S3-05).

  Provisional: declarar los tres eventos junto a `Solved` (línea 35) y `Clicked?.Invoke();` justo antes de `Solve();` en `OnGUI` (línea 84). No dispara `Failed` ni `Restarted`.

- [ ] **Step 7: Correr los tests para verificar que pasan** — mismo comando del Step 2. Esperado: **PASS**, incluida la suite previa de los cuatro minijuegos (ninguna regla cambió).

- [ ] **Step 8: Commit**

  ```bash
  git add Assets/Scripts/Sensors Assets/Tests/Editor
  git commit -m "feat(S5-20): los minijuegos anuncian clic, error y reinicio"
  ```

---

## Task 5: Enganche `MinigameUiAudio` ↔ `SensorScreen`

**Files:** Create `Assets/Scripts/Audio/MinigameUiAudio.cs` · Modify `SensorScreen.cs:102-117` (getter de `Minigame`) y `:269-275` (`OnDestroy`) · Test `Assets/Tests/Editor/MinigameUiAudioTests.cs`

**Interfaces:**
- Consumes: `ISensorMinigame` (Task 4), `CabinAudioController.Instance` (Task 3).
- Produces: `MinigameUiAudio.Sink` — `IUiCueSink`, sustituible en tests; `Attach(ISensorMinigame)` / `Detach(ISensorMinigame)` — idempotentes; `MinigameUiAudio.CabinAudioControllerSink` — `IUiCueSink` pública que resuelve el singleton.

- [ ] **Step 1: Escribir los tests que fallan**

  En `MinigameUiAudioTests`, un `private sealed class RecordingSink : IUiCueSink` con `List<string> Cues` que añade `"click"`, `"success"`, `"error"`, `"reset"`, más un helper `private static int IndexIn(IReadOnlyList<int> cells, int number)` (o reutilizar `IndexOf` del archivo del Trasero). Cada test crea un `GameObject`, le añade el minijuego, `MinigameUiAudio.Sink = sink`, `Attach`, actúa, `Detach`, `DestroyImmediate`:

  - `AMouseClickOnThePattern_ReleasesTheClickCue` — Izquierdo: `Begin`, `SetTargets(0,4,8)`, `PointerDown(GetPointPosition(0))` → `new[] { "click" }`.
  - `AFailure_ReleasesClickThenErrorThenReset` — `SetTargets(0,2,4)`, `PointerDown(GetPointPosition(0))`, `PointerMove(GetPointPosition(2))` → `new[] { "click", "error", "reset" }`.
  - `Solving_ReleasesTheSuccessCueOnce` — Trasero con `SetRandomSeed(1234)`: recorre 1, 2, 3 con `SelectCell(IndexIn(minigame.Cells, n))`; `sink.Cues.FindAll(c => c == "success").Count == 1`.
  - `Detaching_StopsTheCues` — `Attach`, `Detach`, `Detach` otra vez (idempotente), un clic → `IsEmpty`.
  - `WithoutAnAudioController_TheMinigameStillWorks` — `Sink = new MinigameUiAudio.CabinAudioControllerSink()`, `Assert.DoesNotThrow(() => minigame.SelectCell(0))`.

  Un `[TearDown] public void RestoreDefaultSink()` devuelve `MinigameUiAudio.Sink = new MinigameUiAudio.CabinAudioControllerSink();` para no contaminar otras clases.

- [ ] **Step 2: Correr los tests para verificar que fallan**

  `unity test --mode EditMode --filter "MinigameUiAudioTests" -o Logs/s5-20-hook.xml`
  Esperado: **FAIL** — no compila, `MinigameUiAudio` no existe.

- [ ] **Step 3: Implementar `MinigameUiAudio`**

  `Assets/Scripts/Audio/MinigameUiAudio.cs` (`using System.Collections.Generic; using UnityEngine;`) con `public static class MinigameUiAudio`:

  - `private static readonly HashSet<ISensorMinigame> Attached`.
  - `public static IUiCueSink Sink { get; set; } = new CabinAudioControllerSink();`
  - `Attach(minigame)`: si es `null` o `!Attached.Add(minigame)` → return; suscribe `Clicked += HandleClicked`, `Failed += HandleFailed`, `Restarted += HandleRestarted`, `Solved += HandleSolved`.
  - `Detach(minigame)`: si es `null` o `!Attached.Remove(minigame)` → return; las cuatro `-=`.
  - `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStatics()` — `Attached.Clear(); Sink = new CabinAudioControllerSink();`. Sin esto, `Attached` conservaría los minijuegos de la escena anterior y `Detach` no encontraría los nuevos.
  - `private static void HandleClicked() => Sink.PlayUIClick();` y análogos; `HandleSolved(float scanParameter) => Sink.PlayUISuccess();`.
  - `public sealed class CabinAudioControllerSink : IUiCueSink` — los cuatro métodos reenvían a `CabinAudioController.Instance` con `?.` (pública porque es el valor por defecto de `Sink` y la usan los tests). Con `Instance` nulo no hace nada, así el minijuego funciona sin audio.

- [ ] **Step 4: Enganchar en `SensorScreen`**

  En el getter de `Minigame` (línea 102), donde ya se suscribe `Solved`:

  ```csharp
  minigame.Solved += HandleMinigameSolved;
  MinigameUiAudio.Attach(minigame);
  ```

  En `OnDestroy` (línea 269), junto a `minigame.Solved -= HandleMinigameSolved;`:

  ```csharp
  MinigameUiAudio.Detach(minigame);
  ```

  > `Attach` es idempotente, así que el getter puede llamarse en cada frame (lo hace `Update`) sin duplicar suscripciones.

- [ ] **Step 5: Correr los tests para verificar que pasan** — mismo comando. Esperado: **PASS** los ocho (tres del Task 3 y cinco de este).

- [ ] **Step 6: Commit**

  ```bash
  git add Assets/Scripts/Audio/MinigameUiAudio.cs* Assets/Scripts/Sensors/SensorScreen.cs \
          Assets/Tests/Editor/MinigameUiAudioTests.cs
  git commit -m "feat(S5-20): enganchar los avisos a las pantallas de los sensores"
  ```

---

## Task 6: Los clips en `SampleScene` y verificación final

**Files:** Modify `Assets/Scripts/Editor/MinigameUiAudioSetup.cs` (añadir `InstallInSampleScene`) · Modify `Assets/Scenes/SampleScene.unity` (vía instalador) · Test `Assets/Tests/Editor/MinigameUiAudioTests.cs`

**Interfaces:**
- Consumes: `MinigameUiAudioSetup.Clips` (Task 1), `CabinAudioController` (Task 3).
- Produces: `MinigameUiAudioSetup.InstallInSampleScene()` — `void`, idempotente.

- [ ] **Step 1: Escribir el test que falla**

  ```csharp
  [Test]
  public void SampleScene_HasTheFourUiClipsAssignedToTheAudioManager()
  {
      string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
      foreach (string path in MinigameUiAudioSetup.Clips)
      {
          string guid = AssetDatabase.AssetPathToGUID(path);
          Assert.AreNotEqual(string.Empty, guid, path);
          Assert.That(sceneYaml, Does.Contain("guid: " + guid), path + " sin asignar en la escena");
      }
  }
  ```

- [ ] **Step 2: Correr el test para verificar que falla**

  `unity test --mode EditMode --filter "MinigameUiAudioTests" -o Logs/s5-20-scene.xml`
  Esperado: **FAIL** — los cuatro GUID no aparecen en `SampleScene.unity`.

- [ ] **Step 3: Añadir `InstallInSampleScene()` al setup**

  `private const string ScenePath = "Assets/Scenes/SampleScene.unity";` y:

  ```csharp
  [MenuItem("Tools/Rover-Dive/Audio/Instalar avisos de minijuegos en SampleScene")]
  public static void InstallInSampleScene()   // idempotente
  ```

  Cuerpo: `ConfigureClips()`; abrir `ScenePath` con `EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)`; `Object.FindFirstObjectByType<CabinAudioController>()` (si es `null`, `Debug.LogError` y return); sobre un `SerializedObject(controller)` asignar `uiClickClip`, `uiSuccessClip`, `uiErrorClip`, `uiResetClip` con `AssetDatabase.LoadAssetAtPath<AudioClip>(...)` y `ApplyModifiedProperties()`; `EditorSceneManager.MarkSceneDirty(scene)` y `SaveScene(scene)`; `Debug.Log("[MinigameUiAudioSetup] Cuatro avisos asignados al AudioManager.")`. Añadir `using UnityEditor.SceneManagement;`.

- [ ] **Step 4: Correr el instalador**

  ```bash
  "/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . \
    -executeMethod MinigameUiAudioSetup.InstallInSampleScene -quit -logFile Logs/s5-20-scene-install.log
  git diff --stat Assets/Scenes/SampleScene.unity
  ```

  Esperado: el log dice `[MinigameUiAudioSetup] Cuatro avisos asignados al AudioManager.` y el diff muestra las cuatro propiedades nuevas.

- [ ] **Step 5: Correr el test para verificar que pasa** — mismo comando del Step 2. Esperado: **PASS**.

- [ ] **Step 6: Correr la suite EditMode completa**

  `unity test --mode EditMode -o Logs/s5-20-full.xml`
  Esperado: todo verde salvo las fallas que ya arrastra `origin/main` (5 de sensores dependientes del orden y 2 de movimiento S2-02, según `docs/superpowers/plans/2026-11-20-S4-08-flujo-niveles-victoria.md`). Comparar el número de fallas contra `main` limpio antes de dar por buena la suite.

- [ ] **Step 7: Commit**

  ```bash
  git add Assets/Scripts/Editor/MinigameUiAudioSetup.cs Assets/Scenes/SampleScene.unity \
          Assets/Tests/Editor/MinigameUiAudioTests.cs
  git commit -m "feat(S5-20): dejar los cuatro avisos asignados en la escena"
  ```

- [ ] **Step 8: Verificación final en el Editor (manual, no sustituible por la suite)**

  Abrir `SampleScene` en Play Mode y comprobar de oído: patrón del Izquierdo (clic al empezar el trazo, jingle al resolver); fallo del patrón (error y, después, reinicio, distinguibles); Trasero (clic por casilla, error + reinicio en la casilla equivocada); Frente (clic al pulsar el botón, jingle al terminar el trazado, reinicio al descartar el resultado). Con la mezcla del juego sonando, los cuatro quedan por debajo de la alarma crítica. Si algo no se distingue, es mezcla (fuera de alcance) y no lógica: anotarlo en la revisión de la HU.