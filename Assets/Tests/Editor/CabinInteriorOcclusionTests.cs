// Assets/Tests/Editor/CabinInteriorOcclusionTests.cs
using System.Collections.Generic;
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
        seat.transform.position = Arena;
        GameObject cabin = CabinInteriorBuilder.BuildHierarchy();
        cabin.transform.SetParent(seat.transform, false);
        try
        {
            var dent = seat.AddComponent<CabinDent>();

            // La detección debe encontrar la pared real del modelo, no el anclaje de respaldo.
            Renderer wall = dent.FindRightWall();
            Assert.IsNotNull(wall, "La abolladura debe detectar la pared derecha real de la cabina.");
            Assert.IsTrue(wall.transform.IsChildOf(cabin.transform), "La pared detectada debe ser la del modelo de cabina.");

            // Cara interior real del mamparo detectado (centro del renderer menos su medio grosor).
            float wallCenter = Vector3.Dot(wall.transform.position - seat.transform.position, seat.transform.right);
            float innerFace = wallCenter - wall.bounds.extents.x;

            GameObject mark = dent.Apply();
            float right = Vector3.Dot(mark.transform.position - seat.transform.position, seat.transform.right);
            Assert.AreEqual(innerFace, right, 0.02f, "La abolladura cae en la cara interior del mamparo real.");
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

            GameObject cabin = CabinInteriorBuilder.BuildHierarchy();
            cabin.transform.SetParent(seat.transform, false);

            var structureRenderers = new List<Renderer>();
            foreach (string group in new[]
                     {
                         "Pared_Frente", "Pared_Derecha", "Pared_Atras", "Pared_Izquierda",
                         "Piso_Cabina", "Techo_Cabina"
                     })
            {
                Transform panel = cabin.transform.Find("Structure/" + group);
                Assert.IsNotNull(panel, $"Falta {group} en la cabina.");
                structureRenderers.AddRange(panel.GetComponentsInChildren<Renderer>(true));
            }

            Assert.IsNotEmpty(structureRenderers, "La cabina debe traer renderers de estructura.");
            foreach (Renderer renderer in structureRenderers)
            {
                Assert.IsTrue(renderer.enabled, "Antes del no-clip la estructura debe verse.");
            }

            var noClip = vehicle.AddComponent<VehicleNoClipController>();
            noClip.EnterNoClip();

            foreach (Renderer renderer in structureRenderers)
            {
                Assert.IsFalse(renderer.enabled, $"'{renderer.gameObject.name}' debe ocultarse en no-clip.");
            }
        }
        finally
        {
            Object.DestroyImmediate(vehicle);
        }
    }

    [Test]
    public void RightWallInnerFace_MatchesTheRealParedDerecha()
    {
        GameObject seat = new GameObject("PlayerSeat_S6-07_InnerFace_Test");
        seat.transform.position = Arena;
        GameObject cabin = CabinInteriorBuilder.BuildHierarchy();
        cabin.transform.SetParent(seat.transform, false);
        try
        {
            Transform rightWall = cabin.transform.Find("Structure/Pared_Derecha");
            Assert.IsNotNull(rightWall, "La cabina debe traer el mamparo derecho.");

            // Cara interior real: el mínimo de x (en el eje del asiento) de la envolvente de sus renderers.
            float innerFace = float.MaxValue;
            foreach (Renderer renderer in rightWall.GetComponentsInChildren<Renderer>(true))
            {
                float face = Vector3.Dot(renderer.bounds.min - seat.transform.position, seat.transform.right);
                innerFace = Mathf.Min(innerFace, face);
            }

            Assert.Less(innerFace, float.MaxValue, "El mamparo derecho debe traer renderers.");
            Assert.AreEqual(
                CabinInteriorInfo.RightWallInnerFace, innerFace, 0.02f,
                "RightWallInnerFace debe ser la cara interior real del Pared_Derecha (respaldo de la abolladura).");
        }
        finally
        {
            Object.DestroyImmediate(cabin);
            Object.DestroyImmediate(seat);
        }
    }

    [Test]
    public void Dent_IgnoresAWallNamedRendererOutsideTheCabin()
    {
        GameObject seat = new GameObject("PlayerSeat_S6-07_OutsideWall_Test");
        seat.transform.position = Arena;
        GameObject cabin = CabinInteriorBuilder.BuildHierarchy();
        cabin.transform.SetParent(seat.transform, false);
        GameObject outsider = null;
        try
        {
            // Un "Wall" ajeno a la cabina, más a la derecha que el mamparo real: si la búsqueda saliera
            // de CabinInterior lo elegiría por geometría.
            outsider = GameObject.CreatePrimitive(PrimitiveType.Cube);
            outsider.name = "Wall_Ajeno";
            Object.DestroyImmediate(outsider.GetComponent<Collider>());
            outsider.transform.SetParent(seat.transform, false);
            outsider.transform.position = seat.transform.position + seat.transform.right * 3f;
            outsider.transform.localScale = new Vector3(1f, 4f, 1f);

            var dent = seat.AddComponent<CabinDent>();
            Renderer wall = dent.FindRightWall();

            Assert.IsNotNull(wall, "Debe detectar el mamparo real de la cabina.");
            Assert.IsTrue(
                wall.transform.IsChildOf(cabin.transform),
                "La abolladura no debe confundir un 'Wall' ajeno con la estructura de la cabina.");
        }
        finally
        {
            if (outsider != null)
            {
                Object.DestroyImmediate(outsider);
            }

            Object.DestroyImmediate(cabin);
            Object.DestroyImmediate(seat);
        }
    }

    [Test]
    public void NoClip_DoesNotHideAWallNamedRendererOutsideTheCabin()
    {
        GameObject vehicle = new GameObject("Vehicle_NoClip_OutsideWall_Test");
        vehicle.transform.position = Arena;
        GameObject outsider = null;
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

            GameObject cabin = CabinInteriorBuilder.BuildHierarchy();
            cabin.transform.SetParent(seat.transform, false);

            // Renderer "Wall" colgado del asiento pero fuera de CabinInterior: no es estructura de cabina.
            outsider = GameObject.CreatePrimitive(PrimitiveType.Cube);
            outsider.name = "Wall_Ajeno";
            Object.DestroyImmediate(outsider.GetComponent<Collider>());
            outsider.transform.SetParent(seat.transform, false);
            outsider.transform.localScale = new Vector3(1f, 4f, 1f);
            Renderer outsiderRenderer = outsider.GetComponent<Renderer>();
            Assert.IsTrue(outsiderRenderer.enabled, "Antes del no-clip el 'Wall' ajeno debe verse.");

            var noClip = vehicle.AddComponent<VehicleNoClipController>();
            noClip.EnterNoClip();

            Assert.IsTrue(
                outsiderRenderer.enabled,
                "El no-clip no debe ocultar un 'Wall' que no pertenece a la cabina.");
        }
        finally
        {
            if (outsider != null)
            {
                Object.DestroyImmediate(outsider);
            }

            Object.DestroyImmediate(vehicle);
        }
    }
}
