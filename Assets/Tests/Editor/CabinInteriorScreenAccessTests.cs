// Assets/Tests/Editor/CabinInteriorScreenAccessTests.cs
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S6-07 — Las cuatro pantallas de sensor quedan montadas dentro del habitáculo estrecho y nada las
/// ocluye desde el asiento. La cabina de prueba se monta en una arena lejana para que los colisionadores
/// de la escena no interfieran con los raycasts.
/// </summary>
public class CabinInteriorScreenAccessTests
{
    /// <summary>Lejos de SampleScene y de las demás suites.</summary>
    private static readonly Vector3 Arena = new Vector3(-1700f, 0f, -1700f);

    [Test]
    public void EveryScreen_IsInsideTheShellAndUnobstructed()
    {
        GameObject seat = new GameObject("PlayerSeat_S6-07_Screens");
        seat.transform.position = Arena;
        GameObject cabin = CabinInteriorBuilder.BuildHierarchy();
        cabin.transform.SetParent(seat.transform, false);
        try
        {
            var sensors = seat.AddComponent<VehicleSensorController>();
            SensorScreen[] screens = ProvisionalSensorScreens.Build(seat.transform, sensors);
            Physics.SyncTransforms();
            foreach (SensorScreen screen in screens)
            {
                Vector3 eye = seat.transform.position;
                Vector3 target = screen.transform.position;
                Assert.IsTrue(Physics.Raycast(eye, (target - eye).normalized, out RaycastHit hit, 3f),
                    screen.name + " debe recibir el raycast desde el asiento.");
                Assert.AreSame(screen.GetComponent<Collider>(), hit.collider,
                    screen.name + " no debe estar ocluida por otra pieza de la cabina.");
            }
        }
        finally
        {
            Object.DestroyImmediate(cabin);
            Object.DestroyImmediate(seat);
        }
    }

    [Test]
    public void PilotManual_IsInsideRightWallAndUnobstructed()
    {
        GameObject seat = new GameObject("PlayerSeat_S6-07_Manual");
        seat.transform.position = Arena;
        GameObject cabin = CabinInteriorBuilder.BuildHierarchy();
        cabin.transform.SetParent(seat.transform, false);
        try
        {
            PilotManual manual = PilotManual.Create(seat.transform);
            Assert.IsNotNull(manual);
            Vector3 local = seat.transform.InverseTransformPoint(manual.transform.position);
            Assert.Less(local.x, CabinInteriorInfo.RightWallInnerFace,
                "El manual debe quedar por dentro de la pared derecha de la cabina.");
            Assert.Less(local.magnitude, 3f, "El manual debe quedar al alcance de la retícula.");

            Physics.SyncTransforms();
            Vector3 eye = seat.transform.position;
            Vector3 target = manual.transform.position;
            Assert.IsTrue(Physics.Raycast(eye, (target - eye).normalized, out RaycastHit hit, 3f),
                "El raycast desde el asiento debe alcanzar el manual.");
            Assert.IsNotNull(hit.collider.GetComponentInParent<PilotManual>(),
                "Nada de la cabina debe ocluir el manual desde el asiento.");
        }
        finally
        {
            Object.DestroyImmediate(cabin);
            Object.DestroyImmediate(seat);
        }
    }
}
