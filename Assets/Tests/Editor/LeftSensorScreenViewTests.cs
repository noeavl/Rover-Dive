// Assets/Tests/Editor/LeftSensorScreenViewTests.cs
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-06 — Contrato de pantalla del Sensor Izquierdo (mismo que el Frente): la cuadrícula de 9 puntos
/// vive en su grupo propio (<c>LeftMinigame</c>), centrado en el display, y es lo único visible
/// mientras el intento está en curso. Al resolverlo y arrancar el escaneo la cuadrícula se apaga entera
/// (también el patrón resuelto) y solo se ve el mapa, centrado. Al terminar el escaneo vuelve el
/// minijuego. Sin energía o sin foco, todo apagado. Sin texto salvo el <c>Label</c> de estado.
/// El vehículo de prueba se coloca lejos de cualquier objeto de SampleScene (x = 300 m) y cada prueba
/// construye su propio suelo, como en <c>LeftSensorMinigameTests</c>.
/// </summary>
public class LeftSensorScreenViewTests
{
    private static readonly Vector3 VehiclePosition = new Vector3(300f, 0f, 0f);
    private const float DisplayHalfWidth = 0.45f;  // display de 0.9 × 0.55 m
    private const float DisplayHalfHeight = 0.275f;

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private VehiclePowerController power;
    private LateralTerrainScanner scanner;
    private SensorScreen leftScreen;
    private LeftSensorMinigame minigame;
    private LeftSensorScreenView view;
    private GameObject groundRoot;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "LeftSensorScreenTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_S3-06_Screen_Test");
        vehicleGO.transform.position = VehiclePosition;
        var body = vehicleGO.AddComponent<BoxCollider>();
        body.size = new Vector3(2.4f, 2f, 3.5f);
        body.center = new Vector3(0f, 1f, 0f);
        scanner = vehicleGO.AddComponent<LateralTerrainScanner>();
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        // El controlador de energía se monta en el vehículo ANTES de construir las pantallas: así la
        // búsqueda por padres de SensorScreen.PowerController acierta siempre y ninguna pantalla cae al
        // barrido de escena (FindFirstObjectByType), que en la corrida completa podía enganchar el
        // controlador de otra suite y dejar de ver el estado local. Pruebas herméticas por orden.
        power = vehicleGO.AddComponent<VehiclePowerController>();

        var seat = new GameObject("PlayerSeat");
        seat.transform.SetParent(vehicleGO.transform, false);
        seat.transform.localPosition = new Vector3(0f, 1f, 0f);

        SensorScreen[] screens = ProvisionalSensorScreens.Build(seat.transform, sensors);
        leftScreen = screens.First(screen => screen.SensorType == SensorType.Izquierdo);
        minigame = leftScreen.GetComponent<LeftSensorMinigame>();
        view = leftScreen.GetComponent<LeftSensorScreenView>();
        minigame.SetRandomSeed(1234);

        groundRoot = new GameObject("Ground_S3-06_Screen_Test");
        groundRoot.transform.SetPositionAndRotation(VehiclePosition, Quaternion.identity);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        if (groundRoot != null) Object.DestroyImmediate(groundRoot);
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    /// <summary>Losa de suelo (coordenadas locales del vehículo) con la cara superior a <paramref name="topY"/>.</summary>
    private void AddGround(float xMin, float xMax, float zMin, float zMax, float topY = 0f)
    {
        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = "Ground_" + groundRoot.transform.childCount;
        slab.transform.SetParent(groundRoot.transform, false);
        slab.transform.localPosition = new Vector3((xMin + xMax) * 0.5f, topY - 0.5f, (zMin + zMax) * 0.5f);
        slab.transform.localScale = new Vector3(xMax - xMin, 1f, zMax - zMin);
        Physics.SyncTransforms();
    }

    private void AddFlatGround() => AddGround(-100f, 100f, -100f, 100f);

    /// <summary>Barranco a la izquierda: el suelo firme termina en x = -10 m.</summary>
    private void AddLeftCliff() => AddGround(-10f, 100f, -100f, 100f);

    private Vector2 Point(int index) => minigame.GetPointPosition(index);

    /// <summary>Resuelve el patrón (0-4-8) con el puntero; arranca el escaneo del sensor.</summary>
    private void SolveWithPointer()
    {
        minigame.Pattern.SetTargets(0, 4, 8);
        minigame.PointerDown(Point(0));
        minigame.PointerMove(Point(4));
        Assert.AreEqual(PatternStrokeOutcome.Solved, minigame.PointerMove(Point(8)), "El patrón debe resolverse");
    }

    /// <summary>True si el grupo cuelga por delante de la cara del display (mayor z local, hacia el jugador).</summary>
    private void AssertInFrontOfDisplay(Transform group)
    {
        Transform display = leftScreen.transform.Find("Display");
        Assert.IsNotNull(display, "La pantalla necesita su display");
        Assert.Greater(group.localPosition.z, display.localPosition.z,
            group.name + " debe quedar delante del display (mayor z local), no detrás");
    }

    /// <summary>Comprueba que el objeto quede dentro del display, en el plano X/Y de la pantalla.</summary>
    private void AssertInsideDisplay(Renderer target)
    {
        Assert.IsNotNull(target, "El objeto debe tener renderer para medir su posición");

        Transform display = leftScreen.transform.Find("Display");
        Assert.IsNotNull(display, "La pantalla necesita su display");
        Vector3 center = display.localPosition;
        float halfWidth = display.localScale.x * 0.5f;
        float halfHeight = display.localScale.y * 0.5f;

        Bounds bounds = target.bounds;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(sx, sy, sz));
                    Vector3 local = leftScreen.transform.InverseTransformPoint(corner);
                    Assert.LessOrEqual(Mathf.Abs(local.x - center.x), halfWidth + 1e-4f,
                        target.gameObject.name + " se sale del display por la izquierda o la derecha");
                    Assert.LessOrEqual(Mathf.Abs(local.y - center.y), halfHeight + 1e-4f,
                        target.gameObject.name + " se sale del display por arriba o abajo");
                }
            }
        }
    }

    // ── El minijuego centrado, lo único visible fuera del escaneo ──────────

    [Test]
    public void Screen_ShowsOnlyTheCenteredMinigame_DuringTheAttempt()
    {
        leftScreen.BeginFocus();
        view.Refresh();

        Assert.IsTrue(view.IsGridVisible, "El minijuego se ve mientras el intento está en curso");
        Assert.IsFalse(view.IsMapVisible, "El mapa se apaga entero fuera del escaneo");
        Assert.IsTrue(minigame.IsActive);

        // Centrado en el display.
        Assert.AreEqual(0f, view.GridRoot.transform.localPosition.x, 1e-4f, "El minijuego va centrado en el display");
        Assert.AreEqual(0f, view.GridRoot.transform.localPosition.y, 1e-4f);

        // Profundidad: el minijuego cuelga por delante del display, a la misma que el mapa. Sin esto
        // quedaría detrás de la cara del display y la pantalla se vería negra (regresión del Frente).
        AssertInFrontOfDisplay(view.GridRoot.transform);
        AssertInFrontOfDisplay(view.MapRoot.transform);
        Assert.AreEqual(view.MapRoot.transform.localPosition.z, view.GridRoot.transform.localPosition.z, 1e-4f,
            "El minijuego va a la misma profundidad que el mapa");

        // La cuadrícula de 9 puntos cabe dentro del display.
        for (int i = 0; i < PatternLock.PointCount; i++)
        {
            Transform point = view.GridRoot.transform.Find("Point_" + i);
            Assert.IsNotNull(point, "Point_" + i + " debe existir en el grupo del minijuego");
            AssertInsideDisplay(point.GetComponent<Renderer>());
        }
    }

    [Test]
    public void Screen_HasNoText_OnlyTheSensorStatusLabel()
    {
        leftScreen.BeginFocus();
        view.Refresh();

        // El único texto permitido en toda la pantalla es el estado del sensor (S5-20).
        TextMesh[] texts = leftScreen.GetComponentsInChildren<TextMesh>(true);
        Assert.AreEqual(1, texts.Length, "La pantalla solo debe llevar el texto del estado del sensor");
        Assert.AreEqual("Label", texts[0].gameObject.name, "El único texto es la etiqueta de estado");
    }

    // ── Al resolver, solo el mapa centrado ─────────────────────────────────

    [Test]
    public void Solving_HidesTheMinigame_AndShowsOnlyTheCenteredMap()
    {
        AddLeftCliff();
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();

        Assert.IsFalse(view.IsGridVisible, "El minijuego desaparece durante el escaneo");
        Assert.AreEqual(0, view.VisibleStrokeCount, "Los trazos del patrón también se apagan");
        Assert.IsTrue(view.IsMapVisible, "Durante el escaneo solo se ve el mapa");
        Assert.AreEqual(0f, view.MapRoot.transform.localPosition.x, 1e-4f, "El mapa va centrado en el display");
        Assert.AreEqual(0f, view.MapRoot.transform.localPosition.y, 1e-4f);
        Assert.AreEqual(0f, view.MapVehiclePosition.x, 1e-4f, "El vehículo va en el centro del mapa");
        Assert.AreEqual(0f, view.MapVehiclePosition.y, 1e-4f);
        Assert.IsNotNull(view.CurrentScan);

        // El abanico de 50 m cabe completo dentro del display, centrado.
        Rect bounds = view.MapClipBounds;
        Assert.LessOrEqual(Mathf.Abs(bounds.xMin), DisplayHalfWidth, "El mapa cabe por la izquierda del display");
        Assert.LessOrEqual(bounds.xMax, DisplayHalfWidth, "El mapa cabe por la derecha del display");
        Assert.LessOrEqual(bounds.yMax, DisplayHalfHeight, "El mapa cabe por arriba del display");
        Assert.GreaterOrEqual(bounds.yMin, -DisplayHalfHeight, "El mapa cabe por abajo del display");

        // Las dos ventanas laterales se dibujan completas: 34 muestras (17 por ventana) con su punto,
        // el relleno y el contorno cortado en el salto de 110° a 250°.
        Assert.AreEqual(34, view.CurrentScan.SampleCount, "Dos ventanas de 17 muestras");
        Assert.AreEqual(34, view.VisibleCoverageDotCount, "Cada muestra deja su punto en el mapa");
        Assert.AreEqual(32, view.VisibleSectorSegmentCount, "El contorno se corta entre las dos mitades");
        Assert.IsFalse(view.HasBarOutsidePanel(), "Ninguna barra se sale del rectángulo del mapa");
    }

    [Test]
    public void Map_HasNoText_AndMarksTheVehicle()
    {
        AddFlatGround();
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();

        Assert.IsNotNull(view.MapRoot.transform.Find("VehicleIcon"), "El mapa marca el vehículo con su icono");
        foreach (TextMesh text in view.MapRoot.GetComponentsInChildren<TextMesh>(true))
        {
            Assert.Fail("El mapa del sensor no debe llevar texto: " + text.gameObject.name);
        }
    }

    // ── Vuelta al minijuego; apagado sin energía o sin foco ────────────────

    [Test]
    public void Screen_ReturnsToTheMinigame_AfterTheScanEnds()
    {
        AddLeftCliff();
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();
        Assert.IsTrue(view.IsMapVisible);
        Assert.IsFalse(view.IsGridVisible);

        sensors.TickSensors(5f);
        view.Refresh();
        Assert.IsFalse(view.IsMapVisible, "El mapa se apaga al terminar el escaneo");
        Assert.IsFalse(sensors.GetSensor(SensorType.Izquierdo).IsScanActive);

        leftScreen.BeginFocus(); // intento nuevo (como hace SensorScreen al acabar el escaneo)
        view.Refresh();
        Assert.IsTrue(view.IsGridVisible, "Vuelve el minijuego tras el escaneo");
        Assert.IsFalse(view.IsMapVisible);
    }

    [Test]
    public void Screen_IsOff_WhenTheScreenLosesFocus()
    {
        leftScreen.BeginFocus();
        view.Refresh();
        Assert.IsTrue(view.IsGridVisible);

        leftScreen.EndFocus();
        view.Refresh();

        Assert.IsFalse(view.IsGridVisible, "Sin foco todo queda a oscuras");
        Assert.IsFalse(view.IsMapVisible);
    }

    [Test]
    public void Screen_IsOff_WhenTheVehicleHasNoPower()
    {
        power.ApplyState(true); // apagado por energía 0 (el controlador ya vive en el vehículo, SetUp)
        leftScreen.BeginFocus();
        view.Refresh();

        Assert.IsFalse(view.IsGridVisible, "Sin energía todo queda a oscuras");
        Assert.IsFalse(view.IsMapVisible);

        power.ApplyState(false);
        leftScreen.BeginFocus();
        view.Refresh();
        Assert.IsTrue(view.IsGridVisible, "Con energía vuelve el minijuego");
    }

    // ── Triángulo blanco de la meta ───────────────────────────────────────

    /// <summary>Meta de prueba en el mundo; cada prueba la destruye al terminar.</summary>
    private static GoalBeacon AddGoal(Vector3 worldPosition)
    {
        var goalGO = new GameObject("Goal_Test_Left");
        goalGO.transform.SetPositionAndRotation(worldPosition, Quaternion.identity);
        return goalGO.AddComponent<GoalBeacon>();
    }

    [Test]
    public void GoalMarker_IsAWhiteTriangleOnTheLeftEdge_PointingAtTheGoal()
    {
        AddFlatGround();
        GoalBeacon goal = AddGoal(VehiclePosition + new Vector3(-30f, 0f, 0f));
        view.Goal = goal;

        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();

        Assert.IsTrue(view.IsGoalMarkerVisible, "Con meta y mapa a la vista, el triángulo se ve");
        Transform marker = view.GoalMarker;
        Assert.IsNotNull(marker, "El marcador se construye en ejecución");
        Assert.AreSame(view.MapRoot.transform, marker.parent, "El marcador cuelga del mapa");

        // El mapa vive por delante del display: si el marcador quedara detrás, el panel lo taparía.
        Transform display = leftScreen.transform.Find("Display");
        Assert.IsNotNull(display, "La pantalla necesita su display");
        // Se mide sobre el eje de la PANTALLA (el display es una pieza girada: su «adelante» no apunta
        // a la cabina). El mapa y el marcador deben quedar más adelante que la cara del display.
        Transform screenTransform = leftScreen.transform;
        float displayAlong = Vector3.Dot(display.position - screenTransform.position, screenTransform.forward);
        float markerAlong = Vector3.Dot(marker.position - screenTransform.position, screenTransform.forward);
        Assert.Greater(markerAlong, displayAlong,
            "El marcador va por delante del display, no detrás");
        // Y tiene que mirar a la cámara: el mapa lleva su +z hacia la pared, así que la cara
        // visible es la −z. Con el orden de triángulos directo quedaba de espaldas y se cullaba.
        Assert.Less(marker.GetComponent<MeshFilter>().sharedMesh.normals[0].z, 0f,
            "La cara del marcador mira al jugador, no a la pared");

        MeshFilter filter = marker.GetComponent<MeshFilter>();
        Assert.IsNotNull(filter);
        Assert.AreEqual(3, filter.sharedMesh.vertexCount, "Un triángulo: tres vértices");
        MeshRenderer renderer = marker.GetComponent<MeshRenderer>();
        Assert.IsNotNull(renderer);
        Color color = renderer.sharedMaterial.HasProperty("_BaseColor")
            ? renderer.sharedMaterial.GetColor("_BaseColor")
            : renderer.sharedMaterial.color;
        Assert.Greater(color.r, 0.9f, "Blanco");
        Assert.Greater(color.g, 0.9f, "Blanco");
        Assert.Greater(color.b, 0.9f, "Blanco");

        Rect bounds = view.MapClipBounds;
        Vector3 p = marker.localPosition;
        Assert.IsTrue(bounds.Contains(new Vector2(p.x, p.y)), "Nunca fuera del rectángulo del mapa");
        Assert.Less(p.x, view.MapVehiclePosition.x, "El triángulo queda del lado de la meta (izquierda)");
        Assert.AreEqual(bounds.xMin + SensorMapView.GoalMarkerRadius, p.x, 1e-3f, "Pegado al borde izquierdo");

        Vector3 tip = marker.localRotation * Vector3.up;
        Assert.Greater(Vector3.Dot(tip, Vector3.left), 0.99f, "Apunta a la meta");

        Object.DestroyImmediate(goal.gameObject);
    }

    [Test]
    public void GoalMarker_IsHiddenWithoutGoalAndDuringTheMinigame()
    {
        AddFlatGround();
        view.Goal = null;
        leftScreen.BeginFocus();
        view.Refresh();
        Assert.IsFalse(view.IsGoalMarkerVisible, "Sin meta no hay triángulo");
        Assert.IsTrue(view.IsGridVisible);

        GoalBeacon goal = AddGoal(VehiclePosition + new Vector3(-30f, 0f, 0f));
        view.Goal = goal;
        view.Refresh();
        Assert.IsFalse(view.IsGoalMarkerVisible, "Durante el minijuego tampoco se dibuja");

        SolveWithPointer();
        view.Refresh();
        Assert.IsTrue(view.IsGoalMarkerVisible, "Al arrancar el escaneo aparece el mapa con el triángulo");

        leftScreen.EndFocus();
        view.Refresh();
        Assert.IsFalse(view.IsGoalMarkerVisible, "Sin foco, todo apagado");

        Object.DestroyImmediate(goal.gameObject);
    }

    // ── Punto azul del monstruo ───────────────────────────────────────────

    /// <summary>Monstruo de prueba como hijo del vehículo (posición local) y lo inyecta en la vista.</summary>
    private RearSensorMonster AddMonster(Vector3 localPosition)
    {
        var go = new GameObject("Monster_Test_Left");
        go.transform.SetParent(vehicleGO.transform, false);
        go.transform.localPosition = localPosition;
        var monster = go.AddComponent<RearSensorMonster>();
        view.Monster = monster;
        return monster;
    }

    /// <summary>El punto del monstruo es azul y mide el diámetro compartido de los tres mapas.</summary>
    private static void AssertMonsterDot(Transform marker)
    {
        Assert.IsNotNull(marker, "El punto del monstruo se construye en ejecución");
        MeshFilter filter = marker.GetComponent<MeshFilter>();
        Assert.IsNotNull(filter, "El punto necesita su malla");
        Assert.IsNotNull(filter.sharedMesh);
        Assert.AreEqual(SensorMapView.MonsterMarkerDiameter, filter.sharedMesh.bounds.size.x * marker.localScale.x, 1e-3f,
            "Punto de 2 cm de diámetro");

        MeshRenderer renderer = marker.GetComponent<MeshRenderer>();
        Assert.IsNotNull(renderer, "El punto necesita su renderer");
        Color color = renderer.sharedMaterial.HasProperty("_BaseColor")
            ? renderer.sharedMaterial.GetColor("_BaseColor")
            : renderer.sharedMaterial.color;
        Assert.Greater(color.b, 0.9f, "Azul");
        Assert.Less(color.r, 0.5f, "Azul, no blanco");
    }

    [Test]
    public void MonsterMarker_InsideTheLeftWindow_SitsAtItsRealPosition()
    {
        AddFlatGround();
        AddMonster(new Vector3(-30f, 0f, 0f)); // 30 m a la izquierda del vehículo

        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();

        Assert.IsTrue(view.IsMonsterMarkerVisible, "Dentro de la ventana lateral se marca");
        Transform marker = view.MonsterMarker;
        Assert.AreSame(view.MapRoot.transform, marker.parent, "El punto cuelga del mapa");
        AssertMonsterDot(marker);

        // Posición real: 30 m a la izquierda del icono del vehículo.
        Vector2 expected = SensorMapView.MapPoint(view.MapVehiclePosition, view.MapScale, new Vector2(-30f, 0f));
        Assert.AreEqual(expected.x, marker.localPosition.x, 1e-4f, "x real del monstruo en el mapa");
        Assert.AreEqual(expected.y, marker.localPosition.y, 1e-4f, "y real del monstruo en el mapa");
        var delta = new Vector2(marker.localPosition.x, marker.localPosition.y) - view.MapVehiclePosition;
        Assert.AreEqual(-90f, Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg, 0.01f, "Queda a la izquierda del icono");
        Assert.AreEqual(30f * view.MapScale, delta.magnitude, 1e-3f, "A 30 m de terreno del icono");

        // Nada más que el punto: el mapa del Izquierdo no gana ningún texto.
        foreach (TextMesh text in view.MapRoot.GetComponentsInChildren<TextMesh>(true))
        {
            Assert.Fail("El mapa del sensor no debe llevar texto: " + text.gameObject.name);
        }
    }

    [Test]
    public void MonsterMarker_OutsideTheLeftWindows_IsHidden()
    {
        AddFlatGround();
        AddMonster(new Vector3(0f, 0f, 30f));

        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();

        Assert.IsFalse(view.IsMonsterMarkerVisible, "Fuera de las ventanas se oculta");
    }

    [Test]
    public void MonsterMarker_IsHiddenWithoutMonsterAndWhenTheMapIsOff()
    {
        AddFlatGround();
        view.Monster = null; // la asignación vacía a propósito evita buscar un monstruo en la escena
        leftScreen.BeginFocus();
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible, "Durante el minijuego no hay mapa ni punto");

        RearSensorMonster monster = AddMonster(new Vector3(-30f, 0f, 0f));
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible, "Durante el minijuego tampoco se dibuja");

        SolveWithPointer();
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "Al arrancar el escaneo aparece el mapa con el punto");

        leftScreen.EndFocus();
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible, "Sin foco, todo apagado");
        Assert.IsNotNull(monster);
    }

    [Test]
    public void MonsterMarker_BeyondTheEffectiveRange_IsHidden()
    {
        AddFlatGround();
        AddMonster(new Vector3(-55f, 0f, 0f));
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible, "más allá del alcance efectivo no se marca");
    }

    [Test]
    public void MonsterMarker_ReentersDuringTheSameScan()
    {
        AddFlatGround();
        RearSensorMonster monster = AddMonster(new Vector3(-30f, 0f, 0f));
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible);

        monster.transform.localPosition = new Vector3(0f, 0f, 30f);
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible);

        monster.transform.localPosition = new Vector3(-30f, 0f, 0f);
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "reaparece sin un nuevo escaneo");
    }

    [Test]
    public void MonsterMarker_HidesWhenTheScanEnds()
    {
        AddFlatGround();
        AddMonster(new Vector3(-30f, 0f, 0f));
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible);

        sensors.TickSensors(14f);
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible);
    }

    [Test]
    public void MonsterMarker_AppearsWhenMonsterSpawnsAfterTheFirstRefresh()
    {
        AddFlatGround();
        leftScreen.BeginFocus();
        SolveWithPointer();
        view.Refresh();
        Assert.IsFalse(view.IsMonsterMarkerVisible);

        var go = new GameObject("Monster_World_Test");
        go.transform.SetParent(vehicleGO.transform, false);
        go.transform.localPosition = new Vector3(-30f, 0f, 0f);
        go.AddComponent<RearSensorMonster>();
        // No se asigna view.Monster: la vista debe encontrarlo en la escena.

        view.Refresh();
        Assert.IsTrue(view.IsMonsterMarkerVisible, "el marcador aparece al reintentar la búsqueda");
        Object.DestroyImmediate(go);
    }
}
