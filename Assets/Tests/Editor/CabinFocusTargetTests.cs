// Assets/Tests/Editor/CabinFocusTargetTests.cs
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// HU «El manual del piloto» — Task 1: el foco de cámara de la cabina deja de ser exclusivo de las
/// pantallas de sensor. Cualquier <see cref="ICabinFocusTarget"/> se resalta, se abre, se lee con el
/// cursor libre y se cierra con la barra inferior; el papel se abre incluso con la cabina apagada.
/// </summary>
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

    [Test]
    public void ResolvePointerTarget_WithShutdown_IgnoresPoweredInstruments()
    {
        CabinCameraLook.ResolvePointerTarget(
            target.GetComponent<Collider>(), true, out CabinInteractable interactable, out ICabinFocusTarget found);

        Assert.IsNull(interactable);
        Assert.IsNull(found, "con la cabina apagada un instrumento eléctrico no se resalta");
    }

    [Test]
    public void ExitingAnInstrument_ReturnsTheCameraToTheWall()
    {
        look.EnterFocus(target);
        look.AdvanceScreenFocus(0.2f);
        Assert.IsTrue(look.ExitScreenFocus());
        look.AdvanceScreenFocus(0.2f);

        Assert.AreEqual(ScreenFocusPhase.None, look.FocusPhase);
        Assert.Less(Vector3.Distance(Vector3.zero, cameraGO.transform.localPosition), 1e-4f);
    }
}