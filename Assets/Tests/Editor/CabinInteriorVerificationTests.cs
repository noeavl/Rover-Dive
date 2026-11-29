// Assets/Tests/Editor/CabinInteriorVerificationTests.cs
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S6-07 — Verificación de cierre: el barrido del foco colgante (1.55 m de varilla, 25°) no debe chocar
/// con ninguna pieza nueva de la cabina. La cabina se monta en una arena lejana para que los colisionadores
/// de SampleScene no contaminen la comprobación.
/// </summary>
public class CabinInteriorVerificationTests
{
    /// <summary>Lejos de SampleScene y de las demás suites.</summary>
    private static readonly Vector3 Arena = new Vector3(-1700f, 0f, -1700f);

    private GameObject seat;
    private GameObject cabin;

    [TearDown]
    public void TearDown()
    {
        if (cabin != null)
        {
            Object.DestroyImmediate(cabin);
            cabin = null;
        }
        if (seat != null)
        {
            Object.DestroyImmediate(seat);
            seat = null;
        }
    }

    [Test]
    public void LampSwingEnvelope_DoesNotHitNewCabinParts()
    {
        seat = new GameObject("PlayerSeat_S6-07_Lamp");
        seat.transform.position = Arena;
        cabin = CabinInteriorBuilder.BuildHierarchy();
        cabin.transform.SetParent(seat.transform, false);

        Assert.Greater(cabin.GetComponentsInChildren<Collider>().Length, 0,
            "La cabina debe aportar colisionadores para que la prueba sea significativa.");

        Vector3 anchor = seat.transform.TransformPoint(CabinInteriorInfo.LampAnchorLocal);
        float reach = 1.55f * Mathf.Sin(25f * Mathf.Deg2Rad);
        Physics.SyncTransforms();

        for (int i = 0; i < 16; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
            Vector3 bulb = anchor + dir * reach + Vector3.down * 1.55f * Mathf.Cos(25f * Mathf.Deg2Rad);
            Assert.IsFalse(Physics.CheckSphere(bulb, 0.18f, ~0, QueryTriggerInteraction.Ignore),
                $"El foco chocaría con la cabina en el ángulo {i * 22.5f}°.");
        }
    }
}
