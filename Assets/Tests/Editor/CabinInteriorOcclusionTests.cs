// Assets/Tests/Editor/CabinInteriorOcclusionTests.cs
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S6-07 — Integración de la cabina estrecha con la abolladura y el modo no-clip. La Reacción 4 debe
/// dejar la deformación en la cara interior del nuevo mamparo derecho (<see cref="CabinInteriorInfo.RightWallInnerFace"/>),
/// y el modo no-clip debe ocultar los renderers de la estructura (paredes, piso y techo) para que el
/// jugador pueda atravesar la geometría sin ver la chapa desde dentro.
/// <para>
/// Las cabinas de prueba se montan en una arena lejana para que los colisionadores de la escena no
/// interfieran con los raycasts ni con la desincrustación del no-clip.
/// </para>
/// </summary>
public class CabinInteriorOcclusionTests
{
    /// <summary>Lejos de SampleScene y de las demás suites.</summary>
    private static readonly Vector3 Arena = new Vector3(-1700f, 0f, -1700f);

    [Test]
    public void Dent_FallsOnTheNewRightWall()
    {
        GameObject seat = new GameObject("PlayerSeat_S6-07_Test");
        GameObject cabin = CabinInteriorBuilder.BuildHierarchy();
        cabin.transform.SetParent(seat.transform, false);
        try
        {
            var dent = seat.AddComponent<CabinDent>();
            GameObject mark = dent.Apply();
            float right = Vector3.Dot(mark.transform.position - seat.transform.position, seat.transform.right);
            Assert.AreEqual(CabinInteriorInfo.RightWallInnerFace, right, 0.03f);
        }
        finally
        {
            Object.DestroyImmediate(cabin);
            Object.DestroyImmediate(seat);
        }
    }

    [Test]
    public void NoClip_HidesCabinWallFloorAndCeilingRenderers()
    {
        GameObject vehicle = new GameObject("Vehicle_NoClip_Test");
        vehicle.transform.position = Arena;
        try
        {
            vehicle.AddComponent<Rigidbody>();
            vehicle.AddComponent<BoxCollider>();

            GameObject seat = new GameObject("PlayerSeat");
            seat.transform.SetParent(vehicle.transform, false);

            GameObject camera = new GameObject("Main Camera");
            camera.transform.SetParent(seat.transform, false);
            camera.AddComponent<Camera>();
            camera.AddComponent<CabinCameraLook>();

            string[] names = { "Pared_Derecha", "Piso_Cabina", "Techo_Cabina" };
            var renderers = new Renderer[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
                piece.name = names[i];
                Object.DestroyImmediate(piece.GetComponent<Collider>());
                piece.transform.SetParent(seat.transform, true);
                renderers[i] = piece.GetComponent<Renderer>();
                Assert.IsTrue(renderers[i].enabled, "Antes del no-clip la estructura debe verse.");
            }

            var noClip = vehicle.AddComponent<VehicleNoClipController>();
            noClip.EnterNoClip();

            foreach (Renderer renderer in renderers)
            {
                Assert.IsFalse(renderer.enabled, $"'{renderer.gameObject.name}' debe ocultarse en no-clip.");
            }
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
        }
    }
}