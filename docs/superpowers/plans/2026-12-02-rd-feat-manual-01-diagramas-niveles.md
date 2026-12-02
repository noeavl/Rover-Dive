# RD-FEAT-MANUAL-01 — Diagramas de Nivel 1 y Nivel 2 en el Manual del Piloto

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Añadir exactamente dos hojas al final del manual del piloto —«Nivel 1» y «Nivel 2»—, cada una con su título manuscrito y un diagrama fijo del nivel dibujado a mano sobre el mismo papel envejecido, sin tocar el visor ni la paginación existentes.

**Architecture:** El manual ya se construye por código en `PilotManual`/`PilotManualPage` con papel generado (`ManualPaper`) y texto `TextMesh`. Se añade un generador determinista `ManualDiagram` que convierte el `LevelLayout` real (cargado desde los JSON de `StreamingAssets`) en una `Texture2D` con tinta oscura, contorno irregular y marcadores de inicio/meta; la hoja lo pinta en un `Quad` sin collider, ajustado por aspecto dentro de los márgenes. El contenido de las hojas vive en `PilotManualContent.Pages`, de donde sale `PageCount`, así que la navegación y el contador «N / total» se actualizan solos.

**Tech Stack:** Unity 6000.0.83f1, URP, C#, `TextMesh` (`LegacyRuntime.ttf`), `Texture2D`/`Sprite`/`Quad`, NUnit EditMode, `CabinTestRig` en runtime.

**Spec:** Petición del PM «Añadir los diagramas del Nivel 1 y Nivel 2 al Manual del Piloto» (ID propuesto RD-FEAT-MANUAL-01, 02/12/2026). El adjunto HTML `diagrama_de_niveles_level_design_blueprint (1)` y las capturas de la portada/«EL ROVER» **no están en el repositorio**; este plan se ancla a los datos reales del juego (`Assets/StreamingAssets/Config/Levels/*.json`) y al estilo ya implementado (`ManualPaper`, tablero metálico). La imagen adjunta no pudo leerse (el modelo no admite entrada de imágenes).

## Global Constraints

- **Rama:** se trabaja sobre la rama ya activa `feature/rd-feat-manual-01-diagramas-niveles`; base `main` (confirmar con el PM antes del primer commit).
- **Un commit por tarea**, sobre esa rama; `git status` limpio antes de stagear.
- **Todo archivo nuevo lleva su `.meta`**; Unity los genera al importar y se añaden al commit de la tarea.
- **Ningún YAML ni escena a mano:** el manual y los diagramas se construyen por código; no se tocan escenas, prefabs ni `ProjectSettings`.
- **Reutilizar el visor actual:** no añadir botones, gestos, teclado ni un visor independiente. El único control sigue siendo el clic sobre la hoja.
- **El diagrama es referencia fija:** no muestra posición del rover/monstruo, no se conecta a sensores y no traza rutas.
- **No tocar niveles:** ni `Mision1_Tutorial.json`, ni `Mision2_Plano.json`, ni colisiones, sensores, metas o comportamiento del monstruo.
- **Contenido exacto por hoja:** un solo título y el diagrama; sin leyendas, coordenadas, escalas, instrucciones ni textos explicativos.
- **Estilo:** reutilizar `ManualPaper` (papel envejecido) y el tablero metálico; tinta oscura `(0.10, 0.08, 0.06)`, grosor levemente variable y bordes ligeramente irregulares.
- **Pruebas en batchmode**, con el Editor cerrado (si está abierto, batchmode no toma el lock):
  `"/Applications/Unity/Hub/Editor/6000.0.83f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter <Clase> -testResults Logs/<Clase>.xml`
- **No se toca Asana, `SCRUM.md` ni HUs de otros sprints** sin instrucción explícita.

## Review Focus

Cinco clases de entrada/fallo que la petición implica y que ninguna prueba cubre hoy; cada una se ancla a la tarea que posee el código.

1. **El Nivel 2 es mucho más alto que el ancho de la hoja** (33 filas × 16 columnas en el JSON; el spec dice 34): el diagrama debe encajarse por aspecto (bandas libres), nunca estirarse ni recortarse. → Task 2.
2. **El jugador hace clic o arrastra sobre el dibujo**: no debe mover el mapa, seleccionar símbolos, iniciar el nivel ni activar el rover; el único efecto es pasar la hoja, como en el resto del papel. → Task 2.
3. **El contador de páginas**: debe reflejar el nuevo total («3 / 4», «4 / 4») sin imprimir números dentro del arte. → Task 2.
4. **El contorno del Nivel 1 es irregular y el del Nivel 2 rectangular**: el suelo, el vacío y cada bloque deben coincidir con el `LevelLayout`; nada añadido, omitido ni desplazado. → Task 1.
5. **Inicio y meta**: los marcadores deben caer en las celdas declaradas (`LevelLayout.Start`, `LevelLayout.Goal`), no en una esquina genérica. → Task 1.

## Decisiones explícitas

Supuestos que la petición no resuelve y que este plan fija. Ninguno se aplica en silencio; los ratifica el PM.

- **Fuente de verdad del dibujo: los JSON del repo.** El HTML/blueprint y las capturas no están en el repositorio. Las dimensiones y coordenadas de la petición (Nivel 1: 17×23, inicio (1,22), meta (6,0); Nivel 2: 17×34, inicio (8,33), meta (9,0)) **no coinciden** con los datos reales (Nivel 1: 23 columnas × 16 filas; Nivel 2: 16 × 33; inicio/meta en otras celdas). El diagrama se genera desde `LevelLayout`, que es lo que el juego usa y lo que las pruebas pueden verificar. Si el PM entrega el HTML, solo cambia `ManualDiagram`; la integración no se toca.
- **Navegación hacia atrás: no existe en el visor actual.** `PilotManual` solo tiene `TurnForward()` y en la última hoja el clic vuelve a la portada (bucle). La petición pide «al retroceder, orden inverso», pero también prohíbe añadir botones o gestos. Se conserva el bucle hacia delante y se documenta la limitación; si el PM exige retroceso, es una tarea aparte que rompe la restricción de «no nuevos controles».
- **Título «manuscrito»:** el proyecto no tiene fuente manuscrita (usa `LegacyRuntime.ttf`). Se usa el mismo `TextMesh` en itálica y tinta oscura; el acabado puede cambiar, la lectura no.
- **Rótulos «Inicio»/«Meta»:** dos `TextMesh` pequeños dentro del dibujo, junto a su marcador; no son una leyenda aparte.
- **Diagrama generado por código, no un PNG nuevo:** igual que el papel y la huella; así el dibujo sigue al JSON y no hay assets opacos.
- **Base:** rama `feature/rd-feat-manual-01-diagramas-niveles` (ya activa); base `main` por confirmar.

## File Structure

- `Assets/Scripts/Manual/ManualDiagram.cs` (nuevo): convierte un `LevelLayout` en una `Texture2D` de tinta sobre transparencia; enum `ManualDiagramLevel`.
- `Assets/Scripts/Manual/PilotManualContent.cs` (modifica): añade las dos hojas de diagrama al final de `Pages`.
- `Assets/Scripts/Manual/PilotManualPage.cs` (modifica): pinta el `Quad` del diagrama, sus rótulos y expone `Diagram`, `StartLabel`, `GoalLabel`, `PageNumber`.
- `Assets/Tests/Editor/ManualDiagramTests.cs` (nuevo): fidelidad del dibujo al `LevelLayout`.
- `Assets/Tests/Editor/PilotManualDiagramTests.cs` (nuevo): hojas, aspecto, solo-lectura y contador.
- `Assets/Tests/Editor/PilotManualTests.cs` (modifica): adapta la prueba que exigía cuerpo en todas las hojas.
- `Assets/Tests/Editor/PilotManualTurningTests.cs` (modifica): orden de las cuatro hojas y bucle final.

---

### Task 1: `ManualDiagram` — el dibujo del nivel desde el `LevelLayout`

**Files:**
- Create: `Assets/Scripts/Manual/ManualDiagram.cs` (+ `.meta`)
- Test: `Assets/Tests/Editor/ManualDiagramTests.cs` (+ `.meta`)

**Interfaces:**
- Consumes: `LevelLayout`, `Mision1TutorialLayout.Create()`, `Mision2PlanoLayout.Create()`, `LevelRock`, `LevelRockKind`.
- Produces:
  - `public enum ManualDiagramLevel { None, Level1, Level2 }`
  - `public static class ManualDiagram`
    - `public const int CellPixels = 16;`
    - `public static LevelLayout LayoutFor(ManualDiagramLevel level)` — devuelve el layout del nivel (`None` → Nivel 1).
    - `public static Texture2D Create(ManualDiagramLevel level)` — textura `RGBA32`, `Bilinear`, `Clamp`, `width = layout.Width * CellPixels`, `height = layout.Height * CellPixels`, fondo transparente.

- [ ] **Step 1: Escribe las pruebas que fallan**

```csharp
// Assets/Tests/Editor/ManualDiagramTests.cs
using NUnit.Framework;
using UnityEngine;

public class ManualDiagramTests
{
    [Test]
    public void Level1_HasTheTutorialSize_AndDrawsGroundVoidAndMarkers()
    {
        LevelLayout layout = Mision1TutorialLayout.Create();
        Texture2D tex = ManualDiagram.Create(ManualDiagramLevel.Level1);

        Assert.AreEqual(layout.Width * ManualDiagram.CellPixels, tex.width);
        Assert.AreEqual(layout.Height * ManualDiagram.CellPixels, tex.height);
        Assert.IsTrue(HasInk(tex, layout.Start), "falta el círculo de inicio");
        Assert.IsTrue(HasInk(tex, layout.Goal.Value), "falta el rombo de meta");
        Assert.IsFalse(HasInk(tex, FirstVoid(layout)), "el vacío se pintó como suelo");
    }

    [Test]
    public void Level2_IsTallerThanWide_AndMatchesThePlanicie()
    {
        LevelLayout layout = Mision2PlanoLayout.Create();
        Texture2D tex = ManualDiagram.Create(ManualDiagramLevel.Level2);

        Assert.AreEqual(layout.Width * ManualDiagram.CellPixels, tex.width);
        Assert.AreEqual(layout.Height * ManualDiagram.CellPixels, tex.height);
        Assert.Greater(tex.height, tex.width, "el Nivel 2 es un plano alto");
        Assert.IsTrue(HasInk(tex, layout.Start));
        Assert.IsTrue(HasInk(tex, layout.Goal.Value));
    }

    [Test]
    public void Rocks_AreDrawnOnTheirCells()
    {
        LevelLayout layout = Mision2PlanoLayout.Create();
        Texture2D tex = ManualDiagram.Create(ManualDiagramLevel.Level2);

        foreach (LevelRock rock in layout.Rocks)
        {
            Assert.IsTrue(HasInk(tex, new Vector2Int(rock.col, rock.row)),
                "roca " + rock.kind + " sin dibujar en " + rock.col + "," + rock.row);
        }
    }

    private static bool HasInk(Texture2D tex, Vector2Int cell)
    {
        int x = Mathf.Clamp((cell.x * 2 + 1) * ManualDiagram.CellPixels / 2, 0, tex.width - 1);
        int y = Mathf.Clamp((cell.y * 2 + 1) * ManualDiagram.CellPixels / 2, 0, tex.height - 1);
        return tex.GetPixel(x, y).a > 0.5f;
    }

    private static Vector2Int FirstVoid(LevelLayout layout)
    {
        for (int r = 0; r < layout.Height; r++)
        {
            for (int c = 0; c < layout.Width; c++)
            {
                if (!layout.IsFloor(new Vector2Int(c, r)))
                {
                    return new Vector2Int(c, r);
                }
            }
        }

        Assert.Fail("el nivel no tiene vacío");
        return default;
    }
}
```

- [ ] **Step 2: Ejecuta y confirma que falla**

Run: `"/Applications/Unity/Hub/Editor/6000.0.83f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter ManualDiagramTests -testResults Logs/ManualDiagramTests.xml`
Expected: FAIL de compilación: no existen `ManualDiagram` ni `ManualDiagramLevel`.

- [ ] **Step 3: Implementa `ManualDiagram`**

`Create` carga el layout con `LayoutFor`, crea un `Color32[]` transparente y dibuja en este orden: relleno de suelo, contorno, rocas, marcadores. El relleno tiñe cada celda de suelo con `new Color(0.35f, 0.28f, 0.18f, 0.20f)` (variación alfa ±0.03 por celda); el contorno recorre las cuatro aristas de cada celda de suelo cuya vecina sea vacía o esté fuera y las traza con `DrawLine` (tinta `Ink`, grosor 1–2 px, jitter perpendicular de ±0.8 px con `System.Random`); las rocas se dibujan en el centro de su celda (disco irregular de radio `0.28 * CellPixels`, o línea gruesa si `kind == Wall`); el inicio es un círculo de radio `0.34 * CellPixels` con un punto central; la meta es un rombo de radio `0.40 * CellPixels` con un punto central. La semilla es `1977` para Nivel 1 y `2026` para Nivel 2 (determinista). Mapeo celda→píxel: `x = (col + 0.5f) * CellPixels`, `y = (row + 0.5f) * CellPixels` (fila 0 = sur = abajo de la textura).

- [ ] **Step 4: Ejecuta y confirma que pasa**

Run: `"/Applications/Unity/Hub/Editor/6000.0.83f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter ManualDiagramTests -testResults Logs/ManualDiagramTests.xml`
Expected: PASS las tres.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Manual/ManualDiagram.cs Assets/Scripts/Manual/ManualDiagram.cs.meta \
        Assets/Tests/Editor/ManualDiagramTests.cs Assets/Tests/Editor/ManualDiagramTests.cs.meta
git commit -m "feat(manual): dibujo determinista del nivel desde el LevelLayout"
```

---

### Task 2: Las dos hojas de diagrama (contenido, trazo, aspecto y solo-lectura)

**Files:**
- Modify: `Assets/Scripts/Manual/PilotManualContent.cs`
- Modify: `Assets/Scripts/Manual/PilotManualPage.cs`
- Test: `Assets/Tests/Editor/PilotManualDiagramTests.cs` (+ `.meta`)

**Interfaces:**
- Consumes: `ManualDiagram`, `ManualDiagramLevel`, `LevelLayout`, `Mision1TutorialLayout.Create()`, `Mision2PlanoLayout.Create()` (Task 1).
- Produces:
  - `PilotManualPageText(string title, string body, bool isCover, ManualDiagramLevel diagram = ManualDiagramLevel.None)`
  - `PilotManualPageText.Diagram { get; }`
  - `PilotManualPage.Diagram { get; }` (`Renderer`), `StartLabel { get; }`, `GoalLabel { get; }` (`TextMesh`), `PageNumber { get; }` (`TextMesh`)
  - `PilotManualContent.Pages` con exactamente 4 entradas: portada, «EL ROVER», «Nivel 1», «Nivel 2».

- [ ] **Step 1: Escribe las pruebas que fallan**

```csharp
// Assets/Tests/Editor/PilotManualDiagramTests.cs
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class PilotManualDiagramTests
{
    private GameObject seat;
    private GameObject cameraGO;
    private CabinCameraLook look;
    private PilotManual manual;

    [SetUp]
    public void SetUp()
    {
        seat = new GameObject("PlayerSeat");
        seat.transform.position = new Vector3(400f, 0f, 0f);
        cameraGO = new GameObject("Main Camera");
        cameraGO.transform.SetParent(seat.transform, false);
        cameraGO.AddComponent<Camera>();
        look = cameraGO.AddComponent<CabinCameraLook>();
        manual = PilotManual.Create(seat.transform);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(seat);

    [Test]
    public void Manual_HasCoverElRoverLevel1Level2_InOrder()
    {
        Assert.AreEqual(4, manual.Pages.Length);
        Assert.AreEqual("MANUAL DEL PILOTO", manual.PageAt(0).Data.Title);
        Assert.AreEqual("EL ROVER", manual.PageAt(1).Data.Title);
        Assert.AreEqual("Nivel 1", manual.PageAt(2).Data.Title);
        Assert.AreEqual("Nivel 2", manual.PageAt(3).Data.Title);
    }

    [Test]
    public void LevelPages_HaveOnlyTitleAndDiagram_NoBodyOrLegend()
    {
        foreach (int index in new[] { 2, 3 })
        {
            PilotManualPage page = manual.PageAt(index);
            Assert.IsTrue(string.IsNullOrEmpty(page.Data.Body), "la hoja " + index + " tiene cuerpo");
            Assert.IsTrue(string.IsNullOrEmpty(page.BodyText.text), "la hoja " + index + " tiene texto de cuerpo");
            Assert.IsNotNull(page.Diagram, "la hoja " + index + " no tiene diagrama");

            string[] allowed = { "Title", "Body", "PageNumber", "StartLabel", "GoalLabel" };
            string[] names = page.GetComponentsInChildren<TextMesh>(true).Select(t => t.name).ToArray();
            Assert.IsTrue(names.All(n => allowed.Contains(n)),
                "la hoja " + index + " tiene texto de más: " + string.Join(",", names));
        }
    }

    [Test]
    public void Diagram_KeepsAspectAndFitsInsideTheSheet()
    {
        manual.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();

        foreach (int index in new[] { 2, 3 })
        {
            PilotManualPage page = manual.PageAt(index);
            bool wasActive = page.gameObject.activeSelf;
            page.gameObject.SetActive(true);

            Texture tex = page.Diagram.sharedMaterial.mainTexture;
            Bounds diagram = page.Diagram.bounds;
            Bounds sheet = page.Paper.bounds;
            page.gameObject.SetActive(wasActive);

            Assert.GreaterOrEqual(diagram.min.x, sheet.min.x + 0.005f, "el diagrama toca el marco: " + index);
            Assert.LessOrEqual(diagram.max.x, sheet.max.x - 0.005f, "el diagrama toca el marco: " + index);
            Assert.GreaterOrEqual(diagram.min.y, sheet.min.y + 0.005f, "el diagrama toca el marco: " + index);
            Assert.LessOrEqual(diagram.max.y, sheet.max.y - 0.005f, "el diagrama toca el marco: " + index);

            float aspect = tex.width / (float)tex.height;
            Assert.AreEqual(aspect, diagram.size.x / diagram.size.y, 0.02f,
                "el diagrama se estiró en la hoja " + index);
        }
    }

    [Test]
    public void Diagram_IsReadOnly_AndClickingItStillOnlyTurnsThePage()
    {
        PilotManualPage page = manual.PageAt(2);
        Assert.IsNull(page.Diagram.GetComponent<Collider>(), "el dibujo captura el clic");

        look.EnterFocus(manual);
        look.AdvanceScreenFocus(PilotManual.FocusTransition + 0.01f);
        var cam = cameraGO.GetComponent<Camera>();

        for (int i = 0; i < 2; i++)
        {
            Assert.IsTrue(manual.TurnForward());
            manual.Tick(PilotManual.TurnDuration + 0.01f);
        }

        Vector3 center = page.Diagram.bounds.center;
        Vector3 before = page.Diagram.transform.localPosition;
        Assert.IsTrue(manual.ClickAtRay(new Ray(cam.transform.position, (center - cam.transform.position).normalized)),
            "un clic sobre el dibujo pasa la hoja");
        manual.Tick(PilotManual.TurnDuration + 0.01f);

        Assert.AreEqual(3, manual.CurrentPage, "el dibujo no inicia el nivel ni mueve el mapa");
        Assert.AreEqual(before, page.Diagram.transform.localPosition, 1e-6f);
    }

    [Test]
    public void PageCounter_ReflectsFourPages_AndIsNotPartOfTheArt()
    {
        Assert.AreEqual("3 / 4", manual.PageAt(2).PageNumber.text);
        Assert.AreEqual("4 / 4", manual.PageAt(3).PageNumber.text);
    }
}
```

- [ ] **Step 2: Ejecuta y confirma que falla**

Run: `"/Applications/Unity/Hub/Editor/6000.0.83f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter PilotManualDiagramTests -testResults Logs/PilotManualDiagramTests.xml`
Expected: FAIL de compilación: `PilotManualPageText` no tiene el parámetro `diagram`, ni `PilotManualPage` las propiedades `Diagram`, `StartLabel`, `GoalLabel`, `PageNumber`.

- [ ] **Step 3: Añade las dos hojas al contenido**

En `PilotManualContent.cs`, añade al final de `Pages`:

```csharp
new PilotManualPageText("Nivel 1", string.Empty, false, ManualDiagramLevel.Level1),
new PilotManualPageText("Nivel 2", string.Empty, false, ManualDiagramLevel.Level2),
```

Añade el campo `public ManualDiagramLevel Diagram { get; }` al struct y el parámetro opcional al constructor (por defecto `ManualDiagramLevel.None`). `HandprintPageIndex` sigue siendo `1`.

- [ ] **Step 4: Pinta el diagrama en `PilotManualPage`**

Añade las propiedades `Diagram`, `StartLabel`, `GoalLabel`, `PageNumber`. En `Create`, tras el título, si `data.Diagram != ManualDiagramLevel.None`: no dibujes la regla (la hoja lleva solo título y diagrama), pon el título en itálica (`TitleText.fontStyle = FontStyle.Italic`), crea un `BodyText` vacío (para que las pruebas de orientación sigan funcionando), llama a `BuildDiagram(data.Diagram)`, crea el número de página y retorna sin `FitText()`. La portada y «EL ROVER» conservan la regla y el cuerpo.

`BuildDiagram(level)` genera la textura con `ManualDiagram.Create`, calcula el rectángulo disponible (`BodyMaxWidth = 0.195f`, alto `0.200f`, centro `y = BodyTop - 0.100f`), ajusta por aspecto (`if (height > areaH) { height = areaH; width = areaH * aspect; }`), crea un `Quad` sin collider bajo `content`, con `Sprites/Default`, `shadowCastingMode = Off`, `z = TextDepth - 0.0001f`, y escala `(width, height, 1)`. Después coloca `StartLabel` («Inicio») y `GoalLabel` («Meta») como `TextMesh` de glifo `0.0042f`, centrados, en la posición celda→local `x = (u - 0.5f) * width`, `y = centerY + (v - 0.5f) * height` (con `u = (col + 0.5f)/layout.Width`, `v = (row + 0.5f)/layout.Height`), `z = TextDepth - 0.0002f`.

- [ ] **Step 5: Ejecuta y confirma que pasa**

Run: `"/Applications/Unity/Hub/Editor/6000.0.83f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter PilotManualDiagramTests -testResults Logs/PilotManualDiagramTests.xml`
Expected: PASS las cinco. Si `Diagram_KeepsAspect…` falla por 0.005 m, reduce el alto disponible a `0.195f` (nunca recortes el dibujo).

- [ ] **Step 6: Commit**

```bash
git add Assets/Scripts/Manual/PilotManualContent.cs Assets/Scripts/Manual/PilotManualPage.cs \
        Assets/Tests/Editor/PilotManualDiagramTests.cs Assets/Tests/Editor/PilotManualDiagramTests.cs.meta
git commit -m "feat(manual): hojas de Nivel 1 y Nivel 2 con diagrama a mano"
```

---

### Task 3: Adaptar las pruebas de cuatro hojas y verificar orden, bucle y contador

**Files:**
- Modify: `Assets/Tests/Editor/PilotManualTests.cs`
- Modify: `Assets/Tests/Editor/PilotManualTurningTests.cs`

**Interfaces:**
- Consumes: `PilotManual.PageCount`, `PilotManual.PageAt`, `PilotManualPage.Diagram`, `PilotManualPageText.Diagram`, `PilotManual.TurnForward`, `PilotManual.Tick`.
- Produces: suite verde con cuatro hojas; no cambia la API de producción.

- [ ] **Step 1: Ejecuta la suite completa y confirma que falla**

Run: `"/Applications/Unity/Hub/Editor/6000.0.83f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "PilotManualTests|PilotManualTurningTests|PilotManualDiagramTests|ManualDiagramTests" -testResults Logs/ManualSuite.xml`
Expected: FAIL en `PilotManualTests.EveryPage_HasTitleAndBody_AndFitsInsideTheSheet` (exige cuerpo en las hojas 2 y 3) y, si no se creó `BodyText`, en `BodyText_IsTurnedToBeReadFromTheSeat`.

- [ ] **Step 2: Adapta `EveryPage_HasTitleAndBody_AndFitsInsideTheSheet`**

En `PilotManualTests.cs`, dentro del `foreach`, calcula `bool isDiagram = page.Data.Diagram != ManualDiagramLevel.None;`. Exige cuerpo solo si `!isDiagram`; para las hojas de diagrama exige `Assert.IsNotNull(page.Diagram)` y omite la medición del `BodyText`. El resto (título, glifo mínimo) se mantiene.

- [ ] **Step 3: Añade las pruebas de orden y bucle**

En `PilotManualTurningTests.cs`:

```csharp
[Test]
public void CanLeafFromElRoverThroughNivel1ToNivel2_AndLoopsToCover()
{
    Turn(1);
    Assert.AreEqual(1, manual.CurrentPage);
    Turn(1);
    Assert.AreEqual(2, manual.CurrentPage);
    Turn(1);
    Assert.AreEqual(3, manual.CurrentPage);

    Assert.IsTrue(manual.TurnForward(), "en Nivel 2 el clic cierra el manual");
    manual.Tick(PilotManual.TurnDuration + 0.01f);
    Assert.AreEqual(0, manual.CurrentPage);
}

[Test]
public void Nivel2IsLast_DoesNotAdvanceToAnEmptyPage()
{
    Assert.AreEqual(4, manual.Pages.Length);
    Turn(PilotManual.PageCount - 1);
    Assert.AreEqual(3, manual.CurrentPage);
    Assert.IsTrue(manual.CanTurnForward);
}
```

- [ ] **Step 4: Ejecuta la suite completa y confirma que pasa**

Run: `"/Applications/Unity/Hub/Editor/6000.0.83f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "PilotManualTests|PilotManualTurningTests|PilotManualDiagramTests|ManualDiagramTests" -testResults Logs/ManualSuite.xml`
Expected: PASS todas.

- [ ] **Step 5: Commit**

```bash
git add Assets/Tests/Editor/PilotManualTests.cs Assets/Tests/Editor/PilotManualTurningTests.cs
git commit -m "test(manual): el manual tiene cuatro hojas y Nivel 2 cierra el bucle"
```

---

## Notas de ejecución

- **Orden de las hojas:** `Pages` = [portada, «EL ROVER», «Nivel 1», «Nivel 2»]; `HandprintPageIndex = 1` no se mueve.
- **Contador:** `PilotManualPage` ya pinta `(index + 1) + " / " + pageCount`; con cuatro hojas salen «3 / 4» y «4 / 4».
- **Solo-lectura:** el `Quad` del diagrama no lleva collider; el clic llega al `BoxCollider` de la hoja y solo pasa página.
- **Aspecto:** el Nivel 2 (16×33) se ajusta por alto y deja bandas a los lados; el Nivel 1 (23×16) se ajusta por ancho. Nunca se recorta.
- **Si el PM entrega el HTML/blueprint:** cambiar únicamente `ManualDiagram.Create`/`LayoutFor` para consumir esas coordenadas; las hojas y la navegación no cambian.