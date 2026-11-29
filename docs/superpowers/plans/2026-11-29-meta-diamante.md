# Meta — el diamante flotante que se ve a través de las paredes

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que la meta de cada nivel sea el diamante 3D del GDD §17.3 —blanco, con aristas negras, girando y oscilando, visible a través de las cuatro paredes y sin tapar los instrumentos— y que la llegada se dispare a 20 m, cerrando el nivel con los botones «Siguiente nivel» y «Menu» sobre el fundido.

**Architecture:** El diamante es un objeto 3D del propio nivel, dibujado con un shader propio `ZTest Always` que lo deja por encima de las paredes sin segunda cámara ni capas nuevas; su animación (giro, oscilación, pulso del halo) y su atenuación por superposición con las pantallas se resuelven en código y se prueban en EditMode. La victoria pasa de «entrar en la celda de salida» a «estar a 20 m en horizontal de cualquier celda de meta», y el flujo gana una fase que espera al jugador tras el fundido en vez de cargar el nivel siguiente solo. El cierre interno (motor apagándose + negro) no cambia.

**Tech Stack:** Unity 6000.0.83f1, URP, C#, ShaderLab (CGPROGRAM/UnityCG, como `OutlineOnly.shader`), NUnit EditMode, `LevelGeometryBuilder` + prefabs de `Resources/Levels`.

**Spec:** `~/Documents/rover-dive/concept-definition.md` §17.3 (idéntico al PDF `Rover Dive.pdf` v1.0) y `~/Documents/rover-dive/decisiones-abiertas.md` §P14 (resuelta por el PM el 22/11/2026) y §P8 (créditos como final).

## Global Constraints

- **Se trabaja directo en `main`** (orden del PM del 29/11/2026): sin rama `feature/…`; un commit por tarea sobre `main`.
- **Dos HUs de 2 SP cada una** (SCRUM.md: máximo 2 SP por HU). **HU A «El diamante de la meta»** = Tasks 1–3. **HU B «La llegada y el cierre»** = Tasks 4–5. No se funden en una sola HU ni se mezclan sus commits de cierre.
- **P14 es la ley:** el diamante es la única excepción visual al exterior. Se ve a través de las cuatro paredes, gira, oscila, crece al acercarse por perspectiva, **no tiene colisión, no se recoge, no se arrastra y no captura el cursor**. No es la señal de victoria: la señal sigue siendo interna (motor apagándose y fundido).
- **Nada de texto «Nivel completado»** (P14 borró ese renglón del §17.3): sobre el negro aparecen solo dos botones, «Siguiente nivel» y «Menu».
- **El nivel 2 no tiene «Siguiente nivel»:** al terminarlo se muestran los créditos (P8), como hoy.
- **La victoria es un radio de ~20 m** alrededor de la meta; la oscilación del diamante es decorativa y **no** mueve ese radio.
- **Valores que el GDD no escribe y este plan fija** (los ratifica el PM; ver *Decisiones explícitas*): base 8 m, altura 14 m, centro a 10 m sobre el suelo de la meta, giro 10 °/s, oscilación ±1,5 m cada 6 s, halo de 1,6× con pulso de 3 s entre 0,18 y 0,38 de alfa, atenuación proporcional a la fracción de superposición.
- **Todo archivo nuevo lleva su `.meta`**; `git status` limpio antes de stagear; **ningún YAML a mano**: escenas y prefabs se tocan con instaladores o con los builders del proyecto.
- **No se toca Asana**, ni las HUs de otros sprints, ni `SCRUM.md` sin instrucción explícita.
- **Pruebas en batchmode**, nunca con la GUI de Unity abierta:
  `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "NombreDeLaClase"`

## Review Focus

Cinco clases de entrada/fallo que el diseño implica y que ninguna prueba cubre hoy; cada una se ancla a la tarea que posee el código.

1. **El diamante queda a la espalda o fuera del frustum** (el jugador gira 90° y la meta queda detrás, o mira al suelo): no se dibuja, la proyección no devuelve NaN y el juego no lanza excepción. → Task 2.
2. **La proyección del diamante cae sobre la pantalla de un sensor** (o sobre su consola): la información del dispositivo tiene prioridad visual, el marcador se atenúa o desaparece, y nunca se desplaza a otro punto de la pantalla. → Task 2.
3. **El jugador está a 19,9 m, 20,0 m o 20,1 m**, o 30 m por debajo/encima de la meta en altura: solo decide la distancia **horizontal**, y 20,0 m exactos cuentan como llegada. → Task 4.
4. **El diamante oscila ±1,5 m** (y su centro no está en el suelo): la llegada no puede depender del instante de la oscilación ni de la altura del marcador. → Task 4.
5. **Tras el fundido del nivel 1 el jugador no pulsa nada**: la partida no avanza sola ni se queda congelada para siempre; y en el nivel 2 nunca aparece «Siguiente nivel». → Task 5.

## Decisiones explícitas

Supuestos del diseño que no se cumplen en el código, y valores que el plan inventa y el PM ratifica. Ninguna se aplica en silencio.

- **El §17.3 habla de un diamante; hoy la meta es una caja trigger invisible** (`LevelGoal`, ≈12 m por celda). Se conserva la caja para el sondeo, los tests de recorrido y `IsInsideAnyGoal`; **el diamante se añade** encima, en el centro de las celdas de salida. No se borra nada.
- **El §17.3 pide verlo «a través de las cuatro paredes».** El proyecto no tiene pila de cámaras URP ni capas reservadas; en vez de añadirlas (una cámara overlay, un layer nuevo y tocar la escena), el diamante usa **un shader propio con `ZTest Always`**: se dibuja sobre las paredes, la escena no cambia y no hay riesgo de romper el `Main Camera`. Sustitución propuesta por el plan; el PM la ratifica.
- **«La parte superpuesta del diamante debe atenuarse o quedar oculta»** (superposición con pantallas). El plan implementa **atenuación del marcador entero proporcional a la fracción tapada** (0 cuando una pantalla lo cubre del todo). Una máscara por píxeles exigiría stencil en los materiales de las pantallas; se descarta por costo. El PM ratifica si acepta la aproximación o pide la máscara por partes (+1 SP).
- **El nivel 2 tiene siete celdas de salida en la misma puerta norte** (cols 9–15 de la fila 38, celdas de 12 m). Un único centro con radio 20 m dejaría fuera a las salidas de los extremos; el plan hace **20 m a la celda de salida más cercana**, y coloca el diamante en el centro de la puerta (col 12). El PM ratifica.
- **Cifras del marcador que el GDD nunca escribió:** base 8 m, altura 14 m, centro a 10 m del suelo, giro 10 °/s, oscilación ±1,5 m cada 6 s, halo de 1,6× con pulso cada 3 s entre 0,18 y 0,38 de alfa. Calibradas para que a 20 m (el radio de llegada) el diamante ocupe ~60 % de la altura de pantalla: intimidante sin estorbar el manejo. El PM ratifica.
- **El cierre del nivel 1 deja de avanzar solo** (hoy `FadingOut` → `Loading` de la misión 2 sin intervención). P14 manda dos botones sobre el final interno, así que el flujo espera: nueva fase `LevelCleared`. El test `Scenario2_CompletingMission1…` de `GameFlowTests` se reescribe en Task 5; **no se trata como regresión**.
- **`GameFlowTests.Scenario6` mide la transición como «señal + fundidos»** y no incluye el tiempo que el jugador tarde en pulsar: se deja igual, con una nota, porque el reloj de la espera es del jugador.

---

## HU A — El diamante de la meta (2 SP)

### Task 1: El diamante: forma, giro, oscilación y halo

**Files:**
- Create: `Assets/Shaders/GoalBeacon.shader` (+ `.meta`)
- Create: `Assets/Shaders/GoalBeaconHalo.shader` (+ `.meta`)
- Create: `Assets/Scripts/Levels/GoalBeacon.cs` (+ `.meta`)
- Create: `Assets/Tests/Editor/GoalBeaconTests.cs` (+ `.meta`)

**Interfaces:**
- Consumes: nada previo (primera tarea de la HU).
- Produces:
  - `public sealed class GoalBeacon : MonoBehaviour`
    - `const float DefaultWidth = 8f`, `DefaultHeight = 14f`, `DefaultHoverHeight = 10f`, `DefaultSpinDegreesPerSecond = 10f`, `DefaultBobAmplitude = 1.5f`, `DefaultBobPeriod = 6f`, `DefaultHaloPulsePeriod = 3f`, `DefaultHaloMinAlpha = 0.18f`, `DefaultHaloMaxAlpha = 0.38f`, `DefaultHaloScale = 1.6f`
    - `static GoalBeacon Create(Transform parent, Vector3 anchorWorld, Material face, Material edge, Material halo)`
    - `static GoalBeacon Create(Transform parent, Vector3 anchorWorld)` (materiales transitorios con `Shader.Find("RoverDive/GoalBeacon")` y `("RoverDive/GoalBeaconHalo")`)
    - `void ConfigureMaterials(Material face, Material edge, Material halo)` — serializado; lo usa el builder del nivel
    - `void EnsureBuilt()` — crea mesh, aristas y halo la primera vez (los hijos son de ejecución: el prefab solo guarda el componente y sus materiales)
    - `void Tick(float deltaSeconds)` — gira, oscila y pulsa; acumula en `SpinDegrees` y `BobOffset`
    - `void SetVisibility(float alpha01)` — acota a 0..1 y aplica a caras, aristas y halo
    - `Vector3 AnchorWorld { get; set; }`, `float SpinDegrees { get; }`, `float BobOffset { get; }`, `Vector3 CenterWorld { get; }`, `float HaloAlpha { get; }`
    - `Mesh FaceMesh { get; }`, `Bounds FaceBounds { get; }` (local), `Bounds WorldBounds { get; }` (AABB de las 8 esquinas ya transformadas), `Renderer FaceRenderer { get; }`
    - `IReadOnlyList<LineRenderer> Edges { get; }` (12)
    - `IReadOnlyList<Renderer> HaloRenderers { get; }` (2 quads cruzados)

- [ ] **Step 1: Escribe las pruebas que fallan**

```csharp
using NUnit.Framework;
using UnityEngine;

/// <summary>HU A — El diamante de la meta: forma, giro, oscilación y halo (GDD 17.3, P14).</summary>
public class GoalBeaconTests
{
    private GameObject root;
    private Material face;
    private Material edge;
    private Material halo;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Beacon_Test");
        face = new Material(Shader.Find("RoverDive/GoalBeacon"));
        edge = new Material(Shader.Find("RoverDive/GoalBeacon"));
        halo = new Material(Shader.Find("RoverDive/GoalBeaconHalo"));
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(root);
        Object.DestroyImmediate(face);
        Object.DestroyImmediate(edge);
        Object.DestroyImmediate(halo);
    }

    private GoalBeacon Build() =>
        GoalBeacon.Create(root.transform, new Vector3(78f, -1.5f, 402f), face, edge, halo);

    [Test]
    public void Beacon_HasEightFacesAndTwelveEdges()
    {
        GoalBeacon beacon = Build();
        Assert.IsNotNull(beacon.FaceMesh, "el diamante trae su propio mesh");
        Assert.AreEqual(24, beacon.FaceMesh.triangles.Length, "8 caras triangulares");
        Assert.AreEqual(12, beacon.Edges.Count, "4 aristas de la base + 8 inclinadas");
        Assert.Less(beacon.Edges[0].startWidth, 0.5f, "aristas finas: contorno, no tubos");
        Assert.AreEqual(2, beacon.HaloRenderers.Count, "dos quads cruzados: halo desde cualquier pared");
    }

    [Test]
    public void Beacon_IsEightMetersWideAndFourteenTall()
    {
        GoalBeacon beacon = Build();
        Assert.AreEqual(8f, beacon.FaceBounds.size.x, 0.01f);
        Assert.AreEqual(14f, beacon.FaceBounds.size.y, 0.01f, "alargado en vertical");
        Assert.AreEqual(8f, beacon.FaceBounds.size.z, 0.01f);
    }

    [Test]
    public void Beacon_SpinsOnItsVerticalAxis_TenDegreesPerSecond()
    {
        GoalBeacon beacon = Build();
        beacon.Tick(1f);
        Assert.AreEqual(10f, beacon.SpinDegrees, 0.01f);
        beacon.Tick(2f);
        Assert.AreEqual(30f, beacon.SpinDegrees, 0.01f);
        Assert.AreEqual(0f, beacon.transform.localEulerAngles.x, 0.01f, "gira solo sobre la vertical");
    }

    [Test]
    public void Beacon_BobsButNeverDriftsFromItsAnchor()
    {
        GoalBeacon beacon = Build();
        Vector3 anchor = beacon.AnchorWorld;

        beacon.Tick(GoalBeacon.DefaultBobPeriod * 0.25f);
        Assert.AreEqual(1.5f, beacon.BobOffset, 0.02f, "media oscilación arriba");
        Assert.AreEqual(anchor.y + 10f + 1.5f, beacon.CenterWorld.y, 0.02f);
        Assert.AreEqual(anchor.x, beacon.CenterWorld.x, 1e-4f, "no se desplaza por el mapa");
        Assert.AreEqual(anchor.z, beacon.CenterWorld.z, 1e-4f);

        beacon.Tick(GoalBeacon.DefaultBobPeriod * 0.5f);
        Assert.AreEqual(-1.5f, beacon.BobOffset, 0.02f, "media oscilación abajo");
    }

    [Test]
    public void Beacon_HaloPulsesWithinItsBand()
    {
        GoalBeacon beacon = Build();
        float min = float.MaxValue;
        float max = float.MinValue;
        for (int i = 0; i < 120; i++)
        {
            beacon.Tick(0.1f);
            min = Mathf.Min(min, beacon.HaloAlpha);
            max = Mathf.Max(max, beacon.HaloAlpha);
        }

        Assert.AreEqual(GoalBeacon.DefaultHaloMinAlpha, min, 0.01f);
        Assert.AreEqual(GoalBeacon.DefaultHaloMaxAlpha, max, 0.01f);
    }

    [Test]
    public void Beacon_FadesAsAWhole_WithoutMovingItsPosition()
    {
        GoalBeacon beacon = Build();
        Vector3 before = beacon.CenterWorld;
        var block = new MaterialPropertyBlock();

        beacon.SetVisibility(0.4f);
        beacon.FaceRenderer.GetPropertyBlock(block);
        Assert.AreEqual(0.4f, block.GetColor("_Color").a, 0.01f);
        Assert.AreEqual(before, beacon.CenterWorld, "atenuar no mueve la brújula");

        beacon.SetVisibility(-1f);
        beacon.FaceRenderer.GetPropertyBlock(block);
        Assert.AreEqual(0f, block.GetColor("_Color").a, 1e-3f, "se acota a 0");

        beacon.SetVisibility(3f);
        beacon.FaceRenderer.GetPropertyBlock(block);
        Assert.AreEqual(1f, block.GetColor("_Color").a, 1e-3f, "se acota a 1");
    }

    [Test]
    public void Beacon_IsOnlyVisual_NoColliders()
    {
        GoalBeacon beacon = Build();
        Assert.IsEmpty(beacon.GetComponentsInChildren<Collider>(),
            "no se toca, no se recoge, no arrastra y no captura el cursor");
    }

    [Test]
    public void BothShaders_IgnoreDepth()
    {
        StringAssert.Contains("ZTest Always",
            System.IO.File.ReadAllText("Assets/Shaders/GoalBeacon.shader"));
        StringAssert.Contains("ZTest Always",
            System.IO.File.ReadAllText("Assets/Shaders/GoalBeaconHalo.shader"));
        StringAssert.Contains("\"Queue\"=\"Transparent\"",
            System.IO.File.ReadAllText("Assets/Shaders/GoalBeacon.shader"));
    }
}
```

- [ ] **Step 2: Corre las pruebas y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "GoalBeaconTests"`
Expected: FAIL de compilación — `GoalBeacon` y los shaders no existen.

- [ ] **Step 3: Escribe los dos shaders**

`Assets/Shaders/GoalBeacon.shader` (caras blancas y aristas negras; `ZTest Always` es lo que lo hace visible a través de las paredes):

```shader
// GoalBeacon.sh — Unlit transparente que ignora la profundidad: el diamante de la meta
// se dibuja por encima de las paredes de la cabina (GDD 17.3, P14).
Shader "RoverDive/GoalBeacon"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Color;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; };

            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); return o; }
            fixed4 frag(v2f i) : SV_Target { return _Color; }
            ENDCG
        }
    }
}
```

`Assets/Shaders/GoalBeaconHalo.shader`: el mismo bloque con `_MainTex ("Halo", 2D) = "white" {}` y `Blend SrcAlpha One` (aditivo: el halo suma luz, no tapa).

- [ ] **Step 4: Implementa `GoalBeacon` con los valores del paso 1**

En `Assets/Scripts/Levels/GoalBeacon.cs`:

- `Awake()`/`Create` construyen: el mesh de 8 triángulos (6 vértices compartidos no sirven para normales planas: se escriben 24 vértices, 24 índices) con la base de 8×8 m a `y = 0` y los ápices en `y = ±7` (altura total 14), más 12 `LineRenderer` (`useWorldSpace = false`, `positionCount = 2`, `startWidth = endWidth = 0.35f`, `_Color` negro) y 2 quads cruzados de halo (plano XY y plano ZY, lado 8 × 1,6 = 12,8 m) con una textura radial generada en código (`Texture2D` de 128², alfa = `smoothstep(1, 0, distancia al centro)`, `wrapMode = Clamp`).
- **Los hijos se construyen en ejecución** (`Awake` → `EnsureBuilt()`); el prefab solo guarda el componente y los tres materiales. Un mesh creado en el Editor no se serializa al prefab, así que no se intenta: nada de meshes ni texturas como assets, nada de hijos en el prefab.
- Todo hijo nace en la misma capa que el nivel y **sin colliders**: nada de `GameObject.CreatePrimitive`.
- `Tick(dt)`: `spinDegrees += 10 * dt`; `bob = 1.5 * sin(2π · tiempo / 6)`; el transform del mesh queda en `(0, 10 + bob, 0)` respecto del ancla; el halo pulsa `0,28 + 0,10 · sin(2π · tiempo / 3)` multiplicado por la visibilidad.
- `SetVisibility(a)`: guarda `a` acotada y aplica `_Color` (alfa) por `MaterialPropertyBlock` a caras, aristas y halo; **no** toca la posición.

- [ ] **Step 5: Corre las pruebas y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "GoalBeaconTests"`
Expected: PASS (8 pruebas).

- [ ] **Step 6: Commit**

```bash
git add Assets/Shaders/GoalBeacon.shader Assets/Shaders/GoalBeacon.shader.meta \
        Assets/Shaders/GoalBeaconHalo.shader Assets/Shaders/GoalBeaconHalo.shader.meta \
        Assets/Scripts/Levels/GoalBeacon.cs Assets/Scripts/Levels/GoalBeacon.cs.meta \
        Assets/Tests/Editor/GoalBeaconTests.cs Assets/Tests/Editor/GoalBeaconTests.cs.meta
git commit -m "feat(meta): el diamante gira, oscila y brilla como brújula de la meta"
```

---

### Task 2: Prioridad visual — el diamante no tapa los instrumentos

**Files:**
- Create: `Assets/Scripts/Levels/GoalBeaconOcclusion.cs` (+ `.meta`)
- Create: `Assets/Scripts/Levels/GoalBeaconVisibility.cs` (+ `.meta`)
- Create: `Assets/Tests/Editor/GoalBeaconVisibilityTests.cs` (+ `.meta`)

**Interfaces:**
- Consumes: `GoalBeacon.FaceRenderer` y `GoalBeacon.SetVisibility(float)` de Task 1.
- Produces:
  - `public static class GoalBeaconOcclusion`
    - `const int GridResolution = 64`
    - `static float Coverage(Rect beaconRect, IEnumerable<Rect> priorityRects)` — fracción 0..1 del área del diamante tapada por la unión de los rectángulos (muestreo en rejilla)
    - `static Rect ViewportRect(Camera camera, Bounds worldBounds, out bool inFront)` — rect en coordenadas de viewport 0..1
  - `public sealed class GoalBeaconVisibility : MonoBehaviour`
    - `static GoalBeaconVisibility Attach(GoalBeacon beacon)`
    - `void Configure(Camera camera, GoalBeacon beacon)` (cámara nula = `Camera.main`; beacon nulo = `GetComponent<GoalBeacon>()`)
    - `void SetPriorityRenderers(IEnumerable<Renderer> renderers)`
    - `void Refresh()`
    - `float Visibility { get; }`, `bool IsOnScreen { get; }`

- [ ] **Step 1: Escribe las pruebas que fallan**

```csharp
using NUnit.Framework;
using UnityEngine;

/// <summary>HU A — El diamante nunca tapa la información de los sensores (GDD 17.3, P14).</summary>
public class GoalBeaconVisibilityTests
{
    private GameObject root;
    private Camera cam;
    private GoalBeacon beacon;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Visibility_Test");
        var camGO = new GameObject("Cam_Test");
        camGO.transform.SetParent(root.transform, false);
        cam = camGO.AddComponent<Camera>();
        camGO.transform.SetPositionAndRotation(new Vector3(0f, 5f, 0f), Quaternion.identity);
        cam.fieldOfView = 60f;
        beacon = GoalBeacon.Create(root.transform, new Vector3(0f, -10f, 60f));
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(root);
    }

    [Test]
    public void Coverage_OfDisjointRects_IsZero()
    {
        Assert.AreEqual(0f, GoalBeaconOcclusion.Coverage(
            new Rect(0f, 0f, 100f, 100f), new[] { new Rect(200f, 200f, 50f, 50f) }), 1e-4f);
    }

    [Test]
    public void Coverage_OfHalfOverlap_IsHalf()
    {
        Assert.AreEqual(0.5f, GoalBeaconOcclusion.Coverage(
            new Rect(0f, 0f, 100f, 100f), new[] { new Rect(50f, 0f, 50f, 100f) }), 0.02f);
    }

    [Test]
    public void Coverage_CountsTheUnion_NotTheSum()
    {
        Assert.AreEqual(1f, GoalBeaconOcclusion.Coverage(
            new Rect(0f, 0f, 100f, 100f),
            new[] { new Rect(0f, 0f, 50f, 100f), new Rect(50f, 0f, 50f, 100f) }), 0.02f);
    }

    [Test]
    public void ProjectedRect_OfAGoalAhead_IsInFrontAndAboveTheCentre()
    {
        Rect rect = GoalBeaconOcclusion.ViewportRect(cam, beacon.WorldBounds, out bool inFront);
        Assert.IsTrue(inFront);
        Assert.AreEqual(0.5f, rect.center.x, 0.02f);
        Assert.Greater(rect.center.y, 0.5f, "el diamante flota por encima del horizonte");
        Assert.Less(rect.xMin, rect.xMax);
        Assert.Less(rect.yMin, rect.yMax);
    }

    [Test]
    public void TheDiamondGrowsWithProximity_ButDoesNotSwallowTheView()
    {
        beacon.AnchorWorld = new Vector3(0f, -10f, 200f);
        Rect far = GoalBeaconOcclusion.ViewportRect(cam, beacon.WorldBounds, out _);
        beacon.AnchorWorld = new Vector3(0f, -10f, 40f);
        Rect near = GoalBeaconOcclusion.ViewportRect(cam, beacon.WorldBounds, out _);
        beacon.AnchorWorld = new Vector3(0f, -10f, 20f);
        Rect atGoal = GoalBeaconOcclusion.ViewportRect(cam, beacon.WorldBounds, out _);

        Assert.Greater(near.height, far.height * 3f, "crece al acercarse");
        Assert.Less(atGoal.height, 0.85f, "a la distancia de llegada todavía deja ver la cabina");
    }

    [Test]
    public void Visibility_IsOne_WhenNothingOverlaps()
    {
        GameObject panel = CreatePanel(new Vector3(40f, 10f, 20f), new Vector3(10f, 10f, 0.2f));
        GoalBeaconVisibility vis = GoalBeaconVisibility.Attach(beacon);
        vis.Configure(cam, beacon);
        vis.SetPriorityRenderers(new[] { panel.GetComponent<Renderer>() });
        vis.Refresh();

        Assert.AreEqual(1f, vis.Visibility, 0.02f);
        Assert.IsTrue(vis.IsOnScreen);
    }

    [Test]
    public void Visibility_IsZero_WhenAScreenCoversTheBeacon()
    {
        GameObject panel = CreatePanel(new Vector3(0f, 10f, 30f), new Vector3(30f, 30f, 0.2f));
        GoalBeaconVisibility vis = GoalBeaconVisibility.Attach(beacon);
        vis.Configure(cam, beacon);
        vis.SetPriorityRenderers(new[] { panel.GetComponent<Renderer>() });
        vis.Refresh();

        Assert.Less(vis.Visibility, 0.05f, "la pantalla manda: el marcador no se ve encima");
    }

    [Test]
    public void Visibility_IsOne_AndNotOnScreen_WhenTheBeaconIsBehindTheViewer()
    {
        beacon.AnchorWorld = new Vector3(0f, -10f, -60f);
        GoalBeaconVisibility vis = GoalBeaconVisibility.Attach(beacon);
        vis.Configure(cam, beacon);
        vis.Refresh();

        Assert.AreEqual(1f, vis.Visibility, 0.02f);
        Assert.IsFalse(vis.IsOnScreen, "a la espalda no se dibuja nada");
    }

    [Test]
    public void Refresh_WithoutCamera_DoesNotThrow()
    {
        GoalBeaconVisibility vis = GoalBeaconVisibility.Attach(beacon);
        vis.Configure(null, beacon);
        Assert.DoesNotThrow(vis.Refresh);
        Assert.AreEqual(1f, vis.Visibility, 0.02f);
    }

    private GameObject CreatePanel(Vector3 position, Vector3 size)
    {
        GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.transform.SetParent(root.transform, false);
        panel.transform.localPosition = position;
        panel.transform.localScale = size;
        Object.DestroyImmediate(panel.GetComponent<Collider>());
        return panel;
    }
}
```

- [ ] **Step 2: Corre las pruebas y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "GoalBeaconVisibilityTests"`
Expected: FAIL de compilación — faltan `GoalBeaconOcclusion` y `GoalBeaconVisibility`.

- [ ] **Step 3: Implementa la cobertura y la proyección**

`GoalBeaconOcclusion.Coverage`: rejilla de 64×64 puntos de muestra dentro de `beaconRect`; cuenta los que caen dentro de **cualquiera** de los rectángulos prioritarios y divide entre 4096. Si `beaconRect` no tiene área, devuelve 0.

`GoalBeaconOcclusion.ViewportRect`: proyecta los 8 vértices de `worldBounds` con `Camera.WorldToViewportPoint`; si algún vértice tiene `z <= 0` o la proyección no es finita → `inFront = false` y rect vacío; si no, devuelve el AABB de las proyecciones recortado a 0..1. Nunca devuelve NaN ni infinitos.

- [ ] **Step 4: Implementa `GoalBeaconVisibility`**

`Refresh()`: cámara y beacon nulos → `Visibility = 1`, `IsOnScreen = false`. Beacon detrás → igual. Si no, `Visibility = 1 - Coverage(rectDelDiamante, rectsDeLasPantallas)` y `IsOnScreen = true`; aplica `beacon.SetVisibility(Visibility)`. El rect del diamante sale de `beacon.WorldBounds`, no de `renderer.bounds` (que en EditMode puede venir desfasado). Si no se fijaron renderers prioritarios, `Start()` recoge los de todas las `SensorScreen` de la escena. `Attach` reusa el componente si el GameObject ya lo tiene. `LateUpdate()` llama `Refresh()`.

- [ ] **Step 5: Corre las pruebas y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "GoalBeaconVisibilityTests"`
Expected: PASS (8 pruebas).

- [ ] **Step 6: Commit**

```bash
git add Assets/Scripts/Levels/GoalBeaconOcclusion.cs Assets/Scripts/Levels/GoalBeaconOcclusion.cs.meta \
        Assets/Scripts/Levels/GoalBeaconVisibility.cs Assets/Scripts/Levels/GoalBeaconVisibility.cs.meta \
        Assets/Tests/Editor/GoalBeaconVisibilityTests.cs Assets/Tests/Editor/GoalBeaconVisibilityTests.cs.meta
git commit -m "feat(meta): el diamante se aparta cuando una pantalla de sensor ocupa su lugar"
```

---

### Task 3: El diamante en los dos niveles

**Files:**
- Modify: `Assets/Scripts/Levels/LevelGeometryBuilder.cs` (`Build`, `BuildBeacon`, constantes)
- Modify: `Assets/Scripts/Editor/Mision1TutorialBuilder.cs` (materiales del diamante)
- Modify: `Assets/Scripts/Editor/Mision2PlanoBuilder.cs` (materiales del diamante)
- Regenerate: `Assets/Resources/Levels/Mision1_Tutorial.prefab`, `Assets/Resources/Levels/Mision2_Plano.prefab`
- Create: `Assets/Materials/Level/M_MetaDiamante.mat`, `Assets/Materials/Level/M_MetaArista.mat`, `Assets/Materials/Level/M_MetaHalo.mat` (los crea el builder)
- Create: `Assets/Tests/Editor/GoalBeaconPlacementTests.cs` (+ `.meta`)

**Interfaces:**
- Consumes: `GoalBeacon.Create(Transform, Vector3, Material, Material, Material)` y `GoalBeaconVisibility.Attach(GoalBeacon)`.
- Produces:
  - `LevelGeometryBuilder.BeaconName = "Meta_Diamante"`
  - `LevelGeometryBuilder.DiamondMaterialPath = "Assets/Materials/Level/M_MetaDiamante.mat"`, `EdgeMaterialPath`, `HaloMaterialPath`
  - `static Vector3 BeaconAnchor(LevelLayout layout)` — centro XZ de las celdas de salida y la altura del suelo más alto entre ellas
  - `static GoalBeacon BuildBeacon(LevelLayout layout, Transform goalsRoot, Material face, Material edge, Material halo)`

- [ ] **Step 1: Escribe las pruebas que fallan**

```csharp
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>HU A — El diamante vive en el centro de la meta de cada nivel (GDD 17.3).</summary>
public class GoalBeaconPlacementTests
{
    [Test]
    public void Mission1_HasOneBeacon_AtTheSingleExitCell()
    {
        LevelDefinition prefab = AssetDatabase.LoadAssetAtPath<LevelDefinition>(Mision1TutorialBuilder.PrefabPath);
        GoalBeacon[] beacons = prefab.GetComponentsInChildren<GoalBeacon>(true);
        Assert.AreEqual(1, beacons.Length, "un solo diamante por nivel");

        Vector3 p = beacons[0].transform.localPosition;
        Assert.AreEqual(78f, p.x, 0.01f, "columna 6 de celdas de 12 m");
        Assert.AreEqual(-1.5f, p.y, 0.01f, "la salida del tutorial está en el nivel 3");
        Assert.AreEqual(402f, p.z, 0.01f, "fila 33");

        Assert.AreEqual(LevelGeometryBuilder.GoalsName, beacons[0].transform.parent.name);
        Assert.AreEqual(GoalBeacon.DefaultHoverHeight,
            beacons[0].CenterWorld.y - beacons[0].AnchorWorld.y, 0.05f);
    }

    [Test]
    public void Mission2_HasOneBeacon_InTheMiddleOfTheSevenCellDoor()
    {
        LevelDefinition prefab = AssetDatabase.LoadAssetAtPath<LevelDefinition>(Mision2PlanoBuilder.PrefabPath);
        GoalBeacon[] beacons = prefab.GetComponentsInChildren<GoalBeacon>(true);
        Assert.AreEqual(1, beacons.Length);

        Vector3 p = beacons[0].transform.localPosition;
        Assert.AreEqual(150f, p.x, 0.01f, "centro de la puerta de siete celdas (cols 9–15)");
        Assert.AreEqual(0f, p.y, 0.01f);
        Assert.AreEqual(462f, p.z, 0.01f, "fila 38");
    }

    [Test]
    public void TheBeaconCarriesRealMaterials_SoThePrefabDoesNotDependOnShaderFind()
    {
        foreach (string path in new[]
                 {
                     LevelGeometryBuilder.DiamondMaterialPath,
                     LevelGeometryBuilder.EdgeMaterialPath,
                     LevelGeometryBuilder.HaloMaterialPath
                 })
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Assert.IsNotNull(material, "falta " + path);
        }

        Assert.AreEqual("RoverDive/GoalBeacon",
            AssetDatabase.LoadAssetAtPath<Material>(LevelGeometryBuilder.DiamondMaterialPath).shader.name);
        Assert.AreEqual("RoverDive/GoalBeaconHalo",
            AssetDatabase.LoadAssetAtPath<Material>(LevelGeometryBuilder.HaloMaterialPath).shader.name);
    }

    [Test]
    public void TheBeaconHasNoCollider_InEitherPrefab()
    {
        foreach (string path in new[] { Mision1TutorialBuilder.PrefabPath, Mision2PlanoBuilder.PrefabPath })
        {
            LevelDefinition prefab = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);
            foreach (GoalBeacon beacon in prefab.GetComponentsInChildren<GoalBeacon>(true))
            {
                Assert.IsEmpty(beacon.GetComponentsInChildren<Collider>(true), path);
            }
        }
    }
}
```

- [ ] **Step 2: Corre las pruebas y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "GoalBeaconPlacementTests"`
Expected: FAIL — `Assert.AreEqual(1, beacons.Length)` recibe 0 en ambos niveles.

- [ ] **Step 3: Añade el diamante al builder**

En `LevelGeometryBuilder`: `BeaconAnchor` promedia `layout.CellCenter(exit).x/.z` de `layout.Exits()` y toma `Mathf.Max(FloorHeight(exit))` como altura; `BuildBeacon` crea un `GameObject` llamado `Meta_Diamante` bajo el nodo `Metas`, le pone el `GoalBeacon` con `ConfigureMaterials(face, edge, halo)` y le añade `GoalBeaconVisibility` (sin renderers prioritarios: los sensores los resuelve el juego en `Start` buscando `SensorScreen` en la escena). **No** llama a `GoalBeacon.Create`: el prefab no lleva hijos, los construye el componente en `Awake`. `Build` llama a `BuildBeacon` después de `BuildGoals`.

En los dos builders de nivel, un `EnsureMetaMaterials()` que crea los tres `.mat` con `new Material(Shader.Find(...))` y `AssetDatabase.CreateAsset` si no existen (idempotente, como `EnsureRockMaterial`), y los pasa a `BuildBeacon`.

- [ ] **Step 4: Regenera los dos prefabs**

Con el Editor de Unity cerrado (mantiene el lock):

```bash
pgrep -fl "Unity.app/Contents/MacOS/Unity"    # esperado: vacío
"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "$HOME/Rover Dive" \
  -executeMethod Mision1TutorialBuilder.BuildPrefab -quit -logFile "$TMPDIR/meta-m1.log"
"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "$HOME/Rover Dive" \
  -executeMethod Mision2PlanoBuilder.BuildPrefab -quit -logFile "$TMPDIR/meta-m2.log"
git status --short    # esperado: los 2 prefabs, los 3 .mat y los archivos nuevos. Nada más.
```

Si la regeneración movió prefabs o materiales que esta HU no toca, restáuralos (`git checkout -- <ruta>`) antes de stagear: el builder es determinista y un cambio ajeno es ruido de serialización.

- [ ] **Step 5: Corre las pruebas y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "GoalBeaconPlacementTests|Mision1TutorialTests|Mision2PlanoTests|GameFlowTests"`
Expected: PASS. Las dos suites de nivel siguen verdes: `Goals.Length` sigue siendo una meta por salida.

- [ ] **Step 6: Commit**

```bash
git add Assets/Scripts/Levels/LevelGeometryBuilder.cs Assets/Scripts/Editor/Mision1TutorialBuilder.cs \
        Assets/Scripts/Editor/Mision2PlanoBuilder.cs Assets/Tests/Editor/GoalBeaconPlacementTests.cs \
        Assets/Tests/Editor/GoalBeaconPlacementTests.cs.meta \
        Assets/Materials/Level/M_MetaDiamante.mat Assets/Materials/Level/M_MetaArista.mat \
        Assets/Materials/Level/M_MetaHalo.mat Assets/Resources/Levels/Mision1_Tutorial.prefab \
        Assets/Resources/Levels/Mision2_Plano.prefab
git commit -m "feat(meta): los dos niveles llevan su diamante en el centro de la meta"
```

---

## HU B — La llegada y el cierre (2 SP)

### Task 4: La meta se alcanza a 20 metros

**Files:**
- Modify: `Assets/Scripts/Levels/LevelGoal.cs`
- Modify: `Assets/Scripts/Levels/LevelDefinition.cs`
- Modify: `Assets/Scripts/Levels/LevelSession.cs` (`Install` engancha el vigía)
- Create: `Assets/Scripts/Levels/LevelGoalWatcher.cs` (+ `.meta`)
- Create: `Assets/Tests/Editor/LevelGoalRadiusTests.cs` (+ `.meta`)

**Interfaces:**
- Consumes: `LevelDefinition.NotifyGoalReached(LevelGoal)` (existente) y `LevelSession.Install` (existente).
- Produces:
  - `LevelGoal.DefaultVictoryRadius = 20f`, `float VictoryRadius { get; }`, `void ConfigureVictoryRadius(float radius)`, `bool IsReachedBy(Vector3 worldPoint)`
  - `LevelDefinition.CheckGoalReached(Vector3 vehiclePosition) -> bool`
  - `LevelGoalWatcher.Attach(LevelDefinition level, Transform vehicle) -> LevelGoalWatcher`, `void Poll()`

- [ ] **Step 1: Escribe las pruebas que fallan**

```csharp
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>HU B — La meta se alcanza a 20 m en horizontal, no al tocar la celda (GDD 17.3).</summary>
public class LevelGoalRadiusTests
{
    private GameObject goalGO;
    private GameObject levelGO;
    private LevelGoal goal;
    private LevelDefinition level;

    [SetUp]
    public void SetUp()
    {
        goalGO = new GameObject("Meta_Test");
        goalGO.transform.position = new Vector3(100f, -1.5f, 200f);
        goal = goalGO.AddComponent<LevelGoal>();
        goal.ConfigureVictoryRadius(LevelGoal.DefaultVictoryRadius);

        levelGO = new GameObject("Level_Test");
        level = levelGO.AddComponent<LevelDefinition>();
        level.Configure(1, "Test", false, null, new[] { goal });
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(levelGO);
        Object.DestroyImmediate(goalGO);
    }

    [Test]
    public void Reached_AtNineteenPointNineAndAtTwenty_ButNotAtTwentyPointOne()
    {
        Assert.IsTrue(goal.IsReachedBy(new Vector3(119.9f, -1.5f, 200f)));
        Assert.IsTrue(goal.IsReachedBy(new Vector3(120f, -1.5f, 200f)), "20,0 m exactos cuentan");
        Assert.IsFalse(goal.IsReachedBy(new Vector3(120.1f, -1.5f, 200f)));
    }

    [Test]
    public void OnlyHorizontalDistanceCounts()
    {
        Assert.IsTrue(goal.IsReachedBy(new Vector3(100f, 28.5f, 200f)),
            "30 m por encima sigue siendo llegar: el diamante flota");
        Assert.IsTrue(goal.IsReachedBy(new Vector3(110f, -21.5f, 200f)));
    }

    [Test]
    public void TheLevelReportsTheGoalOnce_NotOnEveryPoll()
    {
        int events = 0;
        level.GoalReached += (l, g) => events++;

        Assert.IsTrue(level.CheckGoalReached(new Vector3(105f, 0f, 200f)));
        Assert.IsFalse(level.CheckGoalReached(new Vector3(105f, 0f, 200f)));
        Assert.AreEqual(1, events);
        Assert.IsTrue(level.IsCompleted);
    }

    [Test]
    public void TheWatcher_ReportsWhenTheVehicleEntersTheRadius()
    {
        GameObject vehicleGO = new GameObject("Vehicle_Test");
        vehicleGO.transform.position = new Vector3(100f, -1.5f, 170f);
        int events = 0;
        level.GoalReached += (l, g) => events++;

        LevelGoalWatcher watcher = LevelGoalWatcher.Attach(level, vehicleGO.transform);
        watcher.Poll();
        Assert.AreEqual(0, events, "a 30 m todavía no");

        vehicleGO.transform.position = new Vector3(100f, -1.5f, 185f);
        watcher.Poll();
        Assert.AreEqual(1, events, "a 15 m sí");

        Object.DestroyImmediate(vehicleGO);
    }

    [Test]
    public void TheWatcher_WithoutLevelOrVehicle_DoesNothing()
    {
        LevelGoalWatcher watcher = LevelGoalWatcher.Attach(null, null);
        Assert.DoesNotThrow(watcher.Poll);
    }
}
```

- [ ] **Step 2: Corre las pruebas y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "LevelGoalRadiusTests"`
Expected: FAIL de compilación — faltan `ConfigureVictoryRadius`, `IsReachedBy`, `CheckGoalReached` y `LevelGoalWatcher`.

- [ ] **Step 3: Implementa el radio y el vigía**

`LevelGoal.IsReachedBy`: distancia **en XZ** entre `worldPoint` y `transform.position` ≤ `VictoryRadius` (usar `Vector2` de (x, z); nunca la Y).

`LevelDefinition.CheckGoalReached`: recorre `goals`, devuelve `true` si alguna `IsReachedBy` y `NotifyGoalReached` la acepta; `false` si no.

`LevelGoalWatcher`: MonoBehaviour creado por `Attach` en la raíz del nivel, con `Level` y `Vehicle`; `Poll()` → `level.CheckGoalReached(vehicle.position)`; `Update()` → `Poll()`.

`LevelSession.Install`: después de `level.PlaceAtStart(vehicle)`, `LevelGoalWatcher.Attach(level, vehicle)` (idempotente: si ya hay uno en la raíz, lo reusa).

- [ ] **Step 4: Corre las pruebas y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "LevelGoalRadiusTests|GameFlowTests"`
Expected: PASS. La caja de la meta sigue funcionando para `IsInsideAnyGoal` y `LevelTestDriver`.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Levels/LevelGoal.cs Assets/Scripts/Levels/LevelDefinition.cs \
        Assets/Scripts/Levels/LevelSession.cs Assets/Scripts/Levels/LevelGoalWatcher.cs \
        Assets/Scripts/Levels/LevelGoalWatcher.cs.meta \
        Assets/Tests/Editor/LevelGoalRadiusTests.cs Assets/Tests/Editor/LevelGoalRadiusTests.cs.meta
git commit -m "feat(meta): la llegada se dispara a 20 m en horizontal de la meta"
```

---

### Task 5: El cierre del nivel con dos botones

**Files:**
- Create: `Assets/Scripts/UI/LevelCompleteMenu.cs` (+ `.meta`)
- Create: `Assets/Scripts/UI/LevelCompleteMenuHost.cs` (+ `.meta`)
- Modify: `Assets/Scripts/Levels/GameFlow.cs` (fase `LevelCleared`, `ShowLevelComplete`, `ContinueToNextMission`)
- Modify: `Assets/Tests/Editor/GameFlowTests.cs` (Escenario 2 + Escenario 3)
- Create: `Assets/Tests/Editor/LevelCompleteMenuTests.cs` (+ `.meta`)

**Interfaces:**
- Consumes: `GameFlow.Fader`, `GameFlow.LoadMission`, `GameFlow.Unbind`, `StartMenuHost.EnsureExists().Open(StartMenuScreen.Main)`, `MenuGui` (todos existentes).
- Produces:
  - `public enum LevelCompleteEntry { SiguienteNivel, Menu }`
  - `public sealed class LevelCompleteMenu(int mission, Action next, Action menu)` con `const string NextLabel = "Siguiente nivel"`, `const string MenuLabel = "Menu"`, `static LevelCompleteEntry[] Entries`, `void Select(LevelCompleteEntry entry)`
  - `LevelCompleteMenuHost.Show(int mission)`, `EnsureExists()`, `Open(int mission)`, `Close()`
  - `GameFlow.LevelCleared` (nueva fase), `Action<int> ShowLevelComplete { get; set; }`, `bool ContinueToNextMission()`

- [ ] **Step 1: Escribe las pruebas que fallan**

En `LevelCompleteMenuTests.cs`:

```csharp
using NUnit.Framework;

/// <summary>HU B — El cierre del nivel 1: dos botones sobre el final interno, sin texto de nivel completado.</summary>
public class LevelCompleteMenuTests
{
    [Test]
    public void TheScreenHasExactlyTwoEntries_InTheOrderOfTheDesign()
    {
        CollectionAssert.AreEqual(
            new[] { LevelCompleteEntry.SiguienteNivel, LevelCompleteEntry.Menu },
            LevelCompleteMenu.Entries);
        Assert.AreEqual("Siguiente nivel", LevelCompleteMenu.EntryLabel(LevelCompleteEntry.SiguienteNivel));
        Assert.AreEqual("Menu", LevelCompleteMenu.EntryLabel(LevelCompleteEntry.Menu));
    }

    [Test]
    public void EachEntryCallsOnlyItsOwnExit()
    {
        int next = 0;
        int menu = 0;
        var screen = new LevelCompleteMenu(1, () => next++, () => menu++);

        screen.Select(LevelCompleteEntry.SiguienteNivel);
        Assert.AreEqual(1, next);
        Assert.AreEqual(0, menu);

        screen.Select(LevelCompleteEntry.Menu);
        Assert.AreEqual(1, next);
        Assert.AreEqual(1, menu);
    }
}
```

En `GameFlowTests.cs`, **reemplaza** `Scenario2_CompletingMission1_FadesToBlack_AndStartsMission2` por:

```csharp
[Test]
public void Scenario2_CompletingMission1_FadesToBlack_AndWaitsForThePlayer()
{
    StartMission(1);
    var completedScreens = new List<int>();
    flow.ShowLevelComplete = m => completedScreens.Add(m);
    level.NotifyGoalReached(level.Goals[0]);

    Advance(flow.VictorySignalSeconds + flow.FadeOutSeconds + 0.2f);

    Assert.AreEqual(1f, flow.Fader.Alpha, 1e-4f, "Negro total");
    Assert.AreEqual(GameFlowPhase.LevelCleared, flow.Phase, "El cierre espera al jugador");
    CollectionAssert.AreEqual(new[] { 1 }, completedScreens, "Los dos botones, una sola vez");
    CollectionAssert.IsEmpty(loads, "Nada se carga hasta que el jugador elija");
}

[Test]
public void Scenario2_NextLevel_LoadsMission2_OnlyWhenThePlayerAsks()
{
    StartMission(1);
    level.NotifyGoalReached(level.Goals[0]);
    Advance(flow.VictorySignalSeconds + flow.FadeOutSeconds + 0.2f);

    Assert.IsTrue(flow.ContinueToNextMission());
    CollectionAssert.AreEqual(new[] { 2 }, loads);
    Assert.AreEqual(GameFlowPhase.Loading, flow.Phase);
    Assert.IsFalse(flow.ContinueToNextMission(), "ya se eligió: no carga dos veces");
}
```

En `Scenario2_TheNewLevel_StartsFromItsStart_AndComesBackFromBlack`, después del `Advance(...)` añade `flow.ContinueToNextMission();` antes de destruir e instanciar la misión 2.

En `Scenario3_CompletingMission2_EndsTheGame_WithCredits`, añade:

```csharp
var completedScreens = new List<int>();
flow.ShowLevelComplete = m => completedScreens.Add(m);
```

antes de `level.NotifyGoalReached(...)`, y después del `Advance`:

```csharp
CollectionAssert.IsEmpty(completedScreens, "En el último nivel no hay «Siguiente nivel»: van los créditos");
```

- [ ] **Step 2: Corre las pruebas y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "LevelCompleteMenuTests|GameFlowTests"`
Expected: FAIL de compilación — faltan `LevelCompleteEntry`, `LevelCompleteMenu`, `GameFlow.LevelCleared`, `ShowLevelComplete` y `ContinueToNextMission`.

- [ ] **Step 3: Implementa la pantalla y la fase**

`LevelCompleteMenu`: solo datos y etiquetas (sin Unity), como `GameOverMenu`.

`LevelCompleteMenuHost`: copia el patrón de `GameOverMenuHost` — `DontDestroyOnLoad`, `Open()` congela (`Time.timeScale = 0`, `AudioListener.pause = true`), suelta el cursor, `OnGUI` dibuja `MenuGui.Background()` y los dos botones. «Siguiente nivel» → `Close(); flow.ContinueToNextMission()`. «Menu» → `Close(); flow.Abandon(); flow.LoadMission?.Invoke(GameFlow.NoMission); StartMenuHost.EnsureExists().Open(StartMenuScreen.Main)`.

`GameFlow`: añade la fase `LevelCleared` al enum; `public Action<int> ShowLevelComplete { get; set; } = LevelCompleteMenuHost.Show;`. En la rama `FadingOut`, cuando `timer >= fadeOutSeconds` y `targetMission != NoMission` → `Fader.Alpha = 1f; Phase = GameFlowPhase.LevelCleared; timer = 0f; ShowLevelComplete?.Invoke(CurrentMission);` (sin `Unbind` todavía). `ContinueToNextMission()`: solo desde `LevelCleared`; pone `Loading`, hace `Unbind()` y `LoadMission?.Invoke(targetMission)`; devuelve `false` en cualquier otra fase.

- [ ] **Step 4: Corre las pruebas y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "LevelCompleteMenuTests|GameFlowTests|StartMenuTests|PauseMenuTests|GameOverMenuTests"`
Expected: PASS. El Escenario 3 sigue terminando en créditos y el 6 sigue midiendo la partida.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/UI/LevelCompleteMenu.cs Assets/Scripts/UI/LevelCompleteMenu.cs.meta \
        Assets/Scripts/UI/LevelCompleteMenuHost.cs Assets/Scripts/UI/LevelCompleteMenuHost.cs.meta \
        Assets/Scripts/Levels/GameFlow.cs \
        Assets/Tests/Editor/LevelCompleteMenuTests.cs Assets/Tests/Editor/LevelCompleteMenuTests.cs.meta \
        Assets/Tests/Editor/GameFlowTests.cs
git commit -m "feat(meta): al cruzar la meta el jugador elige siguiente nivel o menú"
```

---

## Verificación final (antes de dar la HU por cerrada)

- [ ] **La suite completa, contra la base:** corre todo el EditMode y compara los fallos con los de `main` antes de tocar nada (`{fullname for tc in ET.parse(x).iter('test-case') if tc.get('result') != 'Passed'}`). Reporta «N fallos de M en la base, los mismos N aquí», no «la suite tiene N fallos».
- [ ] **`git status --short` limpio** después de cada corrida batchmode; restaura el ruido de re-serialización que la HU no toca antes de stagear.
- [ ] **Prueba de juego de 2 minutos:** entrar a la misión 1, girar las cuatro paredes y localizar el diamante en cada una; acercarse hasta que desaparezca al entrar en una pantalla de sensor; cruzar la meta y ver los dos botones sobre el negro; elegir «Siguiente nivel». Repetir en la misión 2 hasta los créditos.
- [ ] **Registro pendiente para el PM (no se toca Asana sin orden):** las dos HUs nacen de P14 y no tienen ID ni sprint asignado; si el PM las numera, se anotan su ID, su par de SP y su rama.