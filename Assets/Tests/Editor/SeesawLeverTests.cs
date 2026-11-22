using NUnit.Framework;
using UnityEngine;

/// <summary>
/// S4-03: la palanca de vaivén de la pared trasera reinicia el ritmo de bajada del oxígeno cuando el
/// jugador completa su recorrido —tope de arriba y después tope de abajo, sin soltar—, no hace nada si
/// suelta a mitad, y sigue disponible con el vehículo apagado por energía cero.
/// GDD 16.8.1 — Reinicio del incremento de Oxígeno (Palanca de vaivén).
/// </summary>
public class SeesawLeverTests
{
    private GameObject oxygenObject;
    private VehicleOxygenController oxygen;

    private GameObject leverObject;
    private CabinInteractable interactable;
    private SeesawLeverController seesaw;

    private GameObject cameraObject;
    private Camera cam;
    private CabinCameraLook look;
    private RenderTexture renderTexture;

    private const float Travel = 0.13f;

    [SetUp]
    public void SetUp()
    {
        // Tanque de oxígeno real, con los valores del GDD y el intervalo bajo control.
        oxygenObject = new GameObject("OxygenController_Test");
        oxygen = oxygenObject.AddComponent<VehicleOxygenController>();
        oxygen.Config = VehicleStorageConfig.CreateDefault();
        oxygen.RandomRange = (min, max) => 10f;
        oxygen.Initialize();

        // Palanca: riel vertical que arranca abajo, igual que el prefab que genera SeesawLeverBuilder.
        leverObject = new GameObject("SeesawLever_Test");
        leverObject.AddComponent<BoxCollider>();
        interactable = leverObject.AddComponent<CabinInteractable>();
        interactable.ConfigureDrag(Vector3.up, -Travel, Travel, -Travel);
        interactable.SetWorksWithoutPower(true);

        seesaw = leverObject.AddComponent<SeesawLeverController>();
        seesaw.ConfigureLever(interactable, null);
        seesaw.Oxygen = oxygen;

        // Cámara de la cabina, igual que en HandCrankTests.
        cameraObject = new GameObject("Camera_Test");
        cam = cameraObject.AddComponent<Camera>();
        renderTexture = new RenderTexture(1920, 1080, 24);
        cam.targetTexture = renderTexture;
        look = cameraObject.AddComponent<CabinCameraLook>();
    }

    [TearDown]
    public void TearDown()
    {
        if (cam != null) cam.targetTexture = null;
        if (renderTexture != null) Object.DestroyImmediate(renderTexture);
        if (cameraObject != null) Object.DestroyImmediate(cameraObject);
        if (leverObject != null) Object.DestroyImmediate(leverObject);
        if (oxygenObject != null) Object.DestroyImmediate(oxygenObject);
    }

    /// <summary>Lleva la palanca a una fracción de su recorrido y la muestrea, como hace el arrastre.</summary>
    private bool MoveTo(float normalized)
    {
        interactable.SetOffset(Mathf.Lerp(-Travel, Travel, normalized));
        return seesaw.SampleStroke(interactable.NormalizedOffset);
    }

    /// <summary>Acelera el ritmo cuatro veces para que el reinicio tenga algo que reiniciar.</summary>
    private void AccelerateTheDrain()
    {
        for (int i = 0; i < 4; i++)
            oxygen.Tick(10f);

        Assert.Greater(oxygen.CurrentDrainRate, 0.5f, "Precondición: el oxígeno baja más rápido que el ritmo inicial.");
        Assert.AreEqual(4, oxygen.ConsecutiveIncrements, "Precondición: hay incrementos acumulados.");
    }

    // ── El recorrido y su normalización ──────────────────────────────────────

    [Test]
    public void TheLeverStartsAtTheBottomOfItsTravel()
    {
        Assert.AreEqual(-Travel, interactable.CurrentOffset, 1e-4f, "La palanca reposa en el tope de abajo.");
        Assert.AreEqual(0f, interactable.NormalizedOffset, 1e-4f, "Que es el 0 de su recorrido.");
    }

    [Test]
    public void TheNormalizedOffsetSpansTheWholeTravel()
    {
        interactable.SetOffset(Travel);
        Assert.AreEqual(1f, interactable.NormalizedOffset, 1e-4f, "El tope de arriba es el 1 del recorrido.");

        interactable.SetOffset(0f);
        Assert.AreEqual(0.5f, interactable.NormalizedOffset, 1e-4f, "El centro del riel es la mitad del recorrido.");
    }

    // ── Escenario 4: la palanca reinicia el ritmo ─────────────────────────────

    [Test]
    public void AFullStrokeUpThenDown_ResetsTheRateAndTheCount()
    {
        AccelerateTheDrain();
        float oxygenBefore = oxygen.CurrentOxygen;

        seesaw.BeginStroke();
        MoveTo(0.5f);
        MoveTo(1f);
        Assert.IsTrue(seesaw.ReachedTop, "Al llegar arriba el gesto queda a falta de bajar.");

        bool completed = MoveTo(0f);

        Assert.IsTrue(completed, "Terminar abajo completa el vaivén.");
        Assert.AreEqual(0.5f, oxygen.CurrentDrainRate, 1e-4f, "La bajada vuelve a 0.5 unidades por segundo.");
        Assert.AreEqual(0, oxygen.ConsecutiveIncrements, "La cuenta de incrementos consecutivos vuelve a cero.");
        Assert.AreEqual(oxygenBefore, oxygen.CurrentOxygen, 1e-4f, "El tiempo consumido NO se devuelve.");
        Assert.AreEqual(1, seesaw.CompletedStrokes, "Se contabiliza un recorrido completo.");
    }

    [Test]
    public void TheGrabEventStartsTheStrokeAndTheReleaseEventEndsIt()
    {
        AccelerateTheDrain();

        // Es el camino real: la cámara anuncia el agarre y el soltar, y el controlador escucha.
        Assert.IsTrue(look.BeginDrag(interactable), "La cámara toma posesión de la palanca.");
        Assert.IsTrue(interactable.IsDragged, "Y el mando queda sujeto.");

        MoveTo(1f);
        bool completed = MoveTo(0f);

        Assert.IsTrue(completed, "El vaivén completo durante el arrastre reinicia el ritmo.");
        Assert.AreEqual(0.5f, oxygen.CurrentDrainRate, 1e-4f);
    }

    [Test]
    public void AfterAFullStroke_GoingDownAgainWithoutGoingUpDoesNothing()
    {
        AccelerateTheDrain();

        seesaw.BeginStroke();
        MoveTo(1f);
        Assert.IsTrue(MoveTo(0f), "Primer vaivén completo.");

        oxygen.Tick(10f);
        Assert.AreEqual(1, oxygen.ConsecutiveIncrements, "El ritmo vuelve a acelerarse tras el reinicio.");

        bool again = MoveTo(0f);

        Assert.IsFalse(again, "Sin volver a subir no hay vaivén: el recorrido empieza arriba.");
        Assert.AreEqual(1, oxygen.ConsecutiveIncrements, "Y el conteo sigue intacto.");
        Assert.AreEqual(1, seesaw.CompletedStrokes, "No se contabiliza un segundo recorrido.");
    }

    // ── Escenario 5: recorrido incompleto sin efecto ──────────────────────────

    [Test]
    public void ReleasingHalfway_LeavesTheRateAndTheCountUntouched()
    {
        AccelerateTheDrain();
        float rateBefore = oxygen.CurrentDrainRate;
        int countBefore = oxygen.ConsecutiveIncrements;

        seesaw.BeginStroke();
        MoveTo(1f);
        MoveTo(0.5f);
        seesaw.EndStroke();

        Assert.IsFalse(seesaw.ReachedTop, "Soltar pierde el progreso del gesto.");
        Assert.AreEqual(rateBefore, oxygen.CurrentDrainRate, 1e-4f, "El ritmo queda igual.");
        Assert.AreEqual(countBefore, oxygen.ConsecutiveIncrements, "Y la cuenta de incrementos también.");
        Assert.AreEqual(0, seesaw.CompletedStrokes, "No hubo ningún recorrido completo.");
    }

    [Test]
    public void AfterReleasingHalfway_TheNextPullDownAloneDoesNotReset()
    {
        AccelerateTheDrain();
        int countBefore = oxygen.ConsecutiveIncrements;

        seesaw.BeginStroke();
        MoveTo(1f);
        MoveTo(0.4f);
        seesaw.EndStroke();

        seesaw.BeginStroke();
        bool completed = MoveTo(0f);

        Assert.IsFalse(completed, "El gesto nuevo empieza de cero: hay que volver a subir.");
        Assert.AreEqual(countBefore, oxygen.ConsecutiveIncrements, "Nada se reinicia.");
    }

    [Test]
    public void TheCameraReleasingTheLever_AlsoCancelsTheStrokeInProgress()
    {
        AccelerateTheDrain();
        int countBefore = oxygen.ConsecutiveIncrements;

        look.BeginDrag(interactable);
        MoveTo(1f);
        Assert.IsTrue(seesaw.ReachedTop);

        interactable.NotifyDragEnded();   // el jugador suelta el botón a mitad del vaivén

        Assert.IsFalse(seesaw.ReachedTop, "Soltar cancela el gesto en curso.");
        Assert.IsFalse(MoveTo(0f), "Bajar después de soltar ya no reinicia nada.");
        Assert.AreEqual(countBefore, oxygen.ConsecutiveIncrements);
    }

    [Test]
    public void StoppingJustShortOfTheTop_DoesNotCountAsReachingIt()
    {
        AccelerateTheDrain();
        int countBefore = oxygen.ConsecutiveIncrements;

        seesaw.BeginStroke();
        MoveTo(0.9f);

        Assert.IsFalse(seesaw.ReachedTop, "A falta del último tramo el tope de arriba no se alcanzó.");
        Assert.IsFalse(MoveTo(0f), "Y bajar desde ahí no completa el vaivén.");
        Assert.AreEqual(countBefore, oxygen.ConsecutiveIncrements);
    }

    [Test]
    public void StoppingJustShortOfTheBottom_DoesNotCompleteTheStroke()
    {
        AccelerateTheDrain();
        int countBefore = oxygen.ConsecutiveIncrements;

        seesaw.BeginStroke();
        MoveTo(1f);

        Assert.IsFalse(MoveTo(0.1f), "El movimiento debe concluir en la parte de abajo.");
        Assert.AreEqual(countBefore, oxygen.ConsecutiveIncrements);
        Assert.IsTrue(seesaw.ReachedTop, "Pero el gesto sigue vivo: todavía puede terminar de bajar.");
        Assert.IsTrue(MoveTo(0f), "Y al llegar abajo sí se completa.");
    }

    // ── Escenario 6: funciona con el vehículo apagado ─────────────────────────

    [Test]
    public void WithTheVehicleShutDown_TheReticleStillHighlightsTheLever()
    {
        Assert.IsTrue(interactable.WorksWithoutPower, "La palanca es una acción manual de la pared trasera.");

        Collider collider = leverObject.GetComponent<Collider>();
        CabinCameraLook.ResolvePointerTarget(collider, true, out CabinInteractable target, out SensorScreen screen);

        Assert.AreSame(interactable, target, "Con energía 0 la mira sigue resolviendo la palanca.");
        Assert.IsNull(screen, "Y ninguna pantalla de sensor se resalta durante el apagado.");
    }

    [Test]
    public void WithTheVehicleShutDown_TheLeverStillResetsTheOxygen()
    {
        AccelerateTheDrain();
        look.ManualActionsOnly = true;

        Assert.IsTrue(look.BeginDrag(interactable), "Con el vehículo apagado la palanca se puede agarrar.");

        MoveTo(1f);
        bool completed = MoveTo(0f);

        Assert.IsTrue(completed, "El reinicio es una de las acciones manuales disponibles durante el apagado.");
        Assert.AreEqual(0.5f, oxygen.CurrentDrainRate, 1e-4f, "El ritmo vuelve a su valor inicial.");
        Assert.AreEqual(0, oxygen.ConsecutiveIncrements);
    }

    [Test]
    public void WithTheVehicleShutDown_TheOxygenKeepsDraining()
    {
        // El GDD suspende sensores y movimiento con energía 0, no los procesos vitales: el oxígeno no
        // sabe nada del apagado y debe seguir bajando mientras el jugador recarga.
        look.ManualActionsOnly = true;
        float before = oxygen.CurrentOxygen;

        oxygen.Tick(10f);

        Assert.AreEqual(before - 5f, oxygen.CurrentOxygen, 1e-3f, "El oxígeno sigue bajando durante el apagado.");
    }

    [Test]
    public void ShuttingDownDoesNotCancelADragOnTheLever()
    {
        // CancelUnpoweredInteraction solo suelta los mandos que necesitan energía (S4-02).
        look.BeginDrag(interactable);
        Assert.AreSame(interactable, look.DraggedInteractable);

        look.CancelUnpoweredInteraction();

        Assert.AreSame(interactable, look.DraggedInteractable, "El apagado no le quita la palanca al jugador.");
        Assert.IsTrue(interactable.IsDragged, "Ni cancela su gesto.");
    }
}
