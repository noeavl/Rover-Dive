// Assets/Tests/Editor/VehicleMovementControllerExternalMoveTests.cs
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Reposicionamiento del rover con el gizmo de la pestaña Scene durante Play. El controlador debe
/// detectar un salto externo del Transform (arrastre del gizmo), teletransportar el Rigidbody a esa
/// pose, anular velocidades y señalar que el paso motriz debe omitirse ese frame. La física reanuda
/// después (la gravedad lo baja), sin ningún toggle.
/// </summary>
public class VehicleMovementControllerExternalMoveTests
{
    private const float Tolerance = 1e-3f;

    [Test]
    public void ExternalMove_WhenTransformJumpsFromBody_TeleportsBodyAndClearsVelocity()
    {
        GameObject go = new GameObject("RoverExternalMove");
        var controller = go.AddComponent<VehicleMovementController>();
        var rb = controller.Rigidbody;
        try
        {
            Vector3 a = Vector3.zero;
            Vector3 b = new Vector3(5f, 3f, 0f);

            // Cebar la línea base en A (primera llamada: false, solo registra la pose).
            go.transform.position = a;
            Assert.IsFalse(controller.ConsumeExternalSceneMove(0.5f), "La primera llamada establece la línea base.");

            // El gizmo mueve el Transform a B; el Rigidbody aún está en A.
            go.transform.position = b;
            rb.linearVelocity = new Vector3(2f, 0f, 0f);
            rb.angularVelocity = new Vector3(0f, 1f, 0f);

            bool consumed = controller.ConsumeExternalSceneMove(0.5f);

            Assert.IsTrue(consumed);
            Assert.AreEqual(b.x, rb.position.x, Tolerance);
            Assert.AreEqual(b.y, rb.position.y, Tolerance);
            Assert.AreEqual(b.z, rb.position.z, Tolerance);
            Assert.AreEqual(0f, rb.linearVelocity.magnitude, Tolerance);
            Assert.AreEqual(0f, rb.angularVelocity.magnitude, Tolerance);
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void ExternalMove_SmallDelta_IsNotTreatedAsExternal()
    {
        GameObject go = new GameObject("RoverSmallDelta");
        var controller = go.AddComponent<VehicleMovementController>();
        try
        {
            go.transform.position = Vector3.zero;
            Assert.IsFalse(controller.ConsumeExternalSceneMove(0.5f), "Línea base.");

            // Movimiento continuo de un frame normal (por debajo del umbral).
            go.transform.position = new Vector3(0.1f, 0f, 0f);

            Assert.IsFalse(controller.ConsumeExternalSceneMove(0.5f),
                "Un delta menor al umbral es simulación normal, no un arrastre del gizmo.");
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void ExternalMove_ClearsResidualVelocity()
    {
        GameObject go = new GameObject("RoverResidual");
        var controller = go.AddComponent<VehicleMovementController>();
        var rb = controller.Rigidbody;
        try
        {
            go.transform.position = Vector3.zero;
            controller.ConsumeExternalSceneMove(0.5f);

            go.transform.position = new Vector3(0f, 4f, 0f);
            rb.linearVelocity = new Vector3(3f, 0f, 1f);
            rb.angularVelocity = new Vector3(0f, 2f, 0f);

            Assert.IsTrue(controller.ConsumeExternalSceneMove(0.5f));
            Assert.AreEqual(0f, rb.linearVelocity.magnitude, Tolerance, "El rover no sale disparado al soltar el gizmo.");
            Assert.AreEqual(0f, rb.angularVelocity.magnitude, Tolerance);
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void ExternalMove_WorksWhilePropulsionDisabled()
    {
        GameObject go = new GameObject("RoverNoPropulsion");
        var controller = go.AddComponent<VehicleMovementController>();
        controller.PropulsionEnabled = false;
        try
        {
            go.transform.position = Vector3.zero;
            controller.ConsumeExternalSceneMove(0.5f);

            go.transform.position = new Vector3(2f, 1f, 0f);

            Assert.IsTrue(controller.ConsumeExternalSceneMove(0.5f),
                "El reposicionamiento con el gizmo no depende de la propulsión.");
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void ExternalMove_KeepsFreezeRotationConstraints()
    {
        GameObject go = new GameObject("RoverConstraints");
        var controller = go.AddComponent<VehicleMovementController>();
        var rb = controller.Rigidbody;
        controller.EnforceRigidbodySetup();
        try
        {
            go.transform.position = Vector3.zero;
            controller.ConsumeExternalSceneMove(0.5f);

            go.transform.position = new Vector3(0f, 2f, 0f);
            controller.ConsumeExternalSceneMove(0.5f);

            Assert.AreEqual(RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ,
                rb.constraints & (RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ),
                "El sync no debe quitar el bloqueo de rotación del chasis.");
        }
        finally { Object.DestroyImmediate(go); }
    }
}