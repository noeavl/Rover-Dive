# El manual del piloto: una hoja vieja en la pared del Sensor Derecho

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Colgar en la pared derecha de la cabina, debajo de la pantalla del Sensor Derecho, un manual viejo de siete hojas que el jugador pueda abrir y hojear para entender cómo funciona cada uno de los cuatro sensores.

**Architecture:** El manual es un prop 3D construido en tiempo de ejecución junto con la cabina de pruebas (`CabinTestRig`), igual que las pantallas provisionales de sensor: tablero metálico, pinza, papel envejecido generado por código y hojas de `TextMesh`. Para leerlo se reutiliza el modo pantalla que ya existe (`CabinCameraLook`): se extrae un contrato `ICabinFocusTarget` que hoy solo cumple `SensorScreen` y que el manual cumple también, de modo que el acercamiento, el cursor libre, la barra inferior de salida y la ocultación del diamante de la meta funcionan sin una segunda cámara ni código duplicado. Las hojas se voltean con un clic (la hoja pasa a la siguiente; la flecha ◀ vuelve atrás) con una animación de 0.28 s alrededor del lomo superior.

**Tech Stack:** Unity 6000.0.83f1, URP, C#, `TextMesh` con la fuente interna `LegacyRuntime.ttf`, NUnit EditMode, `CabinTestRig` (cabina de pruebas en runtime).

**Spec:** `~/Documents/rover-dive/concept-definition.md` §16.8.3 (los cuatro sensores), §16.8.4 (acceso a pantallas y botón de salida) y §16.8 (cabina y eje de paredes); el PDF `Rover Dive.pdf` v1.0 es idéntico. La petición del manual es del PM, del 29/11/2026.

## Global Constraints

- **Se trabaja directo en `main`** (orden del PM del 29/11/2026, la misma del plan de la meta): sin rama `feature/…`; un commit por tarea sobre `main`.
- **Dos HUs de 2 SP como máximo** (SCRUM.md). **HU A «El manual cuelga de la pared derecha y se puede abrir»** = Tasks 1–2. **HU B «Se puede hojear el manual»** = Task 3.
- **El manual no cambia el aprendizaje del tutorial:** describe los sensores en voz de piloto, sin porcentajes ni umbrales del GDD; la misión 1 sigue enseñando a usarlos probando. El texto exacto de las siete hojas está en esta tarea y no se reescribe.
- **Todo el control sigue siendo de ratón:** clic sobre la hoja para pasarla, clic sobre la flecha ◀ para volver, clic sobre la barra inferior para salir. Nada de teclado.
- **El manual es papel: se puede leer con el vehículo apagado por energía 0.** Las pantallas de sensor, no.
- **Ningún YAML a mano:** el manual se construye por código en la cabina de pruebas; no se tocan escenas ni prefabs.
- **Todo archivo nuevo lleva su `.meta`**; `git status` limpio antes de stagear. Unity genera los `.meta` al importar; se añaden al commit de la tarea.
- **No se toca Asana, ni las HUs de otros sprints, ni `SCRUM.md`, sin instrucción explícita.**
- **Sin audio:** el sonido de pasar hoja va en su propia HU de audio, de Noé (regla de SCRUM: el audio va aparte).
- **Pruebas en batchmode**, nunca con la GUI de Unity abierta:
  `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "NombreDeLaClase"`

## Review Focus

Cinco clases de entrada/fallo que la petición implica y que ninguna prueba cubre hoy; cada una se ancla a la tarea que posee el código.

1. **El jugador hace clic dos veces seguidas sobre la hoja** (clic nervioso o doble clic): la animación en curso se ignora, no se saltan dos hojas ni queda una hoja a medio girar. → Task 3.
2. **La energía llega a cero mientras el jugador lee** (`VehiclePowerController` llama a `CancelUnpoweredInteraction`): el manual sigue abierto y se puede seguir hojeando; solo se cierran las pantallas de sensor. → Task 2.
3. **La hoja se cruza con el diamante de la meta** en la vista normal o al abrirla: el marcador desaparece mientras la vista está en el manual y vuelve entero al salir, sin quedar oculto para siempre. → Task 2.
4. **Un texto trae acentos, «ñ» o una palabra larga** («electromagnético», «desniveles»): el ajuste de línea no parte palabras ni desborda la hoja, y si no cabe se reduce la letra hasta un mínimo legible. → Task 2.
5. **Pantalla estrecha o alta** (16:10, 4:3, 21:9): la hoja sigue entrando completa entre el borde superior y la barra de salida a 0.34 m, sin recortarse contra el plano cercano (0.3 m). → Task 2.

## Decisiones explícitas

Supuestos que no están escritos en el GDD y valores que este plan fija. Ninguno se aplica en silencio; los ratifica el PM.

- **El manual no existe en el GDD:** es una petición del PM del 29/11/2026. Se documenta aquí como prop de cabina, no como sistema nuevo. No altera las reglas de los sensores: las describe.
- **Describe los cuatro sensores en voz de piloto, sin cifras.** El §16.8.3 trae porcentajes de atracción/reacción y duraciones; el manual no los repite (sería volcar el GDD en la pared y romper el aprendizaje por prueba del tutorial). Habla de cobertura, de cómo se lee la pantalla y de lo que el sensor **no** ve.
- **La hoja se cuelga debajo de la pantalla del Sensor Derecho, a 2.72 m del asiento.** La pared de pruebas está a 3.5 m y la retícula alcanza 3 m; la pantalla del sensor ocupa el centro de la pared (2.2 m, y = +0.35) y los cubos de prueba de la pared derecha están en z = ±0.8. El único hueco limpio y alcanzable es debajo de la pantalla, centrado en z = 0, con el tablero sobre un brazo que llega a la pared. El manual queda **rehundido 0.52 m** respecto de la pantalla: se lee de frente sin que el bisel lo tape.
- **Se reutiliza el foco de cámara con un contrato nuevo (`ICabinFocusTarget`).** Hoy `CabinCameraLook` solo conoce `SensorScreen`; se generaliza sin cambiar el comportamiento de las pantallas ni su API pública (`EnterScreenFocus(SensorScreen)`, `FocusedScreen`, `HoveredScreen` se conservan). Se descarta duplicar la lógica de acercamiento y se descarta una segunda cámara.
- **El manual se lee con el vehículo apagado.** `ICabinFocusTarget` gana `WorksWithoutPower`; las pantallas devuelven `false` y el manual `true`. `CancelUnpoweredInteraction` deja de cerrar el foco cuando el objetivo es papel.
- **Se pasa hoja con clic, no con arrastre.** El §16.8.4 reserva el clic + arrastre para los mandos; los minijuegos ya usan clics simples sobre casillas y figuras. Un clic sobre la hoja avanza; un clic sobre el chevrón del pie vuelve. La animación es de 0.28 s y el lomo está arriba (la hoja gira sobre su borde superior, como un bloc de pared). **El hojeo es en bucle:** en la última hoja el clic hace caer la tapa sobre la pila y vuelve a la portada, y desde la portada el chevrón levanta la tapa y abre la última; así el manual nunca se queda atorado.
- **Dos hojas: portada e instrucciones.** El PM cambió el alcance el 29/11/2026: nada de una hoja por sensor. Portada que solo dice «MANUAL DEL PILOTO» y, debajo, la firma del piloto anterior («- R.V U04»), y una sola hoja con el texto sencillo de todos los sistemas, en su voz; el sensor derecho figura como «no funcional» porque todavía no existe. El texto exacto vive en `PilotManualContent.cs` y manda sobre el borrador de siete hojas que aparece más abajo.
- **Papel generado por código, herrajes modelados.** No hay textura de papel ni fuente «vieja» en el proyecto; la textura (manchas, borde oscurecido, grano) se genera con `System.Random(1977)` y el metal de la pinza y el brazo se hace con `Universal Render Pipeline/Lit` (metálico 0.8, suavidad 0.55). No se agregan assets nuevos ni se meten prefabs en `Resources`.
- **La letra se mide en metros, no en `characterSize`.** Medido con una sonda en este proyecto: `TextMesh` escala el texto por `characterSize × fontSize / 16`, así que un `characterSize` de 0.013 da un glifo de casi 6 cm. El plan usa `fontSize = 72` (glifo nítido) y `characterSize = glifo × 16 / 72`; el glifo por defecto es de **7 mm** con mínimo legible de **4,8 mm**, y el ajuste automático reduce la letra solo si el bloque no cabe (nunca por debajo del mínimo).
- **El `TextMesh` de este proyecto se lee desde su −Z.** Las etiquetas de las pantallas de sensor giran 180° en Y justo por eso; la primera versión del manual salió espejada en Play. El contenido de cada hoja vive en un grupo girado 180° en Y (y el texto se coloca a `z = −0.0012` para caer delante del papel); lo fija la prueba `BodyText_IsTurnedToBeReadFromTheSeat`. El papel se dibuja con **URP/Unlit** y su textura como color base: con el shader Lit la hoja se veía como una mancha negra en la cabina a oscuras.
- **La hoja del Sensor Derecho es ilegible a propósito.** El sensor no está construido (su pantalla sigue en «SIN SEÑAL») y el PM pidió que esa página no describa nada: lleva un signo de interrogación y texto sin sentido, con pinta de haberlo escrito otra cosa. Las otras tres hojas sí explican su sensor.
- **Sin sonido de hoja:** va en su HU de audio aparte (SCRUM: el audio no se mezcla con features).

---

## HU A — El manual cuelga de la pared derecha y se puede abrir (2 SP)

### Task 1: El foco de instrumentos deja de ser exclusivo de los sensores

**Files:**
- Create: `Assets/Scripts/Interaction/ICabinFocusTarget.cs` (+ `.meta`)
- Modify: `Assets/Scripts/Sensors/SensorScreen.cs:19` (solo la declaración de la clase y una propiedad)
- Modify: `Assets/Scripts/Camera/CabinCameraLook.cs` (campos 75–77, propiedades 112–131, `Update` 245–256, `SetHoveredScreen` 445–458, `EnterScreenFocus` 485–511, `ExitScreenFocus` 521–547, `AdvanceScreenFocus` 549–585, `ApplyScreenFocusPose` 587–613, `CompleteScreenExit` 615–623, `ResolvePointerTarget` 378–412, `CancelUnpoweredInteraction` 427–445)
- Test: `Assets/Tests/Editor/CabinFocusTargetTests.cs` (+ `.meta`)

**Interfaces:**
- Consumes: nada nuevo del proyecto.
- Produces:
  - `public interface ICabinFocusTarget` en `RoverDive` (sin namespace, como el resto):
    - `Vector3 FocusPosition { get; }`, `Quaternion FocusRotation { get; }`
    - `float FocusTransitionDuration { get; }`
    - `bool IsHighlighted { get; }`, `bool IsPowered { get; }`, `bool WorksWithoutPower { get; }`
    - `void SetHighlighted(bool highlighted)`, `void BeginFocus()`, `void EndFocus()`
  - `SensorScreen : MonoBehaviour, ICabinFocusTarget` (sin cambios de comportamiento; `WorksWithoutPower => false`).
  - `CabinCameraLook`:
    - `public ICabinFocusTarget FocusedTarget { get; }`, `public ICabinFocusTarget HoveredTarget { get; }`
    - `public SensorScreen FocusedScreen => FocusedTarget as SensorScreen;` (se conserva)
    - `public bool EnterFocus(ICabinFocusTarget target)` — false si `target` es nulo, si ya hay foco o arrastre, o si `ManualActionsOnly` y el objetivo no es `WorksWithoutPower`.
    - `public bool EnterScreenFocus(SensorScreen screen) => EnterFocus(screen);`
    - `public static void ResolvePointerTarget(Collider hitCollider, bool manualActionsOnly, out CabinInteractable interactable, out ICabinFocusTarget target)`
    - Las dos sobrecargas actuales (`out CabinInteractable`, `out SensorScreen`) se conservan delegando en la nueva; las pruebas existentes no se tocan.

- [ ] **Step 1: Escribe la prueba que falla (el contrato es el que hace falta)**

```csharp
// Assets/Tests/Editor/CabinFocusTargetTests.cs
using NUnit.Framework;
using UnityEngine;

public class CabinFocusTargetTests
{
    private sealed class FakeTarget : MonoBehaviour, ICabinFocusTarget
    {
        public Vector3 FocusPosition => transform.position + transform.forward;
        public Quaternion FocusRotation => Quaternion.LookRotation(-transform.forward, transform.up);
        public float FocusTransitionDuration => 0.1f;
        public bool IsHighlighted { get; private set; }
        public bool IsPowered => true;
        public bool WorksWithoutPower { get; set; }
        public void SetHighlighted(bool highlighted) => IsHighlighted = highlighted;
        public void BeginFocus() { }
        public void EndFocus() { }
    }

    private GameObject seat;
    private GameObject cameraGO;
    private CabinCameraLook look;
    private FakeTarget target;

    [SetUp]
    public void SetUp()
    {
        seat = new GameObject("PlayerSeat");
        cameraGO = new GameObject("Main Camera");
        cameraGO.transform.SetParent(seat.transform, false);
        cameraGO.AddComponent<Camera>();
        look = cameraGO.AddComponent<CabinCameraLook>();

        var targetGO = new GameObject("FakeInstrument");
        targetGO.transform.SetParent(seat.transform, false);
        targetGO.transform.localPosition = new Vector3(2.2f, 0f, 0f);
        targetGO.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
        targetGO.AddComponent<BoxCollider>();
        target = targetGO.AddComponent<FakeTarget>();
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(seat);
    }

    [Test]
    public void EnterFocus_AcceptsAnyInstrument_AndMovesTheCameraToIt()
    {
        Assert.IsTrue(look.EnterFocus(target), "un instrumento que no es pantalla también se abre");
        look.AdvanceScreenFocus(0.1f + 0.01f);

        Assert.AreEqual(ScreenFocusPhase.Focused, look.FocusPhase);
        Assert.AreSame(target, look.FocusedTarget);
        Assert.IsNull(look.FocusedScreen, "no es una pantalla de sensor");
        Assert.IsTrue(look.IsCursorReleased);
        Assert.IsTrue(look.IsExitButtonVisible, "la barra inferior de salida sirve igual");
        Assert.Less(Vector3.Distance(cameraGO.transform.position, target.FocusPosition), 1e-3f);
    }

    [Test]
    public void EnterFocus_WithVehicleShutDown_OnlyAcceptsPaper()
    {
        look.ManualActionsOnly = true;
        target.WorksWithoutPower = false;
        Assert.IsFalse(look.EnterFocus(target), "una pantalla muerta no se abre");

        target.WorksWithoutPower = true;
        Assert.IsTrue(look.EnterFocus(target), "el papel se puede leer a oscuras");
    }

    [Test]
    public void ResolvePointerTarget_ReturnsTheFocusTargetBehindTheCollider()
    {
        CabinCameraLook.ResolvePointerTarget(
            target.GetComponent<Collider>(), false, out CabinInteractable interactable, out ICabinFocusTarget found);

        Assert.IsNull(interactable);
        Assert.AreSame(target, found);
    }
}
```

- [ ] **Step 2: Ejecuta la prueba y confirma que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "CabinFocusTargetTests"`
Expected: FAIL de compilación: no existe `ICabinFocusTarget`, ni `EnterFocus`, ni `FocusedTarget`, ni la sobrecarga de `ResolvePointerTarget`.

- [ ] **Step 3: Crea el contrato y haz que `SensorScreen` lo cumpla**

`ICabinFocusTarget` con los nueve miembros del bloque de Interfaces. En `SensorScreen`, añade la interfaz a la declaración de clase y:

```csharp
/// <summary>Una pantalla de sensor necesita energía; el manual de papel no.</summary>
public bool WorksWithoutPower => false;
```

Todo lo demás ya existe con la firma exacta (`FocusPosition`, `FocusRotation`, `FocusTransitionDuration`, `IsHighlighted`, `IsPowered`, `SetHighlighted`, `BeginFocus`, `EndFocus`).

- [ ] **Step 4: Generaliza `CabinCameraLook` sin cambiar su API**

Sustituye los campos y propiedades de pantalla por el objetivo:

```csharp
private ICabinFocusTarget hoveredTarget;
private ICabinFocusTarget focusedTarget;
```

```csharp
public ICabinFocusTarget FocusedTarget => focusedTarget;
public ICabinFocusTarget HoveredTarget => hoveredTarget;
public SensorScreen FocusedScreen => focusedTarget as SensorScreen;
public SensorScreen HoveredScreen => hoveredTarget as SensorScreen;
```

`EnterFocus(ICabinFocusTarget target)` es el antiguo `EnterScreenFocus` con dos guardas nuevas: `target == null` y `manualActionsOnly && !target.WorksWithoutPower`. `EnterScreenFocus(SensorScreen screen)` pasa a ser una línea que delega. `SetHoveredScreen` pasa a `SetHoveredTarget(ICabinFocusTarget)` y `Update` abre `hoveredTarget` (el interactuable sigue teniendo prioridad). `ResolvePointerTarget` resuelve primero el `CabinInteractable` (con su filtro) y después `hitCollider.GetComponentInParent<ICabinFocusTarget>()`, aplicando el mismo filtro de `WorksWithoutPower` cuando `manualActionsOnly`; las sobrecargas viejas hacen el `as SensorScreen` al salir. `CancelUnpoweredInteraction` deja de cerrar el foco si `focusedTarget != null && focusedTarget.WorksWithoutPower`. En el resto (`ExitScreenFocus`, `AdvanceScreenFocus`, `ApplyScreenFocusPose`, `CompleteScreenExit`) cambia solo el tipo del campo.

- [ ] **Step 5: Ejecuta las pruebas nuevas y las tres suites que tocan este archivo**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "CabinFocusTargetTests|SensorScreenAccessTests|VehiclePowerControllerTests|GoalBeaconVisibilityTests"`
Expected: PASS las cuatro. Si algo de `SensorScreen` se rompió, es que se cambió su comportamiento y no solo la declaración: revertir esa parte.

- [ ] **Step 6: Commit**

```bash
git add Assets/Scripts/Interaction/ICabinFocusTarget.cs Assets/Scripts/Interaction/ICabinFocusTarget.cs.meta \
        Assets/Scripts/Sensors/SensorScreen.cs Assets/Scripts/Camera/CabinCameraLook.cs \
        Assets/Tests/Editor/CabinFocusTargetTests.cs Assets/Tests/Editor/CabinFocusTargetTests.cs.meta
git commit -m "feat(cabina): el foco de cámara acepta cualquier instrumento, no solo pantallas"
```

---

### Task 2: El manual: papel viejo, siete hojas y lectura a 0.34 m

**Files:**
- Create: `Assets/Scripts/Manual/PilotManual.cs` (+ `.meta`)
- Create: `Assets/Scripts/Manual/PilotManualPage.cs` (+ `.meta`)
- Create: `Assets/Scripts/Manual/PilotManualContent.cs` (+ `.meta`)
- Create: `Assets/Scripts/Manual/ManualPaper.cs` (+ `.meta`)
- Create: `Assets/Scripts/Manual/ManualText.cs` (+ `.meta`)
- Modify: `Assets/Scripts/Interaction/OutlineHighlighter.cs` (añadir `Configure(Renderer[])` para objetos creados por código)
- Modify: `Assets/Scripts/Debug/CabinTestRig.cs` (dentro de `BuildTestCabin`, tras `ProvisionalSensorScreens.Build(...)`)
- Test: `Assets/Tests/Editor/PilotManualTests.cs` (+ `.meta`)

**Interfaces:**
- Consumes: `ICabinFocusTarget` (Task 1), `CabinCameraLook.EnterFocus`, `CabinCameraLook.ResolvePointerTarget(Collider, bool, out CabinInteractable, out ICabinFocusTarget)`.
- Produces:
  - `public static class ManualText`
    - `public static string[] Wrap(string body, int maxCharsPerLine)` — ajuste por palabras, nunca parte una palabra.
    - `public static int LongestWord(string body)`
  - `public static class ManualPaper`
    - `public const int TextureWidth = 256`, `TextureHeight = 320`
    - `public static Texture2D CreateTexture(int seed)` — papel envejecido determinista.
    - `public static Material CreateMaterial(Texture2D texture)` — URP/Lit, `_BaseMap`, suavidad 0.08, metálico 0.
  - `public readonly struct PilotManualPageText { public readonly string Title; public readonly string Body; public readonly bool IsCover; }`
  - `public static class PilotManualContent`
    - `public const string CoverTitle = "MANUAL DEL PILOTO"`
    - `public static readonly PilotManualPageText[] Pages` — exactamente 7, la 0 es la portada.
  - `public sealed class PilotManualPage : MonoBehaviour`
    - `public int Index { get; }`, `public PilotManualPageText Data { get; }`, `public TextMesh BodyText { get; }`, `public Renderer Paper { get; }`, `public float GlyphHeight { get; }` (metros del glifo del cuerpo)
    - `public static PilotManualPage Create(Transform parent, int index, PilotManualPageText data, Material paper, int pageCount)`
    - `public void FitText()` — mide el bloque de cuerpo y aplica un solo factor proporcional para que quepa en el recuadro interior, sin bajar del glifo mínimo legible.
  - `public sealed class PilotManual : MonoBehaviour, ICabinFocusTarget`
    - `public const int PageCount = 7`, `PageWidth = 0.24f`, `PageHeight = 0.30f`, `PageSpacing = 0.0012f`
    - `public const float FocusDistance = 0.34f`, `FocusTransition = 0.25f`, `TurnDuration = 0.28f`, `TiltDegrees = 10f`
    - `public const int MaxCharsPerLine = 26`, `MaxLinesPerPage = 18`
    - `public const int FontSize = 72`, `public const float ReferenceFontSize = 16f`, `DefaultGlyphHeight = 0.0070f`, `MinGlyphHeight = 0.0048f`, `BodyLineSpacing = 1.05f`
    - `public static float CharacterSizeFor(float glyphHeight)`
    - `public static readonly Vector3 SeatOffset = new Vector3(2.72f, -0.28f, 0f)`
    - `public static PilotManual Create(Transform seat)`
    - `public int CurrentPage { get; }`, `public PilotManualPage PageAt(int index)`, `public PilotManualPage CurrentPageView { get; }`, `public PilotManualPage[] Pages { get; }`
    - `public bool IsFocused { get; private set; }`, `public bool IsHighlighted { get; private set; }`
    - `public bool WorksWithoutPower => true`, `public bool IsPowered => true`
    - `public Vector3 FocusPosition => transform.position + transform.forward * FocusDistance`
    - `public Quaternion FocusRotation => Quaternion.LookRotation(-transform.forward, transform.up)`
    - `public float FocusTransitionDuration => FocusTransition`
    - `public void SetHighlighted(bool highlighted)`, `public void BeginFocus()`, `public void EndFocus()`
    - `public void Tick(float deltaSeconds)` — de momento vacío (lo llena Task 3).

- [ ] **Step 1: Escribe las pruebas que fallan**

```csharp
// Assets/Tests/Editor/PilotManualTests.cs
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class PilotManualTests
{
    private GameObject seat;
    private GameObject cameraGO;
    private CabinCameraLook look;
    private PilotManual manual;

    [SetUp]
    public void SetUp()
    {
        seat = new GameObject("PlayerSeat");
        seat.transform.position = new Vector3(400f, 0f, 0f); // lejos de SampleScene
        cameraGO = new GameObject("Main Camera");
        cameraGO.transform.SetParent(seat.transform, false);
        cameraGO.AddComponent<Camera>();
        look = cameraGO.AddComponent<CabinCameraLook>();
        manual = PilotManual.Create(seat.transform);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(seat);
    }

    private static float Dot(Vector3 a, Vector3 b) => Vector3.Dot(a.normalized, b.normalized);

    [Test]
    public void Manual_HangsBelowTheRightScreen_FacingTheSeat_WithinReticleReach()
    {
        Assert.AreSame(seat.transform, manual.transform.parent, "cuelga de la cabina y viaja con ella");
        Vector3 local = seat.transform.InverseTransformPoint(manual.transform.position);
        Assert.AreEqual(2.72f, local.x, 1e-3f);
        Assert.AreEqual(-0.28f, local.y, 1e-3f);
        Assert.AreEqual(0f, local.z, 1e-3f);
        Assert.LessOrEqual(local.magnitude, 3f, "la retícula alcanza 3 m");
        Assert.Greater(Dot(manual.transform.forward, -seat.transform.right), 0.98f, "la hoja mira al asiento");
        Assert.AreEqual(PilotManual.TiltDegrees, Vector3.Angle(Vector3.up, manual.transform.up), 0.01f);
    }

    [Test]
    public void Reticle_FindsTheManualAsAnInstrument()
    {
        var ray = new Ray(cameraGO.transform.position, (manual.transform.position - cameraGO.transform.position).normalized);
        RaycastHit[] hits = Physics.RaycastAll(ray, 4f);
        Collider hit = hits.Select(h => h.collider)
            .FirstOrDefault(c => c.GetComponentInParent<PilotManual>() != null);

        Assert.IsNotNull(hit, "la hoja tiene collider y la retícula la alcanza");
        CabinCameraLook.ResolvePointerTarget(hit, false, out CabinInteractable interactable, out ICabinFocusTarget target);
        Assert.IsNull(interactable);
        Assert.AreSame(manual, target);
    }

    [Test]
    public void OpeningTheManual_StopsAtReadingDistance_AndReleasesTheCursor()
    {
        Assert.IsTrue(look.EnterFocus(manual));
        look.AdvanceScreenFocus(PilotManual.FocusTransition + 0.01f);

        Assert.AreEqual(ScreenFocusPhase.Focused, look.FocusPhase);
        Assert.AreSame(manual, look.FocusedTarget);
        Assert.IsTrue(look.IsCursorReleased);
        Assert.IsTrue(look.IsExitButtonVisible);
        Assert.AreEqual(PilotManual.FocusDistance,
            Vector3.Distance(cameraGO.transform.position, manual.FocusPosition), 1e-3f);
        Assert.Greater(Dot(cameraGO.transform.forward, manual.transform.forward), 0.99f, "mira la hoja de frente");
    }

    [Test]
    public void ClosingReturnsToTheWall()
    {
        look.EnterFocus(manual);
        look.AdvanceScreenFocus(0.3f);
        Assert.IsTrue(look.ExitScreenFocus());
        look.AdvanceScreenFocus(0.3f);

        Assert.AreEqual(ScreenFocusPhase.None, look.FocusPhase);
        Assert.IsFalse(look.IsCursorReleased);
        Assert.Less(Vector3.Distance(Vector3.zero, cameraGO.transform.localPosition), 1e-4f);
    }

    [Test]
    public void Manual_StaysOpenWhenTheVehicleShutsDown()
    {
        look.ManualActionsOnly = true;
        Assert.IsTrue(look.EnterFocus(manual), "el papel se lee sin energía");
        look.AdvanceScreenFocus(0.3f);

        look.CancelUnpoweredInteraction();

        Assert.AreEqual(ScreenFocusPhase.Focused, look.FocusPhase, "apagar la cabina no cierra el manual");
    }

    [Test]
    public void EveryPage_HasTitleAndBody_AndFitsInsideTheSheet()
    {
        Assert.AreEqual(PilotManual.PageCount, manual.Pages.Length);
        Assert.AreEqual(7, PilotManualContent.Pages.Length);
        Assert.IsTrue(PilotManualContent.Pages[0].IsCover);

        foreach (PilotManualPage page in manual.Pages)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(page.Data.Title), "página " + page.Index + " sin título");
            Assert.IsFalse(string.IsNullOrWhiteSpace(page.Data.Body), "página " + page.Index + " sin cuerpo");

            Bounds text = page.BodyText.GetComponent<MeshRenderer>().bounds;
            Bounds sheet = page.Paper.bounds;

            Assert.GreaterOrEqual(text.min.y, sheet.min.y + 0.008f, "el texto se sale por abajo: " + page.Index);
            Assert.LessOrEqual(text.max.y, sheet.max.y - 0.008f, "el texto se sale por arriba: " + page.Index);
            Assert.GreaterOrEqual(text.min.x, sheet.min.x + 0.008f, "el texto se sale a la izquierda: " + page.Index);
            Assert.LessOrEqual(text.max.x, sheet.max.x - 0.008f, "el texto se sale a la derecha: " + page.Index);
            Assert.GreaterOrEqual(page.GlyphHeight, PilotManual.MinGlyphHeight, "letra ilegible en la página " + page.Index);
        }
    }

    [Test]
    public void Wrapping_RespectsTheLineWidth_AndNeverBreaksWords()
    {
        string body = PilotManualContent.Pages[2].Body;
        string[] lines = ManualText.Wrap(body, PilotManual.MaxCharsPerLine);
        Assert.LessOrEqual(lines.Length, PilotManual.MaxLinesPerPage);
        Assert.IsTrue(lines.All(line => line.Length <= PilotManual.MaxCharsPerLine));

        string reflowed = string.Join(" ", lines);
        Assert.AreEqual(body.Replace("\n", " ").Trim(), reflowed.Trim(), "no se pierde ni se corta ninguna palabra");
        Assert.LessOrEqual(ManualText.LongestWord(body), PilotManual.MaxCharsPerLine);
    }

    [Test]
    public void PaperTexture_IsAgedPaper()
    {
        Texture2D texture = ManualPaper.CreateTexture(1977);
        Color center = texture.GetPixel(ManualPaper.TextureWidth / 2, ManualPaper.TextureHeight / 2);
        Color corner = texture.GetPixel(2, 2);

        Assert.AreEqual(0.80f, center.r, 0.10f);
        Assert.AreEqual(0.75f, center.g, 0.10f);
        Assert.AreEqual(0.60f, center.b, 0.10f);
        Assert.Less(corner.grayscale, center.grayscale, "el borde está más oscurecido que el centro");
    }
}
```

- [ ] **Step 2: Ejecuta y confirma que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "PilotManualTests"`
Expected: FAIL de compilación: no existen `PilotManual`, `PilotManualPage`, `PilotManualContent`, `ManualPaper` ni `ManualText`.

- [ ] **Step 3: Escribe el contenido: las siete hojas**

`PilotManualContent.Pages` con exactamente estos textos (portada aparte). Se copian tal cual: son la voz del manual, no un resumen del GDD.

```csharp
public static readonly PilotManualPageText[] Pages =
{
    new PilotManualPageText("MANUAL DEL PILOTO", "ROVER DIVE\nCABINA DE OBSERVACIÓN\n\n«No mire afuera.\nMire la pantalla.»\n\nEdición para unidades sumergidas.\nPropiedad de la compañía.\nNo retirar.", true),

    new PilotManualPageText("ANTES DE OPERAR",
        "Esta cabina no tiene ventanas. Lo que hay fuera solo existe cuando un sensor lo alumbra. " +
        "Cada barrido gasta energía y enciende una luz hacia fuera: algo puede notarla. " +
        "Los sensores no ven, miden. Lo que no miden no aparece en la pantalla, y lo que no aparece puede matarle. " +
        "Compruebe el suelo antes de avanzar y el techo antes de seguir. No es lo mismo.", false),

    new PilotManualPageText("SENSOR FRONTAL",
        "Dos líneas rectas, una por oruga, hasta donde aguante la pulsación. Mantenga el botón: la distancia sube sola; " +
        "suelte cuando tenga bastante. Palomita: camino libre. Cruz: algo lo corta. " +
        "No detecta huecos ni desniveles; un suelo que no ve no existe. " +
        "Si una línea se corta y la otra no, rodee por el lado limpio.", false),

    new PilotManualPageText("SENSOR IZQUIERDO",
        "Barre el suelo del costado y un tramo corto hacia atrás; nada del frente. " +
        "Una el patrón de tres puntos verdes. Si falla, el patrón cambia solo. " +
        "Devuelve una única línea: el borde del terreno firme. De este lado se puede pisar; del otro, no. " +
        "Mírelo antes de girar o de retroceder pegado a un borde.", false),

    new PilotManualPageText("SENSOR DERECHO",
        "Mira alto y lejos: solo lo que está a la altura del techo. Ordene las seis figuras de abajo arriba: " +
        "cuadrados a la izquierda, triángulos a la derecha. Un error cambia el orden. " +
        "Una onda sale al frente y se detiene en lo que golpea: esa silueta es lo que le arrancará la antena. " +
        "Lo que pasa por debajo no aparece; combine este barrido con el frontal.", false),

    new PilotManualPageText("SENSOR TRASERO",
        "El abanico más largo y más ancho: suelo y presencia, todo detrás. " +
        "Pulse las casillas en orden: uno, dos, tres. " +
        "Traza el borde del terreno firme y, si algo vivo entra en el abanico, un punto azul lo delata. " +
        "Actualiza en tiempo real mientras dura. Si el punto azul crece, no siga mirando: acelere.", false),

    new PilotManualPageText("NOTAS DEL PILOTO ANTERIOR",
        "La compañía dice que el marcador azul es un fallo del sensor. No lo es. " +
        "Si aparece dos veces en el mismo barrido, ya está cerca. " +
        "La reversa se lo lleva encima; úsela solo si el suelo de atrás está confirmado. " +
        "No apague el motor para esconderse: el oxígeno no espera.\n— R.V., unidad 04.", false),
};
```

- [ ] **Step 4: Escribe `ManualText` (ajuste de línea por palabras)**

`Wrap` recorre las palabras separándolas por espacios y saltos de línea, acumula en la línea actual mientras `line.Length + 1 + word.Length <= maxCharsPerLine`, y abre línea nueva cuando no cabe; una línea vacía del texto original produce una línea vacía en el resultado. `LongestWord` devuelve la palabra más larga del cuerpo. Sin heurísticas de guionado: una palabra nunca se parte.

- [ ] **Step 5: Escribe `ManualPaper` (papel envejecido determinista)**

Textura `256 × 320` con `new System.Random(seed)`: base `(0.80, 0.75, 0.60)`, grano de ±0.03 por píxel, borde que oscurece hasta 0.55× en los 10 px exteriores, cuatro manchas circulares de café (radio 12–26 px, alfa 0.10–0.18, tono `(0.62, 0.48, 0.30)`) y dos pliegues verticales tenues. `filterMode = Bilinear`, `wrapMode = Clamp`, `Apply()`. Material URP/Lit con `_BaseMap`, `_Smoothness 0.08`, `_Metallic 0`, color blanco (la textura manda).

- [ ] **Step 6: Escribe `PilotManualPage`**

Crea, bajo `parent`: la hoja (cubo `PageWidth × PageHeight × 0.0012`, con material de papel y `BoxCollider` de 4 mm de espesor para el rayo), un grupo `Content` con el texto, el título, la línea y el número de página, y la flecha ◀ del pie con su collider. El cuerpo va en un `TextMesh` (`fontSize = 72`, `anchor = UpperLeft`, `alignment = Left`, `lineSpacing = 1.05`, color `(0.18, 0.13, 0.09)`) en la esquina superior izquierda del recuadro interior de `0.20 × 0.26`; el glifo se pide en metros y se convierte con `CharacterSizeFor`: título `0.009`, número `0.0048`, flecha `0.0055`, cuerpo `DefaultGlyphHeight` (`0.007`). El cuerpo se rellena con `string.Join("\n", ManualText.Wrap(data.Body, PilotManual.MaxCharsPerLine))`. `FitText()` pone el glifo por defecto, reconstruye el mesh, mide el bloque con `MeshRenderer.bounds` pasado a espacio local y aplica **un solo** factor proporcional `min(ancho/0.19, alto/0.19)`; nunca baja de `MinGlyphHeight` (`0.0048`). Reasignar `text.text` es lo que fuerza a `TextMesh` a regenerar el mesh con el tamaño nuevo (no tiene `MeshFilter`). La portada usa el título a `0.0105` centrado y el resto del texto centrado a `0.0055`, sin ajuste de cuerpo.

- [ ] **Step 7: Escribe `PilotManual` y su construcción**

`Create(seat)`:
1. Raíz `PilotManual` hija del asiento, en `seat.TransformPoint(SeatOffset)`, rotación `Quaternion.LookRotation(-seat.right, seat.up) * Quaternion.Euler(TiltDegrees, 0f, 0f)`.
2. Tablero `0.30 × 0.38 × 0.012` detrás de las hojas (z = −0.010), con material metálico URP/Lit (metálico 0.8, suavidad 0.55, color `(0.35, 0.36, 0.38)`), `BoxCollider`.
3. Brazo hasta la pared: barra de 0.75 m desde el centro del tablero hacia +Z local (hacia la pared) y una placa de 0.10 × 0.10 en el extremo.
4. Pinza superior: dos placas metálicas y un tornillo, sobre el borde superior del tablero.
5. Las 7 hojas con `PilotManualPage.Create`, separadas `PageSpacing` hacia −Z local (la 0 al frente).
6. `OutlineHighlighter` con `targetRenderers` = tablero, pinza y hoja 0.
7. Componente `PilotManual` configurado con `Pages` y `CurrentPage = 0`.

`SetHighlighted` enciende el contorno; `BeginFocus`/`EndFocus` marcan `IsFocused` y apagan el contorno.

- [ ] **Step 8: Engánchalo a la cabina de pruebas**

En `CabinTestRig.BuildTestCabin`, justo después de `ProvisionalSensorScreens.Build(seat, ...)`:

```csharp
// Manual del piloto (HU del 29/11/2026): papel viejo en la pared derecha, debajo del Sensor Derecho.
PilotManual.Create(seat);
```

- [ ] **Step 9: Ejecuta y ajusta**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "PilotManualTests|CabinTestRigHierarchyTests"`
Expected: PASS. Si `EveryPage_…FitsInsideTheSheet` falla por `CharacterSize < 0.0095`, el texto de esa hoja se acorta (nunca se baja el mínimo legible): recortar la frase menos útil y volver a correr.

- [ ] **Step 10: Commit**

```bash
git add Assets/Scripts/Manual Assets/Scripts/Debug/CabinTestRig.cs \
        Assets/Tests/Editor/PilotManualTests.cs Assets/Tests/Editor/PilotManualTests.cs.meta
git commit -m "feat(cabina): el manual del piloto cuelga de la pared derecha y se abre a 0.34 m"
```

---

## HU B — Se puede hojear el manual (2 SP)

### Task 3: Pasar hoja: la pila, el volteo y las flechas

**Files:**
- Modify: `Assets/Scripts/Manual/PilotManual.cs`
- Modify: `Assets/Scripts/Manual/PilotManualPage.cs`
- Test: `Assets/Tests/Editor/PilotManualTurningTests.cs` (+ `.meta`)

**Interfaces:**
- Consumes: `PilotManual.Create`, `PilotManual.PageAt`, `PilotManual.Tick`, `PilotManualPage.Create`, `PilotManual.FocusPosition`.
- Produces:
  - `PilotManualPage`:
    - `public float Angle { get; }` — 0 = hoja al frente, 180 = volteada sobre el lomo.
    - `public void SetAngle(float degrees)` — rota alrededor del borde superior y oculta el texto a partir de 90°.
    - `public void SetVisible(bool visible)`
    - `public Collider HitCollider { get; }` (la hoja) y `public Collider BackArrowCollider { get; }` (la flecha ◀)
  - `PilotManual`:
    - `public bool IsTurning { get; }`, `public float TurnProgress { get; }` (0..1)
    - `public bool CanTurnForward { get; }` (`CurrentPage < PageCount - 1 && !IsTurning`)
    - `public bool CanTurnBackward { get; }` (`CurrentPage > 0 && !IsTurning`)
    - `public bool TurnForward()` / `public bool TurnBackward()` — false si no se puede; arrancan la animación.
    - `public bool ClickAtRay(Ray ray)` — avanza si el rayo da en la hoja actual, retrocede si da en la flecha ◀; false si no da en ninguna (es la zona del botón de salida). No hace nada si el manual no está abierto (`IsFocused`) o si hay un volteo en curso.
    - `public bool ClickAt(Vector2 screenPoint)` — `ClickAtRay(Camera.main.ScreenPointToRay(point))`, con respaldo a `FindFirstObjectByType<Camera>()` cuando `Camera.main` no existe (pruebas y escena sin etiqueta).
    - `public void Tick(float deltaSeconds)` — avanza la animación y la asienta al terminar.

- [ ] **Step 1: Escribe las pruebas que fallan**

```csharp
// Assets/Tests/Editor/PilotManualTurningTests.cs
using NUnit.Framework;
using UnityEngine;

public class PilotManualTurningTests
{
    private GameObject seat;
    private GameObject cameraGO;
    private PilotManual manual;

    [SetUp]
    public void SetUp()
    {
        seat = new GameObject("PlayerSeat");
        seat.transform.position = new Vector3(400f, 0f, 0f);
        cameraGO = new GameObject("Main Camera");
        cameraGO.transform.SetParent(seat.transform, false);
        cameraGO.AddComponent<Camera>().enabled = true;
        cameraGO.AddComponent<CabinCameraLook>();
        manual = PilotManual.Create(seat.transform);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(seat);
    }

    private void Turn(int times)
    {
        for (int i = 0; i < times; i++)
        {
            Assert.IsTrue(manual.TurnForward());
            manual.Tick(PilotManual.TurnDuration + 0.01f);
        }
    }

    [Test]
    public void StartsOnTheCover_AndCannotGoBack()
    {
        Assert.AreEqual(0, manual.CurrentPage);
        Assert.IsFalse(manual.CanTurnBackward);
        Assert.IsFalse(manual.TurnBackward());
        Assert.AreEqual(0f, manual.PageAt(0).Angle, 1e-3f);
    }

    [Test]
    public void TurnForward_AnimatesTheSheet_AndOnlyThenAdvances()
    {
        Assert.IsTrue(manual.TurnForward());
        Assert.IsTrue(manual.IsTurning);
        manual.Tick(PilotManual.TurnDuration * 0.5f);

        Assert.AreEqual(0, manual.CurrentPage, "la hoja sigue siendo la 0 a medio girar");
        Assert.AreEqual(90f, manual.PageAt(0).Angle, 5f, "a mitad de giro la hoja está de canto");

        manual.Tick(PilotManual.TurnDuration);
        Assert.IsFalse(manual.IsTurning);
        Assert.AreEqual(1, manual.CurrentPage);
        Assert.IsFalse(manual.PageAt(0).gameObject.activeSelf, "la hoja girada queda detrás de la pila");
        Assert.IsTrue(manual.PageAt(1).gameObject.activeSelf);
    }

    [Test]
    public void ASecondClickWhileTurning_IsIgnored()
    {
        manual.TurnForward();
        manual.Tick(PilotManual.TurnDuration * 0.4f);

        Assert.IsFalse(manual.TurnForward(), "no se salta una hoja a medio girar");
        manual.Tick(PilotManual.TurnDuration);
        Assert.AreEqual(1, manual.CurrentPage);
    }

    [Test]
    public void TurnBackward_ReturnsTheSheetToTheFront()
    {
        Turn(2);
        Assert.IsTrue(manual.TurnBackward());
        manual.Tick(PilotManual.TurnDuration + 0.01f);

        Assert.AreEqual(1, manual.CurrentPage);
        Assert.IsTrue(manual.PageAt(1).gameObject.activeSelf);
        Assert.AreEqual(0f, manual.PageAt(1).Angle, 1e-3f);
    }

    [Test]
    public void TheLastSheet_CannotTurnForward()
    {
        Turn(PilotManual.PageCount - 1);
        Assert.AreEqual(PilotManual.PageCount - 1, manual.CurrentPage);
        Assert.IsFalse(manual.CanTurnForward);
        Assert.IsFalse(manual.TurnForward());
    }

    [Test]
    public void ClickingTheSheet_Advances_ClickingTheArrow_GoesBack()
    {
        var look = cameraGO.GetComponent<CabinCameraLook>();
        var cam = cameraGO.GetComponent<Camera>();
        look.EnterFocus(manual);
        look.AdvanceScreenFocus(PilotManual.FocusTransition + 0.01f);

        Vector3 pageCenter = manual.CurrentPageView.Paper.bounds.center;
        Assert.IsTrue(manual.ClickAtRay(new Ray(cam.transform.position, (pageCenter - cam.transform.position).normalized)), "clic sobre la hoja");
        manual.Tick(PilotManual.TurnDuration + 0.01f);
        Assert.AreEqual(1, manual.CurrentPage);

        Vector3 arrow = manual.CurrentPageView.BackArrowCollider.bounds.center;
        Assert.IsTrue(manual.ClickAtRay(new Ray(cam.transform.position, (arrow - cam.transform.position).normalized)), "clic sobre la flecha");
        manual.Tick(PilotManual.TurnDuration + 0.01f);
        Assert.AreEqual(0, manual.CurrentPage);
    }

    [Test]
    public void ARayThatMissesTheSheet_DoesNotTurnIt()
    {
        var look = cameraGO.GetComponent<CabinCameraLook>();
        var cam = cameraGO.GetComponent<Camera>();
        look.EnterFocus(manual);
        look.AdvanceScreenFocus(PilotManual.FocusTransition + 0.01f);

        Vector3 below = manual.transform.position + Vector3.down * 0.35f;
        Assert.IsFalse(manual.ClickAtRay(new Ray(cam.transform.position, (below - cam.transform.position).normalized)));
        Assert.AreEqual(0, manual.CurrentPage);

        look.ExitScreenFocus();
        Assert.IsFalse(manual.ClickAtRay(new Ray(cam.transform.position, (manual.transform.position - cam.transform.position).normalized)),
            "con el manual cerrado ningún clic pasa hoja");
    }
}
```

- [ ] **Step 2: Ejecuta y confirma que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "PilotManualTurningTests"`
Expected: FAIL de compilación: no existen `IsTurning`, `TurnForward`, `TurnBackward`, `ClickAt`, `Angle`, `HitCollider`, `BackArrowCollider`.

- [ ] **Step 3: Dale lomo a la hoja**

En `PilotManualPage.Create`, la hoja cuelga de un pivote en su borde superior: el GameObject de la página se coloca en el borde superior de la hoja y el cubo de papel se desplaza `−PageHeight/2` en Y local. Añade a la hoja un `BoxCollider` (espesor 0.004) y, al pie de la hoja, la flecha de volver: un cubo de `0.055 × 0.034 × 0.008` con `BoxCollider` y un chevrón «<» hecho con dos trazos inclinados (como las marcas ✓/X de las pantallas; la fuente interna no garantiza el glifo ◀), a 0.012 del borde izquierdo y 0.024 del inferior. `SetAngle(degrees)` aplica `Quaternion.Euler(-degrees, 0f, 0f)` al pivote y apaga el grupo `Content` cuando `degrees > 90` (la hoja se ve por detrás).

- [ ] **Step 4: Escribe la máquina de estados del volteo en `PilotManual`**

Un solo volteo a la vez: `turningPage` (la hoja que gira: la actual al avanzar, la anterior al retroceder), `turning` (bool), `turnFrom`, `turnTo`, `turnProgress`. `TurnForward` valida `CanTurnForward`, fija `turningPage = CurrentPageView`, `turnFrom = 0`, `turnTo = 180`, `turning = true`. `TurnBackward` activa la hoja anterior, la pone en 180, fija `turningPage` en ella, `turnFrom = 180`, `turnTo = 0`. `Tick(dt)` suma `dt / TurnDuration`, aplica `turningPage.SetAngle(Lerp(turnFrom, turnTo, SmoothStep(0,1,p)))`, y al llegar a 1 completa: en avance, `CurrentPage++` y `SetVisible(false)` de la hoja girada; en retroceso, `CurrentPage--` y la hoja queda visible con ángulo 0. Las hojas posteriores a `CurrentPage` quedan activas (tapadas por la actual) y las anteriores inactivas.

- [ ] **Step 5: Conecta el clic**

`ClickAtRay(ray)` se niega si `!IsFocused` o si hay un volteo en curso; con `Physics.RaycastAll` busca el collider de la hoja actual (avanza) o el `BackArrowCollider` de la hoja anterior (retrocede). `ClickAt(point)` lo alimenta con `Camera.main.ScreenPointToRay(point)` (respaldo `FindFirstObjectByType<Camera>()`), y `Update` llama a `ClickAt(Mouse.current.position.ReadValue())` solo si `IsFocused` y `Mouse.current.leftButton.wasPressedThisFrame`. `Tick` corre en `Update` siempre que haya un volteo, aunque el jugador salga del manual (la hoja termina de girar).

- [ ] **Step 6: Ejecuta las pruebas nuevas y las de Task 2**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "PilotManualTurningTests|PilotManualTests"`
Expected: PASS. Si `ClickingTheSheet_…` falla por el rayo, comprobar que la hoja tiene collider propio (creado en Step 3) y que `Physics.SyncTransforms` se llama tras crear el manual (ya está en el `SetUp`).

- [ ] **Step 7: Commit**

```bash
git add Assets/Scripts/Manual/PilotManual.cs Assets/Scripts/Manual/PilotManualPage.cs \
        Assets/Tests/Editor/PilotManualTurningTests.cs Assets/Tests/Editor/PilotManualTurningTests.cs.meta
git commit -m "feat(cabina): se puede hojear el manual del piloto con clic y flecha"
```
---

## Notas de ejecución (correcciones tras la primera pasada en Play)

Lo que la primera prueba en el juego destapó, y cómo quedó:

- **El texto salió espejado.** El `TextMesh` de este proyecto se lee desde su −Z (las etiquetas de las
  pantallas de sensor ya giran 180° por eso). El contenido de cada hoja vive ahora en un grupo girado
  180° en Y, con el texto a `z = −0.0012` para caer delante del papel. Lo fija
  `PilotManualTests.BodyText_IsTurnedToBeReadFromTheSeat`.
- **La hoja se veía casi negra** con la cabina a oscuras. El material del papel lleva una emisión
  tenue `(0.26, 0.23, 0.18)` que no borra la textura.
- **El manual se quedaba atorado en la última hoja.** El hojeo es ahora circular: de la última, el clic
  hace caer la tapa sobre la pila y vuelve a la portada; de la portada, el chevrón levanta la tapa y
  abre la última. `CanTurnForward` y `CanTurnBackward` son `!turning`, y las pruebas
  `TheLastSheet_TurnsBackToTheCover_AndCanBeLeafedAgain` y
  `StartsOnTheCover_AndTheArrowOpensTheLastSheet` fijan el ciclo.
- **El chevrón era una zona de 5,5 × 3,4 cm y se perdía.** Ahora es de 8 × 5 cm con los trazos más
  largos (0,032 m), porque es la única vuelta atrás.
- **Tamaño de letra:** el recuadro del cuerpo es 0,19 × 0,185 m; con quince líneas el glifo queda en
  ~6,4 mm. Para subirlo hay que acortar el texto de cada hoja o agrandar la hoja (decisión del PM).
- **Sin chevrón: el papel es el control.** El PM rechazó la flecha impresa («le quita esa realidad»). Se
  quitó el chevrón, su collider y `TurnBackward`; hoyear es un clic sobre la hoja y el ciclo cierra solo
  en la última. No hay vuelta atrás: para releer se vuelve a empezar.
- **Crujido de papel al pasar hoja.** Tres clips sintetizados (`Assets/Resources/Audio/Manual/page_turn_1..3.wav`,
  ruido rosa filtrado en dos siseos, mono 44.1 kHz, ≈ −26 LUFS) que se rotan para que siete hojas no
  suenen iguales. Una sola voz con `Stop()` antes de `Play()`, `spatialBlend = 0` y el grupo SFX del
  mezclador (cargado de `Resources`), sin tocar la escena. `PilotManual` expone `PageTurnCount` y
  `LastPageTurnClip` para que las pruebas midan la rotación sin depender del audio real.
- **Se veían todas las hojas encimadas.** Con las siete activas y 1.2 mm de separación, el texto de cada
  hoja (que vuela delante de su papel) asomaba por delante del papel de la anterior y se leían todos los
  cuerpos a la vez. Ahora la separación entre hojas es de **2 mm**, el papel de **0.8 mm** y el texto vuela
  **0.6 mm** (cabe en el hueco), y **solo se dibuja la hoja abierta**: las demás se activan una justo
  antes del giro y se apagan al terminar. Lo fijan `OnlyTheOpenSheet_IsDrawn` y la medición de
  `EveryPage_HasTitleAndBody_AndFitsInsideTheSheet` (que enciende cada hoja para medirla).
- **El papel no se veía como papel.** Con el shader Lit la hoja se dibujaba casi negra y el texto parecía
  flotar; su emisión tampoco se aplicaba en este setup (se probó `_EMISSION` + `_EmissionMap` sin
  efecto visible en Play). El papel pasó a **URP/Unlit** con su textura como color base: se ve el beige,
  el grano, las manchas y el borde oscurecido sin depender de la luz de la cabina, y la tinta quedó casi
  negra. Lo fija `ThePaper_IsDrawnWithoutDependingOnTheCabinLight`.
- **El manual quedó en dos hojas (29/11/2026, PM).** Portada + una hoja de instrucciones con el texto
  sencillo de todos los sistemas, en voz del piloto anterior. Se quitó una hoja por sensor y el texto se
  apretó lo justo (sin perder ningún dato) para que quepa legible en una sola hoja: `MaxCharsPerLine = 40`,
  cuerpo de 0.195 × 0.225 m, glifo resultante ≈ 5.9 mm. `PilotManual.PageCount` ya no es constante:
  sale de `PilotManualContent.Pages.Length`.
- **Misterio en la hoja (29/11/2026, PM).** La hoja de instrucciones lleva la mancha de una mano
  sangrienta en la esquina inferior derecha. No se modela ni se dibuja a mano: es una **foto real
  recortada** (`Assets/Resources/Manual/handprint.png`, con alfa) puesta como calcomanía —un cuadro
  delante del papel— en `PilotManualPage.CreateHandprint`. Queda fuera del cuerpo de texto: lo fija
  `TheInstructionSheet_HasAHandprintInTheCorner_ThatDoesNotCoverTheText`, que compara las cajas del papel
  y de la mancha. La portada va limpia y sin más texto que «MANUAL DEL PILOTO» y, debajo, «- R.V U04». La última
  línea de la hoja de instrucciones es «Evita el contacto si encuentras algo.». Crédito y licencia del original en `docs/credits-assets.md`
  (Wikimedia, CC BY-SA 3.0).
